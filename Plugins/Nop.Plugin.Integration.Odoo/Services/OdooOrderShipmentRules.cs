using System.Globalization;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// A nop order item as the shipment plan sees it.
/// </summary>
/// <param name="OrderItemId">The order item's id</param>
/// <param name="IsShipEnabled">Whether nop ships its product</param>
/// <param name="CanStillAdd">How many units nop can still add to a shipment: ordered less what every shipment holds</param>
/// <param name="ItemWeight">The weight of one unit, as nop keeps it on the order item</param>
public record OdooPlannableOrderItem(int OrderItemId, bool IsShipEnabled, int CanStillAdd, decimal? ItemWeight);

/// <summary>
/// A line of a planned shipment.
/// </summary>
public record OdooShipmentPlanLine(int OrderItemId, int Quantity);

/// <summary>
/// What one Odoo delivery becomes in nop: the shipment's lines and weight, and why anything was left out.
/// </summary>
public class OdooShipmentPlan
{
    /// <summary>The shipment's lines; empty when nothing is left to ship.</summary>
    public List<OdooShipmentPlanLine> Lines { get; } = new();

    /// <summary>What was left out or cut, one sentence each.</summary>
    public List<string> Warnings { get; } = new();

    /// <summary>The shipment's weight as nop works it out; null when no line has a weight.</summary>
    public decimal? TotalWeight { get; set; }
}

