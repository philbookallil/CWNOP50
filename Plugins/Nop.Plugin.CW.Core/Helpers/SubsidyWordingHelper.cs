using System.Text.RegularExpressions;
using Nop.Plugin.CW.Core.Domain.Settings;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// Changes the word subsidy in a text into the word a store uses
/// </summary>
public static class SubsidyWordingHelper
{
    /// <summary>
    /// What is looked at in a text: message codes (%Subsidy.DaysLeft%), HTML tags and web addresses, which are left as
    /// they are, and the word itself with the "a" or "an" before it. A name the word is only a part of (SubsidyCatalog,
    /// subsidy@example.com, /customer/subsidies) is not the word.
    /// </summary>
    private static readonly Regex _pattern = new(
        @"%[a-z][\w.()]*%|</?[a-z][^>]*>|https?://\S+|(?:\b(?<article>an?)(?<space>\s+))?(?<![\w/@.])(?<word>subsid(?:y|ies))(?![\w@]|\.\w)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// The text with the store's word: singular and plural, with the case it was written in, and "a subsidy" as
    /// "an allowance"
    /// </summary>
    /// <param name="text">The text, as it is stored</param>
    /// <param name="wording">The store's word</param>
    /// <returns>The text; the same one when nothing in it changes</returns>
    public static string Apply(string text, SubsidyWording wording)
    {
        if (wording != SubsidyWording.Allowance || !Mentions(text))
            return text;

        return _pattern.Replace(text, match =>
        {
            var word = match.Groups["word"];
            if (!word.Success)
                return match.Value;

            var allowance = word.Value.EndsWith("ies", StringComparison.OrdinalIgnoreCase) ? "allowances" : "allowance";

            if (word.Value.All(char.IsUpper))
                allowance = allowance.ToUpperInvariant();
            else if (char.IsUpper(word.Value[0]))
                allowance = char.ToUpperInvariant(allowance[0]) + allowance[1..];

            var article = match.Groups["article"];
            if (!article.Success)
                return allowance;

            return $"{(char.IsUpper(article.Value[0]) ? "An" : "an")}{match.Groups["space"].Value}{allowance}";
        });
    }

    /// <summary>
    /// Whether the text may hold the word. A quick look, so that the many texts without it cost nothing more.
    /// </summary>
    /// <param name="text">The text</param>
    public static bool Mentions(string text)
    {
        return text?.Contains("subsid", StringComparison.OrdinalIgnoreCase) == true;
    }
}
