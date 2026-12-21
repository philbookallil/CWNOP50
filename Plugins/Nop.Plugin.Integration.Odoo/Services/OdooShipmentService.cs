using Nop.Core;
using Nop.Core.Caching;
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
/// events), then is shipped with the customer told, its shipped date set to Odoo's date done. It is marked delivered
/// at once for a pickup order, when <see cref="OdooSettings.MarkDeliveredAfterDays"/> is 0, or when Odoo shipped it
/// longer ago than those days (a status read late); otherwise the scheduled task marks it delivered that many days
/// later (<see cref="MarkDueShipmentsDeliveredAsync"/>), since Odoo reports when a delivery leaves, not when it
/// arrives. Each delivery runs in one read-committed transaction: the <see cref="OdooOrderShipment"/> row is inserted
/// first, and its unique index on order and reference is what stops a second recorder.
/// </remarks>
public class OdooShipmentService : IOdooShipmentService
{
    #region Fields

    protected readonly IEventPublisher _eventPublisher;
    protected readonly ILocker _locker;
    protected readonly IOrderProcessingService _orderProcessingService;
    protected readonly IOrderService _orderService;
    protected readonly IProductService _productService;
    protected readonly IRepository<OdooOrderSend> _sendRepository;
    protected readonly IRepository<OdooOrderShipment> _recordRepository;
    protected readonly IRepository<Order> _orderRepository;
    protected readonly IRepository<Shipment> _shipmentRepository;
    protected readonly IShipmentService _shipmentService;
    protected readonly IShortTermCacheManager _shortTermCacheManager;
    protected readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OdooShipmentService(IEventPublisher eventPublisher,
        ILocker locker,
        IOrderProcessingService orderProcessingService,
        IOrderService orderService,
        IProductService productService,
        IRepository<OdooOrderSend> sendRepository,
        IRepository<OdooOrderShipment> recordRepository,
        IRepository<Order> orderRepository,
        IRepository<Shipment> shipmentRepository,
        IShipmentService shipmentService,
        IShortTermCacheManager shortTermCacheManager,
        OdooSettings settings)
    {
        _eventPublisher = eventPublisher;
        _locker = locker;
        _orderProcessingService = orderProcessingService;
        _orderService = orderService;
        _productService = productService;
        _sendRepository = sendRepository;
        _recordRepository = recordRepository;
        _orderRepository = orderRepository;
        _shipmentRepository = shipmentRepository;
        _shipmentService = shipmentService;
        _shortTermCacheManager = shortTermCacheManager;
        _settings = settings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Now, in UTC: what a status read compares Odoo's done date with.
    /// </summary>
    protected virtual DateTime UtcNow => DateTime.UtcNow;

    /// <summary>
    /// Forgets nop's request-cached copy of an order after a rollback: nop's ship and deliver may have cached it with
    /// the values the rollback undid, and a later save in the same request (the next read, the next task step) would
    /// write them back.
    /// </summary>
    protected void ForgetCachedOrder(int orderId) =>
        _shortTermCacheManager.Remove(NopEntityCacheDefaults<Order>.ByIdCacheKey.Key, orderId);

    /// <summary>
    /// The tracking links of a recorded delivery, from the order's kept status answer; read before a transaction opens.
    /// </summary>
    protected async Task<IList<OdooTrackingLink>> GetTrackingLinksAsync(OdooOrderShipment row)
    {
        var statusJson = await _sendRepository.Table
            .Where(send => send.NopOrderId == row.NopOrderId)
            .Select(send => send.StatusJson)
            .FirstOrDefaultAsync();

        return OdooTrackingLinks.FromStatus(statusJson, row.DeliveryReference, OdooTrackingLinks.ParseTable(_settings.CourierTrackingUrls));
    }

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
    /// Makes and ships the nop shipment of a delivery, and delivers it when it is not left for the scheduled task.
    /// </summary>
    /// <param name="row">The delivery's row; it is given the shipment, so the e-mails nop sends later (an admin's resend)
    /// find the delivery through it</param>
    protected async Task<Shipment> CreateShipmentAsync(Order order, OdooOrderStatusBranch branch, OdooOrderStatusDelivery delivery,
        OdooShipmentPlan plan, IReadOnlyDictionary<int, OrderItem> orderItems, OdooOrderShipment row)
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

        row.ShipmentId = shipment.Id;
        await _recordRepository.UpdateAsync(row, false);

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

        // The e-mails nop queues below read their tracking links from here, not from the tables this transaction holds
        var links = OdooTrackingLinks.ForDelivery(delivery, OdooTrackingLinks.ParseTable(_settings.CourierTrackingUrls));
        using var tokenScope = OdooShipmentTokenScope.Begin(shipment.Id, links);

        if (order.PickupInStore)
            await _orderProcessingService.ReadyForPickupAsync(shipment, true);
        else
            await _orderProcessingService.ShipAsync(shipment, true);

        // A pickup is in the customer's hands when Odoo marks it done. A courier delivery waits the set days from
        // Odoo's done date, so one Odoo shipped longer ago (a status read late) is delivered now, as the scheduled
        // task would have
        var days = OdooOrderShipmentRules.DeliveredAfterDays(_settings);
        var doneOnUtc = delivery.DoneOnUtc ?? DateTime.UtcNow;
        var deliverAtDoneDate = order.PickupInStore || days == 0;
        var deliveredLate = !deliverAtDoneDate && doneOnUtc <= OdooOrderShipmentRules.ShippedOnOrBefore(UtcNow, days);
        if (deliverAtDoneDate || deliveredLate)
            await _orderProcessingService.DeliverAsync(shipment, true);

        if (deliveredLate)
            await _orderService.InsertOrderNoteAsync(new OrderNote
            {
                OrderId = order.Id,
                Note = OdooOrderShipmentRules.DeliveredNote(shipment.Id, doneOnUtc, days),
                DisplayToCustomer = false,
                CreatedOnUtc = DateTime.UtcNow
            });

        // nop stamps the dates with now and refuses one set before, so Odoo's date goes on afterwards; the
        // delivered step counts its days from it. A delivery made late keeps nop's date, as the step's do
        if (order.PickupInStore)
            shipment.ReadyForPickupDateUtc = doneOnUtc;
        else
            shipment.ShippedDateUtc = doneOnUtc;
        if (deliverAtDoneDate)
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
            shipment = await CreateShipmentAsync(order, branch, delivery, plan, orderItems, row);
            row.Note = plan.Warnings.Count > 0
                ? OdooOrderShipmentRules.Truncate(string.Join(" ", plan.Warnings), OdooOrderShipment.NoteMaxLength)
                : null;
        }

