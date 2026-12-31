# CW.Core — cancelling an order that had a return, and the exchange fees of the cart

**Date:** 2026-12-31. **State:** applied 2026-12-31; the dev-site run passed the same day (§9). **Version:** `2026_12_31_DATA_0.16` (one database view, two texts), so the plugin update must run.

Two items of `Subsidy_PackName_Open_Items.md`: **2.1.16** and **5.8**.

## 1. An order cancelled after a return of it (2.1.16)

**Today.** 10 shirts are ordered. 2 are returned, approved and put back in stock, and the customer gets store credit for them. Then the order is cancelled. nop puts back all 10, so 12 are in stock, and the customer keeps the store credit of a cancelled order.

**After the change:**

- **Stock.** Cancelling puts back 8: what was ordered, less what returns of it already put back. The same when an order is deleted without being cancelled first.
- **Store credit.** The credit note of that return drops to $0 remaining. It is calculated, as the subsidy already is, so nothing is deleted. If staff change the order's status back, the credit returns. A credit note added by hand is never touched, even when it names the order.
- **What was already spent stays spent.** Staff get a note on the cancelled order (the customer does not see it) for each approved return that already gave something: store credit used on another order, a replacement order, or a replacement still in the cart. The customer keeps those unless staff cancel that order too, or undo the approval when the replacement is still in the cart.
- **The other way round is refused.** When the order is already cancelled or deleted, a return of it cannot be approved, and cannot put units back in stock. Staff see why and stay on the return. They can still reject it, cancel it or write notes.
- **The admin sees the reason.** The customer's *Store credit* grid gets a *Status* column, which says "Order cancelled, withdrawn" for such a note.

The subsidy needs no change: it already leaves out cancelled and deleted orders, in both directions.

## 2. The cart hides exchange fees it charges (5.8)

**Today.** An exchange is approved, then *Exchanges* is switched off. The cart total still includes the redelivery and repackaging fees, but their rows are missing.

**After the change** the rows show whenever the cart has fees. Only the cart of an order **without** a packname had the problem: the packname checkout, the order pages and the invoice read no switch. The fees are still charged, because the exchange was agreed before the switch went off.

## 3. What changes for existing data, and the limits

- **Past orders are corrected for store credit, not for stock.** The new balance applies at once to orders cancelled earlier. On the dev site one note of 21 changes: 4020 ($25.00, order 6090) goes to $0. Stock counted twice in the past stays as it is.
- **Changing the status by hand to *Cancelled*** (*Change status* on the order page) moves no stock in nop, today and after this change. Use the *Cancel order* button. The store credit follows the status either way.
- **An order deleted without being cancelled keeps its store credit as today**: what it spent is not given back, and a return's note stays. Changing only the second would take money from the customer. I recommend cancelling before deleting, and a separate small fix for both together (it is already noted in `Order_Approval_Analysis.md` §4).
- **Deleting one line of an order** (*Edit* on the order page) still puts back the whole line. That is nop's own code, outside this change.
- **Deleting a return** deletes the count of the units it put back. If the order is cancelled afterwards, those units go back twice, as today. Reject or cancel a return instead of deleting it. I recommend refusing that delete, as a separate small change.
- **A product kept in several warehouses:** the *available* quantity is right after the cancellation. When the returned units had been shipped, the warehouse can show them twice in *stock* and once as *reserved*. Today the available quantity is wrong too.
- **A withdrawn note has no *Delete* button** in the grid, as a note that was partly spent.
- **The return page** still shows the credit the return raised, not that it was withdrawn.
- **A refused save keeps nothing that was typed**, the staff notes included, as the page's other refusal does.
- **In the liability report** a withdrawn note counts as consumed. The amount owed is right.
- **On *My Store Credit*** a withdrawn note disappears from the list, as a spent one does today.
- **The uses listed under a withdrawn note** keep their running balance, as the history of what happened.

## 4. Features switched off

| Switch | Effect |
|---|---|
| Exchanges off | Everything here still works. The returns and fees exist whatever the switch says now |
| Credit notes off | The balance still drops to $0. The *Status* column shows, as the grid does |
| PackName, Subsidy, Bulk ordering, Approvals | Not read |

An order held for approval has no returns, so declining it is unchanged.

## 5. Changes

21 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. Cancelling or deleting an order puts back only what has not come back yet

`Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`

**REPLACE**, lines 1989–1992

**FIND**

```csharp
        return (await _exchangeService.GetReturnableQuantitiesAsync(order)).Any();
    }

    #endregion
```

**WITH**

