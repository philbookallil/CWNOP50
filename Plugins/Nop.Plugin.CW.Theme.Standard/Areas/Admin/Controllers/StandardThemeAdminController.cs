using Nop.Core;
using Nop.Plugin.CW.ThemeCore.Areas.Admin.Controllers;
using Nop.Plugin.CW.Theme.Standard.Areas.Admin.Models;
using Nop.Plugin.CW.Theme.Standard.Settings;
using Nop.Services;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Messages;

namespace Nop.Plugin.CW.Theme.Standard.Areas.Admin.Controllers;

/// <summary>
/// Thin per-theme settings controller. All the store-scope override boilerplate + the
/// Configure GET/POST live in the inherited BaseCwThemeAdminController (from CW.ThemeCore.dll,
/// Pattern C). This class only wires the theme-specific fields.
/// </summary>
public class StandardThemeAdminController : BaseCwThemeAdminController<StandardThemeSettings, StandardThemeSettingsModel>
{
    public StandardThemeAdminController(
        ILocalizationService localizationService,
        INotificationService notificationService,
        ISettingService settingService,
        IStoreContext storeContext)
        : base(localizationService, notificationService, settingService, storeContext)
    {
    }

    protected override string GetConfigureViewPath()
        => "~/Plugins/CW.Theme.Standard/Views/Configure.cshtml";

    protected override async Task PrepareModelAsync(StandardThemeSettingsModel model, StandardThemeSettings settings, int storeScope)
    {
        model.PageWidth = settings.PageWidth;
        model.HeaderStyle = settings.HeaderStyle;
        model.NavBarStyle = settings.NavBarStyle;
        model.FooterStyle = settings.FooterStyle;
        model.HomeCategoriesBand = settings.HomeCategoriesBand;
        model.QuantityBox = settings.QuantityBox;
        model.SquareCorners = settings.SquareCorners;

        model.AvailablePageWidths = await settings.PageWidth.ToSelectListAsync();
        model.AvailableHeaderStyles = await settings.HeaderStyle.ToSelectListAsync();
        model.AvailableNavBarStyles = await settings.NavBarStyle.ToSelectListAsync();
        model.AvailableFooterStyles = await settings.FooterStyle.ToSelectListAsync();

        if (storeScope > 0)
        {
            model.PageWidth_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.PageWidth, storeScope);
            model.HeaderStyle_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.HeaderStyle, storeScope);
            model.NavBarStyle_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.NavBarStyle, storeScope);
            model.FooterStyle_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.FooterStyle, storeScope);
            model.HomeCategoriesBand_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.HomeCategoriesBand, storeScope);
            model.QuantityBox_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.QuantityBox, storeScope);
            model.SquareCorners_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.SquareCorners, storeScope);
        }
    }

    protected override void MapToSettings(StandardThemeSettingsModel model, StandardThemeSettings settings)
    {
        settings.PageWidth = model.PageWidth;
        settings.HeaderStyle = model.HeaderStyle;
        settings.NavBarStyle = model.NavBarStyle;
        settings.FooterStyle = model.FooterStyle;
        settings.HomeCategoriesBand = model.HomeCategoriesBand;
        settings.QuantityBox = model.QuantityBox;
        settings.SquareCorners = model.SquareCorners;
    }

    protected override async Task SaveOverridablePerStoreAsync(StandardThemeSettingsModel model, StandardThemeSettings settings, int storeScope)
    {
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.PageWidth, model.PageWidth_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.HeaderStyle, model.HeaderStyle_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.NavBarStyle, model.NavBarStyle_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.FooterStyle, model.FooterStyle_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.HomeCategoriesBand, model.HomeCategoriesBand_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.QuantityBox, model.QuantityBox_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.SquareCorners, model.SquareCorners_OverrideForStore, storeScope, false);
    }
}
