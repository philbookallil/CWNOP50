using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Records Odoo's done deliveries as nop shipments, shipped, and marks them delivered later.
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
    /// Marks delivered, oldest shipped first, the shipments recorded from Odoo that were shipped the given number of
    /// days ago or more and are not delivered yet (not those of a pickup, cancelled or deleted order, and not one whose
    /// marking failed in the last hours). Each in its own transaction under its order's lock, with nop's e-mail and an
    /// order note; after a failure the order's other shipments wait for the next run. Calls nothing in Odoo. Logs
    /// nothing: the result says what to log. Must run inside an HTTP request, as recording does.
    /// </summary>
    /// <param name="nowUtc">Now</param>
    /// <param name="days">The delivered setting's days; 0 takes every shipment still waiting</param>
    /// <param name="batchSize">The most shipments taken</param>
    /// <param name="stopAtUtc">No shipment is started after this</param>
    Task<OdooShipmentRecordResult> MarkDueShipmentsDeliveredAsync(DateTime nowUtc, int days, int batchSize, DateTime stopAtUtc);

    /// <summary>
    /// The deliveries recorded for an order.
    /// </summary>
    Task<IList<OdooOrderShipment>> GetRecordedDeliveriesAsync(int orderId);
}
