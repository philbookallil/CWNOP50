using System.Reflection;
using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.CreditNotes;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Settlement;
using Nop.Services.Catalog;
using Nop.Services.Customers;
using NUnit.Framework;

namespace CW.Tests.Core.BusinessLogic;

/// <summary>
/// An approval that cannot put the replacement in the customer's cart says why, on the page of the return
/// </summary>
[TestFixture]
public class ExchangeApprovalReasonTests
{
    private const string Reason = "This item is not available in the options you chose. Please choose others.";
    private const string NotAdded = "Could not add approved exchanged items to the customer's cart";

    private ExchangesLogic _logic = null!;
    private Mock<IShoppingCartOverrideService> _cart = null!;
    private Mock<IProductService> _products = null!;
    private ReturnRequestItem _item = null!;

    [SetUp]
    public void SetUp()
    {
        _item = new ReturnRequestItem { ReturnRequestId = 4013, ShoppingCartItemId = 88 };
        _logic = TestObject.Create<ExchangesLogic>();
        foreach (var field in typeof(ExchangesLogic).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Where(field => field.FieldType.IsInterface))
            field.SetValue(_logic, ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(field.FieldType))!).Object);

        var customers = new Mock<ICustomerService>();
        customers.Setup(service => service.GetCustomerByIdAsync(1)).ReturnsAsync(new Customer { Id = 1 });
        TestObject.Set(_logic, "_customerService", customers.Object);

        _products = new Mock<IProductService>();
        _products.Setup(service => service.GetProductByIdAsync(1052)).ReturnsAsync(new Product { Id = 1052 });
        TestObject.Set(_logic, "_productService", _products.Object);

        var exchanges = new Mock<IExchangeService>();
        exchanges.Setup(service => service.BuildProductsListForReturnOrderAsync(It.IsAny<ReturnRequest>(), It.IsAny<ReturnRequestItem>(), It.IsAny<bool>()))
            .ReturnsAsync([new ShoppingCartItem { ProductId = 1052, AttributesXml = "M", Quantity = 1 }]);
        TestObject.Set(_logic, "_exchangeService", exchanges.Object);

        var orders = new Mock<IOrderProcessingOverrideService>();
        orders.Setup(service => service.QuoteReturnOrderSettlementAsync(It.IsAny<ReturnRequest>(), It.IsAny<ReturnRequestItem>())).ReturnsAsync(new SettlementPlan());
        TestObject.Set(_logic, "_cwOrderProcessingService", orders.Object);

        var creditNotes = new Mock<ICreditNotesService>();
        creditNotes.Setup(service => service.GetOpenCreditNotesByCustomerIdAsync(1)).ReturnsAsync([]);
        TestObject.Set(_logic, "_creditNotesService", creditNotes.Object);

        _cart = new Mock<IShoppingCartOverrideService>();
        _cart.Setup(service => service.GetShoppingCartAsync(It.IsAny<Customer>(), It.IsAny<ShoppingCartType>(), It.IsAny<int>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int?>())).ReturnsAsync([]);
        // not placed outright, so the replacement goes to the cart
        _cart.Setup(service => service.GetShoppingCartItemWarningsAsync(It.IsAny<Customer>(), It.IsAny<ShoppingCartType>(), It.IsAny<Product>(), It.IsAny<int>(),
            It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<int>(),
            It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).ReturnsAsync([Reason]);
        TestObject.Set(_logic, "_shoppingCartService", _cart.Object);
    }

    [Test]
    public async Task The_reason_the_cart_refused_the_replacement_is_told()
    {
        CartAnswers(Reason);

        (await ApproveAsync()).Errors.Should().Equal(NotAdded, Reason);
        _item.ShoppingCartItemId.Should().BeNull("nothing of the refused approval stays on the return");
    }

    [Test]
    public async Task A_replacement_that_no_longer_exists_is_told()
    {
        _products.Setup(service => service.GetProductByIdAsync(1052)).ReturnsAsync((Product)null!);

        (await ApproveAsync()).Errors.Should().Equal(NotAdded, "Product 1052 no longer exists");
    }

    [Test]
    public async Task A_replacement_missing_from_the_cart_after_the_add_is_told()
    {
        CartAnswers();

        (await ApproveAsync()).Errors.Should().Equal(NotAdded, "Product 1052 was not found in the cart after adding it");
    }

    [Test]
    public async Task A_replacement_put_in_the_cart_waits_for_the_customer()
    {
        CartAnswers();
        _cart.Setup(service => service.FindShoppingCartItemInTheCartAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<ShoppingCartType>(), It.IsAny<Product>(),
            It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(new ShoppingCartItem { Id = 90 });

        var result = await ApproveAsync();

        result.Errors.Should().BeEmpty();
        result.NeedsCompletion.Should().BeTrue();
    }

    private void CartAnswers(params string[] warnings)
        => _cart.Setup(service => service.AddToCartAsync(It.IsAny<Customer>(), It.IsAny<Product>(), It.IsAny<ShoppingCartType>(), It.IsAny<int>(),
            It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<int?>()))
            .ReturnsAsync(warnings);

    private Task<ExchangeWorkflowResult> ApproveAsync()
        => TestObject.InvokeAsync<ExchangeWorkflowResult>(_logic, "ExecuteExchangeWorkflowAsync", new ReturnRequest { Id = 4013, CustomerId = 1, StoreId = 1 },
            _item, new OrderItem(), false, false);
}
