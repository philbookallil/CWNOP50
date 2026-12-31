using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Web.Areas.Admin.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Refuses to delete a return unless it was rejected or cancelled and put none of its units back in stock.
/// </summary>
/// <remarks>
/// <para>
/// nop deletes the row of the return and nothing else. The units of a deleted return count as never returned, so the
/// customer could return them again while the store credit and the replacement of the first return stay; the units it
/// put back would be put back again when the order is cancelled; and an undecided return would leave the request it
/// belongs to waiting for a decision that cannot come. A rejected or cancelled return has already released its units
/// and is a decided item of its request.
/// </para>
/// <para>
/// <b>Matched on nop's controller type and method name.</b> <c>ReturnsController</c> derives from nop's
/// <c>ReturnRequestController</c>, so the delete is reachable under both controller names; the type test covers both.
/// </para>
/// <para>
/// <b>No feature-switch check.</b> The stock, the credit and the units exist whatever the switches say now.
/// </para>
/// </remarks>
public class ReturnRequestDeleteGuardFilter : IAsyncActionFilter
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly IReturnRequestService _returnRequestService;

    #endregion

    #region Ctor

    public ReturnRequestDeleteGuardFilter(ILocalizationService localizationService,
        INotificationService notificationService,
        IReturnRequestService returnRequestService)
    {
        _localizationService = localizationService;
        _notificationService = notificationService;
        _returnRequestService = returnRequestService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Whether deleting the return changes nothing for the stock, the customer or the rest of its request
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    protected static bool CanBeDeleted(ReturnRequest returnRequest) =>
        ExchangesHelper.IsRejectedReturnRequestStatus(returnRequest.ReturnRequestStatus)
            && returnRequest.ReturnedQuantity <= 0;

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller is not ReturnRequestController
            || context.ActionDescriptor is not ControllerActionDescriptor { MethodInfo.Name: nameof(ReturnRequestController.Delete) }
            || !context.ActionArguments.TryGetValue("id", out var value)
            || value is not int id)
        {
            await next();
            return;
        }

        //nop answers for a return that does not exist
        var returnRequest = await _returnRequestService.GetReturnRequestByIdAsync(id);

        if (returnRequest == null || CanBeDeleted(returnRequest))
        {
            await next();
            return;
        }

        _notificationService.ErrorNotification(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.Delete.NotAllowed"));

        //back to the return's own page, where the delete button was
        context.Result = new RedirectToActionResult(nameof(ReturnRequestController.Edit), "ReturnRequest", new { id });
    }

    #endregion
}