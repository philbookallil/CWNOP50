using System.Transactions;
using AwesomeAssertions;
using Moq;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Infrastructure;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Core.Events;
using Nop.Data;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Catalog;
using Nop.Services.Logging;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Services.Shipping;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Recording Odoo's done deliveries as nop shipments, against mocked nop services and Odoo's real answers. The record
/// rows and shipments the fakes keep take part in the ambient transaction, so a delivery whose recording fails leaves
/// nothing behind, as it does against SQL Server.
/// </summary>
[TestFixture]
public class OdooShipmentServiceTests
{
    #region Utilities

    private static readonly DateTime DoneOn5054 = new(2026, 12, 4, 21, 29, 18, DateTimeKind.Utc);

    private Order _order = null!;
    private List<OrderItem> _items = null!;
    private Dictionary<int, int> _canStillAdd = null!;
    private HashSet<int> _notShipped = null!;
    private List<OdooOrderShipment> _records = null!;
    private List<Shipment> _shipments = null!;
    private List<ShipmentItem> _shipmentItems = null!;
    private List<OrderNote> _notes = null!;
    private Func<OdooOrderShipment, Exception?> _insertRecordError = null!;
    private Mock<IOrderProcessingService> _processing = null!;
    private Mock<IEventPublisher> _events = null!;
    private Mock<IRepository<OdooOrderShipment>> _recordRepository = null!;
    private Mock<IShipmentService> _shipmentService = null!;
    private List<Order> _orders = null!;
    private OdooSettings _settings = null!;
    private List<OdooOrderSend> _sends = null!;
    private Mock<IShortTermCacheManager> _requestCache = null!;
    private TestableShipmentService _service = null!;

    /// <summary>
    /// The service with a clock the test sets: a day after Odoo shipped NOP-5054, so its delivery waits.
    /// </summary>
    private sealed class TestableShipmentService(IEventPublisher eventPublisher, ILocker locker, IOrderProcessingService orderProcessingService,
        IOrderService orderService, IProductService productService, IRepository<OdooOrderSend> sendRepository,
        IRepository<OdooOrderShipment> recordRepository, IRepository<Order> orderRepository, IRepository<Shipment> shipmentRepository,
        IShipmentService shipmentService, IShortTermCacheManager shortTermCacheManager, OdooSettings settings)
        : OdooShipmentService(eventPublisher, locker, orderProcessingService, orderService, productService, sendRepository,
            recordRepository, orderRepository, shipmentRepository, shipmentService, shortTermCacheManager, settings)
    {
        public DateTime Now { get; set; } = DoneOn5054.AddDays(1);

        protected override DateTime UtcNow => Now;
    }

    /// <summary>
    /// Undoes a fake's write when the ambient transaction rolls back.
    /// </summary>
    private sealed class UndoOnRollback(Action undo) : IEnlistmentNotification
    {
        public void Prepare(PreparingEnlistment enlistment) => enlistment.Prepared();

        public void Commit(Enlistment enlistment) => enlistment.Done();

        public void InDoubt(Enlistment enlistment) => enlistment.Done();

        public void Rollback(Enlistment enlistment)
        {
            undo();
            enlistment.Done();
        }
    }

    private static void Transactional<T>(List<T> list, T item)
    {
        list.Add(item);
        Transaction.Current?.EnlistVolatile(new UndoOnRollback(() => list.Remove(item)), EnlistmentOptions.None);
    }

