using LinqToDB;
using LinqToDB.Data;
using Nop.Core.Caching;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Dashboard.Services.Periods;

namespace Nop.Plugin.CW.Dashboard.Services.Queries;

/// <summary>
/// The dashboard's figures, each from one aggregate query (<see cref="DashboardSql"/>) and cached for 10 minutes.
/// </summary>
public class DashboardQueryService : IDashboardQueryService
{
    #region Fields

    protected readonly IDashboardContextService _contextService;
    protected readonly ICWFeatureService _featureService;
    protected readonly INopDataProvider _dataProvider;
    protected readonly IStaticCacheManager _staticCacheManager;

    #endregion

    #region Ctor

    public DashboardQueryService(IDashboardContextService contextService,
        ICWFeatureService featureService,
        INopDataProvider dataProvider,
        IStaticCacheManager staticCacheManager)
    {
        _contextService = contextService;
        _featureService = featureService;
        _dataProvider = dataProvider;
        _staticCacheManager = staticCacheManager;
    }

    #endregion

    #region Utilities

    protected virtual Task<DashboardContext> GetContextAsync(DashboardQuery query) => _contextService.GetContextAsync(query);

    /// <summary>
    /// Caches a figure for 10 minutes. The key carries everything the answer depends on, so a new day, another
    /// financial year start or another delay threshold is a new entry rather than a stale one. Orders placed in
    /// the meantime show when the entry expires.
    /// </summary>
    protected virtual Task<T> GetCachedAsync<T>(string figure, DashboardQuery query, DashboardContext context, Func<Task<T>> acquire)
    {
        var key = _staticCacheManager.PrepareKeyForDefaultCache(DashboardDefaults.FigureCacheKey,
            figure, query.StoreId, query.BranchId, context.Range.Start.ToString("yyyyMMdd"), context.Range.End.ToString("yyyyMMdd"),
            context.Settings.DelayedOrderDays);
        key.CacheTime = DashboardDefaults.FigureCacheMinutes;

        return _staticCacheManager.GetAsync(key, acquire);
    }

    protected static DataParameter[] Parameters(DashboardQuery query, params DataParameter[] more) =>
        DashboardSqlParameters.Scope(query, more);

    protected static DataParameter[] PeriodParameters(DashboardQuery query, DashboardContext context, params DataParameter[] more) =>
        DashboardSqlParameters.Period(query, context, more);

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<DashboardPeriodRange> GetPeriodRangeAsync(DashboardQuery query) =>
        (await GetContextAsync(query)).Range;

    /// <inheritdoc />
    public virtual async Task<DashboardTotals> GetTotalsAsync(DashboardQuery query)
    {
        var context = await GetContextAsync(query);

        return await GetCachedAsync("totals", query, context, async () =>
            (await _dataProvider.QueryAsync<DashboardTotals>(DashboardSql.Totals, PeriodParameters(query, context)))
                .FirstOrDefault() ?? new DashboardTotals());
    }

    /// <inheritdoc />
    public virtual async Task<IList<DashboardMonthAmount>> GetMonthlySpendAsync(DashboardQuery query)
    {
        var context = await GetContextAsync(query);

        return await GetCachedAsync("monthly", query, context, async () =>
        {
            var rows = await _dataProvider.QueryAsync<DashboardMonthAmount>(DashboardSql.MonthlySpend,
                PeriodParameters(query, context, new DataParameter("timeZoneId", context.TimeZone.Id, DataType.NVarChar)));

            // Every month of the period, the empty ones too, so the chart's axis is the whole period
            return (IList<DashboardMonthAmount>)context.Range.Months
                .Select(month => new DashboardMonthAmount
                {
                    Year = month.Year,
                    Month = month.Month,
                    Amount = rows.Where(row => row.Year == month.Year && row.Month == month.Month).Sum(row => row.Amount)
                })
                .ToList();
        });
    }

    /// <inheritdoc />
    public virtual async Task<IList<DashboardShare>> GetSpendByBranchAsync(DashboardQuery query)
    {
        var context = await GetContextAsync(query);

        return await GetCachedAsync("bybranch", query, context, async () =>
            (IList<DashboardShare>)(await _dataProvider.QueryAsync<DashboardShare>(DashboardSql.SpendByBranch, PeriodParameters(query, context)))
                .OrderByDescending(share => share.Amount)
                .ToList());
    }

    /// <inheritdoc />
    public virtual async Task<IList<DashboardShare>> GetSpendByCategoryAsync(DashboardQuery query)
    {
        var context = await GetContextAsync(query);

        return await GetCachedAsync("bycategory", query, context, async () =>
            (IList<DashboardShare>)(await _dataProvider.QueryAsync<DashboardShare>(DashboardSql.SpendByCategory, PeriodParameters(query, context)))
                .OrderByDescending(share => share.Amount)
                .ToList());
    }

    /// <inheritdoc />
    public virtual async Task<DashboardOrderAlerts> GetOrderAlertsAsync(DashboardQuery query)
    {
        var context = await GetContextAsync(query);
        var delayedBeforeUtc = DateTime.UtcNow.AddDays(-context.Settings.DelayedOrderDays);

        return await GetCachedAsync("alerts", query, context, async () =>
            (await _dataProvider.QueryAsync<DashboardOrderAlerts>(DashboardSql.OrderAlerts,
                Parameters(query, new DataParameter("delayedBeforeUtc", delayedBeforeUtc, DataType.DateTime2))))
                .FirstOrDefault() ?? new DashboardOrderAlerts());
    }

    /// <inheritdoc />
    public virtual async Task<int?> GetEmployeeCountAsync(DashboardQuery query)
    {
        if (!await _featureService.IsEnabledAsync(CWFeature.PackName, query.StoreId))
            return null;

        var context = await GetContextAsync(query);

        return await GetCachedAsync<int?>("employees", query, context, async () =>
            (await _dataProvider.QueryAsync<int>(DashboardSql.EmployeeCount, Parameters(query))).FirstOrDefault());
    }

    /// <inheritdoc />
    public virtual async Task<DashboardSubsidyOverview> GetSubsidyOverviewAsync(DashboardQuery query)
    {
        // Subsidies need PackName too (CWFeatureSet): the Subsidy switch alone answers for both
        if (!await _featureService.IsEnabledAsync(CWFeature.Subsidy, query.StoreId))
            return null;

        var context = await GetContextAsync(query);

        return await GetCachedAsync("subsidy", query, context, async () =>
            (await _dataProvider.QueryAsync<DashboardSubsidyOverview>(DashboardSql.SubsidyOverview, Parameters(query)))
                .FirstOrDefault() ?? new DashboardSubsidyOverview());
    }

    /// <inheritdoc />
    public virtual async Task<IList<DashboardOrderRow>> GetLatestOrdersAsync(DashboardQuery query, int count = 5)
    {
        count = Math.Clamp(count, 1, 50);
        var context = await GetContextAsync(query);

        return await GetCachedAsync($"latest{count}", query, context, async () =>
            await _dataProvider.QueryAsync<DashboardOrderRow>(DashboardSql.LatestOrders,
                Parameters(query, new DataParameter("count", count, DataType.Int32))));
    }

    #endregion
}
