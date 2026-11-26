namespace Nop.Plugin.CW.Theme.Standard.Domain;

/// <summary>
/// How wide the CW.Standard page (header, menu, content, footer) is on a desktop screen
/// </summary>
public enum PageWidth
{
    /// <summary>The theme's fixed width: 980 px, and 1200 px on screens of 1367 px and wider (the default)</summary>
    Standard = 0,

    /// <summary>Follows the window up to 1650 px, with a narrower side column</summary>
    Wide = 1
}
