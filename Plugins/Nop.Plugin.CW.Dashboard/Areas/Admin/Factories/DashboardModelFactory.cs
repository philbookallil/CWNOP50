using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Core;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models;
using Nop.Plugin.CW.Dashboard.Services.Preferences;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Settings;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories;

/// <summary>
/// Prepares the dashboard's admin models.
/// </summary>
public class DashboardModelFactory : IDashboardModelFactory
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IDashboardPreferenceService _preferenceService;
    protected readonly IEnumerable<IDashboardSection> _sections;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;
    protected readonly IStoreService _storeService;

    #endregion

    #region Ctor

    public DashboardModelFactory(IBranchService branchService,
        ILocalizationService localizationService,
        IDashboardPreferenceService preferenceService,
        IEnumerable<IDashboardSection> sections,
        ISettingService settingService,
        IStoreContext storeContext,
        IStoreService storeService)
    {
        _branchService = branchService;
        _localizationService = localizationService;
        _preferenceService = preferenceService;
        _sections = sections;
        _settingService = settingService;
        _storeContext = storeContext;
        _storeService = storeService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The title of a section, from its locale resource.
    /// </summary>
    protected virtual Task<string> GetSectionTitleAsync(string systemName) =>
        _localizationService.GetResourceAsync(DashboardSectionNames.TitleResourceKey(systemName));

    /// <summary>
    /// The options of an enum, each labelled by the resource <c>{prefix}.{name}</c>.
    /// </summary>
    protected virtual async Task<IList<SelectListItem>> PrepareEnumItemsAsync<TEnum>(string prefix, TEnum? selected = null)
        where TEnum : struct, Enum
    {
        var items = new List<SelectListItem>();

        foreach (var value in Enum.GetValues<TEnum>())
        {
            items.Add(new SelectListItem
            {
                Value = value.ToString(),
                Text = await _localizationService.GetResourceAsync($"{prefix}.{value}"),
                Selected = selected.HasValue && value.Equals(selected.Value)
            });
        }

        return items;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<IList<(DashboardSectionSetting Row, IDashboardSection Section)>> GetShownSectionsAsync(DashboardQuery query)
    {
        var settings = await _settingService.LoadSettingAsync<DashboardSettings>(query.StoreId);
        var shown = new List<(DashboardSectionSetting, IDashboardSection)>();

        foreach (var row in DashboardSectionSettingsSerializer.Read(settings.Sections).Where(row => row.Enabled))
        {
            var section = _sections.FirstOrDefault(section => section.SystemName == row.SystemName);
            if (section != null && await section.IsAvailableAsync(query))
                shown.Add((row, section));
        }

        return shown;
    }

    /// <inheritdoc />
    public virtual async Task PrepareFiltersAsync(DashboardFilterModel model, DashboardScope scope, int branchId, DashboardPeriod period)
    {
        model.HasStore = scope.HasStore;
        model.CanPickStore = scope.CanPickStore;
        model.StoreId = scope.StoreId;
        model.Period = Enum.IsDefined(period) ? period : DashboardPeriod.FinancialYearToDate;

        if (!scope.HasStore)
            return;

        if (scope.CanPickStore)
        {
            model.AvailableStores = (await _storeService.GetAllStoresAsync())
                .Select(store => new SelectListItem(store.Name, store.Id.ToString(), store.Id == scope.StoreId))
                .ToList();
        }

        var branches = (await _branchService.GetAllBranchesByStoreIdAsync(scope.StoreId))
            .OrderBy(branch => branch.Name)
            .ToList();
        model.BranchId = branches.Any(branch => branch.Id == branchId) ? branchId : 0;
        model.AvailableBranches.Add(new SelectListItem(
            await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Filter.Branch.All"), "0"));
        foreach (var branch in branches)
            model.AvailableBranches.Add(new SelectListItem(branch.Name, branch.Id.ToString(), branch.Id == model.BranchId));

        model.AvailablePeriods = await PrepareEnumItemsAsync<DashboardPeriod>($"{DashboardDefaults.LocalePrefix}.Period", model.Period);
    }

    /// <inheritdoc />
    public virtual async Task<DashboardModel> PrepareDashboardModelAsync(DashboardScope scope, int branchId, DashboardPeriod period)
    {
        var model = new DashboardModel();
        await PrepareFiltersAsync(model, scope, branchId, period);

        if (!scope.HasStore)
            return model;

        var query = new DashboardQuery(scope.StoreId, model.BranchId, model.Period);
        var choices = await _preferenceService.GetSectionStatesAsync();
        foreach (var (row, _) in await GetShownSectionsAsync(query))
        {
            var view = DashboardSectionView.Resolve(row.DefaultState,
                choices.TryGetValue(row.SystemName, out var choice) ? choice : null);
            if (view.Hidden)
            {
                model.HiddenSectionCount++;
                continue;
            }

            model.Sections.Add(new DashboardSectionModel
            {
                SystemName = row.SystemName,
                Title = await GetSectionTitleAsync(row.SystemName),
                Collapsed = view.Collapsed,
                CanCollapse = view.CanCollapse,
                CanHide = view.CanHide,
                ReportAction = DashboardReportNames.ForSection(row.SystemName)
            });
        }

        return model;
    }

    /// <inheritdoc />
    public virtual async Task<(string ViewPath, object Model)?> PrepareSectionAsync(DashboardScope scope, string systemName,
        int branchId, DashboardPeriod period)
    {
        if (!scope.HasStore)
            return null;

        // The same branch and period the page normalised: a branch of another store reads as every branch
        var branches = await _branchService.GetAllBranchesByStoreIdAsync(scope.StoreId);
        var query = new DashboardQuery(scope.StoreId,
            branches.Any(branch => branch.Id == branchId) ? branchId : 0,
            Enum.IsDefined(period) ? period : DashboardPeriod.FinancialYearToDate);

        var section = (await GetShownSectionsAsync(query))
            .Select(shown => shown.Section)
            .FirstOrDefault(section => section.SystemName.Equals(systemName, StringComparison.OrdinalIgnoreCase));

        return section == null ? null : (section.ViewPath, await section.PrepareModelAsync(query));
    }

    /// <inheritdoc />
    public virtual async Task<DashboardSettingsModel> PrepareSettingsModelAsync(DashboardSettingsModel model = null)
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        var settings = await _settingService.LoadSettingAsync<DashboardSettings>(storeScope);

        if (model == null)
        {
            model = new DashboardSettingsModel
            {
                FinancialYearStartMonth = settings.FinancialYearStartMonth,
                DelayedOrderDays = settings.DelayedOrderDays,
                Sections = DashboardSectionSettingsSerializer.Read(settings.Sections)
                    .Select(row => new DashboardSectionSettingModel
                    {
                        SystemName = row.SystemName,
                        Enabled = row.Enabled,
                        DefaultState = row.DefaultState
                    })
                    .ToList()
            };

            if (storeScope > 0)
            {
                model.Sections_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.Sections, storeScope);
                model.FinancialYearStartMonth_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.FinancialYearStartMonth, storeScope);
                model.DelayedOrderDays_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.DelayedOrderDays, storeScope);
            }
        }

        model.ActiveStoreScopeConfiguration = storeScope;

        foreach (var section in model.Sections)
            section.Title = await GetSectionTitleAsync(section.SystemName);

        // No option marked: each row's select takes its own value from the model
        model.AvailableStates = await PrepareEnumItemsAsync<DashboardSectionState>($"{DashboardDefaults.LocalePrefix}.State");

        var monthNames = CultureInfo.CurrentUICulture.DateTimeFormat.MonthNames;
        model.AvailableMonths = Enumerable.Range(1, 12)
            .Select(month => new SelectListItem(monthNames[month - 1], month.ToString()))
            .ToList();

        return model;
    }

    #endregion
}
