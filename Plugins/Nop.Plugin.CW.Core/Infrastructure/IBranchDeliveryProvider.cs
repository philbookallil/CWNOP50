using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;

namespace Nop.Plugin.CW.Core.Infrastructure;

/// <summary>
/// Lets another plugin limit a store's orders without a packname to the customer's branch: the system the orders go to
/// takes them at the address it keeps for the branch, and nowhere else. Without a provider no store is limited
/// </summary>
public interface IBranchDeliveryProvider
{
    /// <summary>
    /// Whether the store's orders without a packname go only to the customer's branch
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the store is limited
    /// </returns>
    Task<bool> AppliesToStoreAsync(int storeId);

    /// <summary>
    /// The address of the branch those orders go to
    /// </summary>
    /// <param name="branch">A branch of a limited store</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address, or null when the branch has none the orders can go to
    /// </returns>
    Task<Address> GetBranchAddressAsync(Branch branch);
}
