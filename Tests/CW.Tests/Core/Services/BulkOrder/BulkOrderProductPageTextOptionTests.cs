using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Models.BulkOrder;
using Nop.Plugin.CW.Core.Services.BulkOrder;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Security;
using NUnit.Framework;

namespace CW.Tests.Core.Services.BulkOrder;

/// <summary>
/// A product that takes text (a print name, a message) keeps nop's own form on its product page, where the text can
/// be typed, even when the grid could draw it; a product without one gets the grid as before
/// </summary>
[TestFixture]
public class BulkOrderProductPageTextOptionTests
{
    private const int ProductId = 50;

    private BulkOrderProductPageService _service = null!;
    private Mock<IProductAttributeService> _attributeService = null!;
    private Mock<IBulkOrderModelFactory> _modelFactory = null!;

    [SetUp]
    public void SetUp()
    {
        var featureService = new Mock<ICWFeatureService>();
        featureService.Setup(service => service.IsEnabledAsync(CWFeature.BulkOrder, null)).ReturnsAsync(true);

        var permissionService = new Mock<IPermissionService>();
        permissionService.Setup(service => service.AuthorizeAsync(It.IsAny<string>())).ReturnsAsync(true);

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });

        var settingService = new Mock<ISettingService>();
        settingService.Setup(service => service.LoadSettingAsync<MultiStoreSettings>(1))
            .ReturnsAsync(new MultiStoreSettings { BulkOrderEnableOnProductPage = true });

        var genericAttributeService = new Mock<IGenericAttributeService>();
        genericAttributeService.Setup(service => service.GetAttributesForEntityAsync(ProductId, nameof(Product)))
            .ReturnsAsync(new List<GenericAttribute>());

        //a size by colour grid: four cells
        _modelFactory = new Mock<IBulkOrderModelFactory>();
        _modelFactory.Setup(factory => factory.PrepareGridModelAsync(ProductId, null))
            .ReturnsAsync(new BulkOrderGridModel
            {
                Columns = [new BulkOrderGridValueModel(), new BulkOrderGridValueModel()],
                Rows = [new BulkOrderGridRowModel(), new BulkOrderGridRowModel()]
            });

        _attributeService = new Mock<IProductAttributeService>();

        _service = TestObject.Create<BulkOrderProductPageService>();
        TestObject.Set(_service, "_bulkOrderModelFactory", _modelFactory.Object);
        TestObject.Set(_service, "_cwFeatureService", featureService.Object);
        TestObject.Set(_service, "_genericAttributeService", genericAttributeService.Object);
        TestObject.Set(_service, "_permissionService", permissionService.Object);
        TestObject.Set(_service, "_productAttributeService", _attributeService.Object);
        TestObject.Set(_service, "_settingService", settingService.Object);
        TestObject.Set(_service, "_storeContext", storeContext.Object);
    }

    private void ProductHas(params ProductAttributeMapping[] mappings) =>
        _attributeService.Setup(service => service.GetProductAttributeMappingsByProductIdAsync(ProductId))
            .ReturnsAsync(mappings.ToList());

    private static ProductAttributeMapping Mapping(int id, AttributeControlType controlType, bool required = false, string? condition = null) =>
        new() { Id = id, ProductId = ProductId, AttributeControlType = controlType, IsRequired = required, ConditionAttributeXml = condition };

    [Test]
    public async Task A_product_of_sizes_and_colours_gets_the_grid()
    {
        ProductHas(Mapping(1, AttributeControlType.DropdownList, true), Mapping(2, AttributeControlType.ColorSquares, true));

        (await _service.TryPrepareAsync(ProductId)).Should().NotBeNull();
    }

    [Test]
    public async Task A_print_name_shown_by_an_add_a_name_checkbox_keeps_nops_form()
    {
        ProductHas(Mapping(1, AttributeControlType.DropdownList, true), Mapping(2, AttributeControlType.ColorSquares, true),
            Mapping(3, AttributeControlType.Checkboxes), Mapping(4, AttributeControlType.TextBox, true, "<shown-by-3/>"));

        (await _service.TryPrepareAsync(ProductId)).Should().BeNull("the grid has no field for the name, and this page is where it is typed");

        _modelFactory.Verify(factory => factory.PrepareGridModelAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never,
            "the grid is not built for a page that will not show it");
    }

    [TestCase(AttributeControlType.TextBox)]
    [TestCase(AttributeControlType.MultilineTextbox)]
    [TestCase(AttributeControlType.Datepicker)]
    [TestCase(AttributeControlType.FileUpload)]
    public async Task An_optional_option_that_takes_text_keeps_nops_form(AttributeControlType controlType)
    {
        ProductHas(Mapping(1, AttributeControlType.DropdownList, true), Mapping(2, controlType));

        (await _service.TryPrepareAsync(ProductId)).Should().BeNull();
    }
}
