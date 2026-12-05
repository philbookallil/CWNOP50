using System.Transactions;
using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Core.Events;
using Nop.Data;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Catalog;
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
    private OdooShipmentService _service = null!;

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
        _order = new Order { Id = 5054, CustomOrderNumber = "NOP-5054", OrderStatus = OrderStatus.Processing };
        _items = new List<OrderItem> { new() { Id = 5100, OrderId = 5054, ProductId = 148, Quantity = 1, ItemWeight = 0.7m } };
        _canStillAdd = new Dictionary<int, int> { [5100] = 1 };
        _notShipped = new HashSet<int>();
        _records = new List<OdooOrderShipment>();
        _shipments = new List<Shipment>();
        _shipmentItems = new List<ShipmentItem>();
        _notes = new List<OrderNote>();
        _insertRecordError = _ => null;

        var records = new Mock<IRepository<OdooOrderShipment>>();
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

        _service = new OdooShipmentService(_events.Object, _processing.Object, orders.Object, products.Object, records.Object, shipments.Object);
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
    public async Task A_done_delivery_becomes_one_shipped_and_delivered_shipment_dated_when_Odoo_shipped_it()
    {
        var result = await _service.RecordDeliveriesAsync(_order, Status(OdooStatusFixtures.Delivered5054));

        var shipment = _shipments.Single();
        shipment.OrderId.Should().Be(5054);
        shipment.TrackingNumber.Should().Be("TESTBOX148", "the satchel's con note is the delivery's");
        shipment.TotalWeight.Should().Be(0.7m);
        shipment.AdminComment.Should().Be("Recorded from Odoo delivery WH/OUT/00148 (S00145).");
        shipment.ShippedDateUtc.Should().Be(DoneOn5054);
        shipment.DeliveryDateUtc.Should().Be(DoneOn5054);

        _shipmentItems.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { ShipmentId = shipment.Id, OrderItemId = 5100, Quantity = 1, WarehouseId = 3 });
        _notes.Should().ContainSingle().Which.Note.Should().Be($"Shipment# {shipment.Id} recorded from Odoo delivery WH/OUT/00148.");

        _processing.Verify(service => service.ShipAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.DeliverAsync(shipment, true), Times.Once);
        _processing.Verify(service => service.ReadyForPickupAsync(It.IsAny<Shipment>(), It.IsAny<bool>()), Times.Never);
        _events.Verify(publisher => publisher.PublishAsync(It.Is<ShipmentCreatedEvent>(e => e.Shipment == shipment)), Times.Once);
        _events.Verify(publisher => publisher.PublishAsync(It.Is<ShipmentTrackingNumberSetEvent>(e => e.Shipment == shipment)), Times.Once);

        _records.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            NopOrderId = 5054, DeliveryReference = "WH/OUT/00148", SaleOrder = "S00145", ShipmentId = (int?)shipment.Id, Note = (string?)null
        });
        result.ShipmentsMade.Should().Be(1);
        result.Messages.Should().ContainSingle().Which.Should().Contain("recorded as shipment #900 (item 5100 × 1)");
        result.Warnings.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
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
    public async Task A_pickup_order_is_made_ready_for_pickup_then_delivered()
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
        _processing.Setup(service => service.DeliverAsync(It.IsAny<Shipment>(), It.IsAny<bool>()))
            .Returns((Shipment shipment, bool _) =>
            {
                Transaction.Current!.EnlistVolatile(new RefuseCommit(), EnlistmentOptions.None);
                shipment.DeliveryDateUtc = DateTime.UtcNow;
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
}
