# CW.Core — an order deleted without being cancelled, and deleting a return

**Date:** 2026-12-31. **State:** approved and applied 2026-12-31; the dev-site run passed the same day (§9). **Version:** `2026_12_31_DATA_0.17` (two database views, three texts), so the plugin update must run.

Two items of `Subsidy_PackName_Open_Items.md`: **2.1.17** and **2.1.18**. Both were left out of the last change on purpose.

## 1. An order deleted without being cancelled first (2.1.17)

**Today.** A customer pays $40 of an order with store credit. Staff delete the order without cancelling it. nop puts the stock back and the subsidy comes back, but the $40 stays spent. And if a return of that order had given store credit, the customer keeps that credit.

**After the change** a deleted order counts as a cancelled one, in both directions:

- **What the order spent comes back** to the customer's credit notes.
- **The credit note of a return of that order drops to $0.** A credit note added by hand is never touched, even when it names the order.
- **The lists say why.** The customer's *Store credit* grid in the admin area says "Order cancelled or deleted, withdrawn". The history and *My Store Credit* mark the use "Order cancelled or deleted, returned".

It is calculated in the views, as the subsidy is: nothing is written or deleted.

## 2. Deleting a return (2.1.18)

**Today.** *Delete* on a return removes nop's row and nothing else, whatever the state of the return:

| The return was | What goes wrong |
|---|---|
| Approved, with units back in stock | The count of those units is lost. Cancelling the order later puts them back a second time |
| Approved | The customer can return the same units again, and keeps the first store credit, subsidy or replacement |
| Waiting for a decision | The request it belongs to waits for a decision that can no longer be made, so its outcome and its fees are never recorded |
| Rejected or cancelled, nothing put back | Nothing |

**After the change** only the last kind can be deleted. For the others staff stay on the return and read: "This return cannot be deleted. Only a rejected or cancelled return that put no units back in stock can be deleted. A return that is not approved yet can be rejected or cancelled instead."

**This is wider than the open item said.** It recommended refusing only when units were put back. Reading what else a deleted return leaves behind showed the second and third rows of the table, and the second one gives the same money twice. One rule covers all three. The cost:

- Staff who want to delete a return that waits for a decision reject or cancel it first, and that sends the customer the rejection e-mail.
- **An approved return can never be deleted.** Approval is final. The one exception is an exchange whose replacement still waits in the cart: *Undo Approval* and then reject it.

**One more fix comes with it.** Today the page refuses to save a return for store credit when its fees reach the credit it gives, *even when staff reject it*. A return of a $0 item could therefore be neither rejected nor cancelled, and with the new rule not deleted either. The check no longer runs when the new status is Rejected or Cancelled, because such a return gives no credit and charges no fee.

## 3. What changes for existing data, and the limits

- **Existing balances.** The new rule applies at once to orders deleted in the past. The dev site has no deleted order, so none of its 24 credit notes and 29 uses changes. On a site with deleted orders, balances can change in both directions.
- **Existing returns.** Of the 36 returns on the dev site, 5 can still be deleted: the rejected ones.
- **Returns deleted in the past** stay as they are. The dev site has none that left anything behind.
- **Cancel before deleting is still better** when the order had a return. Cancelling leaves staff a note about credit already spent elsewhere or a replacement already ordered. Deleting leaves none, because nop does not open the page of a deleted order.
- **On *My Store Credit*** the number of a deleted order is still a link, and nop does not open that order for the customer. It is so today.
- **A return that put units back in stock can never be deleted**, even when it is rejected later: nop does not let that number go down.
- **Deleting one line of an order** (*Edit* on the order page of an order without a packname) still puts back the whole line, the returned units included. That is nop's own code. I would add it to the open items.
- **The *Delete* button stays visible** on every return. The message tells staff what to do instead, which a missing button would not.

## 4. Features switched off

| Switch | Effect |
|---|---|
| Credit notes off | The balances still follow the deleted orders, as they follow the cancelled ones |
| Exchanges off | The delete is refused by the same rule. The stock and the credit exist whatever the switch says now |
| PackName, Subsidy, Bulk ordering, Approvals | Not read |

## 5. Changes

19 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. The store credit views leave out deleted orders, as the subsidy views do (1 of 5)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, line 1089

**FIND**

```csharp
					cn.[Amount] - SUM(CASE WHEN o.OrderStatusId != 40 THEN h.[Amount] ELSE 0 END) OVER (PARTITION BY h.[CreditNoteId] ORDER BY h.[CreatedOnUtc], h.[Id] ROWS UNBOUNDED PRECEDING) as [Remain]
```

