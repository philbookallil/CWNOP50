using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Services.Catalog;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Exchanges;

/// <summary>
/// The service the picker, the server check, the replacement builder and the edit ask for the text a returned order
/// line carries over: it reads the returned product's options and the line's values
/// </summary>
[TestFixture]
public class CarriedTextOptionsTests
{
    private const int ReturnedProductId = 50;

    private ExchangeService _service = null!;
    private Mock<IProductAttributeService> _attributeService = null!;
    private Mock<IProductAttributeParser> _parser = null!;

    [SetUp]
    public void SetUp()
    {
        _attributeService = new Mock<IProductAttributeService>();
        _attributeService.Setup(service => service.GetProductAttributeMappingsByProductIdAsync(ReturnedProductId))
            .ReturnsAsync(new List<ProductAttributeMapping>
            {
                new() { Id = 1, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox },
                new() { Id = 2, ProductAttributeId = 42, AttributeControlType = AttributeControlType.DropdownList }
            });

        _parser = new Mock<IProductAttributeParser>();
        _parser.Setup(parser => parser.ParseValues("<returned/>", 1)).Returns(new List<string> { "Jane Smith" });
        _parser.Setup(parser => parser.ParseValues("<returned/>", 2)).Returns(new List<string> { "17" });

        _service = TestObject.Create<ExchangeService>();
        TestObject.Set(_service, "_productAttributeService", _attributeService.Object);
        TestObject.Set(_service, "_productAttributeParser", _parser.Object);
    }

    [Test]
    public async Task The_returned_lines_text_goes_to_the_replacement_option_of_the_same_attribute()
    {
        var returned = new OrderItem { Id = 100, ProductId = ReturnedProductId, AttributesXml = "<returned/>" };
        IList<ProductAttributeMapping> replacement =
        [
            new() { Id = 7, ProductAttributeId = 42, AttributeControlType = AttributeControlType.DropdownList },
            new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox }
        ];

        (await _service.GetCarriedTextOptionsAsync(returned, replacement))
            .Should().BeEquivalentTo(new Dictionary<int, string> { [8] = "Jane Smith" });
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task A_returned_line_without_options_carries_nothing_and_reads_nothing(string? attributesXml)
    {
        var returned = new OrderItem { Id = 100, ProductId = ReturnedProductId, AttributesXml = attributesXml };

        (await _service.GetCarriedTextOptionsAsync(returned, [new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox }]))
            .Should().BeEmpty();

        _attributeService.Verify(service => service.GetProductAttributeMappingsByProductIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_missing_argument_is_refused()
    {
        await FluentActions.Awaiting(() => _service.GetCarriedTextOptionsAsync(null!, [])).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _service.GetCarriedTextOptionsAsync(new OrderItem(), null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _service.GetTextOptionChoicesAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Test]
    public async Task A_text_option_shown_by_a_checkbox_of_the_product_gets_that_checkbox_and_its_value()
    {
        var addName = new ProductAttributeMapping { Id = 9, ProductAttributeId = 44, AttributeControlType = AttributeControlType.Checkboxes };
        IList<ProductAttributeMapping> replacement =
        [
            new() { Id = 7, ProductAttributeId = 42, AttributeControlType = AttributeControlType.DropdownList },
            new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox, ConditionAttributeXml = "<shown-by-9/>" },
            addName
        ];
        _parser.Setup(parser => parser.ParseProductAttributeMappingsAsync("<shown-by-9/>")).ReturnsAsync(new List<ProductAttributeMapping> { addName });
        _parser.Setup(parser => parser.ParseValues("<shown-by-9/>", 9)).Returns(new List<string> { "91" });

        var choices = await _service.GetTextOptionChoicesAsync(replacement);

        choices.Should().ContainSingle().Which.Key.Should().Be(8);
        choices[8].ChoiceMappingId.Should().Be(9);
        choices[8].ValueIds.Should().Equal(91);
    }

    [Test]
    public async Task A_condition_naming_another_products_option_or_no_value_gives_no_choice()
    {
        IList<ProductAttributeMapping> replacement =
        [
            new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox, ConditionAttributeXml = "<other-product/>" },
            new() { Id = 10, ProductAttributeId = 41, AttributeControlType = AttributeControlType.TextBox, ConditionAttributeXml = "<nothing-selected/>" },
            new() { Id = 9, ProductAttributeId = 44, AttributeControlType = AttributeControlType.Checkboxes }
        ];
        _parser.Setup(parser => parser.ParseProductAttributeMappingsAsync("<other-product/>"))
            .ReturnsAsync(new List<ProductAttributeMapping> { new() { Id = 500, ProductAttributeId = 44 } });
        _parser.Setup(parser => parser.ParseProductAttributeMappingsAsync("<nothing-selected/>"))
            .ReturnsAsync(new List<ProductAttributeMapping> { new() { Id = 9, ProductAttributeId = 44 } });
        _parser.Setup(parser => parser.ParseValues("<nothing-selected/>", 9)).Returns(new List<string>());

        (await _service.GetTextOptionChoicesAsync(replacement)).Should().BeEmpty();
    }

    [Test]
    public async Task A_text_option_shown_by_a_size_gives_no_choice()
    {
        //the size stays the customer's to pick; only a checkbox is set by the carried text
        var size = new ProductAttributeMapping { Id = 7, ProductAttributeId = 42, AttributeControlType = AttributeControlType.DropdownList };
        IList<ProductAttributeMapping> replacement =
        [
            size,
            new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox, ConditionAttributeXml = "<shown-by-7/>" }
        ];
        _parser.Setup(parser => parser.ParseProductAttributeMappingsAsync("<shown-by-7/>")).ReturnsAsync(new List<ProductAttributeMapping> { size });
        _parser.Setup(parser => parser.ParseValues("<shown-by-7/>", 7)).Returns(new List<string> { "71" });

        (await _service.GetTextOptionChoicesAsync(replacement)).Should().BeEmpty();
    }

    [Test]
    public async Task An_option_with_values_or_without_a_condition_is_not_read()
    {
        IList<ProductAttributeMapping> replacement =
        [
            new() { Id = 7, ProductAttributeId = 42, AttributeControlType = AttributeControlType.DropdownList, ConditionAttributeXml = "<shown-by-9/>" },
            new() { Id = 8, ProductAttributeId = 40, AttributeControlType = AttributeControlType.TextBox }
        ];

        (await _service.GetTextOptionChoicesAsync(replacement)).Should().BeEmpty();

        _parser.Verify(parser => parser.ParseProductAttributeMappingsAsync(It.IsAny<string>()), Times.Never);
    }
}
