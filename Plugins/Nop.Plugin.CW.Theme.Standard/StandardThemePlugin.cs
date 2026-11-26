using Nop.Core;
using Nop.Plugin.CW.ThemeCore.Services.Security;
using Nop.Plugin.CW.Theme.Standard.Domain;
using Nop.Plugin.CW.Theme.Standard.Settings;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Events;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Web.Framework.Events;
using Nop.Web.Framework.Menu;

namespace Nop.Plugin.CW.Theme.Standard;

/// <summary>
/// Per-theme plugin for the CW.Standard theme: provides theme-specific admin settings.
/// Depends on CW.ThemeCore (Pattern C — inherits its base classes via a DLL reference).
/// </summary>
public class StandardThemePlugin : BasePlugin, IMiscPlugin, IConsumer<AdminMenuCreatedEvent>
{
    #region Fields

    protected readonly IAdminMenu _adminMenu;
    protected readonly ILocalizationService _localizationService;
    protected readonly ISettingService _settingService;
    protected readonly IWebHelper _webHelper;

    #endregion

    #region Ctor

    public StandardThemePlugin(
        IAdminMenu adminMenu,
        ILocalizationService localizationService,
        ISettingService settingService,
        IWebHelper webHelper)
    {
        _adminMenu = adminMenu;
        _localizationService = localizationService;
        _settingService = settingService;
        _webHelper = webHelper;
    }

    #endregion

    #region Admin menu

    public async Task HandleEventAsync(AdminMenuCreatedEvent eventMessage)
    {
        var menu = new AdminMenuItem
        {
            SystemName = "CW.Theme.Standard.AdminMenu",
            Title = await _localizationService.GetResourceAsync("Plugins.CW.Theme.Standard.Admin.Menu"),
            Url = _adminMenu.GetMenuItemUrl("StandardThemeAdmin", "Configure"),
            IconClass = "far fa-circle",
            Visible = true,
            PermissionNames = new List<string> { CwThemeCorePermissionConfigManager.MANAGE }
        };

        //anchor under the CW.Core menu group if present, else at root
        var coreMenu = eventMessage.RootMenuItem.GetItemBySystemName("CW.Core");
        if (coreMenu is not null)
            coreMenu.ChildNodes.Add(menu);
        else
            eventMessage.RootMenuItem.ChildNodes.Add(menu);
    }

    #endregion

    #region Methods

    public override string GetConfigurationPageUrl()
        => $"{_webHelper.GetStoreLocation()}Admin/StandardThemeAdmin/Configure";

    public override async Task InstallAsync()
    {
        await _settingService.SaveSettingAsync(new StandardThemeSettings
        {
            PageWidth = PageWidth.Standard,
            HeaderStyle = HeaderStyle.Light,
            NavBarStyle = NavBarStyle.Light,
            FooterStyle = FooterStyle.Light,
            HomeCategoriesBand = false,
            QuantityBox = false,
            SquareCorners = false
        });

        await AddOrUpdateLocaleResourceAsync();

        await base.InstallAsync();
    }

