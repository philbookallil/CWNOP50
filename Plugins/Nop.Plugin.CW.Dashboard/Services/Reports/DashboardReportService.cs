using LinqToDB;
using LinqToDB.Data;
using Nop.Core;
using Nop.Data;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Services.Reports;

/// <inheritdoc />
public class DashboardReportService : IDashboardReportService
{
    #region Fields

    protected readonly IDashboardContextService _contextService;
    protected readonly INopDataProvider _dataProvider;

    #endregion

    #region Ctor

    public DashboardReportService(IDashboardContextService contextService, INopDataProvider dataProvider)
    {
        _contextService = contextService;
        _dataProvider = dataProvider;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Rows of a report's page statement from <paramref name="skip"/>, at most <paramref name="take"/>.
    /// </summary>
    protected virtual async Task<IList<T>> GetRowsAsync<T>(string sql, DashboardQuery query, int skip, int take,
        params DataParameter[] more)
    {
        var context = await _contextService.GetContextAsync(query);

        return await _dataProvider.QueryAsync<T>(sql, DashboardSqlParameters.Period(query, context,
            [new DataParameter("skip", skip, DataType.Int32), new DataParameter("take", take, DataType.Int32), .. more]));
    }

    /// <summary>
    /// One page of a report paged in SQL, its row count read from the rows themselves.
    /// </summary>
    protected virtual async Task<IPagedList<T>> GetGroupPageAsync<T>(string sql, DashboardQuery query, int pageIndex, int pageSize,
        params DataParameter[] more) where T : IDashboardPagedRow
    {
        pageIndex = Math.Max(pageIndex, 0);
        pageSize = Math.Clamp(pageSize, 1, 1000);

        var rows = await GetRowsAsync<T>(sql, query, pageIndex * pageSize, pageSize, more);

        // A page past the end has no row to say how many there are; the first row of the report then tells
        var totalRows = rows.FirstOrDefault()?.TotalRows
            ?? (pageIndex > 0 ? (await GetRowsAsync<T>(sql, query, 0, 1, more)).FirstOrDefault()?.TotalRows ?? 0 : 0);

        return new PagedList<T>(rows, pageIndex, pageSize, totalRows);
    }

    /// <summary>
    /// Every row of a report up to a cap: one row more than the cap says whether there were more.
    /// </summary>
    protected virtual async Task<(IList<T> Rows, bool Truncated)> GetAllRowsAsync<T>(string sql, DashboardQuery query, int maxRows,
        params DataParameter[] more)
    {
        var rows = await GetRowsAsync<T>(sql, query, 0, maxRows + 1, more);

        return rows.Count > maxRows ? (rows.Take(maxRows).ToList(), true) : (rows, false);
    }

    protected static DataParameter CategoryParameter(int categoryId) =>
        new("categoryId", Math.Max(categoryId, 0), DataType.Int32);

    #endregion

    #region Orders

    /// <inheritdoc />
    public virtual async Task<IPagedList<DashboardOrderRow>> GetOrdersAsync(DashboardQuery query, int pageIndex, int pageSize)
    {
        pageIndex = Math.Max(pageIndex, 0);
        pageSize = Math.Clamp(pageSize, 1, 1000);
        var context = await _contextService.GetContextAsync(query);

        // The count is the Invoiced spend tile's own order count, read again rather than from its cache
        var totals = (await _dataProvider.QueryAsync<DashboardTotals>(DashboardSql.Totals,
            DashboardSqlParameters.Period(query, context))).FirstOrDefault() ?? new DashboardTotals();

        var rows = totals.OrderCount == 0
            ? new List<DashboardOrderRow>()
            : await GetRowsAsync<DashboardOrderRow>(DashboardSql.OrdersPage, query, pageIndex * pageSize, pageSize);

        return new PagedList<DashboardOrderRow>(rows, pageIndex, pageSize, totals.OrderCount);
    }

    /// <inheritdoc />
    public virtual Task<(IList<DashboardOrderRow> Rows, bool Truncated)> GetAllOrdersAsync(DashboardQuery query, int maxRows) =>
        GetAllRowsAsync<DashboardOrderRow>(DashboardSql.OrdersPage, query, maxRows);

    #endregion

    #region Sites

    /// <inheritdoc />
    public virtual Task<IPagedList<DashboardSiteRow>> GetSitesAsync(DashboardQuery query, int pageIndex, int pageSize) =>
        GetGroupPageAsync<DashboardSiteRow>(DashboardSql.SitesPage, query, pageIndex, pageSize);

    /// <inheritdoc />
    public virtual Task<(IList<DashboardSiteRow> Rows, bool Truncated)> GetAllSitesAsync(DashboardQuery query, int maxRows) =>
        GetAllRowsAsync<DashboardSiteRow>(DashboardSql.SitesPage, query, maxRows);

    #endregion

    #region Categories

    /// <inheritdoc />
    public virtual Task<IPagedList<DashboardCategoryRow>> GetCategoriesAsync(DashboardQuery query, int pageIndex, int pageSize) =>
        GetGroupPageAsync<DashboardCategoryRow>(DashboardSql.CategoriesPage, query, pageIndex, pageSize);

    /// <inheritdoc />
    public virtual Task<(IList<DashboardCategoryRow> Rows, bool Truncated)> GetAllCategoriesAsync(DashboardQuery query, int maxRows) =>
        GetAllRowsAsync<DashboardCategoryRow>(DashboardSql.CategoriesPage, query, maxRows);

    /// <inheritdoc />
    public virtual Task<IPagedList<DashboardProductRow>> GetCategoryProductsAsync(DashboardQuery query, int categoryId, int pageIndex, int pageSize) =>
        GetGroupPageAsync<DashboardProductRow>(DashboardSql.CategoryProductsPage, query, pageIndex, pageSize, CategoryParameter(categoryId));

    /// <inheritdoc />
    public virtual Task<(IList<DashboardProductRow> Rows, bool Truncated)> GetAllCategoryProductsAsync(DashboardQuery query, int categoryId, int maxRows) =>
        GetAllRowsAsync<DashboardProductRow>(DashboardSql.CategoryProductsPage, query, maxRows, CategoryParameter(categoryId));

    #endregion

    #region Open orders

    /// <summary>
    /// The open orders' parameters: placed before <c>@delayedBeforeUtc</c> is late (the store's threshold, as the
    /// attention bar reads it), and <c>@lateOnly</c>.
    /// </summary>
    protected virtual async Task<DataParameter[]> OpenOrderParametersAsync(DashboardQuery query, bool lateOnly)
    {
        var context = await _contextService.GetContextAsync(query);

        return
        [
            new DataParameter("delayedBeforeUtc", DateTime.UtcNow.AddDays(-context.Settings.DelayedOrderDays), DataType.DateTime2),
            new DataParameter("lateOnly", lateOnly ? 1 : 0, DataType.Int32)
        ];
    }

    /// <inheritdoc />
    public virtual async Task<IPagedList<DashboardOpenOrderRow>> GetOpenOrdersAsync(DashboardQuery query, bool lateOnly, int pageIndex, int pageSize) =>
        await GetGroupPageAsync<DashboardOpenOrderRow>(DashboardSql.OpenOrdersPage, query, pageIndex, pageSize,
            await OpenOrderParametersAsync(query, lateOnly));

    /// <inheritdoc />
    public virtual async Task<(IList<DashboardOpenOrderRow> Rows, bool Truncated)> GetAllOpenOrdersAsync(DashboardQuery query, bool lateOnly, int maxRows) =>
        await GetAllRowsAsync<DashboardOpenOrderRow>(DashboardSql.OpenOrdersPage, query, maxRows,
            await OpenOrderParametersAsync(query, lateOnly));

    #endregion

    #region Subsidy

    /// <inheritdoc />
    public virtual Task<IPagedList<DashboardSubsidyRow>> GetSubsidiesAsync(DashboardQuery query, int pageIndex, int pageSize) =>
        GetGroupPageAsync<DashboardSubsidyRow>(DashboardSql.SubsidyPage, query, pageIndex, pageSize);

    /// <inheritdoc />
    public virtual Task<(IList<DashboardSubsidyRow> Rows, bool Truncated)> GetAllSubsidiesAsync(DashboardQuery query, int maxRows) =>
        GetAllRowsAsync<DashboardSubsidyRow>(DashboardSql.SubsidyPage, query, maxRows);

    #endregion
}
