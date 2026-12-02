using AwesomeAssertions;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Helpers;
using NUnit.Framework;

namespace CW.Tests.Core.Helpers;

/// <summary>
/// An option that only shows a text option (an "add a name" checkbox) follows the text the returned line carries: it is
/// set with the carried name, left unset without one, and never offered to the customer
/// </summary>
[TestFixture]
public class ExchangesHelperCarriedChoiceTests
{
    private const int PrintMappingId = 1;
    private const int AddNameMappingId = 2;
    private const int AddNameValueId = 21;
    private const int MessageMappingId = 3;

    private static Dictionary<int, TextOptionChoice> PrintShownByAddName() =>
        new() { [PrintMappingId] = new TextOptionChoice(AddNameMappingId, [AddNameValueId]) };

    [Test]
    public void A_carried_print_name_ticks_its_add_a_name_checkbox()
    {
        ExchangesHelper.FindCarriedChoices(new Dictionary<int, string> { [PrintMappingId] = "Jane Smith" }, PrintShownByAddName())
            .Should().BeEquivalentTo(new Dictionary<int, IList<int>> { [AddNameMappingId] = [AddNameValueId] });
    }

    [Test]
    public void Without_a_carried_print_name_the_checkbox_is_left_unset()
    {
        ExchangesHelper.FindCarriedChoices(new Dictionary<int, string>(), PrintShownByAddName()).Should().BeEmpty();
    }

    [Test]
    public void Text_carried_for_another_option_does_not_tick_the_checkbox()
    {
        ExchangesHelper.FindCarriedChoices(new Dictionary<int, string> { [MessageMappingId] = "Happy birthday" }, PrintShownByAddName())
            .Should().BeEmpty();
    }

    [Test]
    public void Two_text_options_shown_by_one_choice_give_it_the_values_of_both()
    {
        var choices = new Dictionary<int, TextOptionChoice>
        {
            [PrintMappingId] = new(AddNameMappingId, [AddNameValueId]),
            [MessageMappingId] = new(AddNameMappingId, [AddNameValueId, 22])
        };

        ExchangesHelper.FindCarriedChoices(new Dictionary<int, string> { [PrintMappingId] = "Jane", [MessageMappingId] = "Hi" }, choices)
            [AddNameMappingId].Should().BeEquivalentTo(new[] { AddNameValueId, 22 });
    }

    [Test]
    public void The_choice_mappings_are_the_options_text_options_depend_on()
    {
        ExchangesHelper.GetChoiceMappingIds(PrintShownByAddName()).Should().BeEquivalentTo(new[] { AddNameMappingId });
        ExchangesHelper.GetChoiceMappingIds(new Dictionary<int, TextOptionChoice>()).Should().BeEmpty();
    }

    [Test]
    public void A_missing_argument_is_refused()
    {
        FluentActions.Invoking(() => ExchangesHelper.FindCarriedChoices(null!, PrintShownByAddName())).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ExchangesHelper.FindCarriedChoices(new Dictionary<int, string>(), null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ExchangesHelper.GetChoiceMappingIds(null!)).Should().Throw<ArgumentNullException>();
    }
}
