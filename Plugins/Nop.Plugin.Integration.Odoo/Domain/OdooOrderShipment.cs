using Nop.Core;

namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// One Odoo delivery of a nop order seen done, and the nop shipment it was recorded as. Unique on the order and the
/// delivery's reference, which is what keeps a delivery from being recorded twice; the row stays when an admin edits
/// or deletes the shipment, so the delivery is never recorded again.
/// </summary>
public class OdooOrderShipment : BaseEntity
{
    /// <summary>
    /// The longest note kept.
    /// </summary>
    public const int NoteMaxLength = 400;

    /// <summary>
    /// Gets or sets the nop order id.
    /// </summary>
    public int NopOrderId { get; set; }

    /// <summary>
    /// Gets or sets Odoo's reference of the delivery, e.g. WH/OUT/00148.
    /// </summary>
    public string DeliveryReference { get; set; }

    /// <summary>
    /// Gets or sets the Odoo sales order the delivery belongs to.
    /// </summary>
    public string SaleOrder { get; set; }

    /// <summary>
    /// Gets or sets the nop shipment the delivery was recorded as; null when there was nothing left to record.
    /// </summary>
    public int? ShipmentId { get; set; }

    /// <summary>
    /// Gets or sets why no shipment was made, or what was left out of it.
    /// </summary>
    public string Note { get; set; }

    /// <summary>
    /// Gets or sets the date and time of creation (UTC).
    /// </summary>
    public DateTime CreatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when marking the shipment delivered last failed (UTC); null when it has not, or succeeded since.
    /// The scheduled task leaves the shipment alone for a while after a failure.
    /// </summary>
    public DateTime? DeliverFailedOnUtc { get; set; }
}
