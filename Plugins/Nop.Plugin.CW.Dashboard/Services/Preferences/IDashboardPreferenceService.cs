using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Services.Preferences;

/// <summary>
/// The current user's own choices on the dashboard: which sections they collapsed, expanded or hid.
/// </summary>
/// <remarks>
/// Kept per customer, for every store alike (a section is the same section in every store), in the generic
/// attribute <see cref="DashboardDefaults.SectionStatesAttribute"/>.
/// </remarks>
public interface IDashboardPreferenceService
{
    /// <summary>
    /// The current user's choices, by section system name.
    /// </summary>
    Task<IDictionary<string, DashboardUserSectionState>> GetSectionStatesAsync();

    /// <summary>
    /// Records the current user's choice for a section. An unknown section or state is ignored.
    /// </summary>
    /// <returns>Whether it was recorded</returns>
    Task<bool> SaveSectionStateAsync(string systemName, DashboardUserSectionState state);

    /// <summary>
    /// Brings back every section the current user hid. Their collapse choices stay.
    /// </summary>
    Task ShowHiddenSectionsAsync();
}
