using Nop.Core.Domain.Customers;
using Nop.Services.Security;

namespace Nop.Plugin.CW.Dashboard.Services.Security;

/// <summary>
/// The dashboard's permissions. nop adds a permission it does not have yet when the application starts.
/// </summary>
public class DashboardPermissionConfigManager : IPermissionConfigManager
{
    /// <summary>
    /// The dashboard of the user's own store: the store of the list their manager packname is in. No store picker.
    /// </summary>
    public const string VIEW_OWN_STORE = "CW.Dashboard.ViewOwnStore";

    /// <summary>
    /// The dashboard of any store, with a store picker.
    /// </summary>
    public const string VIEW_ALL_STORES = "CW.Dashboard.ViewAllStores";

    /// <summary>
    /// The dashboard settings page.
    /// </summary>
    public const string CONFIGURE = "CW.Dashboard.Configure";

    /// <summary>
    /// Gets all permission configurations
    /// </summary>
    public IList<PermissionConfig> AllConfigs => new List<PermissionConfig>
    {
        new("Admin area. CW Dashboard. View own store", VIEW_OWN_STORE, nameof(StandardPermission.Reports)),
        new("Admin area. CW Dashboard. View all stores", VIEW_ALL_STORES, nameof(StandardPermission.Reports), NopCustomerDefaults.AdministratorsRoleName),
        new("Admin area. CW Dashboard. Configure", CONFIGURE, nameof(StandardPermission.Reports), NopCustomerDefaults.AdministratorsRoleName),
    };
}
