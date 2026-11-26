using System.Text;
using System.Text.RegularExpressions;
using Nop.Plugin.CW.ThemeCore.Domain.BrandDesigner;

namespace Nop.Plugin.CW.ThemeCore.Services.BrandDesigner.Ai;

/// <summary>
/// Keeps only the CSS a theme's catalogue allows. The prompt asks the AI to stay inside the catalogue; this makes it
/// so. A rule is kept when every class it names is a catalogue area and it names at least one; <c>:root</c> may set
/// catalogue tokens only; <c>@media</c> is looked into and every other at-rule is dropped. It runs on CSS the
/// sanitizer has already cleaned, and what it keeps is still only a draft the admin reviews.
/// </summary>
internal static partial class BrandAiCssFilter
{
    #region Utilities

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\.(-?[_a-zA-Z][\w-]*)")]
    private static partial Regex ClassName();

    private sealed record Rule(string Prelude, string Body);

    /// <summary>Split CSS into top-level rules, matching braces and stepping over quoted text.</summary>
    private static List<Rule> SplitRules(string css)
    {
        var rules = new List<Rule>();
        var prelude = new StringBuilder();
        var i = 0;
        while (i < css.Length)
        {
            var c = css[i];
            if (c == '{')
            {
                var end = MatchingBrace(css, i);
                rules.Add(new Rule(prelude.ToString().Trim(), css[(i + 1)..end]));
                prelude.Clear();
                i = end + 1;
            }
            else if (c == ';')
            {
                //a statement without a block (@charset, @import): nothing the catalogue allows
                if (prelude.ToString().Trim().Length > 0)
                    rules.Add(new Rule(prelude.ToString().Trim(), null));
                prelude.Clear();
                i++;
            }
            else
            {
                prelude.Append(c);
                i++;
            }
        }

        if (prelude.ToString().Trim().Length > 0)
            rules.Add(new Rule(prelude.ToString().Trim(), null));

        return rules;
    }

    /// <summary>The index of the brace closing the one at <paramref name="open"/>, or the last index when it never closes.</summary>
    private static int MatchingBrace(string css, int open)
    {
        var depth = 0;
        char quote = default;
        for (var i = open; i < css.Length; i++)
        {
            var c = css[i];
            if (quote != default)
            {
                if (c == quote)
                    quote = default;
                continue;
            }

            switch (c)
            {
                case '"' or '\'':
                    quote = c;
                    break;
                case '{':
                    depth++;
                    break;
                case '}':
                    if (--depth == 0)
                        return i;
                    break;
            }
        }

        return css.Length - 1;
    }

    /// <summary>The declarations of a <c>:root</c> block that set a catalogue token.</summary>
    private static string KeepTokens(string body, HashSet<string> tokens)
    {
        var kept = body.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(declaration =>
            {
                var colon = declaration.IndexOf(':');
                return colon > 0 && tokens.Contains(declaration[..colon].Trim());
            })
            .ToList();

        return kept.Count == 0 ? null : string.Join(" ", kept.Select(declaration => declaration + ";"));
    }

    private static bool IsRoot(string selector) => selector is ":root" or "html";

    /// <summary>
    /// Whether one selector stays inside the catalogue. Ids, attribute selectors and escapes are refused outright:
    /// each is a way to reach an element the catalogue does not list.
    /// </summary>
    private static bool IsAllowed(string selector, HashSet<string> classes)
    {
        if (selector.Length == 0 || selector.IndexOfAny(['#', '[', '\\', '*', '{', '}']) >= 0)
            return false;

        var named = ClassName().Matches(selector).Select(match => match.Groups[1].Value).ToList();
        return named.Count > 0 && named.All(classes.Contains);
    }

    private static void Filter(string css, HashSet<string> classes, HashSet<string> tokens, StringBuilder kept, IList<string> dropped, string indent)
    {
        foreach (var rule in SplitRules(css))
        {
            if (rule.Body is null)
            {
                dropped.Add(rule.Prelude);
                continue;
            }

            if (rule.Prelude.StartsWith('@'))
            {
                if (!rule.Prelude.StartsWith("@media", StringComparison.OrdinalIgnoreCase) || indent.Length > 0)
                {
                    dropped.Add(rule.Prelude);
                    continue;
                }

                var inner = new StringBuilder();
                Filter(rule.Body, classes, tokens, inner, dropped, "    ");
                if (inner.Length > 0)
                    kept.Append(rule.Prelude).AppendLine(" {").Append(inner).AppendLine("}");

                continue;
            }

            var selectors = rule.Prelude.Split(',', StringSplitOptions.TrimEntries);
            string body;
            if (selectors.All(IsRoot))
                body = KeepTokens(rule.Body, tokens);
            else if (selectors.All(selector => IsAllowed(selector, classes)))
                body = rule.Body.Trim();
            else
                body = null;

            if (string.IsNullOrEmpty(body))
            {
                dropped.Add(rule.Prelude);
                continue;
            }

            kept.Append(indent).Append(rule.Prelude).Append(" { ").Append(body).AppendLine(" }");
        }
    }

    #endregion

    #region Methods

    /// <summary>
    /// The part of <paramref name="css"/> the catalogue allows.
    /// </summary>
    /// <param name="css">CSS the sanitizer has already cleaned</param>
    /// <param name="catalogue">The theme's catalogue</param>
    /// <param name="dropped">The selector or at-rule of each rule that was removed</param>
    /// <returns>The CSS to show the admin; empty when nothing was allowed</returns>
    public static string Apply(string css, BrandAiCatalogue catalogue, out IList<string> dropped)
    {
        dropped = new List<string>();
        if (string.IsNullOrWhiteSpace(css) || catalogue is null)
            return string.Empty;

        var classes = catalogue.Selectors
            .SelectMany(entry => ClassName().Matches(entry.Selector ?? string.Empty).Select(match => match.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        var tokens = catalogue.Tokens
            .Where(token => !string.IsNullOrWhiteSpace(token.Name))
            .Select(token => token.Name.Trim())
            .ToHashSet(StringComparer.Ordinal);

        var kept = new StringBuilder();
        Filter(Comment().Replace(css, string.Empty), classes, tokens, kept, dropped, string.Empty);

        return kept.ToString().Trim();
    }

    #endregion
}
