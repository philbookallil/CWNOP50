using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The sync-state filter of the Orders page.
/// </summary>
public enum OdooOrderSyncFilter
{
    /// <summary>Every order.</summary>
    All = 0,

    /// <summary>Never tried: no send recorded.</summary>
    NotSent = 1,

    /// <summary>Taken by Odoo.</summary>
    Sent = 2,

    /// <summary>Held, failed or refused: something stops the order going.</summary>
    NeedsAttention = 3,

    /// <summary>Cancelled or deleted in nop after Odoo took it, while Odoo's last status shows it not cancelled.</summary>
    ToCancel = 4
}

/// <summary>
/// Sends nop orders to Odoo through the addon's import, one call per order, and reads their status back.
/// </summary>
public interface IOrderSyncService
{
    /// <summary>
    /// One page of the Orders page's list, newest first: every order, sent or not, plus deleted orders Odoo took and
    /// has not cancelled.
    /// </summary>
    /// <param name="paymentStatusId">0 all, otherwise a nop payment status.</param>
    Task<IPagedList<Order>> SearchOrdersAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0,
        int pageIndex = 0, int pageSize = int.MaxValue);

    /// <summary>
    /// The ids of the orders the list shows with these filters that a send would act on: not cancelled or deleted,
    /// and not yet taken by Odoo.
    /// </summary>
    Task<IList<int>> GetSendableOrderIdsAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0);

    /// <summary>
    /// The send rows of the given orders.
    /// </summary>
    Task<IList<OdooOrderSend>> GetSendsAsync(IList<int> orderIds);

    /// <summary>
    /// Sends the given orders now, whatever the automatic send says: an order Odoo refused is sent again, one it took
    /// is left alone, one that cannot go is held with the reason.
    /// </summary>
    Task<OrderSyncResult> SendOrdersAsync(int logEventId, IReadOnlyList<int> orderIds);

    /// <summary>
    /// Reads one sent order's status from Odoo now.
    /// </summary>
    /// <returns>What happened, for the admin.</returns>
    Task<string> RefreshStatusAsync(int orderId);

    /// <summary>
    /// The send row an order's Odoo card draws; when asked, first reads the status again if it is stale (sent, not
    /// done, last tried over 15 minutes ago), the connection is set up, the order is not deleted or cancelled, and no
    /// other request is reading it.
    /// </summary>
    /// <returns>The send row; null when the order was never sent.</returns>
    Task<OdooOrderSend> GetStatusCardAsync(int orderId, bool readIfStale);

    /// <summary>
    /// The scheduled run: sends the orders that may go (when the automatic send is on) and reads the statuses that are
    /// due. Writes a sync log event only when there is something to do.
    /// </summary>
    Task RunScheduledAsync();

    /// <summary>
    /// The scheduled task's other step: marks delivered the shipments recorded from Odoo whose days have passed
    /// (<see cref="Domain.OdooSettings.MarkDeliveredAfterDays"/>; with 0, every one still waiting). Calls nothing in
    /// Odoo, so it runs whatever the connection settings say. Writes a sync log event only when something happened; a
    /// shipment that fails is logged there, and only a sync log that cannot be written throws.
    /// </summary>
    Task MarkShipmentsDeliveredAsync();
}

/// <summary>
/// The result of an order run, per nop order: Created when Odoo took it, Updated when its status was read, Skipped
/// otherwise (held, failed, refused, nothing to do).
/// </summary>
public record OrderSyncResult(int Created, int Updated, int Skipped)
{
    public int Processed => Created + Updated + Skipped;
}
