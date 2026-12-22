using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Helpers;
using NUnit.Framework;

namespace CW.Tests.Core.Helpers;

/// <summary>
/// The rules of the order's PO number that need no database.
/// </summary>
[TestFixture]
public class OrderPONumberHelperTests
{
    //the customer has typed nothing yet: the box follows the packname
    [TestCase(null, null, "A1", true, "A1")]
    [TestCase("A1", "A1", "B2", true, "B2")]
    [TestCase("", "A1", "B2", true, "B2")]
    //several packnames, or one without a number: what was filled in goes, and comes back later
    [TestCase("A1", "A1", null, true, "")]
    [TestCase(null, "", "A1", true, "A1")]
    //nothing to do
    [TestCase("A1", "A1", "A1", false, "A1")]
    [TestCase(null, null, null, false, "")]
    //typed by the customer: kept whatever the packname
    [TestCase("MINE", null, "A1", false, "MINE")]
    [TestCase("MINE", "A1", "B2", false, "MINE")]
    [TestCase("MINE", "A1", null, false, "MINE")]
    //emptied by the customer: not filled in again for the same number, not even after other packnames came and went
    [TestCase("", "A1", "A1", false, "")]
    [TestCase("", "A1", null, false, "")]
    public void The_box_follows_the_packname_until_the_customer_types(string? saved, string? last, string? packName, bool change, string expected)
        => OrderPONumberHelper.DecidePrefill(saved, last, packName).Should().Be((change, expected));

    [TestCase(AttributeControlType.TextBox, false, null, true)]
    [TestCase(AttributeControlType.TextBox, false, "", true)]
    [TestCase(AttributeControlType.MultilineTextbox, false, null, false)]
    [TestCase(AttributeControlType.DropdownList, false, null, false)]
    [TestCase(AttributeControlType.TextBox, true, null, false)]
    [TestCase(AttributeControlType.TextBox, false, "<Attributes/>", false)]
    public void Only_a_text_box_shown_on_every_order_can_hold_it(AttributeControlType type, bool shippableOnly, string? condition, bool usable)
        => OrderPONumberHelper.IsUsable(new CheckoutAttribute { AttributeControlType = type, ShippableProductRequired = shippableOnly, ConditionAttributeXml = condition })
            .Should().Be(usable);

    [Test]
    public void No_attribute_cannot_hold_it() => OrderPONumberHelper.IsUsable(null).Should().BeFalse();

    [TestCase(null, null)]
    [TestCase("   ", null)]
    [TestCase("\u0001", null)]
    [TestCase(" PO 12 ", "PO 12")]
    [TestCase("PO\r\n12\u0001", "PO12")]
    public void A_number_is_kept_trimmed_and_without_what_XML_cannot_hold(string? typed, string? kept)
        => OrderPONumberHelper.Normalize(typed).Should().Be(kept);

    [Test]
    public void Half_a_character_pair_is_dropped() => OrderPONumberHelper.Normalize("PO" + (char)0xD800).Should().Be("PO");

    [TestCase(null, null, 1, true)]
    [TestCase(null, null, 255, true)]
    [TestCase(null, null, 256, false)]
    [TestCase(4, 6, 3, false)]
    [TestCase(4, 6, 4, true)]
    [TestCase(4, 6, 6, true)]
    [TestCase(4, 6, 7, false)]
    [TestCase(null, 500, 256, false)]
    public void The_length_is_the_attributes_and_never_over_255(int? min, int? max, int length, bool valid)
        => OrderPONumberHelper.HasValidLength(new CheckoutAttribute { ValidationMinLength = min, ValidationMaxLength = max }, new string('9', length))
            .Should().Be(valid);

    [TestCase(null, null, "PO number: 7")]
    [TestCase("Gift wrapping: No", null, "Gift wrapping: No<br />PO number: 7")]
    [TestCase("PO number: 5<br />Gift wrapping: No", "5", "PO number: 7<br />Gift wrapping: No")]
    //written under the attribute's name of the time, or in another language
    [TestCase("Gift wrapping: No<br />Pedido: 5", "5", "Gift wrapping: No<br />PO number: 7")]
    //two rows end with the old number: neither is touched
    [TestCase("Phone: 5<br />Pedido: 5", "5", "Phone: 5<br />Pedido: 5<br />PO number: 7")]
    public void Only_the_numbers_own_row_of_the_description_changes(string? description, string? old, string expected)
        => OrderPONumberHelper.ReplaceDescriptionRow(description, "PO number", old, "7").Should().Be(expected);

    [Test]
    public void The_row_is_encoded_as_nop_encodes_it()
    {
        var description = OrderPONumberHelper.ReplaceDescriptionRow(null, "PO & ref", null, "<b>1</b>");

        description.Should().Be("PO &amp; ref: &lt;b&gt;1&lt;/b&gt;");
        OrderPONumberHelper.ReplaceDescriptionRow(description, "PO & ref", "<b>1</b>", "2").Should().Be("PO &amp; ref: 2");
    }
}
