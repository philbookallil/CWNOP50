namespace Nop.Plugin.CW.ThemeCore.Domain.Fonts;

/// <summary>
/// The fonts a store can choose (CW Theme → Font). All are SIL Open Font License fonts from Google Fonts, Latin subset,
/// kept in Content/Fonts/{key}/ with their OFL.txt. Adding a font: put its woff2 file(s) and licence in a new folder and
/// add a line here — the csproj copies the whole Fonts folder.
/// </summary>
public static class CwFontCatalogue
{
    private const string SANS_FALLBACK = "\"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif";

    /// <summary>
    /// The shipped fonts, in the order the admin lists them
    /// </summary>
    public static IReadOnlyList<CwFont> Fonts { get; } =
    [
        new("poppins", "Poppins", "Poppins", SANS_FALLBACK,
        [
            new("400", "poppins-400.woff2"),
            new("500", "poppins-500.woff2"),
            new("600", "poppins-600.woff2"),
            new("700", "poppins-700.woff2")
        ]),
        new("inter", "Inter", "Inter", SANS_FALLBACK, [new("400 700", "inter-variable.woff2")]),
        new("roboto", "Roboto", "Roboto", SANS_FALLBACK, [new("400 700", "roboto-variable.woff2")]),
        new("open-sans", "Open Sans", "Open Sans", SANS_FALLBACK, [new("400 700", "open-sans-variable.woff2")]),
        new("montserrat", "Montserrat", "Montserrat", SANS_FALLBACK, [new("400 700", "montserrat-variable.woff2")]),
        new("lato", "Lato", "Lato", SANS_FALLBACK,
        [
            new("400", "lato-400.woff2"),
            new("700", "lato-700.woff2")
        ])
    ];

    /// <summary>
    /// The font with this key, or null for an empty or unknown key (the theme keeps its own font)
    /// </summary>
    public static CwFont Find(string key)
        => string.IsNullOrWhiteSpace(key)
            ? null
            : Fonts.FirstOrDefault(font => font.Key.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase));
}
