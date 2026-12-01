using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.CW.Core.Helpers;
using NUnit.Framework;

namespace CW.Tests.Core.Helpers;

/// <summary>
/// The text a returned order line carries over to its replacement: an option that takes no values (a print name)
/// takes what the returned line has for an option of the same product attribute
/// </summary>
[TestFixture]
public class ExchangesHelperCarriedTextTests
{
    #region Utilities

    private const int PrintAttributeId = 40;
    private const int MessageAttributeId = 41;
    private const int SizeAttributeId = 42;

    private static ProductAttributeMapping Mapping(int id, int productAttributeId, AttributeControlType controlType = AttributeControlType.TextBox) =>
        new() { Id = id, ProductAttributeId = productAttributeId, AttributeControlType = controlType };

    /// <summary>
    /// The returned line's values, by mapping id; a mapping not listed has none
    /// </summary>
    private static Func<int, IList<string>> Values(Dictionary<int, string[]> values) =>
        mappingId => values.TryGetValue(mappingId, out var found) ? found : [];

    #endregion

    [Test]
    public void A_same_style_print_name_is_carried_to_the_same_mapping()
    {
        var print = Mapping(1, PrintAttributeId);

        ExchangesHelper.FindCarriedTextOptions([print], Values(new() { [1] = ["Jane Smith"] }), [print])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [1] = "Jane Smith" });
    }

    [Test]
    public void A_different_style_print_name_is_carried_to_the_mapping_of_the_same_attribute()
    {
        ExchangesHelper.FindCarriedTextOptions([Mapping(1, PrintAttributeId)], Values(new() { [1] = ["Jane Smith"] }),
                [Mapping(2, SizeAttributeId, AttributeControlType.DropdownList), Mapping(3, PrintAttributeId)])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [3] = "Jane Smith" });
    }

    [Test]
    public void Another_attributes_text_is_not_carried()
    {
        ExchangesHelper.FindCarriedTextOptions([Mapping(1, MessageAttributeId)], Values(new() { [1] = ["Happy birthday"] }),
                [Mapping(3, PrintAttributeId)])
            .Should().BeEmpty();
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Blank_text_is_not_carried(string text)
    {
        var print = Mapping(1, PrintAttributeId);

        ExchangesHelper.FindCarriedTextOptions([print], Values(new() { [1] = [text] }), [print])
            .Should().BeEmpty();
    }

    [Test]
    public void A_returned_line_without_the_option_carries_nothing()
    {
        var print = Mapping(1, PrintAttributeId);

        ExchangesHelper.FindCarriedTextOptions([print], Values(new()), [print]).Should().BeEmpty();
    }

    [Test]
    public void A_null_list_of_values_carries_nothing()
    {
        var print = Mapping(1, PrintAttributeId);

        ExchangesHelper.FindCarriedTextOptions([print], _ => null!, [print]).Should().BeEmpty();
    }

    [Test]
    public void A_returned_dropdown_value_is_never_carried_into_a_text_box()
    {
        ExchangesHelper.FindCarriedTextOptions([Mapping(1, PrintAttributeId, AttributeControlType.DropdownList)], Values(new() { [1] = ["17"] }),
                [Mapping(3, PrintAttributeId)])
            .Should().BeEmpty("a dropdown's value is a value id, not text");
    }

    [Test]
    public void A_replacement_dropdown_never_receives_text()
    {
        ExchangesHelper.FindCarriedTextOptions([Mapping(1, PrintAttributeId)], Values(new() { [1] = ["Jane Smith"] }),
                [Mapping(3, PrintAttributeId, AttributeControlType.DropdownList)])
            .Should().BeEmpty();
    }

    [TestCase(AttributeControlType.MultilineTextbox)]
    [TestCase(AttributeControlType.Datepicker)]
    [TestCase(AttributeControlType.FileUpload)]
    public void Every_option_that_takes_no_values_is_carried(AttributeControlType controlType)
    {
        var option = Mapping(1, PrintAttributeId, controlType);

        ExchangesHelper.FindCarriedTextOptions([option], Values(new() { [1] = ["entered"] }), [option])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [1] = "entered" });
    }

    [Test]
    public void A_multi_line_text_is_carried_whole()
    {
        var returned = Mapping(1, PrintAttributeId, AttributeControlType.MultilineTextbox);
        var replacement = Mapping(3, PrintAttributeId, AttributeControlType.MultilineTextbox);

        ExchangesHelper.FindCarriedTextOptions([returned], Values(new() { [1] = ["Jane\nSmith"] }), [replacement])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [3] = "Jane\nSmith" });
    }

    [Test]
    public void Of_several_values_the_first_is_carried()
    {
        var print = Mapping(1, PrintAttributeId);

        ExchangesHelper.FindCarriedTextOptions([print], Values(new() { [1] = ["Jane", "John"] }), [print])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [1] = "Jane" });
    }

    [Test]
    public void Two_returned_options_of_one_attribute_carry_the_first_with_text()
    {
        ExchangesHelper.FindCarriedTextOptions([Mapping(1, PrintAttributeId), Mapping(2, PrintAttributeId)],
                Values(new() { [1] = [" "], [2] = ["Jane Smith"] }), [Mapping(3, PrintAttributeId)])
            .Should().BeEquivalentTo(new Dictionary<int, string> { [3] = "Jane Smith" });
    }

    [Test]
    public void Nothing_returned_carries_nothing()
    {
        ExchangesHelper.FindCarriedTextOptions([], Values(new()), [Mapping(3, PrintAttributeId)]).Should().BeEmpty();
    }

    [Test]
    public void A_missing_argument_is_refused()
    {
        var print = Mapping(1, PrintAttributeId);

        FluentActions.Invoking(() => ExchangesHelper.FindCarriedTextOptions(null!, Values(new()), [print])).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ExchangesHelper.FindCarriedTextOptions([print], null!, [print])).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ExchangesHelper.FindCarriedTextOptions([print], Values(new()), null!)).Should().Throw<ArgumentNullException>();
    }
}
