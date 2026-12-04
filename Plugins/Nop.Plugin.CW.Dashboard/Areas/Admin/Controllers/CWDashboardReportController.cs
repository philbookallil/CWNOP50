using Microsoft.AspNetCore.Mvc;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Reports;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Security;
using Nop.Web.Areas.Admin.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Controllers;

/// <summary>
/// The dashboard's report pages: each the dashboard's chart over a grid of its detail, with an Excel export. Open to
/// whoever may open the dashboard; the store is decided again on every call (the page, the grid and the export), so
/// a manager's store id in a request is ignored.
/// </summary>
public class CWDashboardReportController : BaseAdminController
{
    #region Fields

    protected readonly IDashboardReportModelFactory _reportModelFactory;
    protected readonly IDashboardScopeService _scopeService;

    #endregion

    #region Ctor

    public CWDashboardReportController(IDashboardReportModelFactory reportModelFactory, IDashboardScopeService scopeService)
    {
        _reportModelFactory = reportModelFactory;
        _scopeService = scopeService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// An Excel file, or 404 when the report is not reachable.
    /// </summary>
    protected virtual IActionResult ExcelFile((byte[] Content, string FileName)? file) =>
        file is { } result
            ? File(result.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.FileName)
            : NotFound();

    #endregion

    #region Orders

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Orders(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate, string month = null)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);
        var model = await _reportModelFactory.PrepareOrdersReportAsync(scope, branchId, period, month);
        if (model == null)
            return NotFound();

        return View($"{DashboardDefaults.ReportViewsPath}/Orders.cshtml", model);
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> OrdersList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardOrderListModel());

        return Json(await _reportModelFactory.PrepareOrderListModelAsync(scope, searchModel));
    }

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> OrdersExport(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate, string month = null)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);

        return ExcelFile(await _reportModelFactory.PrepareOrdersExportAsync(scope, branchId, period, month));
    }

    #endregion

    #region Sites

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Sites(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);
        var model = await _reportModelFactory.PrepareSitesReportAsync(scope, branchId, period);
        if (model == null)
            return NotFound();

        return View($"{DashboardDefaults.ReportViewsPath}/Sites.cshtml", model);
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> SitesList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardSiteListModel());

        return Json(await _reportModelFactory.PrepareSiteListModelAsync(scope, searchModel));
    }

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> SitesExport(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);

        return ExcelFile(await _reportModelFactory.PrepareSitesExportAsync(scope, branchId, period));
    }

    #endregion

    #region Categories

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Categories(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate, int? categoryId = null)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);
        var model = await _reportModelFactory.PrepareCategoriesReportAsync(scope, branchId, period, categoryId);
        if (model == null)
            return NotFound();

        return View($"{DashboardDefaults.ReportViewsPath}/Categories.cshtml", model);
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> CategoriesList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardCategoryListModel());

        return Json(await _reportModelFactory.PrepareCategoryListModelAsync(scope, searchModel));
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> CategoryProductsList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardProductListModel());

        return Json(await _reportModelFactory.PrepareProductListModelAsync(scope, searchModel));
    }

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> CategoriesExport(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate, int? categoryId = null)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);

        return ExcelFile(await _reportModelFactory.PrepareCategoriesExportAsync(scope, branchId, period, categoryId));
    }

    #endregion

    #region Open orders

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> OpenOrders(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate, bool lateOnly = false)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);
        var model = await _reportModelFactory.PrepareOpenOrdersReportAsync(scope, branchId, period, lateOnly);
        if (model == null)
            return NotFound();

        return View($"{DashboardDefaults.ReportViewsPath}/OpenOrders.cshtml", model);
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> OpenOrdersList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardOpenOrderListModel());

        return Json(await _reportModelFactory.PrepareOpenOrderListModelAsync(scope, searchModel));
    }

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> OpenOrdersExport(int storeId = 0, int branchId = 0, bool lateOnly = false)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);

        return ExcelFile(await _reportModelFactory.PrepareOpenOrdersExportAsync(scope, branchId, lateOnly));
    }

    #endregion

    #region Subsidy

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Subsidy(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);
        var model = await _reportModelFactory.PrepareSubsidyReportAsync(scope, branchId, period);
        if (model == null)
            return NotFound();

        return View($"{DashboardDefaults.ReportViewsPath}/Subsidy.cshtml", model);
    }

    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> SubsidyList(DashboardReportSearchModel searchModel)
    {
        var scope = await _scopeService.GetScopeAsync(searchModel.StoreId);
        if (!scope.HasStore)
            return Json(new DashboardSubsidyListModel());

        return Json(await _reportModelFactory.PrepareSubsidyListModelAsync(scope, searchModel));
    }

    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> SubsidyExport(int storeId = 0, int branchId = 0)
    {
        var scope = await _scopeService.GetScopeAsync(storeId);

        return ExcelFile(await _reportModelFactory.PrepareSubsidyExportAsync(scope, branchId));
    }

    #endregion
}
