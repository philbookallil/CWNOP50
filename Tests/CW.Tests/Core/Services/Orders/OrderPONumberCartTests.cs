using System.Linq.Expressions;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Data;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Models.PackNameCheckout;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Attributes;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Shipping;
using Nop.Services.Stores;
using Nop.Web.Models.ShoppingCart;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The order's PO number in the cart: the messages nop's checks leave when it may wait for the approver, the box the
/// customer sees, and the pre-fill forgotten once the order is placed.
/// </summary>
[TestFixture]
public class OrderPONumberCartTests
{
    #region Fields

    private readonly Customer _customer = new() { Id = 7 };

    private CheckoutAttribute _attribute = null!;
    private bool _used;
    private bool _canLeave;
    private string? _typed;
    private Mock<IOrderPONumberService> _poNumberService = null!;
    private Mock<ILocalizationService> _localizationService = null!;
    private Mock<IAttributeParser<CheckoutAttribute, CheckoutAttributeValue>> _parser = null!;
    private Mock<IStoreContext> _storeContext = null!;
    private ShoppingCartOverrideService _cart = null!;

    #endregion

    #region Utilities

    [SetUp]
    public void SetUp()
    {
        _attribute = new CheckoutAttribute { Id = 5, Name = "PO number", AttributeControlType = AttributeControlType.TextBox, IsRequired = true };
        _used = true;
        _canLeave = true;
        _typed = null;

        _poNumberService = new Mock<IOrderPONumberService>();
        _poNumberService.Setup(mock => mock.GetAttributeAsync(1)).ReturnsAsync(() => _used ? _attribute : null!);
        _poNumberService.Setup(mock => mock.CanLeaveForApproverAsync(7, 1)).ReturnsAsync(() => _canLeave);

        _localizationService = new Mock<ILocalizationService>();
        _localizationService.Setup(mock => mock.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key.Split('.').Last() + " {0}" + (key.EndsWith("MinimumLength") ? " {1}" : ""));
        _localizationService.Setup(mock => mock.GetLocalizedAsync(It.IsAny<CheckoutAttribute>(), It.IsAny<Expression<Func<CheckoutAttribute, string>>>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync((CheckoutAttribute attribute, Expression<Func<CheckoutAttribute, string>> selector, int? _, bool _, bool _) => selector.Compile()(attribute));

        _parser = new Mock<IAttributeParser<CheckoutAttribute, CheckoutAttributeValue>>();
        _parser.Setup(mock => mock.ParseValues(It.IsAny<string>(), 5)).Returns(() => _typed == null ? [] : [_typed]);

        _storeContext = new Mock<IStoreContext>();
        _storeContext.Setup(mock => mock.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });

        _cart = TestObject.Create<ShoppingCartOverrideService>();
        TestObject.Set(_cart, "_orderPONumberService", _poNumberService.Object);
        TestObject.Set(_cart, "_localizationService", _localizationService.Object);
        TestObject.Set(_cart, "_checkoutAttributeParser", _parser.Object);
        TestObject.Set(_cart, "_storeContext", _storeContext.Object);
    }

    private async Task<List<string>> LeftAsync(params string[] warnings)
    {
        var left = warnings.ToList();
        await TestObject.InvokeAsync(_cart, "RemoveOrderPONumberWarningsAsync", left, 7, "<xml/>");

        return left;
    }

    private static IStaticCacheManager Cache()
    {
        var cache = new Mock<IStaticCacheManager>();
        cache.Setup(mock => mock.GetAsync(It.IsAny<CacheKey>(), It.IsAny<Func<Task<List<CheckoutAttribute>>>>()))
            .Returns((CacheKey _, Func<Task<List<CheckoutAttribute>>> acquire) => acquire());
        cache.Setup(mock => mock.GetAsync(It.IsAny<CacheKey>(), It.IsAny<Func<Task<IList<CheckoutAttribute>>>>()))
            .Returns((CacheKey _, Func<Task<IList<CheckoutAttribute>>> acquire) => acquire());

        return cache.Object;
    }

    private static IStoreMappingService OfferedEverywhere()
    {
        var storeMappingService = new Mock<IStoreMappingService>();
        storeMappingService.Setup(mock => mock.AuthorizeAsync(It.IsAny<CheckoutAttribute>(), 1)).ReturnsAsync(true);

        return storeMappingService.Object;
    }

    private static IRepository<ShoppingCartItem> Lines()
    {
        var repository = new Mock<IRepository<ShoppingCartItem>>();
        repository.Setup(mock => mock.Table).Returns(Array.Empty<ShoppingCartItem>().AsQueryable());

        return repository.Object;
    }

    #endregion

    #region Messages

    [Test]
    public async Task An_empty_number_the_customer_may_leave_is_not_asked_for()
    {
        (await LeftAsync("Something else", "SelectAttribute PO number")).Should().Equal("Something else");

        _attribute.TextPrompt = "Enter your PO number";
        (await LeftAsync("Enter your PO number")).Should().BeEmpty();
    }

    [Test]
    public async Task Another_attributes_message_stays_even_with_the_same_words()
        => (await LeftAsync("SelectAttribute PO number", "SelectAttribute PO number")).Should().Equal("SelectAttribute PO number");

    [Test]
    public async Task An_empty_number_is_not_too_short_either_but_a_typed_one_is()
    {
        _attribute.ValidationMinLength = 4;
        (await LeftAsync("SelectAttribute PO number", "TextboxMinimumLength PO number 4")).Should().BeEmpty();

        _typed = "12";
        (await LeftAsync("TextboxMinimumLength PO number 4")).Should().Equal("TextboxMinimumLength PO number 4");
    }

    [Test]
    public async Task The_number_is_asked_for_when_it_cannot_wait_or_the_store_uses_none()
    {
        _canLeave = false;
        (await LeftAsync("SelectAttribute PO number")).Should().HaveCount(1);

        _canLeave = true;
        _used = false;
        (await LeftAsync("SelectAttribute PO number")).Should().HaveCount(1);
    }

    /// <summary>
    /// The whole check, with nop's own part and its own attribute parser: the messages taken out are the ones nop writes
    /// </summary>
    [TestCase(true, null)]
    [TestCase(false, "SelectAttribute PO number|TextboxMinimumLength PO number 4")]
    public async Task Nops_own_messages_are_recognised(bool canLeave, string? expected)
    {
        _canLeave = canLeave;
        _attribute.ValidationMinLength = 4;

        var attributeService = new Mock<IAttributeService<CheckoutAttribute, CheckoutAttributeValue>>();
        attributeService.Setup(mock => mock.GetAllAttributesAsync()).ReturnsAsync([_attribute]);
        attributeService.Setup(mock => mock.GetAttributeByIdAsync(5)).ReturnsAsync(_attribute);

        var productService = new Mock<IProductService>();
        productService.Setup(mock => mock.GetProductByIdAsync(1)).ReturnsAsync(new Product { Id = 1 });

        TestObject.Set(_cart, "_shoppingCartSettings", new ShoppingCartSettings { MaximumShoppingCartItems = 10 });
        TestObject.Set(_cart, "_productService", productService.Object);
        TestObject.Set(_cart, "_shippingService", Mock.Of<IShippingService>());
        TestObject.Set(_cart, "_checkoutAttributeService", attributeService.Object);
        TestObject.Set(_cart, "_checkoutAttributeParser", new AttributeParser<CheckoutAttribute, CheckoutAttributeValue>(attributeService.Object, _localizationService.Object));
        TestObject.Set(_cart, "_staticCacheManager", Cache());
        TestObject.Set(_cart, "_storeMappingService", OfferedEverywhere());

        List<ShoppingCartItem> cart = [new ShoppingCartItem { Id = 1, CustomerId = 7, ProductId = 1 }];

        (await _cart.GetShoppingCartWarningsAsync(cart, string.Empty, true)).Should().Equal(expected?.Split('|') ?? []);
        (await _cart.GetShoppingCartWarningsAsync(cart, string.Empty, false)).Should().BeEmpty();
    }

    #endregion

    #region Reset

    [Test]
    public async Task Signing_in_forgets_what_was_filled_in_with_the_attributes_nop_replaces()
    {
        var visitor = new Customer { Id = 8 };
        var noLines = new Mock<IShortTermCacheManager>();
        noLines.Setup(mock => mock.GetAsync(It.IsAny<Func<Task<List<ShoppingCartItem>>>>(), It.IsAny<CacheKey>(), It.IsAny<object[]>())).ReturnsAsync([]);
        TestObject.Set(_cart, "_genericAttributeService", Mock.Of<IGenericAttributeService>());
        TestObject.Set(_cart, "_sciRepository", Lines());
        TestObject.Set(_cart, "_staticCacheManager", new Mock<IStaticCacheManager>().Object);
        TestObject.Set(_cart, "_shortTermCacheManager", noLines.Object);
        TestObject.Set(_cart, "_eventPublisher", Mock.Of<IEventPublisher>());
        TestObject.Set(_cart, "_shoppingCartSettings", new ShoppingCartSettings());

        await _cart.MigrateShoppingCartAsync(_customer, _customer, false);
        _poNumberService.Verify(mock => mock.ForgetPrefillAsync(It.IsAny<Customer>(), It.IsAny<int>()), Times.Never);

        await _cart.MigrateShoppingCartAsync(visitor, _customer, false);
        _poNumberService.Verify(mock => mock.ForgetPrefillAsync(_customer, 1), Times.Once);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task What_was_filled_in_is_forgotten_only_with_the_checkout_attributes(bool clearCheckoutAttributes)
    {
        TestObject.Set(_cart, "_genericAttributeService", Mock.Of<IGenericAttributeService>());
        TestObject.Set(_cart, "_eventPublisher", Mock.Of<IEventPublisher>());

        await _cart.ResetCheckoutDataAsync(_customer, 1, clearCheckoutAttributes: clearCheckoutAttributes);

        _poNumberService.Verify(mock => mock.ForgetPrefillAsync(_customer, 1), clearCheckoutAttributes ? Times.Once() : Times.Never());
    }

    #endregion

    #region Box

    private async Task<ShoppingCartModel.CheckoutAttributeModel> BoxAsync()
    {
        var attributeService = new Mock<IAttributeService<CheckoutAttribute, CheckoutAttributeValue>>();
        attributeService.Setup(mock => mock.GetAllAttributesAsync()).ReturnsAsync([_attribute]);

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(mock => mock.GetCurrentCustomerAsync()).ReturnsAsync(_customer);

        //the pre-fill is saved before nop reads what the cart has
        string? saved = null;
        _poNumberService.Setup(mock => mock.PrefillAsync(_customer, 1, It.IsAny<IList<ShoppingCartItem>>())).Callback(() => saved = "<filled/>").Returns(Task.CompletedTask);
        var genericAttributeService = new Mock<IGenericAttributeService>();
        genericAttributeService.Setup(mock => mock.GetAttributeAsync<string>(_customer, NopCustomerDefaults.CheckoutAttributes, 1, It.IsAny<string>())).ReturnsAsync(() => saved!);
        _parser.Setup(mock => mock.ParseValues("<filled/>", 5)).Returns(["PN-10"]);

        var factory = TestObject.Create<ShoppingCartOverrideModelFactory>();
        TestObject.Set(factory, "_orderPONumberService", _poNumberService.Object);
        TestObject.Set(factory, "_shoppingCartService", Mock.Of<IShoppingCartOverrideService>());
        for (var type = typeof(ShoppingCartOverrideModelFactory).BaseType!; type != typeof(object); type = type.BaseType!)
            type.GetField("_shoppingCartService", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(factory, Mock.Of<IShoppingCartOverrideService>());
        TestObject.Set(factory, "_checkoutAttributeService", attributeService.Object);
        TestObject.Set(factory, "_checkoutAttributeParser", _parser.Object);
        TestObject.Set(factory, "_staticCacheManager", Cache());
        TestObject.Set(factory, "_storeMappingService", OfferedEverywhere());
        TestObject.Set(factory, "_storeContext", _storeContext.Object);
        TestObject.Set(factory, "_workContext", workContext.Object);
        TestObject.Set(factory, "_genericAttributeService", genericAttributeService.Object);
        TestObject.Set(factory, "_localizationService", _localizationService.Object);

        return (await factory.PreparePackNameCheckoutAttributeModelsAsync([new ShoppingCartItem { Id = 1, CustomerId = 7 }])).Single();
    }

    /// <summary>
    /// The packname checkout asks for the cart lines and the attribute boxes at the same time: only one may save the number
    /// </summary>
    [TestCase(false, 1)]
    [TestCase(true, 0)]
    public async Task The_request_for_the_cart_lines_does_not_fill_in_the_number(bool loadItems, int times)
    {
        var factory = CartPage();

        await factory.PreparePackNameShoppingCartModelAsync(new PackNameShoppingCartModel(), [], loadItems);

        _poNumberService.Verify(mock => mock.PrefillAsync(_customer, 1, It.IsAny<IList<ShoppingCartItem>>()), Times.Exactly(times));
    }

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public async Task Nops_cart_page_fills_in_the_number_and_the_order_summary_does_not(bool isEditable, int times)
    {
        var factory = CartPage();

        await factory.PrepareShoppingCartModelAsync(new ShoppingCartModel(), [], isEditable, prepareAndDisplayOrderReviewData: true);

        _poNumberService.Verify(mock => mock.PrefillAsync(_customer, 1, It.IsAny<IList<ShoppingCartItem>>()), Times.Exactly(times));
    }

    /// <summary>
    /// A factory for an empty cart, for which nop prepares nothing
    /// </summary>
    private ShoppingCartOverrideModelFactory CartPage()
    {
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(mock => mock.GetCurrentCustomerAsync()).ReturnsAsync(_customer);

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(mock => mock.GetReturnRequestItemsForCartItemsAsync(It.IsAny<int[]>())).ReturnsAsync([]);

        var factory = TestObject.Create<ShoppingCartOverrideModelFactory>();
        TestObject.Set(factory, "_orderPONumberService", _poNumberService.Object);
        TestObject.Set(factory, "_storeContext", _storeContext.Object);
        TestObject.Set(factory, "_workContext", workContext.Object);
        TestObject.Set(factory, "_exchangeService", exchangeService.Object);
        TestObject.Set(factory, "_settingService", Mock.Of<ISettingService>());
        TestObject.Set(factory, "_orderSettings", new OrderSettings());
        TestObject.Set(factory, "_httpContextAccessor", Mock.Of<Microsoft.AspNetCore.Http.IHttpContextAccessor>());

        return factory;
    }

    [Test]
    public async Task The_box_is_filled_in_and_says_it_can_be_left()
    {
        var box = await BoxAsync();

        box.DefaultValue.Should().Be("PN-10");
        box.IsRequired.Should().BeFalse();
        box.TextPrompt.Should().Be("LeaveForApprover PO number");
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task The_box_is_nops_when_the_number_cannot_wait_or_the_store_uses_none(bool used, bool canLeave)
    {
        _used = used;
        _canLeave = canLeave;

        var box = await BoxAsync();

        box.IsRequired.Should().BeTrue();
        box.TextPrompt.Should().BeNull();
    }

    #endregion
}
