using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Factories;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Orders;
using Nop.Services.Security;
using Nop.Web.Framework.Components;
using Nop.Web.Framework.Models;

namespace Nop.Plugin.Integration.Odoo.Components;

/// <summary>
/// The Odoo card of the admin order page (zone <c>order_details_block</c>): drawn from the kept status, never
/// waiting for Odoo. When the status is stale its script reloads the card through <c>OdooAdmin/OrderStatusCard</c>
/// once the page has loaded.
/// </summary>
public class OdooOrderStatusAdminViewComponent : NopViewComponent
{
    #region Fields

    protected readonly IOdooOrderStatusModelFactory _modelFactory;
    protected readonly IOrderService _orderService;
    protected readonly IOrderSyncService _orderSyncService;
    protected readonly IPermissionService _permissionService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public OdooOrderStatusAdminViewComponent(IOdooOrderStatusModelFactory modelFactory,
        IOrderService orderService,
        IOrderSyncService orderSyncService,
        IPermissionService permissionService,
        IWorkContext workContext)
    {
        _modelFactory = modelFactory;
        _orderService = orderService;
        _orderSyncService = orderSyncService;
        _permissionService = permissionService;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        if (additionalData is not BaseNopEntityModel { Id: > 0 } orderModel
            || await _workContext.GetCurrentVendorAsync() != null
            || !await _permissionService.AuthorizeAsync(StandardPermission.Orders.ORDERS_VIEW))
            return Content(string.Empty);

        var order = await _orderService.GetOrderByIdAsync(orderModel.Id);
        if (order == null)
            return Content(string.Empty);

        var send = await _orderSyncService.GetStatusCardAsync(order.Id, readIfStale: false);
        if (send == null && (order.Deleted || order.OrderStatus == OrderStatus.Cancelled))
            return Content(string.Empty);

        return View(OdooConstants.AdminOrderStatusFrameView, await _modelFactory.PrepareAdminModelAsync(order, send));
    }

    #endregion
}
