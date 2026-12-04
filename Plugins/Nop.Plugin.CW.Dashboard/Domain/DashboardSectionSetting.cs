namespace Nop.Plugin.CW.Dashboard.Domain;

/// <summary>
/// One section's row of the dashboard settings: whether it is shown and how it starts.
/// </summary>
public record DashboardSectionSetting
{
    /// <summary>
    /// The section's system name (<see cref="DashboardSectionNames"/>).
    /// </summary>
    public string SystemName { get; init; }

    /// <summary>
    /// Whether the section is shown at all.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// How the section starts.
    /// </summary>
    public DashboardSectionState DefaultState { get; init; }
}
