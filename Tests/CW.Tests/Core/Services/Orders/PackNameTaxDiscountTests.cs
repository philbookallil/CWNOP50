using AwesomeAssertions;
using Moq;
using Moq.Protected;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Core.Domain.Stores;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Orders.Views;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settlement;
using Nop.Services.Catalog;
using Nop.Services.Discounts;
using Nop.Services.Tax;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The tax of a packname order: worked out with the subtotal discount the order really gives. Subsidy pays first, so a
/// discount is limited to what is left to pay, and the tax must not be reduced by the part that was not given
/// </summary>
/// <remarks>
/// The service is registered under two interfaces, so the caller of the tax and the tax provider hold two objects in one
/// request. The tests use two as well.
/// </remarks>
[TestFixture]
public class PackNameTaxDiscountTests
{
    private const decimal TaxRate = 10m;

    private static readonly Customer Customer = new() { Id = 4 };

    private List<PackNameShoppingCartItem> _cart = null!;
    private Dictionary<int, decimal> _rates = null!;
    private PackName? _packName;
    private decimal _subsidy;
    private decimal _discountPercentage;
    private decimal? _shipping;
    private ShippingSettings _shippingSettings = null!;
    private Mock<ITaxService> _taxService = null!;
    private OrderTotalCalculationOverrideService _checkout = null!;
    private OrderTotalCalculationOverrideService _provider = null!;

