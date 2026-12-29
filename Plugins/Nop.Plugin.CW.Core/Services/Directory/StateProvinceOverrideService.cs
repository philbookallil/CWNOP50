using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Data;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Directory;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Services.Directory;

/// <summary>
/// nop's state service, with a list in a language that also loads when a name has to be read from the database first
/// </summary>
public class StateProvinceOverrideService : StateProvinceService
{
    #region Ctor

    public StateProvinceOverrideService(IStaticCacheManager staticCacheManager,
        ILocalizationService localizationService,
        IRepository<StateProvince> stateProvinceRepository) : base(staticCacheManager,
            localizationService,
            stateProvinceRepository)
    {
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets the states/provinces of a country, in nop's order
    /// </summary>
    /// <remarks>
    /// The names in the language are read before the list is sorted by them, for the reason given in
    /// <see cref="CountryOverrideService.GetAllCountriesAsync" />
    /// </remarks>
    /// <param name="countryId">Country identifier</param>
    /// <param name="languageId">Language identifier. It's used to sort states by localized names (if specified); pass 0 to skip it</param>
    /// <param name="showHidden">A value indicating whether to show hidden records</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the states
    /// </returns>
    public override async Task<IList<StateProvince>> GetStateProvincesByCountryIdAsync(int countryId, int languageId = 0, bool showHidden = false)
    {
        if (languageId <= 0)
            return await base.GetStateProvincesByCountryIdAsync(countryId, languageId, showHidden);

        var key = _staticCacheManager.PrepareKeyForDefaultCache(NopDirectoryDefaults.StateProvincesByCountryCacheKey, countryId, languageId, showHidden);

        return await _staticCacheManager.GetAsync(key, async () =>
            await LocalizedNameSortHelper.SortAsync(await base.GetStateProvincesByCountryIdAsync(countryId, 0, showHidden),
                state => state.DisplayOrder,
                state => _localizationService.GetLocalizedAsync(state, x => x.Name, languageId)));
    }

    #endregion
}
