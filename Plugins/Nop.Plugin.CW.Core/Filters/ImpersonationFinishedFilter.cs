using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Web.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Sends a member of staff back to the return they came from when they finish acting as a customer of another store.
/// </summary>
/// <remarks>
/// nop ends the session in its log-out action and opens the customer's page in the admin area of the store the browser
/// is on. A session a link opened goes back to the store and the return it was asked for on instead, and the sign-in the
/// link made here ends with it. A session started any other way, and a real log-out, are left to nop.
/// </remarks>
public class ImpersonationFinishedFilter : IAsyncActionFilter
{
    #region Fields

    protected readonly ICustomersLogic _customersLogic;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public ImpersonationFinishedFilter(ICustomersLogic customersLogic,
        IWorkContext workContext)
    {
        _customersLogic = customersLogic;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller is not CustomerController
            || context.ActionDescriptor is not ControllerActionDescriptor { MethodInfo.Name: nameof(CustomerController.Logout) })
        {
            await next();
            return;
        }

        var customer = await _workContext.GetCurrentCustomerAsync();
        var owner = _workContext.OriginalCustomerIfImpersonated;

        var executed = await next();

        if (owner == null || executed.Exception != null)
            return;

        var returnUrl = await _customersLogic.FinishImpersonationAsync(owner, customer);

        if (returnUrl != null)
            executed.Result = new RedirectResult(returnUrl);
    }

    #endregion
}