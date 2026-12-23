using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Primitives;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Web.Controllers;
using Nop.Web.Models.Checkout;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Keeps nop's checkout on the address of the customer's branch, in the stores that deliver orders without a packname only
/// there.
/// </summary>
/// <remarks>
/// <para>
/// nop's checkout lets the customer pick or type any delivery address, and reads shipping rates and tax from the one it
/// saved last. So the branch's address is made the customer's shipping address before <b>every</b> action of the checkout,
/// and an action that would save another one is given the branch's instead. The placement sets it once more
/// (<c>OrderProcessingOverrideService.PlaceOrderAsync</c>), for payment methods that place an order without these pages.
/// </para>
/// <para>
/// A cart that cannot be ordered (<see cref="IShoppingCartOverrideService.GetBranchDeliveryWarningAsync"/>) goes back to
/// the cart page, which says why. A post of nop's one-page checkout is refused with 403 instead: its script then goes to
/// the cart page itself, where a redirect would show nothing.
/// </para>
/// <para>
/// Collecting the order in a store stays the customer's choice. A customer with a packname never gets here:
/// <see cref="PackNameCheckoutRedirectFilter"/> runs first and sends them to the packname checkout.
/// </para>
/// </remarks>
public class BranchDeliveryCheckoutFilter : CoreActionFilter, IAsyncActionFilter
{
    #region Fields

    /// <summary>
    /// The form field that says the customer collects the order, as nop's _PickupPoints view posts it
    /// </summary>
    public const string PickupField = "PickupInStore";

    /// <summary>
    /// The form field nop's one-page checkout reads the chosen delivery address from
    /// </summary>
    public const string AddressField = "shipping_address_id";

    protected readonly BranchDeliveryContext _branchDeliveryContext;

    //lazy: this filter is built for every request, and only nop's checkout pages use them
    protected readonly Lazy<IBranchDeliveryService> _branchDeliveryService;
    protected readonly Lazy<IShoppingCartOverrideService> _shoppingCartService;
    protected readonly IStoreContext _storeContext;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public BranchDeliveryCheckoutFilter(BranchDeliveryContext branchDeliveryContext,
        Lazy<IBranchDeliveryService> branchDeliveryService,
        Lazy<IShoppingCartOverrideService> shoppingCartService,
        IStoreContext storeContext,
        IWorkContext workContext)
    {
        _branchDeliveryContext = branchDeliveryContext;
        _branchDeliveryService = branchDeliveryService;
        _shoppingCartService = shoppingCartService;
        _storeContext = storeContext;
        _workContext = workContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The posted form with the delivery address replaced
    /// </summary>
    /// <param name="form">The form as posted</param>
    /// <param name="addressId">The address to deliver to</param>
    /// <returns>The form nop's action reads</returns>
    private static FormCollection WithDeliveryAddress(IFormCollection form, int addressId)
    {
        var fields = form.ToDictionary(field => field.Key, field => field.Value, StringComparer.OrdinalIgnoreCase);
        fields[AddressField] = new StringValues(addressId.ToString());

        return new FormCollection(fields, form.Files);
    }

    /// <summary>
    /// Whether the posted form says the customer collects the order, read as nop reads it
    /// </summary>
    private static bool IsPickup(IFormCollection form) =>
        bool.TryParse(form[PickupField].FirstOrDefault(), out var pickup) && pickup;

    /// <summary>
    /// Gives nop's action the branch's address wherever it would save another delivery address
    /// </summary>
    /// <param name="context">The action context</param>
    /// <param name="method">The name of nop's method</param>
    /// <param name="addressId">The customer's copy of the branch's address</param>
    private static void SetDeliveryAddress(ActionExecutingContext context, string method, int addressId)
    {
        var arguments = context.ActionArguments;

        //"ship to the same address" makes the billing address the delivery address
        foreach (var model in arguments.Values.OfType<CheckoutBillingAddressModel>())
            model.ShipToSameAddress = false;

        switch (method)
        {
            case nameof(CheckoutController.SelectBillingAddress):
                arguments["shipToSameAddress"] = false;
                break;

            case nameof(CheckoutController.SelectShippingAddress):
                arguments["addressId"] = addressId;
                break;

            case nameof(CheckoutController.OpcSaveShipping):
                if (arguments.TryGetValue("form", out var opcForm) && opcForm is IFormCollection posted)
                    arguments["form"] = WithDeliveryAddress(posted, addressId);
                break;

            //the page posts no new address: the customer either collects the order or goes on with the branch's address
            case nameof(CheckoutController.NewShippingAddress):
                if (!(arguments.TryGetValue("form", out var pageForm) && pageForm is IFormCollection page && IsPickup(page)))
                    context.Result = new RedirectToRouteResult(NopRouteNames.Standard.CHECKOUT_SELECT_SHIPPING_ADDRESS, new { addressid = addressId });
                break;

            //the page does not offer them; the first would price the order's shipping for the edited address
            case nameof(CheckoutController.SaveEditShippingAddress):
            case nameof(CheckoutController.DeleteEditShippingAddress):
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                break;
        }
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!IsController<CheckoutController>(context.Controller)
            || context.ActionDescriptor is not ControllerActionDescriptor actionDescriptor
            || actionDescriptor.MethodInfo.Name == nameof(CheckoutController.Completed))
        {
            await next();
            return;
        }

        var store = await _storeContext.GetCurrentStoreAsync();

        if (!await _branchDeliveryService.Value.IsLimitedAsync(store.Id))
        {
            await next();
            return;
        }

        var customer = await _workContext.GetCurrentCustomerAsync();
        var cart = await _shoppingCartService.Value.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

        if (cart.Count > 0)
        {
            if (await _shoppingCartService.Value.GetBranchDeliveryWarningAsync(cart) != null)
            {
                context.Result = IsGet(context.HttpContext) || !IsAjaxRequest(context.HttpContext)
                    ? new RedirectToRouteResult(NopRouteNames.General.CART, null)
                    : new StatusCodeResult(StatusCodes.Status403Forbidden);

                return;
            }

            //null for an exchange replacement whose customer is in no branch: it keeps nop's own address step
            _branchDeliveryContext.Delivery = await _branchDeliveryService.Value.SetDeliveryAddressAsync(customer, store.Id);

            if (_branchDeliveryContext.Delivery is { } delivery)
                SetDeliveryAddress(context, actionDescriptor.MethodInfo.Name, delivery.Address.Id);

            if (context.Result != null)
                return;
        }

        await next();
    }

    #endregion
}
