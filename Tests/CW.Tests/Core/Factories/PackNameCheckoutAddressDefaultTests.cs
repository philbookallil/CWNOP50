using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Security;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Shipping;
using Nop.Services.Tax;
using Nop.Web.Factories;
using NUnit.Framework;

namespace CW.Tests.Core.Factories;

/// <summary>
/// The address the packname checkout pre-selects. A packname whose box gets no address shows an error and stays shut,
/// so an address it offers could never be chosen: a branch without an address leaves the packname's own, then its
/// customer's, when the store delivers to homes.
/// </summary>
[TestFixture]
public class PackNameCheckoutAddressDefaultTests
{
    private const int PackNameId = 1049;
    private const int BranchId = 4;
    private const int CustomerId = 5055;

    private Mock<IShoppingCartOverrideService> _cart;
    private Mock<IBranchService> _branches;
    private Mock<IPackNameService> _packNames;
    private Mock<ICustomerService> _customers;
    private Customer _customer;

    private class Factory : PackNameCheckoutModelFactory
    {
        public Factory(IShoppingCartOverrideService cart, IBranchService branches, IPackNameService packNames, ICustomerService customers)
            : base(cart, branches, Mock.Of<IWorkContext>(), Mock.Of<IAddressService>(), Mock.Of<IAddressModelFactory>(), new AddressSettings(),
                Mock.Of<ICountryService>(), packNames, Mock.Of<IOrderTotalCalculationService>(), Mock.Of<ITaxService>(), Mock.Of<ICurrencyService>(),
                Mock.Of<IPriceFormatter>(), customers, Mock.Of<ISettingService>(), Mock.Of<IShippingService>(), new CaptchaSettings(), new OrderSettings(),
                Mock.Of<IShoppingCartOverrideModelFactory>(), Localization(), Mock.Of<IStateProvinceService>(), new CustomerSettings(),
                new MediaSettings(), Mock.Of<IPackNameShippingAssignmentService>(), Mock.Of<IRepository<Address>>(),
                Mock.Of<IOrderTotalCalculationOverrideService>(), Mock.Of<ISubsidyService>())
        {
        }

        //nop's billing address validator, built in the constructor, reads its messages at once
        private static ILocalizationService Localization()
        {
            var localization = new Mock<ILocalizationService>();
            localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

            return localization.Object;
        }

        public Task<(int?, bool)> Resolve(MultiStoreSettings settings, PackNameShippingAssignments assignments) =>
            ResolvePackNameAddressIdAsync(PackNameId, BranchId, settings, assignments);
    }

    [SetUp]
    public void SetUp()
    {
        _customer = new Customer { Id = CustomerId, ShippingAddressId = 6170 };

        _cart = new Mock<IShoppingCartOverrideService>();
        _branches = new Mock<IBranchService>();
        _packNames = new Mock<IPackNameService>();
        _packNames.Setup(service => service.GetAddressesByPackNameIdAsync(PackNameId)).ReturnsAsync(new List<Address>());
        _packNames.Setup(service => service.GetPackNameByIdAsync(PackNameId)).ReturnsAsync(new PackName { Id = PackNameId, CustomerId = CustomerId });

        _customers = new Mock<ICustomerService>();
        _customers.Setup(service => service.GetCustomerByIdAsync(CustomerId)).ReturnsAsync(_customer);
        _customers.Setup(service => service.GetCustomerAddressAsync(CustomerId, 6170)).ReturnsAsync(new Address { Id = 6170 });
        _customers.Setup(service => service.GetAddressesByCustomerIdAsync(CustomerId)).ReturnsAsync(new List<Address> { new() { Id = 6171 }, new() { Id = 6170 } });
    }

    private Factory Build() => new(_cart.Object, _branches.Object, _packNames.Object, _customers.Object);

    private static MultiStoreSettings HomeDelivery(bool on) => new() { AllowHomeDelivery = on };

    [Test]
    public async Task The_branchs_address_comes_first()
    {
        _branches.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(BranchId)).ReturnsAsync(new Address { Id = 22 });
        var assignments = new PackNameShippingAssignments();

        var (addressId, defaulted) = await Build().Resolve(HomeDelivery(true), assignments);

        addressId.Should().Be(22);
        defaulted.Should().BeTrue();
        assignments.GetAddressId(PackNameId).Should().Be(22);
    }

    [Test]
    public async Task A_branch_without_an_address_leaves_the_packnames_own()
    {
        _packNames.Setup(service => service.GetAddressesByPackNameIdAsync(PackNameId)).ReturnsAsync(new List<Address> { new() { Id = 300 }, new() { Id = 301 } });

        var (addressId, _) = await Build().Resolve(HomeDelivery(true), new PackNameShippingAssignments());

        addressId.Should().Be(300);
    }

    [Test]
    public async Task Then_the_customers_shipping_address()
    {
        var assignments = new PackNameShippingAssignments();

        var (addressId, defaulted) = await Build().Resolve(HomeDelivery(true), assignments);

        addressId.Should().Be(6170);
        defaulted.Should().BeTrue();
        assignments.GetAddressId(PackNameId).Should().Be(6170);
    }

    [Test]
    public async Task A_shipping_address_that_is_no_longer_the_customers_gives_way_to_their_first()
    {
        _customers.Setup(service => service.GetCustomerAddressAsync(CustomerId, 6170)).ReturnsAsync((Address)null);

        var (addressId, _) = await Build().Resolve(HomeDelivery(true), new PackNameShippingAssignments());

        addressId.Should().Be(6171);
    }

    [Test]
    public async Task Without_home_delivery_a_branch_without_an_address_pre_selects_nothing()
    {
        var (addressId, defaulted) = await Build().Resolve(HomeDelivery(false), new PackNameShippingAssignments());

        addressId.Should().BeNull();
        defaulted.Should().BeFalse();
        _customers.Verify(service => service.GetCustomerByIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_packname_without_a_customer_or_an_address_gets_nothing()
    {
        _packNames.Setup(service => service.GetPackNameByIdAsync(PackNameId)).ReturnsAsync(new PackName { Id = PackNameId });

        var (addressId, _) = await Build().Resolve(HomeDelivery(true), new PackNameShippingAssignments());

        addressId.Should().BeNull();
    }

    [Test]
    public async Task When_the_store_does_not_pre_select_nothing_is_chosen()
    {
        var settings = HomeDelivery(true);
        settings.DoNotPreSelectShippingAddress = true;

        var (addressId, _) = await Build().Resolve(settings, new PackNameShippingAssignments());

        addressId.Should().BeNull();
    }

    [Test]
    public async Task An_address_already_chosen_and_still_offered_is_kept()
    {
        var assignments = new PackNameShippingAssignments();
        assignments.SetAddressId(PackNameId, 6171);
        _cart.Setup(service => service.IsAddressValidForCheckoutAsync(BranchId, PackNameId, 6171, It.IsAny<MultiStoreSettings>())).ReturnsAsync(true);

        var (addressId, defaulted) = await Build().Resolve(HomeDelivery(true), assignments);

        addressId.Should().Be(6171);
        defaulted.Should().BeFalse();
    }
}
