using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Plugin.CW.Dashboard.Settings;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Security;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// The attention bar: open orders not shipped after the store's threshold.
/// </summary>
public class AttentionBarSection : IDashboardSection
{
    protected readonly IDashboardQueryService _queryService;
    protected readonly ISettingService _settingService;

    public AttentionBarSection(IDashboardQueryService queryService, ISettingService settingService)
    {
        _queryService = queryService;
        _settingService = settingService;
    }

    public string SystemName => DashboardSectionNames.AttentionBar;

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_AttentionBar.cshtml";

    public Task<bool> IsAvailableAsync(DashboardQuery query) => Task.FromResult(true);

    public async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var alerts = await _queryService.GetOrderAlertsAsync(query);
        var settings = await _settingService.LoadSettingAsync<DashboardSettings>(query.StoreId);

        return new DashboardAttentionModel
        {
            DelayedOrders = alerts.DelayedOrders,
            DelayedOrderDays = settings.DelayedOrderDays
        };
    }
}

/// <summary>
/// The five latest orders in scope, whatever the period.
/// </summary>
public class LatestOrdersSection : IDashboardSection
{
    protected readonly IDateTimeHelper _dateTimeHelper;
    protected readonly IDashboardFormatter _formatter;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPermissionService _permissionService;
    protected readonly IDashboardQueryService _queryService;

    public LatestOrdersSection(IDateTimeHelper dateTimeHelper,
        IDashboardFormatter formatter,
        ILocalizationService localizationService,
        IPermissionService permissionService,
        IDashboardQueryService queryService)
    {
        _dateTimeHelper = dateTimeHelper;
        _formatter = formatter;
        _localizationService = localizationService;
        _permissionService = permissionService;
        _queryService = queryService;
    }

    public string SystemName => DashboardSectionNames.LatestOrders;

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_LatestOrders.cshtml";

    public Task<bool> IsAvailableAsync(DashboardQuery query) => Task.FromResult(true);

    public async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var model = new DashboardLatestOrdersModel
        {
            CanViewOrders = await _permissionService.AuthorizeAsync(StandardPermission.Orders.ORDERS_VIEW)
        };

        foreach (var order in await _queryService.GetLatestOrdersAsync(query))
        {
            var status = (OrderStatus)order.OrderStatusId;

            model.Rows.Add(new DashboardLatestOrderRowModel
            {
                OrderId = order.OrderId,
                OrderNumber = order.CustomOrderNumber,
                For = DashboardOrderDisplay.For(order),
                Site = DashboardOrderDisplay.Site(order),
                Total = await _formatter.MoneyAsync(order.Spend),
                Status = await _localizationService.GetLocalizedEnumAsync(status),
                StatusClass = DashboardOrderDisplay.StatusClass(status),
                CreatedOn = (await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc)).ToString("d")
            });
        }

        return model;
    }
}
