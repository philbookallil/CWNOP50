using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Services.Messages;
using Nop.Web.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.CW.Core.Controllers;

/// <summary>
/// Opens the session of a member of staff who acts as a customer of this store, asked for on another store
/// </summary>
/// <remarks>
/// They are usually a visitor here until the link signs them in, so it works even when the store asks for a sign-in or
/// is closed to visitors. The token is the only credential.
/// </remarks>
public class ImpersonationController : BasePublicController
{
    #region Fields

    protected readonly ICustomersLogic _customersLogic;
    protected readonly INotificationService _notificationService;

    #endregion

    #region Ctor

    public ImpersonationController(ICustomersLogic customersLogic,
        INotificationService notificationService)
    {
        _customersLogic = customersLogic;
        _notificationService = notificationService;
    }

    #endregion

    #region Methods

    [HttpGet]
    //available even when navigation is not allowed
    [CheckAccessPublicStore(ignore: true)]
    //available even when a store is closed
    [CheckAccessClosedStore(ignore: true)]
    //the address carries no language code
    [CheckLanguageSeoCode(ignore: true)]
    public virtual async Task<IActionResult> Start(string token)
    {
        try
        {
            await _customersLogic.ImpersonateByTokenAsync(token);
        }
        catch (NopException exception)
        {
            _notificationService.ErrorNotification(exception.Message);

            return RedirectToRoute(NopRouteNames.General.HOMEPAGE);
        }

        //the replacement waits in the customer's cart
        return RedirectToRoute(NopRouteNames.General.CART);
    }

    #endregion
}