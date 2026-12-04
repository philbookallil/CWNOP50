namespace Nop.Plugin.CW.Dashboard.Domain;

/// <summary>
/// What one user last did to a section.
/// </summary>
public enum DashboardUserSectionState
{
    Expanded = 1,

    Collapsed = 2,

    /// <summary>
    /// Hidden: honoured only while the store's settings let users hide the section
    /// (<see cref="DashboardSectionState.UserMayHide"/>).
    /// </summary>
    Hidden = 3
}