**WITH**

```csharp
					cn.[Amount] - SUM(CASE WHEN o.OrderStatusId != 40 AND o.[Deleted] = 0 THEN h.[Amount] ELSE 0 END) OVER (PARTITION BY h.[CreditNoteId] ORDER BY h.[CreatedOnUtc], h.[Id] ROWS UNBOUNDED PRECEDING) as [Remain]
```

### 2. The store credit views leave out deleted orders, as the subsidy views do (2 of 5)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, lines 1075–1078

**FIND**

```csharp
    //The running total skips any history row whose order is cancelled (OrderStatusId = 40), the
    //same exclusion CreateViewCreditNoteRemainSql applies to the header balance — otherwise a
    //cancelled order's consumption would still show as "spent" in every later row's running Remain,
    //even though the header balance has already excluded it.
```

**WITH**

```csharp
    //The running total skips any history row whose order is cancelled (OrderStatusId = 40) or deleted,
    //the same exclusion CreateViewCreditNoteRemainSql applies to the header balance — otherwise such an
    //order's consumption would still show as "spent" in every later row's running Remain,
    //even though the header balance has already excluded it.
```

### 3. The store credit views leave out deleted orders, as the subsidy views do (3 of 5)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, line 1072

**FIND**

```csharp
					src.[OrderStatusId]";
```

**WITH**

```csharp
					src.[OrderStatusId], src.[Deleted]";
```

### 4. The store credit views leave out deleted orders, as the subsidy views do (4 of 5)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, lines 1059–1060

**FIND**

```csharp
					CASE WHEN cn.[ReturnRequestId] > 0 AND src.[OrderStatusId] = 40 THEN 0
						ELSE cn.[Amount] - ISNULL(SUM(CASE WHEN o.OrderStatusId != 40 THEN h.[Amount] ELSE 0 END), 0) END as [Remain],
```

**WITH**

```csharp
					CASE WHEN cn.[ReturnRequestId] > 0 AND (src.[OrderStatusId] = 40 OR src.[Deleted] = 1) THEN 0
						ELSE cn.[Amount] - ISNULL(SUM(CASE WHEN o.OrderStatusId != 40 AND o.[Deleted] = 0 THEN h.[Amount] ELSE 0 END), 0) END as [Remain],
```

### 5. The store credit views leave out deleted orders, as the subsidy views do (5 of 5)

`Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

**REPLACE**, lines 1045–1047

**FIND**

```csharp
    //View for supporting live-computed Credit Note balances (Amount minus non-cancelled-order consumption).
    //A note a return raised has nothing left once the order that was returned is cancelled: the cancellation gives
    //that order back whole, the returned units included. A note added by hand does not depend on its order.
```

**WITH**

```csharp
    //View for supporting live-computed Credit Note balances (Amount minus the consumption of orders neither cancelled
    //nor deleted). A note a return raised has nothing left once the order that was returned is cancelled or deleted: that
    //gives the order back whole, the returned units included. A note added by hand does not depend on its order.
```

### 6. The description of the orders that gave their credit back

`Plugins/Nop.Plugin.CW.Core/Services/CreditNotes/ICreditNotesService.cs`

**REPLACE**, lines 40–41

**FIND**

```csharp
    /// Of some orders, those whose store credit counts as given back: the cancelled ones, and any that no longer exist.
    /// The same orders the balance views leave out.
```

**WITH**

```csharp
    /// Of some orders, those whose store credit counts as given back: the cancelled and the deleted ones, and any that
    /// no longer exist. The same orders the balance views leave out.
```

### 7. A deleted order counts as given back in the lists too

`Plugins/Nop.Plugin.CW.Core/Services/CreditNotes/CreditNotesService.cs`

**REPLACE**, line 176

**FIND**

```csharp
            .Where(order => orderIds.Contains(order.Id) && order.OrderStatusId != (int)OrderStatus.Cancelled)
```

**WITH**

```csharp
            .Where(order => orderIds.Contains(order.Id) && order.OrderStatusId != (int)OrderStatus.Cancelled && !order.Deleted)
```

### 8. The description of the remaining balance

`Plugins/Nop.Plugin.CW.Core/Domain/CreditNotes/CreditNote.cs`

**REPLACE**, lines 44–45

**FIND**

```csharp
    /// every CreditNoteHistory row belonging to a non-cancelled order, and zero when a return raised the note and the
    /// returned order is cancelled. <see cref="Services.CreditNotes.CreditNotesService"/>
```

**WITH**

```csharp
    /// every CreditNoteHistory row belonging to an order neither cancelled nor deleted, and zero when a return raised the
    /// note and the returned order is cancelled or deleted. <see cref="Services.CreditNotes.CreditNotesService"/>
