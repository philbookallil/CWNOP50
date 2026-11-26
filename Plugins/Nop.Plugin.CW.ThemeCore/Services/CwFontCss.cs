using System.Text;
using Nop.Plugin.CW.ThemeCore.Domain.Fonts;

namespace Nop.Plugin.CW.ThemeCore.Services;

/// <summary>
/// Writes the @font-face rules of a shipped font. Every value comes from the fixed <see cref="CwFontCatalogue"/>, never
/// from a setting's text, so a stored value cannot inject CSS.
/// </summary>
public static class CwFontCss
{
    /// <summary>
    /// Append the font's @font-face rules
    /// </summary>
    /// <param name="builder">The CSS being written</param>
    /// <param name="font">The font</param>
    /// <param name="fontsBaseUrl">URL of the shipped fonts folder as the browser reaches it, without a trailing slash</param>
    public static void AppendFontFaces(StringBuilder builder, CwFont font, string fontsBaseUrl)
    {
        foreach (var face in font.Faces)
        {
            builder.Append("@font-face{font-family:\"").Append(font.Family)
                .Append("\";font-style:normal;font-weight:").Append(face.Weight)
                .Append(";font-display:swap;src:url(\"").Append(fontsBaseUrl).Append('/').Append(font.Key).Append('/')
                .Append(face.FileName).Append("\") format(\"woff2\");}");
        }
    }
}
