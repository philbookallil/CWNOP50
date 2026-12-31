using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.CreditNotes;
using Nop.Services.Directory;
using Nop.Services.Events;
using Nop.Services.Orders;

namespace Nop.Plugin.CW.Core.Services.Exchanges;

/// <summary>
/// Leaves staff a note on a cancelled order for each approved return of it that already gave the customer something the
/// cancellation does not take back by itself: store credit spent on another order, or a replacement
/// </summary>
/// <remarks>
/// Store credit not spent yet needs no note: the balance view drops it. The note is never shown to the customer. No
/// feature switch: the return was approved, whatever the switch says now.
/// </remarks>
public class CancelledOrderReturnsEventConsumer : IConsumer<OrderStatusChangedEvent>
{
    #region Fields

    protected readonly CurrencySettings _currencySettings;
    protected readonly ICreditNotesService _creditNotesService;
    protected readonly ICurrencyService _currencyService;
    protected readonly IExchangeService _exchangeService;
    protected readonly IOrderService _orderService;
    protected readonly IReturnRequestService _returnRequestService;

    #endregion

    #region Ctor

    public CancelledOrderReturnsEventConsumer(CurrencySettings currencySettings,
        ICreditNotesService creditNotesService,
        ICurrencyService currencyService,
        IExchangeService exchangeService,
        IOrderService orderService,
        IReturnRequestService returnRequestService)
    {
        _currencySettings = currencySettings;
        _creditNotesService = creditNotesService;
        _currencyService = currencyService;
        _exchangeService = exchangeService;
        _orderService = orderService;
        _returnRequestService = returnRequestService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Describes the store credit of a return that other orders have used
    /// </summary>
    /// <param name="returnRequestId">Return request identifier</param>
    /// <param name="replacementOrderId">Order of the replacement, named in its own sentence; 0 when there is none</param>
    /// <returns>The sentence; null when no other order uses it</returns>
    protected virtual async Task<string> DescribeSpentCreditAsync(int returnRequestId, int replacementOrderId)
    {
        var creditNote = await _creditNotesService.GetCreditNoteByReturnRequestIdAsync(returnRequestId);
        if (creditNote == null)
            return null;

        var uses = await _creditNotesService.GetCreditNoteHistoriesByCreditNoteAsync(creditNote.Id);
        var givenBackOrderIds = await _creditNotesService.GetGivenBackOrderIdsAsync(uses.Select(use => use.OrderId).Distinct().ToArray());
        var spent = uses.Where(use => use.OrderId != replacementOrderId && !givenBackOrderIds.Contains(use.OrderId)).ToList();

        if (spent.Count == 0)
            return null;

        //the store's own currency, whoever cancels the order
        var currency = await _currencyService.GetCurrencyByIdAsync(_currencySettings.PrimaryStoreCurrencyId);
        var amount = FormattableString.Invariant($"{spent.Sum(use => use.Amount):0.00} {currency?.CurrencyCode}").TrimEnd();
        var orders = string.Join(", ", spent.Select(use => $"#{use.OrderId}").Distinct());

        return $"Store credit of {amount} from it was already spent on order {orders}. The customer keeps it unless that order is cancelled too.";
    }

    /// <summary>
    /// Describes the replacement of an exchange
    /// </summary>
    /// <param name="item">The exchange data of the return; null when it has none</param>
    /// <param name="replacementOrderId">Order of the replacement; 0 when there is none</param>
    /// <returns>The sentence; null when there is no replacement, or its order is cancelled or deleted</returns>
    protected virtual async Task<string> DescribeReplacementAsync(ReturnRequestItem item, int replacementOrderId)
    {
        if (item is { NeedsCompletion: true, IsCompleted: false })
            return "Its replacement is still in the customer's cart: undo the approval of the return to take it out.";

        return await _orderService.GetOrderByIdAsync(replacementOrderId) is { Deleted: false } order && order.OrderStatus != OrderStatus.Cancelled
            ? $"Its replacement is order #{order.Id}, which is not cancelled."
            : null;
    }

    #endregion

    #region Methods

    public async Task HandleEventAsync(OrderStatusChangedEvent eventMessage)
    {
        var order = eventMessage.Order;
        //saving the same status again in the admin area publishes the event too
        if (order.OrderStatus != OrderStatus.Cancelled || eventMessage.PreviousOrderStatus == OrderStatus.Cancelled)
            return;

        foreach (var orderItem in await _orderService.GetOrderItemsAsync(order.Id))
        {
            foreach (var returnRequest in await _returnRequestService.SearchReturnRequestsAsync(orderItemId: orderItem.Id, rs: ReturnRequestStatus.ReturnAuthorized))
            {
                var item = await _exchangeService.GetReturnRequestItemAsync(returnRequest.Id);
                var replacement = item?.OrderItemId is { } orderItemId ? await _orderService.GetOrderItemByIdAsync(orderItemId) : null;
                var replacementOrderId = replacement?.OrderId ?? 0;

                string[] facts =
                [
                    await DescribeSpentCreditAsync(returnRequest.Id, replacementOrderId),
                    await DescribeReplacementAsync(item, replacementOrderId)
                ];
                if (facts.All(fact => fact == null))
                    continue;

                await _orderService.InsertOrderNoteAsync(new OrderNote
                {
                    OrderId = order.Id,
                    CreatedOnUtc = DateTime.UtcNow,
                    DisplayToCustomer = false,
                    Note = $"Return Request #{returnRequest.Id} was approved before this order was cancelled. {string.Join(" ", facts.Where(fact => fact != null))}"
                });
            }
        }
    }

    #endregion
}