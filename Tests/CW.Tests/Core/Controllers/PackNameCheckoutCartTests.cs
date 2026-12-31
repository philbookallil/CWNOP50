using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Controllers;
using Nop.Plugin.CW.Core.Domain.Orders.Views;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Logging;
using Nop.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// The payment and checkout-attribute steps of the packname checkout work on the lines being checked out, the packname lines;
/// a line of no packname stays in the cart and is not part of the order
/// </summary>
[TestFixture]
public class PackNameCheckoutCartTests
{
    private static readonly PackNameShoppingCartItem PackNameLine = new() { Id = 1, PackNameId = 13 };
    private static readonly ShoppingCartItem LineOfNoPackName = new() { Id = 2 };

    private List<PackNameShoppingCartItem> _packNameCart = null!;
    private Mock<IShoppingCartOverrideService> _shoppingCartService = null!;
    private Mock<IOrderProcessingOverrideService> _orderProcessingService = null!;
    private PackNameCheckoutController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _packNameCart = [PackNameLine];

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(new Customer { Id = 5 });
        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });

        _shoppingCartService = new Mock<IShoppingCartOverrideService>();
        _shoppingCartService.Setup(service => service.GetPackNameShoppingCartItemsAsync(It.IsAny<Customer>(), 0, 1)).ReturnsAsync(() => _packNameCart);
        _shoppingCartService.SetReturnsDefault(Task.FromResult<IList<ShoppingCartItem>>([PackNameLine, LineOfNoPackName]));

        _orderProcessingService = new Mock<IOrderProcessingOverrideService>();
        _orderProcessingService.Setup(service => service.IsPaymentWorkflowRequiredAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<bool?>())).ReturnsAsync(false);

        _controller = TestObject.Create<PackNameCheckoutController>();
        TestObject.Set(_controller, "_workContext", workContext.Object);
        TestObject.Set(_controller, "_storeContext", storeContext.Object);
        TestObject.Set(_controller, "_shoppingCartService", _shoppingCartService.Object);
        TestObject.Set(_controller, "_orderProcessingService", _orderProcessingService.Object);
        TestObject.Set(_controller, "_orderSettings", new OrderSettings());
        TestObject.Set(_controller, "_customerService", new Mock<ICustomerOverrideService>().Object);
        TestObject.Set(_controller, "_genericAttributeService", new Mock<Nop.Services.Common.IGenericAttributeService>().Object);
        TestObject.Set(_controller, "_localizationService", new Mock<ILocalizationService>().Object);
        TestObject.Set(_controller, "_logger", new Mock<ILogger>().Object);
        _controller.ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary());
    }

    private void VerifyPaymentCheckedFor(params int[] ids) => _orderProcessingService.Verify(service => service.IsPaymentWorkflowRequiredAsync(
        It.Is<IList<ShoppingCartItem>>(cart => cart.Select(item => item.Id).SequenceEqual(ids)), It.IsAny<bool?>()), Times.Once);

    [Test]
    public async Task Whether_a_payment_is_needed_is_decided_on_the_packname_lines()
    {
        await _controller.GetPaymentMethods();

        VerifyPaymentCheckedFor(1);
    }

    [Test]
    public async Task Choosing_a_payment_method_is_checked_on_the_packname_lines()
    {
        await _controller.UpdatePaymentMethod("Payments.CheckMoneyOrder");

        VerifyPaymentCheckedFor(1);
    }

    [Test]
    public async Task With_no_packname_line_there_is_nothing_to_pay_for()
    {
        _packNameCart = [];

        var result = await _controller.UpdatePaymentMethod("Payments.CheckMoneyOrder");

        result.Value!.GetType().GetProperty("message")!.GetValue(result.Value).Should().Be("Your cart is empty");
        _orderProcessingService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task A_checkout_attribute_is_checked_on_the_packname_lines()
    {
        //the attributes are read first, with the cart: that is as far as the test goes
        IList<ShoppingCartItem>? checkedCart = null;
        _shoppingCartService.Setup(service => service.ShoppingCartRequiresShippingAsync(It.IsAny<IList<ShoppingCartItem>>()))
            .Callback((IList<ShoppingCartItem> cart) => checkedCart = cart)
            .ThrowsAsync(new OperationCanceledException());

        await FluentActions.Awaiting(() => _controller.CheckoutAttributeChange(new FormCollection([]))).Should().ThrowAsync<OperationCanceledException>();

        checkedCart!.Select(item => item.Id).Should().Equal(1);
    }
}
