using Nop.Plugin.CW.Dashboard.Services.Security;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Services.Security;
using Nop.Web.Framework.Events;
using Nop.Web.Framework.Menu;

namespace Nop.Plugin.CW.Dashboard.Infrastructure;

/// <summary>
/// Adds the Statistics menu (Dashboard, Dashboard settings) after nop's Dashboard item.
/// </summary>
/// <remarks>
/// A top-level item rather than a child of CW Admin: CW.Core shows its menu only to users who may manage
/// plugins, and a store manager may not.
/// </remarks>
public class EventConsumer : BaseAdminMenuCreatedEventConsumer
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly IPermissionService _permissionService;

    #endregion

    #region Ctor

    public EventConsumer(IPluginManager<IPlugin> pluginManager,
        ILocalizationService localizationService,
        IPermissionService permissionService)
        : base(pluginManager)
    {
        _localizationService = localizationService;
        _permissionService = permissionService;
    }

    #endregion

    #region Overrides

    /// <inheritdoc />
    protected override async Task<AdminMenuItem> GetAdminMenuItemAsync(IPlugin plugin)
    {
        var menu = new AdminMenuItem
        {
            Visible = true,
            SystemName = DashboardDefaults.RootMenuSystemName,
            Title = await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Menu.Root"),
            IconClass = "fas fa-chart-pie",
        };

        menu.ChildNodes.Add(new AdminMenuItem
        {
            Visible = true,
            SystemName = DashboardDefaults.DashboardMenuSystemName,
            Title = await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Menu.Dashboard"),
            Url = $"/Admin/{DashboardDefaults.AdminController}/Index",
            IconClass = "far fa-dot-circle",
            // nop shows a leaf only to a user holding ALL its permissions (a parent: any), so the leaf names the
            // one view permission this user has; either opens the page
            PermissionNames = new List<string>
            {
                await _permissionService.AuthorizeAsync(DashboardPermissionConfigManager.VIEW_ALL_STORES)
                    ? DashboardPermissionConfigManager.VIEW_ALL_STORES
                    : DashboardPermissionConfigManager.VIEW_OWN_STORE
            },
        });
        menu.ChildNodes.Add(new AdminMenuItem
        {
            Visible = true,
            SystemName = DashboardDefaults.SettingsMenuSystemName,
            Title = await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.Menu.Settings"),
            Url = $"/Admin/{DashboardDefaults.AdminController}/Settings",
            IconClass = "far fa-dot-circle",
            PermissionNames = new List<string> { DashboardPermissionConfigManager.CONFIGURE },
        });

        return menu;
    }

    /// <inheritdoc />
    protected override string PluginSystemName => DashboardDefaults.SystemName;

    /// <inheritdoc />
    protected override MenuItemInsertType InsertType => MenuItemInsertType.TryAfterThanBefore;

    /// <inheritdoc />
    protected override string AfterMenuSystemName => "Dashboard";

    /// <inheritdoc />
    protected override string BeforeMenuSystemName => "Catalog";

    #endregion
}
