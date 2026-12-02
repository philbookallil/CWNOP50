using Nop.Core.Domain.ScheduleTasks;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Infrastructure;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Services.ScheduleTasks;

namespace Nop.Plugin.Integration.Odoo;

/// <summary>
/// Entry point for the Odoo Integration plugin.
/// </summary>
public class OdooIntegrationPlugin : BasePlugin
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

    #endregion

    #region Ctor

    public OdooIntegrationPlugin(
        ISettingService settingService,
        ILocalizationService localizationService,
        IScheduleTaskService scheduleTaskService,
        IWebHelper webHelper)
    {
        _settingService = settingService;
        _localizationService = localizationService;
        _scheduleTaskService = scheduleTaskService;
        _webHelper = webHelper;
    }

    #endregion

    #region Utilities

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
    public override string GetConfigurationPageUrl()
        => $"{_webHelper.GetStoreLocation()}Admin/{OdooConstants.AdminController}/Configure";

    /// <inheritdoc />
    public override async Task InstallAsync()
    {
        // Persist default (empty) settings so the settings page has a record to load
        await _settingService.SaveSettingAsync(new OdooSettings(), storeId: 0);

        await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

        await InstallScheduleTaskAsync();

        await base.InstallAsync();
    }

    /// <summary>
    /// Update plugin; a version containing <c>DATA</c> reinstalls the locale resources.
    /// </summary>
    /// <param name="currentVersion">Current version of plugin</param>
    /// <param name="targetVersion">New version of plugin</param>
    public override async Task UpdateAsync(string currentVersion, string targetVersion)
    {
        if (targetVersion.Contains("DATA"))
        {
            await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

            // The resources were first installed under "Plugins.Integration.Odoo"; nothing reads that prefix any more
            await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.PreviousPrefix);
            await _localizationService.DeleteLocaleResourcesAsync(RemovedResources.ToList());

            foreach (var name in RemovedSettings)
                if (await _settingService.GetSettingAsync(name) is { } setting)
                    await _settingService.DeleteSettingAsync(setting);
        }

        await InstallScheduleTaskAsync();

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <inheritdoc />
    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<OdooSettings>();

        await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.Prefix);

        if (await _scheduleTaskService.GetTaskByTypeAsync(SendOdooOrdersTask.TypeName) is { } task)
            await _scheduleTaskService.DeleteTaskAsync(task);

        await base.UninstallAsync();
    }

    #endregion
}
