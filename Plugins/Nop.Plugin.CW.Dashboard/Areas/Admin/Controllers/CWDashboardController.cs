using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Preferences;
using Nop.Plugin.CW.Dashboard.Services.Security;
using Nop.Plugin.CW.Dashboard.Settings;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Web.Areas.Admin.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Controllers;

/// <summary>
/// The dashboard page and its settings page.
/// </summary>
public class CWDashboardController : BaseAdminController
{
    #region Fields

    protected readonly IDashboardModelFactory _dashboardModelFactory;
    protected readonly IDashboardPreferenceService _dashboardPreferenceService;
    protected readonly IDashboardScopeService _dashboardScopeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;

    #endregion

    #region Ctor

    public CWDashboardController(IDashboardModelFactory dashboardModelFactory,
        IDashboardPreferenceService dashboardPreferenceService,
        IDashboardScopeService dashboardScopeService,
        ILocalizationService localizationService,
        INotificationService notificationService,
        ISettingService settingService,
        IStoreContext storeContext)
    {
        _dashboardModelFactory = dashboardModelFactory;
        _dashboardPreferenceService = dashboardPreferenceService;
        _dashboardScopeService = dashboardScopeService;
        _localizationService = localizationService;
        _notificationService = notificationService;
        _settingService = settingService;
        _storeContext = storeContext;
    }

    #endregion

    #region Dashboard

    /// <summary>
    /// The dashboard. A manager's store comes from their packname; <paramref name="storeId"/> is read only for a
    /// user allowed every store.
    /// </summary>
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Index(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        var scope = await _dashboardScopeService.GetScopeAsync(storeId);
        var model = await _dashboardModelFactory.PrepareDashboardModelAsync(scope, branchId, period);

        return View($"{DashboardDefaults.ViewsPath}/Index.cshtml", model);
    }

    /// <summary>
    /// One section's content, loaded by the page into its card. The store is decided again here exactly as for the
    /// page: a manager's posted store id is ignored.
    /// </summary>
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> Section(string section, int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        var scope = await _dashboardScopeService.GetScopeAsync(storeId);
        var prepared = await _dashboardModelFactory.PrepareSectionAsync(scope, section, branchId, period);

        if (prepared is not { } result)
            return NotFound();

        return PartialView(result.ViewPath, result.Model);
    }

    /// <summary>
    /// Records the current user's collapse, expand or hide of a section (AJAX).
    /// </summary>
    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> SaveSectionState(string section, DashboardUserSectionState state)
    {
        var saved = await _dashboardPreferenceService.SaveSectionStateAsync(section, state);

        return saved ? Json(new { success = true }) : BadRequest();
    }

    /// <summary>
    /// Brings back every section the current user hid, and returns to the dashboard with the same filters.
    /// </summary>
    [HttpPost]
    [CheckPermission([DashboardPermissionConfigManager.VIEW_OWN_STORE, DashboardPermissionConfigManager.VIEW_ALL_STORES])]
    public virtual async Task<IActionResult> ShowHiddenSections(int storeId = 0, int branchId = 0,
        DashboardPeriod period = DashboardPeriod.FinancialYearToDate)
    {
        await _dashboardPreferenceService.ShowHiddenSectionsAsync();

        return RedirectToAction(nameof(Index), new { storeId, branchId, period });
    }

    #endregion

    #region Settings

    [CheckPermission(DashboardPermissionConfigManager.CONFIGURE)]
    public virtual async Task<IActionResult> Settings()
    {
        var model = await _dashboardModelFactory.PrepareSettingsModelAsync();

        return View($"{DashboardDefaults.ViewsPath}/Settings.cshtml", model);
    }

    [HttpPost]
    [CheckPermission(DashboardPermissionConfigManager.CONFIGURE)]
    public virtual async Task<IActionResult> Settings(DashboardSettingsModel model)
    {
        // The validator trusted the posted scope; a page opened under another scope (changed since, in another tab)
        // is shown again under the current one rather than saved there
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        if (model.ActiveStoreScopeConfiguration != storeScope)
            return RedirectToAction(nameof(Settings));

        if (!ModelState.IsValid)
            return View($"{DashboardDefaults.ViewsPath}/Settings.cshtml", await _dashboardModelFactory.PrepareSettingsModelAsync(model));

        var settings = await _settingService.LoadSettingAsync<DashboardSettings>(storeScope);

        // Through the serializer's Read, so only known sections are stored, each once and in page order
        var posted = DashboardSectionSettingsSerializer.Write(model.Sections.Select(section => new DashboardSectionSetting
        {
            SystemName = section.SystemName,
            Enabled = section.Enabled,
            DefaultState = section.DefaultState
        }));
        settings.Sections = DashboardSectionSettingsSerializer.Write(DashboardSectionSettingsSerializer.Read(posted));
        settings.FinancialYearStartMonth = model.FinancialYearStartMonth;
        settings.DelayedOrderDays = model.DelayedOrderDays;

        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.Sections, model.Sections_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.FinancialYearStartMonth, model.FinancialYearStartMonth_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.DelayedOrderDays, model.DelayedOrderDays_OverrideForStore, storeScope, false);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Settings));
    }

    /// <summary>
    /// Puts the active scope's settings back to their defaults: a store loses its overrides (and so follows the
    /// all-stores settings); the all-stores scope takes the plugin's defaults. Other stores' overrides stay.
    /// </summary>
    [HttpPost]
    [CheckPermission(DashboardPermissionConfigManager.CONFIGURE)]
    public virtual async Task<IActionResult> RestoreDefaults()
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();

        if (storeScope > 0)
        {
            var settings = await _settingService.LoadSettingAsync<DashboardSettings>(storeScope);
            await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.Sections, false, storeScope, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.FinancialYearStartMonth, false, storeScope, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.DelayedOrderDays, false, storeScope, false);
        }
        else
        {
            var defaults = new DashboardSettings();
            await _settingService.SaveSettingAsync(defaults, x => x.Sections, 0, false);
            await _settingService.SaveSettingAsync(defaults, x => x.FinancialYearStartMonth, 0, false);
            await _settingService.SaveSettingAsync(defaults, x => x.DelayedOrderDays, 0, false);
        }

        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Settings.RestoreDefaults.Done"));

        return RedirectToAction(nameof(Settings));
    }

    #endregion
}
