using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Reports;

/// <summary>
/// A report page: the dashboard's filters, the section(s) drawn as its header, and the grid's search model.
/// </summary>
public record DashboardReportModel : DashboardFilterModel
{
    /// <summary>
    /// The report's action on the report controller, which its filters, grid and export post to.
    /// </summary>
    public string ReportAction { get; set; }

    public string Title { get; set; }

    /// <summary>
    /// The month the report is narrowed to ("yyyy-MM"); null for the whole period.
    /// </summary>
    public string Month { get; set; }

    /// <summary>
    /// The month as text ("July 2026") for its filter chip.
    /// </summary>
    public string MonthLabel { get; set; }

    /// <summary>
    /// The top-level category the Spend by category report lists the products of (0: the products in no
    /// category); null for the list of categories.
    /// </summary>
    public int? CategoryId { get; set; }

    /// <summary>
    /// The category's name for its filter chip.
    /// </summary>
    public string CategoryLabel { get; set; }

    /// <summary>
    /// Only the open orders late to ship (Open orders).
    /// </summary>
    public bool LateOnly { get; set; }

    /// <summary>
    /// Whether the report reads the period. One that does not (Open orders, Subsidy) keeps the period only to return
    /// to the dashboard with it, and offers no period filter.
    /// </summary>
    public bool UsesPeriod { get; set; } = true;

    /// <summary>
    /// The dashboard sections drawn at the top, in page order.
    /// </summary>
    public IList<DashboardReportHeaderModel> Headers { get; set; } = new List<DashboardReportHeaderModel>();

    /// <summary>
    /// Whether the user may open nop's order pages: order numbers are links only then.
    /// </summary>
    public bool CanViewOrders { get; set; }

    public DashboardReportSearchModel SearchModel { get; set; } = new();
}

/// <summary>
/// One dashboard section drawn at the top of a report, with the model and partial the dashboard uses.
/// </summary>
public record DashboardReportHeaderModel
{
    public string SystemName { get; set; }

    public string Title { get; set; }

    public string ViewPath { get; set; }

    public object Model { get; set; }

    /// <summary>
    /// Its width on a large screen (a Bootstrap column class).
    /// </summary>
    public string ColumnClass { get; set; }
}

/// <summary>
/// A report grid's request: the page, and the filters the grid reads from the page's fields.
/// </summary>
public record DashboardReportSearchModel : BaseSearchModel
{
    public int StoreId { get; set; }

    public int BranchId { get; set; }

    public Domain.DashboardPeriod Period { get; set; } = Domain.DashboardPeriod.FinancialYearToDate;

    /// <summary>
    /// "yyyy-MM", or empty for the whole period (Orders).
    /// </summary>
    public string Month { get; set; }

    /// <summary>
    /// The top-level category whose products are listed, 0 for the products in none (Spend by category).
    /// </summary>
    public int? CategoryId { get; set; }

    /// <summary>
    /// Only the orders late to ship (Open orders).
    /// </summary>
    public bool LateOnly { get; set; }
}

#region Orders

/// <summary>
/// One page of the Orders report grid.
/// </summary>
public record DashboardOrderListModel : BasePagedListModel<DashboardOrderRowModel>;

/// <summary>
/// One row of the Orders report grid.
/// </summary>
public record DashboardOrderRowModel : BaseNopModel
{
    public int OrderId { get; set; }

    public string OrderNumber { get; set; }

    public string PlacedOn { get; set; }

    public string For { get; set; }

    public string Site { get; set; }

    public string Status { get; set; }

    /// <summary>
    /// The status badge's AdminLTE colour (warning, info, success, danger).
    /// </summary>
    public string StatusClass { get; set; }

    public string PaymentStatus { get; set; }

    public int Lines { get; set; }

    public string Spend { get; set; }
}

#endregion

#region Sites

/// <summary>
/// One page of the Spend by site report grid.
/// </summary>
public record DashboardSiteListModel : BasePagedListModel<DashboardSiteRowModel>;

/// <summary>
/// One site of the Spend by site report grid.
/// </summary>
public record DashboardSiteRowModel : BaseNopModel
{
    /// <summary>
    /// The branch, which the row's link opens the Orders report for; null for the spend with no site (no link).
    /// </summary>
    public int? BranchId { get; set; }

    public string Name { get; set; }

    public int Orders { get; set; }

    public int Units { get; set; }

    public string Spend { get; set; }

    /// <summary>
    /// The share of the report's spend, as text ("12.5%").
    /// </summary>
    public string Share { get; set; }

    public string AverageOrder { get; set; }
}

#endregion

#region Categories

/// <summary>
/// One page of the Spend by category report grid.
/// </summary>
public record DashboardCategoryListModel : BasePagedListModel<DashboardCategoryRowModel>;

/// <summary>
/// One top-level category of the Spend by category report grid.
/// </summary>
public record DashboardCategoryRowModel : BaseNopModel
{
    /// <summary>
    /// The category its link lists the products of; 0 for the products in no category.
    /// </summary>
    public int CategoryId { get; set; }

    public string Name { get; set; }

    public int Products { get; set; }

    public int Units { get; set; }

    public string Spend { get; set; }

    public string Share { get; set; }
}

/// <summary>
/// One page of a category's products.
/// </summary>
public record DashboardProductListModel : BasePagedListModel<DashboardProductRowModel>;

/// <summary>
/// One product of a category.
/// </summary>
public record DashboardProductRowModel : BaseNopModel
{
    public int ProductId { get; set; }

    public string Name { get; set; }

    public string Sku { get; set; }

    public int Units { get; set; }

    public string Spend { get; set; }

    /// <summary>
    /// The share of the category's spend, as text.
    /// </summary>
    public string Share { get; set; }
}

#endregion

#region Open orders

/// <summary>
/// One page of the Open orders report grid.
/// </summary>
public record DashboardOpenOrderListModel : BasePagedListModel<DashboardOpenOrderRowModel>;

/// <summary>
/// One order of the Open orders report grid.
/// </summary>
public record DashboardOpenOrderRowModel : BaseNopModel
{
    public int OrderId { get; set; }

    public string OrderNumber { get; set; }

    public string PlacedOn { get; set; }

    /// <summary>
    /// Whole days since it was placed.
    /// </summary>
    public int DaysWaiting { get; set; }

    public string For { get; set; }

    public string Site { get; set; }

    public string Status { get; set; }

    /// <summary>
    /// The status badge's AdminLTE colour.
    /// </summary>
    public string StatusClass { get; set; }

    public string ShippingStatus { get; set; }

    public string Spend { get; set; }

    /// <summary>
    /// Late to ship: its badge's word; empty when it is not late.
    /// </summary>
    public string Late { get; set; }
}

#endregion

#region Subsidy

/// <summary>
/// One page of the Subsidy report grid.
/// </summary>
public record DashboardSubsidyListModel : BasePagedListModel<DashboardSubsidyRowModel>;

/// <summary>
/// One packname's subsidy of the Subsidy report grid.
/// </summary>
public record DashboardSubsidyRowModel : BaseNopModel
{
    public string PackName { get; set; }

    public string Site { get; set; }

    public string Subsidy { get; set; }

    /// <summary>
    /// The current ordering period, as text ("1/07/2026 – 30/06/2027").
    /// </summary>
    public string Period { get; set; }

    public string Allocated { get; set; }

    public string Used { get; set; }

    public string Remaining { get; set; }

    /// <summary>
    /// The share used, as text ("62.5%"); empty when no credit was given.
    /// </summary>
    public string PercentUsed { get; set; }
}

#endregion
