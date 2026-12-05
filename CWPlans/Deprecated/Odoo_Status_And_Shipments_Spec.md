# Integration.Odoo: showing the Odoo status and recording nop shipments (P21) — spec

Started 2026-12-04. **Stage: design, for review and approval.** Tier 2. Open item P21
(`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §7). Eduardo gave permission to edit plugin
code this session, so once this design is approved Claude writes the code itself. That is why there is no FIND / REPLACE
section. §4 lists every file and what changes in it.

Integration.Odoo code only. CW.Core's code does not change. Its returns and its shipment pages read the nop shipments
this spec records.

**The decisions taken on 2026-12-04** (Eduardo approved the recommendations in chat):

| # | Decision |
|---|---|
| D1 | One nop shipment per Odoo delivery in state `done`, with nop's shipped and delivered dates both set to Odoo's `date_done`. Quantities a nop shipment already holds (one an admin added) are not recorded twice. A nop shipment is never edited or deleted. |
| D2 | Option A is built as decided on 3 December. The manager is told that it changes nop's shipping status, while manager question Q9 says "show only". |
| D3 | nop's "Shipped" and "Delivered" e-mails are sent, as they are for a shipment an admin adds with both boxes ticked. |
| D4 | Con notes are shown, with no second tracking line. `tracking` is shown only when a delivery has no con note. A setting holds courier tracking addresses for when Odoo's `url` is `false`. |
| D5 | A missing store mapping no longer stops the status reads for good. The send row remembers the Odoo store the order went to. |

---

## 1. What happens today

- **The status is read and kept, but not shown.** `OrderSyncService.ReadStatusAsync` reads `estore_order_status`.
  - It keeps the answer as `Odoo_OrderSend.StatusJson`, and `OdooOrderPayloadRules.Summarise` sums it up as
    `ProgressId`.
  - `OdooOrderStatusResponse` reads only `found`, `contract_version`, each branch's `sale_order`, `state`,
    `delivery_status` and `destination`, and each invoice's `number`, `type`, `state` and `branch_orders`.
  - The only place the status shows is the *Odoo › Orders* page: one word and the sales order numbers.
- **No nop shipment is recorded.** CW.Core offers a shipped product's units for return only once a nop shipment holds
  them (`ExchangeService.GetReturnableQuantitiesAsync`, which counts shipment items of any state). An admin adds the
  shipment by hand (reference §4.7).
- **Status reads stop for good when a store loses its mapping** (`ReadStatusAsync`, lines 851–856).
  - The read looks up the Odoo store through today's `Odoo_StoreMapping`. When a nop store has no mapping, it sets
    `NextStatusReadOnUtc = null` and never reads the order again.
  - That is what happened on the dev site. Orders 5046 and 5049–5057 are on nop store 1 and were sent to Odoo store 2.
    The store sync later mapped Odoo store 2 to nop store 5, and every read of those orders stopped on 2 December.
  - A mapping that moved to another store would give the wrong answer as well. Had nop store 1 been mapped to Odoo store
    3, which has no `NOP-5055`, the read would get `found: false` and mark the order *Refused*. On the dev site this did
    not happen: on 4 December all ten rows were still *Sent*, and nop store 1 had no mapping.

## 2. What real answers look like

Real answers were read from staging on 2026-12-04 and saved as fixtures in `Tests/CW.Tests/Integration.Odoo/Fixtures/OdooStatus/` (first saved in `CWPlans/TestData/OdooStatus/`) (README
there). The design rests on these facts:

| Fact | Consequence |
|---|---|
| `line_id` is nop's `OrderItem.Id`, as a **string** (`"5100"`) | The key from an Odoo delivery's items to the nop order items |
| Missing values are `false`: `tracking`, `url`, `backorder_of`, `date_done`, `po_number`, a box's `number`, an address's `zip` / `country` | Every display field reads `false` (and `null`, and a number where text is expected) as empty, never as an error |
| A delivery's `state` is `done`, `assigned`, `waiting` (not in the brief's list), `confirmed`, `draft` or `cancel` | Only `done` is recorded. The words shown map the known states and treat any other as "being prepared" |
| A `waiting` delivery has `items: []` | Only a `done` delivery says what went out |
| The tracking reference comes back as a con note with no boxes (NOP-5055) | D4: no second tracking line |
| A satchel's con note is the delivery's con note (NOP-5054: `TESTBOX148` on `SAT000001`) | The nop shipment takes the con note numbers as its tracking number |
| A backorder is a further `done` delivery with `backorder_of` (WH/OUT/00153 of 00150) | Each delivery is its own nop shipment, recorded oldest first |
| One invoice covers two branch orders (`branch_orders: ["S00147","S00146"]`) | The invoice is shown once for the order, with the branch orders it covers |
| The invoice's `currency` is `USD` on staging, while the nop order is AUD | The amount is shown with Odoo's own currency code, never converted or relabelled |
| `date_done` is UTC, `"yyyy-MM-dd HH:mm:ss"`; an invoice's `date` is a date alone | Parsed invariant. A value that cannot be parsed reads as empty |

## 3. The design

### 3.1 The status model reads the whole answer, leniently

`OdooOrderStatusResponse` gains every field of the brief's answer (§2 of the brief), in classes beside it:
- `OdooOrderStatusBranch` adds `branch_id`, `branch`, `kind`, `address_to_check`, `lines`, `deliveries`.
- New classes: `OdooOrderStatusLine`, `OdooOrderStatusDelivery`, `OdooOrderStatusAddress`, `OdooOrderStatusConNote`,
  `OdooOrderStatusBox`, `OdooOrderStatusSatchel` and `OdooOrderStatusItem`.
- `OdooOrderStatusInvoice` adds `payment_state`, `amount_total`, `currency`, `date`.

**Every field of the status answer reads leniently.** A field of an unexpected shape reads as empty and never fails the
read. Today one unexpected token throws `JsonException`, the whole answer is kept unread, and both the progress and the
shipments wait. Three converters in `Models/Responses/OdooStatusJsonConverters.cs`:

| Converter | Reads | As |
|---|---|---|
| `OdooTextJsonConverter` (`string`) | a string; a number (as invariant text); `false`, `null`, `true`, an object or an array | the text; the number's text; null (an object or array is skipped) |
| `OdooNumberJsonConverter` (`decimal?`) | a number; a string holding an invariant number; anything else | the value; the parsed value; null |
| `OdooListJsonConverterFactory` (`List<T>`) | an array; `false`, `null` or anything else | the list; an empty list (anything else is skipped). The elements of a `List<string>` (`branch_orders`, a con note's `boxes`) read with `OdooTextJsonConverter`, and an element that reads as null is dropped, so `[false]` or `[12]` never throws. The elements of a list of objects read with the class's own lenient fields; an element that is not an object is skipped |

The existing fields move from `StringOrFalseJsonConverter` to `OdooTextJsonConverter`. `StringOrFalseJsonConverter` stays
for the product and partner reads, where a wrong shape should still say which field was wrong. Ids (`branch_id`,
`product_id`) use the existing `OdooOptionalIntJsonConverter`. `found` stays a plain `bool`: an answer whose `found` is not
a boolean is not an answer to read.

Parsing helpers live on the classes, not in views:
- `OdooOrderStatusDelivery.DoneOnUtc` (`DateTime?`, from `date_done`, invariant `yyyy-MM-dd HH:mm:ss`, UTC).
- `ScheduledOnUtc`.
- `IsDone` (`state == "done"`, ignoring case).
- `OdooOrderStatusItem.OrderItemId` (`int?`, from `line_id`).

### 3.2 The send row remembers its Odoo store (D5)

`OdooOrderSend` gains `OdooStoreId` (`int?`). It is set when Odoo takes the order (`SendOrderAsync`, from
`built.Payload.StoreId`).

`ReadStatusAsync` reads the order's status with this store, falling back to today's mapping for rows sent before the
column existed. Either way, the read now behaves as follows:

| Situation | Today | Now |
|---|---|---|
| The order no longer exists | reads stop (`NextStatusReadOnUtc = null`) | unchanged |
| The row has `OdooStoreId` | — | reads with it, whatever the mapping says now |
| No `OdooStoreId`, and the order's store is mapped | reads with the mapping | unchanged, and an answer with `found: true` saves that store on the row (`OdooStoreId ??=`) |
| No `OdooStoreId`, and the store is not mapped | reads stop for good | **read again in 6 hours** (`NextStatusReadOnUtc = now + 6 h`). The row's `Message` says the store is not linked and that the read tries again. The warning is logged only when the row's message changes to it, not on every retry |
| `found: false` | *Refused*, reads stop | unchanged. With the store remembered, this now means Odoo really no longer has the order. The message drops "or the store is now linked to another Odoo store" for rows that have `OdooStoreId` |

**Every read stamps when it was tried.** `OdooOrderSend` also gains `StatusTriedOnUtc` (`DateTime?`), set and saved
**before** Odoo is called, by every read (scheduled, *Refresh status*, the card's read on open). `StatusReadOnUtc` keeps
meaning "last answer read". The card's staleness rule (§3.4) works from `StatusTriedOnUtc`, so a read that fails or times
out still counts as a try.

**Re-arming the reads that stopped.** The migration (§4, `OrderStatusMigration`) sets `NextStatusReadOnUtc` to the
moment of the update on every row that is *Sent* and has `NextStatusReadOnUtc` null, **whatever `DoneOnUtc` says**. An
invoiced or cancelled order whose reads stopped also has deliveries to record. After one read, `NextStatusRead` gives
null again for an order done more than 30 days ago, so nothing loops. On a site that never lost a mapping, the re-arm
matches only those old done orders, which are read once.

The dev site's rows also need their Odoo store. They went to Odoo store 2, which the migration cannot know: the test
plan sets it (T0).

### 3.3 Recording nop shipments from Odoo's deliveries (D1, D3)

A new service, `IOdooShipmentService` / `OdooShipmentService` (`Services/`). `OrderSyncService.ReadStatusAsync` calls it
after a status answer is applied, read and found. That covers the scheduled reads, *Refresh status* and the card's read
on open. All three run inside an HTTP request: the scheduled task is started by nop's task thread posting to the site,
and the other two are admin requests.

**Not from a send.** `SendOrderAsync` runs in the plugin's background queue (`OdooSyncBackgroundService`), which has no
`HttpContext`. nop's e-mail tokens build links from the request, and PayPal Commerce's shipment consumer reads
`HttpContext.Items`, so a shipment made there would go wrong. When the answer to a send already holds a `done`
delivery (an order Odoo had), the send sets `NextStatusReadOnUtc` to now instead, and the next scheduled read records
it (within 5 minutes).

The call comes after the send row is saved. A failure to record never changes the send row. It is logged (below), and
the next read tries again.

**Which deliveries.** `OdooOrderShipmentRules.SelectDeliveries(status)`, a pure rule:
- every delivery in state `done`, with a reference, of a branch order not `cancel`;
- not already in `Odoo_OrderShipment` for the order;
- ordered by `date_done`, then reference, so a backorder comes after the delivery it is the rest of.

The brief says `deliveries` is "one per shipment to the branch", which reads as outgoing transfers only. That a return
transfer in Odoo never appears there is not confirmed (Q6). Until it is, the cap below keeps the damage small: a return
can only add units still unshipped in nop.

**Which nop order.** Nothing is shipped on an order that is deleted or cancelled in nop. For a cancelled order, each
`done` delivery gets an `Odoo_OrderShipment` row with no shipment and the note "The order is cancelled in nop; Odoo
delivered it anyway." The warning is logged once, when the row is written, not on every read. That order has to be
cancelled in Odoo by hand (P22).

**What goes in the shipment.** `OdooOrderShipmentRules.PlanShipment(delivery, orderItems, alreadyInShipments)`, a pure
rule, works from the delivery's `items`. It does not read `boxes`: `items` is everything in the delivery, boxed or not.

| Item | Treatment |
|---|---|
| `line_id` is not a number, or not an item of this order | left out, with a warning naming the delivery and the line |
| the product is not shipped in nop (`IsShipEnabled` false) | left out, with a warning. nop ships only shippable items, as on its own *Add shipment* page |
| the quantity is not a whole number above 0 | left out, with a warning |
| the same line appears twice in `items` | the quantities are added up |
| the quantity is more than nop can still add (`IOrderService.GetTotalNumberOfItemsCanBeAddedToShipmentAsync`: ordered less what is in every shipment) | cut to what nop can still add. This is D1's "not twice": a unit an admin already shipped by hand is not shipped again |

**When nothing is left** (every unit is already in a nop shipment, or nothing could be used), no nop shipment is made.
A row is still written to `Odoo_OrderShipment`, with `ShipmentId` null and a note giving the reason, so the delivery is
not looked at again on every read.

**The shipment**, made the way nop's *Add shipment* makes one (`OrderController.AddShipment` POST), in one transaction
per delivery:

1. Insert the `Odoo_OrderShipment` row: the order, the delivery's reference, the sales order, `CreatedOnUtc`.
   - Its unique index on (`NopOrderId`, `DeliveryReference`) is the guard against recording a delivery twice.
   - When the scheduled read and an admin's read record the same delivery at once, the second insert waits for the
     first and then fails on the index. Its transaction rolls back, and it logs that the delivery was already recorded.
   - **The plan (`PlanShipment`) is made here, after the insert**, so a recorder that waited on the index plans from
     the committed shipments, not from what it read before. With nothing left, the row gets its note and the
     transaction commits with no shipment.
2. Insert the `Shipment`:
   - `OrderId`.
   - `TrackingNumber`: the delivery's con note numbers, comma separated, distinct, in Odoo's order. With no con note,
     Odoo's `tracking`; with neither, null.
   - `TotalWeight`: worked out as nop does (`OrderItem.ItemWeight × quantity`, null when no item has a weight). Odoo's
     `weight` is in kg, and nop's weight unit is a setting, so it is not copied.
   - `AdminComment`: "Recorded from Odoo delivery {reference} ({sale order}).", so an admin can see where it came from.
   - `CreatedOnUtc` now.
3. Insert one `ShipmentItem` per planned line: `OrderItemId`, the quantity, and `WarehouseId` = the product's
   `WarehouseId`. That is what nop's page uses for a product without multiple warehouses. Odoo has its own warehouses,
   and nop's *Multiple warehouses* is not used with synced products.
4. Add the order note "Shipment# {id} recorded from Odoo delivery {reference}." (not shown to the customer). Publish
   `ShipmentCreatedEvent`, and `ShipmentTrackingNumberSetEvent` when there is a tracking number, as nop's page does.
5. `IOrderProcessingService.ShipAsync(shipment, notifyCustomer: true)`. For an order collected in store (kind P),
   `ReadyForPickupAsync(shipment, true)` instead, since `ShipAsync` refuses a pickup order. Then
   `DeliverAsync(shipment, true)`.
   - `ShipAsync` and `DeliverAsync` set nop's shipping status (*Partially shipped*, *Shipped* or *Delivered*) and run
     nop's order status check. `ReadyForPickupAsync` sets neither, so a pickup order moves only at `DeliverAsync`.
   - They add nop's own notes, queue the "Shipped" (or "Ready for pickup") and "Delivered" e-mails (D3), and publish
     nop's events.
6. Set the shipment's `ShippedDateUtc` (or `ReadyForPickupDateUtc`) and `DeliveryDateUtc` to the delivery's `date_done`
   (now, when it has none), and save the shipment. nop's two calls stamp "now" and refuse a date set before them, so
   the dates are set afterwards.
7. Set the row's `ShipmentId`, and commit.

The transaction is read committed and flows across awaits, as CW.Core's `PackNameTransaction` does. It lives in a small
helper, `OdooTransaction.Begin`, with a 60-second timeout, which stays under nop's 100-second task limit. A failure
anywhere rolls back the shipment, its items, the notes, the queued e-mails and the row, so the next read tries the
delivery again whole. Work inside it runs one call at a time.

**After a failure, that order's remaining deliveries wait for the next read.** nop caches the order for the request
(`GetOrderByIdAsync`, short-term cache), and `ShipAsync` changes that instance. After a rollback the instance keeps the
changed status, so a further delivery of the same order in the same request would work from values that were never
saved. Stopping also keeps the backorder after the delivery it follows. Other orders in the run go on.

**Logging.** `RecordDeliveriesAsync` does not log inside the transaction: a log row written there would roll back with
it. It returns an `OdooShipmentRecordResult` (shipments made, rows with no shipment, and the warnings and the error, as
text). `ReadStatusAsync` logs them after the scope is disposed:
- with the run's log event for a scheduled read;
- for an admin read (*Refresh status*, the card's read on open), which has no event today (`logEventId: null`), it
  creates one, "Order status (admin)", **only when there is something to log**.

The text logged and the note written are cut to the column's 400 characters.

**What stays out of scope.**
- An admin's later edit or deletion of a recorded shipment stays theirs. The row remains, so the delivery is never
  recorded again.
- A delivery Odoo cancels after `done` (a return in Odoo is a new incoming transfer, not a change to the delivery) is
  not undone in nop.

**What follows in nop.** These are nop's rules, unchanged, and each happens exactly as when an admin adds the shipment
with both boxes ticked:
- The order's shipping status becomes *Delivered* once every shippable unit is in a delivered shipment.
- The order becomes *Complete* only when it is also *Paid* (`OrderSettings.CompleteOrderWhenDelivered` is on on the
  dev site). A paid order that completes:
  - queues "Order completed" to the customer (an active template) and its store-owner copy;
  - awards reward points if they are on;
  - saves the invoice PDF to disk when the *attach PDF* settings are on. A rollback does not remove that file, but a
    retry writes the same file again.
- An on-account order (*Pending* payment) moves to *Processing* and stays there (Q4). nop queues "Order processing"
  when it moves; that template is inactive by default.
- `ShipmentTrackingNumberSetEvent` makes PayPal Commerce send the tracking number to PayPal when that plugin is
  connected with shipment tracking on. That call is made inside the transaction. Neither site uses it for these orders.
- nop's `EventPublisher` swallows a consumer's exception, so a consumer that half-fails does not roll the shipment
  back. The same is true on nop's own page.

### 3.4 The admin order page: an Odoo card

A view component, `OdooOrderStatusAdminViewComponent`, in `AdminWidgetZones.OrderDetailsBlock`. That is the last zone of
CW.Core's copy of nop's order page, where CW.Core's packname card also draws. It renders nothing:
- for a vendor;
- for a user without nop's *Orders › View* (`StandardPermission.Orders.ORDERS_VIEW`);
- for an order with no send row that is cancelled or deleted.

What it shows, all from the stored `StatusJson` (no Odoo call while the page renders):

- **Header:** where the order stands (`OdooOrderSyncSummary`: Not sent, Held, Failed, Refused, Sent, In progress,
  Shipped, Invoiced, Cancelled in Odoo, To cancel in Odoo), the message of a held, failed or refused order, and when the
  status was last read.
  - **Refresh status** for an order Odoo took. It posts the existing `RefreshOrderStatus`, then reloads the card.
  - **Send** / **Send again** for one that can go. It posts the existing `SendOrder` (queued), then says so.
  - Both buttons show only for a user with *Send orders to Odoo* (`OdooPermissionConfigManager.SEND_ORDERS`), the
    permission those actions already require.
- **Per branch order** (one per entry of `branches`):
  - The sales order, the branch, the destination key and kind, Odoo's order state, and the delivery status.
  - "Address to check: {reason}" in red when `address_to_check` is not false.
  - A table of its lines: product, packname, PO number, ordered, shipped, to come.
- **Per delivery:**
  - The reference, the state in words, "backorder of {reference}", and the scheduled date and the date done.
  - The address on one line, and the carrier.
  - Con notes as links (§3.7), or `tracking` when it has none.
  - Its boxes: name, type, number, weight, con note; inside each, the satchels with their packname, department and
    items, and the loose items.
  - **The nop shipment it was recorded as**, or the note of a delivery recorded with nothing left. It links to nop's
    shipment page (`Order/ShipmentDetails/{id}`) only for a user with *Orders › Shipments view*
    (`StandardPermission.Orders.SHIPMENTS_VIEW`, which that page requires) and only while the shipment still exists.
    Otherwise it shows "Shipment #{id}", or "Shipment #{id} (deleted in nop)".
- **Invoices:** number, type (invoice or credit note), state, payment state, amount with Odoo's currency code, date,
  and the branch orders it covers.

**Read on open (the brief's "when an admin opens the order").** When the card is drawn for an order whose status is
stale, its script posts a new action, `OdooAdmin/OrderStatusCard`, after the page loads, and swaps in the card it
returns.
- Stale (`OdooOrderPayloadRules.IsStatusStale`) means: *Sent*, not *Invoiced* or *Cancelled*, and last **tried** more
  than 15 minutes ago or never (`StatusTriedOnUtc`, §3.2). A read that failed or timed out counts as a try, so Odoo
  being down does not turn every page open into a call.
- The action needs *Orders › View* and refuses a vendor (it returns nothing), as CW.Core's `CWOrderController.OrderBadges`
  does. It reads the status again **only if the server finds it stale**, the connection is configured, and the order
  exists and is not cancelled. The read runs under nop's `ILocker` (`PerformActionWithLockAsync`, key
  `Odoo.OrderStatus.{orderId}`, 2 minutes). A request that finds the lock taken returns the card without reading, so
  requests arriving together make one call. A crafted request therefore cannot make nop call Odoo more than once per
  order per 15 minutes. Then it returns the card as `PartialView(path)`, since the plugin's `_ViewStart` would otherwise
  wrap it in the admin layout.
- The page itself never waits for Odoo.
- *Refresh status* forces a read through `RefreshOrderStatus` (*Send orders*), then reloads the card through the same
  action, which finds the status fresh and only draws it.

The script is `Content/Admin/Odoo/odoo-order-status.js`, an IIFE (§9.15). Its URLs and texts come from a config div
(§9.14). Every post sends nop's antiforgery token (`addAntiForgeryToken`), since the controller has
`[AutoValidateAntiforgeryToken]`.

The view component draws a stable outer `<div id="odoo-order-status">` holding the config div and the card. The action
returns only the inner card, which the script puts in `#odoo-order-status-body`. The handlers are bound on the outer div,
delegated, with `.off('.odooStatus')` first: the outer div outlives every refill (§9.12). The admin card's styles are in
`Content/Admin/Odoo/odoo-order-status.css`, registered by the view with `AddCssFileParts` (§9.8).

### 3.5 The customer's order page: an Odoo card

A view component, `OdooOrderStatusViewComponent`, in `PublicWidgetZones.OrderDetailsPageBeforeproducts`. In CW.Core's
fork of the page, that zone sits after the shipments and the notes and before the products. It renders nothing:
- in print mode;
- for an order Odoo has not taken (any state but *Sent*);
- for a status not found or not read.

nop's own `OrderController.Details` already checks the order is the customer's before the page draws.

What it shows, each text from a locale resource (`Integration.Odoo.Order.*`):

- **Per branch order:** the sales order number, the delivery status in words ("Not shipped yet", "Partly shipped",
  "Shipped"), and the lines (product, packname, PO number, ordered, shipped, to come).
- **Per delivery not cancelled:** the state in words ("Shipped on {date}", "Ready to ship", "Being prepared"), the
  address, the carrier, the con notes as tracking links, and the boxes with the packnames of their satchels and their
  items.
- **Invoices** (Odoo sends posted ones only): number, "Invoice" or "Credit note", amount with currency, payment state
  in words ("Not paid", "Partly paid", "Paid", "In payment", "Reversed"), date.

It shows no send state, no message, no Odoo order state, no kind and no "address to check": those are for the
warehouse and the admins. The page never calls Odoo (Q1). The status is as fresh as the last scheduled read (every 30
minutes until shipped).

### 3.6 The admin order lists: an Odoo badge

A view component, `OdooOrderListBadgesViewComponent`, in `AdminWidgetZones.OrderListButtons` (*Sales › Orders*) and
`AdminWidgetZones.CustomerDetailsButtons` (a customer's *Orders* tab). These are CW.Core's E / R badge zones, and the
badge is built the same way, because nop's grids offer no seam for a column (`OrderListBadgesViewComponent`):
- a config div;
- a script, `Content/Admin/Odoo/odoo-order-badges.js`, that after each draw of `#orders-grid` / `#order-grid` posts the
  page's order ids to a new action, `OdooAdmin/OrderBadges` (*Orders › View*, at most 500 ids, the antiforgery token
  sent);
- the action answers `[{ OrderId, Text, Colour, Title }]`, and an empty list to a vendor, as CW.Core's does. The view
  component draws nothing for a vendor.

The script appends "Odoo: {status}" to the **order status** cell (`mData` `OrderStatus`). It removes only its own
`.odoo-order-badge` elements, so CW.Core's badges in the order number cell are untouched. The text and the title are set
with jQuery's `.text()` and `.attr('title', …)`, never as HTML: the title can hold a message Odoo wrote.

| Status (`OdooOrderSyncSummary`) | Badge | Title |
|---|---|---|
| Not sent | none (a site with history would badge every old order) | — |
| Held, Failed, Refused | yellow (Held) or red | the message |
| Sent, In progress | blue | the sales orders |
| Shipped, Invoiced | green | the sales orders |
| Cancelled in Odoo | grey | the sales orders |
| To cancel in Odoo | red | "Cancelled in nop: cancel it in Odoo by hand." |

**"In progress".** The brief's list column reads Sent / Error / In progress / Shipped / Invoiced.
`OdooOrderSyncSummary.For` gains `InProgress` = "In progress" for a *Sent* order whose progress is `InProgress`. `Sent`
stays for a sent order whose status was never read. The Orders page shows the same words.

### 3.7 Courier tracking links (D4)

A setting, `OdooSettings.CourierTrackingUrls`: one courier per line, written `Courier name | https://…{0}…`.
- It is edited as a text area in the *Orders to Odoo* card on Configure.
- The save checks every non-empty line: a name, a `|`, and an address starting with `https://` or `http://` that holds
  `{0}`. Otherwise the save is refused, naming the line. The address must never be `javascript:` or anything else a link
  could run.

`OdooTrackingLinks.For(carrier, number, odooUrl, table)`, a pure rule:
1. Odoo's `url` when it starts with `https://` or `http://` (case ignored). The same rule applies to a box's
   `con_note_url`.
2. Otherwise, the address of the courier whose name equals `carrier` (case and surrounding spaces ignored), with `{0}`
   replaced by the URL-escaped number (`Uri.EscapeDataString`). The replacement is `string.Replace("{0}", …)`, never
   `string.Format`: a stray `{` in an address an admin typed must not throw while a page renders.
3. Otherwise null, and the number is shown with no link.

Links open in a new tab with `rel="noopener noreferrer"`. Every Odoo text on both cards goes through Razor's encoding
(`@value`); none is written with `Html.Raw`.

### 3.8 The widget plugin

`OdooIntegrationPlugin` becomes an `IWidgetPlugin` (`HideInWidgetList` true), drawing in four zones:
`AdminWidgetZones.OrderDetailsBlock`, `PublicWidgetZones.OrderDetailsPageBeforeproducts`,
`AdminWidgetZones.OrderListButtons` and `AdminWidgetZones.CustomerDetailsButtons`.
- Install and update add `Integration.Odoo` to `WidgetSettings.ActiveWidgetSystemNames`, as CW.Core does.
- Uninstall removes it.
- Without that, nop draws none of the cards.

### 3.9 Plugin update

`plugin.json` goes to `2026_12_04_DATA_2.2`. `UpdateAsync` already reinstalls the resources on a DATA version. The update
also:
- runs `OrderStatusMigration` (base class `Migration`, `MigrationProcessType.NoMatter`, as `OrderSendMigration` is), which:
  - adds `Odoo_OrderSend.OdooStoreId` and `StatusTriedOnUtc` if missing;
  - creates `Odoo_OrderShipment` with its unique index if missing;
  - re-arms the stopped reads (§3.2).
  - Its `Down` drops the table and the two columns, since uninstall runs the plugin's down migrations;
- activates the widget plugin (§3.8);
- saves `CourierTrackingUrls` empty if it has no row (a missing row reads as empty anyway).

## 4. Files

New files are marked **new**. Everything is in `Plugins/Nop.Plugin.Integration.Odoo/` unless named otherwise. Each file
in the "changes" rows was read for this spec.

| File | What changes |
|---|---|
| `Models/Responses/OdooOrderStatusResponse.cs` | The full answer (§3.1); the existing fields move to the lenient converters; the parsing helpers |
| `Models/Responses/OdooStatusJsonConverters.cs` **new** | `OdooTextJsonConverter`, `OdooNumberJsonConverter`, `OdooListJsonConverterFactory` |
| `Domain/OdooOrderSend.cs` | `OdooStoreId`, `StatusTriedOnUtc` |
| `Domain/OdooOrderShipment.cs` **new** | `NopOrderId`, `DeliveryReference` (string 64), `SaleOrder` (string 64), `ShipmentId` (`int?`), `Note` (string 400), `CreatedOnUtc`: one row per Odoo delivery seen done |
| `Data/Mapping/OdooOrderSendBuilder.cs` | the `OdooStoreId` and `StatusTriedOnUtc` columns, nullable |
| `Data/Mapping/OdooOrderShipmentBuilder.cs` **new** | the table's columns |
| `Data/DataNameCompatibility.cs` | `OdooOrderShipment` → `Odoo_OrderShipment` |
| `Data/MigrationVersions.cs` | `OrderStatus = "2026/12/04 00:00:00"` |
| `Data/Migrations/OrderStatusMigration.cs` **new** | §3.9: the two columns, the table and its unique index (`IX_Odoo_OrderShipment_NopOrderId_DeliveryReference`), the re-arm; `Down` |
| `Services/OdooOrderPayload.cs` | `OdooOrderPayloadRules.IsStatusStale`, `StatusStaleAfter` (15 minutes), `UnmappedStoreRetry` (6 hours) |
| `Services/OdooOrderShipmentRules.cs` **new** | `SelectDeliveries`, `PlanShipment` (returns the lines and the warnings), `TrackingNumber` |
| `Services/OdooTrackingLinks.cs` **new** | `For`, and `ParseTable` / `ValidateTable` for the setting |
| `Services/IOdooShipmentService.cs`, `Services/OdooShipmentService.cs`, `Services/OdooShipmentRecordResult.cs` **new** | `RecordDeliveriesAsync(Order order, OdooOrderStatusResponse status)`: §3.3. Returns an `OdooShipmentRecordResult` (counts, warnings, error); logs nothing itself |
| `Services/OdooTransaction.cs` **new** | the read-committed scope, 60-second timeout (§3.3) |
| `Services/OrderSyncService.cs` | `SendOrderAsync`: sets `OdooStoreId`; when the answer holds a `done` delivery, `NextStatusReadOnUtc = now` (no recording, §3.3). `ReadStatusAsync`: stamps `StatusTriedOnUtc` before the call, the store rules of §3.2, then records deliveries and logs the result after the scope (creating "Order status (admin)" for an admin read with something to log). `ApplyStatus` / `TryApplyStatusAsync` return the parsed answer, so it is parsed once. New dependencies: `IOdooShipmentService`, `ILocker` |
| `Services/IOrderSyncService.cs` | `GetStatusCardAsync(int orderId, bool readIfStale)`: the send row, after a read when it is stale, the connection is configured, the order exists and is not cancelled, and the lock was free (§3.4) |
| `Services/OdooOrderSyncSummary.cs` | `InProgress` (§3.6) |
| `Domain/OdooSettings.cs` | `CourierTrackingUrls` |
| `Models/ConfigurationModel.cs`, `Views/OdooAdmin/Configure.cshtml` | the text area, its resource and hint |
| `Models/Orders/OdooOrderStatusModel.cs` **new** | the card's model: header, branch orders, lines, deliveries (with the recorded shipment), boxes, satchels, invoices, already in words and local times. One model for both cards, with an `IsAdmin` flag the views read |
| `Factories/IOdooOrderStatusModelFactory.cs`, `Factories/OdooOrderStatusModelFactory.cs` **new** | `PrepareAdminModelAsync(Order order)`, `PreparePublicModelAsync(Order order)`: parse `StatusJson`, turn states into words, convert dates to the user's time, add tracking links and the recorded shipments |
| `Components/OdooOrderStatusAdminViewComponent.cs`, `Components/OdooOrderStatusViewComponent.cs`, `Components/OdooOrderListBadgesViewComponent.cs` **new** | §3.4–§3.6 |
| `Views/Order/_OdooOrderStatus.Admin.cshtml`, `Views/Order/_OdooOrderStatus.Public.cshtml`, `Views/Order/OdooOrderListBadges.cshtml` **new** | the cards and the badge config div. Each registers its own script and style (§9.8) |
| `Content/Admin/Odoo/odoo-order-status.js`, `Content/Admin/Odoo/odoo-order-badges.js`, `Content/Admin/Odoo/odoo-order-status.css`, `Content/Odoo/odoo-order-status.css` **new** | §3.4, §3.6; the admin card's styles; the customer card's styles |
| `Controllers/OdooAdminController.cs` | `OrderStatusCard(int orderId)` (returns `PartialView(path)`) and `OrderBadges(int[] orderIds)`, both `[HttpPost]` and `[CheckPermission(StandardPermission.Orders.ORDERS_VIEW)]`, both answering nothing to a vendor. Configure saves and validates `CourierTrackingUrls`. New dependencies: `IWorkContext`, `IOrderService`, `IOdooOrderStatusModelFactory` |
| `OdooIntegrationPlugin.cs` | `IWidgetPlugin`; activation on install and update; removal on uninstall (§3.8) |
| `Infrastructure/NopStartup.cs` | `IOdooShipmentService`, `IOdooOrderStatusModelFactory` |
| `Infrastructure/OdooLocaleResources.cs` | the customer card's texts, the admin card's labels, the setting's label and hint |
| `Nop.Plugin.Integration.Odoo.csproj` | the new `.cshtml`, `.js` and `.css` files (each needs its own entry, §9.8) |
| `plugin.json` | `2026_12_04_DATA_2.2` |

**Not changed:** CW.Core, nop, the payload and the send rules, the Orders page apart from the "In progress" word.

## 5. Unit tests (Claude's, `Tests/CW.Tests/Integration.Odoo/`)

| Test class | What it pins |
|---|---|
| `OdooStatusParseTests` **new** | The four fixture answers (copied into the test as strings) parse: line ids as ints, the satchel and its con note, the backorder link, the invoice and its branch orders, `false` addresses as empty, a `waiting` delivery with no items, `found: false`. An answer with `null`, a number where text is expected, or `false` where a list is expected parses, with those fields empty |
| `OdooStatusJsonConverterTests` **new** | each converter on string, number, `false`, `null`, `true`, object and array; a `List<string>` holding `false` or a number; a list of objects holding a non-object |
| `OdooOrderShipmentRulesTests` **new** | `SelectDeliveries`: only `done`, not a cancelled branch order, not one already recorded, oldest first with the backorder after its first. `PlanShipment`: an unknown line, a line of another order, a product not shipped, a fractional quantity, a duplicated line added up, a quantity cut to what nop can still add, everything already shipped gives no lines. `TrackingNumber`: con notes distinct in order, else `tracking`, else null |
| `OdooTrackingLinksTests` **new** | Odoo's http(s) url wins; a `javascript:` url from Odoo is ignored; a courier match ignoring case and spaces; the number URL-escaped; an address holding a stray `{` builds without throwing; no match gives no link. `ValidateTable` refuses a line with no `|`, no `{0}`, or an address that is not http(s) |
| `OdooShipmentServiceTests` **new** | Against mocked nop services: a done delivery makes one shipment with its items and tracking number, ships and delivers it with notify on, and sets both dates to `date_done`; a second call records nothing; a delivery whose units are all shipped by hand writes a row with no shipment; a pickup order goes through `ReadyForPickupAsync`; a deleted order records nothing; a cancelled order writes a row with no shipment and one warning; a failure on the first delivery of an order leaves its later deliveries alone and goes on with the next order; the result carries the warnings and nothing is logged by the service. The transaction itself is checked on the dev site (T4–T6) |
| `OrderSyncServiceTests` | `ReadStatusAsync` stamps `StatusTriedOnUtc` before the call, also when the call fails; reads with the row's `OdooStoreId` over the mapping; with neither, it reads again in 6 hours, never stops, and warns only the first time; a found answer read through the mapping saves the store; `found: false` still refuses; the shipment service is called after a found read and not after a failed one; an admin read with warnings creates one log event, and one with nothing to log creates none. `SendOrderAsync` sets `OdooStoreId`, never calls the shipment service, and sets `NextStatusReadOnUtc` to now when the answer holds a `done` delivery. `GetStatusCardAsync` does not read a fresh status, an unconfigured connection, a cancelled order, or when the lock is taken. **Changed:** `An_answer_that_cannot_be_read_still_counts_as_sent` uses `"sale_order":12` and `"invoices":false`, which the lenient model now reads; it moves to an answer that is not JSON |
| `OdooOrderPayloadRulesTests` | `IsStatusStale` on `StatusTriedOnUtc`: sent and old, sent and fresh, never tried, invoiced, cancelled, not sent |
| `OdooOrderSyncSummaryTests` | "In progress" for progress `InProgress` (**changed:** the case that expects "Sent" for `InProgress` now expects "In progress"); "Sent" for `None` |

## 6. Checks before the dev-site run

1. `dotnet build NopCommerce.sln` (Razor views compile at runtime, so T1 opens every page this spec touches).
2. The registrations: every new service resolves. Check the constructor graph of `OrderSyncService` →
   `OdooShipmentService` → nop services for a cycle. `OdooShipmentService` must not take `IOrderSyncService`.
3. `dotnet test Tests/CW.Tests -p:SolutionDir=<repository root>`: all pass, with the Odoo filter
   `FullyQualifiedName~CW.Tests.Integration.Odoo`.
4. An independent review of this spec (§9), then of the code once written.

## 7. Dev-site test plan

One run, with the dev site and the staging instance. Staging calls are reads only (`estore_order_status`); no order is
sent.

**Keeping the run in order.** Two things would otherwise read and record before the steps that check them:
- the scheduled task *Odoo: send orders and read their status*, which runs every 5 minutes and, once the update
  re-arms the reads, reads every *Sent* row;
- the admin card's read on open.

So the task is disabled before the restart (T0), and T1 marks every row as just tried, so opening a page reads
nothing until a step asks for it.

**Side effects:**
- nop shipments on 5054 and 5055, plus one added by hand on 5055;
- in T7, shipments on any other *Sent* order with a `done` delivery in Odoo (T0 lists them);
- order notes and queued e-mails (Shipped, Delivered) to those orders' customers;
- the shipping and order status of those orders change (Pending → Processing; none becomes *Complete*, since none is
  paid);
- `OdooStoreId` and `StatusTriedOnUtc` set on the send rows;
- the courier table set and then emptied;
- *Return requests for completed orders only* switched off and back on.

Nothing is deleted.

| # | Step | Expected |
|---|---|---|
| T0 | **Before the restart.** Disable the task *Odoo: send orders and read their status* (*System › Schedule tasks*). SQL: list `NopOrderId, StateId, NextStatusReadOnUtc` of `Odoo_OrderSend`, and `Odoo_StoreMapping`. Claude reads the status of every *Sent* order from staging (read only) and lists those with a `done` delivery | The rows 5046 and 5049–5057 are *Sent* (40); nop store 1 has no mapping (if not, T1's SQL and T11 change, and Claude says how). The list of orders with `done` deliveries goes in the run's tracker |
| T1 | Build, restart; the plugin update runs. SQL: `UPDATE Odoo_OrderSend SET OdooStoreId = 2, StatusTriedOnUtc = GETUTCDATE() WHERE NopOrderId IN (5046, 5049, 5050, 5051, 5052, 5053, 5054, 5055, 5056, 5057)` | Plugin version `2026_12_04_DATA_2.2`. `Odoo_OrderShipment` exists with its unique index. `widgetsettings.activewidgetsystemnames` contains `Integration.Odoo`. Every *Sent* row has a `NextStatusReadOnUtc` (re-armed); nothing has read them (task disabled) |
| T2 | On nop's *Add shipment* page for 5055, add a shipment by hand of item 5101 (the M jacket, S00146), quantity 1, neither box ticked | Shipment saved, not shipped |
| T3 | Open the admin pages of 5054, 5055, 5056 and 5046 | Every page draws with no error. Each card shows the stored status (read on 2 December) and does not read again (just tried). 5056: "Address to check: no country" |
| T4 | Admin card of 5054 › *Refresh status* | One new shipment: item 5100 × 1, tracking `TESTBOX148`, shipped and delivered at 4 Dec 21:29:18 UTC (shown in local time), admin comment naming `WH/OUT/00148`. Order: shipping *Delivered*, status *Processing* (on account, not paid). Two queued e-mails (Shipped, Delivered). Notes. Card: WH/OUT/00148 linked to the shipment, satchel SAT000001 with *Odoo Test C* and the jacket, con note `TESTBOX148` without a link. CW.Core: the packname's shipping status on the admin destinations table is *Delivered*, and the shipment's address (`vw_CORE_PN_ShipmentAddress`) is the packname's destination |
| T5 | Admin card of 5055 › *Refresh status* | `WH/OUT/00150` → shipment of 5102 × 1, `TESTCN150A`. `WH/OUT/00153` → shipment of 5103 × 1, `TESTCN150B`, recorded after 00150. `WH/OUT/00149` → a row with no shipment, note "already in nop shipments" (T2's covers it). Shipping *Partially shipped* until T2's shipment is shipped and delivered by hand, then *Delivered*. Invoice INV/2026/00001, 309.46 USD, Not paid, covering S00146 and S00147. `Odoo_OrderShipment` holds 4 rows |
| T6 | *Refresh status* on 5054 and 5055 again | Nothing new: no shipment, note or e-mail; still 4 rows |
| T7 | Enable the task; *Run now* | Every re-armed row is read. The orders T0 listed with `done` deliveries get their shipments (or rows with no shipment where hand shipments cover them, e.g. 5057's). 5054 and 5055: nothing new. Each row's `NextStatusReadOnUtc` follows `NextStatusRead` again |
| T8 | Configure: courier table `Standard delivery \| https://example.com/track/{0}`; save. Then try `Bad \| javascript:alert(1){0}` | First saves; con notes on both cards become links to `https://example.com/track/TESTCN150A` etc. Second is refused, naming the line |
| T9 | Customer page of 5055, impersonating Steve (T8's setting change is already made; one `/logout` at the end, then wait for the home page, lesson P3) | Two branch orders, lines with shipped / to come, the three deliveries (00149 shipped too, since the customer card shows Odoo's deliveries), links, the invoice. No send state, kind, message or "address to check". 5054's page: one delivery with its satchel |
| T10 | *Sales › Orders*, then Steve's customer page, *Orders* tab | "Odoo: Invoiced" (5055), "Odoo: Shipped" (5054), "Odoo: In progress" (5056), "Odoo: Held" (5047, title = reason). CW.Core's E / R badges still show |
| T11 | SQL: `UPDATE Odoo_OrderSend SET OdooStoreId = NULL, NextStatusReadOnUtc = GETUTCDATE() WHERE NopOrderId = 5046`; *Run now* twice | One warning "store not linked… read again"; the second run adds no warning; `NextStatusReadOnUtc` ≈ now + 6 h, never null. Then set `OdooStoreId` back to 2 |
| T12 | SQL: `UPDATE Odoo_OrderSend SET StatusTriedOnUtc = DATEADD(hour, -1, GETUTCDATE()) WHERE NopOrderId = 5056`; open its admin page; then open it again | The card reloads once by itself; `StatusTriedOnUtc` and `StatusReadOnUtc` are now. The second open reads nothing |
| T13 | Returns. Steve's return page for 5055 with the settings as they are; then switch off *Return requests for completed orders only* (*Configuration › Settings › Order settings*) and open it again; switch it back on | First: no return offered (the order is not *Complete*, Q4). Second: the two jackets of the recorded shipments (5102, 5103), and 5101 only if T2's shipment holds it, are offered |
| T14 | **Eduardo's step** (it needs a second sign-in): a test role with *Orders › View* but neither *Send orders to Odoo* nor *Shipments view*, on a test admin account; open 5055's admin page and *Sales › Orders* with it. Remove the role afterwards | Card without its buttons, shipments shown as "Shipment #{id}" with no link; a direct post to `RefreshOrderStatus` is refused. Badges show |

**Not covered on the dev site**, and why:
- Two reads recording the same delivery at the same moment (the unique-index path) cannot be timed by hand. The unit
  tests pin what the service does with the index error; the index itself is checked in T1.
- A failure in the middle of the transaction cannot be caused without changing code or the database. The unit test
  pins that the order's later deliveries are left for the next read.
- A pickup order (kind P) is only unit-tested, since none of the orders sent so far is one. It can be added to the
  run if Eduardo places and sends one and validates its delivery in Odoo.

**Undo:** empty the courier table. Check *Return requests for completed orders only* is back on. Remove the test role.
The shipments and notes stay as test data, like NOP-5057's. If any JavaScript changes after this run, empty
`Presentation/Nop.Web/wwwroot/bundles` before testing again (§9.11).

## 8. Questions for Eduardo (each with a recommendation)

| # | Question | Recommendation |
|---|---|---|
| Q1 | Should the customer's page read Odoo on open, as the brief suggests? | **No.** The storefront would wait on Odoo (up to 30 s on a timeout), and an action anyone can trigger that makes nop call Odoo is a load and abuse risk. The scheduled read keeps an order not yet shipped at most 30 minutes old. Admins get the read on open (§3.4) |
| Q2 | Both nop e-mails arrive together, since shipped and delivered are one Odoo event (D3). Keep both? | **Keep both for now**, as approved. A one-line change (`notifyCustomer: false` on the delivery) leaves only "Shipped" if the manager finds two e-mails noisy |
| Q3 | No badge for an order never sent? | **None**: on a site with history every old order would carry one. *Odoo › Orders* lists the unsent |
| Q4 | On-account orders never become *Complete*, so nop's *Return requests for completed orders only* (on here) still blocks their returns after the shipments are recorded | **Not in P21; to the manager.** Either that setting is unticked (CW.Core's own rules already limit returns to shipped units), or someone marks the order paid when Odoo's invoice is paid. Recording Odoo's `payment_state: paid` as nop *Paid* would be a separate item (P26) |
| Q5 | The customer card shows Odoo's sales order numbers and PO numbers | **Yes**, the brief lists the Odoo order number, and the PO is the customer's own reference |
| Q6 | Can a return transfer in Odoo (goods coming back) appear in `deliveries`? The answer carries no transfer type, so nop could record it as a shipment | **Ask the Odoo side to confirm** that `deliveries` lists outgoing transfers only. If returns can appear, ask them to add `picking_type_code` (`outgoing` / `incoming`), and nop records only `outgoing`. Until confirmed, build as specified: the brief says "one per shipment to the branch", and the cap means a return could only add units nop has not shipped yet. I would add it to the manager's questions document with Q4 |
| Q7 | Besides the two shipment e-mails, a **paid** order that completes also gets "Order completed" (and reward points), exactly as when an admin adds the shipment (§3.3). Fine? | **Yes**, it is nop's own behaviour for the same event. On-account orders, the usual case, never complete, so they get only the two |

## 9. Independent review

Done on 2026-12-04 by a sub-agent that had not seen the spec written, against the plugin code, nop's shipment flow,
CW.Core and the fixtures. It could not open the dev database, so its data claims were checked against what was read on
4 December (§1). Every finding was taken except where the table says otherwise.

| # | Finding | Done |
|---|---|---|
| 1 | Blocker: in the test plan, T1's page opens (stale, so read on open) and the 5-minute task would record the shipments before T2–T4 | §7 rebuilt: task disabled in T0, every row marked just tried in T1, pages opened after the hand shipment |
| 2 | The read-on-open guard fails when Odoo is down (only a successful read stamps a time) and when requests arrive together | `StatusTriedOnUtc` stamped before every call; `ILocker` per order; no read when unconfigured, deleted or cancelled (§3.2, §3.4) |
| 3 | Admin reads pass no log event, so the recorder's warnings would go nowhere | The recorder returns its result; `ReadStatusAsync` logs after the scope, creating "Order status (admin)" when there is something to log (§3.3) |
| 4 | The two new actions would serve a vendor | Both answer nothing to a vendor, as CW.Core's `OrderBadges` does (§3.4, §3.6) |
| 5 | After a rollback, nop's request-cached order keeps the changed status for the next delivery of the same order | The order's remaining deliveries wait for the next read; the plan is made after the row insert (§3.3) |
| 6 | A send runs in the background queue with no `HttpContext` (e-mail links, PayPal's consumer) | No recording from a send; it sets the next read to now (§3.3) |
| 7 | Other nop side effects: "Order processing" / "Order completed" e-mails, reward points, PDF on disk, PayPal tracking call, swallowed consumer exceptions | Listed in §3.3 "What follows" and §7; 60-second scope timeout; Q7 |
| 8 | The re-arm skipped done orders whose reads stopped | The re-arm takes every *Sent* row with no next read (§3.2) |
| 9 | An Odoo return transfer might appear in `deliveries` | Q6, to the Odoo side; the cap limits it meanwhile |
| 10 | T13's "mark paid" cannot be undone in nop and completes the order | T13 switches the completed-only setting off and on instead |
| 11 | T5's task reads every re-armed row; T0's SQL stamped every Sent row; the store-1 mapping was assumed | T0 lists the rows, the mapping and the orders with done deliveries; SQL names the ids; T7's side effects listed |
| 12 | `List<string>` elements still strict | Lenient elements (§3.1) |
| 13 | Two existing tests change meaning | Named in §5 |
| 14 | Zone count wrong | Four zones named (§3.8) |
| 15 | `string.Format` on an admin-typed address; `con_note_url` | `Replace`; same http(s) rule (§3.7) |
| 16 | Repeated warnings for a cancelled order and an unmapped store | A row with no shipment for a cancelled order; the store warning only when the message changes (§3.2, §3.3) |
| 17 | `Down`, base class, note length, `PartialView`, antiforgery token, stable outer div, shipment link permission, admin CSS | All in §3.4, §3.9, §4 |
| 18 | `ReadyForPickupAsync` sets no shipping status | Wording fixed (§3.3) |
| 19 | Missing test cases: concurrency, pickup, CW.Core destination status, T12's second sign-in, bundles | CW.Core checks in T4; T14 is Eduardo's; the rest under "Not covered", with the reason |

## 10. Documents, when the work closes

- `Odoo_Plugin_Reference.md`: a §9 for the status and shipments; §7 P21 closed, P26 added if Q4 asks for it.
- `Odoo_Integration_Guide.md` §1, §6.4.
- `Odoo_Open_Questions_For_Manager.md`: Q9 (option A changes nop's shipping status, D2), Q4 and Q6 here, and the
  currency on staging.
- `CLAUDE.md` §3.2 row, `Odoo_Next_Chat_Starter.md`.
- This spec moves to `CWPlans/Deprecated/`.
