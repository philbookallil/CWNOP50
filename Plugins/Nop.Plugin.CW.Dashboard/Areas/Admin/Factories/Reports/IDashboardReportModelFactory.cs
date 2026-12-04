using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Reports;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;

/// <summary>
/// Prepares the dashboard's report pages, their grid pages and their Excel exports.
/// </summary>
/// <remarks>
/// Every report takes the store the user may see (<paramref>scope</paramref>), a site filter (a branch not in the
/// store reads as every site) and a period. When the store shows none of the dashboard sections that open a report,
/// its page and its export answer null and its grid answers no rows.
/// </remarks>
public interface IDashboardReportModelFactory
{
    #region Orders

    /// <summary>
    /// The Orders report page.
    /// </summary>
    /// <param name="scope">The store the user may see</param>
    /// <param name="branchId">The site filter</param>
    /// <param name="period">The period filter</param>
    /// <param name="month">A month of the period ("yyyy-MM"); anything else reads as none</param>
    Task<DashboardReportModel> PrepareOrdersReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, string month);

    /// <summary>
    /// One page of the Orders report grid.
    /// </summary>
    Task<DashboardOrderListModel> PrepareOrderListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// The Orders report as an Excel file: every row the filters select, up to the cap.
    /// </summary>
    Task<(byte[] Content, string FileName)?> PrepareOrdersExportAsync(DashboardScope scope, int branchId, DashboardPeriod period, string month);

    #endregion

    #region Sites

    /// <summary>
    /// The Spend by site report page.
    /// </summary>
    Task<DashboardReportModel> PrepareSitesReportAsync(DashboardScope scope, int branchId, DashboardPeriod period);

    /// <summary>
    /// One page of the Spend by site report grid.
    /// </summary>
    Task<DashboardSiteListModel> PrepareSiteListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// The Spend by site report as an Excel file.
    /// </summary>
    Task<(byte[] Content, string FileName)?> PrepareSitesExportAsync(DashboardScope scope, int branchId, DashboardPeriod period);

    #endregion

    #region Categories

    /// <summary>
    /// The Spend by category report page: its categories, or one category's products.
    /// </summary>
    /// <param name="scope">The store the user may see</param>
    /// <param name="branchId">The site filter</param>
    /// <param name="period">The period filter</param>
    /// <param name="categoryId">
    /// A live top-level category to list the products of, 0 for the products in no category; anything else lists
    /// the categories
    /// </param>
    Task<DashboardReportModel> PrepareCategoriesReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, int? categoryId);

    /// <summary>
    /// One page of the Spend by category report's categories.
    /// </summary>
    Task<DashboardCategoryListModel> PrepareCategoryListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// One page of a category's products (<see cref="DashboardReportSearchModel.CategoryId"/>); empty when the
    /// category is not a live top-level one.
    /// </summary>
    Task<DashboardProductListModel> PrepareProductListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// The Spend by category report as an Excel file: the categories, or one category's products.
    /// </summary>
    Task<(byte[] Content, string FileName)?> PrepareCategoriesExportAsync(DashboardScope scope, int branchId, DashboardPeriod period, int? categoryId);

    #endregion

    #region Open orders

    /// <summary>
    /// The Open orders report page. It reads no period: <paramref name="period"/> is kept to return to the
    /// dashboard with it.
    /// </summary>
    /// <param name="scope">The store the user may see</param>
    /// <param name="branchId">The site filter</param>
    /// <param name="period">The dashboard's period, carried back</param>
    /// <param name="lateOnly">Only the orders late to ship</param>
    Task<DashboardReportModel> PrepareOpenOrdersReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, bool lateOnly);

    /// <summary>
    /// One page of the Open orders report grid.
    /// </summary>
    Task<DashboardOpenOrderListModel> PrepareOpenOrderListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// The Open orders report as an Excel file.
    /// </summary>
    Task<(byte[] Content, string FileName)?> PrepareOpenOrdersExportAsync(DashboardScope scope, int branchId, bool lateOnly);

    #endregion

    #region Subsidy

    /// <summary>
    /// The Subsidy report page; null also while Subsidy is off for the store (its section is not shown then). It
    /// reads no period: <paramref name="period"/> is kept to return to the dashboard with it.
    /// </summary>
    Task<DashboardReportModel> PrepareSubsidyReportAsync(DashboardScope scope, int branchId, DashboardPeriod period);

    /// <summary>
    /// One page of the Subsidy report grid.
    /// </summary>
    Task<DashboardSubsidyListModel> PrepareSubsidyListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel);

    /// <summary>
    /// The Subsidy report as an Excel file.
    /// </summary>
    Task<(byte[] Content, string FileName)?> PrepareSubsidyExportAsync(DashboardScope scope, int branchId);

    #endregion
}
