using Nop.Core;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Configuration;

namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Shows texts with the word a store uses for its subsidies
/// </summary>
/// <remarks>
/// nop's localization service depends on this one, so it must not ask for a service that reads language resources.
/// </remarks>
public class SubsidyWordingService : ISubsidyWordingService
{
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;

    #endregion

    #region Ctor

    public SubsidyWordingService(ISettingService settingService,
        IStoreContext storeContext)
    {
        _settingService = settingService;
        _storeContext = storeContext;
    }

    #endregion

    #region Methods

    public virtual async Task<string> ApplyAsync(string text)
    {
        if (!SubsidyWordingHelper.Mentions(text))
            return text;

        var storeId = SubsidyWordingScope.CurrentStoreId ?? (await _storeContext.GetCurrentStoreAsync()).Id;

        //the one value, not the whole settings class: a page asks for it once for every text that has the word
        var wordingId = await _settingService.GetSettingByKeyAsync(
            $"{nameof(MultiStoreSettings)}.{nameof(MultiStoreSettings.SubsidyWordingId)}",
            (int)SubsidyWording.Subsidy, storeId, loadSharedValueIfNotFound: true);

        return SubsidyWordingHelper.Apply(text, (SubsidyWording)wordingId);
    }

    #endregion
}
