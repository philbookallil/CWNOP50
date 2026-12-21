using Nop.Core.Domain.Cms;
using Nop.Core.Domain.ScheduleTasks;
using Nop.Plugin.Integration.Odoo.Components;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Infrastructure;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Cms;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Plugins;
using Nop.Services.ScheduleTasks;
using Nop.Web.Framework.Infrastructure;

namespace Nop.Plugin.Integration.Odoo;

/// <summary>
/// Entry point for the Odoo Integration plugin. Also a widget plugin, hidden from the widget list: it draws the Odoo
/// card of the admin and storefront order pages and the Odoo badges of the admin order lists.
/// </summary>
public class OdooIntegrationPlugin : BasePlugin, IWidgetPlugin
{
    #region Fields

    /// <summary>
    /// Resources and settings an earlier version installed that nothing reads any more; the update deletes them.
    /// </summary>
    protected static readonly string[] RemovedResources =
    {
        $"{OdooLocaleResources.Prefix}.Fields.DeliveryProductCode",
        $"{OdooLocaleResources.Prefix}.Fields.DeliveryProductCode.Hint",
        $"{OdooLocaleResources.Prefix}.Orders.CancelConfirm"
    };

    protected static readonly string[] RemovedSettings =
    {
        // The Orders page lists every order; the start date that limited it is gone with its setting
        "odoosettings.ordersyncstartdateutc",
        // Odoo adds the shipping line on its own freight-fee product
        "odoosettings.deliveryproductcode"
    };

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IScheduleTaskService _scheduleTaskService;
    protected readonly IWebHelper _webHelper;
    protected readonly WidgetSettings _widgetSettings;
    protected readonly IOdooApiKeyProtector _apiKeyProtector;
    protected readonly ILogger _logger;

    #endregion

    #region Ctor

    public OdooIntegrationPlugin(
        ISettingService settingService,
        ILocalizationService localizationService,
        IScheduleTaskService scheduleTaskService,
        IWebHelper webHelper,
        WidgetSettings widgetSettings,
        IOdooApiKeyProtector apiKeyProtector,
        ILogger logger)
    {
        _settingService = settingService;
        _localizationService = localizationService;
        _scheduleTaskService = scheduleTaskService;
        _webHelper = webHelper;
        _widgetSettings = widgetSettings;
        _apiKeyProtector = apiKeyProtector;
        _logger = logger;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Makes the plugin an active widget, unless it is one: without it nop draws none of the Odoo cards and badges.
    /// </summary>
    protected async Task ActivateWidgetAsync()
    {
        if (_widgetSettings.ActiveWidgetSystemNames.Contains(OdooConstants.SystemName))
            return;

        _widgetSettings.ActiveWidgetSystemNames.Add(OdooConstants.SystemName);
        await _settingService.SaveSettingAsync(_widgetSettings);
    }

    /// <summary>
    /// Adds the scheduled order send, unless it is there.
    /// </summary>
    protected async Task InstallScheduleTaskAsync()
    {
        if (await _scheduleTaskService.GetTaskByTypeAsync(SendOdooOrdersTask.TypeName) != null)
            return;

        await _scheduleTaskService.InsertTaskAsync(new ScheduleTask
        {
            Name = SendOdooOrdersTask.TaskName,
            Seconds = SendOdooOrdersTask.Seconds,
            Type = SendOdooOrdersTask.TypeName,
            Enabled = true,
            LastEnabledUtc = DateTime.UtcNow,
            StopOnError = false
        });
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public bool HideInWidgetList => true;

    /// <inheritdoc />
    public Task<IList<string>> GetWidgetZonesAsync() => Task.FromResult<IList<string>>(new List<string>
    {
        AdminWidgetZones.OrderDetailsBlock,
        PublicWidgetZones.OrderDetailsPageBeforeproducts,
        AdminWidgetZones.OrderListButtons,
        AdminWidgetZones.CustomerDetailsButtons
    });

    /// <inheritdoc />
    public Type GetWidgetViewComponent(string widgetZone)
    {
        if (widgetZone == AdminWidgetZones.OrderDetailsBlock)
            return typeof(OdooOrderStatusAdminViewComponent);

        if (widgetZone == PublicWidgetZones.OrderDetailsPageBeforeproducts)
            return typeof(OdooOrderStatusViewComponent);

        if (widgetZone == AdminWidgetZones.OrderListButtons || widgetZone == AdminWidgetZones.CustomerDetailsButtons)
            return typeof(OdooOrderListBadgesViewComponent);

        return null;
    }

    /// <inheritdoc />
    public override string GetConfigurationPageUrl()
        => $"{_webHelper.GetStoreLocation()}Admin/{OdooConstants.AdminController}/Configure";

    /// <inheritdoc />
    public override async Task InstallAsync()
    {
        // Persist default (empty) settings so the settings page has a record to load
        await _settingService.SaveSettingAsync(new OdooSettings(), storeId: 0);

        await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

        await InstallScheduleTaskAsync();
        await ActivateWidgetAsync();

        await base.InstallAsync();
    }

    /// <summary>
    /// Update plugin; a version containing <c>DATA</c> reinstalls the locale resources.
    /// </summary>
    /// <param name="currentVersion">Current version of plugin</param>
    /// <param name="targetVersion">New version of plugin</param>
    public override async Task UpdateAsync(string currentVersion, string targetVersion)
    {
        // An API key still stored in plain text by an earlier version is protected, and the plain row deleted
        await OdooPlainApiKey.ProtectAsync(_settingService, _apiKeyProtector, _logger);

        if (targetVersion.Contains("DATA"))
        {
            await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

            // The resources were first installed under "Plugins.Integration.Odoo"; nothing reads that prefix any more
            await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.PreviousPrefix);
            await _localizationService.DeleteLocaleResourcesAsync(RemovedResources.ToList());

            foreach (var name in RemovedSettings)
                if (await _settingService.GetSettingAsync(name) is { } setting)
                    await _settingService.DeleteSettingAsync(setting);

            // A site installed before the courier table has no row for it; a missing row reads as empty all the same
            var emptyCourierTable = new OdooSettings { CourierTrackingUrls = string.Empty };
            if (!await _settingService.SettingExistsAsync(emptyCourierTable, s => s.CourierTrackingUrls))
                await _settingService.SaveSettingAsync(emptyCourierTable, s => s.CourierTrackingUrls);

            // A missing row already reads as the default; saved so the settings list shows it
            var deliveredDays = new OdooSettings();
            if (!await _settingService.SettingExistsAsync(deliveredDays, s => s.MarkDeliveredAfterDays))
                await _settingService.SaveSettingAsync(deliveredDays, s => s.MarkDeliveredAfterDays);
        }

        await InstallScheduleTaskAsync();
        await ActivateWidgetAsync();

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <inheritdoc />
    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<OdooSettings>();

        // Deleted by property name above, which no longer matches the row of a key never protected
        await OdooPlainApiKey.DeleteRowsAsync(_settingService);

        if (_widgetSettings.ActiveWidgetSystemNames.Remove(OdooConstants.SystemName))
            await _settingService.SaveSettingAsync(_widgetSettings);

        await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.Prefix);

        if (await _scheduleTaskService.GetTaskByTypeAsync(SendOdooOrdersTask.TypeName) is { } task)
            await _scheduleTaskService.DeleteTaskAsync(task);

        await base.UninstallAsync();
    }

    #endregion
}
