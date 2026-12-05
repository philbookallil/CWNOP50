using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Orders;

namespace Nop.Plugin.Integration.Odoo.Factories;

/// <summary>
/// Prepares the Odoo cards of the order pages from the status answer kept on the send row. Never calls Odoo.
/// </summary>
public interface IOdooOrderStatusModelFactory
{
    /// <summary>
    /// The admin card: where the order stands, the buttons the user may use, every branch order with its lines,
    /// deliveries (and the nop shipment each was recorded as), boxes and invoices.
    /// </summary>
    /// <param name="order">The order</param>
    /// <param name="send">Its send row; null when it was never tried</param>
    Task<OdooOrderStatusModel> PrepareAdminModelAsync(Order order, OdooOrderSend send);

    /// <summary>
    /// The storefront card; null when there is nothing to show (not taken by Odoo, or no answer that has the order).
    /// </summary>
    /// <param name="order">The order</param>
    /// <param name="send">Its send row; null when it was never tried</param>
    Task<OdooOrderStatusModel> PreparePublicModelAsync(Order order, OdooOrderSend send);
}
