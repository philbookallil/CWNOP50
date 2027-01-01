using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.PackNames;

/// <summary>
/// Creates the packname lists and packnames a store asks for automatically. The two store settings are read here and
/// nowhere else: UseBranchesAsPackNameList gives a new branch its default list, UseStaffAsPackName gives a customer
/// linked to a branch a packname. The generate buttons of the store settings call the two lower methods directly. A
/// customer who gets a packname and has no address of their own also gets a copy of the branch's address.
/// </summary>
public class PackNameProvisioningService : IPackNameProvisioningService
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly IPackNameService _packNameService;
    protected readonly IMultiStoreService _multiStoreService;
    protected readonly ISettingService _settingService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly ICustomerOverrideService _customerService;
    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ILocalizationService _localizationService;
    protected readonly ILogger _logger;
    protected readonly IShoppingCartOverrideService _shoppingCartService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IAddressService _addressService;
    protected readonly AddressSettings _addressSettings;

    #endregion

    #region Ctor

    public PackNameProvisioningService(IBranchService branchService,
        IPackNameService packNameService,
        IMultiStoreService multiStoreService,
        ISettingService settingService,
        ICWFeatureService cwFeatureService,
        ICustomerOverrideService customerService,
        ICustomerActivityService customerActivityService,
        ILocalizationService localizationService,
        ILogger logger,
        IShoppingCartOverrideService shoppingCartService,
        IGenericAttributeService genericAttributeService,
        IAddressService addressService,
        AddressSettings addressSettings)
    {
        _branchService = branchService;
        _packNameService = packNameService;
        _multiStoreService = multiStoreService;
        _settingService = settingService;
        _cwFeatureService = cwFeatureService;
        _customerService = customerService;
        _customerActivityService = customerActivityService;
        _localizationService = localizationService;
        _logger = logger;
        _shoppingCartService = shoppingCartService;
        _genericAttributeService = genericAttributeService;
        _addressService = addressService;
        _addressSettings = addressSettings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Gets the list a branch's new packnames go into: its default active list, or its first active list when none is
    /// marked default
    /// </summary>
    /// <param name="branch">Branch</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the list, or null when the branch has no active list
    /// </returns>
    protected virtual async Task<PackNameList> GetDefaultActivePackNameListAsync(Branch branch)
    {
        //a list that is switched off takes no new packnames
        var packNameLists = (await _packNameService.GetPackNameListsByBranchIdAsync(branch.Id)).Where(pnl => pnl.Active).ToList();

        return packNameLists.FirstOrDefault(pnl => pnl.IsDefault) ?? packNameLists.FirstOrDefault();
    }

    /// <summary>
    /// Gets the customer's packname and its list when the list belongs to a branch - the packname that has to stay in
    /// the customer's branch. A packname in a store-wide list (no branch) is in step whatever the customer's branch
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the packname and its list, or nulls when the customer has none in a branch list
    /// </returns>
    protected virtual async Task<(PackName PackName, PackNameList PackNameList)> GetBranchPackNameAsync(Customer customer)
    {
        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);

        if (packName == null)
            return (null, null);

        var packNameList = await _packNameService.GetPackNameListByIdAsync(packName.PackNameListId);

        if (packNameList?.BranchId == null || packNameList.Deleted)
            return (null, null);

        return (packName, packNameList);
    }

    /// <summary>
    /// Builds the packname a customer gets when one is created for them: named after the customer (their e-mail when
    /// they have no name), printing the first name, the customer's gender or "I" when they have none, a random colour;
    /// switched off while the customer's account is not active (a registration waiting for approval or for the e-mail link)
    /// </summary>
    /// <remarks>nop keeps longer names than a packname, and any text as the gender: a registration form may post both</remarks>
    /// <param name="packNameList">The list the packname goes into</param>
    /// <param name="customer">The customer</param>
    /// <returns>The packname, not yet inserted</returns>
    protected virtual PackName BuildPackName(PackNameList packNameList, Customer customer)
    {
        var name = PackNameCustomerNameHelper.GetName(customer.FirstName, customer.LastName, customer.Email, customer.Username);

        return new PackName
        {
            PackNameListId = packNameList.Id,
            Name = name,
            PrintName = CommonHelper.EnsureMaximumLength(customer.FirstName, PackNameCustomerNameHelper.MaximumLength),
            CustomerId = customer.Id,
            Group = false,
            Active = customer.Active,
            Gender = customer.Gender?.Length == 1 ? customer.Gender : MultiStoreServicesDefaults.GenderMixed,
            Colour = $"#{Random.Shared.Next(0x1000000):X6}"
        };
    }

    /// <summary>
    /// Adds a copy of the branch's address to the customer's addresses. The copy is the account's own row (nop's address
    /// pages delete an account's address outright) and carries the customer's name and e-mail, with the branch's name as
    /// the company when the store shows one
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The customer's branch</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the copy, or null when neither the branch nor a parent of it has an address
    /// </returns>
    protected virtual async Task<Address> InsertBranchAddressCopyAsync(Customer customer, Branch branch)
    {
        var branchAddress = await _branchService.GetNearestDefaultShipAddressAsync(branch);

        if (branchAddress == null)
            return null;

        var address = _addressService.CloneAddress(branchAddress);
        address.FirstName = customer.FirstName;
        address.LastName = customer.LastName;

        //a customer without an e-mail keeps the branch's: placement refuses a billing address without a valid one
        if (!string.IsNullOrWhiteSpace(customer.Email))
            address.Email = customer.Email;

        address.Company = _addressSettings.CompanyEnabled ? branch.Name : null;
        address.CreatedOnUtc = DateTime.UtcNow;

        await _addressService.InsertAddressAsync(address);
        await _customerService.InsertCustomerAddressAsync(customer, address);

        return address;
    }

    /// <summary>
    /// Gives a customer who has no address of their own a copy of their branch's address as their billing and shipping
    /// address. The packname checkout bills the ordering customer's own addresses, so an account without one cannot
    /// place an order
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The customer's branch</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task SetCustomerAddressFromBranchAsync(Customer customer, Branch branch)
    {
        //an address typed on the registration form, or added by an admin, is the customer's own and stays theirs
        if ((await _customerService.GetAddressesByCustomerIdAsync(customer.Id)).Any())
            return;

        var address = await InsertBranchAddressCopyAsync(customer, branch);

        if (address == null)
            return;

        customer.BillingAddressId = address.Id;
        customer.ShippingAddressId = address.Id;
        await _customerService.UpdateCustomerAsync(customer);
    }

    /// <summary>
    /// Inserts a packname built for the customer, records a packname created switched off as waiting for the customer's
    /// account (PackNameAccountActivationEventConsumer switches it on), and gives a customer without an address of their
    /// own a copy of the branch's. What was already in the customer's cart goes to the packname as it is inserted
    /// (PackNameCustomerBranchEventConsumer)
    /// </summary>
    /// <param name="packName">The packname built by BuildPackName</param>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The branch of the packname's list</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task InsertCustomerPackNameAsync(PackName packName, Customer customer, Branch branch)
    {
        await _packNameService.InsertPackNameAsync(packName);

        if (!packName.Active)
            await _genericAttributeService.SaveAttributeAsync(customer, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, packName.Id);

        await SetCustomerAddressFromBranchAsync(customer, branch);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Returns the branch's default active packname list, creating one when the branch has no active list
    /// </summary>
    /// <param name="branch">Branch</param>
    /// <param name="nameFrom">Where the name of a created list comes from</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the branch's default active list, or its first active list when none is marked default
    /// </returns>
    public virtual async Task<PackNameList> EnsureDefaultPackNameListAsync(Branch branch, PackNameListNameFrom nameFrom)
    {
        ArgumentNullException.ThrowIfNull(branch);

        //a branch whose lists are all switched off gets a new one
        var packNameList = await GetDefaultActivePackNameListAsync(branch);

        if (packNameList != null)
            return packNameList;

        var allLists = await _packNameService.GetPackNameListsByBranchIdAsync(branch.Id);

        packNameList = new PackNameList
        {
            Name = nameFrom == PackNameListNameFrom.Name ? branch.Name : branch.BranchCode,
            BranchId = branch.Id,
            //a branch has one default list, switched off or not
            IsDefault = !allLists.Any(pnl => pnl.IsDefault),
            StoreId = branch.StoreId,
            CreatedOnUtc = DateTime.UtcNow,
            Active = true
        };

        await _packNameService.InsertPackNameListAsync(packNameList);

        return packNameList;
    }

    /// <summary>
    /// Creates a packname in the list for every customer of the list's branch who has none
    /// </summary>
    /// <param name="packNameList">Packname list</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the number of packnames created; a customer whose name the list already has gets none,
    /// with a warning in the log
    /// </returns>
    public virtual async Task<int> CreatePackNamesForCustomersWithoutOneAsync(PackNameList packNameList)
    {
        ArgumentNullException.ThrowIfNull(packNameList);

        //a list without a branch has no customers to draw from
        if (!packNameList.BranchId.HasValue)
            return 0;

        var branch = await _branchService.GetBranchByIdAsync(packNameList.BranchId.Value);

        if (branch == null)
            return 0;

        var customers = await _multiStoreService.GetCustomersWithoutPackNameByBranchAsync(branch.Id);
        var created = 0;

        foreach (var customer in customers)
        {
            var packName = BuildPackName(packNameList, customer);

            //read after each insert, so two customers of one name in the branch give one packname, not two
            if (await _packNameService.PackNameNameExistsAsync(packNameList.Id, packName.Name))
            {
                await _logger.WarningAsync($"[PackNames] Generate packnames: no packname created for customer {customer.Id}: the list {packNameList.Name} (id {packNameList.Id}) already has a packname named {packName.Name}.");
                continue;
            }

            //the packname and the account's address are saved together: a customer left with a packname and no address
            //would be skipped by the next run, and could not order
            using (var scope = PackNameTransaction.Begin(TimeSpan.FromMinutes(1)))
            {
                await InsertCustomerPackNameAsync(packName, customer, branch);
                scope.Complete();
            }

            created++;
        }

        return created;
    }

    /// <summary>
    /// Applies the store's automation to a branch that has just been created: when the store uses branches as packname
    /// lists, the branch gets its default list
    /// </summary>
    /// <param name="branch">The new branch</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task ProvisionNewBranchAsync(Branch branch)
    {
        ArgumentNullException.ThrowIfNull(branch);

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, branch.StoreId))
            return;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(branch.StoreId);

        if (!storeSettings.UseBranchesAsPackNameList)
            return;

        await EnsureDefaultPackNameListAsync(branch, (PackNameListNameFrom)storeSettings.PackNameListNameFrom);
    }

    /// <summary>
    /// Applies the store's automation to a customer who has just been linked to a branch: when the store uses staff as
    /// packnames and the customer has none, one is created in the branch's default list, which is created when the
    /// branch has none
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branchId">The branch the customer was linked to</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains why no packname was created when the store asks for one but the list already has a
    /// packname of the customer's name; otherwise null
    /// </returns>
    public virtual async Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return null;

        if (!await CreatesPackNameForBranchCustomersAsync(branch.StoreId))
            return null;

        if (await _packNameService.GetPackNameByCustomerIdAsync(customer.Id) != null)
            return null;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(branch.StoreId);
        var packNameList = await EnsureDefaultPackNameListAsync(branch, (PackNameListNameFrom)storeSettings.PackNameListNameFrom);
        var packName = BuildPackName(packNameList, customer);

        //every other insert path refuses a name the list already has; provisioning skips the customer and says why
        if (await _packNameService.PackNameNameExistsAsync(packNameList.Id, packName.Name))
            return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNotCreated"),
                packName.Name, packNameList.Name);

        await InsertCustomerPackNameAsync(packName, customer, branch);

        return null;
    }

    /// <inheritdoc />
    public virtual async Task SetShippingAddressFromBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return;

        var address = await InsertBranchAddressCopyAsync(customer, branch);

        if (address == null)
            return;

        customer.BillingAddressId ??= address.Id;
        customer.ShippingAddressId = address.Id;
        await _customerService.UpdateCustomerAsync(customer);
    }

    /// <summary>
    /// Whether a customer linked to a branch of the store gets a packname: the PackName feature is on and the store uses
    /// staff as packnames
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when ProvisionCustomerBranchAsync creates packnames in the store
    /// </returns>
    public virtual async Task<bool> CreatesPackNameForBranchCustomersAsync(int storeId)
    {
        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId))
            return false;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId);

        return storeSettings.UseStaffAsPackName;
    }

    /// <summary>
    /// Whether the packname a new customer of the branch would get is refused because the branch's default active list
    /// already has one of that name. False when the store creates no packname for branch customers
    /// </summary>
    /// <param name="branchId">The branch the customer is joining</param>
    /// <param name="packNameName">The name the packname would get</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the name is taken
    /// </returns>
    public virtual async Task<bool> NewCustomerPackNameNameExistsAsync(int branchId, string packNameName)
    {
        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted || !await CreatesPackNameForBranchCustomersAsync(branch.StoreId))
            return false;

        //the list ProvisionCustomerBranchAsync puts the packname in; a branch without an active list gets a new, empty one
        var packNameList = await GetDefaultActivePackNameListAsync(branch);

        return packNameList != null && await _packNameService.PackNameNameExistsAsync(packNameList.Id, packNameName);
    }

    public virtual async Task<string> CheckCustomerBranchChangeAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var (packName, packNameList) = await GetBranchPackNameAsync(customer);

        //with the feature off the packname screens are closed: nothing moves, so nothing stops the customer's save
        if (packName == null || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, packNameList.StoreId))
            return null;

        if (branchId <= 0)
            return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNeedsBranch"), packName.Name);

        if (packNameList.BranchId == branchId)
            return null;

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return null;

        //the packname's department, cost centre and subsidies belong to its store, so it cannot follow the customer out
        if (branch.StoreId != packNameList.StoreId)
            return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameOtherStore"), packName.Name, branch.Name);

        //a branch without an active list gets a new, empty one, where the name is free
        var targetList = await GetDefaultActivePackNameListAsync(branch);

        if (targetList == null || !await _packNameService.PackNameNameExistsAsync(targetList.Id, packName.Name, packName.Id))
            return null;

        return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.PackNames.PackName.Field.Name.Exists"), packName.Name, branch.Name);
    }

    public virtual async Task<string> ApplyCustomerBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return null;

        var (packName, packNameList) = await GetBranchPackNameAsync(customer);

        //a customer without a packname may get one (provisioning reads the store's settings and switches; it does nothing
        //for a customer who already has a packname, in a store-wide list for instance)
        if (packName == null)
            return await ProvisionCustomerBranchAsync(customer, branchId);

        if (packNameList.BranchId == branch.Id || packNameList.StoreId != branch.StoreId)
            return null;

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, branch.StoreId))
            return null;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(branch.StoreId);
        var targetList = await EnsureDefaultPackNameListAsync(branch, (PackNameListNameFrom)storeSettings.PackNameListNameFrom);

        packName.PackNameListId = targetList.Id;
        await _packNameService.UpdatePackNameAsync(packName);

        await _customerActivityService.InsertActivityAsync("EditPackName",
            string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.EditPackName"), packName.Name), packName);

        return null;
    }

    public virtual async Task SetCustomerBranchFromPackNameAsync(PackName packName)
    {
        ArgumentNullException.ThrowIfNull(packName);

        if (!packName.IsCustomer || packName.Deleted)
            return;

        var packNameList = await _packNameService.GetPackNameListByIdAsync(packName.PackNameListId);

        if (packNameList?.BranchId is not int branchId)
            return;

        //CustomerBranch is keyed by the customer id; a customer created outside the branch flow has no row yet
        var customerBranch = await _customerService.GetCustomerBranchByIdAsync(packName.CustomerId.Value);

        if (customerBranch == null)
        {
            await _customerService.InsertCustomerBranchAsync(new CustomerBranch
            {
                Id = packName.CustomerId.Value,
                BranchId = branchId,
                LastModifiedDateUtc = DateTime.UtcNow
            });

            return;
        }

        if (customerBranch.BranchId == branchId)
            return;

        customerBranch.BranchId = branchId;
        customerBranch.LastModifiedDateUtc = DateTime.UtcNow;
        await _customerService.UpdateCustomerBranchAsync(customerBranch);
    }

    public virtual async Task SetCustomerBranchesFromPackNameListAsync(PackNameList packNameList)
    {
        ArgumentNullException.ThrowIfNull(packNameList);

        if (packNameList.BranchId == null || packNameList.Deleted)
            return;

        foreach (var packName in await _packNameService.GetPackNamesByListIdAsync(packNameList.Id))
            await SetCustomerBranchFromPackNameAsync(packName);
    }

    public virtual async Task AssignWaitingCartItemsAsync(PackName packName)
    {
        ArgumentNullException.ThrowIfNull(packName);

        if (!packName.IsCustomer || packName.Deleted)
            return;

        var packNameList = await _packNameService.GetPackNameListByIdAsync(packName.PackNameListId);

        if (packNameList == null || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, packNameList.StoreId))
            return;

        var customer = await _customerService.GetCustomerByIdAsync(packName.CustomerId.Value);

        if (customer != null)
            await _shoppingCartService.AssignUnmappedCartItemsAsync(customer, packName.Id, packNameList.StoreId);
    }

    #endregion
}