    [SetUp]
    public void SetUp()
    {
        // nop's cache keys read the cache settings when they are made; the site sets them at start-up
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _order = new Order { Id = 5054, CustomOrderNumber = "NOP-5054", OrderStatus = OrderStatus.Processing };
        _items = new List<OrderItem> { new() { Id = 5100, OrderId = 5054, ProductId = 148, Quantity = 1, ItemWeight = 0.7m } };
        _canStillAdd = new Dictionary<int, int> { [5100] = 1 };
        _notShipped = new HashSet<int>();
        _records = new List<OdooOrderShipment>();
        _shipments = new List<Shipment>();
        _shipmentItems = new List<ShipmentItem>();
        _notes = new List<OrderNote>();
        _insertRecordError = _ => null;

        _orders = new List<Order> { _order };
        _settings = new OdooSettings { MarkDeliveredAfterDays = 3 };

        var records = new Mock<IRepository<OdooOrderShipment>>();
        _recordRepository = records;
        records.Setup(repository => repository.Table).Returns(() => _records.ToList().AsQueryable());
        records.Setup(repository => repository.InsertAsync(It.IsAny<OdooOrderShipment>(), It.IsAny<bool>()))
            .Returns((OdooOrderShipment row, bool _) =>
            {
                if (_insertRecordError(row) is Exception error)
                    return Task.FromException(error);

                row.Id = _records.Count + 1;
                Transactional(_records, row);
                return Task.CompletedTask;
            });

        var orders = new Mock<IOrderService>();
        orders.Setup(service => service.GetOrderItemsAsync(It.IsAny<int>(), It.IsAny<bool?>(), It.IsAny<bool?>(), It.IsAny<int>()))
            .ReturnsAsync((int _, bool? _, bool? isShipEnabled, int _) =>
                _items.Where(item => isShipEnabled != true || !_notShipped.Contains(item.Id)).ToList());
        orders.Setup(service => service.GetTotalNumberOfItemsCanBeAddedToShipmentAsync(It.IsAny<OrderItem>()))
            .ReturnsAsync((OrderItem item) => _canStillAdd.GetValueOrDefault(item.Id));
        orders.Setup(service => service.InsertOrderNoteAsync(It.IsAny<OrderNote>()))
            .Returns((OrderNote note) =>
            {
                Transactional(_notes, note);
                return Task.CompletedTask;
            });

        var products = new Mock<IProductService>();
        products.Setup(service => service.GetProductByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => new Product { Id = id, WarehouseId = 3 });

        var shipments = new Mock<IShipmentService>();
        _shipmentService = shipments;
        shipments.Setup(service => service.GetShipmentByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => _shipments.FirstOrDefault(shipment => shipment.Id == id));
        shipments.Setup(service => service.InsertShipmentAsync(It.IsAny<Shipment>()))
            .Returns((Shipment shipment) =>
            {
                shipment.Id = 900 + _shipments.Count;
                Transactional(_shipments, shipment);
                return Task.CompletedTask;
            });
        shipments.Setup(service => service.InsertShipmentItemAsync(It.IsAny<ShipmentItem>()))
            .Returns((ShipmentItem item) =>
            {
                Transactional(_shipmentItems, item);
                return Task.CompletedTask;
            });

        _processing = new Mock<IOrderProcessingService>();
        ProcessShipmentsLikeNop();
        _events = new Mock<IEventPublisher>();

        var orderRepository = new Mock<IRepository<Order>>();
        orderRepository.Setup(repository => repository.Table).Returns(() => _orders.ToList().AsQueryable());
        var shipmentRepository = new Mock<IRepository<Shipment>>();
        shipmentRepository.Setup(repository => repository.Table).Returns(() => _shipments.ToList().AsQueryable());

        // The lock is free: the action runs
        var locker = new Mock<ILocker>();
        locker.Setup(l => l.PerformActionWithLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<Func<Task>>()))
            .Returns(async (string _, TimeSpan _, Func<Task> action) =>
            {
                await action();
                return true;
            });

        _sends = new List<OdooOrderSend>();
        var sends = new Mock<IRepository<OdooOrderSend>>();
        sends.Setup(repository => repository.Table).Returns(() => _sends.ToList().AsQueryable());
        _requestCache = new Mock<IShortTermCacheManager>();

