using Nop.Core;

namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Where one nop order stands with Odoo: one row per order, written by the order send. Odoo keeps the order by its
/// number (<c>Order.CustomOrderNumber</c>), and sending the same number again makes nothing, so this row is the
/// record of what was tried and what Odoo last said, not the guard against a second Odoo order.
/// </summary>
public class OdooOrderSend : BaseEntity
{
    /// <summary>
    /// Gets or sets the nop order id (unique).
    /// </summary>
    public int NopOrderId { get; set; }

    /// <summary>
    /// Gets or sets the nop store of the order.
    /// </summary>
    public int StoreId { get; set; }

    /// <summary>
    /// Gets or sets the state identifier.
    /// </summary>
    public int StateId { get; set; }

    /// <summary>
    /// Gets or sets why the order is held, failed or refused (Odoo's message as given); null once sent.
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    /// Gets or sets how many times the order was sent to Odoo.
    /// </summary>
    public int Attempts { get; set; }

    /// <summary>
    /// Gets or sets when the order was last sent to Odoo (UTC).
    /// </summary>
    public DateTime? LastAttemptOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when the scheduled task tries a failed or held order again (UTC); null once sent or refused.
    /// </summary>
    public DateTime? NextAttemptOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when Odoo first took the order (UTC).
    /// </summary>
    public DateTime? SentOnUtc { get; set; }

    /// <summary>
    /// Gets or sets Odoo's last status answer for the order, as it sent it (JSON).
    /// </summary>
    public string StatusJson { get; set; }

    /// <summary>
    /// Gets or sets when the status was last read (UTC).
    /// </summary>
    public DateTime? StatusReadOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when the status is read next (UTC); null when it is no longer read.
    /// </summary>
    public DateTime? NextStatusReadOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the progress identifier: what the last status says, for the list.
    /// </summary>
    public int ProgressId { get; set; }

    /// <summary>
    /// Gets or sets Odoo's sales orders of the order (one per branch and destination), comma separated, from the last
    /// status.
    /// </summary>
    public string OdooOrderNames { get; set; }

    /// <summary>
    /// Gets or sets when the status first showed the order done: delivered and invoiced, or cancelled (UTC).
    /// </summary>
    public DateTime? DoneOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the Odoo store Odoo took the order in; the status is read there, whatever the store mapping says
    /// later. Null for rows sent before it was kept, which read through the mapping.
    /// </summary>
    public int? OdooStoreId { get; set; }

    /// <summary>
    /// Gets or sets when the status was last asked for (UTC), whether or not an answer came: stamped before Odoo is
    /// called, so a read that fails or times out still counts as a try.
    /// </summary>
    public DateTime? StatusTriedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time of creation (UTC).
    /// </summary>
    public DateTime CreatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time of the last update (UTC).
    /// </summary>
    public DateTime UpdatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the state.
    /// </summary>
    public OdooOrderSendState State
    {
        get => (OdooOrderSendState)StateId;
        set => StateId = (int)value;
    }

    /// <summary>
    /// Gets or sets the progress.
    /// </summary>
    public OdooOrderProgress Progress
    {
        get => (OdooOrderProgress)ProgressId;
        set => ProgressId = (int)value;
    }
}