        await _recordRepository.UpdateAsync(row, false);
        scope.Complete();

        return (plan, shipment);
    }

    /// <summary>
    /// Marks one shipment recorded from Odoo delivered in one transaction, with nop's e-mail and an order note.
    /// </summary>
    /// <param name="links">The delivery's tracking links, for the "Delivered" e-mail</param>
    /// <returns>Whether it was marked; false when it was delivered, or is gone, by the time the lock was taken</returns>
    protected async Task<bool> DeliverRecordedShipmentAsync(OdooOrderShipment row, int days, IList<OdooTrackingLink> links)
    {
        using var scope = OdooTransaction.Begin();

        // Read again under the lock: an admin may have marked it delivered, or deleted it, since the list was read
        var shipment = await _shipmentService.GetShipmentByIdAsync(row.ShipmentId ?? 0);
        if (shipment?.ShippedDateUtc == null || shipment.DeliveryDateUtc.HasValue)
            return false;

        using (OdooShipmentTokenScope.Begin(shipment.Id, links))
            await _orderProcessingService.DeliverAsync(shipment, true);

        await _orderService.InsertOrderNoteAsync(new OrderNote
        {
            OrderId = shipment.OrderId,
            Note = OdooOrderShipmentRules.DeliveredNote(shipment.Id, shipment.ShippedDateUtc.Value, days),
            DisplayToCustomer = false,
            CreatedOnUtc = DateTime.UtcNow
        });

        if (row.DeliverFailedOnUtc.HasValue)
        {
            row.DeliverFailedOnUtc = null;
            await _recordRepository.UpdateAsync(row, false);
        }

        scope.Complete();
        return true;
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

                var lines = string.Join(", ", plan.Lines.Select(line => $"item {line.OrderItemId} × {line.Quantity}"));
                var days = OdooOrderShipmentRules.DeliveredAfterDays(_settings);
                var delivered = !shipment.DeliveryDateUtc.HasValue
                    ? $" Shipped; marked delivered {days} day(s) after Odoo shipped it."
                    : !order.PickupInStore && days > 0
                        ? $" Shipped and marked delivered: Odoo shipped it more than {days} day(s) ago."
                        : string.Empty;
                result.ShipmentsMade++;
                result.Messages.Add($"{prefix} recorded as shipment #{shipment.Id} ({lines}).{delivered}");
                result.Warnings.AddRange(plan.Warnings.Select(warning => $"{prefix}: {warning}"));
            }
            catch (Exception ex)
            {
                if (await IsRecordedAsync(order.Id, delivery.Reference))
                    result.Messages.Add($"{prefix} was recorded by another read at the same time.");
                else
                    result.Errors.Add($"{prefix} could not be recorded; it is tried again at the next read: {ex.Message}");

                // nop's request-cached order may hold values the rollback undid: forgotten, and the rest waits for
                // the next read
                ForgetCachedOrder(order.Id);
                break;
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<OdooShipmentRecordResult> MarkDueShipmentsDeliveredAsync(DateTime nowUtc, int days, int batchSize, DateTime stopAtUtc)
    {
        var result = new OdooShipmentRecordResult();

        var shippedOnOrBefore = OdooOrderShipmentRules.ShippedOnOrBefore(nowUtc, days);
        var failedOnOrBefore = OdooOrderShipmentRules.FailedOnOrBefore(nowUtc);
        var cancelled = (int)OrderStatus.Cancelled;

        // Only shipments recorded from Odoo: a shipment an admin added by hand has no row
        var due = await (from row in _recordRepository.Table
                         join shipment in _shipmentRepository.Table on row.ShipmentId equals (int?)shipment.Id
                         join order in _orderRepository.Table on shipment.OrderId equals order.Id
                         where (row.DeliverFailedOnUtc == null || row.DeliverFailedOnUtc <= failedOnOrBefore)
                               && shipment.ShippedDateUtc != null
                               && shipment.ShippedDateUtc <= shippedOnOrBefore
                               && shipment.DeliveryDateUtc == null
                               && !order.Deleted
                               && order.OrderStatusId != cancelled
                               && !order.PickupInStore
                         orderby shipment.ShippedDateUtc, shipment.Id
                         select new { Row = row, order.CustomOrderNumber })
            .Take(batchSize)
            .ToListAsync();

        var stoppedOrders = new HashSet<int>();

        foreach (var item in due)
        {
            if (DateTime.UtcNow >= stopAtUtc)
                break;

            var row = item.Row;
            if (stoppedOrders.Contains(row.NopOrderId))
                continue;

            var prefix = $"Order {item.CustomOrderNumber}, shipment #{row.ShipmentId} (Odoo delivery {row.DeliveryReference})";

            // One order's shipments are recorded and delivered one at a time; a taken lock waits for the next run
            await _locker.PerformActionWithLockAsync(OdooOrderShipmentRules.LockKey(row.NopOrderId), OdooOrderShipmentRules.RecordLockTime,
                async () =>
                {
                    try
                    {
                        var links = await GetTrackingLinksAsync(row);
                        if (!await DeliverRecordedShipmentAsync(row, days, links))
                            return;

                        result.ShipmentsDelivered++;
                        result.Messages.Add($"{prefix} marked delivered.");
                    }
                    catch (Exception ex)
                    {
                        // nop's request-cached order may hold values the rollback undid: forgotten, and its other
                        // shipments wait
                        ForgetCachedOrder(row.NopOrderId);
                        stoppedOrders.Add(row.NopOrderId);
                        result.Errors.Add($"{prefix} could not be marked delivered; it is tried again in {OdooOrderShipmentRules.DeliverRetryAfter.TotalHours:0} hours: {ex.Message}");

                        try
                        {
                            row.DeliverFailedOnUtc = DateTime.UtcNow;
                            await _recordRepository.UpdateAsync(row, false);
                        }
                        catch (Exception stampEx)
                        {
                            result.Errors.Add($"{prefix}: the failure could not be noted, so it is tried again at the next run: {stampEx.Message}");
                        }
                    }
                });
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<IList<OdooOrderShipment>> GetRecordedDeliveriesAsync(int orderId) =>
        await _recordRepository.Table.Where(row => row.NopOrderId == orderId).OrderBy(row => row.Id).ToListAsync();

    #endregion
}
