using Microsoft.AspNetCore.Mvc;
using Nop.Plugin.Integration.Odoo.Factories;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Orders;
using Nop.Web.Framework.Components;
using Nop.Web.Models.Order;

namespace Nop.Plugin.Integration.Odoo.Components;

/// <summary>
/// The Odoo card of the customer's order page (zone <c>orderdetails_page_beforeproducts</c>): the Odoo orders, what
/// was shipped and is still to come, the deliveries with their con notes, and the invoices. nop's order page has
/// already checked the order is the customer's. Drawn from the kept status: the storefront never calls Odoo.
/// </summary>
public class OdooOrderStatusViewComponent : NopViewComponent
{
    #region Fields

    protected readonly IOdooOrderStatusModelFactory _modelFactory;
    protected readonly IOrderService _orderService;
    protected readonly IOrderSyncService _orderSyncService;

    #endregion

    #region Ctor

    public OdooOrderStatusViewComponent(IOdooOrderStatusModelFactory modelFactory,
        IOrderService orderService,
        IOrderSyncService orderSyncService)
    {
        _modelFactory = modelFactory;
        _orderService = orderService;
        _orderSyncService = orderSyncService;
    }

    #endregion

    #region Methods

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        if (additionalData is not OrderDetailsModel { Id: > 0, PrintMode: false } orderModel)
            return Content(string.Empty);

        var order = await _orderService.GetOrderByIdAsync(orderModel.Id);
        if (order == null || order.Deleted)
            return Content(string.Empty);

        var model = await _modelFactory.PreparePublicModelAsync(order, await _orderSyncService.GetStatusCardAsync(order.Id, readIfStale: false));
        if (model == null)
            return Content(string.Empty);

        return View(OdooConstants.PublicOrderStatusView, model);
    }

    #endregion
}
