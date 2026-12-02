using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Data;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Media;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Catalog;

/// <summary>
/// A line's combination is found without the options no combination is made of (an "add a name" checkbox), so the
/// line keeps its variant's price, SKU and Odoo variant. Runs on nop's own attribute XML.
/// </summary>
[TestFixture]
public class ProductAttributeParserOverrideTests
{
    private const int ProductId = 50;

    private static readonly ProductAttributeMapping Size = new() { Id = 1, ProductId = ProductId, AttributeControlType = AttributeControlType.DropdownList };
    private static readonly ProductAttributeMapping Colour = new() { Id = 2, ProductId = ProductId, AttributeControlType = AttributeControlType.DropdownList };
    private static readonly ProductAttributeMapping AddName = new() { Id = 3, ProductId = ProductId, AttributeControlType = AttributeControlType.Checkboxes };
    private static readonly ProductAttributeMapping Print = new() { Id = 4, ProductId = ProductId, AttributeControlType = AttributeControlType.TextBox };

    private Mock<IProductAttributeService> _attributeService = null!;
    private ProductAttributeParserOverride _parser = null!;
    private ProductAttributeParser _nopParser = null!;
    private ProductAttributeCombination _navyMedium = null!;

    private static readonly Product Product = new() { Id = ProductId };

    [SetUp]
    public void SetUp()
    {
        _attributeService = new Mock<IProductAttributeService>();
        foreach (var mapping in new[] { Size, Colour, AddName, Print })
            _attributeService.Setup(service => service.GetProductAttributeMappingByIdAsync(mapping.Id)).ReturnsAsync(mapping);

        object[] parts = [new Mock<ICurrencyService>().Object, new Mock<IDownloadService>().Object, new Mock<ILocalizationService>().Object,
            _attributeService.Object, new Mock<IRepository<ProductAttributeValue>>().Object, new Mock<IWorkContext>().Object];
        _parser = (ProductAttributeParserOverride)Activator.CreateInstance(typeof(ProductAttributeParserOverride), parts)!;
        _nopParser = (ProductAttributeParser)Activator.CreateInstance(typeof(ProductAttributeParser), parts)!;

        _navyMedium = new ProductAttributeCombination { Id = 100, ProductId = ProductId, AttributesXml = Line(size: 11, colour: 21) };
        var navyLarge = new ProductAttributeCombination { Id = 101, ProductId = ProductId, AttributesXml = Line(size: 12, colour: 21) };
        _attributeService.Setup(service => service.GetAllProductAttributeCombinationsAsync(ProductId))
            .ReturnsAsync(new List<ProductAttributeCombination> { _navyMedium, navyLarge });
    }

    private string Line(int size, int colour, int? addName = null, string? print = null)
    {
        var xml = _nopParser.AddProductAttribute(string.Empty, Size, size.ToString());
        xml = _nopParser.AddProductAttribute(xml, Colour, colour.ToString());
        if (addName.HasValue)
            xml = _nopParser.AddProductAttribute(xml, AddName, addName.Value.ToString());
        if (print != null)
            xml = _nopParser.AddProductAttribute(xml, Print, print);
        return xml;
    }

    [Test]
    public async Task A_line_with_the_add_a_name_checkbox_ticked_finds_its_size_and_colour()
    {
        var line = Line(size: 11, colour: 21, addName: 31, print: "Jane Smith");

        (await _nopParser.FindProductAttributeCombinationAsync(Product, line)).Should().BeNull("nop asks for exactly the combination's options");
        (await _parser.FindProductAttributeCombinationAsync(Product, line)).Should().BeSameAs(_navyMedium);
    }

    [Test]
    public async Task A_line_without_the_checkbox_finds_its_combination_as_in_nop()
    {
        (await _parser.FindProductAttributeCombinationAsync(Product, Line(size: 12, colour: 21, print: "Jane Smith"))).Should().NotBeNull()
            .And.Subject.As<ProductAttributeCombination>().Id.Should().Be(101);
    }

    [Test]
    public async Task A_variant_that_does_not_exist_is_still_not_found()
    {
        (await _parser.FindProductAttributeCombinationAsync(Product, Line(size: 13, colour: 21, addName: 31))).Should().BeNull();
    }

    [Test]
    public async Task Comparing_every_option_is_nops_question_unchanged()
    {
        (await _parser.FindProductAttributeCombinationAsync(Product, Line(size: 11, colour: 21, addName: 31), ignoreNonCombinableAttributes: false))
            .Should().BeNull();
    }

    [Test]
    public async Task A_dropdown_no_combination_has_yet_is_not_left_out()
    {
        //a new variant dimension: nop's admin relies on it matching no existing combination
        var sleeve = new ProductAttributeMapping { Id = 5, ProductId = ProductId, AttributeControlType = AttributeControlType.DropdownList };
        _attributeService.Setup(service => service.GetProductAttributeMappingByIdAsync(sleeve.Id)).ReturnsAsync(sleeve);

        var line = _nopParser.AddProductAttribute(Line(size: 11, colour: 21), sleeve, "51");

        (await _parser.FindProductAttributeCombinationAsync(Product, line)).Should().BeNull();
    }

    [Test]
    public async Task A_product_without_combinations_finds_none()
    {
        _attributeService.Setup(service => service.GetAllProductAttributeCombinationsAsync(ProductId)).ReturnsAsync(new List<ProductAttributeCombination>());

        (await _parser.FindProductAttributeCombinationAsync(Product, Line(size: 11, colour: 21, addName: 31))).Should().BeNull();
    }

    [Test]
    public void The_options_outside_are_those_no_combination_has()
    {
        ProductAttributeParserOverride.FindOptionsOutsideCombinations([1, 2, 3, 4], [[1, 2], [1, 2]])
            .Should().BeEquivalentTo(new[] { 3, 4 });
        ProductAttributeParserOverride.FindOptionsOutsideCombinations([1, 2], [[1, 2]]).Should().BeEmpty();
        ProductAttributeParserOverride.FindOptionsOutsideCombinations([1, 3], []).Should().BeEquivalentTo(new[] { 1, 3 });
    }
}
