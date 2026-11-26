namespace Nop.Plugin.CW.ThemeCore.Domain.Fonts;

/// <summary>
/// A font the plugin ships and serves from the store itself (Content/Fonts/{Key}/).
/// </summary>
/// <param name="Key">Setting value and folder name, e.g. "poppins"</param>
/// <param name="Name">Name shown in the admin dropdown</param>
/// <param name="Family">CSS font-family name the @font-face rules declare</param>
/// <param name="Fallback">Font stack written after the family, used while the file loads and for missing glyphs</param>
/// <param name="Faces">The files: one per static weight, or one variable file covering a weight range</param>
public record CwFont(string Key, string Name, string Family, string Fallback, IReadOnlyList<CwFontFace> Faces);

/// <summary>
/// One @font-face of a <see cref="CwFont"/>.
/// </summary>
/// <param name="Weight">The CSS font-weight value: "400" for a static file, "400 700" for a variable one</param>
/// <param name="FileName">The woff2 file in the font's folder</param>
public record CwFontFace(string Weight, string FileName);
