using Nop.Plugin.CW.Dashboard.Infrastructure;
using Nop.Plugin.CW.Dashboard.Settings;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Plugins;

namespace Nop.Plugin.CW.Dashboard;

/// <summary>
/// Entry point of the CW Dashboard plugin.
/// </summary>
public class DashboardPlugin : BasePlugin
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly ISettingService _settingService;
    protected readonly IWebHelper _webHelper;

    #endregion

    #region Ctor

    public DashboardPlugin(ILocalizationService localizationService,
        ISettingService settingService,
        IWebHelper webHelper)
    {
        _localizationService = localizationService;
        _settingService = settingService;
        _webHelper = webHelper;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public override string GetConfigurationPageUrl()
        => $"{_webHelper.GetStoreLocation()}Admin/{DashboardDefaults.AdminController}/Settings";

    /// <inheritdoc />
    public override async Task InstallAsync()
    {
        // The all-stores defaults; Sections stays empty, which reads as every section's default
        await _settingService.SaveSettingAsync(new DashboardSettings(), storeId: 0);

        await _localizationService.AddOrUpdateLocaleResourceAsync(DashboardLocaleResources.All);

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
            await _localizationService.AddOrUpdateLocaleResourceAsync(DashboardLocaleResources.All);

            // The "Coming soon" placeholder of the first version; the cards now load their content
            await _localizationService.DeleteLocaleResourceAsync($"{DashboardDefaults.LocalePrefix}.Section.Pending");

            // Latest orders' own "View all orders" link; the card's "View report" opens the Orders report instead
            await _localizationService.DeleteLocaleResourceAsync($"{DashboardDefaults.LocalePrefix}.Latest.ViewAll");
        }

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <inheritdoc />
    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<DashboardSettings>();

        await _localizationService.DeleteLocaleResourcesAsync(DashboardDefaults.LocalePrefix);

        await base.UninstallAsync();
    }

    #endregion
}
