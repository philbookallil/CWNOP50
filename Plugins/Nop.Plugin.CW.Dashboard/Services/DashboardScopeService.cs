using Nop.Core;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Dashboard.Services.Security;
using Nop.Services.Security;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Dashboard.Services;

/// <summary>
/// Decides which store's dashboard the current user sees.
/// </summary>
public class DashboardScopeService : IDashboardScopeService
{
    #region Fields

    protected readonly IMultiStoreService _multiStoreService;
    protected readonly IPackNameService _packNameService;
    protected readonly IPermissionService _permissionService;
    protected readonly IStoreContext _storeContext;
    protected readonly IStoreService _storeService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public DashboardScopeService(IMultiStoreService multiStoreService,
        IPackNameService packNameService,
        IPermissionService permissionService,
        IStoreContext storeContext,
        IStoreService storeService,
        IWorkContext workContext)
    {
        _multiStoreService = multiStoreService;
        _packNameService = packNameService;
        _permissionService = permissionService;
        _storeContext = storeContext;
        _storeService = storeService;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<DashboardScope> GetScopeAsync(int requestedStoreId = 0)
    {
        if (await _permissionService.AuthorizeAsync(DashboardPermissionConfigManager.VIEW_ALL_STORES))
        {
            var store = requestedStoreId > 0 ? await _storeService.GetStoreByIdAsync(requestedStoreId) : null;
            store ??= await _storeContext.GetCurrentStoreAsync();

            return new DashboardScope(store.Id, true);
        }

        if (!await _permissionService.AuthorizeAsync(DashboardPermissionConfigManager.VIEW_OWN_STORE))
            return DashboardScope.None;

        // The requested store is ignored: a manager sees their own store only
        var customer = await _workContext.GetCurrentCustomerAsync();
        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);
        if (packName is not { Manager: true })
            return DashboardScope.None;

        var storeId = await _multiStoreService.GetManagerStoreIdAsync(packName.Id);

        return storeId > 0 ? new DashboardScope(storeId.Value, false) : DashboardScope.None;
    }

    #endregion
}
