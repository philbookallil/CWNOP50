using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Catalog;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Shipping;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// In a store that delivers orders without a packname only to the customer's branch: which carts are refused, and what the
/// customer reads
/// </summary>
[TestFixture]
public class BranchDeliveryCartTests
{
    private const string SIGN_IN = "Plugins.CW.Core.Order.SignInToOrder";
    private const string NO_BRANCH = "Plugins.CW.Core.Order.AccountHasNoBranch";

    private readonly Customer _customer = new() { Id = 7 };

    private bool _featureOn;
    private bool _guest;
    private PackName? _packName;
    private bool _limited;
    private bool _hasBranchAddress;
    private List<PackNameCartItem> _mapped = null!;
    private List<ReturnRequestItem> _replacements = null!;
    private List<ReturnRequest> _returns = null!;
    private ShoppingCartOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _featureOn = true;
        _guest = false;
        _packName = null;
        _limited = true;
        _hasBranchAddress = false;
        _mapped = [];
        _replacements = [];
        _returns = [];

        var features = new Mock<ICWFeatureService>();
        features.Setup(mock => mock.IsEnabledAsync(CWFeature.PackName, null)).ReturnsAsync(() => _featureOn);

        var mapped = new Mock<IRepository<PackNameCartItem>>();
        mapped.Setup(mock => mock.Table).Returns(() => _mapped.AsQueryable());

        var replacements = new Mock<IRepository<ReturnRequestItem>>();
        replacements.Setup(mock => mock.Table).Returns(() => _replacements.AsQueryable());

        var returns = new Mock<IRepository<ReturnRequest>>();
        returns.Setup(mock => mock.Table).Returns(() => _returns.AsQueryable());

        var customers = new Mock<ICustomerService>();
        customers.Setup(mock => mock.GetCustomerByIdAsync(7)).ReturnsAsync(_customer);
        customers.Setup(mock => mock.IsGuestAsync(_customer, It.IsAny<bool>())).ReturnsAsync(() => _guest);

        var branchDelivery = new Mock<IBranchDeliveryService>();
        branchDelivery.Setup(mock => mock.IsLimitedAsync(1)).ReturnsAsync(() => _limited);
        branchDelivery.Setup(mock => mock.HasBranchAddressAsync(_customer, 1)).ReturnsAsync(() => _hasBranchAddress);

        var packNameContext = new Mock<IPackNameContext>();
        packNameContext.Setup(mock => mock.GetCurrentPackNameAsync(_customer)).ReturnsAsync(() => _packName!);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(mock => mock.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        var products = new Mock<IProductService>();
        products.Setup(mock => mock.GetProductByIdAsync(It.IsAny<int>())).ReturnsAsync(new Product { Id = 1 });

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(mock => mock.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });

