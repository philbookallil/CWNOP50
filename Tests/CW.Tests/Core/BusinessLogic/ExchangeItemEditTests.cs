using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Products;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Services.Catalog;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.BusinessLogic;

/// <summary>
/// Changing a pending exchange's options from My Returns changes the options posted and keeps the others; an option
/// that takes no values (a print name) takes the returned line's text again
/// </summary>
[TestFixture]
public class ExchangeItemEditTests
{
    private const int SizeMappingId = 1;
    private const int ColourMappingId = 2;
    private const int PrintMappingId = 3;
    private const int AddNameMappingId = 4;
    private const int AddNameValueId = 41;
    private const int ReturnedOrderItemId = 100;

    private ExchangesLogic _logic = null!;
    private ReturnReplacementItem _replacement = null!;
    private ReturnReplacementItem? _saved;
    private Mock<IExchangeService> _exchangeService = null!;

    [SetUp]
    public void SetUp()
    {
        //the replacement is size M (11) in red (21)
        _replacement = new ReturnReplacementItem { Id = 3, ProductId = 50, AttributesXml = "1:11;2:21;" };
        _saved = null;

        _exchangeService = new Mock<IExchangeService>();
        _exchangeService.Setup(service => service.GetReplacementItemAsync(7)).ReturnsAsync(_replacement);
        _exchangeService.Setup(service => service.UpdateReplacementItemAsync(It.IsAny<ReturnReplacementItem>()))
            .Callback((ReturnReplacementItem item) => _saved = item)
            .Returns(Task.CompletedTask);
        //the returned line carries no text unless a test says so
        _exchangeService.Setup(service => service.GetCarriedTextOptionsAsync(It.IsAny<OrderItem>(), It.IsAny<IList<ProductAttributeMapping>>()))
            .ReturnsAsync(new Dictionary<int, string>());
        //the print name shows whatever is chosen unless a test says so
        _exchangeService.Setup(service => service.GetTextOptionChoicesAsync(It.IsAny<IList<ProductAttributeMapping>>()))
            .ReturnsAsync(new Dictionary<int, TextOptionChoice>());

        var productService = new Mock<IProductService>();
        productService.Setup(service => service.GetProductByIdAsync(50)).ReturnsAsync(new Product { Id = 50 });

        var mappings = new List<ProductAttributeMapping>
        {
            new() { Id = SizeMappingId, ProductId = 50 },
            new() { Id = ColourMappingId, ProductId = 50 },
            new() { Id = PrintMappingId, ProductId = 50, AttributeControlType = AttributeControlType.TextBox },
            new() { Id = AddNameMappingId, ProductId = 50, AttributeControlType = AttributeControlType.Checkboxes }
        };
        var attributeService = new Mock<IProductAttributeService>();
        attributeService.Setup(service => service.GetProductAttributeMappingsByProductIdAsync(50)).ReturnsAsync(mappings);
        attributeService.Setup(service => service.GetProductAttributeValuesAsync(SizeMappingId))
            .ReturnsAsync(new List<ProductAttributeValue> { new() { Id = 11 }, new() { Id = 12 } });
        attributeService.Setup(service => service.GetProductAttributeValuesAsync(ColourMappingId))
            .ReturnsAsync(new List<ProductAttributeValue> { new() { Id = 21 }, new() { Id = 22 } });
        attributeService.Setup(service => service.GetProductAttributeValuesAsync(PrintMappingId))
            .ReturnsAsync(new List<ProductAttributeValue>());
        attributeService.Setup(service => service.GetProductAttributeValuesAsync(AddNameMappingId))
            .ReturnsAsync(new List<ProductAttributeValue> { new() { Id = AddNameValueId } });

        //a stand-in for nop's attribute XML: "mapping:value;" per option
        var parser = new Mock<IProductAttributeParser>();
        parser.Setup(p => p.ParseValues(It.IsAny<string>(), It.IsAny<int>()))
            .Returns((string xml, int mappingId) => (xml ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split(':')).Where(pair => pair[0] == mappingId.ToString()).Select(pair => pair[1]).ToList());
        parser.Setup(p => p.AddProductAttribute(It.IsAny<string>(), It.IsAny<ProductAttributeMapping>(), It.IsAny<string>(), null))
            .Returns((string xml, ProductAttributeMapping mapping, string value, int? _) => $"{xml}{mapping.Id}:{value};");

        var formatter = new Mock<IProductAttributeFormatter>();
        formatter.Setup(f => f.FormatAttributesAsync(It.IsAny<Product>(), It.IsAny<string>())).ReturnsAsync("formatted");

        //the exchange's returned order line
        var orderService = new Mock<IOrderService>();
        orderService.Setup(service => service.GetOrderItemByIdAsync(ReturnedOrderItemId))
            .ReturnsAsync(new OrderItem { Id = ReturnedOrderItemId, ProductId = 50, AttributesXml = "1:11;2:21;3:Jane Smith;" });

        _logic = TestObject.Create<ExchangesLogic>();
        TestObject.Set(_logic, "_exchangeService", _exchangeService.Object);
        TestObject.Set(_logic, "_productService", productService.Object);
        TestObject.Set(_logic, "_productAttributeService", attributeService.Object);
        TestObject.Set(_logic, "_productAttributeParser", parser.Object);
        TestObject.Set(_logic, "_productAttributeFormatter", formatter.Object);
        TestObject.Set(_logic, "_orderService", orderService.Object);
    }

