using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data.Mapping;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Subsidies.Views;

namespace Nop.Plugin.CW.Dashboard.Services.Queries;

/// <summary>
/// The SQL behind the dashboard's figures (SQL Server 2016 SP1 and later, like CW.Core's own views).
/// </summary>
/// <remarks>
/// <para>
/// <b>What a spend line is.</b> Every spend figure sums the same lines, so the tile, the monthly chart and both
/// breakdowns add up to one total. A line is an order item of an order in the store that is not deleted, not
/// cancelled and not refunded or voided. Its spend is its price excl. tax plus its share, by value, of the order's
/// shipping excl. tax less the order's subtotal discount. That is what the organisation spent, before subsidy and
/// store credit, which only say who paid. An exchange's replacement line (an item a
/// <c>ReturnRequestItem</c> records as its <c>OrderItemId</c>) is not new spend and is left out, from the lines and
/// from the order value the shipping is shared over.
/// </para>
/// <para>
/// <b>Which branch a line belongs to.</b> The branch snapshot taken when a packname order was placed
/// (<c>PackNameOrderItem.BranchId</c>); for a plain order, the customer's current branch
/// (<c>CustomerBranch</c>). A packname order can span branches, which is why branch is a property of the line.
/// </para>
/// <para>
/// Parameters: <c>@storeId</c>, <c>@branchId</c> (0 = every branch), and per query those named on it.
/// </para>
/// </remarks>
internal static class DashboardSql
{
    #region Table names

    private static readonly string OrderTable = Name<Order>();
    private static readonly string OrderItemTable = Name<OrderItem>();
    private static readonly string CustomerTable = Name<Customer>();
    private static readonly string CategoryTable = Name<Category>();
    private static readonly string ProductTable = Name<Product>();
    private static readonly string ProductCategoryTable = Name<ProductCategory>();
    private static readonly string PackNameOrderItemTable = Name<PackNameOrderItem>();
    private static readonly string CustomerBranchTable = Name<CustomerBranch>();
    private static readonly string ReturnRequestItemTable = Name<ReturnRequestItem>();
    private static readonly string BranchTable = Name<Branch>();
    private static readonly string PackNameTable = Name<PackName>();
    private static readonly string PackNameListTable = Name<PackNameList>();
    private static readonly string SubsidyCreditView = Name<SubsidyPackNameCredit>();
    private static readonly string ProductGroupCreditView = Name<ProductGroupPackNameCredit>();
    private static readonly string SubsidyStoreSettingView = Name<StoreSubsidyVariationSetting>();

    private static string Name<T>() => $"[{NameCompatibilityManager.GetTableName(typeof(T))}]";

    #endregion

    #region Fragments

    /// <summary>
    /// The orders that count (alias <c>o</c>): in the store, not deleted, not cancelled (40), not refunded (40)
    /// or voided (50).
    /// </summary>
    private static readonly string CountedOrder =
        "o.StoreId = @storeId AND o.Deleted = 0 AND o.OrderStatusId <> 40 AND o.PaymentStatusId NOT IN (40, 50)";

    /// <summary>
    /// Whether an order item (by its id expression) is an exchange replacement.
    /// </summary>
    private static string IsReplacement(string orderItemId) =>
        $"EXISTS (SELECT 1 FROM {ReturnRequestItemTable} rri WHERE rri.OrderItemId = {orderItemId})";

    /// <summary>
    /// The branch of an order item (aliases: order <c>o</c>, the item's packname snapshot <paramref name="pnoi"/>).
    /// </summary>
    private static string LineBranch(string pnoi) =>
        $"COALESCE(NULLIF({pnoi}.BranchId, 0), (SELECT cb.BranchId FROM {CustomerBranchTable} cb WHERE cb.Id = o.CustomerId))";