```csharp
        return (await _exchangeService.GetReturnableQuantitiesAsync(order)).Any();
    }

    /// <summary>
    /// Returns the stock by specified order, without the units a return of it has already put back
    /// </summary>
    /// <remarks>
    /// nop calls this when an order is cancelled or deleted, and puts back every unit ordered. A return keeps the units
    /// it put back in <see cref="ReturnRequest.ReturnedQuantity"/>, whatever its status is now. No feature switch: the
    /// units are in stock whatever the switch says.
    /// </remarks>
    /// <param name="order">Order</param>
    /// <param name="message">Message for the stock quantity history</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected override async Task ReturnOrderStockAsync(Order order, string message)
    {
        foreach (var orderItem in await _orderService.GetOrderItemsAsync(order.Id))
        {
            var product = await _productService.GetProductByIdAsync(orderItem.ProductId);
            if (product is null)
                continue;

            var returnRequests = await _returnRequestService.SearchReturnRequestsAsync(orderItemId: orderItem.Id);
            var quantity = orderItem.Quantity - returnRequests.Sum(returnRequest => returnRequest.ReturnedQuantity);

            if (quantity > 0)
                await _productService.AdjustInventoryAsync(product, quantity, orderItem.AttributesXml, message);
        }
    }

    #endregion
```

### 2. The store credit of a return ends with its order (1 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, lines 1064–1067

**FIND**

```csharp
				LEFT JOIN {OrderTableName} o ON o.Id = h.OrderId
				GROUP BY
					cn.[Id], cn.[CustomerId], cn.[OrderId], cn.[CreatedOnUtc], cn.[Reference], cn.[Name],
					cn.[Amount], cn.[ReturnReason], cn.[StoreId], cn.[ReturnRequestId], cn.[CreatedByCustomerId]";
```

**WITH**

```csharp
				LEFT JOIN {OrderTableName} o ON o.Id = h.OrderId
				LEFT JOIN {OrderTableName} src ON src.Id = cn.OrderId
				GROUP BY
					cn.[Id], cn.[CustomerId], cn.[OrderId], cn.[CreatedOnUtc], cn.[Reference], cn.[Name],
					cn.[Amount], cn.[ReturnReason], cn.[StoreId], cn.[ReturnRequestId], cn.[CreatedByCustomerId],
					src.[OrderStatusId]";
```

### 3. The store credit of a return ends with its order (2 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, line 1057

**FIND**

```csharp
					cn.[Amount] - ISNULL(SUM(CASE WHEN o.OrderStatusId != 40 THEN h.[Amount] ELSE 0 END), 0) as [Remain],
```

**WITH**

```csharp
					CASE WHEN cn.[ReturnRequestId] > 0 AND src.[OrderStatusId] = 40 THEN 0
						ELSE cn.[Amount] - ISNULL(SUM(CASE WHEN o.OrderStatusId != 40 THEN h.[Amount] ELSE 0 END), 0) END as [Remain],
```

### 4. The store credit of a return ends with its order (3 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, line 1045

**FIND**

```csharp
    //View for supporting live-computed Credit Note balances (Amount minus non-cancelled-order consumption)
```

**WITH**

```csharp
    //View for supporting live-computed Credit Note balances (Amount minus non-cancelled-order consumption).
    //A note a return raised has nothing left once the order that was returned is cancelled: the cancellation gives
    //that order back whole, the returned units included. A note added by hand does not depend on its order.
```

### 5. The description of the balance

`Plugins/Nop.Plugin.CW.Core/Domain/CreditNotes/CreditNote.cs`

**REPLACE**, lines 43–45

**FIND**

```csharp
    /// NOT a stored column — computed live by <c>vw_CORE_EX_CreditNoteRemain</c> as Amount minus
    /// every CreditNoteHistory row belonging to a non-cancelled order. <see cref="Services.CreditNotes.CreditNotesService"/>
    /// populates it after querying that view. Never gets written back via IRepository&lt;CreditNote&gt;.
```

**WITH**

```csharp
    /// NOT a stored column — computed live by <c>vw_CORE_EX_CreditNoteRemain</c> as Amount minus
    /// every CreditNoteHistory row belonging to a non-cancelled order, and zero when a return raised the note and the
    /// returned order is cancelled. <see cref="Services.CreditNotes.CreditNotesService"/>
    /// populates it after querying that view. Never gets written back via IRepository&lt;CreditNote&gt;.
```

### 6. Staff are told what the cancellation could not take back

`Plugins/Nop.Plugin.CW.Core/Services/Exchanges/CancelledOrderReturnsEventConsumer.cs`

**ADD A NEW FILE**

