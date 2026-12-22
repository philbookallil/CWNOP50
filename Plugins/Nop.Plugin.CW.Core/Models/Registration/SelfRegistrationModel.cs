using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// CW's fields of the storefront registration form
/// </summary>
public record SelfRegistrationModel : BaseNopModel
{
    [NopResourceDisplayName("Plugins.CW.Core.Registration.Branch")]
    public int BranchId { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Registration.Department")]
    public int DepartmentId { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Registration.Subsidy")]
    public int SubsidyId { get; set; }

    public RegistrationFieldMode DepartmentMode { get; set; }

    public RegistrationFieldMode SubsidyMode { get; set; }

    public IList<SelectListItem> AvailableBranches { get; set; } = [];

    public IList<SelectListItem> AvailableDepartments { get; set; } = [];

    public IList<SelfRegistrationSubsidyModel> AvailableSubsidies { get; set; } = [];
}
