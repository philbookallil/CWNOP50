using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Rendering;
using Moq;
using Moq.Protected;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Logging;
using Nop.Core.Domain.Orders;
using Nop.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Areas.Admin.Factories;
using Nop.Plugin.CW.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Services;
using Nop.Plugin.CW.Core.Services.Common;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Messages;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames.Import;
using Nop.Services.Common;
using Nop.Services.Common.Pdf;
using Nop.Services.Logging;
using Nop.Services.Messages;
using Nop.Web.Areas.Admin.Factories;
using Nop.Web.Areas.Admin.Infrastructure.Mapper;
using Nop.Web.Areas.Admin.Models.Customers;
using Nop.Web.Areas.Admin.Models.Logging;
using Nop.Web.Areas.Admin.Models.Orders;
using Nop.Web.Framework.Events;
using Nop.Web.Framework.Models;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Localization;

/// <summary>
/// The texts that are not language resources: the names of the activity types, the payment method of an order on its page,
/// its e-mails and its invoice, and the headers of the import
/// </summary>
[TestFixture]
public class SubsidyWordingPagesTests
{
    private readonly SubsidyWordingFixture _fixture = new() { CurrentStoreId = SubsidyWordingFixture.AllowanceStoreId };

    [OneTimeSetUp]
    public void InitMapper()
    {
        //the mapper is one for the whole test run, and refuses new profiles once it has mapped something
        if (MapperConfiguration.Mapper is null)
            MapperConfiguration.Init(new IOrderedMapperProfile[] { new AdminMapperConfiguration(), new CWMapperConfigurationProfile() }.OrderBy(profile => profile.Order));
    }

