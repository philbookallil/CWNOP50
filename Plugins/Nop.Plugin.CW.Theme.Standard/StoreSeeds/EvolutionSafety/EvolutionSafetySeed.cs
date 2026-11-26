using Nop.Core.Domain;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Stores;
using Nop.Core.Domain.Tax;
using Nop.Plugin.CW.Theme.Standard.Settings;
using Nop.Plugin.CW.ThemeCore.Services;
using Nop.Plugin.CW.ThemeCore.Services.Layout;
using Nop.Plugin.CW.ThemeCore.Settings;
using Nop.Services.Configuration;
using Nop.Services.Logging;
using Nop.Services.Media;
using Nop.Services.Plugins;
using Nop.Data;

namespace Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;

/// <summary>
/// Writes the Evolution Safety look to the store of that name, once per database. Staff own the settings afterwards:
/// the marker setting stops any later run from undoing their changes.
/// </summary>
public class EvolutionSafetySeed : IEvolutionSafetySeed
{
    #region Fields

    protected readonly ICwThemeCssFileService _cssFileService;
    protected readonly ILogger _logger;
    protected readonly IPictureService _pictureService;
    protected readonly IPluginService _pluginService;
    protected readonly ISettingService _settingService;
    protected readonly IRepository<Store> _storeRepository;
    protected readonly IThemeLayoutService _themeLayoutService;

    #endregion

    #region Ctor

    public EvolutionSafetySeed(
        ICwThemeCssFileService cssFileService,
        ILogger logger,
        IPictureService pictureService,
        IPluginService pluginService,
        ISettingService settingService,
        IRepository<Store> storeRepository,
        IThemeLayoutService themeLayoutService)
    {
        _cssFileService = cssFileService;
        _logger = logger;
        _pictureService = pictureService;
        _pluginService = pluginService;
        _settingService = settingService;
        _storeRepository = storeRepository;
        _themeLayoutService = themeLayoutService;
    }

    #endregion

    #region Utilities

    /// <summary>The setting key nop uses for a property of a settings class: "{class}.{property}", lower case</summary>
    protected static string Key<TSettings>(string propertyName)
        => $"{typeof(TSettings).Name}.{propertyName}".ToLowerInvariant();

    /// <summary>
    /// Both theme plugins must be installed: the store's settings are read by them, and on the first start after a
    /// deploy nop may install them after this runs (a later start or a store event then tries again)
    /// </summary>
    protected virtual async Task<bool> ThemePluginsInstalledAsync()
    {
        foreach (var systemName in new[] { "CW.ThemeCore", "CW.Theme.Standard" })
        {
            if (await _pluginService.GetPluginDescriptorBySystemNameAsync<IPlugin>(systemName, LoadPluginsMode.InstalledOnly) is null)
                return false;
        }

        return true;
    }

    /// <summary>
    /// The one store whose name, trimmed, equals the Evolution Safety name whatever its case; null when there is none
    /// or more than one (the seed never guesses, and says so in the log)
    /// </summary>
    protected virtual async Task<Store> FindStoreAsync()
    {
        //read past the store cache: on a rename, nop clears it from a consumer of the same event, which may run after this one
        var stores = await _storeRepository.GetAllAsync(query => query, getCacheKey: null, includeDeleted: false);
        var matches = stores
            .Where(store => string.Equals(store.Name?.Trim(), EvolutionSafetyStyle.StoreName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count > 1)
        {
            await _logger.WarningAsync($"Evolution Safety style not applied: {matches.Count} stores are named " +
                $"\"{EvolutionSafetyStyle.StoreName}\" (ids {string.Join(", ", matches.Select(store => store.Id))}). Rename all but one.");
            return null;
        }

        return matches.FirstOrDefault();
    }

    /// <summary>Writes every value of the look as the store's own setting</summary>
    protected virtual async Task WriteSettingsAsync(int storeId, int logoPictureId)
    {
        async Task Set<T>(string key, T value) => await _settingService.SetSettingAsync(key, value, storeId, false);

        //the theme the values are made for
        await Set(Key<StoreInformationSettings>(nameof(StoreInformationSettings.DefaultStoreTheme)), EvolutionSafetyStyle.Theme);

        //CW Theme settings
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.PrimaryColor)), EvolutionSafetyStyle.PrimaryColor);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.PrimaryTintColor)), EvolutionSafetyStyle.PrimaryTintColor);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.DarkColor)), EvolutionSafetyStyle.DarkColor);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.SuccessColor)), EvolutionSafetyStyle.SuccessColor);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.ButtonRadius)), EvolutionSafetyStyle.ButtonRadius);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.CornerRadius)), EvolutionSafetyStyle.CornerRadius);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.FontFamily)), EvolutionSafetyStyle.FontFamily);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.LogoPictureId)), logoPictureId);
        await Set(Key<CwThemeSettings>(nameof(CwThemeSettings.CustomCss)), EvolutionSafetyStyle.CustomCss);

        //CW Standard theme settings
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.PageWidth)), EvolutionSafetyStyle.PageWidthValue);
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.HeaderStyle)), EvolutionSafetyStyle.HeaderStyleValue);
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.NavBarStyle)), EvolutionSafetyStyle.NavBarStyleValue);
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.FooterStyle)), EvolutionSafetyStyle.FooterStyleValue);
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.HomeCategoriesBand)), EvolutionSafetyStyle.HomeCategoriesBand);
        await Set(Key<StandardThemeSettings>(nameof(StandardThemeSettings.QuantityBox)), EvolutionSafetyStyle.QuantityBox);

        //nop settings
        await Set(Key<CatalogSettings>(nameof(CatalogSettings.ShowSkuOnCatalogPages)), EvolutionSafetyStyle.ShowSkuOnCatalogPages);
        await Set(Key<CatalogSettings>(nameof(CatalogSettings.CompareProductsEnabled)), EvolutionSafetyStyle.CompareProductsEnabled);
        await Set(Key<TaxSettings>(nameof(TaxSettings.DisplayTaxSuffix)), EvolutionSafetyStyle.DisplayTaxSuffix);

        //layout
        await _themeLayoutService.SetSelectedLayoutKeyAsync(EvolutionSafetyStyle.Theme, EvolutionSafetyStyle.CatalogSection,
            EvolutionSafetyStyle.CatalogLayout, true, storeId);
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<int?> TryApplyAsync()
    {
        if (await _settingService.GetSettingAsync(EvolutionSafetyStyle.AppliedMarkerKey) is not null)
            return null;

        if (!await ThemePluginsInstalledAsync())
            return null;

        var store = await FindStoreAsync();
        if (store is null)
            return null;

        var logo = await _pictureService.InsertPictureAsync(Convert.FromBase64String(EvolutionSafetyStyle.LogoBase64),
            EvolutionSafetyStyle.LogoMimeType, EvolutionSafetyStyle.LogoSeoFilename, EvolutionSafetyStyle.LogoAlt);

        await WriteSettingsAsync(store.Id, logo.Id);

        //as the theme's Configure Save does: the settings cache, then the store's generated Custom CSS file
        await _settingService.ClearCacheAsync();
        await _cssFileService.GenerateAsync(store.Id);

        //last, so a run that failed before here is tried again
        await _settingService.SetSettingAsync(EvolutionSafetyStyle.AppliedMarkerKey, store.Id);
        await _logger.InformationAsync($"Evolution Safety style applied to store {store.Id} ({store.Name}).");

        return store.Id;
    }

    #endregion
}
