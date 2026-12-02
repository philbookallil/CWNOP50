using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// How the product sync shows a print name for what Odoo asks, and where it finds the extra Odoo charges for an optional
/// one
/// </summary>
[TestFixture]
public class PrintNameChoiceTests
{
    [Test]
    public void A_required_print_name_is_a_required_text_box_and_no_checkbox()
    {
        ProductSyncService.GetPrintNameShape(PrintNameRequirement.Required, hasChoiceAttribute: true).Should().Be((true, true, false));
        ProductSyncService.GetPrintNameShape(PrintNameRequirement.Required, hasChoiceAttribute: false).Should().Be((true, true, false));
    }

    [Test]
    public void An_optional_print_name_is_a_checkbox_and_a_text_box_required_once_ticked()
    {
        ProductSyncService.GetPrintNameShape(PrintNameRequirement.Optional, hasChoiceAttribute: true).Should().Be((true, true, true));
    }

    [Test]
    public void Without_an_add_a_name_attribute_an_optional_print_name_is_a_free_text_box()
    {
        ProductSyncService.GetPrintNameShape(PrintNameRequirement.Optional, hasChoiceAttribute: false).Should().Be((true, false, false));
    }

    [TestCase("none")]
    [TestCase("something new")]
    public void No_print_name_or_an_unknown_one_is_neither(string odooValue)
    {
        ProductSyncService.GetPrintNameShape(ProductSyncService.ParsePrintNameRequirement(odooValue), hasChoiceAttribute: true)
            .Should().Be((false, false, false));
    }

    private static ProductTemplateAttributeValueResponse Value(int id, int attributeId, string name, double priceExtra, bool active = true) =>
        new() { Id = id, Name = name, PriceExtra = priceExtra, PtavActive = active, Attribute = new Many2One { Id = attributeId, Name = "attribute" } };

    [Test]
    public void A_deactivated_print_name_value_is_not_taken()
    {
        ProductSyncService.FindPrintNameValue([Value(90, 9, "Old Name", 5, active: false), Value(97, 9, "Add Name", 7.5)], [9])!
            .Id.Should().Be(97, "Odoo keeps a removed value, deactivated, with its old price");
        ProductSyncService.FindPrintNameValue([Value(90, 9, "Old Name", 5, active: false)], [9]).Should().BeNull();
    }

    [Test]
    public void The_print_name_value_is_the_one_of_odoos_print_name_attribute()
    {
        var values = new[] { Value(92, 2, "S", 0), Value(97, 9, "Add Name", 7.5), Value(91, 3, "Navy", 0) };

        var found = ProductSyncService.FindPrintNameValue(values, [9]);

        found.Should().NotBeNull();
        found!.Name.Should().Be("Add Name");
        found.PriceExtra.Should().Be(7.5);
    }

    [Test]
    public void Of_several_print_name_values_the_lowest_id_is_taken()
    {
        ProductSyncService.FindPrintNameValue([Value(98, 9, "Second", 2), Value(97, 9, "Add Name", 7.5)], [9])!.Id.Should().Be(97);
    }

    [Test]
    public void A_template_without_a_print_name_value_has_none()
    {
        ProductSyncService.FindPrintNameValue([Value(92, 2, "S", 0), new ProductTemplateAttributeValueResponse { Id = 5 }], [9]).Should().BeNull();
        ProductSyncService.FindPrintNameValue(null!, [9]).Should().BeNull();
    }
}
