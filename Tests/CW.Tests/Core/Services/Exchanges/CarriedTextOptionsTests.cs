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
    }
}
