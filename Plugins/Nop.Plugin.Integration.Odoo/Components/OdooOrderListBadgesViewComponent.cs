using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Services.Security;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.Integration.Odoo.Components;

/// <summary>
/// Puts an "Odoo: …" badge on the admin order lists (<i>Sales › Orders</i> and a customer's <i>Orders</i> tab).
/// nop's grids offer no seam for a column, so this draws a config div and registers a script that, after each draw,
/// asks <c>OdooAdmin/OrderBadges</c> for the orders on the page and appends the badges to their order status cells.
/// One request per page.
/// </summary>
public class OdooOrderListBadgesViewComponent : NopViewComponent
{
    #region Fields

    protected readonly IPermissionService _permissionService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public OdooOrderListBadgesViewComponent(IPermissionService permissionService,
        IWorkContext workContext)
    {
        _permissionService = permissionService;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        if (await _workContext.GetCurrentVendorAsync() != null
            || !await _permissionService.AuthorizeAsync(StandardPermission.Orders.ORDERS_VIEW))
            return Content(string.Empty);

        return View(OdooConstants.OrderListBadgesView);
    }

    #endregion
}
