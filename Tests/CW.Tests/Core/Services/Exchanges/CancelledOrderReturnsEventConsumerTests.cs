using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.CreditNotes;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.CreditNotes;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Services.Directory;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Exchanges;

/// <summary>
/// The staff note on a cancelled order: only for what a return already gave and the cancellation cannot take back
/// </summary>
[TestFixture]
public class CancelledOrderReturnsEventConsumerTests
{
    private const int OrderId = 10;

    private List<OrderNote> _notes = null!;
    private List<CreditNoteHistory> _uses = null!;
    private ReturnRequestItem _item = null!;
    private Order _replacementOrder = null!;
    private CancelledOrderReturnsEventConsumer _consumer = null!;

    [SetUp]
    public void SetUp()
    {
        _notes = [];
        _uses = [];
        _item = new ReturnRequestItem { ReturnRequestId = 5 };
        _replacementOrder = new Order { Id = 60, OrderStatus = OrderStatus.Processing };

        var creditNotes = new Mock<ICreditNotesService>();
        creditNotes.Setup(service => service.GetCreditNoteByReturnRequestIdAsync(5)).ReturnsAsync(new CreditNote { Id = 3, Amount = 25 });
        creditNotes.Setup(service => service.GetCreditNoteHistoriesByCreditNoteAsync(3)).ReturnsAsync(() => _uses);
        //order 51 is cancelled: it gave the credit back
        creditNotes.Setup(service => service.GetGivenBackOrderIdsAsync(It.IsAny<int[]>())).ReturnsAsync((int[] ids) => ids.Where(id => id == 51).ToList());

        var exchanges = new Mock<IExchangeService>();
        exchanges.Setup(service => service.GetReturnRequestItemAsync(5)).ReturnsAsync(() => _item);

        var orders = new Mock<IOrderService>();
        orders.Setup(service => service.GetOrderItemsAsync(OrderId, null, null, 0)).ReturnsAsync([new OrderItem { Id = 100, OrderId = OrderId }]);
        orders.Setup(service => service.GetOrderItemByIdAsync(600)).ReturnsAsync(new OrderItem { Id = 600, OrderId = 60 });
        orders.Setup(service => service.GetOrderByIdAsync(60)).ReturnsAsync(() => _replacementOrder);
        orders.Setup(service => service.InsertOrderNoteAsync(It.IsAny<OrderNote>())).Callback((OrderNote note) => _notes.Add(note)).Returns(Task.CompletedTask);

        var currencies = new Mock<ICurrencyService>();
        currencies.Setup(service => service.GetCurrencyByIdAsync(1)).ReturnsAsync(new Currency { Id = 1, CurrencyCode = "AUD" });

        var returns = new Mock<IReturnRequestService>();
        //only approved returns are asked for: any other call gets no list
        returns.Setup(service => service.SearchReturnRequestsAsync(0, 0, 100, "", ReturnRequestStatus.ReturnAuthorized, null, null, 0, int.MaxValue, false))
            .ReturnsAsync(new PagedList<ReturnRequest>([new ReturnRequest { Id = 5, OrderItemId = 100 }], 0, int.MaxValue));

        _consumer = new CancelledOrderReturnsEventConsumer(new CurrencySettings { PrimaryStoreCurrencyId = 1 }, creditNotes.Object, currencies.Object, exchanges.Object, orders.Object, returns.Object);
    }

    private Task ChangeStatusAsync(OrderStatus status = OrderStatus.Cancelled, OrderStatus previous = OrderStatus.Processing) =>
        _consumer.HandleEventAsync(new OrderStatusChangedEvent(new Order { Id = OrderId, OrderStatus = status }, previous));

    [Test]
    public async Task Credit_spent_on_another_order_is_named_and_the_customer_does_not_see_it()
    {
        _uses.Add(new CreditNoteHistory { OrderId = 50, Amount = 10 });
        _uses.Add(new CreditNoteHistory { OrderId = 51, Amount = 7 });

        await ChangeStatusAsync();

        var note = _notes.Should().ContainSingle().Subject;
        note.OrderId.Should().Be(OrderId);
        note.DisplayToCustomer.Should().BeFalse();
        note.Note.Should().Contain("Return Request #5").And.Contain("10.00 AUD").And.Contain("#50").And.NotContain("#51");
    }

    [Test]
    public async Task Credit_not_spent_or_given_back_needs_no_note()
    {
        await ChangeStatusAsync();
        _uses.Add(new CreditNoteHistory { OrderId = 51, Amount = 7 });
        await ChangeStatusAsync();

        _notes.Should().BeEmpty();
    }

    [Test]
    public async Task A_replacement_order_is_named()
    {
        _item.OrderItemId = 600;
        _item.IsCompleted = true;

        await ChangeStatusAsync();

        _notes.Should().ContainSingle().Which.Note.Should().Contain("#60");
    }

    [Test]
    public async Task Credit_that_paid_for_the_replacement_is_not_named_apart_from_it()
    {
        _item.OrderItemId = 600;
        _item.IsCompleted = true;
        _uses.Add(new CreditNoteHistory { OrderId = 60, Amount = 25 });

        await ChangeStatusAsync();

        _notes.Should().ContainSingle().Which.Note.Should().Contain("replacement is order #60").And.NotContain("Store credit");
    }

    [Test]
    public async Task Saving_cancelled_again_leaves_no_second_note()
    {
        _item.NeedsCompletion = true;

        await ChangeStatusAsync(previous: OrderStatus.Cancelled);

        _notes.Should().BeEmpty();
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task A_replacement_order_that_is_cancelled_or_deleted_needs_no_note(bool cancelled, bool deleted)
    {
        _item.OrderItemId = 600;
        _replacementOrder.Deleted = deleted;
        if (cancelled)
            _replacementOrder.OrderStatus = OrderStatus.Cancelled;

        await ChangeStatusAsync();

        _notes.Should().BeEmpty();
    }

    [Test]
    public async Task A_replacement_still_in_the_cart_tells_staff_to_undo_the_approval()
    {
        _item.NeedsCompletion = true;

        await ChangeStatusAsync();

        _notes.Should().ContainSingle().Which.Note.Should().Contain("undo the approval");
    }

    [Test]
    public async Task A_return_without_exchange_data_is_passed_over()
    {
        _item = null!;

        await ChangeStatusAsync();

        _notes.Should().BeEmpty();
    }

    [Test]
    public async Task Any_other_status_leaves_no_note()
    {
        _item.NeedsCompletion = true;

        await ChangeStatusAsync(OrderStatus.Complete);

        _notes.Should().BeEmpty();
    }
}
