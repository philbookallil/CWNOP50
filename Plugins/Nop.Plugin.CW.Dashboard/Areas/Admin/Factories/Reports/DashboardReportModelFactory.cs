using System.Globalization;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Shipping;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Reports;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Plugin.CW.Dashboard.Services.Reports;
using Nop.Services.Catalog;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Security;
using Nop.Services.Stores;
using Nop.Web.Framework.Models.Extensions;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;

/// <inheritdoc />
public class DashboardReportModelFactory : IDashboardReportModelFactory
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ICategoryService _categoryService;
    protected readonly IDashboardContextService _contextService;
    protected readonly IDashboardModelFactory _dashboardModelFactory;
    protected readonly IDateTimeHelper _dateTimeHelper;
    protected readonly IDashboardFormatter _formatter;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPermissionService _permissionService;
    protected readonly IDashboardReportService _reportService;
    protected readonly IStoreService _storeService;

    #endregion

    #region Ctor

    public DashboardReportModelFactory(IBranchService branchService,
        ICategoryService categoryService,
        IDashboardContextService contextService,
        IDashboardModelFactory dashboardModelFactory,
        IDateTimeHelper dateTimeHelper,
        IDashboardFormatter formatter,
        ILocalizationService localizationService,
        IPermissionService permissionService,
        IDashboardReportService reportService,
        IStoreService storeService)
    {
        _branchService = branchService;
        _categoryService = categoryService;
        _contextService = contextService;
        _dashboardModelFactory = dashboardModelFactory;
        _dateTimeHelper = dateTimeHelper;
        _formatter = formatter;
        _localizationService = localizationService;
        _permissionService = permissionService;
        _reportService = reportService;
        _storeService = storeService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// A month given as "yyyy-MM"; null for anything else.
    /// </summary>
    protected static DateTime? ParseMonth(string month) =>
        DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value
            : null;

    /// <summary>
    /// A share (0–100) as text, always with one decimal so a column lines up: "12.5%", "7.0%".
    /// </summary>
    protected static string ShareText(decimal share) =>
        $"{share.ToString("0.0", CultureInfo.CurrentCulture)}%";

    protected virtual Task<string> TextAsync(string key) =>
        _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.{key}");

    /// <summary>
    /// The report's query: the user's store, a branch of that store (else every branch), a known period (else FY to
    /// date) and the month, when it parses.
    /// </summary>
    protected virtual async Task<DashboardQuery> GetQueryAsync(DashboardScope scope, int branchId, DashboardPeriod period, string month)
    {
        var branches = await _branchService.GetAllBranchesByStoreIdAsync(scope.StoreId);

        return new DashboardQuery(scope.StoreId,
            branches.Any(branch => branch.Id == branchId) ? branchId : 0,
            Enum.IsDefined(period) ? period : DashboardPeriod.FinancialYearToDate,
            ParseMonth(month));
    }

    /// <summary>
    /// Whether a report is reachable for a store: it shows at least one of the sections that open the report.
    /// </summary>
    protected virtual async Task<bool> IsReachableAsync(string report, DashboardQuery query)
    {
        var shown = await _dashboardModelFactory.GetShownSectionsAsync(query with { Month = null });

        return shown.Any(section => DashboardReportNames.Sections[report].Contains(section.Row.SystemName));
    }

    /// <summary>
    /// The category filter of the Spend by category report: a live top-level category, or 0 for the products in
    /// none. Anything else reads as no filter.
    /// </summary>
    /// <returns>The category id and its name; (null, null) for no filter</returns>
    protected virtual async Task<(int? Id, string Name)> GetCategoryFilterAsync(int? categoryId)
    {
        if (categoryId == 0)
            return (0, await TextAsync("Reports.Categories.Uncategorised"));

        if (categoryId is not > 0)
            return (null, null);

        var category = await _categoryService.GetCategoryByIdAsync(categoryId.Value);

        return category is { Deleted: false, ParentCategoryId: 0 } ? (category.Id, category.Name) : (null, null);
    }

    /// <summary>
    /// The shown sections of a report drawn at its top, with the dashboard's own models.
    /// </summary>
    protected virtual async Task PrepareHeadersAsync(DashboardReportModel model, DashboardQuery query,
        IReadOnlyDictionary<string, string> sectionColumns)
    {
        // The header is the dashboard's: the whole period, whatever month the table is narrowed to
        var headerQuery = query with { Month = null };
        foreach (var (row, section) in await _dashboardModelFactory.GetShownSectionsAsync(headerQuery))
        {
            if (!sectionColumns.TryGetValue(row.SystemName, out var column))
                continue;

            model.Headers.Add(new DashboardReportHeaderModel
            {
                SystemName = row.SystemName,
                Title = await _localizationService.GetResourceAsync(DashboardSectionNames.TitleResourceKey(row.SystemName)),
                ViewPath = section.ViewPath,
                Model = await section.PrepareModelAsync(headerQuery),
                ColumnClass = column
            });
        }
    }

    /// <summary>
    /// A report page: its filters, its header sections and its grid's search model.
    /// </summary>
    /// <returns>The page model; null when the store shows none of the sections that open the report</returns>
    protected virtual async Task<DashboardReportModel> PrepareReportAsync(string report, string titleKey, DashboardScope scope,
        int branchId, DashboardPeriod period, string month, IReadOnlyDictionary<string, string> sectionColumns)
    {
        var model = new DashboardReportModel
        {
            ReportAction = report,
            Title = await TextAsync(titleKey)
        };
        await _dashboardModelFactory.PrepareFiltersAsync(model, scope, branchId, period);

        if (!scope.HasStore)
            return model;

        var query = await GetQueryAsync(scope, model.BranchId, model.Period, month);
        if (!await IsReachableAsync(report, query))
            return null;

        if (query.Month.HasValue)
        {
            model.Month = query.Month.Value.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            model.MonthLabel = query.Month.Value.ToString("MMMM yyyy", CultureInfo.CurrentUICulture);
        }

        await PrepareHeadersAsync(model, query, sectionColumns);

        model.CanViewOrders = await _permissionService.AuthorizeAsync(StandardPermission.Orders.ORDERS_VIEW);
        model.SearchModel.StoreId = model.StoreId;
        model.SearchModel.BranchId = model.BranchId;
        model.SearchModel.Period = model.Period;
        model.SearchModel.Month = model.Month;
        model.SearchModel.SetGridPageSize();

        return model;
    }

    /// <summary>
    /// The lines above an exported table: the report, the store, the site, the period (for a report that reads it),
    /// any narrowing (month, category, late orders) and when.
    /// </summary>
    protected virtual async Task<IList<string>> GetExportTitleLinesAsync(string title, DashboardQuery query, bool withPeriod, params string[] narrowing)
    {
        var store = await _storeService.GetStoreByIdAsync(query.StoreId);
        var branch = query.BranchId > 0 ? await _branchService.GetBranchByIdAsync(query.BranchId) : null;

        var lines = new List<string>
        {
            title,
            string.Format(await TextAsync("Reports.Export.Store"), store?.Name),
            string.Format(await TextAsync("Reports.Export.Site"), branch?.Name ?? await TextAsync("Filter.Branch.All"))
        };
        if (withPeriod)
        {
            // The period's own dates; a month the report is narrowed to has a line of its own
            var context = await _contextService.GetContextAsync(query with { Month = null });
            var period = await TextAsync($"Period.{query.Period}");
            var dates = $"{context.Range.Start:d} – {context.Range.End.AddDays(-1):d}";
            lines.Add(string.Format(await TextAsync("Reports.Export.Period"), $"{period} ({dates})"));
        }
        if (query.Month.HasValue)
            lines.Add(string.Format(await TextAsync("Reports.Export.Month"), query.Month.Value.ToString("MMMM yyyy", CultureInfo.CurrentUICulture)));
        lines.AddRange(narrowing);
        lines.Add(string.Format(await TextAsync("Reports.Export.ExportedOn"),
            (await _dateTimeHelper.ConvertToUserTimeAsync(DateTime.UtcNow, DateTimeKind.Utc)).ToString("g")));

        return lines;
    }

    /// <summary>
    /// An exported report as an Excel file.
    /// </summary>
    /// <param name="titleKey">The report title's resource key</param>
    /// <param name="filePrefix">The start of the file name</param>
    /// <param name="query">The query the rows were read with</param>
    /// <param name="withPeriod">Whether the report reads the period (a title line names it)</param>
    /// <param name="columns">Resource keys and kinds of the columns</param>
    /// <param name="rows">The rows' values</param>
    /// <param name="truncated">Whether the rows were cut at the cap</param>
    /// <param name="narrowing">Extra title lines (the category, late orders)</param>
    protected virtual async Task<(byte[] Content, string FileName)> WriteExportAsync(string titleKey, string filePrefix, DashboardQuery query,
        bool withPeriod, IList<(string Key, DashboardExportColumnKind Kind)> columns, IEnumerable<object[]> rows, bool truncated,
        params string[] narrowing)
    {
        var title = await TextAsync(titleKey);
        var titleLines = await GetExportTitleLinesAsync(title, query, withPeriod, narrowing);

        var exportColumns = new List<DashboardExportColumn>();
        foreach (var (key, kind) in columns)
            exportColumns.Add(new DashboardExportColumn(await TextAsync(key), kind));

        var notice = truncated
            ? string.Format(await TextAsync("Reports.Export.Truncated"), DashboardDefaults.ExportMaxRows)
            : null;
        var content = DashboardExcelWriter.Write(title, titleLines, exportColumns, rows, notice);

        return (content, $"{filePrefix}_{query.StoreId}_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }

    /// <summary>
    /// A row's name, or the given text when it has none (no site, no category).
    /// </summary>
    protected virtual async Task<string> NameOrAsync(string name, bool hasId, string missingKey) =>
        hasId && !string.IsNullOrEmpty(name) ? name : await TextAsync(missingKey);

    #endregion

    #region Orders

    /// <inheritdoc />
    public virtual Task<DashboardReportModel> PrepareOrdersReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, string month) =>
        PrepareReportAsync(DashboardReportNames.Orders, "Reports.Orders.Title", scope, branchId, period, month,
            new Dictionary<string, string>
            {
                [DashboardSectionNames.InvoicedSpend] = "col-lg-4",
                [DashboardSectionNames.MonthlySpend] = "col-lg-8"
            });

    /// <inheritdoc />
    public virtual async Task<DashboardOrderListModel> PrepareOrderListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, searchModel.Month);
        // A report a store has switched off answers no rows, as its page and export answer 404
        if (!await IsReachableAsync(DashboardReportNames.Orders, query))
            return new DashboardOrderListModel();

        var orders = await _reportService.GetOrdersAsync(query, searchModel.Page - 1, searchModel.PageSize);

        return await new DashboardOrderListModel().PrepareToGridAsync(searchModel, orders, () =>
            orders.SelectAwait(async order => new DashboardOrderRowModel
            {
                OrderId = order.OrderId,
                OrderNumber = order.CustomOrderNumber,
                PlacedOn = (await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc)).ToString("d"),
                For = DashboardOrderDisplay.For(order),
                Site = DashboardOrderDisplay.Site(order),
                Status = await _localizationService.GetLocalizedEnumAsync((OrderStatus)order.OrderStatusId),
                StatusClass = DashboardOrderDisplay.StatusClass((OrderStatus)order.OrderStatusId),
                PaymentStatus = await _localizationService.GetLocalizedEnumAsync((PaymentStatus)order.PaymentStatusId),
                Lines = order.Lines,
                Spend = await _formatter.MoneyAsync(order.Spend)
            }));
    }

    /// <inheritdoc />
    public virtual async Task<(byte[] Content, string FileName)?> PrepareOrdersExportAsync(DashboardScope scope, int branchId,
        DashboardPeriod period, string month)
    {
        if (!scope.HasStore)
            return null;

        var query = await GetQueryAsync(scope, branchId, period, month);
        if (!await IsReachableAsync(DashboardReportNames.Orders, query))
            return null;

        var (orders, truncated) = await _reportService.GetAllOrdersAsync(query, DashboardDefaults.ExportMaxRows);

        var rows = new List<object[]>();
        foreach (var order in orders)
        {
            rows.Add(new object[]
            {
                order.CustomOrderNumber,
                await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc),
                DashboardOrderDisplay.For(order),
                DashboardOrderDisplay.Site(order),
                await _localizationService.GetLocalizedEnumAsync((OrderStatus)order.OrderStatusId),
                await _localizationService.GetLocalizedEnumAsync((PaymentStatus)order.PaymentStatusId),
                order.Lines,
                order.Spend
            });
        }

        return await WriteExportAsync("Reports.Orders.Title", "orders", query, true,
        [
            ("Reports.Column.OrderNumber", DashboardExportColumnKind.Text),
            ("Reports.Column.PlacedOn", DashboardExportColumnKind.Date),
            ("Reports.Column.For", DashboardExportColumnKind.Text),
            ("Reports.Column.Site", DashboardExportColumnKind.Text),
            ("Reports.Column.Status", DashboardExportColumnKind.Text),
            ("Reports.Column.Payment", DashboardExportColumnKind.Text),
            ("Reports.Column.Lines", DashboardExportColumnKind.Integer),
            ("Reports.Column.Spend", DashboardExportColumnKind.Money)
        ], rows, truncated);
    }

    #endregion

    #region Sites

    /// <inheritdoc />
    public virtual Task<DashboardReportModel> PrepareSitesReportAsync(DashboardScope scope, int branchId, DashboardPeriod period) =>
        PrepareReportAsync(DashboardReportNames.Sites, "Reports.Sites.Title", scope, branchId, period, null,
            new Dictionary<string, string>
            {
                [DashboardSectionNames.InvoicedSpend] = "col-lg-4",
                [DashboardSectionNames.SpendByBranch] = "col-lg-8"
            });

    /// <inheritdoc />
    public virtual async Task<DashboardSiteListModel> PrepareSiteListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, null);
        if (!await IsReachableAsync(DashboardReportNames.Sites, query))
            return new DashboardSiteListModel();

        var sites = await _reportService.GetSitesAsync(query, searchModel.Page - 1, searchModel.PageSize);

        return await new DashboardSiteListModel().PrepareToGridAsync(searchModel, sites, () =>
            sites.SelectAwait(async site => new DashboardSiteRowModel
            {
                BranchId = site.BranchId,
                Name = await NameOrAsync(site.Name, site.BranchId.HasValue, "Reports.Sites.NoSite"),
                Orders = site.Orders,
                Units = site.Units,
                Spend = await _formatter.MoneyAsync(site.Spend),
                Share = ShareText(site.Share),
                AverageOrder = await _formatter.MoneyAsync(site.AverageOrder)
            }));
    }

    /// <inheritdoc />
    public virtual async Task<(byte[] Content, string FileName)?> PrepareSitesExportAsync(DashboardScope scope, int branchId, DashboardPeriod period)
    {
        if (!scope.HasStore)
            return null;

        var query = await GetQueryAsync(scope, branchId, period, null);
        if (!await IsReachableAsync(DashboardReportNames.Sites, query))
            return null;

        var (sites, truncated) = await _reportService.GetAllSitesAsync(query, DashboardDefaults.ExportMaxRows);

        var rows = new List<object[]>();
        foreach (var site in sites)
        {
            rows.Add(new object[]
            {
                await NameOrAsync(site.Name, site.BranchId.HasValue, "Reports.Sites.NoSite"),
                site.Orders,
                site.Units,
                site.Spend,
                site.Share,
                site.AverageOrder
            });
        }

        return await WriteExportAsync("Reports.Sites.Title", "sites", query, true,
        [
            ("Reports.Column.Site", DashboardExportColumnKind.Text),
            ("Reports.Column.Orders", DashboardExportColumnKind.Integer),
            ("Reports.Column.Units", DashboardExportColumnKind.Integer),
            ("Reports.Column.Spend", DashboardExportColumnKind.Money),
            ("Reports.Column.Share", DashboardExportColumnKind.Percent),
            ("Reports.Column.AverageOrder", DashboardExportColumnKind.Money)
        ], rows, truncated);
    }

    #endregion

    #region Categories

    /// <inheritdoc />
    public virtual async Task<DashboardReportModel> PrepareCategoriesReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, int? categoryId)
    {
        var model = await PrepareReportAsync(DashboardReportNames.Categories, "Reports.Categories.Title", scope, branchId, period, null,
            new Dictionary<string, string>
            {
                [DashboardSectionNames.InvoicedSpend] = "col-lg-4",
                [DashboardSectionNames.SpendByCategory] = "col-lg-8"
            });
        if (model == null || !model.HasStore)
            return model;

        (model.CategoryId, model.CategoryLabel) = await GetCategoryFilterAsync(categoryId);
        model.SearchModel.CategoryId = model.CategoryId;

        return model;
    }

    /// <inheritdoc />
    public virtual async Task<DashboardCategoryListModel> PrepareCategoryListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, null);
        if (!await IsReachableAsync(DashboardReportNames.Categories, query))
            return new DashboardCategoryListModel();

        var categories = await _reportService.GetCategoriesAsync(query, searchModel.Page - 1, searchModel.PageSize);

        return await new DashboardCategoryListModel().PrepareToGridAsync(searchModel, categories, () =>
            categories.SelectAwait(async category => new DashboardCategoryRowModel
            {
                CategoryId = category.CategoryId ?? 0,
                Name = await NameOrAsync(category.Name, category.CategoryId.HasValue, "Reports.Categories.Uncategorised"),
                Products = category.Products,
                Units = category.Units,
                Spend = await _formatter.MoneyAsync(category.Spend),
                Share = ShareText(category.Share)
            }));
    }

    /// <inheritdoc />
    public virtual async Task<DashboardProductListModel> PrepareProductListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var (categoryId, _) = await GetCategoryFilterAsync(searchModel.CategoryId);
        if (!categoryId.HasValue)
            return new DashboardProductListModel();

        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, null);
        if (!await IsReachableAsync(DashboardReportNames.Categories, query))
            return new DashboardProductListModel();

        var products = await _reportService.GetCategoryProductsAsync(query, categoryId.Value, searchModel.Page - 1, searchModel.PageSize);

        return await new DashboardProductListModel().PrepareToGridAsync(searchModel, products, () =>
            products.SelectAwait(async product => new DashboardProductRowModel
            {
                ProductId = product.ProductId,
                Name = product.Name,
                Sku = product.Sku,
                Units = product.Units,
                Spend = await _formatter.MoneyAsync(product.Spend),
                Share = ShareText(product.Share)
            }));
    }

    /// <inheritdoc />
    public virtual async Task<(byte[] Content, string FileName)?> PrepareCategoriesExportAsync(DashboardScope scope, int branchId,
        DashboardPeriod period, int? categoryId)
    {
        if (!scope.HasStore)
            return null;

        var query = await GetQueryAsync(scope, branchId, period, null);
        if (!await IsReachableAsync(DashboardReportNames.Categories, query))
            return null;

        var (filterId, filterName) = await GetCategoryFilterAsync(categoryId);
        if (!filterId.HasValue)
        {
            var (categories, truncated) = await _reportService.GetAllCategoriesAsync(query, DashboardDefaults.ExportMaxRows);

            var rows = new List<object[]>();
            foreach (var category in categories)
            {
                rows.Add(new object[]
                {
                    await NameOrAsync(category.Name, category.CategoryId.HasValue, "Reports.Categories.Uncategorised"),
                    category.Products,
                    category.Units,
                    category.Spend,
                    category.Share
                });
            }

            return await WriteExportAsync("Reports.Categories.Title", "categories", query, true,
            [
                ("Reports.Column.Category", DashboardExportColumnKind.Text),
                ("Reports.Column.Products", DashboardExportColumnKind.Integer),
                ("Reports.Column.Units", DashboardExportColumnKind.Integer),
                ("Reports.Column.Spend", DashboardExportColumnKind.Money),
                ("Reports.Column.Share", DashboardExportColumnKind.Percent)
            ], rows, truncated);
        }

        var (products, productsTruncated) = await _reportService.GetAllCategoryProductsAsync(query, filterId.Value, DashboardDefaults.ExportMaxRows);

        return await WriteExportAsync("Reports.Categories.Title", $"category_{filterId.Value}", query, true,
        [
            ("Reports.Column.Product", DashboardExportColumnKind.Text),
            ("Reports.Column.Sku", DashboardExportColumnKind.Text),
            ("Reports.Column.Units", DashboardExportColumnKind.Integer),
            ("Reports.Column.Spend", DashboardExportColumnKind.Money),
            ("Reports.Column.CategoryShare", DashboardExportColumnKind.Percent)
        ], products.Select(product => new object[] { product.Name, product.Sku, product.Units, product.Spend, product.Share }), productsTruncated,
            string.Format(await TextAsync("Reports.Export.Category"), filterName));
    }

    #endregion

    #region Open orders

    /// <summary>
    /// Whole days since an order was placed.
    /// </summary>
    protected static int DaysWaiting(DateTime createdOnUtc) =>
        Math.Max(0, (int)Math.Floor((DateTime.UtcNow - createdOnUtc).TotalDays));

    /// <inheritdoc />
    public virtual async Task<DashboardReportModel> PrepareOpenOrdersReportAsync(DashboardScope scope, int branchId, DashboardPeriod period, bool lateOnly)
    {
        var model = await PrepareReportAsync(DashboardReportNames.OpenOrders, "Reports.OpenOrders.Title", scope, branchId, period, null,
            new Dictionary<string, string>
            {
                [DashboardSectionNames.OpenOrders] = "col-lg-4",
                [DashboardSectionNames.AttentionBar] = "col-lg-8"
            });
        if (model == null)
            return null;

        model.UsesPeriod = false;
        model.LateOnly = lateOnly;
        model.SearchModel.LateOnly = lateOnly;

        return model;
    }

    /// <inheritdoc />
    public virtual async Task<DashboardOpenOrderListModel> PrepareOpenOrderListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, null);
        if (!await IsReachableAsync(DashboardReportNames.OpenOrders, query))
            return new DashboardOpenOrderListModel();

        var orders = await _reportService.GetOpenOrdersAsync(query, searchModel.LateOnly, searchModel.Page - 1, searchModel.PageSize);
        var late = await TextAsync("Reports.OpenOrders.Late");

        return await new DashboardOpenOrderListModel().PrepareToGridAsync(searchModel, orders, () =>
            orders.SelectAwait(async order => new DashboardOpenOrderRowModel
            {
                OrderId = order.OrderId,
                OrderNumber = order.CustomOrderNumber,
                PlacedOn = (await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc)).ToString("d"),
                DaysWaiting = DaysWaiting(order.CreatedOnUtc),
                For = DashboardOrderDisplay.For(order),
                Site = DashboardOrderDisplay.Site(order),
                Status = await _localizationService.GetLocalizedEnumAsync((OrderStatus)order.OrderStatusId),
                StatusClass = DashboardOrderDisplay.StatusClass((OrderStatus)order.OrderStatusId),
                ShippingStatus = await _localizationService.GetLocalizedEnumAsync((ShippingStatus)order.ShippingStatusId),
                Spend = await _formatter.MoneyAsync(order.Spend),
                Late = order.Late ? late : string.Empty
            }));
    }

    /// <inheritdoc />
    public virtual async Task<(byte[] Content, string FileName)?> PrepareOpenOrdersExportAsync(DashboardScope scope, int branchId, bool lateOnly)
    {
        if (!scope.HasStore)
            return null;

        var query = await GetQueryAsync(scope, branchId, DashboardPeriod.FinancialYearToDate, null);
        if (!await IsReachableAsync(DashboardReportNames.OpenOrders, query))
            return null;

        var (orders, truncated) = await _reportService.GetAllOpenOrdersAsync(query, lateOnly, DashboardDefaults.ExportMaxRows);
        var late = await TextAsync("Reports.OpenOrders.Late");

        var rows = new List<object[]>();
        foreach (var order in orders)
        {
            rows.Add(new object[]
            {
                order.CustomOrderNumber,
                await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc),
                DaysWaiting(order.CreatedOnUtc),
                DashboardOrderDisplay.For(order),
                DashboardOrderDisplay.Site(order),
                await _localizationService.GetLocalizedEnumAsync((OrderStatus)order.OrderStatusId),
                await _localizationService.GetLocalizedEnumAsync((ShippingStatus)order.ShippingStatusId),
                order.Spend,
                order.Late ? late : string.Empty
            });
        }

        var narrowing = lateOnly ? new[] { await TextAsync("Reports.Export.LateOnly") } : [];

        return await WriteExportAsync("Reports.OpenOrders.Title", "open_orders", query, false,
        [
            ("Reports.Column.OrderNumber", DashboardExportColumnKind.Text),
            ("Reports.Column.PlacedOn", DashboardExportColumnKind.Date),
            ("Reports.Column.DaysWaiting", DashboardExportColumnKind.Integer),
            ("Reports.Column.For", DashboardExportColumnKind.Text),
            ("Reports.Column.Site", DashboardExportColumnKind.Text),
            ("Reports.Column.Status", DashboardExportColumnKind.Text),
            ("Reports.Column.Shipping", DashboardExportColumnKind.Text),
            ("Reports.Column.Spend", DashboardExportColumnKind.Money),
            ("Reports.Column.Late", DashboardExportColumnKind.Text)
        ], rows, truncated, narrowing);
    }

    #endregion

    #region Subsidy

    /// <summary>
    /// An ordering period as text: its first and last day (store-local dates, shown as they are).
    /// </summary>
    protected static string PeriodText(DashboardSubsidyRow row) =>
        $"{row.PeriodStart:d} – {row.PeriodEnd:d}";

    /// <inheritdoc />
    public virtual async Task<DashboardReportModel> PrepareSubsidyReportAsync(DashboardScope scope, int branchId, DashboardPeriod period)
    {
        var model = await PrepareReportAsync(DashboardReportNames.Subsidy, "Reports.Subsidy.Title", scope, branchId, period, null,
            new Dictionary<string, string>
            {
                [DashboardSectionNames.SubsidyOverview] = "col-12"
            });
        if (model != null)
            model.UsesPeriod = false;

        return model;
    }

    /// <inheritdoc />
    public virtual async Task<DashboardSubsidyListModel> PrepareSubsidyListModelAsync(DashboardScope scope, DashboardReportSearchModel searchModel)
    {
        var query = await GetQueryAsync(scope, searchModel.BranchId, searchModel.Period, null);
        if (!await IsReachableAsync(DashboardReportNames.Subsidy, query))
            return new DashboardSubsidyListModel();

        var subsidies = await _reportService.GetSubsidiesAsync(query, searchModel.Page - 1, searchModel.PageSize);

        return await new DashboardSubsidyListModel().PrepareToGridAsync(searchModel, subsidies, () =>
            subsidies.SelectAwait(async row => new DashboardSubsidyRowModel
            {
                PackName = row.PackName,
                Site = await NameOrAsync(row.Branch, row.BranchId.HasValue, "Reports.Sites.NoSite"),
                Subsidy = row.SubsidyName,
                Period = PeriodText(row),
                Allocated = await _formatter.MoneyAsync(row.Allocated),
                Used = await _formatter.MoneyAsync(row.Used),
                Remaining = await _formatter.MoneyAsync(row.Remaining),
                PercentUsed = row.PercentUsed is { } percent ? ShareText(percent) : string.Empty
            }));
    }

    /// <inheritdoc />
    public virtual async Task<(byte[] Content, string FileName)?> PrepareSubsidyExportAsync(DashboardScope scope, int branchId)
    {
        if (!scope.HasStore)
            return null;

        var query = await GetQueryAsync(scope, branchId, DashboardPeriod.FinancialYearToDate, null);
        if (!await IsReachableAsync(DashboardReportNames.Subsidy, query))
            return null;

        var (subsidies, truncated) = await _reportService.GetAllSubsidiesAsync(query, DashboardDefaults.ExportMaxRows);

        var rows = new List<object[]>();
        foreach (var row in subsidies)
        {
            rows.Add(new object[]
            {
                row.PackName,
                await NameOrAsync(row.Branch, row.BranchId.HasValue, "Reports.Sites.NoSite"),
                row.SubsidyName,
                row.PeriodStart,
                row.PeriodEnd,
                row.Allocated,
                row.Used,
                row.Remaining,
                row.PercentUsed
            });
        }

        return await WriteExportAsync("Reports.Subsidy.Title", "subsidy", query, false,
        [
            ("Reports.Column.PackName", DashboardExportColumnKind.Text),
            ("Reports.Column.Site", DashboardExportColumnKind.Text),
            ("Reports.Column.Subsidy", DashboardExportColumnKind.Text),
            ("Reports.Column.PeriodStart", DashboardExportColumnKind.Date),
            ("Reports.Column.PeriodEnd", DashboardExportColumnKind.Date),
            ("Reports.Column.Allocated", DashboardExportColumnKind.Money),
            ("Reports.Column.Used", DashboardExportColumnKind.Money),
            ("Reports.Column.Remaining", DashboardExportColumnKind.Money),
            ("Reports.Column.PercentUsed", DashboardExportColumnKind.Percent)
        ], rows, truncated);
    }

    #endregion
}
