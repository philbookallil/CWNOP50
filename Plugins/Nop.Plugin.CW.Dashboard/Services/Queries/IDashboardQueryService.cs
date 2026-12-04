using Nop.Plugin.CW.Dashboard.Services.Periods;

namespace Nop.Plugin.CW.Dashboard.Services.Queries;

/// <summary>
/// The dashboard's figures, each from one aggregate query and cached for 10 minutes.
/// </summary>
/// <remarks>
/// The store is trusted as given: the caller takes it from <see cref="IDashboardScopeService"/>. A branch of
/// another store matches nothing, since every query is limited to the store.
/// </remarks>
public interface IDashboardQueryService
{
    /// <summary>
    /// The local dates the query's period covers, by the store's time zone and financial year.
    /// </summary>
    Task<DashboardPeriodRange> GetPeriodRangeAsync(DashboardQuery query);

    /// <summary>
    /// Spend and order count of the period.
    /// </summary>
    Task<DashboardTotals> GetTotalsAsync(DashboardQuery query);

    /// <summary>
    /// Spend of each month the period touches, oldest first; a month with no orders has 0.
    /// </summary>
    Task<IList<DashboardMonthAmount>> GetMonthlySpendAsync(DashboardQuery query);

    /// <summary>
    /// Spend of the period per branch, largest first.
    /// </summary>
    Task<IList<DashboardShare>> GetSpendByBranchAsync(DashboardQuery query);

    /// <summary>
    /// Spend of the period per top-level category, largest first.
    /// </summary>
    Task<IList<DashboardShare>> GetSpendByCategoryAsync(DashboardQuery query);

    /// <summary>
    /// Open and delayed orders now (the period does not apply).
    /// </summary>
    Task<DashboardOrderAlerts> GetOrderAlertsAsync(DashboardQuery query);

    /// <summary>
    /// Active packnames now (the period does not apply); null while PackName is off for the store.
    /// </summary>
    Task<int?> GetEmployeeCountAsync(DashboardQuery query);

    /// <summary>
    /// Subsidy credit of the current ordering periods (the dashboard period does not apply); null while
    /// Subsidy is off for the store.
    /// </summary>
    Task<DashboardSubsidyOverview> GetSubsidyOverviewAsync(DashboardQuery query);

    /// <summary>
    /// The latest orders in scope, newest first (the period does not apply).
    /// </summary>
    /// <param name="query">The store and branch</param>
    /// <param name="count">How many (1–50)</param>
    Task<IList<DashboardOrderRow>> GetLatestOrdersAsync(DashboardQuery query, int count = 5);
}
