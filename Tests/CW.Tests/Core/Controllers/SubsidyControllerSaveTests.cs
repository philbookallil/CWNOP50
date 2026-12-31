using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Areas.Admin.Factories;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Subsidies;
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Infrastructure.Mapper;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Web.Areas.Admin.Infrastructure.Mapper;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// What the admin subsidy screens refuse to save: a top-up of a subsidy or an assignment that is switched off, and a
/// subsidy or product group deleted while its form was open
/// </summary>
[TestFixture]
public class SubsidyControllerSaveTests
{
    private const string Inactive = "Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.Inactive";
    private const string PeriodClosed = "Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed";

    private Mock<ISubsidyService> _subsidyService = null!;
    private Subsidy _subsidy = null!;
    private SubsidyPackName _assignment = null!;
    private bool _periodOpen;
    private SubsidyController _controller = null!;

    [OneTimeSetUp]
    public void InitMapper()
    {
        var profiles = new IOrderedMapperProfile[] { new CWMapperConfigurationProfile(), new AdminMapperConfiguration() };
        MapperConfiguration.Init(profiles.OrderBy(profile => profile.Order));
    }

    [SetUp]
    public void SetUp()
    {
        _subsidy = new Subsidy { Id = 3, StoreId = 1, Active = true };
        _assignment = new SubsidyPackName { Id = 5, SubsidyId = 3, PackNameId = 13, Active = true };
        _periodOpen = true;

        _subsidyService = new Mock<ISubsidyService>();
        _subsidyService.Setup(service => service.GetSubsidyBySubsidyPackNameIdAsync(5)).ReturnsAsync(() => _subsidy);
        _subsidyService.Setup(service => service.GetSubsidyPackNameByIdAsync(5)).ReturnsAsync(() => _assignment);
        _subsidyService.Setup(service => service.IsTopupPeriodOpenAsync(5, It.IsAny<Subsidy>())).ReturnsAsync(() => _periodOpen);
        _subsidyService.Setup(service => service.GetSubsidyProductGroupsBySubsidyIdAsync(3)).ReturnsAsync([new SubsidyProductGroup { SubsidyId = 3, ProductGroupId = 8 }]);
        _subsidyService.Setup(service => service.SaveSubsidyTopupForPeriodAsync(It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<Subsidy>(), It.IsAny<int>(), It.IsAny<string>()))
            .ReturnsAsync(new SubsidyTopup());
        _subsidyService.Setup(service => service.SaveProductGroupTopupForPeriodAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>(),
            It.IsAny<Subsidy>(), It.IsAny<int>(), It.IsAny<string>())).ReturnsAsync(new ProductGroupTopup());

        var factory = new Mock<ISubsidyModelFactory>();
        factory.Setup(service => service.PrepareSubsidyTopupModelAsync(It.IsAny<SubsidyTopupModel>(), It.IsAny<int>())).ReturnsAsync((SubsidyTopupModel model, int id) => model);
        factory.Setup(service => service.PrepareProductGroupTopupModelAsync(It.IsAny<ProductGroupTopupModel>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((ProductGroupTopupModel model, int id, int productGroupId) => model);

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(new Customer { Id = 1 });

        _controller = new SubsidyController(_subsidyService.Object, factory.Object, new Mock<ICustomerActivityService>().Object, localizationService.Object,
            null!, workContext.Object, null!, null!, null!, null!);
        _controller.ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), _controller.ModelState);
    }

    [TearDown]
    public void TearDown() => _controller.Dispose();

    private Task<IActionResult> TopupAsync(bool productGroup) => productGroup
        ? _controller.ProductGroupTopupEditPopup(new ProductGroupTopupModel { SubsidyPackNameId = 5, ProductGroupId = 8, Credit = 10, Reason = "r" })
        : _controller.SubsidyTopupEditPopup(new SubsidyTopupModel { SubsidyPackNameId = 5, Credit = 10, Reason = "r" });

    private string[] Errors => _controller.ModelState.Values.SelectMany(entry => entry.Errors).Select(error => error.ErrorMessage).ToArray();

    private int Saves => _subsidyService.Invocations.Count(invocation => invocation.Method.Name.StartsWith("Save") || invocation.Method.Name.StartsWith("Update"));

    [Test]
    public async Task A_live_assignment_is_topped_up([Values] bool productGroup)
    {
        await TopupAsync(productGroup);

        Errors.Should().BeEmpty();
        Saves.Should().Be(1);
    }

    [Test]
    public async Task A_subsidy_switched_off_is_not_topped_up([Values] bool productGroup)
    {
        _subsidy.Active = false;

        await TopupAsync(productGroup);

        Errors.Should().Equal(Inactive);
        Saves.Should().Be(0);
    }

    [Test]
    public async Task An_assignment_switched_off_is_not_topped_up([Values] bool productGroup)
    {
        _assignment.Active = false;
        _periodOpen = false; //one reason is enough

        await TopupAsync(productGroup);

        Errors.Should().Equal(Inactive);
        Saves.Should().Be(0);
    }

    [Test]
    public async Task A_closed_period_is_still_refused_with_its_own_message([Values] bool productGroup)
    {
        _periodOpen = false;

        await TopupAsync(productGroup);

        Errors.Should().Equal(PeriodClosed);
        Saves.Should().Be(0);
    }

    private static object? Value(IActionResult result, string name) =>
        ((JsonResult)result).Value!.GetType().GetProperty(name)?.GetValue(((JsonResult)result).Value);

    [Test]
    public async Task A_deleted_product_group_is_not_saved()
    {
        _subsidyService.Setup(service => service.GetProductGroupByIdAsync(8)).ReturnsAsync(new ProductGroup { Id = 8, StoreId = 1, Deleted = true });

        var result = await _controller.SaveProductGroup(new ProductGroupModel { Id = 8, StoreId = 1, Name = "Shirts" });

        Saves.Should().Be(0);
        Value(result, "success").Should().Be(false);
        Value(result, "message").Should().Be("Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Deleted");
    }

    [Test]
    public async Task A_live_product_group_is_saved()
    {
        _subsidyService.Setup(service => service.GetProductGroupByIdAsync(8)).ReturnsAsync(new ProductGroup { Id = 8, StoreId = 1 });

        var result = await _controller.SaveProductGroup(new ProductGroupModel { Id = 8, StoreId = 1, Name = "Shirts" });

        Saves.Should().Be(1);
        Value(result, "success").Should().Be(true);
    }

    [Test]
    public async Task A_deleted_subsidy_is_not_saved()
    {
        _subsidyService.Setup(service => service.GetSubsidyByIdAsync(3)).ReturnsAsync(new Subsidy { Id = 3, StoreId = 1, Deleted = true });

        var result = await _controller.SaveSubsidy(new SubsidyModel { Id = 3, StoreId = 1, Name = "Winter" });

        Saves.Should().Be(0);
        Value(result, "success").Should().Be(false);
        Value(result, "message").Should().Be("Plugins.CW.Core.Admin.Subsidies.Subsidy.Deleted");
    }
}
