using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Data;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Media;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Catalog;

/// <summary>
/// Which choices of a product's options can be ordered. Runs on nop's own attribute XML.
/// </summary>
[TestFixture]
public class OrderableCombinationServiceTests
{
    private static readonly Product Product = new() { Id = 50 };
    private static readonly ProductAttributeMapping Size = new() { Id = 1, ProductId = 50, AttributeControlType = AttributeControlType.DropdownList };
    private static readonly ProductAttributeMapping AddName = new() { Id = 3, ProductId = 50, AttributeControlType = AttributeControlType.Checkboxes };
    private static readonly ProductAttributeMapping Print = new() { Id = 4, ProductId = 50, AttributeControlType = AttributeControlType.TextBox };

    private string? _stored;
    private int _saves;
    private List<ProductAttributeCombination> _combinations = null!;
    private ProductAttributeParserOverride _parser = null!;
    private OrderableCombinationService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = null;
        _saves = 0;

        var generic = new Mock<IGenericAttributeService>();
        generic.Setup(g => g.GetAttributeAsync<string>(Product, "CW.OrderableCombinations", 0, null!)).ReturnsAsync(() => _stored!);
        generic.Setup(g => g.SaveAttributeAsync(Product, "CW.OrderableCombinations", It.IsAny<string>(), 0))
            .Callback((BaseEntity _, string _, string value, int _) => { _stored = value; _saves++; });

        var attributes = new Mock<IProductAttributeService>();
        foreach (var mapping in new[] { Size, AddName, Print })
            attributes.Setup(service => service.GetProductAttributeMappingByIdAsync(mapping.Id)).ReturnsAsync(mapping);
        attributes.Setup(service => service.GetAllProductAttributeCombinationsAsync(50)).ReturnsAsync(() => _combinations);

        _parser = new ProductAttributeParserOverride(Mock.Of<ICurrencyService>(), Mock.Of<IDownloadService>(), Mock.Of<ILocalizationService>(),
            attributes.Object, Mock.Of<IRepository<ProductAttributeValue>>(), Mock.Of<IWorkContext>());
        _service = new OrderableCombinationService(generic.Object, _parser, attributes.Object);

        _combinations = [new() { Id = 100, AttributesXml = SizeOf(11) }, new() { Id = 101, AttributesXml = SizeOf(12) }];
    }

    private string SizeOf(int valueId) => _parser.AddProductAttribute(string.Empty, Size, valueId.ToString());

    [Test]
    public async Task A_product_without_a_list_is_sold_as_nop_sells_it()
    {
        (await _service.CanBeOrderedAsync(Product, SizeOf(11))).Should().BeTrue();
        (await _service.CanBeOrderedAsync(Product, SizeOf(99))).Should().BeTrue();
        (await _service.GetOrderableCombinationIdsAsync(Product)).Should().BeNull();
    }

    /// <summary>What the sync writes for a variant without options, and for one whose options are all hidden in Odoo</summary>
    [TestCase("")]
    [TestCase("<Attributes />")]
    public async Task A_variant_without_options_in_nop_is_the_product_itself(string options)
    {
        _combinations = [new() { Id = 100, AttributesXml = options }];
        await _service.SetOrderableCombinationsAsync(Product, [100]);

        (await _service.CanBeOrderedAsync(Product, string.Empty)).Should().BeTrue();
        (await _service.CanBeOrderedAsync(Product, SizeOf(11))).Should().BeTrue("no variant is chosen by that option");

        await _service.SetOrderableCombinationsAsync(Product, []);
        (await _service.CanBeOrderedAsync(Product, string.Empty)).Should().BeFalse();
    }

    [Test]
    public async Task Only_the_listed_choices_can_be_ordered()
    {
        await _service.SetOrderableCombinationsAsync(Product, [101]);

        (await _service.CanBeOrderedAsync(Product, SizeOf(12))).Should().BeTrue();
        (await _service.CanBeOrderedAsync(Product, SizeOf(11))).Should().BeFalse("its combination is not in the list");
        (await _service.CanBeOrderedAsync(Product, SizeOf(99))).Should().BeFalse("no combination has that size");
    }

    [Test]
    public async Task A_print_name_does_not_change_which_choice_it_is()
    {
        await _service.SetOrderableCombinationsAsync(Product, [101]);

        string Named(int size) => _parser.AddProductAttribute(_parser.AddProductAttribute(SizeOf(size), AddName, "31"), Print, "Jane Smith");

        (await _service.CanBeOrderedAsync(Product, Named(12))).Should().BeTrue();
        (await _service.CanBeOrderedAsync(Product, Named(11))).Should().BeFalse();
    }

    [Test]
    public async Task An_empty_list_allows_no_choice()
    {
        await _service.SetOrderableCombinationsAsync(Product, []);

        _stored.Should().NotBeNullOrEmpty("nop deletes an attribute without a value, and the product would be on sale again");
        (await _service.GetOrderableCombinationIdsAsync(Product)).Should().BeEmpty();
        (await _service.CanBeOrderedAsync(Product, SizeOf(12))).Should().BeFalse();
    }

    [Test]
    public async Task A_product_without_combinations_can_be_ordered_whatever_its_list_says()
    {
        await _service.SetOrderableCombinationsAsync(Product, [101]);
        _combinations = [];

        (await _service.CanBeOrderedAsync(Product, string.Empty)).Should().BeTrue();
    }

    [Test]
    public async Task A_listed_combination_without_options_is_the_product_itself()
    {
        _combinations.Add(new() { Id = 102, AttributesXml = string.Empty });

        await _service.SetOrderableCombinationsAsync(Product, [102]);
        (await _service.CanBeOrderedAsync(Product, string.Empty)).Should().BeTrue();
        (await _service.CanBeOrderedAsync(Product, SizeOf(11))).Should().BeFalse();

        await _service.SetOrderableCombinationsAsync(Product, [101]);
        (await _service.CanBeOrderedAsync(Product, string.Empty)).Should().BeFalse();
    }

    [Test]
    public async Task The_list_is_written_only_when_it_changes()
    {
        (await _service.SetOrderableCombinationsAsync(Product, null)).Should().BeFalse();
        (await _service.SetOrderableCombinationsAsync(Product, [101, 100])).Should().BeTrue();
        (await _service.SetOrderableCombinationsAsync(Product, [100, 101])).Should().BeFalse();
        _saves.Should().Be(1);

        (await _service.SetOrderableCombinationsAsync(Product, null)).Should().BeTrue();
        (await _service.GetOrderableCombinationIdsAsync(Product)).Should().BeNull();
    }
}
