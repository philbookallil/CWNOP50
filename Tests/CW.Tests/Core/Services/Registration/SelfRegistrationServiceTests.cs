using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Registration;

/// <summary>
/// The branch, department and subsidy a person picks when registering: what a store offers, what a posted form may hold,
/// and what is written once nop has registered the customer. The branch is offered on every store with an active one;
/// the department and the subsidy only where registration creates a packname to hold them, and the subsidy only where an
/// administrator approves the account.
/// </summary>
[TestFixture]
public class SelfRegistrationServiceTests
{
    #region Fields

    private const int STORE = 1;
    private const int ACTIVE_BRANCH = 5;
    private const int INACTIVE_BRANCH = 6;
    private const int ACTIVE_DEPARTMENT = 20;
    private const int INACTIVE_DEPARTMENT = 21;
    private const int LISTED_SUBSIDY = 30;
    private const int UNLISTED_SUBSIDY = 31;
    private const int LISTED_INACTIVE_SUBSIDY = 32;

    private readonly Customer _customer = new() { Id = 1048, Email = "ann@example.com" };

    private List<Branch> _branches = null!;
    private List<Department> _departments = null!;
    private MultiStoreSettings _settings = null!;
    private CustomerSettings _customerSettings = null!;
    private Mock<ICWFeatureService> _features = null!;
    private Mock<ICustomerOverrideService> _customers = null!;
    private Mock<ICustomerActivityService> _activity = null!;
    private Mock<ILogger> _logger = null!;
    private Mock<IPackNameProvisioningService> _provisioning = null!;
    private Mock<IPackNameService> _packNames = null!;
    private Mock<ISettingService> _settingService = null!;
    private Mock<IStaticCacheManager> _cache = null!;
    private Mock<ISubsidyService> _subsidies = null!;
    private SelfRegistrationService _service = null!;

    #endregion

    #region Utilities

