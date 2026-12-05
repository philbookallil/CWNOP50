namespace Nop.Plugin.Integration.Odoo.Models.Orders;

/// <summary>
/// The Odoo card of an order page, admin or storefront: Odoo's last status answer, already in words, local times and
/// links. The storefront card leaves out what is for the warehouse and the admins (see <see cref="IsAdmin"/>).
/// </summary>
public record OdooOrderStatusModel
{
    public int OrderId { get; set; }

    /// <summary>Whether this is the admin card.</summary>
    public bool IsAdmin { get; set; }

    /// <summary>Whether Odoo's answer could be read and has the order.</summary>
    public bool HasStatus { get; set; }

    /// <summary>Where the order stands with Odoo (admin).</summary>
    public string Summary { get; set; }

    /// <summary>Why the order is held, failed or refused (admin).</summary>
    public string Message { get; set; }

    /// <summary>When the status was last read, in the user's time; null when never.</summary>
    public string StatusReadOn { get; set; }

    /// <summary>Whether the card should read the status once the page has loaded (admin).</summary>
    public bool ReadOnOpen { get; set; }

    /// <summary>Whether the user may send and refresh (admin, <c>Send orders to Odoo</c>).</summary>
    public bool CanManage { get; set; }

    /// <summary>Whether Refresh status is offered: Odoo took the order.</summary>
    public bool CanRefresh { get; set; }

    /// <summary>Whether Send is offered: the order is live and Odoo has not taken it.</summary>
    public bool CanSend { get; set; }

    public List<OdooBranchOrderModel> BranchOrders { get; set; } = new();

    public List<OdooInvoiceModel> Invoices { get; set; } = new();
}

/// <summary>
/// One Odoo sales order of the order.
/// </summary>
public record OdooBranchOrderModel
{
    public string SaleOrder { get; set; }

    public string Branch { get; set; }

    public string Destination { get; set; }

    public string Kind { get; set; }

    /// <summary>Odoo's state of the sales order, as Odoo gives it (admin).</summary>
    public string State { get; set; }

    public bool IsCancelled { get; set; }

    public string DeliveryStatus { get; set; }

    /// <summary>What is wrong with the delivery address (admin).</summary>
    public string AddressToCheck { get; set; }

    public List<OdooLineModel> Lines { get; set; } = new();

    public List<OdooDeliveryModel> Deliveries { get; set; } = new();
}

/// <summary>
/// An order line with what was ordered, shipped and is still to come.
/// </summary>
public record OdooLineModel
{
    public string Product { get; set; }

    public string PackName { get; set; }

    public string PoNumber { get; set; }

    public string CostCentre { get; set; }

    public string Ordered { get; set; }

    public string Shipped { get; set; }

    public string ToCome { get; set; }
}

/// <summary>
/// A transfer of a sales order, with the nop shipment it was recorded as.
/// </summary>
public record OdooDeliveryModel
{
    public string Reference { get; set; }

    /// <summary>The state in words: shipped on a date, ready to ship, being prepared, cancelled.</summary>
    public string StateText { get; set; }

    /// <summary>Odoo's state as Odoo gives it (admin).</summary>
    public string State { get; set; }

    public bool IsDone { get; set; }

    public string BackorderOf { get; set; }

    public string ScheduledOn { get; set; }

    public string DoneOn { get; set; }

    public string Address { get; set; }

    public string Carrier { get; set; }

    public List<OdooLinkModel> ConNotes { get; set; } = new();

    /// <summary>Odoo's tracking reference, shown only when the delivery has no con note.</summary>
    public OdooLinkModel Tracking { get; set; }

    public string Weight { get; set; }

    public List<OdooBoxModel> Boxes { get; set; } = new();

    /// <summary>Everything in the delivery; shown when it was not boxed.</summary>
    public List<OdooItemModel> Items { get; set; } = new();

    /// <summary>Whether the delivery was recorded in nop (admin).</summary>
    public bool IsRecorded { get; set; }

    /// <summary>The nop shipment it was recorded as; null when none was made (admin).</summary>
    public int? ShipmentId { get; set; }

    /// <summary>Whether that shipment still exists in nop (admin).</summary>
    public bool ShipmentExists { get; set; }

    /// <summary>Whether the user may open nop's shipment page (admin, <c>Shipments view</c>).</summary>
    public bool CanViewShipment { get; set; }

    /// <summary>Why no shipment was made, or what was left out (admin).</summary>
    public string RecordedNote { get; set; }
}

/// <summary>
/// A con note number and its tracking link, when there is one.
/// </summary>
public record OdooLinkModel(string Text, string Url);

/// <summary>
/// An outer box of a delivery.
/// </summary>
public record OdooBoxModel
{
    public string Name { get; set; }

    public string Type { get; set; }

    public string Number { get; set; }

    public string Weight { get; set; }

    public OdooLinkModel ConNote { get; set; }

    public List<OdooSatchelModel> Satchels { get; set; } = new();

    public List<OdooItemModel> Items { get; set; } = new();
}

/// <summary>
/// A packname's satchel inside a box.
/// </summary>
public record OdooSatchelModel
{
    public string Name { get; set; }

    public string PackName { get; set; }

    public string Department { get; set; }

    public List<OdooItemModel> Items { get; set; } = new();
}

/// <summary>
/// A quantity of a product.
/// </summary>
public record OdooItemModel(string Product, string Quantity);

/// <summary>
/// A posted invoice or credit note.
/// </summary>
public record OdooInvoiceModel
{
    public string Number { get; set; }

    /// <summary>Invoice or credit note, in words.</summary>
    public string Type { get; set; }

    /// <summary>Odoo's state, as Odoo gives it (admin).</summary>
    public string State { get; set; }

    public string PaymentState { get; set; }

    /// <summary>The amount with Odoo's currency code, never converted.</summary>
    public string Amount { get; set; }

    public string Date { get; set; }

    public string BranchOrders { get; set; }
}
