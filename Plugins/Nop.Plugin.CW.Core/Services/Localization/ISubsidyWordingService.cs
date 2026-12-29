namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Shows texts with the word a store uses for its subsidies
/// </summary>
/// <remarks>
/// Language resources need no call: <see cref="LocalizationOverrideService"/> does it for every one of them. This is for
/// the texts that are not resources, such as the headings of the import template.
/// </remarks>
public interface ISubsidyWordingService
{
    /// <summary>
    /// The text with the store's word: the store of the open <see cref="SubsidyWordingScope"/>, otherwise the store of the
    /// address the site is open on, in the admin area too
    /// </summary>
    /// <param name="text">The text, as it is stored</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the text to show</returns>
    Task<string> ApplyAsync(string text);
}