```csharp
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
```

### 7. A return of a cancelled order is not approved and puts nothing back (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 560–564

**FIND**

```csharp
            _notificationService.ErrorNotification(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.Reopen.UnitsReturnedAgain"));

            return RedirectToReturn(returnRequest.Id);
        }

```

**WITH**

```csharp
            _notificationService.ErrorNotification(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.Reopen.UnitsReturnedAgain"));

            return RedirectToReturn(returnRequest.Id);
        }

        if (GivesSomethingBack(returnRequest, model) && await IsOrderCancelledOrDeletedAsync(returnRequest))
        {
            _notificationService.ErrorNotification(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.OrderCancelled"));

            return RedirectToReturn(returnRequest.Id);
        }

```

### 8. A return of a cancelled order is not approved and puts nothing back (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 314–315

**FIND**

```csharp
    /// <summary>
    /// Sends the customer the rejection e-mail when this save rejected or cancelled the return. Moving between
```

**WITH**

```csharp
    /// <summary>
    /// Whether this save approves the return or puts more of its units back in stock
    /// </summary>
    /// <param name="returnRequest">The return request, as it was before this save</param>
    /// <param name="model">The posted form</param>
    protected static bool GivesSomethingBack(ReturnRequest returnRequest, CWReturnRequestModel model) =>
        model.ReturnRequestStatusId == (int)ReturnRequestStatus.ReturnAuthorized
            || model.ReturnedQuantity > returnRequest.ReturnedQuantity;

    /// <summary>
    /// Whether the returned order is cancelled or deleted: that gave the order back whole, the units of this return
    /// included, so the return has nothing more to give
    /// </summary>
    /// <param name="returnRequest">The return request</param>
    protected async Task<bool> IsOrderCancelledOrDeletedAsync(ReturnRequest returnRequest)
    {
        var orderItem = await _orderService.GetOrderItemByIdAsync(returnRequest.OrderItemId);
        var order = orderItem == null ? null : await _orderService.GetOrderByIdAsync(orderItem.OrderId);

        return order != null && (order.Deleted || order.OrderStatus == OrderStatus.Cancelled);
    }

    /// <summary>
    /// Sends the customer the rejection e-mail when this save rejected or cancelled the return. Moving between
```

### 9. The status of a credit note

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/CreditNotes/CreditNoteModel.cs`

**REPLACE**, lines 18–19

**FIND**

```csharp
    public string RemainFormated { get; set; }

```

**WITH**

```csharp
    public string RemainFormated { get; set; }

    public string Status { get; set; }
```

### 10. The admin grid says why such a note has nothing left (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CreditNotesModelFactory.cs`

**REPLACE**, lines 116–118

**FIND**

```csharp
                RemainFormated = await _priceFormatter.FormatPriceAsync(creditNote.Remain, true, false),
                CreatedOn = (await _dateTimeHelper.ConvertToUserTimeAsync(creditNote.CreatedOnUtc, DateTimeKind.Utc)).ToString("g"),
                CreatedOnUtc = creditNote.CreatedOnUtc
```

**WITH**

```csharp
                RemainFormated = await _priceFormatter.FormatPriceAsync(creditNote.Remain, true, false),
                Status = creditNote.ReturnRequestId > 0 && givenBackOrderIds.Contains(creditNote.OrderId) ? withdrawnText : string.Empty,
                CreatedOn = (await _dateTimeHelper.ConvertToUserTimeAsync(creditNote.CreatedOnUtc, DateTimeKind.Utc)).ToString("g"),
                CreatedOnUtc = creditNote.CreatedOnUtc
```

### 11. The admin grid says why such a note has nothing left (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CreditNotesModelFactory.cs`

**REPLACE**, lines 102–103

**FIND**

```csharp
            searchModel.CustomerId, searchModel.Page - 1, searchModel.PageSize);

```

**WITH**

```csharp
            searchModel.CustomerId, searchModel.Page - 1, searchModel.PageSize);

        //a return's credit ends when the returned order is cancelled: say why the note has nothing left
        var givenBackOrderIds = await _creditNotesService.GetGivenBackOrderIdsAsync(creditNotes.Select(creditNote => creditNote.OrderId).Distinct().ToArray());
        var withdrawnText = await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.CreditNotes.OrderCancelled");

```

### 12. The status column of the grid

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Customer/_CreateOrUpdate.CreditNotes.cshtml`

**REPLACE**, lines 122–124

**FIND**

```cshtml
                Title = T("Plugins.CW.Core.Admin.CreditNotes.Fields.CreatedOn").Text,
                Width = "150"
            },