    /// <summary>
    /// The order (alias <c>o</c>) has a counted line in the branch filter.
    /// </summary>
    private static string OrderInBranch =>
        $@"(@branchId = 0 OR EXISTS (
            SELECT 1 FROM {OrderItemTable} boi
            LEFT JOIN {PackNameOrderItemTable} bpn ON bpn.OrderItemId = boi.Id
            WHERE boi.OrderId = o.Id AND NOT {IsReplacement("boi.Id")}
              AND {LineBranch("bpn")} = @branchId))";

    /// <summary>
    /// The CTEs <c>Lines</c> (every counted line of the orders <paramref name="orderFilter"/> picks, with its
    /// spend and branch) and <c>Scoped</c> (those in the branch filter).
    /// </summary>
    /// <param name="orderFilter">A condition on the order (alias <c>o</c>)</param>
    private static string LineCtes(string orderFilter) =>
        $@"Lines AS (
            SELECT o.Id AS OrderId, o.CreatedOnUtc, oi.ProductId, oi.Quantity,
                   {LineBranch("pnoi")} AS BranchId,
                   -- decimal(38, 12): the share is a division, and at the columns' own scale the shares of an
                   -- order lose a cent between them. Each figure is rounded to cents once, when it is summed.
                   CAST(oi.PriceExclTax AS decimal(38, 12))
                   + CASE WHEN g.Goods > 0
                          THEN CAST(o.OrderShippingExclTax - o.OrderSubTotalDiscountExclTax AS decimal(38, 12)) * oi.PriceExclTax / g.Goods
                          ELSE 0 END AS Spend
            FROM {OrderTable} o
            INNER JOIN {OrderItemTable} oi ON oi.OrderId = o.Id
            LEFT JOIN {PackNameOrderItemTable} pnoi ON pnoi.OrderItemId = oi.Id
            CROSS APPLY (
                SELECT SUM(goi.PriceExclTax) AS Goods
                FROM {OrderItemTable} goi
                WHERE goi.OrderId = o.Id AND NOT {IsReplacement("goi.Id")}
            ) g
            WHERE {CountedOrder} AND ({orderFilter}) AND NOT {IsReplacement("oi.Id")}
        ),
        Scoped AS (
            SELECT * FROM Lines WHERE @branchId = 0 OR BranchId = @branchId
        )";

    /// <summary>
    /// Orders placed in the period: <c>@fromUtc</c> inclusive to <c>@toUtc</c> exclusive.
    /// </summary>
    private const string InPeriod = "o.CreatedOnUtc >= @fromUtc AND o.CreatedOnUtc < @toUtc";

    /// <summary>
    /// The CTE <c>Tree</c>: every live category with the top-level category it sits under (a category under a
    /// deleted parent is in no tree). Declare it first: it is recursive.
    /// </summary>
    private static string CategoryTree =>
        $@"Tree AS (
            SELECT c.Id, c.Id AS RootId
            FROM {CategoryTable} c
            WHERE c.ParentCategoryId = 0 AND c.Deleted = 0
            UNION ALL
            SELECT c.Id, t.RootId
            FROM {CategoryTable} c
            INNER JOIN Tree t ON c.ParentCategoryId = t.Id
            WHERE c.Deleted = 0
        )";

    /// <summary>
    /// The CTE <c>Categorised</c>: every line of <c>Scoped</c> with its top-level category (<c>RootId</c>), the root
    /// of the product's first category by display order, deleted categories skipped; null for a product in none.
    /// </summary>
    private static string CategorisedLines =>
        $@"Categorised AS (
            SELECT s.OrderId, s.ProductId, s.Quantity, s.Spend, t.RootId
            FROM Scoped s
            OUTER APPLY (
                SELECT TOP 1 pcm.CategoryId
                FROM {ProductCategoryTable} pcm
                INNER JOIN {CategoryTable} c ON c.Id = pcm.CategoryId AND c.Deleted = 0
                WHERE pcm.ProductId = s.ProductId
                ORDER BY pcm.DisplayOrder, pcm.Id
            ) fc
            LEFT JOIN Tree t ON t.Id = fc.CategoryId
        )";

    /// <summary>
    /// A page of a grouped report: <c>@skip</c> rows skipped, at most <c>@take</c>.
    /// </summary>
    private const string Page = "OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY";

    /// <summary>
    /// An open order (alias <c>o</c>): in the store, not deleted, pending (10) or processing (20).
    /// </summary>
    private const string OpenOrder = "o.StoreId = @storeId AND o.Deleted = 0 AND o.OrderStatusId IN (10, 20)";

    /// <summary>
    /// An open order (alias <c>o</c>) is late to ship: not shipped (20) or partly shipped (25), and placed before
    /// <c>@delayedBeforeUtc</c>.
    /// </summary>
    private const string LateToShip = "o.ShippingStatusId IN (20, 25) AND o.CreatedOnUtc < @delayedBeforeUtc";

    /// <summary>
    /// The columns of an order row besides the order's own: its customer, packnames and sites in scope. Needs
    /// <see cref="OrderDetailJoins"/>.
    /// </summary>
    private const string OrderDetailColumns =
        @"COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(c.FirstName, ' ', c.LastName))), ''), c.Email) AS CustomerName,
               pn.PackName, COALESCE(pn.PackNameCount, 0) AS PackNameCount,
               br.Branch, COALESCE(br.BranchCount, 0) AS BranchCount";

    /// <summary>
    /// The joins behind <see cref="OrderDetailColumns"/>, for the order <c>o</c> and the CTE <c>Scoped</c>.
    /// </summary>
    private static string OrderDetailJoins =>
        $@"INNER JOIN {CustomerTable} c ON c.Id = o.CustomerId
        OUTER APPLY (
            SELECT MIN(p.PackName) AS PackName, COUNT(DISTINCT p.PackNameId) AS PackNameCount
            FROM {OrderItemTable} poi
            INNER JOIN {PackNameOrderItemTable} p ON p.OrderItemId = poi.Id
            WHERE poi.OrderId = o.Id
        ) pn
        OUTER APPLY (
            SELECT MIN(b.Name) AS Branch, COUNT(DISTINCT b.Id) AS BranchCount
            FROM Scoped s
            INNER JOIN {BranchTable} b ON b.Id = s.BranchId
            WHERE s.OrderId = o.Id
        ) br";

    /// <summary>
    /// The CTE <c>InScope</c>: the packnames in the store's live lists, with a branch filter those of that branch's
    /// lists, with their list's branch.
    /// </summary>
    private static string PackNamesInScope =>
        $@"InScope AS (
            SELECT pn.Id, pn.Name, l.BranchId
            FROM {PackNameTable} pn
            INNER JOIN {PackNameListTable} l ON l.Id = pn.PackNameListId
            WHERE l.StoreId = @storeId AND l.Deleted = 0 AND pn.Deleted = 0
              AND (@branchId = 0 OR l.BranchId = @branchId)
        )";

    #endregion

    #region Queries

    /// <summary>
    /// Spend and order count of the period. Parameters: <c>@fromUtc</c>, <c>@toUtc</c>.
    /// </summary>
    public static string Totals =>
        $@"WITH {LineCtes(InPeriod)}
        SELECT ROUND(COALESCE(SUM(Spend), 0), 2) AS Spend, COUNT(DISTINCT OrderId) AS OrderCount
        FROM Scoped";

    /// <summary>
    /// Spend per month in the store's time zone. Parameters: <c>@fromUtc</c>, <c>@toUtc</c>, <c>@timeZoneId</c>
    /// (a Windows time zone id, as SQL Server's AT TIME ZONE takes it).
    /// </summary>
    public static string MonthlySpend =>
        $@"WITH {LineCtes(InPeriod)}
        SELECT YEAR(l.LocalTime) AS [Year], MONTH(l.LocalTime) AS [Month], ROUND(SUM(s.Spend), 2) AS Amount
        FROM Scoped s
        CROSS APPLY (SELECT CAST(s.CreatedOnUtc AT TIME ZONE 'UTC' AT TIME ZONE @timeZoneId AS datetime2) AS LocalTime) l
        GROUP BY YEAR(l.LocalTime), MONTH(l.LocalTime)";

    /// <summary>
    /// Spend per branch (null for lines with no branch). Parameters: <c>@fromUtc</c>, <c>@toUtc</c>.
    /// </summary>
    public static string SpendByBranch =>
        $@"WITH {LineCtes(InPeriod)}
        SELECT s.BranchId AS Id, b.Name, ROUND(SUM(s.Spend), 2) AS Amount
        FROM Scoped s
        LEFT JOIN {BranchTable} b ON b.Id = s.BranchId
        GROUP BY s.BranchId, b.Name";

    /// <summary>
    /// Spend per top-level category: a product counts under the root of its first category (by display order,
    /// deleted categories skipped); null for a product in none, or under a deleted parent. Parameters:
    /// <c>@fromUtc</c>, <c>@toUtc</c>.
    /// </summary>
    public static string SpendByCategory =>
        $@"WITH {CategoryTree}, {LineCtes(InPeriod)}, {CategorisedLines}
        SELECT cl.RootId AS Id, rc.Name, ROUND(SUM(cl.Spend), 2) AS Amount
        FROM Categorised cl
        LEFT JOIN {CategoryTable} rc ON rc.Id = cl.RootId
        GROUP BY cl.RootId, rc.Name";

    /// <summary>
    /// Open orders (pending 10, processing 20), and those not shipped (20) or partly shipped (25) and placed
    /// before <c>@delayedBeforeUtc</c>. Not bound to the period: an open order is open now.
    /// </summary>
    public static string OrderAlerts =>
        $@"SELECT
            COUNT(*) AS OpenOrders,
            COALESCE(SUM(CASE WHEN {LateToShip} THEN 1 ELSE 0 END), 0) AS DelayedOrders
        FROM {OrderTable} o
        WHERE {OpenOrder} AND {OrderInBranch}";

    /// <summary>
    /// Active packnames that stand for one person (group packnames left out), in the store's live lists; with a
    /// branch filter, in that branch's lists.
    /// </summary>
    public static string EmployeeCount =>
        $@"SELECT COUNT(*)
        FROM {PackNameTable} pn
        INNER JOIN {PackNameListTable} l ON l.Id = pn.PackNameListId
        WHERE l.StoreId = @storeId AND l.Deleted = 0
          AND pn.Deleted = 0 AND pn.Active = 1 AND pn.[Group] = 0
          AND (@branchId = 0 OR l.BranchId = @branchId)";

    /// <summary>
    /// Subsidy credit given and used, for the packnames in scope, in their current ordering periods (both views
    /// hold only assignments in their ordering period, net of returns).
    /// </summary>
    public static string SubsidyOverview =>
        $@"WITH {PackNamesInScope},
        Credit AS (
            SELECT v.PackNameId, v.Credit + v.CreditTopup AS Allocated, v.UsedCredit + v.UsedCreditTopup AS Used
            FROM {SubsidyCreditView} v
            WHERE v.PackNameId IN (SELECT Id FROM InScope)
            UNION ALL
            SELECT v.PackNameId, v.Credit + v.CreditTopup, v.UsedCredit + v.UsedCreditTopup
            FROM {ProductGroupCreditView} v
            WHERE v.PackNameId IN (SELECT Id FROM InScope)
        )
        SELECT COALESCE(SUM(Allocated), 0) AS Allocated, COALESCE(SUM(Used), 0) AS Used,
               COUNT(DISTINCT PackNameId) AS PackNames
        FROM Credit";

    /// <summary>
    /// One row per order of <c>Scoped</c> (the CTEs must be declared before it): the order's spend and lines in
    /// scope, its customer, packnames and sites. The caller adds the ORDER BY and any paging.
    /// </summary>
    private static string OrderRows =>
        $@"SELECT o.Id AS OrderId, o.CustomOrderNumber, o.CreatedOnUtc, o.OrderStatusId, o.PaymentStatusId,
               x.Spend, x.Lines,
               {OrderDetailColumns}
        FROM (SELECT OrderId, ROUND(SUM(Spend), 2) AS Spend, COUNT(*) AS Lines FROM Scoped GROUP BY OrderId) x
        INNER JOIN {OrderTable} o ON o.Id = x.OrderId
        {OrderDetailJoins}";

    /// <summary>
    /// The latest orders with a counted line in scope, newest first, whatever the period. Parameter:
    /// <c>@count</c>.
    /// </summary>
    public static string LatestOrders =>
        $@"WITH Recent AS (
            SELECT TOP (@count) o.Id
            FROM {OrderTable} o
            WHERE {CountedOrder} AND {OrderInBranch}
              AND EXISTS (SELECT 1 FROM {OrderItemTable} roi WHERE roi.OrderId = o.Id AND NOT {IsReplacement("roi.Id")})
            ORDER BY o.CreatedOnUtc DESC, o.Id DESC
        ),
        {LineCtes("o.Id IN (SELECT Id FROM Recent)")}
        {OrderRows}
        ORDER BY o.CreatedOnUtc DESC, o.Id DESC";

    /// <summary>
    /// One page of the Orders report: the orders of the period with a counted line in scope, newest first.
    /// Parameters: <c>@fromUtc</c>, <c>@toUtc</c>, <c>@skip</c>, <c>@take</c>. Its count is <see cref="Totals"/>'
    /// <c>OrderCount</c>, so the report and the Invoiced spend tile count the same orders.
    /// </summary>
    public static string OrdersPage =>
        $@"WITH {LineCtes(InPeriod)}
        {OrderRows}
        ORDER BY o.CreatedOnUtc DESC, o.Id DESC
        {Page}";

    // The grouped reports below carry on every row the spend of all their rows (TotalSpend, for the share) and how
    // many rows there are (TotalRows, for paging), so one statement serves a page. Each row's spend is rounded to
    // cents on its own, as the dashboard's breakdowns are.

    /// <summary>
    /// One page of the Spend by site report: a row per branch (null for lines with no branch, last), largest first.
    /// Parameters: <c>@fromUtc</c>, <c>@toUtc</c>, <c>@skip</c>, <c>@take</c>.
    /// </summary>
    public static string SitesPage =>
        $@"WITH {LineCtes(InPeriod)}
        SELECT s.BranchId, b.Name, COUNT(DISTINCT s.OrderId) AS Orders, SUM(s.Quantity) AS Units,
               ROUND(SUM(s.Spend), 2) AS Spend,
               ROUND(SUM(SUM(s.Spend)) OVER (), 2) AS TotalSpend, COUNT(*) OVER () AS TotalRows
        FROM Scoped s
        LEFT JOIN {BranchTable} b ON b.Id = s.BranchId
        GROUP BY s.BranchId, b.Name
        ORDER BY CASE WHEN s.BranchId IS NULL THEN 1 ELSE 0 END, SUM(s.Spend) DESC, b.Name
        {Page}";

    /// <summary>
    /// One page of the Spend by category report: a row per top-level category (null for products in none, last),
    /// largest first. Parameters: <c>@fromUtc</c>, <c>@toUtc</c>, <c>@skip</c>, <c>@take</c>.
    /// </summary>
    public static string CategoriesPage =>
        $@"WITH {CategoryTree}, {LineCtes(InPeriod)}, {CategorisedLines}
        SELECT cl.RootId AS CategoryId, rc.Name, COUNT(DISTINCT cl.ProductId) AS Products, SUM(cl.Quantity) AS Units,
               ROUND(SUM(cl.Spend), 2) AS Spend,
               ROUND(SUM(SUM(cl.Spend)) OVER (), 2) AS TotalSpend, COUNT(*) OVER () AS TotalRows
        FROM Categorised cl
        LEFT JOIN {CategoryTable} rc ON rc.Id = cl.RootId
        GROUP BY cl.RootId, rc.Name
        ORDER BY CASE WHEN cl.RootId IS NULL THEN 1 ELSE 0 END, SUM(cl.Spend) DESC, rc.Name
        {Page}";

    /// <summary>
    /// One page of a category's products: a row per product counted under the top-level category
    /// <c>@categoryId</c> (0 = the products in no category), largest first. Parameters: <c>@fromUtc</c>,
    /// <c>@toUtc</c>, <c>@categoryId</c>, <c>@skip</c>, <c>@take</c>.
    /// </summary>
    public static string CategoryProductsPage =>
        $@"WITH {CategoryTree}, {LineCtes(InPeriod)}, {CategorisedLines}
        SELECT cl.ProductId, p.Name, p.Sku, SUM(cl.Quantity) AS Units, ROUND(SUM(cl.Spend), 2) AS Spend,
               ROUND(SUM(SUM(cl.Spend)) OVER (), 2) AS TotalSpend, COUNT(*) OVER () AS TotalRows
        FROM Categorised cl
        INNER JOIN {ProductTable} p ON p.Id = cl.ProductId
        WHERE (@categoryId = 0 AND cl.RootId IS NULL) OR cl.RootId = @categoryId
        GROUP BY cl.ProductId, p.Name, p.Sku
        ORDER BY SUM(cl.Spend) DESC, p.Name, cl.ProductId
        {Page}";

    /// <summary>
    /// One page of the Open orders report: the orders <see cref="OrderAlerts"/> counts, oldest first, each with its
    /// spend in scope (0 for an order with no counted line, such as a voided one) and whether it is late to ship.
    /// Parameters: <c>@delayedBeforeUtc</c>, <c>@lateOnly</c> (1 = the late ones only), <c>@skip</c>, <c>@take</c>.
    /// </summary>
    public static string OpenOrdersPage =>
        $@"WITH {LineCtes(OpenOrder)},
        Picked AS (
            SELECT o.Id, CASE WHEN {LateToShip} THEN 1 ELSE 0 END AS Late
            FROM {OrderTable} o
            WHERE {OpenOrder} AND {OrderInBranch}
        )
        SELECT o.Id AS OrderId, o.CustomOrderNumber, o.CreatedOnUtc, o.OrderStatusId, o.PaymentStatusId, o.ShippingStatusId,
               COALESCE(x.Spend, 0) AS Spend, COALESCE(x.Lines, 0) AS Lines, CAST(p.Late AS bit) AS Late,
               {OrderDetailColumns},
               COUNT(*) OVER () AS TotalRows
        FROM Picked p
        INNER JOIN {OrderTable} o ON o.Id = p.Id
        LEFT JOIN (SELECT OrderId, ROUND(SUM(Spend), 2) AS Spend, COUNT(*) AS Lines FROM Scoped GROUP BY OrderId) x ON x.OrderId = o.Id
        {OrderDetailJoins}
        WHERE @lateOnly = 0 OR p.Late = 1
        ORDER BY o.CreatedOnUtc, o.Id
        {Page}";

    /// <summary>
    /// One page of the Subsidy report: a row per packname in scope and subsidy in its ordering period (the
    /// assignments of the credit view), with the credit given and used, product-group credit and top-ups included,
    /// used net of returns: the same figures <see cref="SubsidyOverview"/> adds up. The period is the occurrence
    /// current today in the store's time zone. Most used first (by share; no credit given last). Parameters:
    /// <c>@skip</c>, <c>@take</c>.
    /// </summary>
    public static string SubsidyPage =>
        $@"WITH {PackNamesInScope},
        Groups AS (
            SELECT v.Id, SUM(v.Credit + v.CreditTopup) AS Allocated, SUM(v.UsedCredit + v.UsedCreditTopup) AS Used
            FROM {ProductGroupCreditView} v
            WHERE v.PackNameId IN (SELECT Id FROM InScope)
            GROUP BY v.Id
        ),
        Assignments AS (
            SELECT v.Id, v.PackNameId, i.Name AS PackName, i.BranchId, v.SubsidyId, v.SubsidyName,
                   per.PeriodStart, per.PeriodEnd,
                   v.Credit + v.CreditTopup + COALESCE(g.Allocated, 0) AS Allocated,
                   v.UsedCredit + v.UsedCreditTopup + COALESCE(g.Used, 0) AS Used
            FROM {SubsidyCreditView} v
            INNER JOIN InScope i ON i.Id = v.PackNameId
            INNER JOIN {SubsidyStoreSettingView} vset ON vset.StoreId = @storeId
            CROSS APPLY [dbo].[subsidy_current_period](v.AnnualRecurrence, v.DurationStart, v.DurationEnd, vset.LocalToday) per
            LEFT JOIN Groups g ON g.Id = v.Id
        )
        SELECT a.PackNameId, a.PackName, a.BranchId, b.Name AS Branch, a.SubsidyId, a.SubsidyName,
               CAST(a.PeriodStart AS datetime2) AS PeriodStart, CAST(a.PeriodEnd AS datetime2) AS PeriodEnd,
               a.Allocated, a.Used, COUNT(*) OVER () AS TotalRows
        FROM Assignments a
        LEFT JOIN {BranchTable} b ON b.Id = a.BranchId
        ORDER BY CASE WHEN a.Allocated > 0 THEN a.Used / a.Allocated END DESC, a.Used DESC, a.PackName, a.SubsidyName, a.Id
        {Page}";

    #endregion
}
