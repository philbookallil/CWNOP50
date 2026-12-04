namespace Nop.Plugin.CW.Dashboard.Services.Queries;

// The dashboard's figures. Classes with setters, not records: the SQL results are mapped onto them by column name.
// Amounts are excl. tax in the primary store currency, rounded to cents (subsidy amounts as the views give them).

/// <summary>
/// Spend and order count of a period.
/// </summary>
public class DashboardTotals
{
    public decimal Spend { get; set; }

    public int OrderCount { get; set; }
}

/// <summary>
/// Spend of one local month.
/// </summary>
public class DashboardMonthAmount
{
    public int Year { get; set; }

    public int Month { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>
/// One slice of spend: a branch or a top-level category.
/// </summary>
public class DashboardShare
{
    /// <summary>
    /// The branch or category; null for spend that has none (a plain order of a customer with no branch, a
    /// product in no category).
    /// </summary>
    public int? Id { get; set; }

    public string Name { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>
/// Orders still open, and those of them that are late to ship.
/// </summary>
public class DashboardOrderAlerts
{
    /// <summary>
    /// Orders pending or processing.
    /// </summary>
    public int OpenOrders { get; set; }

    /// <summary>
    /// Open orders not yet (fully) shipped this many days after they were placed
    /// (<see cref="Settings.DashboardSettings.DelayedOrderDays"/>).
    /// </summary>
    public int DelayedOrders { get; set; }
}

/// <summary>
/// The subsidy credit of the packnames in scope, for their current ordering periods.
/// </summary>
public class DashboardSubsidyOverview
{
    /// <summary>
    /// Credit given: global credit and product-group credit, with top-ups.
    /// </summary>
    public decimal Allocated { get; set; }

    /// <summary>
    /// Credit used, net of what returns gave back.
    /// </summary>
    public decimal Used { get; set; }

    /// <summary>
    /// Packnames with at least one subsidy in its ordering period.
    /// </summary>
    public int PackNames { get; set; }

    public decimal Remaining => Allocated - Used;
}

/// <summary>
/// One order: of the latest orders, or a row of the Orders report.
/// </summary>
public class DashboardOrderRow
{
    public int OrderId { get; set; }

    public string CustomOrderNumber { get; set; }

    public DateTime CreatedOnUtc { get; set; }

    public int OrderStatusId { get; set; }

    public int PaymentStatusId { get; set; }

    /// <summary>
    /// The order's spend in scope (with a branch filter: that branch's lines only).
    /// </summary>
    public decimal Spend { get; set; }

    /// <summary>
    /// The order's counted lines in scope.
    /// </summary>
    public int Lines { get; set; }

    /// <summary>
    /// The customer who placed it: full name, else e-mail.
    /// </summary>
    public string CustomerName { get; set; }

    /// <summary>
    /// The first packname on the order (by name); null for a plain order.
    /// </summary>
    public string PackName { get; set; }

    /// <summary>
    /// How many packnames the order is for.
    /// </summary>
    public int PackNameCount { get; set; }

    /// <summary>
    /// The first branch of the order's lines in scope (by name); null when none.
    /// </summary>
    public string Branch { get; set; }

    /// <summary>
    /// How many branches the order's lines in scope go to.
    /// </summary>
    public int BranchCount { get; set; }
}

/// <summary>
/// A row of a grouped report: its spend, and the spend and row count of the whole report.
/// </summary>
public abstract class DashboardGroupRow : IDashboardPagedRow
{
    public int Units { get; set; }

    public decimal Spend { get; set; }

    /// <summary>
    /// The spend of every row of the report (each rounded to cents), for the row's share.
    /// </summary>
    public decimal TotalSpend { get; set; }

    /// <summary>
    /// How many rows the report has, whatever the page.
    /// </summary>
    public int TotalRows { get; set; }

    /// <summary>
    /// The row's share of the report's spend, 0–100, rounded to one decimal.
    /// </summary>
    public decimal Share => TotalSpend > 0 ? Math.Round(Spend * 100 / TotalSpend, 1, MidpointRounding.AwayFromZero) : 0;
}

/// <summary>
/// A site of the Spend by site report.
/// </summary>
public class DashboardSiteRow : DashboardGroupRow
{
    /// <summary>
    /// The branch; null for the spend that has none.
    /// </summary>
    public int? BranchId { get; set; }

    public string Name { get; set; }

    /// <summary>
    /// Orders with a line of this site (an order of two sites counts under both).
    /// </summary>
    public int Orders { get; set; }

    /// <summary>
    /// The site's spend per order.
    /// </summary>
    public decimal AverageOrder => Orders > 0 ? Math.Round(Spend / Orders, 2, MidpointRounding.AwayFromZero) : 0;
}

/// <summary>
/// A top-level category of the Spend by category report.
/// </summary>
public class DashboardCategoryRow : DashboardGroupRow
{
    /// <summary>
    /// The top-level category; null for the products in none.
    /// </summary>
    public int? CategoryId { get; set; }

    public string Name { get; set; }

    /// <summary>
    /// Distinct products bought under it.
    /// </summary>
    public int Products { get; set; }
}

/// <summary>
/// A product of one category in the Spend by category report.
/// </summary>
public class DashboardProductRow : DashboardGroupRow
{
    public int ProductId { get; set; }

    public string Name { get; set; }

    public string Sku { get; set; }
}

/// <summary>
/// A row of a report paged in SQL, which carries how many rows the report has.
/// </summary>
public interface IDashboardPagedRow
{
    /// <summary>
    /// How many rows the report has, whatever the page.
    /// </summary>
    int TotalRows { get; }
}

/// <summary>
/// An order of the Open orders report.
/// </summary>
public class DashboardOpenOrderRow : DashboardOrderRow, IDashboardPagedRow
{
    public int ShippingStatusId { get; set; }

    /// <summary>
    /// Not shipped, or partly shipped, after the store's threshold.
    /// </summary>
    public bool Late { get; set; }

    public int TotalRows { get; set; }
}

/// <summary>
/// A packname's subsidy in its ordering period, for the Subsidy report.
/// </summary>
public class DashboardSubsidyRow : IDashboardPagedRow
{
    public int PackNameId { get; set; }

    public string PackName { get; set; }

    /// <summary>
    /// The branch of the packname's list; null when the list has none.
    /// </summary>
    public int? BranchId { get; set; }

    public string Branch { get; set; }

    public int SubsidyId { get; set; }

    public string SubsidyName { get; set; }

    /// <summary>
    /// The first day of the current ordering period (store-local date).
    /// </summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>
    /// The last day of the current ordering period (store-local date).
    /// </summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>
    /// Credit given: the subsidy's and its product groups', top-ups included.
    /// </summary>
    public decimal Allocated { get; set; }

    /// <summary>
    /// Credit used in the period, net of returns.
    /// </summary>
    public decimal Used { get; set; }

    public int TotalRows { get; set; }

    public decimal Remaining => Allocated - Used;

    /// <summary>
    /// The share of the credit used, 0–100 to one decimal (more than 100 is possible after a reduction); null when no
    /// credit was given.
    /// </summary>
    public decimal? PercentUsed => Allocated > 0 ? Math.Round(Used * 100 / Allocated, 1, MidpointRounding.AwayFromZero) : null;
}