    public override async Task UpdateAsync(string currentVersion, string targetVersion)
    {
        if (targetVersion.Contains("DATA"))
        {
            await AddOrUpdateLocaleResourceAsync();

            //LightNavBar became DarkNavBar: the opposite meaning, so its value does not carry over
            var renamed = (await _settingService.GetAllSettingsAsync())
                .Where(setting => setting.Name.Equals("standardthemesettings.lightnavbar", StringComparison.OrdinalIgnoreCase))
                .ToList();
            await _settingService.DeleteSettingsAsync(renamed);
            await _localizationService.DeleteLocaleResourcesAsync("Plugins.CW.Theme.Standard.Fields.LightNavBar");

            await MoveDarkNavBarToNavBarStyleAsync();
            await RenameProductCardQuantityAsync();
        }

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <summary>
    /// ProductCardQuantity was renamed QuantityBox when it also took the product page: each store row moves to the new
    /// key with its value, then the old rows and resources go
    /// </summary>
    private async Task RenameProductCardQuantityAsync()
    {
        var oldRows = (await _settingService.GetAllSettingsAsync())
            .Where(setting => setting.Name.Equals("standardthemesettings.productcardquantity", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var row in oldRows)
            await _settingService.SetSettingAsync($"{nameof(StandardThemeSettings)}.{nameof(StandardThemeSettings.QuantityBox)}".ToLowerInvariant(),
                bool.TryParse(row.Value, out var on) && on, row.StoreId, false);

        await _settingService.DeleteSettingsAsync(oldRows);
        await _localizationService.DeleteLocaleResourcesAsync("Plugins.CW.Theme.Standard.Fields.ProductCardQuantity");
        await _settingService.ClearCacheAsync();
    }

    /// <summary>
    /// DarkNavBar (bool) became NavBarStyle: each store row that had it on gets NavBarStyle = Dark for the same store,
    /// then the old rows and resources go
    /// </summary>
    private async Task MoveDarkNavBarToNavBarStyleAsync()
    {
        var darkNavBarRows = (await _settingService.GetAllSettingsAsync())
            .Where(setting => setting.Name.Equals("standardthemesettings.darknavbar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var row in darkNavBarRows.Where(row => bool.TryParse(row.Value, out var on) && on))
            await _settingService.SetSettingAsync($"{nameof(StandardThemeSettings)}.{nameof(StandardThemeSettings.NavBarStyle)}".ToLowerInvariant(),
                NavBarStyle.Dark, row.StoreId, false);

        await _settingService.DeleteSettingsAsync(darkNavBarRows);
        await _localizationService.DeleteLocaleResourcesAsync("Plugins.CW.Theme.Standard.Fields.DarkNavBar");
        await _settingService.ClearCacheAsync();
    }

    /// <summary>
    /// The plugin's resources, including the CW.Standard theme's own storefront text
    /// (the theme has no installer of its own)
    /// </summary>
    private async Task AddOrUpdateLocaleResourceAsync()
    {
        await _localizationService.AddOrUpdateLocaleResourceAsync(new Dictionary<string, string>
        {
            ["Plugins.CW.Theme.Standard.Admin.Menu"] = "CW Standard theme",
            ["Plugins.CW.Theme.Standard.Configure.Title"] = "CW Standard theme settings",
            ["Plugins.CW.Theme.Standard.Configure.ColoursHint"] = "These styles use the store's Primary and Dark colours from CW Theme settings.",
            ["Plugins.CW.Theme.Standard.Fields.PageWidth"] = "Page width",
            ["Plugins.CW.Theme.Standard.Fields.PageWidth.Hint"] = "How wide the page is on a desktop screen. Standard: the theme's fixed width (1200 px on large screens). Wide: follows the window up to 1650 px, with a narrower side column.",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.PageWidth.Standard"] = "Standard",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.PageWidth.Wide"] = "Wide (up to 1650 px)",
            ["Plugins.CW.Theme.Standard.Fields.HeaderStyle"] = "Header style",
            ["Plugins.CW.Theme.Standard.Fields.HeaderStyle.Hint"] = "The header's main row (logo and search). Light: white row under a tinted top bar. Dark: the row in the store's dark colour, with a white top bar.",
            ["Plugins.CW.Theme.Standard.Fields.NavBarStyle"] = "Navigation bar style",
            ["Plugins.CW.Theme.Standard.Fields.NavBarStyle.Hint"] = "The main menu bar on a desktop screen (on a phone it is a drawer). Light: grey items with dark text. Dark: a full-width bar in the store's dark colour. Brand: a full-width bar in the store's primary colour. Both with white text.",
            ["Plugins.CW.Theme.Standard.Fields.FooterStyle"] = "Footer style",
            ["Plugins.CW.Theme.Standard.Fields.FooterStyle.Hint"] = "Light: white link columns over a light grey bottom bar. Dark: link columns in the store's dark colour with headings in a light shade of the primary colour, and the bottom bar in the primary colour.",
            ["Plugins.CW.Theme.Standard.Fields.QuantityBox"] = "Quantity box with - and + (product cards and product page)",
            ["Plugins.CW.Theme.Standard.Fields.QuantityBox.Hint"] = "Show a quantity box with - and + in the store's success colour: before the add-to-cart button on product cards (category, search and home lists), so a customer can add several at once, and around the quantity field on the product page. Off: a card's button adds one, and the product page shows nop's plain quantity field.",
            ["Plugins.CW.Theme.Standard.ProductBox.DecreaseQuantity"] = "Decrease quantity",
            ["Plugins.CW.Theme.Standard.ProductBox.IncreaseQuantity"] = "Increase quantity",
            ["Plugins.CW.Theme.Standard.Fields.HomeCategoriesBand"] ="Home categories on a dark band",
            ["Plugins.CW.Theme.Standard.Fields.HomeCategoriesBand.Hint"] = "Show the home page's featured categories on a full-width band in the store's dark colour, with white titles.",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.HeaderStyle.Light"] = "Light",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.HeaderStyle.Dark"] = "Dark",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.NavBarStyle.Light"] = "Light",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.NavBarStyle.Dark"] = "Dark",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.NavBarStyle.Brand"] = "Brand (primary colour)",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.FooterStyle.Light"] = "Light",
            ["Enums.Nop.Plugin.CW.Theme.Standard.Domain.FooterStyle.Dark"] = "Dark",
            ["Plugins.CW.Theme.Standard.Fields.SquareCorners"] = "Square corners",
            ["Plugins.CW.Theme.Standard.Fields.SquareCorners.Hint"] = "Use square corners instead of the rounded default.",
            ["Plugins.CW.Theme.Standard.HeaderLinks.GoToCart"] = "Go to cart"
        });
    }

    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<StandardThemeSettings>();
        await _localizationService.DeleteLocaleResourcesAsync("Plugins.CW.Theme.Standard");
        await _localizationService.DeleteLocaleResourcesAsync("Enums.Nop.Plugin.CW.Theme.Standard");

        await base.UninstallAsync();
    }

    #endregion
}
