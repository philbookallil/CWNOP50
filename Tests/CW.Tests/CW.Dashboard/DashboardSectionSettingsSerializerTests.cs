using AwesomeAssertions;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// The stored section table is read onto the list of known sections: each known section once, in page order, the
/// stored row where there is one and the default otherwise.
/// </summary>
[TestFixture]
public class DashboardSectionSettingsSerializerTests
{
    private static readonly IList<string> PageOrder = DashboardSectionNames.Defaults.Select(row => row.SystemName).ToList();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("{\"SystemName\":\"Employees\"}")]
    public void Nothing_readable_gives_the_defaults(string? stored)
    {
        DashboardSectionSettingsSerializer.Read(stored!).Should().Equal(DashboardSectionNames.Defaults);
    }

    [Test]
    public void A_stored_row_replaces_its_default_and_the_rest_keep_theirs()
    {
        var rows = DashboardSectionSettingsSerializer.Read(
            "[{\"SystemName\":\"Employees\",\"Enabled\":false,\"DefaultState\":\"Collapse\"}]");

        rows.Select(row => row.SystemName).Should().Equal(PageOrder);
        rows.Single(row => row.SystemName == DashboardSectionNames.Employees)
            .Should().Be(new DashboardSectionSetting { SystemName = "Employees", Enabled = false, DefaultState = DashboardSectionState.Collapse });
        rows.Where(row => row.SystemName != DashboardSectionNames.Employees)
            .Should().Equal(DashboardSectionNames.Defaults.Where(row => row.SystemName != DashboardSectionNames.Employees));
    }

    [Test]
    public void Unknown_sections_are_dropped_and_page_order_is_kept()
    {
        var rows = DashboardSectionSettingsSerializer.Read(
            "[{\"SystemName\":\"Vending\",\"Enabled\":true,\"DefaultState\":\"Expand\"}," +
            "{\"SystemName\":\"LatestOrders\",\"Enabled\":true,\"DefaultState\":\"Collapse\"}," +
            "{\"SystemName\":\"InvoicedSpend\",\"Enabled\":false,\"DefaultState\":\"Expand\"}]");

        rows.Select(row => row.SystemName).Should().Equal(PageOrder);
        rows[0].Enabled.Should().BeFalse();
        rows[^1].DefaultState.Should().Be(DashboardSectionState.Collapse);
    }

    [Test]
    public void Names_match_whatever_their_case_and_take_the_known_spelling()
    {
        var rows = DashboardSectionSettingsSerializer.Read(
            "[{\"SystemName\":\"latestorders\",\"Enabled\":false,\"DefaultState\":\"Expand\"}]");

        rows[^1].Should().Be(new DashboardSectionSetting { SystemName = "LatestOrders", Enabled = false, DefaultState = DashboardSectionState.Expand });
    }

    [Test]
    public void A_row_with_an_unknown_state_keeps_the_default()
    {
        var rows = DashboardSectionSettingsSerializer.Read(
            "[{\"SystemName\":\"Employees\",\"Enabled\":false,\"DefaultState\":99}]");

        rows.Should().Equal(DashboardSectionNames.Defaults);
    }

    [Test]
    public void What_is_written_reads_back_the_same()
    {
        var rows = DashboardSectionNames.Defaults
            .Select(row => row with { Enabled = !row.Enabled, DefaultState = DashboardSectionState.UserMayHide })
            .ToList();

        DashboardSectionSettingsSerializer.Read(DashboardSectionSettingsSerializer.Write(rows)).Should().Equal(rows);
    }
}