/// <summary>
/// The rules of recording Odoo's deliveries as nop shipments, with no nop or Odoo dependency, so they can be
/// unit-tested.
/// </summary>
public static class OdooOrderShipmentRules
{
    /// <summary>
    /// The deliveries to record: done, with a reference, of a sales order Odoo has not cancelled, not recorded yet;
    /// oldest first, so a backorder comes after the delivery it is the rest of.
    /// </summary>
    /// <param name="status">The status answer</param>
    /// <param name="recordedReferences">The references already recorded for the order</param>
    public static IList<(OdooOrderStatusBranch Branch, OdooOrderStatusDelivery Delivery)> SelectDeliveries(
        OdooOrderStatusResponse status, ISet<string> recordedReferences)
    {
        if (status?.Found != true)
            return new List<(OdooOrderStatusBranch, OdooOrderStatusDelivery)>();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        return status.Branches
            .Where(branch => !branch.IsCancelled)
            .SelectMany(branch => branch.Deliveries.Select(delivery => (Branch: branch, Delivery: delivery)))
            .Where(pair => pair.Delivery.IsDone
                && !string.IsNullOrWhiteSpace(pair.Delivery.Reference)
                && pair.Delivery.Reference.Length <= 64
                && !recordedReferences.Contains(pair.Delivery.Reference))
            .Where(pair => seen.Add(pair.Delivery.Reference))
            .OrderBy(pair => pair.Delivery.DoneOnUtc ?? DateTime.MaxValue)
            .ThenBy(pair => pair.Delivery.Reference, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Whether a found status answer has a done delivery on a sales order Odoo has not cancelled.
    /// </summary>
    public static bool HasDoneDelivery(OdooOrderStatusResponse status) =>
        status?.Found == true
        && status.Branches.Any(branch => !branch.IsCancelled && branch.Deliveries.Any(delivery => delivery.IsDone));

    /// <summary>
    /// Plans the nop shipment of one delivery from its items: only items of the order whose product nop ships, in
    /// whole units, and never more than nop can still add, so a unit an admin already shipped by hand is not shipped
    /// again.
    /// </summary>
    /// <param name="delivery">The delivery</param>
    /// <param name="orderItems">Every item of the nop order, by id</param>
    public static OdooShipmentPlan PlanShipment(OdooOrderStatusDelivery delivery, IReadOnlyDictionary<int, OdooPlannableOrderItem> orderItems)
    {
        var plan = new OdooShipmentPlan();
        var quantities = new Dictionary<int, int>();
        var order = new List<int>();

        foreach (var item in delivery.Items)
        {
            if (item.OrderItemId is not int orderItemId || !orderItems.TryGetValue(orderItemId, out var orderItem))
            {
                plan.Warnings.Add($"Line '{item.LineId}' ({item.Product}) is not an item of this order; left out.");
                continue;
            }

            if (!orderItem.IsShipEnabled)
            {
                plan.Warnings.Add($"Line {orderItemId} ({item.Product}) is not shipped in nop; left out.");
                continue;
            }

            if (item.Quantity is not decimal quantity || quantity <= 0 || quantity != decimal.Truncate(quantity) || quantity > int.MaxValue)
            {
                plan.Warnings.Add($"Line {orderItemId} ({item.Product}): quantity {item.Quantity} is not a whole number above 0; left out.");
                continue;
            }

            if (!quantities.ContainsKey(orderItemId))
            {
                quantities[orderItemId] = 0;
                order.Add(orderItemId);
            }

            quantities[orderItemId] = (int)Math.Min((long)quantities[orderItemId] + (long)quantity, int.MaxValue);
        }

        foreach (var orderItemId in order)
        {
            var orderItem = orderItems[orderItemId];
            var wanted = quantities[orderItemId];
            var quantity = Math.Min(wanted, Math.Max(orderItem.CanStillAdd, 0));

            if (quantity < wanted)
                plan.Warnings.Add(quantity == 0
                    ? $"Line {orderItemId}: all {wanted} already in nop shipments."
                    : $"Line {orderItemId}: {wanted - quantity} of {wanted} already in nop shipments; {quantity} recorded.");

            if (quantity <= 0)
                continue;

            plan.Lines.Add(new OdooShipmentPlanLine(orderItemId, quantity));

            if (orderItem.ItemWeight is decimal weight)
                plan.TotalWeight = (plan.TotalWeight ?? 0) + weight * quantity;
        }

        return plan;
    }

    /// <summary>
    /// The nop shipment's tracking number: the delivery's con note numbers, distinct and in Odoo's order, comma
    /// separated; else Odoo's tracking reference; else null.
    /// </summary>
    public static string TrackingNumber(OdooOrderStatusDelivery delivery)
    {
        var numbers = delivery.ConNotes
            .Select(note => note.Number?.Trim())
            .Where(number => !string.IsNullOrEmpty(number))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (numbers.Count > 0)
            return string.Join(", ", numbers);

        return string.IsNullOrWhiteSpace(delivery.Tracking) ? null : delivery.Tracking.Trim();
    }

    /// <summary>
    /// Cuts a text to a column's length.
    /// </summary>
    public static string Truncate(string text, int maxLength) =>
        text == null || text.Length <= maxLength ? text : text[..maxLength];

    /// <summary>
    /// How long recording an order's deliveries, or marking its shipments delivered, holds the order's lock (each
    /// shipment's transaction may take up to a minute).
    /// </summary>
    public static readonly TimeSpan RecordLockTime = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long a shipment whose marking as delivered failed is left alone before it is tried again.
    /// </summary>
    public static readonly TimeSpan DeliverRetryAfter = TimeSpan.FromHours(6);

    /// <summary>
    /// The lock an order's shipments are recorded and marked delivered under, one at a time.
    /// </summary>
    public static string LockKey(int orderId) => $"Odoo.OrderShipments.{orderId}";

    /// <summary>
    /// Whether a number of days is one the delivered setting takes.
    /// </summary>
    public static bool IsValidDeliveredAfterDays(int days) => days is >= 0 and <= OdooSettings.MaxMarkDeliveredAfterDays;

    /// <summary>
    /// The days to wait as the settings hold them, kept to 0–60 however they were saved (an edit on All settings is not checked).
    /// </summary>
    public static int DeliveredAfterDays(OdooSettings settings) =>
        Math.Clamp(settings?.MarkDeliveredAfterDays ?? OdooSettings.DefaultMarkDeliveredAfterDays, 0, OdooSettings.MaxMarkDeliveredAfterDays);

    /// <summary>
    /// The latest shipped date a shipment may have to be marked delivered now.
    /// </summary>
    public static DateTime ShippedOnOrBefore(DateTime nowUtc, int days) => nowUtc.AddDays(-Math.Max(days, 0));

    /// <summary>
    /// The latest failure a shipment may have had to be tried again now.
    /// </summary>
    public static DateTime FailedOnOrBefore(DateTime nowUtc) => nowUtc - DeliverRetryAfter;

    /// <summary>
    /// The order note of a shipment the scheduled task marked delivered.
    /// </summary>
    /// <param name="shipmentId">The shipment</param>
    /// <param name="shippedOnUtc">When Odoo shipped it</param>
    /// <param name="days">The delivered setting's days</param>
    public static string DeliveredNote(int shipmentId, DateTime shippedOnUtc, int days)
    {
        var wait = days > 0
            ? $"after the {days}-day wait it is taken as delivered"
            : "Odoo's shipments are taken as delivered at once";

        return $"Shipment# {shipmentId} marked delivered: Odoo shipped it on {shippedOnUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC; {wait}. Odoo has not reported the delivery.";
    }

    /// <summary>
    /// Whether a shipment recorded from Odoo is due to be marked delivered.
    /// </summary>
    /// <param name="shippedOnUtc">When Odoo shipped it (the shipment's shipped date); null when not shipped</param>
    /// <param name="deliveredOnUtc">The shipment's delivery date; null when not delivered</param>
    /// <param name="failedOnUtc">When marking it delivered last failed; null when it has not</param>
    /// <param name="nowUtc">Now</param>
    /// <param name="days">The delivered setting's days</param>
    public static bool IsDueForDelivery(DateTime? shippedOnUtc, DateTime? deliveredOnUtc, DateTime? failedOnUtc,
        DateTime nowUtc, int days) =>
        shippedOnUtc.HasValue
        && !deliveredOnUtc.HasValue
        && shippedOnUtc.Value <= ShippedOnOrBefore(nowUtc, days)
        && (!failedOnUtc.HasValue || failedOnUtc.Value <= FailedOnOrBefore(nowUtc));
}