    private void CarryPrintName(string text) =>
        _exchangeService.Setup(service => service.GetCarriedTextOptionsAsync(
                It.Is<OrderItem>(item => item.Id == ReturnedOrderItemId), It.IsAny<IList<ProductAttributeMapping>>()))
            .ReturnsAsync(new Dictionary<int, string> { [PrintMappingId] = text });

    [Test]
    public async Task A_changed_colour_keeps_the_size()
    {
        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7 },
            [new SelectedProductAttribute { AttributeId = ColourMappingId, AttributeValueId = 22 }]);

        _saved.Should().NotBeNull();
        _saved!.AttributesXml.Should().Be("1:11;2:22;", "the size the customer did not post stays M");
    }

    [Test]
    public async Task Both_options_changed_are_both_saved()
    {
        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7 },
        [
            new SelectedProductAttribute { AttributeId = SizeMappingId, AttributeValueId = 12 },
            new SelectedProductAttribute { AttributeId = ColourMappingId, AttributeValueId = 22 }
        ]);

        _saved!.AttributesXml.Should().Be("1:12;2:22;");
    }

    [Test]
    public async Task A_carried_print_name_is_written_back_after_an_edit()
    {
        //an exchange registered before the carry: its replacement has no print name yet
        CarryPrintName("Jane Smith");

        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7, ReturnedOrderItemId = ReturnedOrderItemId },
            [new SelectedProductAttribute { AttributeId = ColourMappingId, AttributeValueId = 22 }]);

        _saved!.AttributesXml.Should().Be("1:11;2:22;3:Jane Smith;");
    }

    [Test]
    public async Task A_print_name_of_digits_is_kept_as_text_and_written_once()
    {
        //"1234" parses as a value id in the current options, but a text box has no such value
        _replacement.AttributesXml = "1:11;2:21;3:1234;";
        CarryPrintName("1234");

        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7, ReturnedOrderItemId = ReturnedOrderItemId },
            [new SelectedProductAttribute { AttributeId = SizeMappingId, AttributeValueId = 12 }]);

        _saved!.AttributesXml.Should().Be("1:12;2:21;3:1234;");
    }

    [Test]
    public async Task A_print_name_posted_as_a_value_is_not_saved()
    {
        //the edit form never posts a text box; a forged post finds no value and the returned line's text wins
        CarryPrintName("Jane Smith");

        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7, ReturnedOrderItemId = ReturnedOrderItemId },
            [new SelectedProductAttribute { AttributeId = PrintMappingId, AttributeValueId = 99 }]);

        _saved!.AttributesXml.Should().Be("1:11;2:21;3:Jane Smith;");
    }

    private void ShowPrintNameByAddName() =>
        _exchangeService.Setup(service => service.GetTextOptionChoicesAsync(It.IsAny<IList<ProductAttributeMapping>>()))
            .ReturnsAsync(new Dictionary<int, TextOptionChoice> { [PrintMappingId] = new(AddNameMappingId, [AddNameValueId]) });

    [Test]
    public async Task A_carried_print_name_ticks_the_add_a_name_checkbox_that_shows_it()
    {
        ShowPrintNameByAddName();
        CarryPrintName("Jane Smith");

        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7, ReturnedOrderItemId = ReturnedOrderItemId },
            [new SelectedProductAttribute { AttributeId = SizeMappingId, AttributeValueId = 12 }]);

        _saved!.AttributesXml.Should().Be("1:12;2:21;3:Jane Smith;4:41;");
    }

    [Test]
    public async Task Without_a_carried_print_name_the_add_a_name_checkbox_is_cleared_and_a_posted_one_ignored()
    {
        ShowPrintNameByAddName();
        _replacement.AttributesXml = "1:11;2:21;4:41;";

        await _logic.ModifyExchangedItemDetailsAsync(new ReturnRequestItem { Id = 7, ReturnedOrderItemId = ReturnedOrderItemId },
            [new SelectedProductAttribute { AttributeId = AddNameMappingId, AttributeValueId = AddNameValueId }]);

        _saved!.AttributesXml.Should().Be("1:11;2:21;", "the checkbox would charge for a name the replacement does not carry");
    }
}
