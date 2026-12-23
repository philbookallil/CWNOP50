using Nop.Core.Domain.Customers;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The delivery address of orders without a packname in the stores that deliver them only to the customer's branch
/// </summary>
public interface IBranchDeliveryService
{
    /// <summary>
    /// Whether the store's orders without a packname go only to the customer's branch
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the store is limited
    /// </returns>
    Task<bool> IsLimitedAsync(int storeId);

    /// <summary>
    /// Whether the customer has a branch of the store that orders can go to. Asked of a limited store
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when there is one
    /// </returns>
    Task<bool> HasBranchAddressAsync(Customer customer, int storeId);

    /// <summary>
    /// Makes the branch's address the customer's shipping address, adding the customer's own copy of it when they have none
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the delivery, or null, with nothing changed, when the store is not limited or the customer
    /// has no branch of it that orders can go to
    /// </returns>
    Task<BranchDelivery> SetDeliveryAddressAsync(Customer customer, int storeId);
}
