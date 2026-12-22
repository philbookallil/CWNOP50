using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Approvals;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Affiliates;
using Nop.Services.Common;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The PO number of orders made from another order: a replacement the system places, and a re-order.
/// </summary>
[TestFixture]
public class OrderPONumberOrderTests
{
    private readonly Customer _customer = new() { Id = 7, Email = "steve@example.com", CurrencyId = 1, LanguageId = 1 };

    private Mock<IOrderPONumberService> _poNumberService = null!;
    private Mock<ICustomerOverrideService> _customerService = null!;
    private Mock<IGenericAttributeService> _genericAttributeService = null!;
    private OrderProcessingOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _poNumberService = new Mock<IOrderPONumberService>();
        _customerService = new Mock<ICustomerOverrideService>();
        _customerService.Setup(mock => mock.GetCustomerByIdAsync(7)).ReturnsAsync(_customer);
        _genericAttributeService = new Mock<IGenericAttributeService>();

        _service = TestObject.Create<OrderProcessingOverrideService>();
        TestObject.Set(_service, "_orderPONumberService", _poNumberService.Object);
        TestObject.Set(_service, "_customerService", _customerService.Object);
        TestObject.Set(_service, "_genericAttributeService", _genericAttributeService.Object);
    }

    [Test]
    public async Task A_replacement_order_gets_the_original_orders_number_in_place_of_todays_carts()
    {
        var original = new Order { Id = 1, StoreId = 1, BillingAddressId = 4 };
        var address = new Address { Id = 4, Email = "steve@example.com" };

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(mock => mock.GetOrderForReturnRequestAsync(It.IsAny<ReturnRequest>())).ReturnsAsync(original);
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(mock => mock.GetWorkingCurrencyAsync()).ReturnsAsync(new Currency { Rate = 1 });
        workContext.Setup(mock => mock.GetWorkingLanguageAsync()).ReturnsAsync(new Language { Id = 1 });
        var currencyService = new Mock<ICurrencyService>();
        currencyService.Setup(mock => mock.GetCurrencyByIdAsync(It.IsAny<int>())).ReturnsAsync(new Currency { Rate = 1 });
        var addressService = new Mock<IAddressService>();
        addressService.Setup(mock => mock.GetAddressByIdAsync(4)).ReturnsAsync(address);
        addressService.Setup(mock => mock.CloneAddress(address)).Returns(address);
        _genericAttributeService.Setup(mock => mock.GetAttributeAsync<string>(_customer, NopCustomerDefaults.CheckoutAttributes, 1, It.IsAny<string>())).ReturnsAsync("<today/>");
        _poNumberService.Setup(mock => mock.CopyOrderPONumberAsync(original, "<today/>")).ReturnsAsync("<original/>");

        //the text of the order is written from what the copy answered; the preparation is stopped there
        var formatter = new Mock<ICheckoutAttributeFormatter>();
        formatter.Setup(mock => mock.FormatAttributesAsync("<original/>", _customer, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ThrowsAsync(new OperationCanceledException());

        TestObject.Set(_service, "_exchangeService", exchangeService.Object);
        TestObject.Set(_service, "_affiliateService", Mock.Of<IAffiliateService>());
        TestObject.Set(_service, "_workContext", workContext.Object);
        TestObject.Set(_service, "_currencyService", currencyService.Object);
        TestObject.Set(_service, "_currencySettings", new CurrencySettings());
        TestObject.Set(_service, "_storeMappingService", Mock.Of<IStoreMappingService>());
        TestObject.Set(_service, "_languageService", Mock.Of<ILanguageService>());
        TestObject.Set(_service, "_addressService", addressService.Object);
        TestObject.Set(_service, "_countryService", Mock.Of<ICountryService>());
        TestObject.Set(_service, "_checkoutAttributeFormatter", formatter.Object);

        var prepare = () => TestObject.InvokeAsync(_service, "PrepareReturnOrderDetails", new ReturnRequest { StoreId = 1, CustomerId = 7 }, new ReturnRequestItem());

        await prepare.Should().ThrowAsync<OperationCanceledException>();
    }

    [Test]
    public async Task A_reorder_brings_its_number_as_one_the_customer_chose()
    {
        var order = new Order { Id = 1, StoreId = 1, CustomerId = 7, CheckoutAttributesXml = "<order/>" };

        var approvals = new Mock<IRepository<OrderApproval>>();
        approvals.Setup(mock => mock.Table).Returns(Array.Empty<OrderApproval>().AsQueryable());
        var orderService = new Mock<IOrderService>();
        orderService.Setup(mock => mock.GetOrderItemsAsync(1, It.IsAny<bool?>(), It.IsAny<bool?>(), It.IsAny<int>())).ReturnsAsync([]);

        TestObject.Set(_service, "_orderApprovalRepository", approvals.Object);
        TestObject.Set(_service, "_cwFeatureService", Mock.Of<ICWFeatureService>());
        TestObject.Set(_service, "_packNameService", Mock.Of<IPackNameService>());
        TestObject.Set(_service, "_orderService", orderService.Object);

        (await _service.ReOrderAsync(order)).Should().BeEmpty();

        _genericAttributeService.Verify(mock => mock.SaveAttributeAsync(_customer, NopCustomerDefaults.CheckoutAttributes, "<order/>", 1), Times.Once);
        _poNumberService.Verify(mock => mock.ForgetPrefillAsync(_customer, 1), Times.Once);
    }
}