        _service = new TestableShipmentService(_events.Object, locker.Object, _processing.Object, orders.Object, products.Object,
            sends.Object, records.Object, orderRepository.Object, shipmentRepository.Object, shipments.Object, _requestCache.Object, _settings);
    }

    /// <summary>
    /// Ship, ready for pickup and deliver as nop's do: each stamps its date with now, and refuses a shipment already
    /// stamped (deliver also one neither shipped nor ready for pickup).
    /// </summary>
    private void ProcessShipmentsLikeNop()
    {
        static Task Stamp(bool refused, string message, Action stamp)
        {
            if (refused)
                return Task.FromException(new Exception(message));

            stamp();
            return Task.CompletedTask;
        }

        _processing.Setup(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment shipment, bool _) => Stamp(shipment.ShippedDateUtc != null, "This shipment is already shipped",
                () => shipment.ShippedDateUtc = DateTime.UtcNow));
        _processing.Setup(service => service.ReadyForPickupAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment shipment, bool _) => Stamp(shipment.ReadyForPickupDateUtc != null, "This shipment is already marked as 'ready for pickup'",
                () => shipment.ReadyForPickupDateUtc = DateTime.UtcNow));
        _processing.Setup(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment shipment, bool _) => Stamp(
                (shipment.ShippedDateUtc ?? shipment.ReadyForPickupDateUtc) == null || shipment.DeliveryDateUtc != null,
                "This shipment is not shipped yet, or already delivered", () => shipment.DeliveryDateUtc = DateTime.UtcNow));
    }

    /// <summary>
    /// A resource that refuses the commit, as SQL Server does to a transaction that timed out.
    /// </summary>
    private sealed class RefuseCommit : IEnlistmentNotification
    {
        public void Prepare(PreparingEnlistment enlistment) => enlistment.ForceRollback();

        public void Commit(Enlistment enlistment) => enlistment.Done();

        public void InDoubt(Enlistment enlistment) => enlistment.Done();

        public void Rollback(Enlistment enlistment) => enlistment.Done();
    }

    private static OdooOrderStatusResponse Status(string json) => OdooOrderStatusResponse.Parse(json);

    /// <summary>
    /// Makes the order NOP-5055: three deliveries of items 5101, 5102 and 5103.
    /// </summary>
    private void Order5055()
    {
        _order.Id = 5055;
        _order.CustomOrderNumber = "NOP-5055";
        _items = new List<OrderItem>
        {
            new() { Id = 5101, OrderId = 5055, ProductId = 150, Quantity = 1 },
            new() { Id = 5102, OrderId = 5055, ProductId = 149, Quantity = 1 },
            new() { Id = 5103, OrderId = 5055, ProductId = 151, Quantity = 1 }
        };
        _canStillAdd = new Dictionary<int, int> { [5101] = 1, [5102] = 1, [5103] = 1 };
    }

    #endregion

    [Test]
    public async Task A_done_delivery_becomes_one_shipped_shipment_dated_when_Odoo_shipped_it_and_left_to_deliver_later()
    {
        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        var shipment = _shipments.Single();
        shipment.OrderId.Should().Be(5054);
        shipment.TrackingNumber.Should().Be("TESTBOX148", "the satchel's con note is the delivery's");
        shipment.TotalWeight.Should().Be(0.7m);
        shipment.AdminComment.Should().Be("Recorded from Odoo delivery WH/OUT/00148 (S00145).");
        shipment.ShippedDateUtc.Should().Be(DoneOn5054);
        shipment.DeliveryDateUtc.Should().BeNull("the scheduled task marks it delivered three days after Odoo shipped it");

        _shipmentItems.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { ShipmentId = shipment.Id, OrderItemId = 5100, Quantity = 1, WarehouseId = 3 });
        _notes.Should().ContainSingle().Which.Note.Should().Be($"Shipment# {shipment.Id} recorded from Odoo delivery WH/OUT/00148.");

        _processing.Verify(service => service.ShipAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
        _processing.Verify(service => service.ReadyForPickupAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
        _events.Verify(publisher => publisher.PublishAsync(It.Is<ShipmentCreatedEvent>(e => e.Shipment == shipment)), Times.Once);
        _events.Verify(publisher => publisher.PublishAsync(It.Is<ShipmentTrackingNumberSetEvent>(e => e.Shipment == shipment)), Times.Once);

        _records.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            NopOrderId = 5054, DeliveryReference = "WH/OUT/00148", SaleOrder = "S00145", ShipmentId = (int?)shipment.Id, Note = (string?)null
        });
        result.ShipmentsMade.Should().Be(1);
        result.Messages.Should().ContainSingle().Which.Should().Contain("recorded as shipment #900 (item 5100 × 1)")
            .And.EndWith("Shipped; marked delivered 3 day(s) after Odoo shipped it.");
        result.Warnings.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    [Test]
    public async Task With_no_days_to_wait_a_done_delivery_is_shipped_and_delivered_at_once_as_before()
    {
        _settings.MarkDeliveredAfterDays = 0;

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        var shipment = _shipments.Single();
        _processing.Verify(service => service.ShipAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.DeliverAsync(shipment, true), Times.Once);
        shipment.ShippedDateUtc.Should().Be(DoneOn5054);
        shipment.DeliveryDateUtc.Should().Be(DoneOn5054);
        result.Messages.Should().ContainSingle().Which.Should().EndWith("(item 5100 × 1).");
    }

    [Test]
    public async Task The_shipped_email_gets_its_links_from_the_recording_and_reads_no_table_inside_the_transaction()
    {
        _settings.CourierTrackingUrls = "Standard delivery | https://track.example/?n={0}";

        // Tables the consumer may not read while the recording's transaction holds rows: any read throws
        var refused = new Mock<IRepository<OdooOrderShipment>>();
        refused.Setup(repository => repository.Table).Throws(new InvalidOperationException("read inside the transaction"));
        var refusedSends = new Mock<IRepository<OdooOrderSend>>();
        refusedSends.Setup(repository => repository.Table).Throws(new InvalidOperationException("read inside the transaction"));
        var logger = new Mock<ILogger>();
        var consumer = new OdooShipmentTokenConsumer(logger.Object, refusedSends.Object, refused.Object, _settings);

        // nop renders the e-mail's tokens inside ShipAsync, in the recording's transaction
        Token? token = null;
        _processing.Setup(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns(async (Shipment shipment, bool _) =>
            {
                var tokens = new List<Token>();
                await consumer.HandleEventAsync(new EntityTokensAddedEvent<Shipment>(shipment, tokens));
                token = tokens.Single();
                shipment.ShippedDateUtc = DateTime.UtcNow;
            });

        await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        token!.Key.Should().Be("Shipment.TrackingLinks");
        token.Value.Should().Be("<a href=\"https://track.example/?n=TESTBOX148\">TESTBOX148</a>");
        logger.Verify(l => l.WarningAsync(It.IsAny<string>(), It.IsAny<Exception>(), null), Times.Never);
        OdooShipmentTokenScope.LinksFor(_shipments.Single().Id).Should().BeNull("the links are current only while nop ships");
    }

    [Test]
    public async Task A_status_read_after_the_days_have_passed_ships_and_delivers_at_once_with_the_delivered_note()
    {
        _service.Now = DoneOn5054.AddDays(4);

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        var shipment = _shipments.Single();
        _processing.Verify(service => service.ShipAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.DeliverAsync(shipment, true), Times.Once);
        shipment.ShippedDateUtc.Should().Be(DoneOn5054);
        shipment.DeliveryDateUtc.Should().NotBe(DoneOn5054, "it is taken as delivered now, as the scheduled task would");
        _notes.Select(note => note.Note).Should().Equal(
            $"Shipment# {shipment.Id} recorded from Odoo delivery WH/OUT/00148.",
            $"Shipment# {shipment.Id} marked delivered: Odoo shipped it on 2026-12-04 21:29 UTC; after the 3-day wait it is taken as delivered. Odoo has not reported the delivery.");
        result.Messages.Single().Should().EndWith("Shipped and marked delivered: Odoo shipped it more than 3 day(s) ago.");
    }

    [Test]
    public async Task A_failed_recording_forgets_the_request_cached_order()
    {
        _processing.Setup(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _requestCache.Verify(cache => cache.Remove(NopEntityCacheDefaults<Order>.ByIdCacheKey.Key, 5054), Times.Once);
    }

    [Test]
    public async Task A_delivery_already_recorded_is_never_recorded_again()
    {
        await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));
        _canStillAdd[5100] = 1;

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _shipments.Should().ContainSingle();
        _records.Should().ContainSingle();
        result.HasAnythingToLog.Should().BeFalse();
    }

    [Test]
    public async Task A_delivery_whose_units_were_all_shipped_by_hand_is_recorded_with_no_shipment()
    {
        _canStillAdd[5100] = 0;

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _shipments.Should().BeEmpty();
        var row = _records.Single();
        row.ShipmentId.Should().BeNull();
        row.Note.Should().Be("Nothing left to record. Line 5100: all 1 already in nop shipments.");
        result.RecordedWithoutShipment.Should().Be(1);
        result.Warnings.Should().ContainSingle().Which.Should().Contain("no shipment made");
        _processing.VerifyNoOtherCalls();
    }

    [Test]
    public async Task A_pickup_order_is_made_ready_for_pickup_then_delivered_at_once_whatever_the_days()
    {
        _order.PickupInStore = true;

        await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        var shipment = _shipments.Single();
        _processing.Verify(service => service.ReadyForPickupAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
        _processing.Verify(service => service.DeliverAsync(shipment, true), Times.Once);
        shipment.ReadyForPickupDateUtc.Should().Be(DoneOn5054);
        shipment.DeliveryDateUtc.Should().Be(DoneOn5054);
    }

    [Test]
    public async Task A_deleted_order_or_an_answer_without_the_order_records_nothing()
    {
        _order.Deleted = true;
        (await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054))).HasAnythingToLog.Should().BeFalse();

        _order.Deleted = false;
        (await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.NotFound))).HasAnythingToLog.Should().BeFalse();
        (await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Waiting5056))).HasAnythingToLog.Should().BeFalse();

        _records.Should().BeEmpty();
        _shipments.Should().BeEmpty();
    }

    [Test]
    public async Task A_cancelled_order_records_each_delivery_once_with_no_shipment_and_a_warning()
    {
        _order.OrderStatus = OrderStatus.Cancelled;

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));
        var again = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _shipments.Should().BeEmpty();
        _records.Should().ContainSingle().Which.Note.Should().Contain("Cancel it in Odoo by hand");
        result.RecordedWithoutShipment.Should().Be(1);
        result.Warnings.Should().ContainSingle();
        again.HasAnythingToLog.Should().BeFalse("the warning is given once");
    }

    [Test]
    public async Task Every_done_delivery_is_recorded_in_order_and_the_backorder_after_its_first()
    {
        Order5055();

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.BackorderInvoiced5055));

        _records.Select(row => row.DeliveryReference).Should().Equal("WH/OUT/00149", "WH/OUT/00150", "WH/OUT/00153");
        _shipments.Select(shipment => shipment.TrackingNumber).Should().Equal("TESTCN149", "TESTCN150A", "TESTCN150B");
        _shipmentItems.Select(item => item.OrderItemId).Should().Equal(5101, 5102, 5103);
        result.ShipmentsMade.Should().Be(3);
    }

    [Test]
    public async Task A_failure_undoes_that_delivery_and_leaves_the_order_later_deliveries_for_the_next_read()
    {
        Order5055();
        _processing.Setup(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.BackorderInvoiced5055));

        _records.Should().BeEmpty("the row went with the transaction, so the next read tries again");
        _shipments.Should().BeEmpty();
        _shipmentItems.Should().BeEmpty();
        _notes.Should().BeEmpty();
        result.Errors.Should().ContainSingle().Which.Should().Contain("WH/OUT/00149").And.Contain("SMTP down");
        _processing.Verify(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Once);

        ProcessShipmentsLikeNop();
        (await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.BackorderInvoiced5055))).ShipmentsMade.Should().Be(3);
    }

    [Test]
    public async Task A_commit_that_fails_counts_nothing_and_leaves_the_delivery_for_the_next_read()
    {
        _processing.Setup(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment shipment, bool _) =>
            {
                Transaction.Current!.EnlistVolatile(new RefuseCommit(), EnlistmentOptions.None);
                shipment.ShippedDateUtc = DateTime.UtcNow;
                return Task.CompletedTask;
            });

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _records.Should().BeEmpty();
        _shipments.Should().BeEmpty();
        result.ShipmentsMade.Should().Be(0);
        result.Messages.Should().BeEmpty("nothing was saved, so no shipment was recorded");
        result.Errors.Should().ContainSingle().Which.Should().Contain("WH/OUT/00148");
    }

    [Test]
    public async Task A_delivery_that_fails_after_nop_shipped_it_is_undone_whole()
    {
        _settings.MarkDeliveredAfterDays = 0;
        _processing.Setup(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        _processing.Verify(service => service.ShipAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Once);
        _records.Should().BeEmpty();
        _shipments.Should().BeEmpty();
        _notes.Should().BeEmpty();
        result.ShipmentsMade.Should().Be(0);
        result.Errors.Should().ContainSingle().Which.Should().Contain("SMTP down");
    }

    [Test]
    public async Task A_delivery_another_read_recorded_first_is_reported_as_such_and_not_as_an_error()
    {
        _insertRecordError = row =>
        {
            _records.Add(new OdooOrderShipment { NopOrderId = row.NopOrderId, DeliveryReference = row.DeliveryReference, ShipmentId = 1 });
            return new InvalidOperationException("Cannot insert duplicate key");
        };

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        result.Errors.Should().BeEmpty();
        result.Messages.Should().ContainSingle().Which.Should().Contain("recorded by another read");
        _shipments.Should().BeEmpty();
    }

    [Test]
    public async Task What_the_plan_left_out_is_carried_as_a_warning_and_on_the_record_row()
    {
        Order5055();
        _notShipped.Add(5103);

        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.BackorderInvoiced5055));

        result.ShipmentsMade.Should().Be(2);
        result.RecordedWithoutShipment.Should().Be(1);
        _records.Single(row => row.DeliveryReference == "WH/OUT/00153").Note.Should().Contain("is not shipped in nop; left out.");
        result.Warnings.Should().ContainSingle().Which.Should().StartWith("Order NOP-5055, Odoo delivery WH/OUT/00153: no shipment made.");
    }

    #region Delivered later

    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A shipment recorded from Odoo earlier, shipped the given days before <see cref="Now"/>, with its row and order.
    /// </summary>
    private (Shipment Shipment, OdooOrderShipment Row) Recorded(int orderId, double shippedDaysAgo, DateTime? deliveredOn = null,
        DateTime? failedOn = null, bool pickup = false, OrderStatus status = OrderStatus.Processing, bool deleted = false)
    {
        if (_orders.All(order => order.Id != orderId))
            _orders.Add(new Order { Id = orderId, CustomOrderNumber = $"NOP-{orderId}", OrderStatus = status, PickupInStore = pickup, Deleted = deleted });

        var shipment = new Shipment
        {
            Id = 800 + _shipments.Count,
            OrderId = orderId,
            ShippedDateUtc = Now.AddDays(-shippedDaysAgo),
            DeliveryDateUtc = deliveredOn
        };
        _shipments.Add(shipment);

        var row = new OdooOrderShipment
        {
            Id = 700 + _records.Count,
            NopOrderId = orderId,
            DeliveryReference = $"WH/OUT/{shipment.Id}",
            ShipmentId = shipment.Id,
            DeliverFailedOnUtc = failedOn
        };
        _records.Add(row);

        return (shipment, row);
    }

    private Task<OdooShipmentRecordResult> MarkDue(int days = 3, int batchSize = 50, DateTime? stopAt = null) =>
        _service.MarkDueShipmentsDeliveredAsync(Now, days, batchSize, stopAt ?? DateTime.UtcNow.AddMinutes(1));

    [Test]
    public async Task A_shipment_shipped_the_set_days_ago_is_marked_delivered_with_nop_email_and_a_note()
    {
        var (shipment, _) = Recorded(6001, shippedDaysAgo: 3);

        var result = await MarkDue();

        _processing.Verify(service => service.DeliverAsync(shipment, true), Times.Once);
        shipment.DeliveryDateUtc.Should().NotBeNull();
        _notes.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            OrderId = 6001,
            Note = $"Shipment# {shipment.Id} marked delivered: Odoo shipped it on 2026-12-11 10:00 UTC; after the 3-day wait it is taken as delivered. Odoo has not reported the delivery.",
            DisplayToCustomer = false
        }, options => options.ExcludingMissingMembers());
        result.ShipmentsDelivered.Should().Be(1);
        result.Messages.Should().ContainSingle().Which.Should().Be($"Order NOP-6001, shipment #{shipment.Id} (Odoo delivery WH/OUT/{shipment.Id}) marked delivered.");
        result.Errors.Should().BeEmpty();
    }

    [Test]
    public async Task A_shipment_not_yet_due_or_already_delivered_is_left_alone()
    {
        Recorded(6001, shippedDaysAgo: 2.9);
        Recorded(6002, shippedDaysAgo: 10, deliveredOn: Now.AddDays(-1));

        var result = await MarkDue();

        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
        result.HasAnythingToLog.Should().BeFalse();
    }

    [Test]
    public async Task A_shipment_an_admin_added_by_hand_has_no_row_and_is_never_touched()
    {
        _orders.Add(new Order { Id = 6003, CustomOrderNumber = "NOP-6003", OrderStatus = OrderStatus.Processing });
        _shipments.Add(new Shipment { Id = 850, OrderId = 6003, ShippedDateUtc = Now.AddDays(-10) });

        (await MarkDue()).HasAnythingToLog.Should().BeFalse();
        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
    }

    [Test]
    public async Task Shipments_of_a_cancelled_deleted_or_pickup_order_are_left_alone()
    {
        Recorded(6004, shippedDaysAgo: 10, status: OrderStatus.Cancelled);
        Recorded(6005, shippedDaysAgo: 10, deleted: true);
        Recorded(6006, shippedDaysAgo: 10, pickup: true);

        (await MarkDue()).HasAnythingToLog.Should().BeFalse();
        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
    }

    [Test]
    public async Task With_no_days_to_wait_every_shipment_still_waiting_is_delivered_at_once()
    {
        var (shipment, _) = Recorded(6001, shippedDaysAgo: 0);

        var result = await MarkDue(days: 0);

        shipment.DeliveryDateUtc.Should().NotBeNull("switching from 3 days to 0 must not leave shipments waiting for ever");
        _notes.Single().Note.Should().Contain("Odoo's shipments are taken as delivered at once");
        result.ShipmentsDelivered.Should().Be(1);
    }

    [Test]
    public async Task A_failure_is_undone_noted_on_the_row_and_holds_back_that_order_other_shipments_only()
    {
        var (first, firstRow) = Recorded(6001, shippedDaysAgo: 5);
        var (second, _) = Recorded(6001, shippedDaysAgo: 4);
        var (other, _) = Recorded(6002, shippedDaysAgo: 4);
        _processing.Setup(service => service.DeliverAsync(first, It.IsAny<bool>())).ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await MarkDue();

        firstRow.DeliverFailedOnUtc.Should().NotBeNull();
        second.DeliveryDateUtc.Should().BeNull("the order's request-cached values may be stale after the rollback");
        other.DeliveryDateUtc.Should().NotBeNull();
        _notes.Should().ContainSingle().Which.OrderId.Should().Be(6002);
        result.ShipmentsDelivered.Should().Be(1);
        result.Errors.Should().ContainSingle().Which.Should().Contain($"shipment #{first.Id}").And.Contain("tried again in 6 hours").And.Contain("SMTP down");
        _requestCache.Verify(cache => cache.Remove(NopEntityCacheDefaults<Order>.ByIdCacheKey.Key, 6001), Times.Once);
    }

    [Test]
    public async Task A_shipment_that_failed_lately_waits_and_one_that_failed_long_ago_is_tried_again_and_cleared()
    {
        var (recent, _) = Recorded(6001, shippedDaysAgo: 5, failedOn: Now.AddHours(-1));
        var (old, oldRow) = Recorded(6002, shippedDaysAgo: 5, failedOn: Now.AddHours(-7));

        var result = await MarkDue();

        recent.DeliveryDateUtc.Should().BeNull();
        old.DeliveryDateUtc.Should().NotBeNull();
        oldRow.DeliverFailedOnUtc.Should().BeNull();
        result.ShipmentsDelivered.Should().Be(1);
    }

    [Test]
    public async Task The_oldest_shipped_go_first_up_to_the_batch()
    {
        var (newer, _) = Recorded(6001, shippedDaysAgo: 4);
        var (oldest, _) = Recorded(6002, shippedDaysAgo: 9);
        var (older, _) = Recorded(6003, shippedDaysAgo: 6);

        var result = await MarkDue(batchSize: 2);

        oldest.DeliveryDateUtc.Should().NotBeNull();
        older.DeliveryDateUtc.Should().NotBeNull();
        newer.DeliveryDateUtc.Should().BeNull();
        result.ShipmentsDelivered.Should().Be(2);
    }

    [Test]
    public async Task Nothing_is_started_once_the_run_time_is_up()
    {
        Recorded(6001, shippedDaysAgo: 5);

        var result = await MarkDue(stopAt: DateTime.UtcNow.AddSeconds(-1));

        result.HasAnythingToLog.Should().BeFalse();
        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
    }

    [Test]
    public async Task A_shipment_an_admin_delivered_after_the_list_was_read_is_skipped_quietly()
    {
        var (shipment, _) = Recorded(6001, shippedDaysAgo: 5);
        _shipmentService.Setup(service => service.GetShipmentByIdAsync(shipment.Id))
            .ReturnsAsync(new Shipment { Id = shipment.Id, OrderId = 6001, ShippedDateUtc = shipment.ShippedDateUtc, DeliveryDateUtc = Now });

        var result = await MarkDue();

        result.HasAnythingToLog.Should().BeFalse();
        _processing.Verify(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
    }


    [Test]
    public async Task The_delivered_email_gets_the_links_read_from_the_kept_status_before_the_transaction()
    {
        _settings.CourierTrackingUrls = "Standard delivery | https://track.example/?n={0}";
        var (shipment, row) = Recorded(6001, shippedDaysAgo: 5);
        row.DeliveryReference = "WH/OUT/00148";
        _sends.Add(new OdooOrderSend { NopOrderId = 6001, StatusJson = OdooStatusFixtures.Delivered5054 });

        IList<OdooTrackingLink>? linksWhileDelivering = null;
        _processing.Setup(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment delivered, bool _) =>
            {
                linksWhileDelivering = OdooShipmentTokenScope.LinksFor(delivered.Id);
                delivered.DeliveryDateUtc = DateTime.UtcNow;
                return Task.CompletedTask;
            });

        await MarkDue();

        linksWhileDelivering.Should().Equal(new OdooTrackingLink("TESTBOX148", "https://track.example/?n=TESTBOX148"));
        OdooShipmentTokenScope.LinksFor(shipment.Id).Should().BeNull();
    }

    #endregion
}
