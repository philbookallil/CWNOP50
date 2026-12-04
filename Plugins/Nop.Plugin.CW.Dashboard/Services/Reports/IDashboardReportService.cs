using Nop.Core;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Services.Reports;

/// <summary>
/// The rows of the dashboard's report pages. Built on the same SQL as the dashboard figures, so a report adds up to
/// its figure. Not cached: each page and each export reads the database.
/// </summary>
/// <remarks>
/// The store is trusted as given: the caller takes it from <see cref="IDashboardScopeService"/>. Each report has a
/// paged read for its grid and a capped read of every row for its Excel export, which returns the rows and whether
/// there were more than the cap.
/// </remarks>
public interface IDashboardReportService
{
    #region Orders

    /// <summary>
    /// One page of the Orders report: the period's orders with a counted line in scope, newest first.
    /// </summary>
    /// <param name="query">Store, branch, period and optional month</param>
    /// <param name="pageIndex">The page, from 0</param>
    /// <param name="pageSize">Rows a page (1–1000)</param>
    Task<IPagedList<DashboardOrderRow>> GetOrdersAsync(DashboardQuery query, int pageIndex, int pageSize);

    /// <summary>
    /// Every row of the Orders report, up to a cap, for the Excel export.
    /// </summary>
    Task<(IList<DashboardOrderRow> Rows, bool Truncated)> GetAllOrdersAsync(DashboardQuery query, int maxRows);

    #endregion

    #region Sites

    /// <summary>
    /// One page of the Spend by site report: a row per site of the period's spend (the spend with no site last),
    /// largest first.
    /// </summary>
    Task<IPagedList<DashboardSiteRow>> GetSitesAsync(DashboardQuery query, int pageIndex, int pageSize);

    /// <summary>
    /// Every row of the Spend by site report, up to a cap.
    /// </summary>
    Task<(IList<DashboardSiteRow> Rows, bool Truncated)> GetAllSitesAsync(DashboardQuery query, int maxRows);

    #endregion

    #region Categories

    /// <summary>
    /// One page of the Spend by category report: a row per top-level category (the products in none last), largest
    /// first.
    /// </summary>
    Task<IPagedList<DashboardCategoryRow>> GetCategoriesAsync(DashboardQuery query, int pageIndex, int pageSize);

    /// <summary>
    /// Every row of the Spend by category report, up to a cap.
    /// </summary>
    Task<(IList<DashboardCategoryRow> Rows, bool Truncated)> GetAllCategoriesAsync(DashboardQuery query, int maxRows);

    /// <summary>
    /// One page of a top-level category's products, largest first.
    /// </summary>
    /// <param name="query">Store, branch and period</param>
    /// <param name="categoryId">The top-level category; 0 for the products in no category</param>
    /// <param name="pageIndex">The page, from 0</param>
    /// <param name="pageSize">Rows a page (1–1000)</param>
    Task<IPagedList<DashboardProductRow>> GetCategoryProductsAsync(DashboardQuery query, int categoryId, int pageIndex, int pageSize);

    /// <summary>
    /// Every product of a top-level category, up to a cap.
    /// </summary>
    Task<(IList<DashboardProductRow> Rows, bool Truncated)> GetAllCategoryProductsAsync(DashboardQuery query, int categoryId, int maxRows);

    #endregion

    #region Open orders

    /// <summary>
    /// One page of the Open orders report: the orders pending or processing now, in scope, oldest first. Not bound
    /// to the period: an open order is open now.
    /// </summary>
    /// <param name="query">Store and branch (the period is not read)</param>
    /// <param name="lateOnly">Only the orders late to ship (the attention bar's count)</param>
    /// <param name="pageIndex">The page, from 0</param>
    /// <param name="pageSize">Rows a page (1–1000)</param>
    Task<IPagedList<DashboardOpenOrderRow>> GetOpenOrdersAsync(DashboardQuery query, bool lateOnly, int pageIndex, int pageSize);

    /// <summary>
    /// Every row of the Open orders report, up to a cap.
    /// </summary>
    Task<(IList<DashboardOpenOrderRow> Rows, bool Truncated)> GetAllOpenOrdersAsync(DashboardQuery query, bool lateOnly, int maxRows);

    #endregion

    #region Subsidy

    /// <summary>
    /// One page of the Subsidy report: a row per packname in scope and subsidy in its ordering period, most used
    /// first. Not bound to the period: each subsidy's own ordering period. The caller checks the Subsidy switch.
    /// </summary>
    Task<IPagedList<DashboardSubsidyRow>> GetSubsidiesAsync(DashboardQuery query, int pageIndex, int pageSize);

    /// <summary>
    /// Every row of the Subsidy report, up to a cap.
    /// </summary>
    Task<(IList<DashboardSubsidyRow> Rows, bool Truncated)> GetAllSubsidiesAsync(DashboardQuery query, int maxRows);

    #endregion
}
