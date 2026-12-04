using System.Globalization;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// Spend per month of the period: one series, every month on the axis.
/// </summary>
public class MonthlySpendSection : IDashboardSection
{
    protected readonly IDashboardFormatter _formatter;
    protected readonly IDashboardQueryService _queryService;

    public MonthlySpendSection(IDashboardFormatter formatter, IDashboardQueryService queryService)
    {
        _formatter = formatter;
        _queryService = queryService;
    }

    public string SystemName => DashboardSectionNames.MonthlySpend;

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_MonthlySpend.cshtml";

    public Task<bool> IsAvailableAsync(DashboardQuery query) => Task.FromResult(true);

    public async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var months = await _queryService.GetMonthlySpendAsync(query);

        var model = new DashboardMonthlySpendModel
        {
            Labels = DashboardMonthLabels.For(months, CultureInfo.CurrentUICulture),
            Values = months.Select(month => month.Amount).ToList(),
            MonthKeys = months.Select(month => $"{month.Year:0000}-{month.Month:00}").ToList(),
            HasData = months.Any(month => month.Amount != 0)
        };
        foreach (var month in months)
            model.FormattedValues.Add(await _formatter.MoneyAsync(month.Amount));

        return model;
    }
}

/// <summary>
/// A breakdown of the period's spend, its largest slices kept and the rest folded into "Other".
/// </summary>
public abstract class DashboardShareSection : IDashboardSection
{
    protected readonly IDashboardFormatter _formatter;
    protected readonly ILocalizationService _localizationService;
    protected readonly IDashboardQueryService _queryService;

    protected DashboardShareSection(IDashboardFormatter formatter, ILocalizationService localizationService,
        IDashboardQueryService queryService)
    {
        _formatter = formatter;
        _localizationService = localizationService;
        _queryService = queryService;
    }

    public abstract string SystemName { get; }

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_{SystemName}.cshtml";

    public Task<bool> IsAvailableAsync(DashboardQuery query) => Task.FromResult(true);

    /// <summary>
    /// How many named slices are kept before the rest folds into "Other".
    /// </summary>
    protected abstract int Top { get; }

    protected abstract Task<IList<DashboardShare>> GetSharesAsync(DashboardQuery query);

    /// <remarks>
    /// The total shown is the period's spend, the same figure as the Invoiced spend tile (both cached). The sum of
    /// the slices can be a cent off it: each slice is rounded to cents on its own.
    /// </remarks>
    public async Task<object> PrepareModelAsync(DashboardQuery query) =>
        await _formatter.PrepareShareChartAsync(await GetSharesAsync(query), Top,
            await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Share.Other"),
            (await _queryService.GetTotalsAsync(query)).Spend);
}

/// <summary>
/// Spend per site (branch): the four largest and "Other".
/// </summary>
public class SpendByBranchSection : DashboardShareSection
{
    public SpendByBranchSection(IDashboardFormatter formatter, ILocalizationService localizationService,
        IDashboardQueryService queryService) : base(formatter, localizationService, queryService)
    {
    }

    public override string SystemName => DashboardSectionNames.SpendByBranch;

    protected override int Top => 4;

    protected override Task<IList<DashboardShare>> GetSharesAsync(DashboardQuery query) =>
        _queryService.GetSpendByBranchAsync(query);
}

/// <summary>
/// Spend per top-level category: the five largest and "Other". Five named slices and a grey "Other" keep the
/// doughnut inside the validated categorical order (blue, orange, aqua, yellow, magenta).
/// </summary>
public class SpendByCategorySection : DashboardShareSection
{
    public SpendByCategorySection(IDashboardFormatter formatter, ILocalizationService localizationService,
        IDashboardQueryService queryService) : base(formatter, localizationService, queryService)
    {
    }

    public override string SystemName => DashboardSectionNames.SpendByCategory;

    protected override int Top => 5;

    protected override Task<IList<DashboardShare>> GetSharesAsync(DashboardQuery query) =>
        _queryService.GetSpendByCategoryAsync(query);
}