```

### 9. Only a rejected or cancelled return can be deleted

`Plugins/Nop.Plugin.CW.Core/Filters/ReturnRequestDeleteGuardFilter.cs`

**ADD A NEW FILE**

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Web.Areas.Admin.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Refuses to delete a return unless it was rejected or cancelled and put none of its units back in stock.
/// </summary>
/// <remarks>
/// <para>
/// nop deletes the row of the return and nothing else. The units of a deleted return count as never returned, so the
/// customer could return them again while the store credit and the replacement of the first return stay; the units it
/// put back would be put back again when the order is cancelled; and an undecided return would leave the request it
/// belongs to waiting for a decision that cannot come. A rejected or cancelled return has already released its units
/// and is a decided item of its request.
/// </para>
/// <para>
/// <b>Matched on nop's controller type and method name.</b> <c>ReturnsController</c> derives from nop's
/// <c>ReturnRequestController</c>, so the delete is reachable under both controller names; the type test covers both.
/// </para>
/// <para>
/// <b>No feature-switch check.</b> The stock, the credit and the units exist whatever the switches say now.
/// </para>
/// </remarks>
public class ReturnRequestDeleteGuardFilter : IAsyncActionFilter
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly IReturnRequestService _returnRequestService;

    #endregion

    #region Ctor

    public ReturnRequestDeleteGuardFilter(ILocalizationService localizationService,
        INotificationService notificationService,
        IReturnRequestService returnRequestService)
    {
        _localizationService = localizationService;
        _notificationService = notificationService;
        _returnRequestService = returnRequestService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Whether deleting the return changes nothing for the stock, the customer or the rest of its request
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    protected static bool CanBeDeleted(ReturnRequest returnRequest) =>
        ExchangesHelper.IsRejectedReturnRequestStatus(returnRequest.ReturnRequestStatus)
            && returnRequest.ReturnedQuantity <= 0;

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller is not ReturnRequestController
            || context.ActionDescriptor is not ControllerActionDescriptor { MethodInfo.Name: nameof(ReturnRequestController.Delete) }
            || !context.ActionArguments.TryGetValue("id", out var value)
            || value is not int id)
        {
            await next();
            return;
        }

        //nop answers for a return that does not exist
        var returnRequest = await _returnRequestService.GetReturnRequestByIdAsync(id);

        if (returnRequest == null || CanBeDeleted(returnRequest))
        {
            await next();
            return;
        }

        _notificationService.ErrorNotification(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.Delete.NotAllowed"));

        //back to the return's own page, where the delete button was
        context.Result = new RedirectToActionResult(nameof(ReturnRequestController.Edit), "ReturnRequest", new { id });
    }

    #endregion
}
```

### 10. Register the filter

`Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`

**REPLACE**, line 261

**FIND**

```csharp
            options.Filters.Add<ReturnReasonActionDeleteGuardFilter>(1);
```

**WITH**

```csharp
            options.Filters.Add<ReturnReasonActionDeleteGuardFilter>(1);
            options.Filters.Add<ReturnRequestDeleteGuardFilter>(1);
```

### 11. The texts (1 of 2)

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1951

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.Returns.OrderCancelled"] = "The order of this return was cancelled or deleted, so nothing more can be approved or put back in stock for it. Reject or cancel the return instead.",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.Returns.OrderCancelled"] = "The order of this return was cancelled or deleted, so nothing more can be approved or put back in stock for it. Reject or cancel the return instead.",
            ["Plugins.CW.Core.Admin.Returns.Delete.NotAllowed"] = "This return cannot be deleted. Only a rejected or cancelled return that put no units back in stock can be deleted. A return that is not approved yet can be rejected or cancelled instead.",
```

### 12. The texts (2 of 2)

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1268

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.CreditNotes.OrderCancelled"] = "Order cancelled, withdrawn",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.CreditNotes.OrderCancelled"] = "Order cancelled or deleted, withdrawn",
```

### 13. The version that runs the plugin update

`Plugins/Nop.Plugin.CW.Core/plugin.json`

**REPLACE**, line 5

**FIND**

```json
  "Version": "2026_12_31_DATA_0.16",
```

**WITH**

```json
  "Version": "2026_12_31_DATA_0.17",
```

### 14. The description of the view

`Plugins/Nop.Plugin.CW.Core/Domain/CreditNotes/Views/CreditNoteBalance.cs`

**REPLACE**, lines 6–7

**FIND**

