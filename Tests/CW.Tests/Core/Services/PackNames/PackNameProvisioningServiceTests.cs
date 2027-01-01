using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;
using NUnit.Framework;

namespace CW.Tests.Core.Services.PackNames;

/// <summary>
/// What a store gets automatically: a default list for a new branch when it uses branches as packname lists, a packname
/// for a customer linked to a branch when it uses staff as packnames — and nothing when the setting, the feature or the
/// branch says otherwise. A customer and their packname are kept in the same branch: the packname follows a customer who
/// changes branch, and the customer follows a packname moved to another branch's list.
/// </summary>
[TestFixture]
public class PackNameProvisioningServiceTests
{
    private readonly Branch _branch = new() { Id = 5, StoreId = 1, Name = "Harbour", BranchCode = "HBR" };
    private readonly Customer _customer = new() { Id = 1048, FirstName = "Ann", LastName = "Lee", Active = true };

    private Mock<IBranchService> _branches;
    private Mock<IPackNameService> _packNames;
    private Mock<IMultiStoreService> _multiStore;
    private Mock<ICWFeatureService> _features;
    private MultiStoreSettings _settings;
    private List<PackNameList> _listsOfBranch;
    private Mock<ICustomerOverrideService> _customers;
    private Mock<ICustomerActivityService> _activity;
    private Mock<ILogger> _logger;
    private Mock<IShoppingCartOverrideService> _cart;
    private Mock<IGenericAttributeService> _attributes;
    private Mock<IAddressService> _addresses;
    private AddressSettings _addressSettings;

    //another branch of the same store, and a branch of another store, each with one list
    private readonly Branch _otherBranch = new() { Id = 6, StoreId = 1, Name = "Quay", BranchCode = "QAY" };
    private readonly PackNameList _otherBranchList = new() { Id = 30, BranchId = 6, StoreId = 1, Active = true, IsDefault = true, Name = "Quay" };
    private readonly PackNameList _otherStoreList = new() { Id = 31, BranchId = 9, StoreId = 2, Active = true, IsDefault = true, Name = "Elsewhere" };

    private PackNameProvisioningService Build()
    {
        var settingService = new Mock<ISettingService>();
        settingService.Setup(service => service.LoadSettingAsync<MultiStoreSettings>(1)).ReturnsAsync(_settings);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key switch
        {
            "Plugins.CW.Core.PackNames.PackName.Field.Name.Exists" => "The name {0} already exists for the branch {1}",
            "Plugins.CW.Core.ActivityLog.EditPackName" => "edited {0}",
            "Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNeedsBranch" => "The customer's packname {0} is in a branch, so the customer needs a branch too.",
            "Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameOtherStore" => "The customer's packname {0} belongs to another store, so it cannot follow the customer to branch {1}.",
            "Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNotCreated" => "{0} is in {1}",
            _ => key
        });