```

**WITH**

```cshtml
                Title = T("Plugins.CW.Core.Admin.CreditNotes.Fields.CreatedOn").Text,
                Width = "150"
            },
            new ColumnProperty(nameof(CreditNoteModel.Status))
            {
                Title = T("Plugins.CW.Core.Admin.CreditNotes.Fields.HistoryStatus").Text,
                Width = "190"
            },
```

### 13. The cart shows the fees it charges (1 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**REPLACE**, lines 77–81

**FIND**

```csharp
            //exchange fees on a live cart are a consumption path — block when the feature is off
            if (!await _cwFeatureService.IsEnabledAsync(CWFeature.Exchanges))
                return Content(string.Empty);

            var model = await _exchangesModelFactory.PrepareExchangesFeesModelFromCartAsync(await _workContext.GetCurrentCustomerAsync(),
```

**WITH**

```csharp
            //no feature switch: the cart's total charges these fees whatever the switch says now
            var model = await _exchangesModelFactory.PrepareExchangesFeesModelFromCartAsync(await _workContext.GetCurrentCustomerAsync(),
```

### 14. The cart shows the fees it charges (2 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**DELETE**, line 50

```csharp
            _cwFeatureService = cwFeatureService;
```

### 15. The cart shows the fees it charges (3 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**DELETE**, line 40

```csharp
            ICWFeatureService cwFeatureService,
```

### 16. The cart shows the fees it charges (4 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**DELETE**, line 26

```csharp
        protected readonly ICWFeatureService _cwFeatureService;
```

### 17. The cart shows the fees it charges (5 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**DELETE**, line 9

```csharp
using Nop.Plugin.CW.Core.Services.Settings;
```

### 18. The cart shows the fees it charges (6 of 6)

`Plugins/Nop.Plugin.CW.Core/Components/ExchangesWidgetsViewComponent.cs`

**DELETE**, line 5

```csharp
using Nop.Plugin.CW.Core.Domain.Settings;
```

### 19. The two texts (1 of 2)

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1950

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.Returns.SubsidyGivenBack"] = "The subsidy spent on the returned item was given back to the employee's entitlement for the Return Request with ID: {0}",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.Returns.OrderCancelled"] = "The order of this return was cancelled or deleted, so nothing more can be approved or put back in stock for it. Reject or cancel the return instead.",
            ["Plugins.CW.Core.Admin.Returns.SubsidyGivenBack"] = "The subsidy spent on the returned item was given back to the employee's entitlement for the Return Request with ID: {0}",
```

### 20. The two texts (2 of 2)

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1268

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.CreditNotes.Delete.Confirm"] = "Are you sure you want to delete this credit note?",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.CreditNotes.OrderCancelled"] = "Order cancelled, withdrawn",
            ["Plugins.CW.Core.Admin.CreditNotes.Delete.Confirm"] = "Are you sure you want to delete this credit note?",
```

### 21. The version

`Plugins/Nop.Plugin.CW.Core/plugin.json`

**REPLACE**, line 5

**FIND**

```json
  "Version": "2026_12_31_DATA_0.15",
```

**WITH**

```json
  "Version": "2026_12_31_DATA_0.16",
```

## 6. Tests

27 new tests, which I add to the repository with the changes.

| File (`Tests/CW.Tests/Core/…`) | Tests |
|---|---|
| `Services/Orders/CancelledOrderStockTests.cs` (new) | 8: units already back, none back, everything back, a rejected return, several items |
| `Services/Exchanges/CancelledOrderReturnsEventConsumerTests.cs` (new) | 10: credit spent, given back or unused; replacement ordered, paid with the credit, cancelled, deleted or in the cart; other statuses; saved twice |
| `Controllers/ReturnOfCancelledOrderTests.cs` (new) | 7: refused on a cancelled or deleted order, closing and notes allowed, a live order as before |
| `Components/ExchangesCartFeesTests.cs` (new) | 1: the cart shows the fees, with no switch read |
| `Factories/CreditNotesModelFactoryTests.cs` | 1 more: the *Status* column |

**Checked on a scratch copy with these changes:** it builds, the admin and storefront views compile, and the whole suite passes (**2,809**, 0 failed), with the registration and service-cycle tests in it. I also made mistakes in the new code on purpose, and a test failed for each.

**The new balance has no unit test**, because it is SQL. I ran it as a read-only query on the dev database and compared it with today's balance for all 21 credit notes: only 4020 changes. T0 and T2 check the real view.

**Independent review:** the reviewer checked every block and followed the stock, the credit and the events through nop's code. They found no blocker. Their corrections are in this version: the note said that credit spent on the replacement order could not be taken back, it was written again when *Cancelled* was saved twice, it could show the wrong currency, and the *Status* column was empty for an order cancelled and then deleted. The other cases they found are the limits in §3.

## 7. Test plan (dev site)

**Settings touched and put back:** *Exchanges* of the test store. **Left behind:** about four test orders (cancelled at the end), their returns, credit notes, order notes, queued e-mails and stock history. The stock of the test product changes; I note it first and set it back.

| # | Step | Expected |
|---|---|---|
| T0 | After the restart: plugin version, *System › Log*, and the *Store credit* grid of the customer of note 4020 | `2026_12_31_DATA_0.16`, no error, $25.00 / $0.00 with "Order cancelled, withdrawn" |
| T1 | Order 5 of a product with tracked stock and ship it. Return 2, approve for store credit, 2 back in stock | Stock up by 2; the credit note is open |
| T2 | Cancel the order | Stock up by **3**, not 5. The credit note is $0, and *My Store Credit* no longer counts it. No order note |
| T3 | The same with 3 units, but spend part of the credit on another order before cancelling | An order note names the amount and the other order |
| T4 | An exchange with *Checkout needed*: cancel the original order, then undo the approval | The note says the replacement is in the cart; the undo takes it out |
| T4b | An exchange that placed its replacement order by itself: cancel the original order, then set *Cancelled* again with *Change status* | One note, which names the replacement order and no store credit |
| T5 | Ask for a return, cancel the order, then approve the return | Refused with the reason; status unchanged, no credit note, stock unchanged |
| T6 | On the same return, save *Received* with 1 unit back in stock | Refused |
| T7 | On the same return, reject it | Saved |
| T8 | Exchanges **off**, with an approved exchange with fees waiting in the cart of an order without a packname | The fee rows show, and the rows add up to the total |
| T9 | Exchanges **on**, same cart | The same rows and total |
| T10 | Cancel an order with no return | The whole order goes back, as today |
| T11 | Restore the setting and the stock; read *System › Log* | No error of the run |

## 8. Documents to update when it lands

- `Subsidy_PackName_Open_Items.md`: 2.1.16 and 5.8 removed; the deleted orders and the deleted returns of §3 added as open items.
- `Exchanges_Returns_CreditNotes_Reference.md` §4, §6.1, §7.1, §8.1 and §9.6, and its DevNotes; `CWDocs/Exchanges_Returns_Credit_Notes_Functional_Guide.md`.
- `Feature_Toggles_Reference.md`: the row of `ExchangesWidgetsViewComponent` ("No feature check").
- `CLAUDE.md` §3.2 and §13.1 (version), §13.4 (the new event consumer), and §10.3: `ReturnOrderStockAsync` is a copy of nop's short method with the returned units taken off, to compare at each nop upgrade.
- This spec moves to `CWPlans/Deprecated/` with the run's results.

## 9. Test run (2026-12-31, dev site, customer 2044, orders 6092–6097, returns 4019–4023)

| # | Result |
|---|---|
| T0 | Pass. Version `2026_12_31_DATA_0.16`, no error, note 4020 shows 25.00 / 0.00 and "Order cancelled, withdrawn" |
| T1 | Pass. Order 6092, 5 units: 2 returned, approved and back in stock (9984 → 9986), a note of 50.00 open |
| T2 | Pass. 9986 → 9989 (3, not 5), the note at 0, *My Store Credit* at 0.00, no staff note |
| T3 | Pass. Order 6093 had 4 units (two carts joined), 1 returned: 9990 → 9993. 24.00 of the 25.00 spent on order 6097; the note on 6093 names both |
| T4 | Pass. The note says the replacement is in the cart; the undo took it out and removed the credit note |
| T4b | Pass. One note, naming replacement order 6096 and no store credit; saving *Cancelled* again added none |
| T5 | Pass. Refused with the reason in the page; nothing changed |
| T6 | Pass. Nothing saved. The message was read on the page for T5 only; both use the same refusal |
| T7 | Pass. Rejected |
| T8, T9 | Pass. The same rows and total, *Exchanges* off and on: 25.00 + 5.00 + 3.00 − 25.00 = 8.00 |
| T10 | Pass. Order 6097 cancelled, its unit back (9996 → 9997) |
| T11 | Pass. *Exchanges* as before, stock 9994 and 9997 as at the start with no correction, no error in the log |

**Left behind:** orders 6092–6097 (all cancelled), returns 4019–4023, credit notes 4021, 4022 and 4024 (0 remaining), 50 queued e-mails, order notes and stock history.