    [SetUp]
    public void SetUp()
    {
        _branches = [new Branch { Id = ACTIVE_BRANCH, StoreId = STORE, Active = true }, new Branch { Id = INACTIVE_BRANCH, StoreId = STORE }];
        _departments = [new Department { Id = ACTIVE_DEPARTMENT, Active = true }, new Department { Id = INACTIVE_DEPARTMENT }];
        _settings = new MultiStoreSettings
        {
            RegistrationDepartmentMode = (int)RegistrationFieldMode.Optional,
            RegistrationSubsidyMode = (int)RegistrationFieldMode.Optional,
            RegistrationSubsidyIds = [LISTED_SUBSIDY, LISTED_INACTIVE_SUBSIDY]
        };
        _customerSettings = new CustomerSettings { UserRegistrationType = UserRegistrationType.AdminApproval };

        var branchService = new Mock<IBranchService>();
        branchService.Setup(service => service.GetAllBranchesByStoreIdAsync(STORE)).ReturnsAsync(() => _branches);

        var multiStoreService = new Mock<IMultiStoreService>();
        multiStoreService.Setup(service => service.GetDepartmentsByStoreIdAsync(STORE, null, 0, int.MaxValue))
            .ReturnsAsync(() => new PagedList<Department>(_departments, 0, int.MaxValue));

        _subsidies = new Mock<ISubsidyService>();
        _subsidies.Setup(service => service.GetActiveSubsidiesByStoreIdAsync(STORE))
            .ReturnsAsync([new Subsidy { Id = LISTED_SUBSIDY }, new Subsidy { Id = UNLISTED_SUBSIDY }]);

        _features = new Mock<ICWFeatureService>();
        _features.Setup(service => service.IsEnabledAsync(CWFeature.Subsidy, STORE)).ReturnsAsync(true);

        _provisioning = new Mock<IPackNameProvisioningService>();
        _provisioning.Setup(service => service.CreatesPackNameForBranchCustomersAsync(STORE)).ReturnsAsync(true);
        _provisioning.Setup(service => service.ProvisionCustomerBranchAsync(It.IsAny<Customer>(), It.IsAny<int>())).ReturnsAsync((string)null!);

        _settingService = new Mock<ISettingService>();
        _settingService.Setup(service => service.LoadSettingAsync<MultiStoreSettings>(STORE)).ReturnsAsync(() => _settings);
        _settingService.Setup(service => service.LoadSettingAsync<CustomerSettings>(STORE)).ReturnsAsync(() => _customerSettings);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>()))
            .ReturnsAsync((string key) => key.EndsWith("PackNameNotCreated") ? "{0}: {1}" : key);

        _customers = new Mock<ICustomerOverrideService>();
        _activity = new Mock<ICustomerActivityService>();
        _logger = new Mock<ILogger>();
        _packNames = new Mock<IPackNameService>();
        _cache = new Mock<IStaticCacheManager>();

        _service = new SelfRegistrationService(branchService.Object, _activity.Object, _customers.Object, _features.Object,
            localization.Object, _logger.Object, multiStoreService.Object, _provisioning.Object, _packNames.Object,
            _settingService.Object, _cache.Object, _subsidies.Object);
    }

    private PackName CustomerHasPackName()
    {
        var packName = new PackName { Id = 400, CustomerId = _customer.Id };
        _packNames.Setup(service => service.GetPackNameByCustomerIdAsync(_customer.Id)).ReturnsAsync(packName);

        return packName;
    }

    private Task<SelfRegistrationValidation> ValidateAsync(int branchId = ACTIVE_BRANCH, int departmentId = 0, int subsidyId = 0) =>
        _service.ValidateAsync(STORE, new SelfRegistrationChoice(branchId, departmentId, subsidyId), "Ann Lee");

    private async Task ShouldOfferTheBranchOnlyAsync()
    {
        var options = await _service.GetOptionsAsync(STORE);

        options.IsOffered.Should().BeTrue();
        options.Department.Should().Be(RegistrationFieldMode.Hidden);
        options.Departments.Should().BeEmpty();
        options.Subsidy.Should().Be(RegistrationFieldMode.Hidden);
        options.Subsidies.Should().BeEmpty();
    }

    private void ShouldWriteNoDepartmentOrSubsidy()
    {
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
        _subsidies.Verify(service => service.InsertSubsidyPackNameAsync(It.IsAny<SubsidyPackName>()), Times.Never);
    }

    #endregion

    #region What the form offers

    [Test]
    public async Task A_store_without_an_active_branch_offers_nothing()
    {
        _branches.RemoveAll(branch => branch.Active);

        (await _service.GetOptionsAsync(STORE)).IsOffered.Should().BeFalse();
    }

    [Test]
    public async Task Only_active_branches_departments_and_listed_active_subsidies_are_offered()
    {
        var options = await _service.GetOptionsAsync(STORE);

        options.Branches.Select(branch => branch.Id).Should().Equal(ACTIVE_BRANCH);
        options.Department.Should().Be(RegistrationFieldMode.Optional);
        options.Departments.Select(department => department.Id).Should().Equal(ACTIVE_DEPARTMENT);
        options.Subsidy.Should().Be(RegistrationFieldMode.Optional);
        options.Subsidies.Select(subsidy => subsidy.Id).Should().Equal(LISTED_SUBSIDY);
    }

    [Test]
    public async Task A_store_that_creates_no_packname_offers_the_branch_only()
    {
        _provisioning.Setup(service => service.CreatesPackNameForBranchCustomersAsync(STORE)).ReturnsAsync(false);

        await ShouldOfferTheBranchOnlyAsync();
    }

    [TestCase(UserRegistrationType.Standard)]
    [TestCase(UserRegistrationType.EmailValidation)]
    [TestCase(UserRegistrationType.Disabled)]
    public async Task Without_admin_approval_a_person_picks_the_department_but_no_subsidy(UserRegistrationType registrationType)
    {
        _customerSettings.UserRegistrationType = registrationType;

        var options = await _service.GetOptionsAsync(STORE);

        options.Department.Should().Be(RegistrationFieldMode.Optional);
        options.Departments.Select(department => department.Id).Should().Equal(ACTIVE_DEPARTMENT);
        options.Subsidy.Should().Be(RegistrationFieldMode.Hidden);
        options.Subsidies.Should().BeEmpty();
    }

    [Test]
    public async Task A_store_that_has_not_chosen_requires_the_department_and_offers_no_subsidy()
    {
        _settings = new MultiStoreSettings();

        var options = await _service.GetOptionsAsync(STORE);

        options.Department.Should().Be(RegistrationFieldMode.Required);
        options.Subsidy.Should().Be(RegistrationFieldMode.Hidden);
        (await ValidateAsync()).Errors.Keys.Should().Equal(nameof(SelfRegistrationChoice.DepartmentId));
    }

    [Test]
    public async Task A_store_that_has_not_chosen_and_has_no_department_asks_for_the_branch_only()
    {
        _settings = new MultiStoreSettings();
        _departments.Clear();

        await ShouldOfferTheBranchOnlyAsync();
        (await ValidateAsync()).Errors.Should().BeEmpty();
    }

    [Test]
    public async Task A_required_department_is_hidden_when_the_store_has_no_active_one()
    {
        _settings.RegistrationDepartmentMode = (int)RegistrationFieldMode.Required;
        _departments.RemoveAll(department => department.Active);

        (await _service.GetOptionsAsync(STORE)).Department.Should().Be(RegistrationFieldMode.Hidden);
    }

    [Test]
    public async Task A_required_subsidy_is_hidden_when_none_of_the_listed_ones_is_active()
    {
        _settings.RegistrationSubsidyMode = (int)RegistrationFieldMode.Required;
        _settings.RegistrationSubsidyIds = [LISTED_INACTIVE_SUBSIDY];

        (await _service.GetOptionsAsync(STORE)).Subsidy.Should().Be(RegistrationFieldMode.Hidden);
    }

    [Test]
    public async Task A_missing_subsidy_list_offers_no_subsidy()
    {
        _settings.RegistrationSubsidyIds = null!;

        (await _service.GetOptionsAsync(STORE)).Subsidy.Should().Be(RegistrationFieldMode.Hidden);
    }

    [Test]
    public async Task With_subsidies_off_the_subsidy_is_hidden_and_the_department_stays()
    {
        _features.Setup(service => service.IsEnabledAsync(CWFeature.Subsidy, STORE)).ReturnsAsync(false);

        var options = await _service.GetOptionsAsync(STORE);

        options.Subsidy.Should().Be(RegistrationFieldMode.Hidden);
        options.Department.Should().Be(RegistrationFieldMode.Optional);
    }

    [TestCase(0)]
    [TestCase(7)]
    [TestCase(-1)]
    public async Task A_mode_that_is_hidden_or_unknown_hides_the_field(int mode)
    {
        _settings.RegistrationDepartmentMode = mode;
        _settings.RegistrationSubsidyMode = mode;

        await ShouldOfferTheBranchOnlyAsync();
    }

    #endregion

    #region The check of a posted form

    [Test]
    public async Task A_store_that_offers_nothing_refuses_nothing_and_leaves_nothing_to_apply()
    {
        _branches.Clear();

        var validation = await ValidateAsync(branchId: 0);

        validation.Errors.Should().BeEmpty();
        validation.Choice.Should().BeNull();
    }

    [TestCase(0)]
    [TestCase(INACTIVE_BRANCH)]
    [TestCase(99)]
    [TestCase(-1)]
    public async Task A_branch_that_is_missing_or_not_offered_is_refused(int branchId)
    {
        (await ValidateAsync(branchId)).Errors.Keys.Should().Equal(nameof(SelfRegistrationChoice.BranchId));
    }

    [TestCase(INACTIVE_DEPARTMENT)]
    [TestCase(99)]
    [TestCase(-1)]
    public async Task A_department_that_is_not_offered_is_refused(int departmentId)
    {
        (await ValidateAsync(departmentId: departmentId)).Errors.Keys.Should().Equal(nameof(SelfRegistrationChoice.DepartmentId));
    }

    [TestCase(LISTED_INACTIVE_SUBSIDY)]
    [TestCase(UNLISTED_SUBSIDY)]
    [TestCase(99)]
    [TestCase(-1)]
    public async Task A_subsidy_that_is_not_offered_is_refused(int subsidyId)
    {
        (await ValidateAsync(subsidyId: subsidyId)).Errors.Keys.Should().Equal(nameof(SelfRegistrationChoice.SubsidyId));
    }

    [Test]
    public async Task Required_fields_left_empty_are_each_refused()
    {
        _settings.RegistrationDepartmentMode = (int)RegistrationFieldMode.Required;
        _settings.RegistrationSubsidyMode = (int)RegistrationFieldMode.Required;

        (await ValidateAsync()).Errors.Keys.Should().BeEquivalentTo(nameof(SelfRegistrationChoice.DepartmentId), nameof(SelfRegistrationChoice.SubsidyId));
    }

    [Test]
    public async Task Optional_fields_may_be_left_empty()
    {
        var validation = await ValidateAsync();

        validation.Errors.Should().BeEmpty();
        validation.Choice.Should().Be(new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));
    }

    [Test]
    public async Task What_the_store_offers_is_kept()
    {
        var validation = await ValidateAsync(departmentId: ACTIVE_DEPARTMENT, subsidyId: LISTED_SUBSIDY);

        validation.Errors.Should().BeEmpty();
        validation.Choice.Should().Be(new SelfRegistrationChoice(ACTIVE_BRANCH, ACTIVE_DEPARTMENT, LISTED_SUBSIDY));
    }

    [Test]
    public async Task Without_admin_approval_the_department_is_kept_and_a_subsidy_in_the_post_is_dropped()
    {
        _customerSettings.UserRegistrationType = UserRegistrationType.Standard;

        var validation = await ValidateAsync(departmentId: ACTIVE_DEPARTMENT, subsidyId: LISTED_SUBSIDY);

        validation.Errors.Should().BeEmpty();
        validation.Choice.Should().Be(new SelfRegistrationChoice(ACTIVE_BRANCH, ACTIVE_DEPARTMENT, 0));
    }

    [Test]
    public async Task A_department_and_a_subsidy_the_form_did_not_show_are_dropped()
    {
        _provisioning.Setup(service => service.CreatesPackNameForBranchCustomersAsync(STORE)).ReturnsAsync(false);

        var validation = await ValidateAsync(departmentId: ACTIVE_DEPARTMENT, subsidyId: LISTED_SUBSIDY);

        validation.Errors.Should().BeEmpty();
        validation.Choice.Should().Be(new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));
    }

    [Test]
    public async Task A_name_the_branch_already_has_refuses_the_whole_form_without_repeating_it()
    {
        _provisioning.Setup(service => service.NewCustomerPackNameNameExistsAsync(ACTIVE_BRANCH, "Ann Lee")).ReturnsAsync(true);

        var validation = await ValidateAsync();

        validation.Errors.Keys.Should().Equal(string.Empty);
        validation.Errors[string.Empty].Should().NotContain("Ann Lee");
        SelfRegistrationLocaleResources.Resources["Plugins.CW.Core.Registration.PackNameExists"].Should().NotContain("{0}");
    }

    [Test]
    public async Task The_name_is_not_checked_while_a_field_is_refused()
    {
        await ValidateAsync(branchId: 0);

        _provisioning.Verify(service => service.NewCustomerPackNameNameExistsAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region What is written

    [Test]
    public async Task The_customer_is_linked_to_the_branch_and_gets_the_stores_packname()
    {
        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));

        _customers.Verify(service => service.InsertCustomerBranchAsync(It.Is<CustomerBranch>(link => link.Id == _customer.Id && link.BranchId == ACTIVE_BRANCH)), Times.Once);
        _provisioning.Verify(service => service.ProvisionCustomerBranchAsync(_customer, ACTIVE_BRANCH), Times.Once);
    }

    [Test]
    public async Task An_existing_branch_link_is_kept()
    {
        _customers.Setup(service => service.GetCustomerBranchByIdAsync(_customer.Id)).ReturnsAsync(new CustomerBranch { Id = _customer.Id, BranchId = 9 });

        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));

        _customers.Verify(service => service.InsertCustomerBranchAsync(It.IsAny<CustomerBranch>()), Times.Never);
    }

    [Test]
    public async Task The_department_and_the_subsidy_go_on_the_packname()
    {
        var packName = CustomerHasPackName();

        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, ACTIVE_DEPARTMENT, LISTED_SUBSIDY));

        packName.DepartmentId.Should().Be(ACTIVE_DEPARTMENT);
        _packNames.Verify(service => service.UpdatePackNameAsync(packName), Times.Once);
        _subsidies.Verify(service => service.InsertSubsidyPackNameAsync(It.Is<SubsidyPackName>(assignment =>
            assignment.PackNameId == packName.Id && assignment.SubsidyId == LISTED_SUBSIDY && assignment.CreatorId == _customer.Id && assignment.Active)), Times.Once);
        _activity.Verify(service => service.InsertActivityAsync("AddSubsidyPackName", It.IsAny<string>(), null), Times.Once);
    }

    [Test]
    public async Task Without_a_department_or_a_subsidy_the_packname_is_left_as_it_was_created()
    {
        CustomerHasPackName();

        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));

        ShouldWriteNoDepartmentOrSubsidy();
    }

    [Test]
    public async Task A_name_taken_since_the_check_keeps_the_branch_and_logs_why_there_is_no_packname()
    {
        _provisioning.Setup(service => service.ProvisionCustomerBranchAsync(_customer, ACTIVE_BRANCH)).ReturnsAsync("the name is taken");

        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, ACTIVE_DEPARTMENT, LISTED_SUBSIDY));

        _customers.Verify(service => service.InsertCustomerBranchAsync(It.IsAny<CustomerBranch>()), Times.Once);
        _logger.Verify(logger => logger.WarningAsync("ann@example.com: the name is taken", null, _customer), Times.Once);
        _provisioning.Verify(service => service.SetShippingAddressFromBranchAsync(_customer, ACTIVE_BRANCH), Times.Once);
        ShouldWriteNoDepartmentOrSubsidy();
    }

    [Test]
    public async Task A_write_that_fails_leaves_no_trace_of_the_packname_in_the_cache()
    {
        CustomerHasPackName();
        _subsidies.Setup(service => service.InsertSubsidyPackNameAsync(It.IsAny<SubsidyPackName>())).ThrowsAsync(new InvalidOperationException());

        var apply = () => _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, 0, LISTED_SUBSIDY));

        await apply.Should().ThrowAsync<InvalidOperationException>();
        _cache.Verify(cache => cache.RemoveByPrefixAsync(PackNameServicesDefaults.PackNameByCustomerCacheKeyAllPrefix), Times.Once);
    }

    [Test]
    public async Task A_store_that_creates_no_packname_writes_the_branch_and_its_address_only()
    {
        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, ACTIVE_DEPARTMENT, LISTED_SUBSIDY));

        _customers.Verify(service => service.InsertCustomerBranchAsync(It.IsAny<CustomerBranch>()), Times.Once);
        _provisioning.Verify(service => service.SetShippingAddressFromBranchAsync(_customer, ACTIVE_BRANCH), Times.Once);
        ShouldWriteNoDepartmentOrSubsidy();
    }

    [Test]
    public async Task A_customer_with_a_packname_keeps_the_address_provisioning_left()
    {
        CustomerHasPackName();

        await _service.ApplyAsync(_customer, new SelfRegistrationChoice(ACTIVE_BRANCH, 0, 0));

        _provisioning.Verify(service => service.SetShippingAddressFromBranchAsync(It.IsAny<Customer>(), It.IsAny<int>()), Times.Never);
    }

    #endregion
}
