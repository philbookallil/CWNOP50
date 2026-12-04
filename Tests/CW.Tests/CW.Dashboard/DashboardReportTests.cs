using AwesomeAssertions;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// Each dashboard section's *View report* opens one report, and a report is reachable from every section that leads
/// to it (a site bar opens the Orders report for its site). A grouped report's row carries its share and, for a
/// site, its spend per order; a subsidy row, what is left and the share used.
/// </summary>
[TestFixture]
public class DashboardReportTests
{
    #region Report names

    [TestCase(DashboardSectionNames.InvoicedSpend, DashboardReportNames.Orders)]
    [TestCase(DashboardSectionNames.MonthlySpend, DashboardReportNames.Orders)]
    [TestCase(DashboardSectionNames.LatestOrders, DashboardReportNames.Orders)]
    [TestCase(DashboardSectionNames.SpendByBranch, DashboardReportNames.Sites)]
    [TestCase(DashboardSectionNames.SpendByCategory, DashboardReportNames.Categories)]
    [TestCase(DashboardSectionNames.OpenOrders, DashboardReportNames.OpenOrders)]
    [TestCase(DashboardSectionNames.SubsidyOverview, DashboardReportNames.Subsidy)]
    public void A_section_opens_its_report(string section, string report)
    {
        DashboardReportNames.ForSection(section).Should().Be(report);
    }

    [Test]
    public void A_section_with_no_report_opens_none()
    {
        DashboardReportNames.ForSection(DashboardSectionNames.Employees).Should().BeNull();
    }

    [Test]
    public void Every_section_that_opens_a_report_makes_it_reachable()
    {
        foreach (var section in new[]
        {
            DashboardSectionNames.InvoicedSpend, DashboardSectionNames.MonthlySpend, DashboardSectionNames.LatestOrders,
            DashboardSectionNames.SpendByBranch, DashboardSectionNames.SpendByCategory, DashboardSectionNames.OpenOrders,
            DashboardSectionNames.SubsidyOverview
        })
            DashboardReportNames.Sections[DashboardReportNames.ForSection(section)].Should().Contain(section);
    }

    [Test]
    public void A_site_bar_reaches_the_Orders_report()
    {
        DashboardReportNames.Sections[DashboardReportNames.Orders].Should().Contain(DashboardSectionNames.SpendByBranch);
    }

    [Test]
    public void The_attention_bar_reaches_the_Open_orders_report_by_its_own_link()
    {
        DashboardReportNames.ForSection(DashboardSectionNames.AttentionBar).Should().BeNull();
        DashboardReportNames.Sections[DashboardReportNames.OpenOrders].Should().Contain(DashboardSectionNames.AttentionBar);
    }

    [Test]
    public void Only_the_Subsidy_overview_reaches_the_Subsidy_report()
    {
        DashboardReportNames.Sections[DashboardReportNames.Subsidy].Should().Equal(DashboardSectionNames.SubsidyOverview);
    }

    #endregion

    #region Rows

    [Test]
    public void A_row_share_is_of_the_report_spend_to_one_decimal()
    {
        new DashboardSiteRow { Spend = 1440.60m, TotalSpend = 3989.88m }.Share.Should().Be(36.1m);
        new DashboardCategoryRow { Spend = 1m, TotalSpend = 8m }.Share.Should().Be(12.5m);
    }

    [Test]
    public void A_report_with_no_spend_gives_every_row_no_share()
    {
        new DashboardProductRow { Spend = 0, TotalSpend = 0 }.Share.Should().Be(0);
    }

    [Test]
    public void A_site_average_order_is_its_spend_per_order()
    {
        new DashboardSiteRow { Spend = 100m, Orders = 3 }.AverageOrder.Should().Be(33.33m);
        new DashboardSiteRow { Spend = 100m, Orders = 0 }.AverageOrder.Should().Be(0);
    }

    [Test]
    public void A_subsidy_row_gives_what_is_left_and_the_share_used_to_one_decimal()
    {
        var row = new DashboardSubsidyRow { Allocated = 300m, Used = 112.5m };

        row.Remaining.Should().Be(187.5m);
        row.PercentUsed.Should().Be(37.5m);
    }

    [Test]
    public void A_subsidy_row_with_no_credit_given_has_no_share_used()
    {
        new DashboardSubsidyRow { Allocated = 0, Used = 0 }.PercentUsed.Should().BeNull();
    }

    [Test]
    public void A_subsidy_row_used_beyond_its_credit_shows_more_than_all()
    {
        new DashboardSubsidyRow { Allocated = 100m, Used = 120m }.PercentUsed.Should().Be(120m);
    }

    #endregion
}
