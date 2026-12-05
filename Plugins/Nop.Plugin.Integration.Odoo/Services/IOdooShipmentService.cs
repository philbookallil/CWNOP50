using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Records Odoo's done deliveries as nop shipments, shipped and delivered.
/// </summary>
public interface IOdooShipmentService
{
    /// <summary>
    /// Records every done delivery of the status answer not recorded yet, each in its own transaction, oldest first.
    /// After a failure the order's remaining deliveries wait for the next read. Logs nothing: the result says what to
    /// log. Must run inside an HTTP request (nop's e-mail links and shipment consumers read it).
    /// </summary>
    /// <param name="order">The nop order</param>
    /// <param name="status">Its status answer, found</param>
    Task<OdooShipmentRecordResult> RecordDeliveriesAsync(Order order, OdooOrderStatusResponse status);

    /// <summary>
    /// The deliveries recorded for an order.
    /// </summary>
    Task<IList<OdooOrderShipment>> GetRecordedDeliveriesAsync(int orderId);
}
