using System.Linq.Expressions;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Attributes;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The PO number of a whole order: filled in from the packname, left for the approver, and written on a placed order.
/// nop's own attribute parser is used, so the checkout attributes are the XML nop keeps.
/// </summary>
[TestFixture]
public class OrderPONumberServiceTests
{
    #region Fields

    private const int StoreId = 1;
    private const int CustomerId = 7;

    private readonly Customer _customer = new() { Id = CustomerId };

    private CheckoutAttribute _poAttribute = null!;
    private CheckoutAttribute _other = null!;
    private List<CheckoutAttribute> _attributes = null!;
    private MultiStoreSettings _settings = null!;
    private Dictionary<string, string?> _saved = null!;
    private List<PackNameCartItem> _mappings = null!;
    private bool _packNamesOn;
    private bool _hasRule;
    private int _otherStoreAttributeId;
    private AttributeParser<CheckoutAttribute, CheckoutAttributeValue> _parser = null!;
    private OrderPONumberService _service = null!;

    #endregion

    #region Utilities

    [SetUp]
    public void SetUp()
    {
        _poAttribute = new CheckoutAttribute { Id = 5, Name = "PO number", AttributeControlType = AttributeControlType.TextBox, IsRequired = true };
        _other = new CheckoutAttribute { Id = 6, Name = "Reference", AttributeControlType = AttributeControlType.TextBox };
        _attributes = [_poAttribute, _other];
        _settings = new MultiStoreSettings { OrderPONumberAttributeId = 5, OrderPONumberByApprover = true, POEntryEnabled = true };
        _saved = [];
        _mappings = [];
        _packNamesOn = true;
        _hasRule = true;
        _otherStoreAttributeId = 0;

        var attributeService = new Mock<IAttributeService<CheckoutAttribute, CheckoutAttributeValue>>();
        attributeService.Setup(mock => mock.GetAllAttributesAsync()).ReturnsAsync(() => _attributes);
        attributeService.Setup(mock => mock.GetAttributeByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => _attributes.First(attribute => attribute.Id == id));

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(mock => mock.GetLocalizedAsync(It.IsAny<CheckoutAttribute>(), It.IsAny<Expression<Func<CheckoutAttribute, string>>>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync((CheckoutAttribute attribute, Expression<Func<CheckoutAttribute, string>> selector, int? languageId, bool _, bool _)
                => languageId == 2 ? "Pedido" : selector.Compile()(attribute));

        _parser = new AttributeParser<CheckoutAttribute, CheckoutAttributeValue>(attributeService.Object, localizationService.Object);

        var featureService = new Mock<ICWFeatureService>();
        featureService.Setup(mock => mock.IsEnabledAsync(CWFeature.PackName, StoreId)).ReturnsAsync(() => _packNamesOn);

        var genericAttributeService = new Mock<IGenericAttributeService>();
        genericAttributeService.Setup(mock => mock.GetAttributeAsync<string>(_customer, It.IsAny<string>(), StoreId, It.IsAny<string>()))
            .ReturnsAsync((BaseEntity _, string key, int _, string _) => _saved.GetValueOrDefault(key)!);
        genericAttributeService.Setup(mock => mock.SaveAttributeAsync(_customer, It.IsAny<string>(), It.IsAny<string>(), StoreId))
            .Callback((BaseEntity _, string key, string value, int _) => _saved[key] = value)
            .Returns(Task.CompletedTask);

        var packNameService = new Mock<IPackNameService>();
        packNameService.Setup(mock => mock.GetPackNameByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => new PackName { Id = id, POEntry = id == 30 ? null : $"PN-{id}" });

        var mappingRepository = new Mock<IRepository<PackNameCartItem>>();
        mappingRepository.Setup(mock => mock.Table).Returns(() => _mappings.AsQueryable());

        var settingService = new Mock<ISettingService>();
        settingService.Setup(mock => mock.LoadSettingAsync<MultiStoreSettings>(It.IsAny<int>())).ReturnsAsync(() => _settings);

        var cache = new Mock<IStaticCacheManager>();
        cache.Setup(mock => mock.GetAsync(It.IsAny<CacheKey>(), It.IsAny<Func<Task<IList<CheckoutAttribute>>>>()))
            .Returns((CacheKey _, Func<Task<IList<CheckoutAttribute>>> acquire) => acquire());
        cache.Setup(mock => mock.GetAsync(It.IsAny<CacheKey>(), It.IsAny<Func<Task<List<CheckoutAttribute>>>>()))
            .Returns((CacheKey _, Func<Task<List<CheckoutAttribute>>> acquire) => acquire());

        var storeMappingService = new Mock<IStoreMappingService>();
        storeMappingService.Setup(mock => mock.AuthorizeAsync(It.IsAny<CheckoutAttribute>(), StoreId))
            .ReturnsAsync((CheckoutAttribute attribute, int _) => attribute.Id != _otherStoreAttributeId);

        var ruleService = new Mock<IOrderApprovalRuleService>();
        ruleService.Setup(mock => mock.CustomerHasRuleAsync(CustomerId, StoreId)).ReturnsAsync(() => _hasRule);

        _service = new OrderPONumberService(_parser, attributeService.Object, featureService.Object, genericAttributeService.Object,
            localizationService.Object, packNameService.Object, mappingRepository.Object, settingService.Object, cache.Object,
            storeMappingService.Object, new Lazy<IOrderApprovalRuleService>(() => ruleService.Object));
    }

    private string Xml(string? poNumber, string? reference = null)
    {
        var xml = string.Empty;

        if (reference != null)
            xml = _parser.AddAttribute(xml, _other, reference);

        return poNumber == null ? xml : _parser.AddAttribute(xml, _poAttribute, poNumber);
    }

    private string? SavedNumber() => _parser.ParseValues(_saved.GetValueOrDefault(NopCustomerDefaults.CheckoutAttributes), 5).SingleOrDefault();

    /// <summary>
    /// Shows a cart with one line for each packname; 0 for a line of no packname
    /// </summary>
    private async Task ShowCartAsync(params int[] packNameIds)
    {
        var cart = packNameIds.Select((_, index) => new ShoppingCartItem { Id = index + 1, CustomerId = CustomerId }).ToList();
        _mappings = packNameIds.Select((id, index) => new PackNameCartItem { ShoppingCartItemId = index + 1, PackNameId = id }).Where(mapping => mapping.PackNameId > 0).ToList();

        await _service.PrefillAsync(_customer, StoreId, cart);
    }

    private Order NewOrder(string? poNumber, string? description = null)
        => new() { Id = 1, StoreId = StoreId, CustomerLanguageId = 1, CheckoutAttributesXml = Xml(poNumber, "R1"), CheckoutAttributeDescription = description };

    #endregion

    #region Attribute

    [Test]
    public async Task The_stores_attribute_is_the_one_chosen_while_it_still_fits()
    {
        (await _service.GetAttributeAsync(StoreId)).Should().BeSameAs(_poAttribute);

        _poAttribute.AttributeControlType = AttributeControlType.DropdownList;
        (await _service.GetAttributeAsync(StoreId)).Should().BeNull();

        _poAttribute.AttributeControlType = AttributeControlType.TextBox;
        _otherStoreAttributeId = 5;
        (await _service.GetAttributeAsync(StoreId)).Should().BeNull("it is offered in another store only");

        _otherStoreAttributeId = 0;
        _settings.OrderPONumberAttributeId = 0;
        (await _service.GetAttributeAsync(StoreId)).Should().BeNull();

        _settings.OrderPONumberAttributeId = 99;
        (await _service.GetAttributeAsync(StoreId)).Should().BeNull("it was deleted");
    }

    [Test]
    public async Task The_picker_of_the_default_settings_offers_the_attributes_of_every_store()
    {
        _otherStoreAttributeId = 5;

        (await _service.GetUsableAttributesAsync(StoreId)).Should().Equal(_other);
        (await _service.GetUsableAttributesAsync(0)).Should().Equal(_poAttribute, _other);
    }

    #endregion

    #region Checkout

    [Test]
    public async Task A_cart_for_one_packname_is_filled_in_and_follows_the_packname()
    {
        _saved[NopCustomerDefaults.CheckoutAttributes] = Xml(null, "R1");

        await ShowCartAsync(10, 10);
        SavedNumber().Should().Be("PN-10");

        await ShowCartAsync(20);
        SavedNumber().Should().Be("PN-20");

        await ShowCartAsync(10, 20);
        SavedNumber().Should().BeNull("the order is for two packnames");

        await ShowCartAsync(10);
        SavedNumber().Should().Be("PN-10");

        _parser.ParseValues(_saved[NopCustomerDefaults.CheckoutAttributes], 6).Should().Equal(["R1"], "the other attributes are not touched");
    }

    [Test]
    public async Task What_the_customer_typed_or_emptied_is_kept()
    {
        await ShowCartAsync(10);
        _saved[NopCustomerDefaults.CheckoutAttributes] = Xml("MINE");

        await ShowCartAsync(20);
        SavedNumber().Should().Be("MINE");

        await _service.ForgetPrefillAsync(_customer, StoreId);
        _saved[NopCustomerDefaults.CheckoutAttributes] = null;
        await ShowCartAsync(10);
        SavedNumber().Should().Be("PN-10", "the next order starts again");

        _saved[NopCustomerDefaults.CheckoutAttributes] = null;
        await ShowCartAsync(10);
        SavedNumber().Should().BeNull("the customer emptied it");
    }

    [Test]
    public async Task Nothing_is_filled_in_when_the_order_has_no_single_packname_number()
    {
        await ShowCartAsync(10, 0);
        await ShowCartAsync(0);
        await ShowCartAsync(30);
        await ShowCartAsync();

        _packNamesOn = false;
        await ShowCartAsync(10);

        _packNamesOn = true;
        _settings.POEntryEnabled = false;
        await ShowCartAsync(10);

        _settings.POEntryEnabled = true;
        _settings.OrderPONumberAttributeId = 0;
        await ShowCartAsync(10);

        _saved.Should().BeEmpty();
    }

    [Test]
    public async Task A_number_can_be_left_for_the_approver_only_where_one_may_be_asked()
    {
        (await _service.CanLeaveForApproverAsync(CustomerId, StoreId)).Should().BeTrue();

        _hasRule = false;
        (await _service.CanLeaveForApproverAsync(CustomerId, StoreId)).Should().BeFalse();

        _hasRule = true;
        _settings.OrderPONumberByApprover = false;
        (await _service.CanLeaveForApproverAsync(CustomerId, StoreId)).Should().BeFalse();
    }

    #endregion

    #region Orders

    [Test]
    public async Task A_replacement_order_has_the_number_of_the_original_order_only()
    {
        var todaysCart = Xml("TODAY", "R9");

        var copied = await _service.CopyOrderPONumberAsync(NewOrder("ORIGINAL"), todaysCart);
        _parser.ParseValues(copied, 5).Should().Equal("ORIGINAL");
        _parser.ParseValues(copied, 6).Should().Equal("R9");

        _parser.ParseValues(await _service.CopyOrderPONumberAsync(NewOrder(null), todaysCart), 5).Should().BeEmpty();
        _parser.ParseValues(await _service.CopyOrderPONumberAsync(NewOrder("ORIGINAL"), null!), 5).Should().Equal("ORIGINAL");

        _settings.OrderPONumberAttributeId = 0;
        (await _service.CopyOrderPONumberAsync(NewOrder("ORIGINAL"), todaysCart)).Should().Be(todaysCart);
    }

    #endregion

    #region Approver

    [Test]
    public async Task The_approver_enters_the_number_of_an_order_without_one()
    {
        var order = NewOrder(null, "Reference: R1");

        (await _service.SetByApproverAsync(order, " 4500 ")).Should().Be(OrderPONumberResult.Changed);

        (await _service.GetOrderPONumberAsync(order)).Should().Be("4500");
        _parser.ParseValues(order.CheckoutAttributesXml, 6).Should().Equal("R1");
        order.CheckoutAttributeDescription.Should().Be("Reference: R1<br />PO number: 4500");
    }

    [Test]
    public async Task The_approver_corrects_the_customers_number()
    {
        var order = NewOrder("1", "Reference: R1<br />Pedido: 1");
        order.CustomerLanguageId = 2;

        (await _service.SetByApproverAsync(order, "2")).Should().Be(OrderPONumberResult.Changed);

        _parser.ParseValues(order.CheckoutAttributesXml, 5).Should().Equal(["2"], "the old number is replaced, not joined");
        order.CheckoutAttributeDescription.Should().Be("Reference: R1<br />Pedido: 2");
    }

    [Test]
    public async Task An_empty_box_keeps_the_orders_number_and_is_refused_only_when_one_is_required()
    {
        (await _service.SetByApproverAsync(NewOrder("1"), " ")).Should().Be(OrderPONumberResult.Unchanged);
        (await _service.SetByApproverAsync(NewOrder("1"), "1")).Should().Be(OrderPONumberResult.Unchanged);
        (await _service.SetByApproverAsync(NewOrder(null), null!)).Should().Be(OrderPONumberResult.Required);

        _poAttribute.IsRequired = false;
        (await _service.SetByApproverAsync(NewOrder(null), null!)).Should().Be(OrderPONumberResult.Unchanged);
    }

    [Test]
    public async Task A_number_of_the_wrong_length_is_refused_and_the_order_is_not_changed()
    {
        _poAttribute.ValidationMinLength = 4;
        var order = NewOrder(null, "Reference: R1");
        var before = order.CheckoutAttributesXml;

        (await _service.SetByApproverAsync(order, "123")).Should().Be(OrderPONumberResult.Invalid);

        order.CheckoutAttributesXml.Should().Be(before);
        order.CheckoutAttributeDescription.Should().Be("Reference: R1");
    }

    [Test]
    public async Task A_store_that_does_not_let_the_approver_enter_it_ignores_what_is_posted_and_asks_for_nothing()
    {
        _settings.OrderPONumberByApprover = false;
        var order = NewOrder(null);

        (await _service.SetByApproverAsync(order, "4500")).Should().Be(OrderPONumberResult.Unchanged);
        (await _service.SetByApproverAsync(order, null!)).Should().Be(OrderPONumberResult.Unchanged);
        (await _service.GetOrderPONumberAsync(order)).Should().BeNull();
        (await _service.GetApproverEntryAsync(NewOrder("1"))).Should().Be(new OrderPONumberEntry("PO number", "1", false, true, 255));

        _settings.OrderPONumberAttributeId = 0;
        (await _service.GetApproverEntryAsync(NewOrder("1"))).Should().BeNull();
    }

    #endregion
}
