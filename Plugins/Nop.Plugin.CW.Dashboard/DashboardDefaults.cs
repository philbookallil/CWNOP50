using Nop.Core.Caching;

namespace Nop.Plugin.CW.Dashboard;

/// <summary>
/// Constants of the CW Dashboard plugin.
/// </summary>
public static class DashboardDefaults
{
    /// <summary>
    /// The plugin's system name.
    /// </summary>
    public const string SystemName = "CW.Dashboard";

    /// <summary>
    /// Prefix of every locale resource key the plugin owns; uninstall deletes by it.
    /// </summary>
    public const string LocalePrefix = "Plugins.CW.Dashboard";

    /// <summary>
    /// The admin controller's name, for menu URLs.
    /// </summary>
    public const string AdminController = "CWDashboard";

    /// <summary>
    /// Root of the plugin's views.
    /// </summary>
    public const string ViewsPath = "~/Plugins/CW.Dashboard/Areas/Admin/Views/Dashboard";

    /// <summary>
    /// Root of the plugin's static files.
    /// </summary>
    public const string ContentPath = "~/Plugins/CW.Dashboard/Content/Admin/Dashboard";

    /// <summary>
    /// The customer's own section choices (collapsed, expanded, hidden), as JSON.
    /// </summary>
    public const string SectionStatesAttribute = "CW.Dashboard.SectionStates";

    /// <summary>
    /// The most rows a report exports to Excel; a larger report is cut there, with a notice in the file.
    /// </summary>
    public const int ExportMaxRows = 50000;

    /// <summary>
    /// The report controller's name, for links.
    /// </summary>
    public const string ReportController = "CWDashboardReport";

    /// <summary>
    /// Root of the report views.
    /// </summary>
    public const string ReportViewsPath = "~/Plugins/CW.Dashboard/Areas/Admin/Views/DashboardReport";

    #region Caching

    /// <summary>
    /// One dashboard figure: {figure}.{store}-{branch}-{period start}-{period end}-{delay days}.
    /// </summary>
    public static CacheKey FigureCacheKey => new("CW.dashboard.{0}.{1}-{2}-{3}-{4}-{5}");

    /// <summary>
    /// How long a figure is cached: a dashboard may be this many minutes behind the orders.
    /// </summary>
    public const int FigureCacheMinutes = 10;

    #endregion

    #region Admin menu

    /// <summary>
    /// The top-level menu item, inserted after nop's Dashboard.
    /// </summary>
    public const string RootMenuSystemName = "CW.Dashboard";

    /// <summary>
    /// The dashboard page's menu item.
    /// </summary>
    public const string DashboardMenuSystemName = "CW.Dashboard.View";

    /// <summary>
    /// The settings page's menu item.
    /// </summary>
    public const string SettingsMenuSystemName = "CW.Dashboard.Settings";

    #endregion
}
