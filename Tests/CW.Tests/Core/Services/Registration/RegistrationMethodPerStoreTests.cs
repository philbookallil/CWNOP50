using System.Linq.Expressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Gdpr;
using Nop.Core.Domain.Tax;
using Nop.Core.Events;
using Nop.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Areas.Admin.Factories;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Customers;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Settings;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Core.Services.Shipping;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Messages;
using Nop.Services.Payments;
using Nop.Web.Areas.Admin.Infrastructure.Mapper;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Registration;

/// <summary>
/// nop's registration method, chosen for one store on the store settings: what the page shows, what a save writes, and
/// the customer page, which follows the method of the customer's own store
/// </summary>
[TestFixture]
[NonParallelizable]
public class RegistrationMethodPerStoreTests
{
    private const int STORE = 3;

    private Mock<ISettingService> _settingService = null!;
    private CustomerSettings _customerSettings = null!;

    [OneTimeSetUp]
    public void InitMapper()
    {
        //once a map has been used the mapper cannot be set up again
        if (MapperConfiguration.Mapper is null)
            MapperConfiguration.Init(new IOrderedMapperProfile[] { new AdminMapperConfiguration(), new CWMapperConfigurationProfile() }.OrderBy(profile => profile.Order));
    }

    [SetUp]
    public void SetUp()
    {
        _customerSettings = new CustomerSettings { UserRegistrationType = UserRegistrationType.EmailValidation, FirstNameRequired = true };
        _settingService = new Mock<ISettingService>();
        _settingService.Setup(service => service.LoadSettingAsync<MultiStoreSettings>(It.IsAny<int>())).ReturnsAsync(() => new MultiStoreSettings());
        _settingService.Setup(service => service.LoadSettingAsync<CustomerSettings>(STORE)).ReturnsAsync(() => _customerSettings);
    }

    #region Utilities

    private static ILocalizationService Localization()
    {
        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);
        localization.Setup(service => service.GetLocalizedEnumAsync(It.IsAny<UserRegistrationType>(), It.IsAny<int?>()))
            .ReturnsAsync((UserRegistrationType method, int? _) => method.ToString());

