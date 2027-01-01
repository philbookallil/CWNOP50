using System.Transactions;
using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The branch, department and subsidy a person picks when registering on the storefront. The branch is always offered
/// when the store has an active one; the department and the subsidy belong to the packname, so they are offered only
/// when registration creates one (IPackNameProvisioningService.CreatesPackNameForBranchCustomersAsync), and the subsidy
/// only where an administrator approves each registration
/// </summary>
public class SelfRegistrationService : ISelfRegistrationService
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ICustomerOverrideService _customerService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly ILocalizationService _localizationService;
    protected readonly ILogger _logger;
    protected readonly IMultiStoreService _multiStoreService;
    protected readonly IPackNameProvisioningService _packNameProvisioningService;
    protected readonly IPackNameService _packNameService;
    protected readonly ISettingService _settingService;
    protected readonly IStaticCacheManager _staticCacheManager;
    protected readonly ISubsidyService _subsidyService;

    #endregion

    #region Ctor

    public SelfRegistrationService(IBranchService branchService,
        ICustomerActivityService customerActivityService,
        ICustomerOverrideService customerService,
        ICWFeatureService cwFeatureService,
        ILocalizationService localizationService,
        ILogger logger,
        IMultiStoreService multiStoreService,
        IPackNameProvisioningService packNameProvisioningService,
        IPackNameService packNameService,
        ISettingService settingService,
        IStaticCacheManager staticCacheManager,
        ISubsidyService subsidyService)
    {
        _branchService = branchService;
        _customerActivityService = customerActivityService;
        _customerService = customerService;
        _cwFeatureService = cwFeatureService;
        _localizationService = localizationService;
        _logger = logger;
        _multiStoreService = multiStoreService;
        _packNameProvisioningService = packNameProvisioningService;
        _packNameService = packNameService;
        _settingService = settingService;
        _staticCacheManager = staticCacheManager;
        _subsidyService = subsidyService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// A stored field mode; a value the enum does not know is read as Hidden
    /// </summary>
    /// <param name="value">The stored value</param>
    protected static RegistrationFieldMode AsFieldMode(int value)
    {
        var mode = (RegistrationFieldMode)value;

        return Enum.IsDefined(mode) ? mode : RegistrationFieldMode.Hidden;
    }

    /// <summary>
    /// Checks one optional field: an id that is not offered is refused, and so is none when the field is required
    /// </summary>
    /// <param name="mode">How the store asks for the field</param>
    /// <param name="postedId">The posted id; 0 when none</param>
    /// <param name="offeredIds">The ids the form offered</param>
    /// <returns>The id to apply (0 when the field is hidden or left empty), and whether the posted value is refused</returns>
    protected static (int id, bool refused) CheckField(RegistrationFieldMode mode, int postedId, IEnumerable<int> offeredIds)
    {
        if (mode == RegistrationFieldMode.Hidden)
            return (0, false);

        if (postedId == 0)
            return (0, mode == RegistrationFieldMode.Required);

        return offeredIds.Contains(postedId) ? (postedId, false) : (0, true);
    }

    /// <summary>
    /// Writes the branch link, the packname and what the packname holds, or the branch's address for a customer who gets
    /// no packname; all or none of it
    /// </summary>
    /// <param name="customer">The registered customer</param>
    /// <param name="choice">The checked choice</param>
    protected virtual async Task WriteAsync(Customer customer, SelfRegistrationChoice choice)
    {
        using var scope = PackNameTransaction.Begin(TransactionManager.DefaultTimeout);

        //the link the Odoo order send reads; a customer who already has one was not made by this form, and keeps it
        if (await _customerService.GetCustomerBranchByIdAsync(customer.Id) == null)
            await _customerService.InsertCustomerBranchAsync(new CustomerBranch
            {
                Id = customer.Id,
                BranchId = choice.BranchId,
                LastModifiedDateUtc = DateTime.UtcNow
            });

        var notCreated = await _packNameProvisioningService.ProvisionCustomerBranchAsync(customer, choice.BranchId);

        //the name was free when the form was checked and has been taken since: the customer keeps the branch
        if (notCreated != null)
            await _logger.WarningAsync(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameNotCreated"),
                customer.Email, notCreated), customer: customer);

        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);

        //the packname checkout offers the branch's address by itself; nop's checkout offers only the customer's own
        if (packName == null)
            await _packNameProvisioningService.SetShippingAddressFromBranchAsync(customer, choice.BranchId);

        if (packName != null && choice.DepartmentId > 0)
        {
            packName.DepartmentId = choice.DepartmentId;
            await _packNameService.UpdatePackNameAsync(packName);
        }

        if (packName != null && choice.SubsidyId > 0)
        {
            await _subsidyService.InsertSubsidyPackNameAsync(new SubsidyPackName
            {
                PackNameId = packName.Id,
                SubsidyId = choice.SubsidyId,
                CreatorId = customer.Id,
                CreatedOnUtc = DateTime.UtcNow,
                Active = true
            });

            await _customerActivityService.InsertActivityAsync("AddSubsidyPackName",
                string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.AddSubsidyPackName"), choice.SubsidyId, 1));
        }

        scope.Complete();
    }

    #endregion

    #region Methods

    public virtual async Task<SelfRegistrationOptions> GetOptionsAsync(int storeId)
    {
        var branches = (await _branchService.GetAllBranchesByStoreIdAsync(storeId)).Where(branch => branch.Active).ToList();

        if (branches.Count == 0)
            return new SelfRegistrationOptions();

        //a department and a subsidy are the packname's; without one there is nothing to hold them
        if (!await _packNameProvisioningService.CreatesPackNameForBranchCustomersAsync(storeId))
            return new SelfRegistrationOptions { Branches = branches };

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId);

        var departmentMode = AsFieldMode(storeSettings.RegistrationDepartmentMode);
        var departments = departmentMode == RegistrationFieldMode.Hidden
            ? []
            : (await _multiStoreService.GetDepartmentsByStoreIdAsync(storeId)).Where(department => department.Active).ToList();

        //a subsidy is credit to spend: a person may pick one only where an administrator approves each registration before
        //the account can be used
        var customerSettings = await _settingService.LoadSettingAsync<CustomerSettings>(storeId);
        var subsidyMode = customerSettings.UserRegistrationType == UserRegistrationType.AdminApproval
            && await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy, storeId)
                ? AsFieldMode(storeSettings.RegistrationSubsidyMode)
                : RegistrationFieldMode.Hidden;
        var listedSubsidyIds = storeSettings.RegistrationSubsidyIds ?? [];
        var subsidies = subsidyMode == RegistrationFieldMode.Hidden
            ? []
            : (await _subsidyService.GetActiveSubsidiesByStoreIdAsync(storeId)).Where(subsidy => listedSubsidyIds.Contains(subsidy.Id)).ToList();

        return new SelfRegistrationOptions
        {
            Branches = branches,
            Department = departments.Count > 0 ? departmentMode : RegistrationFieldMode.Hidden,
            Departments = departments,
            Subsidy = subsidies.Count > 0 ? subsidyMode : RegistrationFieldMode.Hidden,
            Subsidies = subsidies
        };
    }

    public virtual async Task<SelfRegistrationValidation> ValidateAsync(int storeId, SelfRegistrationChoice choice, string packNameName)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var errors = new Dictionary<string, string>();
        var options = await GetOptionsAsync(storeId);

        if (!options.IsOffered)
            return new SelfRegistrationValidation(errors, null);

        if (options.Branches.All(branch => branch.Id != choice.BranchId))
            errors[nameof(SelfRegistrationChoice.BranchId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Branch.Required");

        var (departmentId, departmentRefused) = CheckField(options.Department, choice.DepartmentId, options.Departments.Select(department => department.Id));

        if (departmentRefused)
            errors[nameof(SelfRegistrationChoice.DepartmentId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Department.Required");

        var (subsidyId, subsidyRefused) = CheckField(options.Subsidy, choice.SubsidyId, options.Subsidies.Select(subsidy => subsidy.Id));

        if (subsidyRefused)
            errors[nameof(SelfRegistrationChoice.SubsidyId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Subsidy.Required");

        //checked before nop creates the account: a refused packname would leave a customer without the department and
        //subsidy it holds
        if (errors.Count == 0 && await _packNameProvisioningService.NewCustomerPackNameNameExistsAsync(choice.BranchId, packNameName))
            errors[string.Empty] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameExists");

        return new SelfRegistrationValidation(errors, new SelfRegistrationChoice(choice.BranchId, departmentId, subsidyId));
    }

    public virtual async Task ApplyAsync(Customer customer, SelfRegistrationChoice choice)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(choice);

        try
        {
            await WriteAsync(customer, choice);
        }
        catch
        {
            //the packname was read, and so cached, before the write that failed took it back
            await _staticCacheManager.RemoveByPrefixAsync(PackNameServicesDefaults.PackNameByCustomerCacheKeyAllPrefix);

            throw;
        }
    }

    #endregion
}
