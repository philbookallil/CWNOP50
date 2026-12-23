using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.Filters;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Web.Controllers;
using Nop.Web.Models.Checkout;
using NUnit.Framework;

namespace CW.Tests.Core.Filters;

/// <summary>
/// nop's checkout in a store that delivers orders without a packname only to the customer's branch: whatever address the
/// page or a script sends, nop's action gets the branch's
/// </summary>
[TestFixture]
public class BranchDeliveryCheckoutFilterTests
{
    private const int BRANCH_COPY = 101;

    private readonly Customer _customer = new() { Id = 7 };
    private List<ShoppingCartItem> _lines = null!;
    private BranchDeliveryContext _context = null!;
    private Mock<IBranchDeliveryService> _delivery = null!;
    private Mock<IShoppingCartOverrideService> _cart = null!;
    private BranchDeliveryCheckoutFilter _filter = null!;

    [SetUp]
    public void SetUp()
    {
        _lines = [new ShoppingCartItem { Id = 1 }];
        _context = new BranchDeliveryContext();

        _delivery = new Mock<IBranchDeliveryService>();
        _delivery.Setup(mock => mock.IsLimitedAsync(5)).ReturnsAsync(true);
        _delivery.Setup(mock => mock.SetDeliveryAddressAsync(_customer, 5)).ReturnsAsync(new BranchDelivery(new Address { Id = BRANCH_COPY }, "Northside"));

        _cart = new Mock<IShoppingCartOverrideService>();
        _cart.Setup(mock => mock.GetShoppingCartAsync(_customer, ShoppingCartType.ShoppingCart, 5, null, null, null, null)).ReturnsAsync(() => _lines);

        var store = new Mock<IStoreContext>();
        store.Setup(mock => mock.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 5 });
        var work = new Mock<IWorkContext>();
        work.Setup(mock => mock.GetCurrentCustomerAsync()).ReturnsAsync(_customer);

