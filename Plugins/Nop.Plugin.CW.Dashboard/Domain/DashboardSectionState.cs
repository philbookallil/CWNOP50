namespace Nop.Plugin.CW.Dashboard.Domain;

/// <summary>
/// How a dashboard section starts when the page opens.
/// </summary>
public enum DashboardSectionState
{
    /// <summary>
    /// Shown open; the user may collapse it.
    /// </summary>
    Expand = 1,

    /// <summary>
    /// Shown collapsed; the user may open it.
    /// </summary>
    Collapse = 2,

    /// <summary>
    /// Shown open with no collapse control.
    /// </summary>
    AlwaysShow = 3,

    /// <summary>
    /// Shown open; the user may collapse it or hide it altogether.
    /// </summary>
    UserMayHide = 4
}
