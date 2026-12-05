using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Where a nop order stands with Odoo, as one row of the Orders page shows it, and what may be done with it from
/// there. Pure: built from the order's state and its send row, so it is unit-tested.
/// </summary>
/// <param name="Status">The words shown in the status column.</param>
/// <param name="CanSend">Whether the row offers Send: the order is live in nop and Odoo has not taken it.</param>
/// <param name="CanRefresh">Whether the row offers Refresh status: Odoo took the order.</param>
public record OdooOrderSyncSummary(string Status, bool CanSend, bool CanRefresh)
{
    public const string NotSent = "Not sent";
    public const string Held = "Held";
    public const string Failed = "Failed";
    public const string Refused = "Refused";
    public const string Sent = "Sent";
    public const string InProgress = "In progress";
    public const string Shipped = "Shipped";
    public const string Invoiced = "Invoiced";
    public const string CancelledInOdoo = "Cancelled in Odoo";
    public const string ToCancel = "To cancel in Odoo";
    public const string NotSentCancelled = "Not sent (cancelled)";

    /// <summary>
    /// The summary of one order.
    /// </summary>
    /// <param name="cancelledOrDeleted">Whether the order is cancelled or deleted in nop.</param>
    /// <param name="send">Its send row; null when it was never tried.</param>
    public static OdooOrderSyncSummary For(bool cancelledOrDeleted, OdooOrderSend send)
    {
        var sent = send?.State == OdooOrderSendState.Sent;

        // Odoo has no cancel the eStore may call: a cancelled order Odoo took is cancelled there by hand
        if (cancelledOrDeleted)
            return sent
                ? new(send.Progress == OdooOrderProgress.Cancelled ? CancelledInOdoo : ToCancel, CanSend: false, CanRefresh: true)
                : new(NotSentCancelled, false, false);

        if (send == null)
            return new(NotSent, CanSend: true, CanRefresh: false);

        return send.State switch
        {
            OdooOrderSendState.Held => new(Held, true, false),
            OdooOrderSendState.Failed => new(Failed, true, false),
            OdooOrderSendState.Refused => new(Refused, true, false),
            _ => new(send.Progress switch
            {
                OdooOrderProgress.InProgress => InProgress,
                OdooOrderProgress.Shipped => Shipped,
                OdooOrderProgress.Invoiced => Invoiced,
                OdooOrderProgress.Cancelled => CancelledInOdoo,
                _ => Sent
            }, false, true)
        };
    }
}
