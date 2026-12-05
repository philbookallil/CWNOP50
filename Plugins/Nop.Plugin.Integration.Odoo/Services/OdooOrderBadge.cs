using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The colour and title of an order's Odoo badge on the admin order lists. Pure, so it is unit-tested; the text
/// ("Odoo: {status}") is the summary's status, put in words by the caller.
/// </summary>
/// <param name="Colour">The class of nop's <c>grid-report-item</c>: yellow, red, blue, green or grey.</param>
/// <param name="Title">The hover text: the message of a held, failed or refused order, otherwise the sales orders.</param>
public record OdooOrderBadge(string Colour, string Title)
{
    /// <summary>
    /// The badge of one order; null for an order never sent (a site with history would badge every old order).
    /// </summary>
    /// <param name="summary">Where the order stands with Odoo.</param>
    /// <param name="send">Its send row.</param>
    /// <param name="toCancelTitle">The hover text of an order cancelled in nop that Odoo still has.</param>
    public static OdooOrderBadge For(OdooOrderSyncSummary summary, OdooOrderSend send, string toCancelTitle)
    {
        if (summary == null || send == null)
            return null;

        return summary.Status switch
        {
            OdooOrderSyncSummary.Held => new("yellow", send.Message),
            OdooOrderSyncSummary.Failed or OdooOrderSyncSummary.Refused => new("red", send.Message),
            OdooOrderSyncSummary.Sent or OdooOrderSyncSummary.InProgress => new("blue", send.OdooOrderNames),
            OdooOrderSyncSummary.Shipped or OdooOrderSyncSummary.Invoiced => new("green", send.OdooOrderNames),
            OdooOrderSyncSummary.CancelledInOdoo => new("grey", send.OdooOrderNames),
            OdooOrderSyncSummary.ToCancel => new("red", toCancelTitle),
            _ => null
        };
    }
}
