using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// Subsidy credit given, used and remaining in the current ordering periods. Shown only while Subsidy is on for
/// the store.
/// </summary>
public class SubsidyOverviewSection : IDashboardSection
{
    protected readonly IDashboardFormatter _formatter;
    protected readonly IDashboardQueryService _queryService;

    public SubsidyOverviewSection(IDashboardFormatter formatter, IDashboardQueryService queryService)
    {
        _formatter = formatter;
        _queryService = queryService;
    }

    public string SystemName => DashboardSectionNames.SubsidyOverview;

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_SubsidyOverview.cshtml";

    public async Task<bool> IsAvailableAsync(DashboardQuery query) =>
        await _queryService.GetSubsidyOverviewAsync(query) != null;

    public async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var overview = await _queryService.GetSubsidyOverviewAsync(query) ?? new DashboardSubsidyOverview();

        return new DashboardSubsidyModel
        {
            HasData = overview.Allocated != 0 || overview.Used != 0,
            Allocated = await _formatter.MoneyAsync(overview.Allocated),
            Used = await _formatter.MoneyAsync(overview.Used),
            Remaining = await _formatter.MoneyAsync(overview.Remaining),
            PercentUsed = overview.Allocated > 0
                ? (int)Math.Clamp(Math.Round(overview.Used * 100 / overview.Allocated, MidpointRounding.AwayFromZero), 0, 100)
                : 0,
            PackNames = overview.PackNames
        };
    }
}