    [SetUp]
    public void SetUp()
    {
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _cart = [Line(1, 100m)];
        _rates = new Dictionary<int, decimal>();
        _packName = new PackName { Id = 13 };
        _subsidy = 0;
        _discountPercentage = 50;
        _shipping = 0;
        _shippingSettings = new ShippingSettings();

        _taxService = new Mock<ITaxService>();
        _taxService.Setup(service => service.GetProductPriceAsync(It.IsAny<Product>(), It.IsAny<decimal>(), It.IsAny<bool>(), It.IsAny<Customer>()))
            .ReturnsAsync((Product product, decimal price, bool includingTax, Customer customer) =>
            {
                var rate = _rates.GetValueOrDefault(product.Id, TaxRate);
                return (includingTax ? price * (1 + rate / 100) : price, rate);
            });

        _checkout = CreateService();
        _provider = CreateService();

        //as nop's tax provider does: it asks its own calculation service for the subtotal of the cart it is given
        _taxService.Setup(service => service.GetTaxTotalAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<bool>()))
            .Returns(async (IList<ShoppingCartItem> cart, bool usePaymentMethodAdditionalFee) => await ProviderTaxAsync(cart));
    }

    //the price is kept in the attributes text, which nothing else reads here
    private static PackNameShoppingCartItem Line(int id, decimal price, int productId = 50) => new()
    {
        Id = id, CustomerId = 4, StoreId = 1, PackNameId = 13, ProductId = productId, Quantity = 1,
        AttributesXml = price.ToString(System.Globalization.CultureInfo.InvariantCulture)
    };

    private async Task<TaxTotalResult> ProviderTaxAsync(IList<ShoppingCartItem> cart)
    {
        var (_, _, _, _, taxRates) = await _provider.GetShoppingCartSubTotalAsync(cart, false);

        return new TaxTotalResult { TaxTotal = taxRates.Values.Sum(), TaxRates = taxRates };
    }

    private OrderTotalCalculationOverrideService CreateService()
    {
        var customerService = new Mock<ICustomerOverrideService>();
        customerService.Setup(service => service.GetShoppingCartCustomerAsync(It.IsAny<IList<ShoppingCartItem>>())).ReturnsAsync(Customer);
        customerService.Setup(service => service.GetCustomerRolesAsync(It.IsAny<Customer>(), It.IsAny<bool>())).ReturnsAsync(new List<CustomerRole>());

        var cartService = new Mock<IShoppingCartOverrideService>();
        cartService.Setup(service => service.GetPackNameShoppingCartItemsAsync(It.IsAny<Customer>(), It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(() => _cart.ToList());
        cartService.Setup(service => service.GetSubTotalAsync(It.IsAny<ShoppingCartItem>(), It.IsAny<bool>()))
            .ReturnsAsync((ShoppingCartItem item, bool includeDiscounts) =>
                (decimal.Parse(item.AttributesXml, System.Globalization.CultureInfo.InvariantCulture), 0m, new List<Discount>(), null));

        var productService = new Mock<IProductService>();
        productService.Setup(service => service.GetProductByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => new Product { Id = id });

        var discount = new Discount { Id = 9 };
        var discountService = new Mock<IDiscountService>();
        discountService.Setup(service => service.GetAllDiscountsAsync(DiscountType.AssignedToOrderSubTotal, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<bool?>(), It.IsAny<int>())).ReturnsAsync([discount]);
        discountService.Setup(service => service.ValidateDiscountAsync(It.IsAny<Discount>(), It.IsAny<Customer>(), It.IsAny<string[]>()))
            .ReturnsAsync(new DiscountValidationResult { IsValid = true });
        discountService.Setup(service => service.GetPreferredDiscount(It.IsAny<IList<Discount>>(), It.IsAny<decimal>(), out It.Ref<decimal>.IsAny))
            .Returns(new PreferredDiscount((IList<Discount> discounts, decimal amount, out decimal discountAmount) =>
            {
                discountAmount = amount * _discountPercentage / 100;
                return discountAmount > 0 ? discounts.ToList() : [];
            }));

        var priceCalculationService = new Mock<IPriceCalculationService>();
        priceCalculationService.Setup(service => service.RoundPriceAsync(It.IsAny<decimal>(), It.IsAny<Currency>()))
            .ReturnsAsync((decimal value, Currency currency) => Math.Round(value, 2));

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(Customer);
        var packNameContext = new Mock<IPackNameContext>();
        packNameContext.Setup(context => context.GetCurrentPackNameAsync(It.IsAny<Customer>())).ReturnsAsync(() => _packName!);

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(service => service.GetCartReturnRequestItemsAsync(It.IsAny<int>())).ReturnsAsync(new Dictionary<int, ReturnRequestItem>());

        var pipeline = new Mock<ISettlementPipeline>();
        pipeline.Setup(service => service.QuoteAsync(It.IsAny<SettlementContext>(), It.IsAny<decimal>()))
            .ReturnsAsync((SettlementContext context, decimal amount) => new SettlementPlan
            {
                SettleableAmount = amount,
                Lines = [new SettlementLine { SourceName = SettlementSourceNames.SUBSIDY, Priority = 1, Amount = Math.Min(_subsidy, amount) }]
            });

        var given = new object[]
        {
            customerService.Object, cartService.Object, productService.Object, discountService.Object, priceCalculationService.Object, storeContext.Object,
            workContext.Object, packNameContext.Object, pipeline.Object, exchangeService.Object, _taxService.Object, _shippingSettings, new NoCache(),
            new ShoppingCartSettings { RoundPricesDuringCalculation = true }, new CatalogSettings()
        };

        var arguments = typeof(OrderTotalCalculationOverrideService).GetConstructors().Single().GetParameters()
            .Select(parameter => given.FirstOrDefault(parameter.ParameterType.IsInstanceOfType)
                ?? (parameter.ParameterType.IsInterface
                    ? ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(parameter.ParameterType))!).Object
                    : Activator.CreateInstance(parameter.ParameterType)))
            .ToArray();

        var service = new Mock<OrderTotalCalculationOverrideService>(MockBehavior.Loose, arguments) { CallBase = true };

        //the shipping of the destinations is not what is tested: a price including tax, or null when it cannot be rated yet
        service.Protected().Setup<Task<(List<PackNameShippingPrice>, decimal, List<Discount>)>>("GetShippingTotalsByPackNames",
                ItExpr.IsAny<IList<PackNameShoppingCartItem>>(), ItExpr.IsAny<MultiStoreSettings>(), ItExpr.IsAny<bool>(), ItExpr.IsAny<bool>())
            .ReturnsAsync(() => ([new PackNameShippingPrice { Price = _shipping, PriceInclTaxt = _shipping, PriceExclTaxt = _shipping }], 0m, []));

        return service.Object;
    }

    private delegate List<Discount> PreferredDiscount(IList<Discount> discounts, decimal amount, out decimal discountAmount);

    private sealed class NoCache : IShortTermCacheManager
    {
        public Task<T> GetAsync<T>(Func<Task<T>> acquire, CacheKey cacheKey, params object[] cacheKeyParameters) => acquire();
        public CacheKey PrepareKey(CacheKey cacheKey, params object[] cacheKeyParameters) => cacheKey;
        public CacheKey PrepareKeyForDefaultCache(CacheKey cacheKey, params object[] cacheKeyParameters) => cacheKey;
        public void Remove(string cacheKey, params object[] cacheKeyParameters) { }
        public void RemoveByPrefix(string prefix, params object[] prefixParameters) { }
    }

    private IList<ShoppingCartItem> Cart => _cart.Cast<ShoppingCartItem>().ToList();

    [TestCase(0, 5, TestName = "Without_subsidy_the_whole_discount_reduces_the_tax")]
    [TestCase(55, 5, TestName = "With_a_balance_as_large_as_the_discount_the_whole_discount_reduces_the_tax")]
    [TestCase(80, 7.27, TestName = "A_discount_limited_by_subsidy_reduces_the_tax_by_the_part_given")]
    [TestCase(110, 10, TestName = "A_discount_that_gives_nothing_leaves_the_tax_whole")]
    public async Task Tax_follows_the_discount_given(double subsidy, double expectedTax)
    {
        _subsidy = (decimal)subsidy;

        var (tax, taxRates) = await _checkout.GetTaxTotalAsync(Cart);

        tax.Should().Be((decimal)expectedTax);
        taxRates[TaxRate].Should().Be((decimal)expectedTax);
    }

    [Test]
    public async Task The_tax_is_the_tax_inside_what_the_order_charges()
    {
        _subsidy = 80;

        var (discountInclTax, _, _) = await _checkout.GetAppliedSubTotalDiscountAsync(Cart);
        var (tax, _) = await _checkout.GetTaxTotalAsync(Cart);

        //goods of 110 including tax, less the discount given, hold one eleventh of tax
        tax.Should().Be(Math.Round((110 - discountInclTax) / 11, 2));
    }

    [Test]
    public async Task Each_tax_rate_keeps_its_share()
    {
        _cart = [Line(1, 100m), Line(2, 100m, 51)];
        _rates[51] = 20;
        _subsidy = 200; //of 230 including tax, so 30 of a discount of 115 is given

        var (tax, taxRates) = await _checkout.GetTaxTotalAsync(Cart);

        taxRates[10].Should().Be(8.70m);
        taxRates[20].Should().Be(17.39m);
        tax.Should().Be(26.09m);
    }

    [Test]
    public async Task A_discount_of_the_whole_order_limited_by_subsidy_leaves_the_tax_of_the_rest()
    {
        _discountPercentage = 100;
        _subsidy = 80;

        (await _checkout.GetTaxTotalAsync(Cart)).taxTotal.Should().Be(7.27m);
    }

    [Test]
    public async Task While_shipping_cannot_be_rated_the_discount_is_not_limited()
    {
        _shipping = null;
        _subsidy = 80;

        (await _checkout.GetTaxTotalAsync(Cart)).taxTotal.Should().Be(5m);
    }

    [TestCase(true, TestName = "A_discount_that_is_not_limited_leaves_nops_tax_to_the_cent")]
    [TestCase(false, TestName = "A_discount_that_is_not_limited_leaves_nops_tax_to_the_cent_while_shipping_cannot_be_rated")]
    public async Task Unlimited_discount_leaves_nops_tax(bool shippingRated)
    {
        //a discount of 1.061, shown as 1.06: a tax worked out from the rounded figure would be 0.96
        _cart = [Line(1, 10.61m)];
        _discountPercentage = 10;
        _shipping = shippingRated ? 0 : null;

        (await _checkout.GetTaxTotalAsync(Cart)).taxTotal.Should().Be(0.95m);
    }

    [Test]
    public async Task Without_a_packname_the_tax_is_nops()
    {
        _packName = null;
        _subsidy = 80;

        (await _checkout.GetTaxTotalAsync(Cart)).taxTotal.Should().Be(5m);
    }

    [Test]
    public async Task A_return_orders_own_cart_is_nops()
    {
        _subsidy = 80;
        IList<ShoppingCartItem> cart = [Line(0, 100m)];

        (await _checkout.GetTaxTotalAsync(cart)).taxTotal.Should().Be(5m);
    }

    [Test]
    public async Task Free_shipping_is_decided_on_the_subtotal_it_is_always_decided_on()
    {
        //after the whole discount the goods are 50, after the part given 72.73
        _shippingSettings.FreeShippingOverXEnabled = true;
        _shippingSettings.FreeShippingOverXValue = 60;
        _subsidy = 80;

        bool? free = null;
        _taxService.Setup(service => service.GetTaxTotalAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<bool>()))
            .Returns(async (IList<ShoppingCartItem> cart, bool usePaymentMethodAdditionalFee) =>
            {
                free = await _provider.IsFreeShippingAsync(cart);
                return await ProviderTaxAsync(cart);
            });

        (await _checkout.GetTaxTotalAsync(Cart)).taxTotal.Should().Be(7.27m);

        free.Should().Be(await _checkout.IsFreeShippingAsync(Cart)).And.BeFalse();
    }

    [Test]
    public async Task The_total_a_payment_fee_asks_for_while_the_tax_is_worked_out_is_the_same_as_outside()
    {
        //29.94 is left of 230: worked out again from the limited discount, two tax rates would make it 29.93
        _cart = [Line(1, 100m), Line(2, 100m, 51)];
        _rates[51] = 20;
        _subsidy = 200.06m;

        decimal? inside = null;
        _taxService.Setup(service => service.GetTaxTotalAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<bool>()))
            .Returns(async (IList<ShoppingCartItem> cart, bool usePaymentMethodAdditionalFee) =>
            {
                inside = (await _provider.GetAppliedSubTotalDiscountAsync(cart)).discountAmountInclTax;
                return await ProviderTaxAsync(cart);
            });

        await _checkout.GetTaxTotalAsync(Cart);

        (await _checkout.GetAppliedSubTotalDiscountAsync(Cart)).discountAmountInclTax.Should().Be(29.94m);
        inside.Should().Be(29.94m);
    }

    [Test]
    public async Task After_the_tax_the_subtotal_shows_the_whole_discount_again()
    {
        _subsidy = 80;

        await _checkout.GetTaxTotalAsync(Cart);

        (await _checkout.GetShoppingCartSubTotalAsync(Cart, true)).discountAmount.Should().Be(55m);
    }

    [Test]
    public async Task A_provider_that_fails_leaves_no_limit_behind()
    {
        _subsidy = 80;
        _taxService.Setup(service => service.GetTaxTotalAsync(It.IsAny<IList<ShoppingCartItem>>(), It.IsAny<bool>())).ThrowsAsync(new InvalidOperationException());

        await FluentActions.Awaiting(() => _checkout.GetTaxTotalAsync(Cart)).Should().ThrowAsync<InvalidOperationException>();

        (await _provider.GetShoppingCartSubTotalAsync(Cart, true)).discountAmount.Should().Be(55m);
    }
}
