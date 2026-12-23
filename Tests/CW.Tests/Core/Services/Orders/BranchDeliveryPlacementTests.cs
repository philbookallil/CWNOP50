using System.Reflection;
using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Payments;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// A plain order placed without nop's checkout pages gets the branch's address too, before anything is priced from it, and
/// never at another total than the one approved
/// </summary>
[TestFixture]
public class BranchDeliveryPlacementTests
{
    private const int CHOSEN = 40;
    private const int BRANCH = 101;

    /// <summary>
    /// The settlement quote, the next thing the placement does
    /// </summary>
    private sealed class Quoted : Exception;

    private Customer _customer = null!;
    private bool _limited;
    private decimal _totalAtBranch;
    private int? _quotedFor;
    private OrderProcessingOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _customer = new Customer { Id = 7, ShippingAddressId = CHOSEN };
        _limited = true;
        _totalAtBranch = 110M;
        _quotedFor = null;
        var lines = new List<ShoppingCartItem> { new() { Id = 1 } };

        var customers = new Mock<ICustomerOverrideService>();
        customers.Setup(mock => mock.GetCustomerByIdAsync(7)).ReturnsAsync(_customer);

        var branchDelivery = new Mock<IBranchDeliveryService>();
        branchDelivery.Setup(mock => mock.IsLimitedAsync(5)).ReturnsAsync(() => _limited);
        branchDelivery.Setup(mock => mock.SetDeliveryAddressAsync(_customer, 5))
            .Callback(() => _customer.ShippingAddressId = BRANCH).ReturnsAsync((BranchDelivery)null!);

        var cart = new Mock<IShoppingCartOverrideService>();
        cart.Setup(mock => mock.GetShoppingCartAsync(_customer, ShoppingCartType.ShoppingCart, 5, null, null, null, null)).ReturnsAsync(lines);

        var totals = new Mock<IOrderTotalCalculationOverrideService>();
        totals.Setup(mock => mock.GetShoppingCartTotalAsync(lines, null, false))
            .ReturnsAsync(() => (_customer.ShippingAddressId == BRANCH ? _totalAtBranch : 110M, 0M, new List<Discount>(), new List<AppliedGiftCard>(), 0, 0M));
        totals.Setup(mock => mock.QuoteCartSettlementAsync(lines, null)).Callback(() => _quotedFor = _customer.ShippingAddressId).Throws<Quoted>();

        var localization = new Mock<ILocalizationService>();
        localization.Setup(mock => mock.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        _service = TestObject.Create<OrderProcessingOverrideService>();
        SetEverywhere("_customerService", customers.Object);
        SetEverywhere("_shoppingCartService", cart.Object);
        SetEverywhere("_orderTotalCalculationService", totals.Object);
        SetEverywhere("_localizationService", localization.Object);
        SetEverywhere("_cwFeatureService", Mock.Of<ICWFeatureService>());
        SetEverywhere("_branchDeliveryService", branchDelivery.Object);
    }

    private void SetEverywhere(string name, object value)
    {
        for (var type = _service.GetType(); type != null; type = type.BaseType)
            type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)?.SetValue(_service, value);
    }

    private Task<PlaceOrderResult> PlaceAsync() => _service.PlaceOrderAsync(new ProcessPaymentRequest { CustomerId = 7, StoreId = 5 });

    [Test]
    public async Task The_branchs_address_is_set_before_the_order_is_priced()
    {
        await FluentActions.Awaiting(PlaceAsync).Should().ThrowAsync<Quoted>();

        _quotedFor.Should().Be(BRANCH);
    }

    [Test]
    public async Task A_total_that_changes_with_the_address_is_refused()
    {
        _totalAtBranch = 121M;

        var result = await PlaceAsync();

        result.Errors.Should().Equal("Plugins.CW.Core.Order.PaymentAmountDiffers");
        _quotedFor.Should().BeNull();
    }

    [Test]
    public async Task An_order_that_goes_to_the_branch_already_is_placed()
    {
        _customer.ShippingAddressId = BRANCH;
        _totalAtBranch = 121M;

        await FluentActions.Awaiting(PlaceAsync).Should().ThrowAsync<Quoted>();
    }

    [Test]
    public async Task In_any_other_store_the_address_stays_the_customers_choice()
    {
        _limited = false;

        await FluentActions.Awaiting(PlaceAsync).Should().ThrowAsync<Quoted>();

        _quotedFor.Should().Be(CHOSEN);
    }
}