        _filter = new BranchDeliveryCheckoutFilter(_context, new Lazy<IBranchDeliveryService>(() => _delivery.Object),
            new Lazy<IShoppingCartOverrideService>(() => _cart.Object), store.Object, work.Object);
    }

    private void TheCartIsRefused() => _cart.Setup(mock => mock.GetBranchDeliveryWarningAsync(_lines)).ReturnsAsync("Contact the store");

    /// <summary>
    /// Runs the filter for one of nop's methods, which has to exist with the arguments given
    /// </summary>
    private async Task<(IActionResult? result, bool reachedAction, IDictionary<string, object?> arguments)> RunAsync<TController>(string httpMethod,
        string methodName, Dictionary<string, object?>? arguments = null, bool byScript = false) where TController : Controller
    {
        var method = typeof(TController).GetMethods().Single(info => info.Name == methodName);
        (arguments ?? []).Keys.Should().BeSubsetOf(method.GetParameters().Select(parameter => parameter.Name));

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = httpMethod;
        if (byScript)
            httpContext.Request.Headers.XRequestedWith = "XMLHttpRequest";
        var controller = RuntimeHelpers.GetUninitializedObject(typeof(TController));
        var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor { ActionName = methodName, MethodInfo = method });
        var executing = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments ?? new Dictionary<string, object?>(), controller);
        var reachedAction = false;

        await _filter.OnActionExecutionAsync(executing, () =>
        {
            reachedAction = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller));
        });

        return (executing.Result, reachedAction, executing.ActionArguments);
    }

    private static FormCollection Form(params (string key, StringValues value)[] fields) =>
        new(fields.ToDictionary(field => field.key, field => field.value));

    [TestCase(nameof(CheckoutController.Index))]
    [TestCase(nameof(CheckoutController.OnePageCheckout))]
    [TestCase(nameof(CheckoutController.ShippingMethod))]
    [TestCase(nameof(CheckoutController.Confirm))]
    public async Task Every_page_sets_the_branchs_address_first(string method)
    {
        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Get, method);

        result.Should().BeNull();
        reachedAction.Should().BeTrue();
        _context.Delivery!.BranchName.Should().Be("Northside");
    }

    [Test]
    public async Task A_refused_cart_goes_back_to_the_cart_page()
    {
        TheCartIsRefused();

        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.Index));

        reachedAction.Should().BeFalse();
        result.Should().BeOfType<RedirectToRouteResult>().Which.RouteName.Should().Be(NopRouteNames.General.CART);
        _delivery.Verify(mock => mock.SetDeliveryAddressAsync(It.IsAny<Customer>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_post_of_a_page_with_a_refused_cart_goes_back_to_the_cart_page()
    {
        TheCartIsRefused();

        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Post, nameof(CheckoutController.ConfirmOrder));

        reachedAction.Should().BeFalse();
        result.Should().BeOfType<RedirectToRouteResult>().Which.RouteName.Should().Be(NopRouteNames.General.CART);
    }

    [Test]
    public async Task A_post_of_the_one_page_checkout_with_a_refused_cart_is_forbidden()
    {
        TheCartIsRefused();

        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Post, nameof(CheckoutController.OpcConfirmOrder), byScript: true);

        reachedAction.Should().BeFalse();
        result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task In_any_other_store_the_checkout_is_nops()
    {
        TheCartIsRefused();
        _delivery.Setup(mock => mock.IsLimitedAsync(5)).ReturnsAsync(false);
        var arguments = new Dictionary<string, object?> { ["addressId"] = 40 };

        var (_, reachedAction, after) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.SelectShippingAddress), arguments);

        reachedAction.Should().BeTrue();
        after["addressId"].Should().Be(40);
        _context.Delivery.Should().BeNull();
        _cart.VerifyNoOtherCalls();
    }

    [Test]
    public async Task An_empty_cart_is_left_to_nop()
    {
        _lines.Clear();

        var (_, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.Index));

        reachedAction.Should().BeTrue();
        _delivery.Verify(mock => mock.SetDeliveryAddressAsync(It.IsAny<Customer>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task The_completed_page_and_the_cart_page_are_left_alone()
    {
        TheCartIsRefused();

        (await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.Completed))).reachedAction.Should().BeTrue();
        (await RunAsync<ShoppingCartController>(HttpMethods.Get, nameof(ShoppingCartController.Cart))).reachedAction.Should().BeTrue();
        _delivery.VerifyNoOtherCalls();
    }

    /// <summary>
    /// An exchange replacement whose customer is in no branch
    /// </summary>
    [Test]
    public async Task A_cart_that_can_be_ordered_without_a_branch_keeps_nops_address_step()
    {
        _delivery.Setup(mock => mock.SetDeliveryAddressAsync(_customer, 5)).ReturnsAsync((BranchDelivery)null!);

        var (_, reachedAction, after) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.SelectShippingAddress),
            new Dictionary<string, object?> { ["addressId"] = 40 });

        reachedAction.Should().BeTrue();
        after["addressId"].Should().Be(40);
    }

    [TestCase(nameof(CheckoutController.OpcSaveBilling))]
    [TestCase(nameof(CheckoutController.NewBillingAddress))]
    public async Task The_billing_address_never_becomes_the_delivery_address(string method)
    {
        var model = new CheckoutBillingAddressModel { ShipToSameAddress = true };

        await RunAsync<CheckoutController>(HttpMethods.Post, method, new Dictionary<string, object?> { ["model"] = model });

        model.ShipToSameAddress.Should().BeFalse();
    }

    [Test]
    public async Task Choosing_a_billing_address_never_ships_to_it()
    {
        var (_, _, after) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.SelectBillingAddress),
            new Dictionary<string, object?> { ["addressId"] = 40, ["shipToSameAddress"] = true });

        after["shipToSameAddress"].Should().Be(false);
        after["addressId"].Should().Be(40, "the billing address is the customer's choice");
    }

    [Test]
    public async Task Choosing_a_delivery_address_chooses_the_branchs()
    {
        var (_, _, after) = await RunAsync<CheckoutController>(HttpMethods.Get, nameof(CheckoutController.SelectShippingAddress),
            new Dictionary<string, object?> { ["addressId"] = 40 });

        after["addressId"].Should().Be(BRANCH_COPY);
    }

    [TestCase("40")]
    [TestCase("")]
    [TestCase(null)]
    public async Task The_one_page_checkout_saves_the_branchs_address_whatever_was_posted(string? posted)
    {
        var form = posted == null
            ? Form(("PickupInStore", "false"))
            : Form(("PickupInStore", "false"), (BranchDeliveryCheckoutFilter.AddressField, posted));

        var (_, reachedAction, after) = await RunAsync<CheckoutController>(HttpMethods.Post, nameof(CheckoutController.OpcSaveShipping),
            new Dictionary<string, object?> { ["form"] = form });

        reachedAction.Should().BeTrue();
        var seen = after["form"].Should().BeAssignableTo<IFormCollection>().Subject;
        seen[BranchDeliveryCheckoutFilter.AddressField].ToString().Should().Be(BRANCH_COPY.ToString());
        seen["PickupInStore"].ToString().Should().Be("false", "the rest of the form is as posted");
    }

    [Test]
    public async Task The_address_page_goes_on_with_the_branchs_address()
    {
        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Post, nameof(CheckoutController.NewShippingAddress),
            new Dictionary<string, object?> { ["form"] = Form(("nextstep", "")) });

        reachedAction.Should().BeFalse();
        var redirect = result.Should().BeOfType<RedirectToRouteResult>().Subject;
        redirect.RouteName.Should().Be(NopRouteNames.Standard.CHECKOUT_SELECT_SHIPPING_ADDRESS);
        redirect.RouteValues!["addressid"].Should().Be(BRANCH_COPY);
    }

    [Test]
    public async Task The_address_page_lets_the_customer_collect_the_order()
    {
        //a ticked checkbox posts its value and the hidden field's
        var (_, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Post, nameof(CheckoutController.NewShippingAddress),
            new Dictionary<string, object?> { ["form"] = Form((BranchDeliveryCheckoutFilter.PickupField, new StringValues(["true", "false"]))) });

        reachedAction.Should().BeTrue();
    }

    [TestCase(nameof(CheckoutController.SaveEditShippingAddress))]
    [TestCase(nameof(CheckoutController.DeleteEditShippingAddress))]
    public async Task Editing_the_delivery_address_is_forbidden(string method)
    {
        var (result, reachedAction, _) = await RunAsync<CheckoutController>(HttpMethods.Post, method);

        reachedAction.Should().BeFalse();
        result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    /// <summary>
    /// The delivery address reaches nop's checkout only through the methods this filter answers for. A method added by a
    /// nop upgrade that takes a delivery address has to be looked at
    /// </summary>
    [Test]
    public void No_other_method_of_nops_checkout_takes_a_delivery_address()
    {
        typeof(CheckoutController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(method => method.GetParameters().Any(parameter => parameter.ParameterType == typeof(CheckoutShippingAddressModel)
                || parameter.ParameterType == typeof(CheckoutBillingAddressModel) || parameter.Name is "addressId" or "shipToSameAddress"))
            .Select(method => method.Name).Should().BeEquivalentTo(
                "GetAddressById", "SaveEditBillingAddress", "DeleteEditBillingAddress", "NewBillingAddress", "SelectBillingAddress", "OpcSaveBilling",
                "SaveEditShippingAddress", "DeleteEditShippingAddress", "NewShippingAddress", "SelectShippingAddress", "OpcSaveShipping");
    }
}
