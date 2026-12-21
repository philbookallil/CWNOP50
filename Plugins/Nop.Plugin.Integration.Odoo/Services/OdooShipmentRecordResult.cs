namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// What recording an order's Odoo deliveries did, for the caller to log once the transaction is over: a log row
/// written inside it would roll back with it.
/// </summary>
public class OdooShipmentRecordResult
{
    /// <summary>How many nop shipments were made.</summary>
    public int ShipmentsMade { get; set; }

    /// <summary>How many deliveries were recorded with no shipment (nothing left, or the order is cancelled).</summary>
    public int RecordedWithoutShipment { get; set; }

    /// <summary>How many shipments recorded earlier were marked delivered.</summary>
    public int ShipmentsDelivered { get; set; }

    /// <summary>What was done, one sentence each.</summary>
    public List<string> Messages { get; } = new();

    /// <summary>What was left out, cut or skipped, one sentence each.</summary>
    public List<string> Warnings { get; } = new();

    /// <summary>What failed, one sentence each; the deliveries are tried again at the next read.</summary>
    public List<string> Errors { get; } = new();

    /// <summary>Whether there is anything to log.</summary>
    public bool HasAnythingToLog => Messages.Count > 0 || Warnings.Count > 0 || Errors.Count > 0;
}
