using AwesomeAssertions;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Periods;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// The dashboard's periods are local dates: the start day inclusive, the day after the last exclusive. The financial
/// year starts in July unless the store's settings say otherwise.
/// </summary>
[TestFixture]
public class DashboardPeriodCalculatorTests
{
    #region Utilities

    private static DashboardPeriodRange Range(DashboardPeriod period, int year, int month, int day, int fyStart = 7) =>
        DashboardPeriodCalculator.GetRange(period, new DateTime(year, month, day), fyStart);

    private static readonly TimeZoneInfo Sydney = TimeZoneInfo.FindSystemTimeZoneById(
        OperatingSystem.IsWindows() ? "AUS Eastern Standard Time" : "Australia/Sydney");

    #endregion

    #region Financial year

    [Test]
    public void Financial_year_to_date_after_July_starts_this_July()
    {
        var range = Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19);

        range.Start.Should().Be(new DateTime(2026, 7, 1));
        range.End.Should().Be(new DateTime(2026, 11, 20));
    }

    [Test]
    public void Financial_year_to_date_before_July_starts_last_July()
    {
        Range(DashboardPeriod.FinancialYearToDate, 2026, 3, 5).Start.Should().Be(new DateTime(2025, 7, 1));
    }

    [Test]
    public void Financial_year_to_date_on_its_first_day_is_that_day()
    {
        var range = Range(DashboardPeriod.FinancialYearToDate, 2026, 7, 1);

        range.Start.Should().Be(new DateTime(2026, 7, 1));
        range.End.Should().Be(new DateTime(2026, 7, 2));
    }

    [Test]
    public void Previous_financial_year_is_the_whole_year_before()
    {
        var range = Range(DashboardPeriod.PreviousFinancialYear, 2026, 11, 19);

        range.Start.Should().Be(new DateTime(2025, 7, 1));
        range.End.Should().Be(new DateTime(2026, 7, 1));
        range.Months.Should().HaveCount(12);
    }

    [Test]
    public void Financial_year_follows_the_configured_start_month()
    {
        Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19, fyStart: 1).Start.Should().Be(new DateTime(2026, 1, 1));
        Range(DashboardPeriod.FinancialYearToDate, 2026, 3, 31, fyStart: 4).Start.Should().Be(new DateTime(2025, 4, 1));
    }

    [TestCase(0)]
    [TestCase(13)]
    public void An_invalid_start_month_reads_as_July(int fyStart)
    {
        Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19, fyStart).Start.Should().Be(new DateTime(2026, 7, 1));
    }

    #endregion

    #region Months

    [Test]
    public void This_month_runs_from_the_first_to_today()
    {
        var range = Range(DashboardPeriod.ThisMonth, 2026, 11, 19);

        range.Start.Should().Be(new DateTime(2026, 11, 1));
        range.End.Should().Be(new DateTime(2026, 11, 20));
        range.Months.Should().Equal(new DateTime(2026, 11, 1));
    }

    [Test]
    public void Last_12_months_are_eleven_whole_months_and_this_one()
    {
        var range = Range(DashboardPeriod.Last12Months, 2026, 11, 19);

        range.Start.Should().Be(new DateTime(2025, 12, 1));
        range.Months.Should().HaveCount(12);
        range.Months[^1].Should().Be(new DateTime(2026, 11, 1));
    }

    [Test]
    public void Months_list_every_month_the_period_touches()
    {
        Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19).Months.Should().Equal(
            new DateTime(2026, 7, 1), new DateTime(2026, 8, 1), new DateTime(2026, 9, 1),
            new DateTime(2026, 10, 1), new DateTime(2026, 11, 1));
    }

    [Test]
    public void The_time_of_day_is_ignored()
    {
        DashboardPeriodCalculator.GetRange(DashboardPeriod.ThisMonth, new DateTime(2026, 11, 19, 23, 59, 0), 7)
            .End.Should().Be(new DateTime(2026, 11, 20));
    }

    #endregion

    #region Month

    [Test]
    public void A_month_inside_the_period_is_that_whole_month()
    {
        var range = DashboardPeriodCalculator.NarrowToMonth(Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19), new DateTime(2026, 8, 15));

        range.Start.Should().Be(new DateTime(2026, 8, 1));
        range.End.Should().Be(new DateTime(2026, 9, 1));
    }

    [Test]
    public void The_current_month_ends_where_the_period_ends()
    {
        var range = DashboardPeriodCalculator.NarrowToMonth(Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19), new DateTime(2026, 11, 1));

        range.Start.Should().Be(new DateTime(2026, 11, 1));
        range.End.Should().Be(new DateTime(2026, 11, 20));
    }

    [TestCase(2026, 6)]
    [TestCase(2026, 12)]
    public void A_month_outside_the_period_selects_nothing(int year, int month)
    {
        var range = DashboardPeriodCalculator.NarrowToMonth(Range(DashboardPeriod.FinancialYearToDate, 2026, 11, 19), new DateTime(year, month, 1));

        range.End.Should().Be(range.Start);
    }

    #endregion

    #region UTC

    [Test]
    public void Local_midnight_converts_with_the_zone_offset_of_that_date()
    {
        // 1 July is winter in Sydney (UTC+10); 1 January is summer time (UTC+11)
        DashboardPeriodCalculator.ToUtc(new DateTime(2026, 7, 1), Sydney).Should().Be(new DateTime(2026, 6, 30, 14, 0, 0));
        DashboardPeriodCalculator.ToUtc(new DateTime(2026, 1, 1), Sydney).Should().Be(new DateTime(2025, 12, 31, 13, 0, 0));
    }

    [Test]
    public void A_time_skipped_by_daylight_saving_moves_forward_an_hour()
    {
        // Sydney skips 2:00–3:00 on 4 October 2026; 2:30 is read as 3:30 (UTC+11)
        DashboardPeriodCalculator.ToUtc(new DateTime(2026, 10, 4, 2, 30, 0), Sydney)
            .Should().Be(new DateTime(2026, 10, 3, 16, 30, 0));
    }

    #endregion
}