    private T Factory<T>() where T : class
    {
        var type = new ActivityLogType { Id = 3, Name = "Edit an subsidy" };

        var activity = new Mock<ICustomerActivityService>();
        activity.Setup(service => service.GetAllActivityTypesAsync()).ReturnsAsync(new List<ActivityLogType> { type });
        activity.Setup(service => service.GetActivityTypeByIdAsync(3)).ReturnsAsync(type);
        activity.Setup(service => service.GetAllActivitiesAsync(It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new PagedList<ActivityLog>(new List<ActivityLog> { new() { Id = 8, ActivityLogTypeId = 3, Comment = "Edited an subsidy ('Winter')" } }, 0, 10));

        var types = new Mock<IBaseAdminModelFactory>();
        types.Setup(factory => factory.PrepareActivityLogTypesAsync(It.IsAny<IList<SelectListItem>>(), It.IsAny<bool>(), It.IsAny<string>()))
            .Callback((IList<SelectListItem> items, bool _, string _) => items.Add(new SelectListItem("Edit an subsidy", "3"))).Returns(Task.CompletedTask);

        var instance = TestObject.Create<T>();
        TestObject.Set(instance, "_customerActivityService", activity.Object);
        TestObject.Set(instance, "_baseAdminModelFactory", types.Object);
        TestObject.Set(instance, "_subsidyWordingService", _fixture.Wording);
        SubsidyWordingFixture.FillWithMocks(instance);

        return instance;
    }

    [Test]
    public async Task The_activity_log_pages_name_the_types_in_the_store_s_word()
    {
        var factory = Factory<ActivityLogOverrideModelFactory>();

        (await factory.PrepareActivityLogTypeSearchModelAsync(new ActivityLogTypeSearchModel())).ActivityLogTypeListModel
            .Should().ContainSingle().Which.Name.Should().Be("Edit an allowance");
        (await factory.PrepareActivityLogSearchModelAsync(new ActivityLogSearchModel())).ActivityLogType
            .Should().ContainSingle().Which.Text.Should().Be("Edit an allowance");

        var entry = (await factory.PrepareActivityLogListModelAsync(new ActivityLogSearchModel { Length = 10 })).Data.Should().ContainSingle().Which;
        entry.ActivityLogTypeName.Should().Be("Edit an allowance");
        entry.Comment.Should().Be("Edited an subsidy ('Winter')", "an entry stays as it was written");
    }

    [Test]
    public async Task The_customer_page_s_activity_tab_does_too()
    {
        var model = await Factory<CustomerOverrideModelFactory>().PrepareCustomerActivityLogListModelAsync(new CustomerActivityLogSearchModel { Length = 10 },
            new Nop.Core.Domain.Customers.Customer { Id = 5 });

        model.Data.Should().ContainSingle().Which.ActivityLogTypeName.Should().Be("Edit an allowance");
    }

    [Test]
    public async Task The_admin_order_page_shows_the_payment_method_in_the_store_s_word()
    {
        var consumer = TestObject.Create<EventConsumer>();
        TestObject.Set(consumer, "_localizationService", _fixture.Localization(new() { ["plugins.cw.core.order.paymentmethod.subsidy"] = "Subsidy" }));

        var paidBySubsidy = new OrderModel { PaymentMethod = "Subsidy" };
        var paidByCard = new OrderModel { PaymentMethod = "Credit card" };

        await consumer.HandleEventAsync(new ModelPreparedEvent<BaseNopModel>(paidBySubsidy));
        await consumer.HandleEventAsync(new ModelPreparedEvent<BaseNopModel>(paidByCard));

        paidBySubsidy.PaymentMethod.Should().Be("Allowance");
        paidByCard.PaymentMethod.Should().Be("Credit card");
    }

    /// <summary>
    /// A service built with no dependency, then given a mock for each and the localization of the two stores
    /// </summary>
    private Mock<T> Service<T>() where T : class
    {
        var service = new Mock<T>(new object?[typeof(T).GetConstructors().Single().GetParameters().Length]) { CallBase = true };

        var addresses = new Mock<IAddressService>();
        addresses.Setup(mock => mock.GetAddressByIdAsync(It.IsAny<int>())).ReturnsAsync(new Address { FirstName = "Ann", LastName = "Lee" });

        _fixture.CurrentStoreId = SubsidyWordingFixture.SubsidyStoreId;
        TestObject.Set(service.Object, "_addressService", addresses.Object);
        TestObject.Set(service.Object, "_addressSettings", new AddressSettings(), optional: true);
        TestObject.Set(service.Object, "_localizationService", _fixture.Localization(new() { ["plugins.cw.core.order.paymentmethod.subsidy"] = "Subsidy" }));
        SubsidyWordingFixture.FillWithMocks(service.Object);

        return service;
    }

    [TearDown]
    public void BackToTheAllowanceStore()
    {
        _fixture.CurrentStoreId = SubsidyWordingFixture.AllowanceStoreId;
    }

    [TestCase(SubsidyWordingFixture.AllowanceStoreId, "Allowance")]
    [TestCase(SubsidyWordingFixture.SubsidyStoreId, "Subsidy")]
    public async Task An_order_s_e_mail_codes_are_in_the_word_of_its_store(int storeId, string expected)
    {
        int? storeOfTheTotals = null;

        var provider = Service<MessageTokenProviderOverride>();
        provider.Protected().Setup<Task<string>>("ProductListToHtmlTableAsync", ItExpr.IsAny<Order>(), ItExpr.IsAny<int>(), ItExpr.IsAny<int>())
            .Returns(() =>
            {
                storeOfTheTotals = SubsidyWordingScope.CurrentStoreId;
                return Task.FromResult("table");
            });
        provider.Protected().Setup<Task<string>>("RouteUrlAsync", ItExpr.IsAny<int>(), ItExpr.IsAny<string>(), ItExpr.IsAny<object>()).ReturnsAsync("url");
        provider.Protected().Setup<Task<string>>("BuildShippingDestinationsBlockAsync", ItExpr.IsAny<Order>(), ItExpr.IsAny<int>(), ItExpr.IsAny<int>()).ReturnsAsync("block");

        var tokens = new List<Token>();
        await provider.Object.AddOrderTokensAsync(tokens, new Order { Id = 50, StoreId = storeId, PaymentMethodSystemName = "Subsidy" }, 1);

        tokens.Should().ContainSingle(token => token.Key == "Order.PaymentMethod").Which.Value.Should().Be(expected);
        storeOfTheTotals.Should().Be(storeId, "the totals of nop's own e-mails are written in here too");
        SubsidyWordingScope.CurrentStoreId.Should().BeNull();
    }

    [TestCase("Subsidy", "Allowance")]
    [TestCase("Payments.CheckMoneyOrder", "Payments.CheckMoneyOrder")]
    public async Task The_invoice_shows_the_payment_method_in_the_word_of_the_order_s_store(string systemName, string expected)
    {
        var pdf = Service<PdfOverrideService>().Object;

        using var window = SubsidyWordingScope.Begin(SubsidyWordingFixture.AllowanceStoreId);

        var address = await TestObject.InvokeAsync<AddressItem>(pdf, "GetBillingAddressAsync", null, new Language { Id = 1 },
            new Order { Id = 50, StoreId = SubsidyWordingFixture.AllowanceStoreId, PaymentMethodSystemName = systemName });

        address.PaymentMethod.Should().Be(expected);
    }

    [Test]
    public async Task The_invoice_is_prepared_in_the_window_of_the_order_s_store()
    {
        int? store = null;
        var orders = new Mock<ICWOrderService>();
        orders.Setup(service => service.GetOrderShippingDestinationsAsync(50)).Callback(() => store = SubsidyWordingScope.CurrentStoreId)
            .ThrowsAsync(new InvalidOperationException("far enough"));

        var pdf = TestObject.Create<PdfOverrideService>();
        TestObject.Set(pdf, "_cwOrderService", orders.Object);

        var print = async () => await pdf.PrintOrderToPdfAsync(Stream.Null, new Order { Id = 50, StoreId = SubsidyWordingFixture.AllowanceStoreId });

        await print.Should().ThrowAsync<InvalidOperationException>();
        store.Should().Be(SubsidyWordingFixture.AllowanceStoreId);
    }

    [TestCase("Subsidy 1", "allowance 1", true)]
    [TestCase("Allowance 2 credit", "Subsidy 2 credit", true)]
    [TestCase("Subsidy 1", "Allowance 2", false)]
    [TestCase("Subsidy 1", "Allowance 1 credit", false)]
    [TestCase("Name", "NAME", true)]
    [TestCase("Name", "Group", false)]
    [TestCase("Subsidy 1", null, false)]
    public void An_import_column_is_the_same_in_either_word(string header, string? other, bool same)
    {
        PackNameImportHeaders.AreSame(header, other).Should().Be(same);
    }
}
