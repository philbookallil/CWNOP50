using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Core.Domain.Tax;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Orders;
using Nop.Web.Factories;
using Nop.Web.Models.Checkout;
using Nop.Web.Models.Common;
using NUnit.Framework;

namespace CW.Tests.Core.Factories;

/// <summary>
/// nop's checkout models while the order goes only to the customer's branch
/// </summary>
[TestFixture]
public class CheckoutOverrideModelFactoryTests
{
    private readonly Address _home = new() { Id = 40, Address1 = "1 Home St" };
    private readonly Address _incomplete = new() { Id = 41 };
    private readonly Address _branchCopy = new() { Id = 101, Address1 = "10 Northside Road" };

    private BranchDeliveryContext _context = null!;
    private CheckoutOverrideModelFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new BranchDeliveryContext();
        var customer = new Customer { Id = 7 };

        var work = new Mock<IWorkContext>();
        work.Setup(mock => mock.GetCurrentCustomerAsync()).ReturnsAsync(customer);
        var customers = new Mock<ICustomerService>();
        customers.Setup(mock => mock.GetAddressesByCustomerIdAsync(7)).ReturnsAsync([_home, _incomplete, _branchCopy]);
        var addresses = new Mock<IAddressService>();
        addresses.Setup(mock => mock.IsAddressValidAsync(It.IsAny<Address>())).ReturnsAsync((Address address) => address.Id != 41);
        var cart = new Mock<IShoppingCartService>();
        cart.Setup(mock => mock.ShoppingCartRequiresShippingAsync(It.IsAny<IList<ShoppingCartItem>>())).ReturnsAsync(true);

        var models = new Mock<IAddressModelFactory>();
        models.Setup(mock => mock.PrepareAddressModelAsync(It.IsAny<AddressModel>(), It.IsAny<Address>(), It.IsAny<bool>(), It.IsAny<AddressSettings>(),
                It.IsAny<Func<Task<IList<Country>>>>(), It.IsAny<bool>(), It.IsAny<Customer>(), It.IsAny<string>()))
            .Callback(new InvocationAction(call => ((AddressModel)call.Arguments[0]).Id = ((Address?)call.Arguments[1])?.Id ?? 0)).Returns(Task.CompletedTask);

        _factory = TestObject.Create<CheckoutOverrideModelFactory>();
        TestObject.Set(_factory, "_branchDeliveryContext", _context);
        TestObject.Set(_factory, "_workContext", work.Object);
        TestObject.Set(_factory, "_customerService", customers.Object);
        TestObject.Set(_factory, "_addressService", addresses.Object);
        TestObject.Set(_factory, "_addressModelFactory", models.Object);
        TestObject.Set(_factory, "_shoppingCartService", cart.Object);
        TestObject.Set(_factory, "_addressSettings", new AddressSettings());
        TestObject.Set(_factory, "_orderSettings", new OrderSettings { DisplayPickupInStoreOnShippingMethodPage = true });
        TestObject.Set(_factory, "_shippingSettings", new ShippingSettings { ShipToSameAddress = true });
        TestObject.Set(_factory, "_taxSettings", new TaxSettings());
    }

    private void TheOrderGoesToTheBranch() => _context.Delivery = new BranchDelivery(_branchCopy, "Northside");

    private async Task<CheckoutShippingAddressModel> ShippingAsync()
    {
        var model = new CheckoutShippingAddressModel();
        await _factory.PrepareShippingAddressModelAsync(model, []);
        return model;
    }

    private async Task<CheckoutBillingAddressModel> BillingAsync()
    {
        var model = new CheckoutBillingAddressModel();
        await _factory.PrepareBillingAddressModelAsync(model, []);
        return model;
    }

    [Test]
    public async Task The_branchs_address_is_the_only_delivery_address()
    {
        TheOrderGoesToTheBranch();

        var model = await ShippingAsync();

        model.ExistingAddresses.Select(address => address.Id).Should().Equal(101);
        model.InvalidExistingAddresses.Should().BeEmpty();
        model.CustomProperties[CheckoutOverrideModelFactory.BranchNameProperty].Should().Be("Northside");
    }

    [Test]
    public async Task Every_billing_address_stays_but_none_is_shipped_to()
    {
        TheOrderGoesToTheBranch();

        var model = await BillingAsync();

        model.ExistingAddresses.Select(address => address.Id).Should().Equal(40, 101);
        model.ShipToSameAddressAllowed.Should().BeFalse();
        model.ShipToSameAddress.Should().BeFalse();
    }

    /// <summary>
    /// A head office without a street: nop would tell the customer that one of their addresses is invalid
    /// </summary>
    [Test]
    public async Task An_incomplete_branch_address_is_not_reported_as_the_customers_mistake()
    {
        _context.Delivery = new BranchDelivery(_incomplete, "Head office");

        (await BillingAsync()).InvalidExistingAddresses.Should().BeEmpty();
        (await ShippingAsync()).ExistingAddresses.Select(address => address.Id).Should().Equal(41);
    }

    [Test]
    public async Task An_incomplete_address_of_the_customer_is_still_reported()
    {
        TheOrderGoesToTheBranch();

        (await BillingAsync()).InvalidExistingAddresses.Select(address => address.Id).Should().Equal(41);
    }

    [Test]
    public async Task Any_other_checkout_has_nops_models()
    {
        var shipping = await ShippingAsync();
        var billing = await BillingAsync();

        shipping.ExistingAddresses.Select(address => address.Id).Should().Equal(40, 101);
        shipping.InvalidExistingAddresses.Should().ContainSingle();
        shipping.CustomProperties.Should().BeEmpty();
        billing.ShipToSameAddressAllowed.Should().BeTrue();
        billing.ShipToSameAddress.Should().BeTrue();
    }
}