```csharp
/// Read-only view over CreditNote with a live-computed Remain balance (Amount minus every
/// CreditNoteHistory row belonging to a non-cancelled order). Backed by
```

**WITH**

```csharp
/// Read-only view over CreditNote with a live-computed Remain balance (Amount minus every CreditNoteHistory row
/// belonging to an order neither cancelled nor deleted; see <see cref="CreditNote.Remain"/>). Backed by
```

### 15. A return can be rejected or cancelled whatever its fees and its price

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Validators/Exchanges/ReturnExchangeRequestValidator.cs`

**REPLACE**, lines 125–127

**FIND**

```csharp
        RuleFor(m => m.AdditionalFeeAmount)
            .MustAsync((model, id, _) => ValidFeesAmountAsync(model, returnRequestService, exchangeService, exchangesLogic))
            .When(model => model.ExchangeReturnMode == ExchangeReturnMode.CreditNote)
```

**WITH**

```csharp
        //a rejected or cancelled return raises no credit note and charges no fee
        RuleFor(m => m.AdditionalFeeAmount)
            .MustAsync((model, id, _) => ValidFeesAmountAsync(model, returnRequestService, exchangeService, exchangesLogic))
            .When(model => model.ExchangeReturnMode == ExchangeReturnMode.CreditNote
                && !ExchangesHelper.IsRejectedReturnRequestStatus((ReturnRequestStatus)model.ReturnRequestStatusId))
```

### 16. The text of a use whose order was cancelled or deleted

`Plugins/Nop.Plugin.CW.Core/Services/Approvals/OrderApprovalLocaleResources.cs`

**REPLACE**, line 53

**FIND**

```csharp
        ["Plugins.CW.Core.StoreCredit.GivenBack"] = "Order cancelled, returned",
```

**WITH**

```csharp
        ["Plugins.CW.Core.StoreCredit.GivenBack"] = "Order cancelled or deleted, returned",
```

### 17. A comment

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CreditNotesModelFactory.cs`

**REPLACE**, line 104

**FIND**

```csharp
        //a return's credit ends when the returned order is cancelled: say why the note has nothing left
```

**WITH**

```csharp
        //a return's credit ends when the returned order is cancelled or deleted: say why the note has nothing left
```

### 18. The description of the status

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/CreditNotes/CreditNoteHistoryModel.cs`

**REPLACE**, line 31

**FIND**

```csharp
    /// Where the use stands: its order waits for approval, or was cancelled and the credit came back; empty otherwise
```

**WITH**

```csharp
    /// Where the use stands: its order waits for approval, or was cancelled or deleted and the credit came back; empty
    /// otherwise
```

### 19. The description of the credit that came back

`Plugins/Nop.Plugin.CW.Core/Models/CreditNotes/StoreCreditsModel.cs`

**REPLACE**, line 43

**FIND**

```csharp
        /// <summary>The order was cancelled: the credit came back</summary>
```

**WITH**

```csharp
        /// <summary>The order was cancelled or deleted: the credit came back</summary>
