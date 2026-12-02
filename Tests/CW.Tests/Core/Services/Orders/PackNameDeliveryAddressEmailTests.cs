using System.Collections;
using System.Reflection;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Shipping;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Orders.Views;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Services.Directory;
using Nop.Services.Payments;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The delivery address of a packname order needs an e-mail. An address that has none of its own (a branch address
/// the Odoo branch sync creates from a contact with no e-mail, one typed in by hand) goes on the order with the ordering
/// customer's; the address itself is never changed. Only when the customer has no valid e-mail either is the order
/// refused.
/// </summary>
/// <remarks>
/// The service is built without its constructor and prepares the destinations for real, from packnames whose chosen
/// address is the same branch address.
/// </remarks>
[TestFixture]
public class PackNameDeliveryAddressEmailTests
{
    private const int StoreId = 1;
    private const int AnnId = 71;
    private const int BobId = 72;
    private const int BranchId = 25;
    private const int AddressId = 5123;
    private const string CustomerEmail = "manager@example.test";

    private Customer _customer = null!;
    private Address _address = null!;
    private Mock<IRepository<Address>> _addressRepository = null!;
    private OrderProcessingOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _customer = new Customer { Id = 5, Email = CustomerEmail };
        _address = new Address { Id = AddressId, Company = "Junior Campus", Address1 = "1 Main St", City = "Sydney", Email = null };

        var assignments = new PackNameShippingAssignments();
        var shoppingCartService = new Mock<IShoppingCartOverrideService>();
        var packNameService = new Mock<IPackNameService>();

        foreach (var (packNameId, name) in new[] { (AnnId, "Odoo Test A"), (BobId, "Odoo Test B") })
        {
            assignments.SetAddressId(packNameId, AddressId);
            assignments.SetSelectedOption(packNameId, new ShippingOption { Name = "Courier", ShippingRateComputationMethodSystemName = "CW.Freight" });
            shoppingCartService.Setup(service => service.GetCheckoutAddressSourceAsync(BranchId, packNameId, AddressId, It.IsAny<MultiStoreSettings>()))
                .ReturnsAsync(DeliveryAddressSource.Branch);
            packNameService.Setup(service => service.GetPackNameByIdAsync(packNameId)).ReturnsAsync(new PackName { Id = packNameId, Name = name });
        }

        var assignmentService = new Mock<IPackNameShippingAssignmentService>();
        assignmentService.Setup(service => service.LoadAsync(_customer, StoreId)).ReturnsAsync(assignments);

        // Each read returns a fresh copy, as the database does
        _addressRepository = new Mock<IRepository<Address>>();
        _addressRepository.Setup(repository => repository.Table).Returns(() => new List<Address> { Copy(_address) }.AsQueryable());

        _service = TestObject.Create<OrderProcessingOverrideService>();
        SetEverywhere("_shippingAssignmentService", assignmentService.Object);
        SetEverywhere("_addressRepository", _addressRepository.Object);
        SetEverywhere("_shoppingCartService", shoppingCartService.Object);
        SetEverywhere("_packNameService", packNameService.Object);
        SetEverywhere("_countryService", new Mock<ICountryService>().Object);
    }

    private static Address Copy(Address address) => new()
    {
        Id = address.Id,
        Company = address.Company,
        Address1 = address.Address1,
        City = address.City,
        Email = address.Email
    };

    /// <summary>
    /// Set a field on the service and on nop's service beneath it: CW declares some again under its own type
    /// </summary>
    private void SetEverywhere(string name, object value)
    {
        var found = false;

        for (var type = _service.GetType(); type != null; type = type.BaseType)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field == null)
                continue;

            field.SetValue(_service, value);
            found = true;
        }

        if (!found)
            throw new MissingFieldException(name);
    }

    /// <summary>
    /// Prepares the destinations of an order for the given packnames and returns the delivery address each takes
    /// </summary>
    private async Task<IList<Address>> PrepareAsync(params int[] packNameIds)
    {
        var serviceType = typeof(OrderProcessingOverrideService);
        var containerType = serviceType.GetNestedType("PlacePackNameOrderContainer", BindingFlags.NonPublic)!;
        var details = Activator.CreateInstance(containerType, nonPublic: true)!;

        containerType.GetProperty("Customer")!.SetValue(details, _customer);
        containerType.GetProperty("PackNamesCart")!.SetValue(details, packNameIds
            .Select(packNameId => new PackNameShoppingCartItem { Id = packNameId + 100, PackNameId = packNameId, BranchId = BranchId, StoreId = StoreId, StoreName = "Store" })
            .ToList<PackNameShoppingCartItem>());

        var prepare = serviceType.GetMethod("PreparePackNamesShippingInfoAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        try
        {
            await (Task)prepare.Invoke(_service, [details, new ProcessPaymentRequest { StoreId = StoreId }, new MultiStoreSettings()])!;
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            throw ex.InnerException;
        }

        var shippingDataType = serviceType.GetNestedType("ShippingDataContainer", BindingFlags.NonPublic)!;
        var shippingAddress = shippingDataType.GetProperty("ShippingAddress")!;

        return ((IEnumerable)containerType.GetProperty("ShippingData")!.GetValue(details)!)
            .Cast<object>()
            .Select(shippingData => (Address)shippingAddress.GetValue(shippingData)!)
            .ToList();
    }

    [Test]
    public async Task An_address_without_an_email_goes_with_the_ordering_customers()
    {
        (await PrepareAsync(AnnId)).Should().ContainSingle().Which.Email.Should().Be(CustomerEmail);

        _addressRepository.Verify(repository => repository.UpdateAsync(It.IsAny<Address>(), It.IsAny<bool>()), Times.Never,
            "the branch address itself is never changed, only what the order takes from it");
        _addressRepository.Verify(repository => repository.UpdateAsync(It.IsAny<IList<Address>>(), It.IsAny<bool>()), Times.Never);
    }

    [Test]
    public async Task Packnames_sharing_an_address_without_an_email_still_share_one_copy()
    {
        var addresses = await PrepareAsync(AnnId, BobId);

        addresses.Should().HaveCount(2);
        addresses[0].Should().BeSameAs(addresses[1], "the order inserts one copy per address, so its destinations stay one");
        addresses[0].Id.Should().Be(AddressId);
        addresses[0].Email.Should().Be(CustomerEmail);
    }

    [Test]
    public async Task An_address_with_an_invalid_email_goes_with_the_ordering_customers()
    {
        _address.Email = "not an e-mail";

        (await PrepareAsync(AnnId)).Should().ContainSingle().Which.Email.Should().Be(CustomerEmail);
    }

    [Test]
    public async Task An_address_with_its_own_email_keeps_it()
    {
        _address.Email = "campus@example.test";

        (await PrepareAsync(AnnId)).Should().ContainSingle().Which.Email.Should().Be("campus@example.test");
    }

    [Test]
    public async Task An_order_is_refused_when_neither_the_address_nor_the_customer_has_an_email()
    {
        _customer.Email = null;

        var prepare = async () => await PrepareAsync(AnnId);

        await prepare.Should().ThrowAsync<NopException>().WithMessage("Email is not valid for Odoo Test A");
    }
}
