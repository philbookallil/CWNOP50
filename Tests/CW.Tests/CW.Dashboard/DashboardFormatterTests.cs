using System.Globalization;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Localization;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// A breakdown keeps its largest named slices and folds the rest, and the spend with no site or category, into one
/// "Other" slice at the end, so the slices still add up to the total.
/// </summary>
[TestFixture]
public class DashboardFormatterTests
{
    #region Utilities

    private static DashboardFormatter Formatter()
    {
        var currencies = new Mock<ICurrencyService>();
        currencies.Setup(c => c.GetCurrencyByIdAsync(It.IsAny<int>())).ReturnsAsync(new Currency { CurrencyCode = "AUD" });

        var prices = new Mock<IPriceFormatter>();
        prices.Setup(p => p.FormatPriceAsync(It.IsAny<decimal>(), true, "AUD", false, It.IsAny<int>()))
            .ReturnsAsync((decimal price, bool _, string _, bool _, int _) => price.ToString("0.00", CultureInfo.InvariantCulture));

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(w => w.GetWorkingLanguageAsync()).ReturnsAsync(new Language { Id = 1 });

        return new DashboardFormatter(new CurrencySettings { PrimaryStoreCurrencyId = 1 }, currencies.Object, prices.Object, workContext.Object);
    }

    private static DashboardShare Share(int? id, string name, decimal amount) => new() { Id = id, Name = name, Amount = amount };

    #endregion

    [Test]
    public async Task Largest_slices_are_kept_in_order_and_the_rest_folds_into_Other()
    {
        var chart = await Formatter().PrepareShareChartAsync(
        [
            Share(1, "Brisbane", 50), Share(2, "Gold Coast", 30), Share(3, "Toowoomba", 10),
            Share(4, "Cairns", 6), Share(null, null!, 4)
        ], top: 2, otherName: "Other");

        chart.Items.Select(item => (item.Name, item.Amount, item.IsOther)).Should().Equal(
            ("Brisbane", 50m, false), ("Gold Coast", 30m, false), ("Other", 20m, true));
        chart.FormattedTotal.Should().Be("100.00");
    }

    [Test]
    public async Task Each_slice_keeps_its_id_for_the_reports_and_Other_has_none()
    {
        var chart = await Formatter().PrepareShareChartAsync(
            [Share(7, "Brisbane", 50), Share(8, "Cairns", 30), Share(null, null!, 20)], top: 1, otherName: "Other");

        chart.Items.Select(item => item.Id).Should().Equal(7, null);
    }

    [Test]
    public async Task Percentages_are_of_the_total_and_bars_of_the_largest_slice()
    {
        var chart = await Formatter().PrepareShareChartAsync(
            [Share(1, "A", 60), Share(2, "B", 30), Share(3, "C", 10)], top: 5, otherName: "Other");

        chart.Items.Select(item => item.Percent).Should().Equal(60, 30, 10);
        chart.Items.Select(item => item.BarPercent).Should().Equal(100m, 50m, 16.7m);
    }

    [Test]
    public async Task A_given_total_is_shown_and_shares_stay_of_the_slices()
    {
        // Slices rounded one by one add up to 100.01; the period's total is 100.00
        var chart = await Formatter().PrepareShareChartAsync(
            [Share(1, "A", 66.67m), Share(2, "B", 33.34m)], top: 5, otherName: "Other", total: 100.00m);

        chart.FormattedTotal.Should().Be("100.00");
        chart.Items.Select(item => item.Percent).Should().Equal(67, 33);
    }

    [Test]
    public async Task No_Other_slice_when_nothing_is_left_over()
    {
        var chart = await Formatter().PrepareShareChartAsync(
            [Share(1, "A", 60), Share(2, "B", 40)], top: 5, otherName: "Other");

        chart.Items.Should().HaveCount(2);
        chart.Items.Should().NotContain(item => item.IsOther);
    }

    [Test]
    public async Task Spend_with_no_name_alone_is_one_Other_slice()
    {
        var chart = await Formatter().PrepareShareChartAsync([Share(null, null!, 25)], top: 4, otherName: "Other");

        chart.Items.Should().ContainSingle().Which.Should().Match<Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections.DashboardShareItemModel>(
            item => item.IsOther && item.Amount == 25 && item.Percent == 100);
    }

    [Test]
    public async Task No_spend_gives_no_slices()
    {
        (await Formatter().PrepareShareChartAsync([], top: 4, otherName: "Other")).HasData.Should().BeFalse();
    }

    [Test]
    public void Month_labels_carry_the_year_only_when_the_months_span_two()
    {
        var culture = CultureInfo.GetCultureInfo("en-AU");

        DashboardMonthLabels.For([new() { Year = 2026, Month = 7 }, new() { Year = 2026, Month = 8 }], culture)
            .Should().Equal("Jul", "Aug");
        DashboardMonthLabels.For([new() { Year = 2025, Month = 12 }, new() { Year = 2026, Month = 1 }], culture)
            .Should().Equal("Dec 25", "Jan 26");
    }
}
