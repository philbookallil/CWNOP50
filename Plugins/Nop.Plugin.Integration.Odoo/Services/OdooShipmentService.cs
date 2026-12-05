using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Core.Events;
using Nop.Data;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Catalog;
using Nop.Services.Orders;
using Nop.Services.Shipping;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <inheritdoc />
/// <remarks>
/// A delivery becomes a nop shipment the way nop's own Add shipment page makes one (items, weight, warehouse, note,
/// events), then is shipped (or made ready for pickup) and delivered with the customer told, and both dates are set to
/// Odoo's date done. Each delivery runs in one read-committed transaction: the <see cref="OdooOrderShipment"/> row is
/// inserted first, and its unique index on order and reference is what stops a second recorder.
/// </remarks>
public class OdooShipmentService : IOdooShipmentService
{
    #region Fields

    protected readonly IEventPublisher _eventPublisher;
    protected readonly IOrderProcessingService _orderProcessingService;
    protected readonly IOrderService _orderService;
    protected readonly IProductService _productService;
    protected readonly IRepository<OdooOrderShipment> _recordRepository;
    protected readonly IShipmentService _shipmentService;

    #endregion

    #region Ctor

    public OdooShipmentService(IEventPublisher eventPublisher,
        IOrderProcessingService orderProcessingService,
        IOrderService orderService,
        IProductService productService,
        IRepository<OdooOrderShipment> recordRepository,
        IShipmentService shipmentService)
    {
        _eventPublisher = eventPublisher;
        _orderProcessingService = orderProcessingService;
        _orderService = orderService;
        _productService = productService;
        _recordRepository = recordRepository;
        _shipmentService = shipmentService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Plans a delivery's shipment from the order as it stands now (inside the transaction, after the row is
    /// inserted, so a recorder that waited on the index plans from the committed shipments).
    /// </summary>
    protected async Task<(OdooShipmentPlan Plan, Dictionary<int, OrderItem> OrderItems)> PlanAsync(Order order, OdooOrderStatusDelivery delivery)
    {
        var orderItems = (await _orderService.GetOrderItemsAsync(order.Id)).ToDictionary(item => item.Id);
        var shippableIds = (await _orderService.GetOrderItemsAsync(order.Id, isShipEnabled: true)).Select(item => item.Id).ToHashSet();

        var plannable = new Dictionary<int, OdooPlannableOrderItem>();
        foreach (var item in orderItems.Values)
        {
            var shippable = shippableIds.Contains(item.Id);
            var canStillAdd = shippable ? await _orderService.GetTotalNumberOfItemsCanBeAddedToShipmentAsync(item) : 0;
            plannable[item.Id] = new OdooPlannableOrderItem(item.Id, shippable, canStillAdd, item.ItemWeight);
        }

        return (OdooOrderShipmentRules.PlanShipment(delivery, plannable), orderItems);
    }

    /// <summary>
    /// Makes, ships and delivers the nop shipment of a delivery.
    /// </summary>
    protected async Task<Shipment> CreateShipmentAsync(Order order, OdooOrderStatusBranch branch, OdooOrderStatusDelivery delivery,
        OdooShipmentPlan plan, IReadOnlyDictionary<int, OrderItem> orderItems)
    {
        var shipment = new Shipment
        {
            OrderId = order.Id,
            TrackingNumber = OdooOrderShipmentRules.TrackingNumber(delivery),
            TotalWeight = plan.TotalWeight,
            AdminComment = $"Recorded from Odoo delivery {delivery.Reference} ({branch.SaleOrder}).",
            CreatedOnUtc = DateTime.UtcNow
        };
        await _shipmentService.InsertShipmentAsync(shipment);

        foreach (var line in plan.Lines)
        {
            // Odoo has its own warehouses: nop's product warehouse, as nop's page uses for a product without several
            var product = await _productService.GetProductByIdAsync(orderItems[line.OrderItemId].ProductId);
            await _shipmentService.InsertShipmentItemAsync(new ShipmentItem
            {
                ShipmentId = shipment.Id,
                OrderItemId = line.OrderItemId,
                Quantity = line.Quantity,
                WarehouseId = product?.WarehouseId ?? 0
            });
        }

        await _orderService.InsertOrderNoteAsync(new OrderNote
        {
            OrderId = order.Id,
            Note = $"Shipment# {shipment.Id} recorded from Odoo delivery {delivery.Reference}.",
            DisplayToCustomer = false,
            CreatedOnUtc = DateTime.UtcNow
        });

        await _eventPublisher.PublishAsync(new ShipmentCreatedEvent(shipment));
        if (!string.IsNullOrWhiteSpace(shipment.TrackingNumber))
            await _eventPublisher.PublishAsync(new ShipmentTrackingNumberSetEvent(shipment));

        if (order.PickupInStore)
            await _orderProcessingService.ReadyForPickupAsync(shipment, true);
        else
            await _orderProcessingService.ShipAsync(shipment, true);

        await _orderProcessingService.DeliverAsync(shipment, true);

        // nop stamps both dates with now and refuses one set before, so Odoo's date goes on afterwards
        var doneOnUtc = delivery.DoneOnUtc ?? DateTime.UtcNow;
        if (order.PickupInStore)
            shipment.ReadyForPickupDateUtc = doneOnUtc;
        else
            shipment.ShippedDateUtc = doneOnUtc;
        shipment.DeliveryDateUtc = doneOnUtc;
        await _shipmentService.UpdateShipmentAsync(shipment);

        return shipment;
    }

    /// <summary>
    /// Records the deliveries of a nop order that is cancelled: a row each, no shipment, so the warning is given once.
    /// </summary>
    protected async Task RecordForCancelledOrderAsync(Order order,
        IList<(OdooOrderStatusBranch Branch, OdooOrderStatusDelivery Delivery)> deliveries, OdooShipmentRecordResult result)
    {
        const string note = "The order is cancelled in nop; Odoo delivered it anyway. Cancel it in Odoo by hand.";

        foreach (var (branch, delivery) in deliveries)
        {
            try
            {
                await _recordRepository.InsertAsync(new OdooOrderShipment
                {
                    NopOrderId = order.Id,
                    DeliveryReference = delivery.Reference,
                    SaleOrder = OdooOrderShipmentRules.Truncate(branch.SaleOrder, 64),
                    Note = note,
                    CreatedOnUtc = DateTime.UtcNow
                }, false);

                result.RecordedWithoutShipment++;
                result.Warnings.Add($"Order {order.CustomOrderNumber}, Odoo delivery {delivery.Reference}: {note}");
            }
            catch (Exception ex)
            {
                // Another read may have written it first
                if (!await IsRecordedAsync(order.Id, delivery.Reference))
                    result.Errors.Add($"Order {order.CustomOrderNumber}, Odoo delivery {delivery.Reference} could not be recorded; it is tried again at the next read: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Whether a delivery is recorded for the order.
    /// </summary>
    protected async Task<bool> IsRecordedAsync(int orderId, string reference) =>
        await _recordRepository.Table.AnyAsync(row => row.NopOrderId == orderId && row.DeliveryReference == reference);

    /// <summary>
    /// Record one done delivery in one transaction: its row, and the nop shipment of the units nop can still add.
    /// The transaction is committed when this method returns, so a caller counting the result counts only what was saved.
    /// </summary>
    /// <returns>The plan, and the shipment made (null when nothing was left to ship)</returns>
    protected async Task<(OdooShipmentPlan Plan, Shipment Shipment)> RecordDeliveryAsync(Order order,
        OdooOrderStatusBranch branch, OdooOrderStatusDelivery delivery)
    {
        using var scope = OdooTransaction.Begin();

        // The row goes in first: its unique index stops a second reader recording the same delivery
        var row = new OdooOrderShipment
        {
            NopOrderId = order.Id,
            DeliveryReference = delivery.Reference,
            SaleOrder = OdooOrderShipmentRules.Truncate(branch.SaleOrder, 64),
            CreatedOnUtc = DateTime.UtcNow
        };
        await _recordRepository.InsertAsync(row, false);

        var (plan, orderItems) = await PlanAsync(order, delivery);

        Shipment shipment = null;
        if (plan.Lines.Count == 0)
            row.Note = OdooOrderShipmentRules.Truncate(
                string.Join(" ", new[] { "Nothing left to record." }.Concat(plan.Warnings)), OdooOrderShipment.NoteMaxLength);
        else
        {
            shipment = await CreateShipmentAsync(order, branch, delivery, plan, orderItems);
            row.ShipmentId = shipment.Id;
            row.Note = plan.Warnings.Count > 0
                ? OdooOrderShipmentRules.Truncate(string.Join(" ", plan.Warnings), OdooOrderShipment.NoteMaxLength)
                : null;
        }

        await _recordRepository.UpdateAsync(row, false);
        scope.Complete();

        return (plan, shipment);
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<OdooShipmentRecordResult> RecordDeliveriesAsync(Order order, OdooOrderStatusResponse status)
    {
        var result = new OdooShipmentRecordResult();
        if (order == null || order.Deleted || status?.Found != true)
            return result;

        var recorded = (await _recordRepository.Table
                .Where(row => row.NopOrderId == order.Id)
                .Select(row => row.DeliveryReference)
                .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var deliveries = OdooOrderShipmentRules.SelectDeliveries(status, recorded);
        if (deliveries.Count == 0)
            return result;

        if (order.OrderStatus == OrderStatus.Cancelled)
        {
            await RecordForCancelledOrderAsync(order, deliveries, result);
            return result;
        }

        foreach (var (branch, delivery) in deliveries)
        {
            var prefix = $"Order {order.CustomOrderNumber}, Odoo delivery {delivery.Reference}";
            try
            {
                var (plan, shipment) = await RecordDeliveryAsync(order, branch, delivery);

                if (shipment == null)
                {
                    result.RecordedWithoutShipment++;
                    result.Warnings.Add($"{prefix}: no shipment made. {string.Join(" ", plan.Warnings)}".TrimEnd());
                    continue;
                }

                result.ShipmentsMade++;
                result.Messages.Add($"{prefix} recorded as shipment #{shipment.Id} ({string.Join(", ", plan.Lines.Select(line => $"item {line.OrderItemId} × {line.Quantity}"))}).");
                result.Warnings.AddRange(plan.Warnings.Select(warning => $"{prefix}: {warning}"));
            }
            catch (Exception ex)
            {
                if (await IsRecordedAsync(order.Id, delivery.Reference))
                    result.Messages.Add($"{prefix} was recorded by another read at the same time.");
                else
                    result.Errors.Add($"{prefix} could not be recorded; it is tried again at the next read: {ex.Message}");

                // nop's request-cached order may hold values the rollback undid: the rest waits for the next read
                break;
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<IList<OdooOrderShipment>> GetRecordedDeliveriesAsync(int orderId) =>
        await _recordRepository.Table.Where(row => row.NopOrderId == orderId).OrderBy(row => row.Id).ToListAsync();

    #endregion
}
