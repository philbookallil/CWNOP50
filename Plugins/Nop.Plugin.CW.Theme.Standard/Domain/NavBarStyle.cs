namespace Nop.Plugin.CW.Theme.Standard.Domain;

/// <summary>
/// How the CW.Standard main navigation bar is drawn on a desktop screen (below that width the menu is a drawer)
/// </summary>
public enum NavBarStyle
{
    /// <summary>Light grey items with dark text (the theme's default)</summary>
    Light = 0,

    /// <summary>Full-width bar in the store's dark colour, white text</summary>
    Dark = 1,

    /// <summary>Full-width bar in the store's primary colour, white text</summary>
    Brand = 2
}