        return new PackNameProvisioningService(_branches.Object, _packNames.Object, _multiStore.Object,
            settingService.Object, _features.Object, _customers.Object, _activity.Object, localization.Object, _logger.Object, _cart.Object, _attributes.Object, _addresses.Object, _addressSettings);
    }

    [SetUp]
    public void SetUp()
    {
        _settings = new MultiStoreSettings { UseBranchesAsPackNameList = true, UseStaffAsPackName = true, PackNameListNameFrom = (int)PackNameListNameFrom.BranchCode };
        _listsOfBranch = new List<PackNameList>();

        _cart = new Mock<IShoppingCartOverrideService>();
        _attributes = new Mock<IGenericAttributeService>();
        _addresses = new Mock<IAddressService>();
        _addressSettings = new AddressSettings { CompanyEnabled = true };
        _addresses.Setup(service => service.CloneAddress(It.IsAny<Address>())).Returns((Address address) => new Address
        {
            FirstName = address.FirstName, LastName = address.LastName, Email = address.Email, Company = address.Company,
            Address1 = address.Address1, City = address.City, CountryId = address.CountryId
        });
        _addresses.Setup(service => service.InsertAddressAsync(It.IsAny<Address>()))
            .Callback<Address>(address => address.Id = 900).Returns(Task.CompletedTask);
        _branches = new Mock<IBranchService>();
        _branches.Setup(service => service.GetBranchByIdAsync(_branch.Id)).ReturnsAsync(_branch);

        _packNames = new Mock<IPackNameService>();
        _packNames.Setup(service => service.GetPackNameListsByBranchIdAsync(_branch.Id)).ReturnsAsync(() => _listsOfBranch);
        _packNames.Setup(service => service.GetPackNameByCustomerIdAsync(_customer.Id)).ReturnsAsync((PackName)null);
        _packNames.Setup(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()))
            .Callback<PackNameList>(list => { list.Id = 70; _listsOfBranch.Add(list); })
            .Returns(Task.CompletedTask);

        _multiStore = new Mock<IMultiStoreService>();

        _features = new Mock<ICWFeatureService>();
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 1)).ReturnsAsync(true);

        _packNames.Setup(service => service.GetPackNameListByIdAsync(_otherBranchList.Id)).ReturnsAsync(_otherBranchList);
        _packNames.Setup(service => service.GetPackNameListByIdAsync(_otherStoreList.Id)).ReturnsAsync(_otherStoreList);
        _packNames.Setup(service => service.GetPackNameListByIdAsync(It.Is<int>(id => id == 70 || id == 71)))
            .ReturnsAsync((int id) => _listsOfBranch.FirstOrDefault(list => list.Id == id));

        _customers = new Mock<ICustomerOverrideService>();
        _customers.Setup(service => service.GetAddressesByCustomerIdAsync(It.IsAny<int>())).ReturnsAsync(new List<Address>());
        _activity = new Mock<ICustomerActivityService>();
        _logger = new Mock<ILogger>();
    }

    private PackName CustomerPackNameIn(PackNameList list)
    {
        var packName = new PackName { Id = 400, Name = "Ann Lee", PackNameListId = list.Id, CustomerId = _customer.Id };
        _packNames.Setup(service => service.GetPackNameByCustomerIdAsync(_customer.Id)).ReturnsAsync(packName);

        return packName;
    }

    private PackNameList DefaultListOfBranch()
    {
        var list = new PackNameList { Id = 71, BranchId = _branch.Id, StoreId = 1, Active = true, IsDefault = true, Name = "Harbour" };
        _listsOfBranch.Add(list);

        return list;
    }

    #region The packname follows the customer

    [Test]
    public async Task A_customer_moving_branch_takes_their_packname_into_the_new_branchs_default_list()
    {
        DefaultListOfBranch();
        var packName = CustomerPackNameIn(_otherBranchList);

        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        packName.PackNameListId.Should().Be(71);
        _packNames.Verify(service => service.UpdatePackNameAsync(packName), Times.Once);
        _activity.Verify(service => service.InsertActivityAsync("EditPackName", It.IsAny<string>(), packName), Times.Once);
    }

    [Test]
    public async Task A_branch_without_an_active_list_gets_its_default_list_for_the_packname()
    {
        var packName = CustomerPackNameIn(_otherBranchList);

        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameListAsync(It.Is<PackNameList>(list => list.BranchId == _branch.Id && list.Active)), Times.Once);
        packName.PackNameListId.Should().Be(70);
    }

    [Test]
    public async Task A_packname_already_in_the_customers_branch_stays_where_it_is()
    {
        var list = DefaultListOfBranch();
        CustomerPackNameIn(list);

        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_packname_in_a_store_wide_list_stays_where_it_is()
    {
        DefaultListOfBranch();
        var storeWide = new PackNameList { Id = 32, BranchId = null, StoreId = 1, Active = true, Name = "Everyone" };
        _packNames.Setup(service => service.GetPackNameListByIdAsync(storeWide.Id)).ReturnsAsync(storeWide);
        var packName = CustomerPackNameIn(storeWide);

        (await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id)).Should().BeNull();
        (await Build().CheckCustomerBranchChangeAsync(_customer, 0)).Should().BeNull();
        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        packName.PackNameListId.Should().Be(storeWide.Id);
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_packname_in_another_store_is_not_moved_and_the_change_is_refused()
    {
        DefaultListOfBranch();
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 2)).ReturnsAsync(true);
        var packName = CustomerPackNameIn(_otherStoreList);

        var error = await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id);
        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        error.Should().Be("The customer's packname Ann Lee belongs to another store, so it cannot follow the customer to branch Harbour.");
        packName.PackNameListId.Should().Be(_otherStoreList.Id);
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_customer_with_a_packname_in_a_branch_cannot_have_their_branch_cleared()
    {
        CustomerPackNameIn(_otherBranchList);

        var error = await Build().CheckCustomerBranchChangeAsync(_customer, 0);

        error.Should().Be("The customer's packname Ann Lee is in a branch, so the customer needs a branch too.");
    }

    [Test]
    public async Task With_the_feature_off_nothing_is_checked_and_nothing_moves()
    {
        var list = DefaultListOfBranch();
        var packName = CustomerPackNameIn(_otherBranchList);
        _packNames.Setup(service => service.PackNameNameExistsAsync(list.Id, "Ann Lee", 400)).ReturnsAsync(true);
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 1)).ReturnsAsync(false);

        (await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id)).Should().BeNull();
        (await Build().CheckCustomerBranchChangeAsync(_customer, 0)).Should().BeNull();
        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        packName.PackNameListId.Should().Be(_otherBranchList.Id);
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_customer_without_a_packname_gets_one_in_the_new_branch()
    {
        DefaultListOfBranch();

        await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName => packName.PackNameListId == 71)), Times.Once);
    }

    [Test]
    public async Task The_move_is_refused_when_the_branchs_default_list_has_a_packname_of_the_same_name()
    {
        var list = DefaultListOfBranch();
        CustomerPackNameIn(_otherBranchList);
        _packNames.Setup(service => service.PackNameNameExistsAsync(list.Id, "Ann Lee", 400)).ReturnsAsync(true);

        var error = await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id);

        error.Should().Be("The name Ann Lee already exists for the branch Harbour");
    }

    [Test]
    public async Task The_move_is_allowed_when_the_name_is_free_or_the_branch_has_no_active_list()
    {
        CustomerPackNameIn(_otherBranchList);

        (await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id)).Should().BeNull();

        DefaultListOfBranch();

        (await Build().CheckCustomerBranchChangeAsync(_customer, _branch.Id)).Should().BeNull();
    }

    #endregion

    #region The customer follows the packname

    [Test]
    public async Task A_packname_moved_to_another_branch_takes_its_customer_there()
    {
        var customerBranch = new CustomerBranch { Id = _customer.Id, BranchId = _branch.Id };
        _customers.Setup(service => service.GetCustomerBranchByIdAsync(_customer.Id)).ReturnsAsync(customerBranch);

        await Build().SetCustomerBranchFromPackNameAsync(new PackName { Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = _customer.Id });

        customerBranch.BranchId.Should().Be(_otherBranch.Id);
        _customers.Verify(service => service.UpdateCustomerBranchAsync(customerBranch), Times.Once);
    }

    [Test]
    public async Task A_customer_with_no_branch_row_gets_one()
    {
        _customers.Setup(service => service.GetCustomerBranchByIdAsync(_customer.Id)).ReturnsAsync((CustomerBranch)null);

        await Build().SetCustomerBranchFromPackNameAsync(new PackName { Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = _customer.Id });

        _customers.Verify(service => service.InsertCustomerBranchAsync(It.Is<CustomerBranch>(row => row.Id == _customer.Id && row.BranchId == _otherBranch.Id)), Times.Once);
    }

    [Test]
    public async Task Nothing_changes_for_a_packname_without_a_customer_or_a_customer_already_in_the_branch()
    {
        _customers.Setup(service => service.GetCustomerBranchByIdAsync(_customer.Id))
            .ReturnsAsync(new CustomerBranch { Id = _customer.Id, BranchId = _otherBranch.Id });

        await Build().SetCustomerBranchFromPackNameAsync(new PackName { Id = 401, PackNameListId = _otherBranchList.Id });
        await Build().SetCustomerBranchFromPackNameAsync(new PackName { Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = _customer.Id });

        _customers.Verify(service => service.UpdateCustomerBranchAsync(It.IsAny<CustomerBranch>()), Times.Never);
        _customers.Verify(service => service.InsertCustomerBranchAsync(It.IsAny<CustomerBranch>()), Times.Never);
    }

    [Test]
    public async Task A_list_moved_to_another_branch_takes_its_packnames_customers_there()
    {
        var moved = new PackNameList { Id = 30, BranchId = _otherBranch.Id, StoreId = 1, Active = true };
        var customerBranch = new CustomerBranch { Id = _customer.Id, BranchId = _branch.Id };
        _customers.Setup(service => service.GetCustomerBranchByIdAsync(_customer.Id)).ReturnsAsync(customerBranch);
        _packNames.Setup(service => service.GetPackNamesByListIdAsync(moved.Id)).ReturnsAsync(new List<PackName>
        {
            new() { Id = 400, PackNameListId = moved.Id, CustomerId = _customer.Id },
            new() { Id = 401, PackNameListId = moved.Id }
        });

        await Build().SetCustomerBranchesFromPackNameListAsync(moved);

        customerBranch.BranchId.Should().Be(_otherBranch.Id);
        _customers.Verify(service => service.UpdateCustomerBranchAsync(customerBranch), Times.Once);
    }

    [Test]
    public async Task A_store_wide_list_leaves_its_customers_where_they_are()
    {
        await Build().SetCustomerBranchesFromPackNameListAsync(new PackNameList { Id = 32, BranchId = null, StoreId = 1 });

        _packNames.Verify(service => service.GetPackNamesByListIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_deleted_packname_does_not_move_its_customer()
    {
        await Build().SetCustomerBranchFromPackNameAsync(new PackName { Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = _customer.Id, Deleted = true });

        _customers.Verify(service => service.GetCustomerBranchByIdAsync(It.IsAny<int>()), Times.Never);
    }

    #endregion

    [Test]
    public async Task A_new_branch_gets_its_default_list_named_from_the_branch_code()
    {
        await Build().ProvisionNewBranchAsync(_branch);

        _packNames.Verify(service => service.InsertPackNameListAsync(It.Is<PackNameList>(list =>
            list.BranchId == 5 && list.StoreId == 1 && list.IsDefault && list.Active && list.Name == "HBR")), Times.Once);
    }

    [Test]
    public async Task The_list_takes_the_branch_name_when_the_store_says_so()
    {
        _settings.PackNameListNameFrom = (int)PackNameListNameFrom.Name;

        await Build().ProvisionNewBranchAsync(_branch);

        _packNames.Verify(service => service.InsertPackNameListAsync(It.Is<PackNameList>(list => list.Name == "Harbour")), Times.Once);
    }

    [Test]
    public async Task With_the_list_setting_off_a_new_branch_gets_nothing()
    {
        _settings.UseBranchesAsPackNameList = false;

        await Build().ProvisionNewBranchAsync(_branch);

        _packNames.Verify(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()), Times.Never);
    }

    [Test]
    public async Task A_branch_that_already_has_a_list_gets_no_second_one()
    {
        var existing = new PackNameList { Id = 7, BranchId = 5, IsDefault = false, Active = true };
        _listsOfBranch.Add(existing);

        var list = await Build().EnsureDefaultPackNameListAsync(_branch, PackNameListNameFrom.BranchCode);

        list.Should().BeSameAs(existing);
        _packNames.Verify(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()), Times.Never);
    }

    [Test]
    public async Task A_branch_whose_lists_are_all_switched_off_gets_a_new_active_one()
    {
        _listsOfBranch.Add(new PackNameList { Id = 7, BranchId = 5, IsDefault = true, Active = false });

        var list = await Build().EnsureDefaultPackNameListAsync(_branch, PackNameListNameFrom.BranchCode);

        list.Id.Should().NotBe(7);
        //the switched-off list stays the branch's one default
        _packNames.Verify(service => service.InsertPackNameListAsync(It.Is<PackNameList>(created => created.BranchId == 5 && created.Active && !created.IsDefault)), Times.Once);
    }

    [Test]
    public async Task A_linked_customer_gets_a_packname_in_the_default_list()
    {
        _listsOfBranch.Add(new PackNameList { Id = 6, BranchId = 5, IsDefault = false, Active = true });
        _listsOfBranch.Add(new PackNameList { Id = 7, BranchId = 5, IsDefault = true, Active = true });

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName =>
            packName.PackNameListId == 7 && packName.CustomerId == 1048 && packName.Name == "Ann Lee"
            && packName.PrintName == "Ann" && packName.Gender == "I" && packName.Active && !packName.Group
            && packName.Colour.StartsWith("#") && packName.Colour.Length == 7)), Times.Once);
    }

    [Test]
    public async Task A_linked_customer_on_a_branch_without_a_list_gets_the_list_too()
    {
        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameListAsync(It.Is<PackNameList>(list => list.BranchId == 5 && list.IsDefault)), Times.Once);
        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName => packName.PackNameListId == 70)), Times.Once);
    }

    [Test]
    public async Task A_customer_who_already_has_a_packname_gets_no_second_one()
    {
        _packNames.Setup(service => service.GetPackNameByCustomerIdAsync(_customer.Id)).ReturnsAsync(new PackName { Id = 28 });

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
        _packNames.Verify(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()), Times.Never);
    }

    [Test]
    public async Task With_the_staff_setting_off_a_linked_customer_gets_nothing()
    {
        _settings.UseStaffAsPackName = false;

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
        _packNames.Verify(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()), Times.Never);
    }

    [Test]
    public async Task With_the_packname_feature_off_nothing_is_created()
    {
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 1)).ReturnsAsync(false);

        await Build().ProvisionNewBranchAsync(_branch);
        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
        _packNames.Verify(service => service.InsertPackNameListAsync(It.IsAny<PackNameList>()), Times.Never);
    }

    [Test]
    public async Task A_deleted_branch_provisions_nothing()
    {
        _branches.Setup(service => service.GetBranchByIdAsync(_branch.Id)).ReturnsAsync(new Branch { Id = 5, StoreId = 1, Deleted = true });

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_customer_without_a_name_gets_a_packname_named_after_the_e_mail()
    {
        var unnamed = new Customer { Id = 1050, Email = "p8.staff1@cw.test" };

        await Build().ProvisionCustomerBranchAsync(unnamed, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName =>
            packName.CustomerId == 1050 && packName.Name == "p8.staff1@cw.test")), Times.Once);
    }

    [Test]
    public async Task The_generator_creates_one_packname_per_customer_without_one_and_counts_them()
    {
        var list = new PackNameList { Id = 7, BranchId = 5 };
        _multiStore.Setup(service => service.GetCustomersWithoutPackNameByBranchAsync(5))
            .ReturnsAsync(new List<Customer> { _customer, new() { Id = 1049, FirstName = "Bo", LastName = "Ray", Gender = "M" } });

        var created = await Build().CreatePackNamesForCustomersWithoutOneAsync(list);

        created.Should().Be(2);
        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName => packName.CustomerId == 1049 && packName.Gender == "M" && packName.PackNameListId == 7)), Times.Once);
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Exactly(2));
    }

    [Test]
    public async Task A_linked_customer_whose_name_the_list_has_gets_no_packname_and_the_reason()
    {
        DefaultListOfBranch();
        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);

        var reason = await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        reason.Should().Be("Ann Lee is in Harbour");
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_customer_moving_to_a_branch_whose_list_has_the_name_gets_the_reason()
    {
        DefaultListOfBranch();
        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);

        var reason = await Build().ApplyCustomerBranchAsync(_customer, _branch.Id);

        reason.Should().Be("Ann Lee is in Harbour");
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task The_generator_skips_a_customer_whose_name_the_list_has_and_does_not_count_them()
    {
        var list = new PackNameList { Id = 7, BranchId = 5, Name = "Harbour" };
        _multiStore.Setup(service => service.GetCustomersWithoutPackNameByBranchAsync(5))
            .ReturnsAsync(new List<Customer> { _customer, new() { Id = 1049, FirstName = "Bo", LastName = "Ray" } });
        _packNames.Setup(service => service.PackNameNameExistsAsync(7, "Ann Lee", 0)).ReturnsAsync(true);

        var created = await Build().CreatePackNamesForCustomersWithoutOneAsync(list);

        created.Should().Be(1);
        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName => packName.CustomerId == 1049)), Times.Once);
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Once);
        _logger.Verify(logger => logger.WarningAsync(It.Is<string>(message => message.Contains("1048")), null, null), Times.Once);
    }

    #region The customer's own data on the packname

    [Test]
    public async Task What_was_already_in_the_customers_cart_goes_to_their_packname()
    {
        _customers.Setup(service => service.GetCustomerByIdAsync(_customer.Id)).ReturnsAsync(_customer);

        await Build().AssignWaitingCartItemsAsync(new PackName { Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = _customer.Id });

        _cart.Verify(service => service.AssignUnmappedCartItemsAsync(_customer, 400, 1), Times.Once);
    }

    [TestCase(false, true, true)]
    [TestCase(true, false, true)]
    [TestCase(true, true, false)]
    public async Task A_cart_is_left_alone_without_a_customer_for_a_deleted_packname_or_with_packnames_off(bool hasCustomer, bool alive, bool featureOn)
    {
        _customers.Setup(service => service.GetCustomerByIdAsync(_customer.Id)).ReturnsAsync(_customer);
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 1)).ReturnsAsync(featureOn);

        await Build().AssignWaitingCartItemsAsync(new PackName
        {
            Id = 400, PackNameListId = _otherBranchList.Id, CustomerId = hasCustomer ? _customer.Id : null, Deleted = !alive
        });

        _cart.Verify(service => service.AssignUnmappedCartItemsAsync(It.IsAny<Customer>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_customer_who_gets_no_packname_keeps_their_cart_as_it_is()
    {
        DefaultListOfBranch();
        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _cart.VerifyNoOtherCalls();
    }

    [TestCase("F", "F")]
    [TestCase("XX", "I")]
    [TestCase("", "I")]
    [TestCase(null, "I")]
    public async Task Text_a_packname_cannot_hold_never_stops_it_from_being_created(string gender, string expected)
    {
        DefaultListOfBranch();
        PackName created = null;
        _packNames.Setup(service => service.InsertPackNameAsync(It.IsAny<PackName>()))
            .Callback<PackName>(packName => created = packName).Returns(Task.CompletedTask);

        await Build().ProvisionCustomerBranchAsync(new Customer { Id = 1048, FirstName = new string('a', 300), LastName = "Lee", Gender = gender, Active = true }, _branch.Id);

        created.Name.Should().HaveLength(255);
        created.PrintName.Should().HaveLength(255);
        created.Gender.Should().Be(expected);
    }

    [Test]
    public async Task A_customer_whose_account_waits_gets_a_packname_switched_off_until_the_account_is_active()
    {
        DefaultListOfBranch();
        var waiting = new Customer { Id = 1051, FirstName = "Cy", LastName = "Hart", Active = false };
        PackName created = null;
        _packNames.Setup(service => service.InsertPackNameAsync(It.IsAny<PackName>()))
            .Callback<PackName>(packName => { packName.Id = 401; created = packName; }).Returns(Task.CompletedTask);

        await Build().ProvisionCustomerBranchAsync(waiting, _branch.Id);

        created.Active.Should().BeFalse();
        _attributes.Verify(service => service.SaveAttributeAsync(waiting, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, 401, 0), Times.Once);
    }

    [Test]
    public async Task An_active_customer_gets_a_packname_switched_on_and_nothing_waits()
    {
        DefaultListOfBranch();
        PackName created = null;
        _packNames.Setup(service => service.InsertPackNameAsync(It.IsAny<PackName>()))
            .Callback<PackName>(packName => created = packName).Returns(Task.CompletedTask);

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        created.Active.Should().BeTrue();
        _attributes.VerifyNoOtherCalls();
    }

    [Test]
    public async Task The_generator_gives_a_customer_whose_account_is_off_a_packname_switched_off()
    {
        var list = new PackNameList { Id = 7, BranchId = 5 };
        var waiting = new Customer { Id = 1051, FirstName = "Cy", LastName = "Hart", Active = false };
        _multiStore.Setup(service => service.GetCustomersWithoutPackNameByBranchAsync(5)).ReturnsAsync(new List<Customer> { waiting });
        _packNames.Setup(service => service.InsertPackNameAsync(It.IsAny<PackName>()))
            .Callback<PackName>(packName => packName.Id = 402).Returns(Task.CompletedTask);

        await Build().CreatePackNamesForCustomersWithoutOneAsync(list);

        _packNames.Verify(service => service.InsertPackNameAsync(It.Is<PackName>(packName => packName.CustomerId == 1051 && !packName.Active)), Times.Once);
        _attributes.Verify(service => service.SaveAttributeAsync(waiting, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, 402, 0), Times.Once);
    }

    #endregion

    #region The account's address

    private readonly Address _branchAddress = new() { Id = 22, FirstName = "Front", LastName = "Desk", Email = "desk@example.test", Company = "Old", Address1 = "200 Collins Street", City = "Melbourne", CountryId = 13 };

    [Test]
    public async Task A_customer_without_an_address_gets_a_copy_of_the_branchs_as_their_billing_and_shipping_address()
    {
        DefaultListOfBranch();
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Email = "ann@example.test", Active = true };
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);
        Address inserted = null;
        _addresses.Setup(service => service.InsertAddressAsync(It.IsAny<Address>()))
            .Callback<Address>(address => { address.Id = 900; inserted = address; }).Returns(Task.CompletedTask);

        await Build().ProvisionCustomerBranchAsync(customer, _branch.Id);

        inserted.Should().NotBeSameAs(_branchAddress, "the account gets its own row, so deleting it leaves the branch's");
        inserted.Address1.Should().Be("200 Collins Street");
        inserted.City.Should().Be("Melbourne");
        inserted.FirstName.Should().Be("Ann");
        inserted.LastName.Should().Be("Lee");
        inserted.Email.Should().Be("ann@example.test");
        inserted.Company.Should().Be("Harbour");
        _customers.Verify(service => service.InsertCustomerAddressAsync(customer, inserted), Times.Once);
        customer.BillingAddressId.Should().Be(900);
        customer.ShippingAddressId.Should().Be(900);
        _customers.Verify(service => service.UpdateCustomerAsync(customer), Times.Once);
    }

    [Test]
    public async Task The_search_starts_at_the_customers_branch_whose_name_is_the_company()
    {
        //the search itself (the branch, then its parents) is the branch service's: BranchServiceTests
        var child = new Branch { Id = 8, StoreId = 1, Name = "Harbour East", ParentBranchId = _branch.Id };
        _branches.Setup(service => service.GetBranchByIdAsync(8)).ReturnsAsync(child);
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(child)).ReturnsAsync(_branchAddress);
        _packNames.Setup(service => service.GetPackNameListsByBranchIdAsync(8))
            .ReturnsAsync(new List<PackNameList> { new() { Id = 72, BranchId = 8, StoreId = 1, Active = true, IsDefault = true } });
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Active = true };

        await Build().ProvisionCustomerBranchAsync(customer, 8);

        _branches.Verify(service => service.GetNearestDefaultShipAddressAsync(It.IsAny<Branch>()), Times.Once);
        _addresses.Verify(service => service.CloneAddress(_branchAddress), Times.Once);
        _addresses.Verify(service => service.InsertAddressAsync(It.Is<Address>(address => address.Company == "Harbour East")), Times.Once);
        customer.BillingAddressId.Should().Be(900);
    }

    [Test]
    public async Task A_customer_who_has_an_address_keeps_it()
    {
        DefaultListOfBranch();
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Active = true, BillingAddressId = 55 };
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);
        _customers.Setup(service => service.GetAddressesByCustomerIdAsync(1048)).ReturnsAsync(new List<Address> { new() { Id = 55 } });

        await Build().ProvisionCustomerBranchAsync(customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Once);
        _addresses.Verify(service => service.InsertAddressAsync(It.IsAny<Address>()), Times.Never);
        _customers.Verify(service => service.UpdateCustomerAsync(It.IsAny<Customer>()), Times.Never);
        customer.BillingAddressId.Should().Be(55);
    }

    [Test]
    public async Task No_address_up_the_branch_tree_leaves_the_customer_without_one()
    {
        DefaultListOfBranch();
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Active = true };

        await Build().ProvisionCustomerBranchAsync(customer, _branch.Id);

        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Once);
        _addresses.Verify(service => service.InsertAddressAsync(It.IsAny<Address>()), Times.Never);
        _customers.Verify(service => service.UpdateCustomerAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Test]
    public async Task A_store_that_hides_the_company_gets_a_copy_without_one()
    {
        DefaultListOfBranch();
        _addressSettings.CompanyEnabled = false;
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);

        await Build().ProvisionCustomerBranchAsync(new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Active = true }, _branch.Id);

        _addresses.Verify(service => service.InsertAddressAsync(It.Is<Address>(address => address.Company == null && address.FirstName == "Ann")), Times.Once);
    }

    [Test]
    public async Task A_customer_without_an_e_mail_keeps_the_branchs_on_the_copy()
    {
        DefaultListOfBranch();
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);

        await Build().ProvisionCustomerBranchAsync(new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", Email = " ", Active = true }, _branch.Id);

        _addresses.Verify(service => service.InsertAddressAsync(It.Is<Address>(address => address.Email == "desk@example.test")), Times.Once);
    }

    [Test]
    public async Task A_customer_who_gets_no_packname_gets_no_address()
    {
        DefaultListOfBranch();
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);
        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);

        await Build().ProvisionCustomerBranchAsync(_customer, _branch.Id);

        _addresses.Verify(service => service.InsertAddressAsync(It.IsAny<Address>()), Times.Never);
    }

    [Test]
    public async Task The_branchs_address_becomes_the_shipping_address_and_the_typed_one_stays_for_billing()
    {
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee", BillingAddressId = 55, ShippingAddressId = 55 };
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(_branch)).ReturnsAsync(_branchAddress);

        await Build().SetShippingAddressFromBranchAsync(customer, _branch.Id);

        customer.ShippingAddressId.Should().Be(900);
        customer.BillingAddressId.Should().Be(55);
        _customers.Verify(service => service.InsertCustomerAddressAsync(customer, It.Is<Address>(address =>
            address != _branchAddress && address.Address1 == "200 Collins Street" && address.FirstName == "Ann" && address.Company == "Harbour")), Times.Once);
        _customers.Verify(service => service.UpdateCustomerAsync(customer), Times.Once);
        _packNames.Verify(service => service.InsertPackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task Without_a_typed_address_the_branchs_is_billed_too()
    {
        var customer = new Customer { Id = 1048, FirstName = "Ann", LastName = "Lee" };
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(_branch)).ReturnsAsync(_branchAddress);

        await Build().SetShippingAddressFromBranchAsync(customer, _branch.Id);

        customer.ShippingAddressId.Should().Be(900);
        customer.BillingAddressId.Should().Be(900);
    }

    [TestCase("no address")]
    [TestCase("deleted branch")]
    [TestCase("no branch")]
    public async Task Without_a_branch_address_the_customers_own_stays_the_shipping_address(string reason)
    {
        var deleted = new Branch { Id = 8, StoreId = 1, Deleted = true };
        _branches.Setup(service => service.GetBranchByIdAsync(8)).ReturnsAsync(deleted);
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(deleted)).ReturnsAsync(_branchAddress);
        var customer = new Customer { Id = 1048, BillingAddressId = 55, ShippingAddressId = 55 };

        await Build().SetShippingAddressFromBranchAsync(customer, reason switch { "no address" => _branch.Id, "deleted branch" => 8, _ => 99 });

        customer.ShippingAddressId.Should().Be(55);
        _addresses.Verify(service => service.InsertAddressAsync(It.IsAny<Address>()), Times.Never);
        _customers.Verify(service => service.UpdateCustomerAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Test]
    public async Task The_generator_gives_each_customer_without_an_address_a_copy_of_the_branchs()
    {
        var list = new PackNameList { Id = 7, BranchId = 5 };
        var other = new Customer { Id = 1049, FirstName = "Bo", LastName = "Ray", Active = true };
        _multiStore.Setup(service => service.GetCustomersWithoutPackNameByBranchAsync(5)).ReturnsAsync(new List<Customer> { _customer, other });
        _branches.Setup(service => service.GetNearestDefaultShipAddressAsync(It.Is<Branch>(branch => branch.Id == _branch.Id))).ReturnsAsync(_branchAddress);

        await Build().CreatePackNamesForCustomersWithoutOneAsync(list);

        _addresses.Verify(service => service.InsertAddressAsync(It.IsAny<Address>()), Times.Exactly(2));
        _customers.Verify(service => service.UpdateCustomerAsync(other), Times.Once);
    }

    #endregion

    #region What a new customer of a branch would get

    [TestCase(false, true, false)]
    [TestCase(true, false, false)]
    [TestCase(true, true, true)]
    public async Task A_branch_customer_gets_a_packname_only_with_the_feature_and_the_staff_setting(bool feature, bool staff, bool expected)
    {
        _features.Setup(service => service.IsEnabledAsync(CWFeature.PackName, 1)).ReturnsAsync(feature);
        _settings.UseStaffAsPackName = staff;

        (await Build().CreatesPackNameForBranchCustomersAsync(1)).Should().Be(expected);
    }

    [Test]
    public async Task A_name_is_taken_only_when_the_list_new_packnames_go_into_has_it()
    {
        _listsOfBranch.Add(new PackNameList { Id = 72, BranchId = _branch.Id, StoreId = 1, Active = false, IsDefault = true, Name = "Closed" });
        _packNames.Setup(service => service.PackNameNameExistsAsync(72, "Ann Lee", 0)).ReturnsAsync(true);

        //only a switched-off list has the name: the branch gets a new, empty one
        (await Build().NewCustomerPackNameNameExistsAsync(_branch.Id, "Ann Lee")).Should().BeFalse();

        DefaultListOfBranch();
        (await Build().NewCustomerPackNameNameExistsAsync(_branch.Id, "Ann Lee")).Should().BeFalse();

        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);
        (await Build().NewCustomerPackNameNameExistsAsync(_branch.Id, "Ann Lee")).Should().BeTrue();
    }

    [Test]
    public async Task No_name_is_taken_when_no_packname_would_be_created()
    {
        DefaultListOfBranch();
        _packNames.Setup(service => service.PackNameNameExistsAsync(71, "Ann Lee", 0)).ReturnsAsync(true);

        (await Build().NewCustomerPackNameNameExistsAsync(99, "Ann Lee")).Should().BeFalse("the branch does not exist");

        _settings.UseStaffAsPackName = false;
        (await Build().NewCustomerPackNameNameExistsAsync(_branch.Id, "Ann Lee")).Should().BeFalse("the store creates no packname");

        _settings.UseStaffAsPackName = true;
        _branches.Setup(service => service.GetBranchByIdAsync(_branch.Id)).ReturnsAsync(new Branch { Id = _branch.Id, StoreId = 1, Deleted = true });
        (await Build().NewCustomerPackNameNameExistsAsync(_branch.Id, "Ann Lee")).Should().BeFalse("the branch is deleted");
    }

    #endregion
}
