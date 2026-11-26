namespace Nop.Plugin.CW.ThemeCore.Services;

/// <summary>
/// Builds the dynamic theme CSS (accent-colour custom properties) for a store.
/// This is the generation seam: Phase 1 inlines the output; Phase 2 can add a
/// file-writer strategy for bulk Custom CSS while reusing this generator.
/// </summary>
public interface ICwThemeCssService
{
    /// <summary>
    /// Generate the store's theme CSS: the @font-face rules of its chosen font (if any), then the
    /// <c>:root { --cw-*: … }</c> custom-property block. Returns an empty string when nothing valid is configured.
    /// </summary>
    /// <param name="storeId">Store identifier (0 = default/all-stores settings)</param>
    /// <param name="fontsBaseUrl">URL of the shipped fonts folder as the browser reaches it (the site's path base
    /// included); null = <see cref="CwThemeCoreDefaults.FontsPath"/></param>
    Task<string> GenerateRootCssAsync(int storeId, string fontsBaseUrl = null);
}
