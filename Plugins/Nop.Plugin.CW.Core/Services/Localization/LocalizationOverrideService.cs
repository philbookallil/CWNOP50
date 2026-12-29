using System.Linq.Expressions;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Messages;
using Nop.Data;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// nop's texts, with the word each store uses for its subsidies
/// </summary>
/// <remarks>
/// The word is changed when a text is read, never in the database: the pages that edit language resources and message
/// templates show and save the text as it is stored.
/// </remarks>
public class LocalizationOverrideService : LocalizationService
{
    #region Fields

    protected readonly ISubsidyWordingService _subsidyWordingService;

    #endregion

    #region Ctor

    public LocalizationOverrideService(ILanguageService languageService,
        ILocalizedEntityService localizedEntityService,
        ILogger logger,
        IRepository<LocaleStringResource> lsrRepository,
        ISettingService settingService,
        IStaticCacheManager staticCacheManager,
        IWorkContext workContext,
        LocalizationSettings localizationSettings,
        ISubsidyWordingService subsidyWordingService) : base(languageService,
            localizedEntityService,
            logger,
            lsrRepository,
            settingService,
            staticCacheManager,
            workContext,
            localizationSettings)
    {
        _subsidyWordingService = subsidyWordingService;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets a language resource with the store's word. Every other way nop reads a resource to show it ends here.
    /// </summary>
    /// <param name="resourceKey">Resource key</param>
    /// <param name="languageId">Language identifier</param>
    /// <param name="logIfNotFound">Whether to log a warning when the resource is not found</param>
    /// <param name="defaultValue">Default value</param>
    /// <param name="returnEmptyIfNotFound">Whether to return an empty text when the resource is not found and there is no default value</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the text to show</returns>
    public override async Task<string> GetResourceAsync(string resourceKey, int languageId,
        bool logIfNotFound = true, string defaultValue = "", bool returnEmptyIfNotFound = false)
    {
        return await _subsidyWordingService.ApplyAsync(
            await base.GetResourceAsync(resourceKey, languageId, logIfNotFound, defaultValue, returnEmptyIfNotFound));
    }

    /// <summary>
    /// Gets a property in a language. The subject and the body of a message template take the store's word while an e-mail
    /// is prepared, before its codes are filled in, so a subsidy's own name in the e-mail stays as staff typed it.
    /// </summary>
    /// <typeparam name="TEntity">Entity type</typeparam>
    /// <typeparam name="TPropType">Property type</typeparam>
    /// <param name="entity">Entity</param>
    /// <param name="keySelector">Key selector</param>
    /// <param name="languageId">Language identifier; null for the working language, 0 for the standard value</param>
    /// <param name="returnDefaultValue">Whether to return the standard value when there is none in the language</param>
    /// <param name="ensureTwoPublishedLanguages">Whether to read the language's value only when two languages are published</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the value</returns>
    public override async Task<TPropType> GetLocalizedAsync<TEntity, TPropType>(TEntity entity, Expression<Func<TEntity, TPropType>> keySelector,
        int? languageId = null, bool returnDefaultValue = true, bool ensureTwoPublishedLanguages = true)
    {
        var value = await base.GetLocalizedAsync(entity, keySelector, languageId, returnDefaultValue, ensureTwoPublishedLanguages);

        //outside the window it is the page that edits the template, which must show and save it as it is stored
        if (SubsidyWordingScope.CurrentStoreId.HasValue
            && entity is MessageTemplate
            && keySelector.Body is MemberExpression { Member.Name: nameof(MessageTemplate.Subject) or nameof(MessageTemplate.Body) }
            && value is string text)
            return (TPropType)(object)await _subsidyWordingService.ApplyAsync(text);

        return value;
    }

    #endregion
}
