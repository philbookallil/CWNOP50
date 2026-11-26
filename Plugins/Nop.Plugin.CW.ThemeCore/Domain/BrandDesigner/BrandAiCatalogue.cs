namespace Nop.Plugin.CW.ThemeCore.Domain.BrandDesigner;

/// <summary>
/// What a theme lets the AI assistant write CSS for, declared in its <c>cw-theme.json</c>: the design tokens it may
/// set and the page areas it may style. A theme without one gets colours and button shape only, because without a
/// list the AI would guess at the storefront's markup and its CSS would break on the next upgrade.
/// </summary>
public class BrandAiCatalogue
{
    /// <summary>CSS custom properties the AI may set on <c>:root</c>.</summary>
    public List<BrandAiCatalogueToken> Tokens { get; set; } = new();

    /// <summary>Page areas the AI may write rules for.</summary>
    public List<BrandAiCatalogueSelector> Selectors { get; set; } = new();

    /// <summary>Whether the catalogue offers anything to write CSS for.</summary>
    public bool IsEmpty => Tokens.Count == 0 && Selectors.Count == 0;
}

/// <summary>A design token of the theme.</summary>
public class BrandAiCatalogueToken
{
    /// <summary>The custom property, e.g. <c>--cws-radius</c>.</summary>
    public string Name { get; set; }

    /// <summary>What it controls, for the AI.</summary>
    public string Description { get; set; }
}

/// <summary>A page area of the theme.</summary>
public class BrandAiCatalogueSelector
{
    /// <summary>A single class selector, e.g. <c>.cw-footer</c>.</summary>
    public string Selector { get; set; }

    /// <summary>What it is, for the AI.</summary>
    public string Description { get; set; }
}
