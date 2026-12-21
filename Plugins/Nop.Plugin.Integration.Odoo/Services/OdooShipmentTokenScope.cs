namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Carries the tracking links of the shipment being shipped or delivered from Odoo to the e-mail token, while nop's
/// ship and deliver queue their e-mails. They run inside a transaction, where reading the plugin's tables for the
/// links could wait on, or deadlock with, another order's uncommitted rows; the code that calls them already knows the
/// links.
/// </summary>
public static class OdooShipmentTokenScope
{
    private static readonly AsyncLocal<(int ShipmentId, IList<OdooTrackingLink> Links)?> _current = new();

    /// <summary>
    /// Makes the links current for the shipment until the returned scope is disposed.
    /// </summary>
    public static IDisposable Begin(int shipmentId, IList<OdooTrackingLink> links)
    {
        var previous = _current.Value;
        _current.Value = (shipmentId, links ?? new List<OdooTrackingLink>());
        return new Restore(previous);
    }

    /// <summary>
    /// The links made current for the shipment, or null when none are.
    /// </summary>
    public static IList<OdooTrackingLink> LinksFor(int shipmentId) =>
        _current.Value is { } current && current.ShipmentId == shipmentId ? current.Links : null;

    private sealed class Restore((int ShipmentId, IList<OdooTrackingLink> Links)? previous) : IDisposable
    {
        public void Dispose() => _current.Value = previous;
    }
}
