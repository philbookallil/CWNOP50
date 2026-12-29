using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Catalog;
using Nop.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The cart refuses a complete choice of options that cannot be ordered, after nop's own check of the options
/// </summary>
[TestFixture]
public class OrderableOptionsCartTests
{
    private const string Chosen = "<large/>";

    private static readonly Customer Customer = new() { Id = 5 };
    private static readonly Product Product = new() { Id = 50 };
    private static readonly ProductAttributeMapping Size = new() { Id = 1, ProductId = 50, IsRequired = true, AttributeControlType = AttributeControlType.DropdownList };

    private Mock<IOrderableCombinationService> _orderable = null!;
    private ShoppingCartOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _orderable = new Mock<IOrderableCombinationService>();

        var parser = new Mock<IProductAttributeParser>();
        parser.Setup(p => p.ParseProductAttributeMappingsAsync(It.IsAny<string>())).ReturnsAsync((string xml) => xml == Chosen ? [Size] : []);
        parser.Setup(p => p.ParseValues(Chosen, Size.Id)).Returns(["12"]);
        parser.Setup(p => p.ParseProductAttributeValuesAsync(It.IsAny<string>(), 0)).ReturnsAsync([]);

        var attributes = new Mock<IProductAttributeService>();
        attributes.Setup(a => a.GetProductAttributeMappingsByProductIdAsync(50)).ReturnsAsync([Size]);
        attributes.Setup(a => a.GetProductAttributeValuesAsync(Size.Id)).ReturnsAsync([new ProductAttributeValue { Id = 12 }]);

        var localization = new Mock<ILocalizationService>();
        localization.SetReturnsDefault(Task.FromResult("Please select a size"));
        localization.Setup(l => l.GetResourceAsync("Plugins.CW.Core.ShoppingCart.OptionsNotAvailable")).ReturnsAsync("not available");

        //line 7 is an approved exchange's replacement, line 8 an ordinary line
        var exchanges = new Mock<IExchangeService>();
        exchanges.Setup(e => e.GetCartReturnRequestItemsAsync(Customer.Id)).ReturnsAsync(new Dictionary<int, ReturnRequestItem> { [7] = new() });

        //the replacement is for one returned unit
        var requests = new Mock<IRepository<ReturnRequest>>();
        requests.Setup(r => r.Table).Returns(new[] { new ReturnRequest { Id = 3, Quantity = 1 } }.AsQueryable());
        var requestItems = new Mock<IRepository<ReturnRequestItem>>();
        requestItems.Setup(r => r.Table).Returns(new[] { new ReturnRequestItem { ReturnRequestId = 3, ShoppingCartItemId = 7 } }.AsQueryable());

        _service = TestObject.Create<ShoppingCartOverrideService>();
        TestObject.Set(_service, "_orderableCombinationService", _orderable.Object);
        TestObject.Set(_service, "_productAttributeParser", parser.Object);
        TestObject.Set(_service, "_productAttributeService", attributes.Object);
        TestObject.Set(_service, "_localizationService", localization.Object);
        TestObject.Set(_service, "_returnRequestRepository", requests.Object);
        TestObject.Set(_service, "_returnRequestItemRepository", requestItems.Object);
        TestObject.Set(_service, "_exchangeService", new Lazy<IExchangeService>(() => exchanges.Object));
    }

    private Task<IList<string>> CheckAsync(string attributesXml = Chosen, ShoppingCartType type = ShoppingCartType.ShoppingCart, bool ignoreNonCombinable = false, int lineId = 0, int quantity = 1) =>
        _service.GetShoppingCartItemAttributeWarningsAsync(Customer, type, Product, quantity, attributesXml, ignoreNonCombinable, shoppingCartItemId: lineId);

    [Test]
    public async Task A_choice_that_can_be_ordered_goes_on()
    {
        _orderable.Setup(service => service.CanBeOrderedAsync(Product, Chosen)).ReturnsAsync(true);

        (await CheckAsync()).Should().BeEmpty();
    }

    [TestCase(0, TestName = "A_choice_that_cannot_be_ordered_is_not_added")]
    [TestCase(8, TestName = "A_line_already_in_the_cart_is_refused_too")]
    public async Task Refused(int lineId)
    {
        (await CheckAsync(lineId: lineId)).Should().Equal("not available");
    }

    [Test]
    public async Task A_customer_who_has_not_chosen_yet_is_only_asked_to_choose()
    {
        (await CheckAsync(string.Empty)).Should().Equal("Please select a size");
        _orderable.VerifyNoOtherCalls();
    }

    [Test]
    public async Task The_wishlist_takes_any_choice()
    {
        (await CheckAsync(type: ShoppingCartType.Wishlist)).Should().BeEmpty();
    }

    [Test]
    public async Task An_administrator_who_creates_a_combination_is_not_ordering()
    {
        (await CheckAsync(ignoreNonCombinable: true)).Should().BeEmpty();
    }

    [Test]
    public async Task An_approved_replacement_in_the_cart_stays_valid()
    {
        (await CheckAsync(lineId: 7)).Should().BeEmpty();
    }

    [Test]
    public async Task Units_added_to_a_replacements_line_are_refused()
    {
        (await CheckAsync(lineId: 7, quantity: 2)).Should().Equal("not available");
    }

    [Test]
    public async Task A_replacement_being_approved_now_is_refused()
    {
        using var approval = ExchangeReplacementScope.Begin(new ReturnRequestItem());

        (await CheckAsync(lineId: 7)).Should().Equal("not available");
    }
}
