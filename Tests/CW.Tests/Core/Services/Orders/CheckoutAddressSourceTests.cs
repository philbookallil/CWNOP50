using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Data;
using Nop.Plugin.CW.Core.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Data.Migrations;
using Nop.Services.Customers;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// Where an address offered at the packname checkout comes from: a branch address first, then, with home delivery on,
/// one of the packname's own addresses, then one of its customer's. The answer is what a placed order records on its
/// destination row, and "not None" is exactly what the checkout accepts.
/// </summary>
[TestFixture]
public class CheckoutAddressSourceTests
{
    #region Utilities

    private const int BranchId = 4;
    private const int PackNameId = 7;
    private const int CustomerId = 9;

    private const int BranchAddressId = 100;
    private const int PackNameAddressId = 200;
    private const int CustomerAddressId = 300;
    private const int OtherAddressId = 999;

    private ShoppingCartOverrideService _service = null!;
    private PackName _packName = null!;

    [SetUp]
    public void SetUp()
    {
        _packName = new PackName { Id = PackNameId, CustomerId = CustomerId };

        var branches = new Mock<IBranchService>();
        branches.Setup(service => service.GetBranchAddressAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync((Address)null!);
        branches.Setup(service => service.GetBranchAddressAsync(BranchId, BranchAddressId)).ReturnsAsync(new Address { Id = BranchAddressId });

        var packNames = new Mock<IPackNameService>();
        packNames.Setup(service => service.GetPackNameAddressAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync((Address)null!);
        packNames.Setup(service => service.GetPackNameAddressAsync(PackNameId, PackNameAddressId)).ReturnsAsync(new Address { Id = PackNameAddressId });
        packNames.Setup(service => service.GetPackNameByIdAsync(PackNameId)).ReturnsAsync(() => _packName);

        var customers = new Mock<ICustomerService>();
        customers.Setup(service => service.GetCustomerAddressAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync((Address)null!);
        customers.Setup(service => service.GetCustomerAddressAsync(CustomerId, CustomerAddressId)).ReturnsAsync(new Address { Id = CustomerAddressId });

        _service = TestObject.Create<ShoppingCartOverrideService>();
        TestObject.Set(_service, "_branchService", branches.Object);
        TestObject.Set(_service, "_packNameService", packNames.Object);
        TestObject.Set(_service, "_customerService", customers.Object);
    }

    private static MultiStoreSettings Settings(bool homeDelivery) => new() { AllowHomeDelivery = homeDelivery };

    private Task<DeliveryAddressSource> SourceAsync(int addressId, bool homeDelivery) =>
        _service.GetCheckoutAddressSourceAsync(BranchId, PackNameId, addressId, Settings(homeDelivery));

    private Task<bool> ValidAsync(int addressId, bool homeDelivery) =>
        _service.IsAddressValidForCheckoutAsync(BranchId, PackNameId, addressId, null!, 1, Settings(homeDelivery));

    #endregion

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_branch_address_is_a_branch_address_whatever_home_delivery_says(bool homeDelivery)
    {
        (await SourceAsync(BranchAddressId, homeDelivery)).Should().Be(DeliveryAddressSource.Branch);
    }

    [Test]
    public async Task With_home_delivery_on_a_packname_address_is_the_packnames()
    {
        (await SourceAsync(PackNameAddressId, true)).Should().Be(DeliveryAddressSource.PackName);
    }

    [Test]
    public async Task With_home_delivery_on_an_address_of_the_packnames_account_is_the_accounts()
    {
        (await SourceAsync(CustomerAddressId, true)).Should().Be(DeliveryAddressSource.PackNameCustomer);
    }

    [TestCase(PackNameAddressId)]
    [TestCase(CustomerAddressId)]
    public async Task With_home_delivery_off_only_branch_addresses_are_offered(int addressId)
    {
        (await SourceAsync(addressId, false)).Should().Be(DeliveryAddressSource.None);
    }

    [Test]
    public async Task A_packname_without_an_account_has_no_account_addresses()
    {
        _packName.CustomerId = null;

        (await SourceAsync(CustomerAddressId, true)).Should().Be(DeliveryAddressSource.None);
    }

    [Test]
    public async Task An_address_of_none_of_them_is_not_offered()
    {
        (await SourceAsync(OtherAddressId, true)).Should().Be(DeliveryAddressSource.None);
    }

    [TestCase(BranchAddressId, true, true)]
    [TestCase(BranchAddressId, false, true)]
    [TestCase(PackNameAddressId, true, true)]
    [TestCase(PackNameAddressId, false, false)]
    [TestCase(CustomerAddressId, true, true)]
    [TestCase(CustomerAddressId, false, false)]
    [TestCase(OtherAddressId, true, false)]
    public async Task The_checkout_accepts_exactly_the_addresses_with_a_source(int addressId, bool homeDelivery, bool accepted)
    {
        (await ValidAsync(addressId, homeDelivery)).Should().Be(accepted);
        ((await SourceAsync(addressId, homeDelivery)) != DeliveryAddressSource.None).Should().Be(accepted);
    }

    [Test]
    public async Task Settings_are_required()
    {
        var act = () => _service.GetCheckoutAddressSourceAsync(BranchId, PackNameId, BranchAddressId, null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Test]
    public void The_stored_values_keep_their_numbers()
    {
        ((int)DeliveryAddressSource.None).Should().Be(0);
        ((int)DeliveryAddressSource.Branch).Should().Be(1);
        ((int)DeliveryAddressSource.PackName).Should().Be(2);
        ((int)DeliveryAddressSource.PackNameCustomer).Should().Be(3);
    }

    [Test]
    public void The_columns_are_added_by_an_update_migration()
    {
        var attribute = typeof(PackNameOrderDeliveryDetailsMigration)
            .GetCustomAttributes(typeof(NopMigrationAttribute), false)
            .Cast<NopMigrationAttribute>()
            .Single();

        attribute.TargetMigrationProcess.Should().Be(MigrationProcessType.Update);
        MigrationVersions.PackNameOrderDeliveryDetails.Should().Be("2026/12/01 12:00:00");
    }

    [Test]
    public void A_destination_row_reads_its_source_through_the_enum()
    {
        var row = new OrderShipping { DeliveryAddressSource = DeliveryAddressSource.PackNameCustomer };

        row.DeliveryAddressSourceId.Should().Be(3);
    }
}
