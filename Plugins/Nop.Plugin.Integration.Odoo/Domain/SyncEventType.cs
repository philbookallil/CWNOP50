namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Identifies the type of synchronization event.
/// </summary>
public enum SyncEventType
{
    Product = 0,
    Branch = 1,
    Store = 2,
    Department = 3,

    /// <summary>
    /// Sends nop orders to Odoo through the addon's import, and reads their status back.
    /// </summary>
    OrderSend = 4
}
