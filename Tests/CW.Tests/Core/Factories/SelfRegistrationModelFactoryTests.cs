using AwesomeAssertions;
using Moq;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Factories;

/// <summary>
/// CW's fields of the registration form, drawn from what the store offers
/// </summary>
[TestFixture]
public class SelfRegistrationModelFactoryTests
{
    private const int STORE = 1;

    private static SelfRegistrationModelFactory Build(SelfRegistrationOptions options)
    {
        var branches = new Mock<IBranchService>();
        branches.Setup(service => service.GetAllBranchesByStoreIdAsync(STORE)).ReturnsAsync(new List<Branch>());
        branches.Setup(service => service.GetFormattedBreadCrumbAsync(STORE, It.IsAny<Branch>(), It.IsAny<IList<Branch>>(), ">"))
            .ReturnsAsync((int _, Branch branch, IList<Branch> _, string _) => $"Head Office > {branch.Name}");

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        var registration = new Mock<ISelfRegistrationService>();
        registration.Setup(service => service.GetOptionsAsync(STORE)).ReturnsAsync(options);

        return new SelfRegistrationModelFactory(branches.Object, localization.Object, registration.Object);
    }

    private static SelfRegistrationOptions Options(RegistrationFieldMode department) => new()
    {
        Branches = [new Branch { Id = 5, Name = "sydney" }, new Branch { Id = 6, Name = "Melbourne" }],
        Department = department,
        Departments = department == RegistrationFieldMode.Hidden ? [] : [new Department { Id = 21, Name = "Sales" }, new Department { Id = 20, Name = "Finance" }],
        Subsidy = RegistrationFieldMode.Optional,
        Subsidies = [new Subsidy { Id = 30, Name = "Uniform", Description = "Yearly" }]
    };

    [Test]
    public async Task A_store_that_offers_nothing_has_no_model()
    {
        (await Build(new SelfRegistrationOptions()).PrepareSelfRegistrationFormModelAsync(STORE, null)).Should().BeNull();
    }

    [Test]
    public async Task Branches_are_listed_under_their_parents_and_sorted_after_the_select_item()
    {
        var model = (await Build(Options(RegistrationFieldMode.Hidden)).PrepareSelfRegistrationFormModelAsync(STORE, null)).CWRegistration;

        model.AvailableBranches.Select(item => item.Value).Should().Equal("0", "6", "5");
        model.AvailableBranches.Select(item => item.Text).Should().Equal("Plugins.CW.Core.Registration.Branch.Select", "Head Office > Melbourne", "Head Office > sydney");
        model.AvailableDepartments.Should().BeEmpty();
    }

    [TestCase(RegistrationFieldMode.Required, "Plugins.CW.Core.Registration.Department.Select")]
    [TestCase(RegistrationFieldMode.Optional, "Plugins.CW.Core.Registration.Department.None")]
    public async Task The_first_department_item_says_whether_one_is_needed(RegistrationFieldMode mode, string firstItem)
    {
        var model = (await Build(Options(mode)).PrepareSelfRegistrationFormModelAsync(STORE, null)).CWRegistration;

        model.DepartmentMode.Should().Be(mode);
        model.AvailableDepartments[0].Value.Should().Be("0");
        model.AvailableDepartments.Select(item => item.Text).Should().Equal(firstItem, "Finance", "Sales");
    }

    [Test]
    public async Task Offered_subsidies_show_their_name_and_description()
    {
        var model = (await Build(Options(RegistrationFieldMode.Hidden)).PrepareSelfRegistrationFormModelAsync(STORE, null)).CWRegistration;

        model.SubsidyMode.Should().Be(RegistrationFieldMode.Optional);
        var subsidy = model.AvailableSubsidies.Single();
        (subsidy.Id, subsidy.Name, subsidy.Description).Should().Be((30, "Uniform", "Yearly"));
    }

    [Test]
    public async Task A_refused_form_shows_again_what_was_posted()
    {
        var model = (await Build(Options(RegistrationFieldMode.Required))
            .PrepareSelfRegistrationFormModelAsync(STORE, new SelfRegistrationChoice(5, 21, 30))).CWRegistration;

        (model.BranchId, model.DepartmentId, model.SubsidyId).Should().Be((5, 21, 30));
    }
}