        return localization.Object;
    }

    private static ISubsidyService NoSubsidies()
    {
        var subsidies = new Mock<ISubsidyService>();
        subsidies.Setup(service => service.GetActiveSubsidiesByStoreIdAsync(STORE)).ReturnsAsync([]);

        return subsidies.Object;
    }

    private async Task SaveAsync(MultiStoreSettingsModel model)
    {
        model.StoreId = STORE;

        var controller = TestObject.Create<MultiStoreController>();
        TestObject.Set(controller, "_settingService", _settingService.Object);
        TestObject.Set(controller, "_packNameShippingMethodService", new Mock<IPackNameShippingMethodService>().Object);
        TestObject.Set(controller, "_subsidyService", NoSubsidies());
        TestObject.Set(controller, "_eventPublisher", new Mock<IEventPublisher>().Object);
        TestObject.Set(controller, "_cwFeatureService", new Mock<ICWFeatureService>().Object);
        TestObject.Set(controller, "_notificationService", new Mock<INotificationService>().Object);
        TestObject.Set(controller, "_localizationService", Localization());
        TestObject.Set(controller, "_customerActivityService", new Mock<ICustomerActivityService>().Object);

        await controller.StoreSettings(model, new FormCollection([]));
    }

    private Task<MultiStoreSettingsModel> PreparePageAsync(MultiStoreSettingsModel? model)
    {
        var paymentMethods = new Mock<IPaymentPluginManager>();
        paymentMethods.Setup(manager => manager.LoadAllPluginsAsync(It.IsAny<Customer>(), It.IsAny<int>())).ReturnsAsync([]);
        var shippingMethods = new Mock<IPackNameShippingMethodService>();
        shippingMethods.Setup(service => service.GetShippingMethodNamesAsync(STORE)).ReturnsAsync([]);
        var customers = new Mock<ICustomerService>();
        customers.Setup(service => service.GetAllCustomerRolesAsync(It.IsAny<bool>())).ReturnsAsync([]);
        var poNumbers = new Mock<IOrderPONumberService>();
        poNumbers.Setup(service => service.GetUsableAttributesAsync(STORE)).ReturnsAsync([]);

        return new CWSettingModelFactory(_settingService.Object, new Mock<IProductAttributeService>().Object, customers.Object, Localization(),
            poNumbers.Object, shippingMethods.Object, paymentMethods.Object, NoSubsidies()).PrepareMultiStoreSettingsModelAsync(model!, STORE);
    }

    private void ShouldHaveSaved(UserRegistrationType method)
    {
        _settingService.Verify(service => service.SaveSettingOverridablePerStoreAsync(It.Is<CustomerSettings>(settings => settings.UserRegistrationType == method),
            It.Is<Expression<Func<CustomerSettings, UserRegistrationType>>>(key => ((MemberExpression)key.Body).Member.Name == nameof(CustomerSettings.UserRegistrationType)),
            true, STORE, false), Times.Once);
    }

    private int CustomerSettingSaves() =>
        _settingService.Invocations.Count(call => call.Method.Name.StartsWith("Save") && call.Arguments[0] is CustomerSettings);

    #endregion

    [TestCase(UserRegistrationType.Standard)]
    [TestCase(UserRegistrationType.EmailValidation)]
    [TestCase(UserRegistrationType.AdminApproval)]
    [TestCase(UserRegistrationType.Disabled)]
    public async Task The_method_chosen_for_the_store_is_saved_for_that_store_alone(UserRegistrationType method)
    {
        await SaveAsync(new MultiStoreSettingsModel { RegistrationMethodId = (int)method, RegistrationMethodId_OverrideForStore = true });

        ShouldHaveSaved(method);
        CustomerSettingSaves().Should().Be(1);
    }

    [Test]
    public async Task Without_the_tick_the_store_goes_back_to_the_method_of_all_stores()
    {
        //the picker is disabled then, so the browser posts no method at all
        await SaveAsync(new MultiStoreSettingsModel());

        _settingService.Verify(service => service.SaveSettingOverridablePerStoreAsync(It.IsAny<CustomerSettings>(),
            It.IsAny<Expression<Func<CustomerSettings, UserRegistrationType>>>(), false, STORE, false), Times.Once);
        CustomerSettingSaves().Should().Be(1);
    }

    [TestCase(0)]
    [TestCase(9)]
    public async Task A_value_that_is_no_method_changes_nothing(int posted)
    {
        await SaveAsync(new MultiStoreSettingsModel { RegistrationMethodId = posted, RegistrationMethodId_OverrideForStore = true });

        CustomerSettingSaves().Should().Be(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_settings_page_shows_the_method_in_force_and_whether_it_is_the_stores_own(bool storesOwn)
    {
        _settingService.Setup(service => service.SettingExistsAsync(It.IsAny<CustomerSettings>(),
            It.IsAny<Expression<Func<CustomerSettings, UserRegistrationType>>>(), STORE)).ReturnsAsync(storesOwn);
        var model = await PreparePageAsync(null);

        model.RegistrationMethodId.Should().Be((int)UserRegistrationType.EmailValidation);
        model.RegistrationMethodId_OverrideForStore.Should().Be(storesOwn);
        model.AvailableRegistrationMethods.Select(item => item.Value).Should().Equal("1", "2", "3", "4");
        model.RegistrationDepartmentMode.Should().Be((int)RegistrationFieldMode.Required, "a store that has not chosen shows what applies to it");
    }

    [Test]
    public async Task After_a_refused_save_the_page_still_shows_the_method_the_store_follows()
    {
        //without the tick the picker posted nothing
        var model = await PreparePageAsync(new MultiStoreSettingsModel());

        model.RegistrationMethodId.Should().Be((int)UserRegistrationType.EmailValidation);
    }

    [Test]
    public async Task After_a_refused_save_the_page_keeps_the_method_just_chosen()
    {
        var model = await PreparePageAsync(new MultiStoreSettingsModel
        {
            RegistrationMethodId = (int)UserRegistrationType.Disabled,
            RegistrationMethodId_OverrideForStore = true
        });

        model.RegistrationMethodId.Should().Be((int)UserRegistrationType.Disabled);
    }

    [TestCase(UserRegistrationType.Standard, false, false)]
    [TestCase(UserRegistrationType.EmailValidation, false, true)]
    [TestCase(UserRegistrationType.AdminApproval, true, false)]
    public async Task The_customer_page_offers_the_messages_of_the_customers_own_store(UserRegistrationType method, bool welcome, bool activation)
    {
        _customerSettings.UserRegistrationType = method;
        var customer = new Customer { Id = 7, RegisteredInStoreId = STORE, Active = false };
        var customers = new Mock<ICustomerOverrideService>();
        customers.Setup(service => service.IsRegisteredAsync(customer, It.IsAny<bool>())).ReturnsAsync(true);
        //what follows the two buttons on the page is not under test: the preparation stops at the first thing it reads next
        var attributes = new Mock<IGenericAttributeService>();
        attributes.Setup(service => service.GetAttributeAsync<string>(customer, It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()))
            .ThrowsAsync(new OperationCanceledException());

        var factory = TestObject.Create<CustomerOverrideModelFactory>();
        TestObject.Set(factory, "_customerService", customers.Object);
        TestObject.Set(factory, "_settingService", _settingService.Object);
        //the store the page is open on says something else
        TestObject.Set(factory, "_customerSettings", new CustomerSettings
        {
            UserRegistrationType = welcome ? UserRegistrationType.EmailValidation : UserRegistrationType.AdminApproval
        });
        TestObject.Set(factory, "_taxSettings", new TaxSettings());
        TestObject.Set(factory, "_privateMessageSettings", new PrivateMessageSettings());
        TestObject.Set(factory, "_gdprSettings", new GdprSettings());
        TestObject.Set(factory, "_genericAttributeService", attributes.Object);
        var model = new ExtendedCustomerModel();

        var prepare = () => factory.PrepareExtendedCustomerModelAsync(model, customer);

        await prepare.Should().ThrowAsync<OperationCanceledException>();
        model.AllowSendingOfWelcomeMessage.Should().Be(welcome);
        model.AllowReSendingOfActivationMessage.Should().Be(activation);
    }
}
