using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Models;

/// <summary>
/// The dashboard settings page, for the active store scope.
/// </summary>
public record DashboardSettingsModel : BaseNopModel, ISettingsModel
{
    /// <inheritdoc />
    public int ActiveStoreScopeConfiguration { get; set; }

    [NopResourceDisplayName("Plugins.CW.Dashboard.Fields.Sections")]
    public IList<DashboardSectionSettingModel> Sections { get; set; } = new List<DashboardSectionSettingModel>();

    public bool Sections_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Dashboard.Fields.FinancialYearStartMonth")]
    public int FinancialYearStartMonth { get; set; }

    public bool FinancialYearStartMonth_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Dashboard.Fields.DelayedOrderDays")]
    public int DelayedOrderDays { get; set; }

    public bool DelayedOrderDays_OverrideForStore { get; set; }

    public IList<SelectListItem> AvailableStates { get; set; } = new List<SelectListItem>();

    public IList<SelectListItem> AvailableMonths { get; set; } = new List<SelectListItem>();
}

/// <summary>
/// One row of the settings page's section table.
/// </summary>
public record DashboardSectionSettingModel
{
    public string SystemName { get; set; }

    public string Title { get; set; }

    public bool Enabled { get; set; }

    public DashboardSectionState DefaultState { get; set; }
}
