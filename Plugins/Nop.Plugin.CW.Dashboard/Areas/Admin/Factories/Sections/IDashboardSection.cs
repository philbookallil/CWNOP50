using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// One section of the dashboard: whether it applies to a store, its model and its partial view.
/// </summary>
/// <remarks>
/// Every implementation is registered in <c>NopStartup</c> and named in <c>DashboardSectionNames</c>; the page and
/// the settings page find it from there. A section the settings switch off is never asked.
/// </remarks>
public interface IDashboardSection
{
    /// <summary>
    /// The section's system name (<c>DashboardSectionNames</c>).
    /// </summary>
    string SystemName { get; }

    /// <summary>
    /// The partial view that draws the model.
    /// </summary>
    string ViewPath { get; }

    /// <summary>
    /// Whether the section has anything to show for the store: false while the feature it reads is off.
    /// </summary>
    Task<bool> IsAvailableAsync(DashboardQuery query);

    /// <summary>
    /// The section's model.
    /// </summary>
    Task<object> PrepareModelAsync(DashboardQuery query);
}
