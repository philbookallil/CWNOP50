using Nop.Plugin.CW.Theme.Standard.Domain;
using Nop.Plugin.CW.ThemeCore.Settings;

namespace Nop.Plugin.CW.Theme.Standard.Settings;

/// <summary>
/// Per-store settings specific to the CW.Standard theme. Inherits the shared base from
/// CW.ThemeCore (Pattern C — DLL reference). The theme reads these by setting key
/// (`standardthemesettings.*`, enums stored by name) and adjusts its CSS tokens accordingly.
/// </summary>
public class StandardThemeSettings : BaseCwThemeSettings
{
    /// <summary>How wide the page is on desktop screens.</summary>
    public PageWidth PageWidth { get; set; }

    /// <summary>How the header's main row is drawn.</summary>
    public HeaderStyle HeaderStyle { get; set; }

    /// <summary>How the navigation bar is drawn on desktop screens.</summary>
    public NavBarStyle NavBarStyle { get; set; }

    /// <summary>How the footer is drawn.</summary>
    public FooterStyle FooterStyle { get; set; }

    /// <summary>Show the home page's featured categories on a full-width band in the store's dark colour.</summary>
    public bool HomeCategoriesBand { get; set; }

    /// <summary>Show a quantity box with -/+ before the add-to-cart button on product cards and on the product page.</summary>
    public bool QuantityBox { get; set; }

    /// <summary>Use square corners instead of rounded.</summary>
    public bool SquareCorners { get; set; }
}
