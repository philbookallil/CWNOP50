using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Models;

/// <summary>
/// The filters the dashboard and its reports share: the store, the site and the period.
/// </summary>
public record DashboardFilterModel : BaseNopModel
{
    /// <summary>
    /// Whether the user has a store to see; the page shows a notice otherwise.
    /// </summary>
    public bool HasStore { get; set; }

    /// <summary>
    /// Whether the store picker is shown.
    /// </summary>
    public bool CanPickStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Dashboard.Filter.Store")]
    public int StoreId { get; set; }

    public IList<SelectListItem> AvailableStores { get; set; } = new List<SelectListItem>();

    [NopResourceDisplayName("Plugins.CW.Dashboard.Filter.Branch")]
    public int BranchId { get; set; }

    public IList<SelectListItem> AvailableBranches { get; set; } = new List<SelectListItem>();

    [NopResourceDisplayName("Plugins.CW.Dashboard.Filter.Period")]
    public DashboardPeriod Period { get; set; } = DashboardPeriod.FinancialYearToDate;

    public IList<SelectListItem> AvailablePeriods { get; set; } = new List<SelectListItem>();
}

/// <summary>
/// The dashboard page: its filters and the sections it shows.
/// </summary>
public record DashboardModel : DashboardFilterModel
{
    /// <summary>
    /// The sections shown, in page order.
    /// </summary>
    public IList<DashboardSectionModel> Sections { get; set; } = new List<DashboardSectionModel>();

    /// <summary>
    /// How many sections the user has hidden here; the page offers to show them again.
    /// </summary>
    public int HiddenSectionCount { get; set; }
}

/// <summary>
/// One section of the dashboard page, as this user sees it.
/// </summary>
public record DashboardSectionModel
{
    public string SystemName { get; set; }

    public string Title { get; set; }

    public bool Collapsed { get; set; }

    public bool CanCollapse { get; set; }

    public bool CanHide { get; set; }

    /// <summary>
    /// The report the section opens (its action on the report controller); null when it has none.
    /// </summary>
    public string ReportAction { get; set; }
}
