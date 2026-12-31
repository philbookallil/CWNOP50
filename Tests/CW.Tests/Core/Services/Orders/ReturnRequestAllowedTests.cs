using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Shipping;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Orders;
using Nop.Services.Shipping;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// When the customer can ask for a return: once items have been sent, for the store's days counted from the last parcel
/// </summary>
[TestFixture]
public class ReturnRequestAllowedTests
{
    private ReturnRequestSettings _settings = null!;
    private List<Shipment> _shipments = null!;
    private Dictionary<int, int> _returnable = null!;
    private OrderProcessingOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = new ReturnRequestSettings { ReturnRequestsEnabled = true, NumberOfDaysReturnRequestAvailable = 30 };
        _shipments = [];
        _returnable = new Dictionary<int, int> { [100] = 1 };

        var shipmentService = new Mock<IShipmentService>();
        shipmentService.Setup(service => service.GetShipmentsByOrderIdAsync(10, null, null, 0)).ReturnsAsync(() => _shipments);

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(service => service.GetReturnableQuantitiesAsync(It.IsAny<Order>())).ReturnsAsync(() => _returnable);

        //what nop's own rule reads
        var returnRequestService = new Mock<IReturnRequestService>();
        returnRequestService.Setup(service => service.GetReturnRequestAvailabilityAsync(10)).ReturnsAsync(() => new ReturnRequestAvailability
        {
            ReturnableOrderItems = [new ReturnableOrderItem { OrderItem = new OrderItem { Id = 100, Quantity = 2 }, AvailableQuantityForReturn = 2 }]
        });

