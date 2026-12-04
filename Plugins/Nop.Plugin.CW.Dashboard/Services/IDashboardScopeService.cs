namespace Nop.Plugin.CW.Dashboard.Services;

/// <summary>
/// Decides which store's dashboard the current user sees.
/// </summary>
public interface IDashboardScopeService
{
    /// <summary>
    /// The current user's scope. A user allowed every store gets the requested store when it exists, else the
    /// current store. A manager gets the store of their own packname's list whatever was requested.
    /// </summary>
    /// <param name="requestedStoreId">The store the request asked for; 0 for none</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the scope; <see cref="DashboardScope.None"/> when the user has no store to see
    /// </returns>
    Task<DashboardScope> GetScopeAsync(int requestedStoreId = 0);
}
