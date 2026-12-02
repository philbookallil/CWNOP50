namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// What Odoo's last status answer says about a sent order, summed up for the Orders page.
/// </summary>
public enum OdooOrderProgress
{
    /// <summary>No status read yet.</summary>
    None = 0,

    /// <summary>A branch order is not fully delivered.</summary>
    InProgress = 10,

    /// <summary>Every branch order not cancelled is fully delivered; one is not invoiced yet.</summary>
    Shipped = 20,

    /// <summary>Every branch order not cancelled is fully delivered and invoiced.</summary>
    Invoiced = 30,

    /// <summary>Every branch order is cancelled in Odoo.</summary>
    Cancelled = 40
}