        _service = TestObject.Create<OrderProcessingOverrideService>();
        TestObject.Set(_service, "_returnRequestSettings", _settings);
        TestObject.Set(_service, "_shipmentService", shipmentService.Object);
        TestObject.Set(_service, "_exchangeService", exchangeService.Object);
        TestObject.Set(_service, "_returnRequestService", returnRequestService.Object);
    }

    private static Order PlacedOrder(OrderStatus status, ShippingStatus shipping, int placedDaysAgo = 1) => new()
    {
        Id = 10,
        OrderStatus = status,
        ShippingStatus = shipping,
        PaymentStatus = PaymentStatus.Paid,
        CreatedOnUtc = DateTime.UtcNow.AddDays(-placedDaysAgo)
    };

    private void Sent(double daysAgo) => _shipments.Add(new Shipment { OrderId = 10, ShippedDateUtc = DateTime.UtcNow.AddDays(-daysAgo) });

    private void Packed() => _shipments.Add(new Shipment { OrderId = 10 });

    private Task<bool> AllowedAsync(Order order) => _service.IsReturnRequestAllowedAsync(order);

    [Test]
    public async Task An_order_in_progress_takes_a_return_once_a_parcel_was_sent()
    {
        Sent(1);
        Packed();

        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.PartiallyShipped))).Should().BeTrue();
    }

    [Test]
    public async Task An_order_in_progress_with_nothing_sent_takes_none()
    {
        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.NotYetShipped))).Should().BeFalse();
    }

    [Test]
    public async Task A_parcel_that_is_only_packed_does_not_open_the_return()
    {
        Packed();

        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.NotYetShipped))).Should().BeFalse();
    }

    [TestCase(OrderStatus.Pending)]
    [TestCase(OrderStatus.Cancelled)]
    public async Task A_pending_or_cancelled_order_takes_none(OrderStatus status)
    {
        Sent(1);

        (await AllowedAsync(PlacedOrder(status, ShippingStatus.Shipped))).Should().BeFalse();
    }

    [Test]
    public async Task The_days_count_from_the_last_parcel_not_from_the_order()
    {
        Sent(50);
        Sent(5);

        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 60))).Should().BeTrue();
    }

    [Test]
    public async Task The_return_closes_when_the_days_since_the_last_parcel_are_over()
    {
        Sent(50);
        Sent(31);

        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 60))).Should().BeFalse();
    }

    [Test]
    public async Task With_no_number_of_days_an_old_order_still_takes_a_return()
    {
        _settings.NumberOfDaysReturnRequestAvailable = 0;
        Sent(900);

        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 901))).Should().BeTrue();
    }

    [Test]
    public async Task A_store_that_takes_returns_for_completed_orders_only_keeps_that()
    {
        _settings.ReturnRequestsForCompletedOrdersOnly = true;
        Sent(5);

        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.PartiallyShipped))).Should().BeFalse();
        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 60))).Should().BeTrue("the days still count from the last parcel");
    }

    [Test]
    public async Task An_order_that_needs_no_shipping_counts_from_the_order_date_once_complete()
    {
        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.ShippingNotRequired, placedDaysAgo: 29))).Should().BeTrue();
        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.ShippingNotRequired, placedDaysAgo: 31))).Should().BeFalse();
        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.ShippingNotRequired))).Should().BeFalse();
    }

    [Test]
    public async Task A_complete_order_with_nothing_sent_takes_none()
    {
        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.NotYetShipped))).Should().BeFalse();
    }

    [Test]
    public async Task A_pickup_order_takes_a_return_once_collected()
    {
        var parcel = new Shipment { OrderId = 10, ReadyForPickupDateUtc = DateTime.UtcNow.AddDays(-3) };
        _shipments.Add(parcel);
        var order = PlacedOrder(OrderStatus.Processing, ShippingStatus.NotYetShipped);
        order.PickupInStore = true;

        (await AllowedAsync(order)).Should().BeFalse("it is ready, not collected");

        parcel.DeliveryDateUtc = DateTime.UtcNow.AddDays(-1);
        (await AllowedAsync(order)).Should().BeTrue();
    }

    [Test]
    public async Task Nothing_left_to_return_closes_the_return()
    {
        //the parcel sent was returned; the rest of the order is still to be sent
        Sent(1);
        _returnable.Clear();

        (await AllowedAsync(PlacedOrder(OrderStatus.Processing, ShippingStatus.PartiallyShipped))).Should().BeFalse();
    }

    [Test]
    public async Task An_unpaid_order_takes_a_return_of_what_was_sent()
    {
        Sent(1);
        var order = PlacedOrder(OrderStatus.Processing, ShippingStatus.Delivered);
        order.PaymentStatus = PaymentStatus.Pending;

        (await AllowedAsync(order)).Should().BeTrue();
    }

    [Test]
    public async Task Returns_switched_off_a_deleted_order_and_no_order_take_none()
    {
        Sent(1);
        var order = PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered);

        (await AllowedAsync(null!)).Should().BeFalse();

        order.Deleted = true;
        (await AllowedAsync(order)).Should().BeFalse();

        order.Deleted = false;
        _settings.ReturnRequestsEnabled = false;
        (await AllowedAsync(order)).Should().BeFalse();
    }

    [Test]
    public async Task A_pickup_orders_days_count_from_the_collection()
    {
        _shipments.Add(new Shipment { OrderId = 10, ReadyForPickupDateUtc = DateTime.UtcNow.AddDays(-40), DeliveryDateUtc = DateTime.UtcNow.AddDays(-31) });

        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 45))).Should().BeFalse();

        _shipments[0].DeliveryDateUtc = DateTime.UtcNow.AddDays(-29);
        (await AllowedAsync(PlacedOrder(OrderStatus.Complete, ShippingStatus.Delivered, placedDaysAgo: 45))).Should().BeTrue();
    }

    [Test]
    public void The_return_closes_exactly_when_the_days_are_over()
    {
        var sent = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

        OrderReturnPeriodHelper.IsWithinPeriod(sent, 30, sent.AddDays(30).AddSeconds(-1)).Should().BeTrue();
        OrderReturnPeriodHelper.IsWithinPeriod(sent, 30, sent.AddDays(30)).Should().BeFalse();
    }
}
