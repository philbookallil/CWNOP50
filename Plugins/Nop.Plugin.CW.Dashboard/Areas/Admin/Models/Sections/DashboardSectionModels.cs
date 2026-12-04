namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;

// The models of the dashboard's sections. Amounts arrive formatted in the primary store currency; the charts take
// the raw values for geometry and the formatted ones for their labels and tooltips.

/// <summary>
/// A headline figure: Invoiced spend, Open orders, Employees.
/// </summary>
public record DashboardTileModel
{
    public string IconClass { get; set; }

    /// <summary>
    /// The figure, formatted.
    /// </summary>
    public string Value { get; set; }

    /// <summary>
    /// One line under the figure (the order count, the delayed count).
    /// </summary>
    public string Caption { get; set; }

    /// <summary>
    /// The tile's accent: <c>primary</c>, <c>success</c> or <c>info</c> (AdminLTE colour names).
    /// </summary>
    public string Accent { get; set; }
}

/// <summary>
/// Spend per month: a single series.
/// </summary>
public record DashboardMonthlySpendModel
{
    public IList<string> Labels { get; set; } = new List<string>();

    public IList<decimal> Values { get; set; } = new List<decimal>();

    public IList<string> FormattedValues { get; set; } = new List<string>();

    /// <summary>
    /// Each month as "yyyy-MM", for a click to open the Orders report narrowed to it.
    /// </summary>
    public IList<string> MonthKeys { get; set; } = new List<string>();

    /// <summary>
    /// Whether any month has spend; an empty period shows a line of text instead of a flat chart.
    /// </summary>
    public bool HasData { get; set; }
}

/// <summary>
/// A breakdown of spend: by site (bars) or by category (doughnut).
/// </summary>
public record DashboardShareChartModel
{
    public IList<DashboardShareItemModel> Items { get; set; } = new List<DashboardShareItemModel>();

    public string FormattedTotal { get; set; }

    public bool HasData => Items.Count > 0;
}

/// <summary>
/// One slice of a breakdown.
/// </summary>
public record DashboardShareItemModel
{
    /// <summary>
    /// The branch or category the slice stands for, which a click filters a report by; null for "Other".
    /// </summary>
    public int? Id { get; set; }

    public string Name { get; set; }

    public decimal Amount { get; set; }

    public string FormattedAmount { get; set; }

    /// <summary>
    /// Share of the total, 0–100, rounded to a whole percent.
    /// </summary>
    public int Percent { get; set; }

    /// <summary>
    /// Bar length relative to the largest slice, 0–100 (site bars).
    /// </summary>
    public decimal BarPercent { get; set; }

    /// <summary>
    /// Whether this is the "Other" slice: the rest folded together, and spend with no site or category.
    /// </summary>
    public bool IsOther { get; set; }
}

/// <summary>
/// The attention bar: orders late to ship.
/// </summary>
public record DashboardAttentionModel
{
    public int DelayedOrders { get; set; }

    public int DelayedOrderDays { get; set; }
}

/// <summary>
/// Subsidy credit of the current ordering periods.
/// </summary>
public record DashboardSubsidyModel
{
    public bool HasData { get; set; }

    public string Allocated { get; set; }

    public string Used { get; set; }

    public string Remaining { get; set; }

    /// <summary>
    /// Credit used as a share of credit given, 0–100.
    /// </summary>
    public int PercentUsed { get; set; }

    public int PackNames { get; set; }
}

/// <summary>
/// The latest orders.
/// </summary>
public record DashboardLatestOrdersModel
{
    public IList<DashboardLatestOrderRowModel> Rows { get; set; } = new List<DashboardLatestOrderRowModel>();

    /// <summary>
    /// Whether the user may open nop's order pages (a store manager may not): the links are drawn only then.
    /// </summary>
    public bool CanViewOrders { get; set; }
}

/// <summary>
/// One of the latest orders.
/// </summary>
public record DashboardLatestOrderRowModel
{
    public string OrderNumber { get; set; }

    public int OrderId { get; set; }

    /// <summary>
    /// The packname (with "+N" for more), else the customer.
    /// </summary>
    public string For { get; set; }

    public string Site { get; set; }

    public string Total { get; set; }

    public string Status { get; set; }

    /// <summary>
    /// The status badge's AdminLTE colour: <c>warning</c>, <c>info</c>, <c>success</c> or <c>danger</c>.
    /// </summary>
    public string StatusClass { get; set; }

    public string CreatedOn { get; set; }
}
