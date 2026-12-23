using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Common;
using Nop.Services.Customers;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The delivery address of an order without a packname in a store that delivers those only to the customer's branch
/// </summary>
[TestFixture]
public class BranchDeliveryServiceTests
{
    private Customer _customer = null!;
    private Branch? _branch;
    private Address? _branchAddress;
    private List<Address> _own = null!;
    private AddressSettings _settings = null!;
    private Mock<ICustomerService> _customers = null!;
    private Mock<IBranchDeliveryProvider> _provider = null!;
    private List<IBranchDeliveryProvider> _providers = null!;
    private int _inserted;

    [SetUp]
    public void SetUp()
    {
        _customer = new Customer { Id = 7, FirstName = "Ann", LastName = "Lee", Email = "ann@example.test", ShippingAddressId = 40 };
        _branch = new Branch { Id = 3, Name = "Northside", StoreId = 5 };
        _branchAddress = new Address { Id = 90, Company = "Odoo name", Address1 = "10 Northside Road", City = "Sydney", ZipPostalCode = "2000", Email = "branch@example.test", PhoneNumber = "02" };
        _own = [new Address { Id = 40, FirstName = "Ann", LastName = "Lee", Email = "ann@example.test", Address1 = "1 Home St", City = "Sydney" }];
        _settings = new AddressSettings { CompanyEnabled = true };
        _inserted = 0;

        _customers = new Mock<ICustomerService>();
        _customers.Setup(mock => mock.GetAddressesByCustomerIdAsync(7)).ReturnsAsync(() => _own);
        _customers.Setup(mock => mock.InsertCustomerAddressAsync(_customer, It.IsAny<Address>()))
            .Callback((Customer _, Address address) => _own.Add(address)).Returns(Task.CompletedTask);

        _provider = new Mock<IBranchDeliveryProvider>();
        _provider.Setup(mock => mock.AppliesToStoreAsync(5)).ReturnsAsync(true);
        _provider.Setup(mock => mock.GetBranchAddressAsync(It.IsAny<Branch>())).ReturnsAsync(() => _branchAddress!);
        _providers = [_provider.Object];
    }

    private BranchDeliveryService Service()
    {
        var branches = new Mock<IBranchService>();
        branches.Setup(mock => mock.GetBranchByCustomerIdAsync(7)).ReturnsAsync(() => _branch!);

        //nop's own comparison and copy
        var nop = TestObject.Create<AddressService>();
        var addresses = new Mock<IAddressService>();
        addresses.Setup(mock => mock.CloneAddress(It.IsAny<Address>())).Returns((Address address) => nop.CloneAddress(address));
        addresses.Setup(mock => mock.FindAddress(It.IsAny<List<Address>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<string>()))
            .Returns(new InvocationFunc(call => (Address)typeof(AddressService).GetMethod(nameof(AddressService.FindAddress))!.Invoke(nop, [.. call.Arguments])!));
        addresses.Setup(mock => mock.InsertAddressAsync(It.IsAny<Address>()))
            .Callback((Address address) => { _inserted++; address.Id = 100 + _inserted; }).Returns(Task.CompletedTask);

        return new BranchDeliveryService(_settings, addresses.Object, branches.Object, _customers.Object, _providers);
    }

    private Task<BranchDelivery> SetAsync(int storeId = 5) => Service().SetDeliveryAddressAsync(_customer, storeId);

    [Test]
    public async Task The_customer_gets_their_own_copy_and_it_becomes_the_shipping_address()
    {
        var delivery = await SetAsync();

        delivery.BranchName.Should().Be("Northside");
        delivery.Address.Should().BeEquivalentTo(new
        {
            Id = 101, FirstName = "Ann", LastName = "Lee", Email = "ann@example.test", Company = "Northside",
            Address1 = "10 Northside Road", City = "Sydney", ZipPostalCode = "2000", PhoneNumber = "02"
        });
        _own.Should().Contain(delivery.Address);
        _customer.ShippingAddressId.Should().Be(101);
        _customers.Verify(mock => mock.UpdateCustomerAsync(_customer), Times.Once);
        _branchAddress!.FirstName.Should().BeNull("the branch keeps its own address");
    }

    [Test]
    public async Task Asked_again_it_uses_the_same_copy_and_saves_nothing()
    {
        await SetAsync();
        var again = await SetAsync();

        again.Address.Id.Should().Be(101);
        _inserted.Should().Be(1);
        _customers.Verify(mock => mock.UpdateCustomerAsync(_customer), Times.Once);
    }

    [Test]
    public async Task Another_address_chosen_since_is_replaced_by_the_branchs()
    {
        await SetAsync();
        _customer.ShippingAddressId = 40;

        await SetAsync();

        _customer.ShippingAddressId.Should().Be(101);
        _inserted.Should().Be(1);
    }

    [Test]
    public async Task A_copy_the_customer_edited_is_not_used()
    {
        (await SetAsync()).Address.Address1 = "1 Home St";

        var delivery = await SetAsync();

        delivery.Address.Id.Should().Be(102);
        delivery.Address.Address1.Should().Be("10 Northside Road");
    }

    [Test]
    public async Task A_branch_that_moved_gets_a_new_copy()
    {
        await SetAsync();
        _branchAddress!.Address1 = "12 Northside Road";

        (await SetAsync()).Address.Should().BeEquivalentTo(new { Id = 102, Address1 = "12 Northside Road" });
    }

    [Test]
    public async Task A_customer_without_an_email_keeps_the_branchs()
    {
        _customer.Email = null;

        (await SetAsync()).Address.Email.Should().Be("branch@example.test");
    }

    [Test]
    public async Task The_company_is_left_empty_when_the_store_does_not_ask_for_it()
    {
        _settings.CompanyEnabled = false;

        (await SetAsync()).Address.Company.Should().BeNull();
    }

    private static readonly string[] NothingToDeliverTo = ["no provider", "other store", "no branch", "branch of another store", "no address"];

    [TestCaseSource(nameof(NothingToDeliverTo))]
    public async Task Without_a_branch_to_deliver_to_nothing_changes(string reason)
    {
        var storeId = reason == "other store" ? 1 : 5;
        if (reason == "no provider")
            _providers.Clear();
        if (reason == "no branch")
            _branch = null;
        if (reason == "branch of another store")
            _branch!.StoreId = 4;
        if (reason == "no address")
            _branchAddress = null;

        (await SetAsync(storeId)).Should().BeNull();
        (await Service().HasBranchAddressAsync(_customer, storeId)).Should().BeFalse();
        (await Service().IsLimitedAsync(storeId)).Should().Be(reason is not ("no provider" or "other store"));

        _customer.ShippingAddressId.Should().Be(40);
        _inserted.Should().Be(0);
        _customers.Verify(mock => mock.UpdateCustomerAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Test]
    public async Task Asking_whether_there_is_a_branch_saves_nothing()
    {
        (await Service().HasBranchAddressAsync(_customer, 5)).Should().BeTrue();

        _inserted.Should().Be(0);
        _customer.ShippingAddressId.Should().Be(40);
    }
}
