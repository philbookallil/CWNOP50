using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Data;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.Services.Directory;

/// <summary>
/// nop's country service, with a list in a language that also loads when a name has to be read from the database first
/// </summary>
public class CountryOverrideService : CountryService
{
    #region Ctor

    public CountryOverrideService(IStaticCacheManager staticCacheManager,
        ILocalizationService localizationService,
        IRepository<Country> countryRepository,
        IStoreContext storeContext,
        IStoreMappingService storeMappingService) : base(staticCacheManager,
            localizationService,
            countryRepository,
            storeContext,
            storeMappingService)
    {
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets all countries, in nop's order
    /// </summary>
    /// <remarks>
    /// nop reads the names in the language while it sorts by them. .NET 10 starts such a sort before the names are read,
    /// so the list fails whenever one is not in the cache. Here the names are read first. The list is kept under nop's
    /// own cache key, so nop clears it when a country changes.
    /// </remarks>
    /// <param name="languageId">Language identifier. It's used to sort countries by localized names (if specified); pass 0 to skip it</param>
    /// <param name="showHidden">A value indicating whether to show hidden records</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the countries
    /// </returns>
    public override async Task<IList<Country>> GetAllCountriesAsync(int languageId = 0, bool showHidden = false)
    {
        if (languageId <= 0)
            return await base.GetAllCountriesAsync(languageId, showHidden);

        var store = await _storeContext.GetCurrentStoreAsync();
        var key = _staticCacheManager.PrepareKeyForDefaultCache(NopDirectoryDefaults.CountriesAllCacheKey, languageId,
            showHidden, store);

        return await _staticCacheManager.GetAsync<IList<Country>>(key, async () =>
            await LocalizedNameSortHelper.SortAsync(await base.GetAllCountriesAsync(0, showHidden),
                country => country.DisplayOrder,
                country => _localizationService.GetLocalizedAsync(country, x => x.Name, languageId)));
    }

    #endregion
}
