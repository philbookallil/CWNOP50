namespace Nop.Plugin.Integration.Odoo.Data;

/// <summary>
/// Centralised timestamp constants for FluentMigrator migrations in this plugin.
/// </summary>
/// <remarks>
/// Format <c>yyyy/MM/dd HH:mm:ss</c>. New migrations append a new <c>const string</c> here and
/// reference it from their <c>[NopMigration]</c> attribute.
/// </remarks>
public static class MigrationVersions
{
    /// <summary>
    /// Initial schema: <c>Odoo_Log</c>, <c>Odoo_LogEvent</c> and <c>Odoo_StoreMapping</c> with their indexes.
    /// </summary>
    public const string InitialSchema = "2026/10/26 00:00:00";

    /// <summary>
    /// <c>Odoo_OrderSend</c>: one row per nop order sent through the addon's import; drops <c>Odoo_OrderMapping</c>.
    /// </summary>
    public const string OrderSend = "2026/12/02 00:00:00";

    /// <summary>
    /// <c>Odoo_OrderShipment</c>: one row per Odoo delivery seen done; <c>Odoo_OrderSend.OdooStoreId</c> and
    /// <c>StatusTriedOnUtc</c>; re-arms the status reads that stopped.
    /// </summary>
    public const string OrderStatus = "2026/12/04 00:00:00";

    /// <summary>
    /// <c>Odoo_OrderShipment.DeliverFailedOnUtc</c> and an index on <c>ShipmentId</c>, for the scheduled step that
    /// marks recorded shipments delivered.
    /// </summary>
    public const string DeliveredStep = "2026/12/14 00:00:00";
}
