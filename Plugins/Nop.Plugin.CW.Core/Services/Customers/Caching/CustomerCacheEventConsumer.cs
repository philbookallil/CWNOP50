using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Gdpr;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Services.Caching;
using Nop.Services.Events;

namespace Nop.Plugin.CW.Core.Services.Customers.Caching;

/// <summary>
/// Clears what the branches keep about a customer when the customer is deleted, by the ordinary delete or by the permanent
/// one (GDPR)
/// </summary>
/// <remarks>
/// The permanent delete saves the customer as deleted, so it publishes an updated event and
/// <see cref="CustomerPermanentlyDeleted"/>, never the deleted event the ordinary delete publishes.
/// </remarks>
public partial class CustomerCacheEventConsumer : CacheEventConsumer<Customer>, IConsumer<CustomerPermanentlyDeleted>
{
    #region Utilities

    /// <summary>
    /// Clears the staff counts of the branches and the customer's branch
    /// </summary>
    /// <param name="customerId">The deleted customer's identifier</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task ClearBranchCacheAsync(int customerId)
    {
        await RemoveByPrefixAsync(BranchServicesDefaults.BranchStaffCountPrefix);
        await RemoveAsync(BranchServicesDefaults.BranchByCustomerIdCacheKey, customerId);
    }

    /// <summary>
    /// Clear cache by entity event type
    /// </summary>
    /// <param name="entity">Entity</param>
    /// <param name="entityEventType">Entity event type</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected override async Task ClearCacheAsync(Customer entity, EntityEventType entityEventType)
    {
        if (entityEventType == EntityEventType.Delete)
            await ClearBranchCacheAsync(entity.Id);

        await base.ClearCacheAsync(entity, entityEventType);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Handles a customer being permanently deleted (GDPR)
    /// </summary>
    /// <param name="eventMessage">The event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task HandleEventAsync(CustomerPermanentlyDeleted eventMessage)
    {
        await ClearBranchCacheAsync(eventMessage.CustomerId);
    }

    #endregion
}