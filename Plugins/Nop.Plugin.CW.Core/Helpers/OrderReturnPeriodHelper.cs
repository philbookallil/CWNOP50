using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// When an order can take a return: once items have been sent, for a number of days counted from the last parcel sent
/// </summary>
public static class OrderReturnPeriodHelper
{
    #region Methods

    /// <summary>
    /// When a parcel left for the customer
    /// </summary>
    /// <remarks>
    /// A pickup order is never marked as shipped: its parcel has left when the customer collects it, not when it is ready
    /// for pickup. A parcel that is only packed has not left.
    /// </remarks>
    /// <param name="shipment">Shipment</param>
    /// <returns>The date in UTC; null when the parcel has not left</returns>
    public static DateTime? GetSentDateUtc(Shipment shipment)
    {
        ArgumentNullException.ThrowIfNull(shipment);

        return shipment.ShippedDateUtc ?? shipment.DeliveryDateUtc;
    }

    /// <summary>
    /// Whether an order in this status can take a return
    /// </summary>
    /// <remarks>
    /// A complete order can; an order in progress can too, unless the store takes returns for completed orders only. A
    /// pending or cancelled order never can, nor one in progress that needs no shipping: nothing says it was handed over.
    /// </remarks>
    /// <param name="order">Order</param>
    /// <param name="completedOrdersOnly">Whether the store takes returns for completed orders only</param>
    /// <returns>True when the status allows a return</returns>
    public static bool IsStatusAllowed(Order order, bool completedOrdersOnly)
    {
        ArgumentNullException.ThrowIfNull(order);

        return order.OrderStatus switch
        {
            OrderStatus.Complete => true,
            OrderStatus.Processing => !completedOrdersOnly && order.ShippingStatus != ShippingStatus.ShippingNotRequired,
            _ => false
        };
    }

    /// <summary>
    /// The date the days for a return count from
    /// </summary>
    /// <param name="order">Order</param>
    /// <param name="shipments">The order's shipments</param>
    /// <returns>
    /// The date in UTC the last parcel was sent, or the order date for an order that needs no shipping; null when no
    /// parcel has been sent yet, so the order cannot take a return
    /// </returns>
    public static DateTime? GetPeriodStartUtc(Order order, IEnumerable<Shipment> shipments)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(shipments);

        if (order.ShippingStatus == ShippingStatus.ShippingNotRequired)
            return order.CreatedOnUtc;

        return shipments.Max(GetSentDateUtc);
    }

    /// <summary>
    /// Whether a return can still be asked for
    /// </summary>
    /// <param name="periodStartUtc">The date in UTC the days count from</param>
    /// <param name="days">The days the store allows; 0 or less for no limit</param>
    /// <param name="nowUtc">The current date in UTC</param>
    /// <returns>True within the days allowed</returns>
    public static bool IsWithinPeriod(DateTime periodStartUtc, int days, DateTime nowUtc) =>
        days <= 0 || (nowUtc - periodStartUtc).TotalDays < days;

    #endregion
}