        _service = TestObject.Create<ShoppingCartOverrideService>();
        TestObject.Set(_service, "_storeContext", storeContext.Object);
        TestObject.Set(_service, "_cwFeatureService", features.Object);
        TestObject.Set(_service, "_packNameCartItemRepository", mapped.Object);
        TestObject.Set(_service, "_returnRequestItemRepository", replacements.Object);
        TestObject.Set(_service, "_returnRequestRepository", returns.Object);
        TestObject.Set(_service, "_customerService", customers.Object);
        TestObject.Set(_service, "_branchDeliveryService", branchDelivery.Object);
        TestObject.Set(_service, "_packNameContext", packNameContext.Object);
        TestObject.Set(_service, "_localizationService", localization.Object);
        TestObject.Set(_service, "_productService", products.Object);
        TestObject.Set(_service, "_shippingService", Mock.Of<IShippingService>());
        TestObject.Set(_service, "_shoppingCartSettings", new ShoppingCartSettings { MaximumShoppingCartItems = 10 });
    }

    private static ShoppingCartItem Line(int id, ShoppingCartType type = ShoppingCartType.ShoppingCart) =>
        new() { Id = id, CustomerId = 7, StoreId = 1, ProductId = 1, Quantity = 1, ShoppingCartType = type, CreatedOnUtc = new DateTime(2026, 12, 1) };

    private async Task<string?> AskAsync(params ShoppingCartItem[] cart) => await _service.GetBranchDeliveryWarningAsync(cart);

    [Test]
    public async Task A_guest_is_asked_to_sign_in()
    {
        _guest = true;

        (await AskAsync(Line(1))).Should().Be(SIGN_IN);
    }

    [Test]
    public async Task A_customer_without_a_branch_is_told_to_contact_the_store()
        => (await AskAsync(Line(1))).Should().Be(NO_BRANCH);

    [Test]
    public async Task A_customer_with_a_branch_can_order()
    {
        _hasBranchAddress = true;

        (await AskAsync(Line(1))).Should().BeNull();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task In_any_other_store_every_cart_can_be_ordered(bool guest)
    {
        _limited = false;
        _guest = guest;

        (await AskAsync(Line(1))).Should().BeNull();
    }

    [Test]
    public async Task A_cart_with_a_packname_line_is_left_to_the_packname_placement()
    {
        _packName = new PackName { Id = 9 };
        _mapped.Add(new PackNameCartItem { ShoppingCartItemId = 2, PackNameId = 9 });

        (await AskAsync(Line(1), Line(2))).Should().BeNull();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_customer_who_no_longer_has_a_packname_cannot_order_the_lines_left_for_it(bool hasBranchAddress)
    {
        _hasBranchAddress = hasBranchAddress;
        _mapped.Add(new PackNameCartItem { ShoppingCartItemId = 1, PackNameId = 9 });

        (await AskAsync(Line(1))).Should().Be(NO_BRANCH);
    }

    [Test]
    public async Task With_packnames_off_the_lines_left_from_one_are_ordinary_lines()
    {
        _featureOn = false;
        _mapped.Add(new PackNameCartItem { ShoppingCartItemId = 1, PackNameId = 9 });

        (await AskAsync(Line(1))).Should().Be(NO_BRANCH);
    }

    [Test]
    public async Task An_exchange_replacement_of_an_order_without_a_packname_can_be_checked_out_on_its_own()
    {
        ReplacementOnLine1(returned: 1);

        (await AskAsync(Line(1))).Should().BeNull();
        (await AskAsync(Line(1), Line(2))).Should().Be(NO_BRANCH);
    }

    [TestCase(2, false)]
    [TestCase(3, true)]
    public async Task A_replacement_line_raised_above_what_was_returned_is_a_purchase(int quantity, bool refused)
    {
        ReplacementOnLine1(returned: 2);

        var line = Line(1);
        line.Quantity = quantity;

        (await AskAsync(line)).Should().Be(refused ? NO_BRANCH : null);
    }

    private void ReplacementOnLine1(int returned)
    {
        _returns.Add(new ReturnRequest { Id = 5, Quantity = returned });
        _replacements.Add(new ReturnRequestItem { Id = 3, ReturnRequestId = 5, ShoppingCartItemId = 1 });
    }

    [Test]
    public async Task An_empty_cart_and_a_wishlist_are_not_asked()
    {
        (await AskAsync()).Should().BeNull();
        (await AskAsync(Line(1, ShoppingCartType.Wishlist))).Should().BeNull();
    }

    /// <summary>
    /// nop rebuilds a cart in memory from an order's lines when an admin edits the order: it has no creation dates
    /// </summary>
    [Test]
    public async Task The_cart_nop_rebuilds_from_a_placed_order_is_not_asked()
    {
        var rebuilt = Line(1);
        rebuilt.CreatedOnUtc = default;

        (await AskAsync(rebuilt)).Should().BeNull();
    }

    /// <summary>
    /// The check nop runs on its cart page, at the start of its checkout, at placement and for PayPal
    /// </summary>
    [Test]
    public async Task Nops_cart_check_carries_the_reason()
    {
        (await _service.GetShoppingCartWarningsAsync([Line(1)], string.Empty, false)).Should().Equal(NO_BRANCH);

        _hasBranchAddress = true;
        (await _service.GetShoppingCartWarningsAsync([Line(1)], string.Empty, false)).Should().BeEmpty();
    }
}
