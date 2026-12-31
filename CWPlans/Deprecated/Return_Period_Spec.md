# CW.Core — when an order can be returned (Q8, the 4.1 rule)

**Date:** 2026-12-30. **State:** approved by Eduardo and applied on 2026-12-30; dev-site run passed the same day (§9). **Version:** stays `2026_12_30_DATA_0.14` (no text, setting, table, permission or template to install).

Decision Q8 (`Manager_Questions_4.1_Gaps.md`; Open Items 2.1.3): a return is allowed once items have shipped, and the days count from the last shipment.

## 1. What changes

| | Today (nop's rule) | After |
|---|---|---|
| **Order in progress** | No return while nop's *Allow return requests only for completed orders* is ticked. Unticked, **any** status takes one, cancelled orders included | Allowed as soon as one parcel has been sent. Pending and cancelled orders never |
| **Days allowed** | Counted from the order date | Counted from the last parcel sent |
| **Units offered** | Units in any parcel, also one that is packed and still in the warehouse | Units in parcels that have left. An item that needs no shipping, once the order is complete |
| **The *Return Item(s)* button** | Can open a page with no items to choose | Shown only when at least one unit can be returned |

**Example.** An order for ten packnames is sent in two parcels, on day 5 and day 40, and the store allows 30 days. Today nothing can be returned before the order is complete, and by then the 30 days are over. After: the first parcel can be returned from day 5 to day 34, and everything in the order from day 40 to day 69.

The rule sits in one method, `IsReturnRequestAllowedAsync`. The customer's order list and order page, nop's return page and post, and the three posts of the CW wizard already ask it. No page changes.

**One more fix comes with it.** The rule closes the return when the last unit is asked for. Posting *Confirm* again at that point (Back, then *Confirm*) would send a signed-in customer to the login page; it now shows their returns, as it should. The same check had an older gap, also closed: a confirmation posted again with an item **added** to it registered that item without checking its quantity.

## 2. Decisions to confirm

**1. nop's switch *Allow return requests only for completed orders* keeps working.** Ticked, the store takes returns for completed orders only (with the new way to count the days). Unticked, it follows the 4.1 rule. nop installs it **ticked**, so it must be unticked for the 4.1 rule to apply: *Configuration › Settings › Order settings*. **My recommendation: accept.** A store can still choose, no new setting is needed, and unticking it goes on the go-live checklist. The alternative is to ignore the switch, which leaves a tick box that does nothing.

**2. An order that was sent but not paid takes a return, as in 4.1.** nop completes an order only once it is paid, so today such an order takes none by itself. After the change, an approved return can give store credit for goods not paid yet (the customer still owes the whole order). **My recommendation: accept.** It is the 4.1 rule, customers who pay by invoice need it, and staff approve every return, with the payment status on the order page. The alternative is to ask for a paid order.

## 3. Where 4.1 had no answer, or a different one

| Case | 4.1 | Here, and why |
|---|---|---|
| **Pickup order** | No separate rule | Counts from the day the customer **collects** it. nop never marks a pickup parcel as shipped, and "ready for pickup" is still in the store |
| **Order that needs no shipping** | Refused when a number of days is set, because it has no parcel | Allowed once complete, counted from the order date, as in 5.00 today. nop's switch for downloads still applies |
| **Complete order with no parcel sent** (completed by hand) | Allowed only with no limit of days | Not allowed. Its items count as not sent, so they cannot be returned today either. An item of the order that needs no shipping can be today, and will not be |
| **Everything sent was already returned** | The button stayed | No button, until the next parcel |

**A consequence of counting from the last parcel:** each new parcel opens the days again for the whole order, the earlier parcels included.

**Not changed:** the reasons, actions, fees, approval, credit and subsidy given back, returns already asked for, and the admin area, where staff process a return whatever its date.

**Known limits, not new, but likelier now** because orders in progress are cancelled more often than completed ones:

- **Cancelling an order after a return was approved.** The store credit stays with the customer and must be deleted by hand. nop also puts the **whole** order back in stock, so units already put back by the return are counted twice (10 ordered, 2 returned and restocked, then cancelled: 12 go back). Staff must correct the stock. I will add this to the open items; it needs its own fix.
- **Products kept in several warehouses only.** nop uses returned units to lower the reserved quantity first, so units of the same order still to be sent can lose their reservation.
- **nop's help text for the number of days** still says the days count from the purchase. The functional guide will give the new rule.

## 4. Features switched off

| Switch | Effect |
|---|---|
| Exchanges off | The rule still applies: it decides when nop's own form opens, and that form is already limited to the units sent. Posting it again after the last unit was asked for goes to the home page |
| PackName, Subsidy, Credit notes, Bulk ordering, Approvals | Not read. An order held for approval is Pending, so it takes no return |
| nop's *Enable Returns System* off | No returns, as today |

## 5. Changes

8 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. The rule without a database

`Plugins/Nop.Plugin.CW.Core/Helpers/OrderReturnPeriodHelper.cs`

**ADD A NEW FILE**

```csharp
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
```

### 2. Only parcels that have left count as shipped (1 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs`

**REPLACE**, lines 996–1000

**FIND**

```csharp
            //a product no longer found counts as one that needs shipping
            var notShipped = shipEnabled.GetValueOrDefault(orderItem.ProductId, true)
                ? Math.Max(orderItem.Quantity - shipped.GetValueOrDefault(orderItem.Id), 0)
                : 0;
            var quantity = returnable.AvailableQuantityForReturn - notShipped;
```

**WITH**

```csharp
            //a product no longer found counts as one that needs shipping; one that needs none has no parcel, so it is
            //handed over when the order is complete
            var notSent = shipEnabled.GetValueOrDefault(orderItem.ProductId, true)
                ? Math.Max(orderItem.Quantity - shipped.GetValueOrDefault(orderItem.Id), 0)
                : order.OrderStatus == OrderStatus.Complete ? 0 : orderItem.Quantity;
            var quantity = returnable.AvailableQuantityForReturn - notSent;
```

### 3. Only parcels that have left count as shipped (2 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs`

**REPLACE**, lines 984–985

**FIND**

```csharp
                           where shipment.OrderId == order.Id
                           group shipmentItem.Quantity by shipmentItem.OrderItemId into grouped
```

**WITH**

```csharp
                           //a parcel that is only packed, or waits to be collected, is not with the customer yet
                           where shipment.OrderId == order.Id && (shipment.ShippedDateUtc != null || shipment.DeliveryDateUtc != null)
                           group shipmentItem.Quantity by shipmentItem.OrderItemId into grouped
```

### 4. Only parcels that have left count as shipped (3 of 3)

`Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs`

**REPLACE**, line 968

**FIND**

```csharp
    /// products and, unless allowed, downloads) less the units not shipped yet, for an item that needs shipping
```

**WITH**

```csharp
    /// products and, unless allowed, downloads) less the units not sent yet, for an item that needs shipping. A unit is
    /// sent when its parcel is marked as shipped or, for a pickup order, as delivered.
```

### 5. The rule in place of nop's

`Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`

**REPLACE**, lines 1963–1968

**FIND**

```csharp
    #endregion

    #region Methods

    #region Exchange/Return Requests

```

**WITH**

```csharp
    /// <summary>
    /// Whether the customer can ask for a return of the order
    /// </summary>
    /// <remarks>
    /// Replaces nop's rule, which takes any status when the store does not limit returns to completed orders, and counts
    /// the days from the order date. Here an order can take a return once items have been sent, the days count from the
    /// last parcel sent, and there must be a unit the return page would offer.
    /// </remarks>
    /// <param name="order">Order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when a return can be asked for
    /// </returns>
    public override async Task<bool> IsReturnRequestAllowedAsync(Order order)
    {
        if (!_returnRequestSettings.ReturnRequestsEnabled || order == null || order.Deleted)
            return false;

        if (!OrderReturnPeriodHelper.IsStatusAllowed(order, _returnRequestSettings.ReturnRequestsForCompletedOrdersOnly))
            return false;

        var periodStartUtc = OrderReturnPeriodHelper.GetPeriodStartUtc(order, await _shipmentService.GetShipmentsByOrderIdAsync(order.Id));
        if (periodStartUtc == null
            || !OrderReturnPeriodHelper.IsWithinPeriod(periodStartUtc.Value, _returnRequestSettings.NumberOfDaysReturnRequestAvailable, DateTime.UtcNow))
            return false;

        return (await _exchangeService.GetReturnableQuantitiesAsync(order)).Any();
    }

    #endregion

    #region Methods

    #region Exchange/Return Requests

```

### 6. A confirmation posted again after the last unit was asked for (1 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/ExchangesController.cs`

**REPLACE**, lines 410–413

**FIND**

```csharp
                var alreadyRegistered = submission.Lines.Where(line => line.Quantity > 0)
                    .Any(line => _exchangeService.IsReturnRequestAlreadyPerformed(line.OrderItemId, gatheredInfo.ReturnRequestGroupId, out _));

                if (!alreadyRegistered)
```

**WITH**

```csharp
                if (GetRegisteredReturnRequestIds(submission, gatheredInfo.ReturnRequestGroupId).Count == 0)
```

### 7. A confirmation posted again after the last unit was asked for (2 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/ExchangesController.cs`

**REPLACE**, lines 383–390

**FIND**

```csharp
        var order = await GetReturnableOrderAsync(model.GatheredInfo.OrderId);
        if (order == null)
            return Challenge();

        var submission = ReturnWizardSubmission.FromGatherForm(form);
        var validation = await _wizardValidator.ValidateAsync(submission);

        // Reaching Confirm with an invalid post means stale or tampered state rather than a mistake,
```

**WITH**

```csharp
        var submission = ReturnWizardSubmission.FromGatherForm(form);

        var order = await GetReturnableOrderAsync(model.GatheredInfo.OrderId);
        if (order == null)
        {
            //the page posted again (a double click) after its requests took the last units the order could return
            var registeredIds = GetRegisteredReturnRequestIds(submission, model.GatheredInfo.ReturnRequestGroupId);
            if (registeredIds.Count == 0)
                return Challenge();

            return RedirectToAction("CustomerReturnRequests", "ReturnRequest", new { returnRequests = string.Join(",", registeredIds) });
        }

        var validation = await _wizardValidator.ValidateAsync(submission);

        // Reaching Confirm with an invalid post means stale or tampered state rather than a mistake,
```

### 8. A confirmation posted again after the last unit was asked for (3 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/ExchangesController.cs`

**REPLACE**, lines 189–190

**FIND**

```csharp
    /// <summary>
    /// Redisplays the gather step with validation messages, keeping the customer's selections intact.
```

**WITH**

```csharp
    /// <summary>
    /// The return requests an attempt has already registered
    /// </summary>
    /// <param name="submission">The parsed post</param>
    /// <param name="returnRequestGroupId">The identifier of the attempt</param>
    /// <returns>The return request ids; empty unless every item posted is registered, so an item added to the post is checked</returns>
    protected virtual IList<int> GetRegisteredReturnRequestIds(ReturnWizardSubmission submission, Guid returnRequestGroupId)
    {
        var ids = new List<int>();

        foreach (var line in submission.Lines.Where(line => line.Quantity > 0))
        {
            if (!_exchangeService.IsReturnRequestAlreadyPerformed(line.OrderItemId, returnRequestGroupId, out var returnRequestId))
                return [];

            ids.Add(returnRequestId);
        }

        return ids;
    }

    /// <summary>
    /// Redisplays the gather step with validation messages, keeping the customer's selections intact.
```

**What becomes dead:** nothing. nop's own rule is no longer reached; it is nop's code and stays.

## 6. Tests

23 new tests and one changed, in three files. I add them to the repository with the changes.

| File (`Tests/CW.Tests/Core/…`) | Tests |
|---|---|
| `Services/Orders/ReturnRequestAllowedTests.cs` (new) | 17: status, last parcel, exact day limit, no limit, completed orders only, pickup, no shipping, nothing left, unpaid, switched off |
| `Services/Exchanges/ReturnableQuantitiesTests.cs` | 3 added: packed or waiting for collection, collected, and the rule asked together with the real quantities. 1 changed: the item that needs no shipping |
| `Controllers/ExchangesControllerSubmissionTests.cs` | 3 added: *Confirm* posted again after the last unit, a first *Confirm* on a closed order, an item added to a repeated *Confirm* |

**Checked on a scratch copy with these changes:** it builds, and the whole suite passes (**2,734**, 0 failed), with the registration and service-cycle tests in it. No view changes. Before the changes 14 of these tests failed: 11 for the rule, 2 for *Confirm*, 1 for the item that needs no shipping.

**Independent review:** it found the *Confirm* problem, the item that needs no shipping and the stock count on a cancelled order. The first two are fixed here, the third is in §3. Not checked yet: the real pages and database (§7).

## 7. Test plan (dev site)

**Settings touched and put back:** *Allow return requests only for completed orders*, *Number of days that the return request is available*, and the Exchanges switch of store 1. **Left behind:** one test order (cancelled at the end), its two parcels, two return requests, one credit note (deleted in T10) and the queued e-mails.

| # | Step | Expected |
|---|---|---|
| T0 | Note the settings. Untick *only for completed orders*, 30 days | Saved |
| T1 | Place a packname order with two lines of two units and **mark it as paid**, so it is *Processing*. Open it as the customer | No *Return Item(s)* on the order page or in the order list |
| T2 | Create a parcel with one unit of line 1, **not** marked as shipped | Still no button; the return address opened by hand goes to the home page |
| T3 | Mark the parcel as shipped | Still *Processing*, *Partially shipped*. Button on both pages; the return page offers one unit of line 1 only |
| T4 | Return that unit with the wizard, for store credit. Then go back and *Confirm* again | Registered once, as Pending. The second *Confirm* shows the returns list, not the login page. The button is gone |
| T5 | Approve the return in the admin area | Approved with its credit note, as on a completed order |
| T6 | Create a second parcel with the rest and mark it as shipped (and as delivered, so the order becomes *Complete*: the site completes orders on delivery). Set the second parcel's date 10 days back and the first one's 40 days back | Button shown: the last parcel decides |
| T7 | Set the second parcel's date 31 days back. Then set the days to 0 | No button; then the button again |
| T8 | 30 days, second parcel 10 days back, tick *only for completed orders*. Look at this order, and at another *Processing* order with a parcel sent (one already on the site) | Button on this one; none on the other |
| T9 | Switch Exchanges off and open the return page. Send one unit with nop's form | nop's form offers the same units; the return is registered. Switch Exchanges on again |
| T10 | Untick *only for completed orders*, cancel the order, delete the credit note. Read *System › Log* | No button on the cancelled order; no error of the run |

Pickup orders are covered by the unit tests only: a run would need a pickup point set up in the store.

## 8. Documents to update when it lands

- `Exchanges_Returns_CreditNotes_Reference.md` §6.2 and §7 (the rule, what "sent" means); `CWDocs/Exchanges_Returns_Credit_Notes_Functional_Guide.md` (diagram, §4 tables, §5.1).
- `Subsidy_PackName_Open_Items.md`: 2.1.3 removed, the stock count of a cancelled order after a return added, the switch added to the go-live checklist (§6). `NOP41_To_500_Gap_Analysis.md` D3 and `Manager_Questions_4.1_Gaps.md` Q8: done.
- `CLAUDE.md` §3.2 (test count), and a row in §10.3: this method replaces nop's `IsReturnRequestAllowedAsync` without calling it, so a nop change to that rule must be compared at each upgrade.
- This spec moves to `CWPlans/Deprecated/` with the run's results.

## 9. Test run (2026-12-30, dev site, store 1, order 6089, customer 7 impersonated)

| # | Result |
|---|---|
| T0 | Pass. Before: *only for completed orders* ticked, 365 days |
| T1 | Pass. The order was first held for approval (the branch has a rule): no button while held. Approved from the admin page, then *Processing* and paid: no button, and the return address goes to the home page |
| T2 | Pass. Parcel 5021 packed: no button |
| T3 | Pass. Shipped: button on both pages, one unit of line 1 only |
| T4 | Pass. Return 4016 registered once; the second *Confirm* shows it again. The button is gone |
| T5 | Pass. Approved on a *Processing* order: credit note 4019 of 25.00 |
| T6 | Pass, on the order in *Processing* and again when *Complete* |
| T7 | Pass, also in both states for 31 days; with 0 days the button is back |
| T8 | Pass. Order 4 (*Processing*, shipped) has the button with the switch unticked and none with it ticked. The *Complete* order also loses it after 31 days with the switch ticked |
| T9 | Pass. nop's form offers the same units and registered return 4017 |
| T10 | Pass. No button on the cancelled order; the cancel put the two units of each line back (9992 to 9994, 9989 to 9991); the approved return had put none back |

**Log:** no error of the change. One *Google Analytics* error while the order was placed, from nop's own plugin; the log already held it many times, from 2026-12-22 and 2026-12-28 among others.

**Not run:** pickup orders (unit tests only), and a return opened by the real buttons in the browser: the run posted the same forms the pages send.

**Left behind:** order 6089 (cancelled), parcels 5021 and 5022, returns 4016 (authorised) and 4017 (pending), and the queued e-mails. Credit note 4019 was deleted. Every setting is as it was.