```

## 6. Tests

29 new test cases, which I add to the repository with the changes.

| File (`Tests/CW.Tests/Core/…`) | Tests |
|---|---|
| `Filters/ReturnRequestDeleteGuardFilterTests.cs` (new) | 19: every status, with and without units put back; both controller names; a return that does not exist; no id; other actions; nop's `Delete` still takes `id` |
| `Services/CreditNotes/CreditNoteViewsTests.cs` (new) | 3: both views leave out deleted orders; only a return's note ends with its order |
| `Validators/ReturnFeesOfRejectedReturnTests.cs` (new) | 7: a $0 return and one with high fees can be rejected or cancelled; approving them is still refused |
| `Services/CreditNotes/GivenBackCreditTests.cs` | The existing test now expects the deleted order among those that gave the credit back |
| `Infrastructure/NopStartupTests.cs` | The new filter is in the list of registered ones |

**Checked on a scratch copy with these changes:** it builds and the whole suite passes (**2,838**, 0 failed), with the registration and service-cycle tests in it. No view changes, and no member a view reads changes; the views of the current code compile.

**The balances are SQL**, so the unit tests only read the text of the views. I also ran both queries read-only: on the dev database (no balance changes) and on made-up rows. There, a return's note went to $0 when its order was deleted, cancelled or both, a manual note stayed at $100, and only the live order's use was counted.

**Independent review:** the reviewer followed every way to delete an order or a return, every reader of store credit, and the filter. They found one blocker, the $0 return of §2, which is fixed here. Their other corrections are in this version too: the message told staff to reject an approved return, which is not possible; five texts and comments still said only "cancelled"; and the test plan used orders that this site does not let customers return.

## 7. Test plan (dev site)

**Deletes records, on purpose:** two test orders and one rejected test return, all made in this run. **Left behind:** two more test orders (cancelled at the end), their returns, credit notes, order notes, queued e-mails and stock history. I note the stock and the settings first, and put them back.

This site accepts returns of completed orders only, so orders A, C and D are paid, shipped and delivered. Approving does not put units back by itself here, so the number is typed in *Returned quantity* in the same save.

| # | Step | Expected |
|---|---|---|
| T0 | After the restart: plugin version, *System › Log*, and every credit note balance of the dev customer | `2026_12_31_DATA_0.17`, no error, the same balances as before |
| T1 | Order A: 3 of a product with tracked stock, paid without subsidy or store credit. Return 2 and approve for store credit with 2 back in stock. Add a manual credit note on order A | Stock up by 2; both credit notes are open |
| T2 | *Delete* on that return | Refused with the message; the return is still there |
| T3 | Order B, which uses store credit. Delete order B without cancelling it | The credit is back to what it was before order B; the history says "Order cancelled or deleted, returned" |
| T4 | Delete order A without cancelling it | Stock up by 1, not 3. The return's credit note is $0, "Order cancelled or deleted, withdrawn"; the manual one is unchanged; *My Store Credit* counts only the manual one |
| T5 | Order C. Ask for a return of 1, then *Delete* it while it waits for a decision | Refused |
| T6 | On the same return, type an additional fee above its price and choose *Authorised*; then the same with *Rejected* | Authorised is refused, as today; Rejected is saved |
| T6b | *Delete* it | Deleted, as today |
| T7 | Order D, 2 units: return 1, approve with 1 back in stock, *Delete* it with *Exchanges* **off** | Refused |
| T8 | Exchanges **on** again, the same | Refused |
| T9 | Cancel orders C and D | Stock right: all of C, all of D less the unit already back |
| T10 | Restore the setting and the stock; read *System › Log* | No error of the run |

## 8. Documents to update when it lands

- `Subsidy_PackName_Open_Items.md`: 2.1.17 and 2.1.18 removed; deleting one line of an order after a return of it added.
- `Exchanges_Returns_CreditNotes_Reference.md` §8.1 (deleting a return), §8.3 and §9.6 (the limits), and its DevNotes; `CWDocs/Exchanges_Returns_Credit_Notes_Functional_Guide.md`.
- `Feature_Toggles_Reference.md`: the row of the views says "cancelled or deleted"; a row for the new filter.
- `Order_Approval_Analysis.md` §4: the side finding is fixed.
- `CLAUDE.md` §3.2 and §13.1 (version), §13.4 (the new filter in the list of global filters).
- This spec moves to `CWPlans/Deprecated/` with the run's results.

## 9. Test run (2026-12-31, dev site, customer 2044, orders 6098–6101, returns 4024–4026)

| # | Result |
|---|---|
| T0 | Pass. Version `2026_12_31_DATA_0.17`, both views new, the three texts installed, balances as before, no error |
| T1 | Pass. Order 6098, 3 units: 2 returned, approved and back in stock (9988 → 9990); notes 4025 ($50.00) and 4026 (manual, $10.00) open |
| T2 | Pass. Refused; also done with the *Delete* button on the page, which shows the message |
| T3 | Pass. Order 6101 spent $25.00 of note 4025; deleting it brought the note back to $50.00, "Order cancelled or deleted, returned" in both lists, and its unit back |
| T4 | Pass. Deleting 6098: 9991 → 9992 (1, not 3). Note 4025 at $0, "Order cancelled or deleted, withdrawn"; the manual note still $10.00; *My Store Credit* $35.00 (that note and the one of order 6100) |
| T5 | Pass. Return 4025 of order 6099, waiting for a decision: refused |
| T6, T6b | Pass. With a $40 fee on a $25 item, authorising is refused and rejecting is saved; then the return was deleted |
| T7, T8 | Pass. Return 4026 of order 6100, 1 unit back in stock: refused with *Exchanges* off and on |
| T9 | Pass. 6099 cancelled: 9992 → 9993. 6100 cancelled: 9993 → 9994 (1 of 2, the other was already back) |
| T10 | Pass. Settings as before, stock 9994 and 9997 as at the start with no correction, no error in the log |

**Deleted:** orders 6098 and 6101, return 4025. **Left behind:** orders 6099 and 6100 (cancelled), returns 4024 and 4026, credit notes 4025 and 4027 (0 remaining) and 4026 ($10.00, still open), 31 queued e-mails, order notes and stock history.
