using AwesomeAssertions;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Preferences;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// The store's rule decides what a user may do with a section; the user's last choice decides how it starts within
/// that. A stored choice is read for known sections and defined states only.
/// </summary>
[TestFixture]
public class DashboardPreferenceTests
{
    #region Resolve

    [TestCase(null)]
    [TestCase(DashboardUserSectionState.Collapsed)]
    [TestCase(DashboardUserSectionState.Hidden)]
    public void Always_show_ignores_every_choice(DashboardUserSectionState? choice)
    {
        DashboardSectionView.Resolve(DashboardSectionState.AlwaysShow, choice)
            .Should().Be(new DashboardSectionView(false, false, false, false));
    }

    [Test]
    public void Without_a_choice_the_rule_decides()
    {
        DashboardSectionView.Resolve(DashboardSectionState.Expand, null).Should().Be(new DashboardSectionView(false, false, true, false));
        DashboardSectionView.Resolve(DashboardSectionState.Collapse, null).Should().Be(new DashboardSectionView(false, true, true, false));
        DashboardSectionView.Resolve(DashboardSectionState.UserMayHide, null).Should().Be(new DashboardSectionView(false, false, true, true));
    }

    [Test]
    public void The_user_collapse_or_expand_wins_over_the_default()
    {
        DashboardSectionView.Resolve(DashboardSectionState.Expand, DashboardUserSectionState.Collapsed).Collapsed.Should().BeTrue();
        DashboardSectionView.Resolve(DashboardSectionState.Collapse, DashboardUserSectionState.Expanded).Collapsed.Should().BeFalse();
        DashboardSectionView.Resolve(DashboardSectionState.UserMayHide, DashboardUserSectionState.Collapsed)
            .Should().Be(new DashboardSectionView(false, true, true, true));
    }

    [Test]
    public void Hidden_holds_only_where_the_rule_lets_users_hide()
    {
        DashboardSectionView.Resolve(DashboardSectionState.UserMayHide, DashboardUserSectionState.Hidden).Hidden.Should().BeTrue();

        // The store took the hide option away since: the section shows again with its default state
        DashboardSectionView.Resolve(DashboardSectionState.Expand, DashboardUserSectionState.Hidden)
            .Should().Be(new DashboardSectionView(false, false, true, false));
        DashboardSectionView.Resolve(DashboardSectionState.Collapse, DashboardUserSectionState.Hidden)
            .Should().Be(new DashboardSectionView(false, true, true, false));
    }

    #endregion

    #region Stored value

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    public void Nothing_readable_is_no_choices(string? stored)
    {
        DashboardPreferenceService.Read(stored!).Should().BeEmpty();
    }

    [Test]
    public void Unknown_sections_and_states_are_dropped_and_names_take_the_known_spelling()
    {
        var states = DashboardPreferenceService.Read(
            "{\"latestorders\":\"Hidden\",\"Vending\":\"Collapsed\",\"Employees\":99,\"MonthlySpend\":\"Collapsed\"}");

        states.Should().HaveCount(2);
        states.Keys.Should().BeEquivalentTo("LatestOrders", "MonthlySpend");
        states["LatestOrders"].Should().Be(DashboardUserSectionState.Hidden);
    }

    [Test]
    public void What_is_written_reads_back_the_same()
    {
        var states = new Dictionary<string, DashboardUserSectionState>
        {
            [DashboardSectionNames.SpendByBranch] = DashboardUserSectionState.Collapsed,
            [DashboardSectionNames.LatestOrders] = DashboardUserSectionState.Hidden
        };

        DashboardPreferenceService.Read(DashboardPreferenceService.Write(states)).Should().BeEquivalentTo(states);
    }

    #endregion
}
