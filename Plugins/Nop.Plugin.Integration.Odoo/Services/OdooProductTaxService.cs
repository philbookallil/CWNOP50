using Microsoft.Extensions.DependencyInjection;
using Nop.Core;
using Nop.Core.Domain.Tax;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Plugins;
using Nop.Services.Tax;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <inheritdoc />
public class OdooProductTaxService : IOdooProductTaxService
{
    #region Fields

    private readonly IAddressService _addressService;
    private readonly IOdooApiService _odooApiService;
    private readonly IPluginService _pluginService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ISettingService _settingService;
    private readonly ITaxCategoryService _taxCategoryService;
    private readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OdooProductTaxService(
        IAddressService addressService,
        IOdooApiService odooApiService,
        IPluginService pluginService,
        IServiceProvider serviceProvider,
        ISettingService settingService,
        ITaxCategoryService taxCategoryService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _odooApiService = odooApiService;
        _pluginService = pluginService;
        _serviceProvider = serviceProvider;
        _settingService = settingService;
        _taxCategoryService = taxCategoryService;
        _settings = settings;
    }

    #endregion

    #region Utilities

    private async Task<List<OdooTaxResponse>> ReadOdooTaxesAsync()
    {
        try
        {
            return await _odooApiService.GetTaxesAsync();
        }
        catch (Exception ex)
        {
            throw new OdooApiException(
                $"Odoo's taxes (account.tax) could not be read, so no product was synced: their prices could be with or without tax. {ex.Message}", ex);
        }
    }

    /// <summary>
    /// The tax provider of a store: the active one, else the first installed, as nop chooses it.
    /// </summary>
    /// <remarks>
    /// Not through nop's <see cref="ITaxPluginManager"/>: the sync runs with no web request, and there nop builds a
    /// plugin from the application's root container, which keeps the provider's settings as they were the first time
    /// until the application restarts. This builds it in the sync's own scope, so it reads them as they are now.
    /// </remarks>
    private async Task<ITaxProvider> GetTaxProviderAsync(int storeId, string systemName)
    {
        var descriptors = await _pluginService.GetPluginDescriptorsAsync<ITaxProvider>(storeId: storeId);
        var descriptor = descriptors.FirstOrDefault(d => d.SystemName == systemName) ?? descriptors.FirstOrDefault();

        return descriptor == null
            ? null
            : (ITaxProvider)ActivatorUtilities.CreateInstance(_serviceProvider, descriptor.PluginType);
    }

    /// <summary>
    /// What nop charges for a tax category in a store, at the store's default tax address: the address nop uses for a
    /// customer who has none. Only a provider that sets rates by country needs it.
    /// </summary>
    private async Task<(decimal Rate, string Error)> GetNopRateAsync(int storeId, TaxSettings taxSettings, int taxCategoryId)
    {
        var provider = await GetTaxProviderAsync(storeId, taxSettings.ActiveTaxProviderSystemName);
        if (provider == null)
            return (0m, "no tax provider is installed.");

        var result = await provider.GetTaxRateAsync(new TaxRateRequest
        {
            Address = await _addressService.GetAddressByIdAsync(taxSettings.DefaultTaxAddressId),
            CurrentStoreId = storeId,
            TaxCategoryId = taxCategoryId
        });

        return result.Success
            ? (Math.Round(result.TaxRate, 4), null)
            : (0m, $"{string.Join("; ", result.Errors)}. A provider that sets rates by country needs the default tax address of Configuration > Settings > Tax settings.");
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<OdooProductTaxRules> LoadRulesAsync(IReadOnlyCollection<int> nopStoreIds)
    {
        var odooTaxes = await ReadOdooTaxesAsync();

        // With no store linked yet, the settings of all stores (0) answer
        var settingsByStore = new Dictionary<int, TaxSettings>();
        foreach (var storeId in nopStoreIds.DefaultIfEmpty(0).Distinct())
            settingsByStore[storeId] = await _settingService.LoadSettingAsync<TaxSettings>(storeId);

        var pricesIncludeTax = settingsByStore.Values.First().PricesIncludeTax;
        if (settingsByStore.Values.Any(settings => settings.PricesIncludeTax != pricesIncludeTax))
            throw new NopException(
                "The nop stores linked to Odoo differ in \"Prices include tax\" (Configuration > Settings > Tax settings), so no product was synced: a product has one price for every store. Set it the same in all of them.");

        var taxCategory = _settings.ProductTaxCategoryId > 0
            ? await _taxCategoryService.GetTaxCategoryByIdAsync(_settings.ProductTaxCategoryId)
            : null;
        if (taxCategory == null)
            return new OdooProductTaxRules(odooTaxes, pricesIncludeTax);

        var nopRates = new HashSet<decimal>();
        foreach (var (storeId, taxSettings) in settingsByStore)
        {
            var (rate, error) = await GetNopRateAsync(storeId, taxSettings, taxCategory.Id);
            if (error != null)
                return new OdooProductTaxRules(odooTaxes, pricesIncludeTax, taxCategory, nopRateError: error);

            nopRates.Add(rate);
        }

        return new OdooProductTaxRules(odooTaxes, pricesIncludeTax, taxCategory, nopRates);
    }

    #endregion
}
