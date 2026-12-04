using Nop.Plugin.CW.Dashboard.Areas.Admin.Models;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories;

/// <summary>
/// Prepares the dashboard's admin models.
/// </summary>
public interface IDashboardModelFactory
{
    /// <summary>
    /// Prepares the dashboard page for a scope and its filters.
    /// </summary>
    /// <param name="scope">The store the user may see</param>
    /// <param name="branchId">The branch filter; 0, or a branch not in the store, for every branch</param>
    /// <param name="period">The period filter</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the dashboard model
    /// </returns>
    Task<DashboardModel> PrepareDashboardModelAsync(DashboardScope scope, int branchId, DashboardPeriod period);

    /// <summary>
    /// Fills the store, site and period filters the dashboard and its reports share. A branch not in the store reads
    /// as every branch; an unknown period as FY to date.
    /// </summary>
    Task PrepareFiltersAsync(DashboardFilterModel model, DashboardScope scope, int branchId, DashboardPeriod period);

    /// <summary>
    /// The sections a store shows, in page order: switched on in its settings, built (a section named in the settings
    /// without a class is skipped), and with something to show for the store. The user's own hiding is not applied.
    /// </summary>
    Task<IList<(DashboardSectionSetting Row, IDashboardSection Section)>> GetShownSectionsAsync(DashboardQuery query);

    /// <summary>
    /// Prepares one section for the page to load into its card.
    /// </summary>
    /// <param name="scope">The store the user may see</param>
    /// <param name="systemName">The section's system name</param>
    /// <param name="branchId">The branch filter; a branch not in the store reads as every branch</param>
    /// <param name="period">The period filter</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the section's partial view and model; null when the user has no store, or the
    /// section is unknown, switched off or has nothing to show for the store
    /// </returns>
    Task<(string ViewPath, object Model)?> PrepareSectionAsync(DashboardScope scope, string systemName, int branchId, DashboardPeriod period);

    /// <summary>
    /// Prepares the settings page for the active store scope.
    /// </summary>
    /// <param name="model">A posted model to fill the lists of, or null to load the stored settings</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the settings model
    /// </returns>
    Task<DashboardSettingsModel> PrepareSettingsModelAsync(DashboardSettingsModel model = null);
}
