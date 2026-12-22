using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// Prepares CW's fields of the storefront registration form from what the store offers
/// (ISelfRegistrationService.GetOptionsAsync)
/// </summary>
public class SelfRegistrationModelFactory : ISelfRegistrationModelFactory
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ILocalizationService _localizationService;
    protected readonly ISelfRegistrationService _selfRegistrationService;

    #endregion

    #region Ctor

    public SelfRegistrationModelFactory(IBranchService branchService,
        ILocalizationService localizationService,
        ISelfRegistrationService selfRegistrationService)
    {
        _branchService = branchService;
        _localizationService = localizationService;
        _selfRegistrationService = selfRegistrationService;
    }

    #endregion

    #region Methods

    public virtual async Task<SelfRegistrationFormModel> PrepareSelfRegistrationFormModelAsync(int storeId, SelfRegistrationChoice posted)
    {
        var options = await _selfRegistrationService.GetOptionsAsync(storeId);

        if (!options.IsOffered)
            return null;

        var model = new SelfRegistrationModel
        {
            BranchId = posted?.BranchId ?? 0,
            DepartmentId = posted?.DepartmentId ?? 0,
            SubsidyId = posted?.SubsidyId ?? 0,
            DepartmentMode = options.Department,
            SubsidyMode = options.Subsidy
        };

        //each branch under its parents' names, so two branches of one name under different head offices can be told apart
        var allBranches = await _branchService.GetAllBranchesByStoreIdAsync(storeId);
        var branchItems = new List<SelectListItem>();

        foreach (var branch in options.Branches)
            branchItems.Add(new SelectListItem
            {
                Value = branch.Id.ToString(),
                Text = await _branchService.GetFormattedBreadCrumbAsync(storeId, branch, allBranches, ">")
            });

        model.AvailableBranches.Add(new SelectListItem { Value = "0", Text = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Branch.Select") });

        foreach (var item in branchItems.OrderBy(item => item.Text, StringComparer.CurrentCultureIgnoreCase))
            model.AvailableBranches.Add(item);

        if (options.Department != RegistrationFieldMode.Hidden)
        {
            model.AvailableDepartments.Add(new SelectListItem
            {
                Value = "0",
                Text = await _localizationService.GetResourceAsync(options.Department == RegistrationFieldMode.Required
                    ? "Plugins.CW.Core.Registration.Department.Select"
                    : "Plugins.CW.Core.Registration.Department.None")
            });

            foreach (var department in options.Departments.OrderBy(department => department.Name, StringComparer.CurrentCultureIgnoreCase))
                model.AvailableDepartments.Add(new SelectListItem { Value = department.Id.ToString(), Text = department.Name });
        }

        foreach (var subsidy in options.Subsidies)
            model.AvailableSubsidies.Add(new SelfRegistrationSubsidyModel { Id = subsidy.Id, Name = subsidy.Name, Description = subsidy.Description });

        return new SelfRegistrationFormModel { CWRegistration = model };
    }

    #endregion
}
