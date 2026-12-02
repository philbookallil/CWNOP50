# Integration.Odoo: the order send through `estore_import_order` — spec

Started 2026-12-02. **Stage: exact changes for Parts A and B written (§11), built and unit-tested on a copy,
independently reviewed and corrected (§15); applied to the repository by Claude at Eduardo's request (2026-12-02),
with the tests of §12 (1,682 passed in the repository); the dev-site run (§14) passed T1–T14 the same day with two
findings, fixed by `Odoo_Order_Send_Fixes_Spec.md`; retired 2026-12-02 into the plugin reference
(`Odoo_Plugin_Reference.md` §8).** Design decided 2026-12-02 (§9).

The manager's brief of 26 November replaces the order send: one call per nop order to the addon's
`estore.store/estore_import_order`, sent automatically once the order may go, and Odoo's answer read back through
`estore.store/estore_order_status`. This spec is steps 2–4 of `Odoo_Integration_Guide.md` §8.1.

**Sources.** The brief (`nopcommerce-orders-prompt26Nov26.md`), the Odoo side's reply on destinations
(`nopcommerce-packname-addresses-reply.md`), our follow-up and our answers to their PP18c list
(`nopcommerce-packname-addresses-followup.md`, `-answers.md`; items 1–19 agreed), and the settled questions in
`Odoo_Open_Questions_For_Manager.md` (Q3, Q6–Q9, Q14, Q17). The Odoo side's current contract document
(`nopcommerce-orders-prompt.md` with PP18c, section 1b) has been asked for: every field name below is checked against
it before the exact changes are applied (§10).

---

## 1. What changes, in one table

| | Today | After |
|---|---|---|
| Odoo calls | `sale.order` create + confirm + cancel, `res.partner` create, per destination | one `estore_import_order` per nop order; `estore_order_status` to read it back |
| Split | the plugin, one Odoo order per CW.Core destination | Odoo, one sales order per (branch, destination) |
| Customer | the ordering customer's head-office company | `branch_id` per line: the line's packname's branch; a plain order's customer's branch, not walked up |
| Delivery address | a delivery contact the plugin finds or creates | `destinations[]`: kind, address, shipping charge; Odoo makes the contact |
| Shipping | a line on `DeliveryProductCode` | `destinations[].shipping.charge`, tax excluded; Odoo adds the line on its own freight-fee product |
| When | the buttons on *Odoo › Orders* | automatically (a scheduled task), and the buttons |
| What is kept | one `Odoo_OrderMapping` row per destination | one row per nop order: state, message, the last status answer |
| Cancel | `action_cancel` from the Orders page | not possible (the integration user cannot write `sale.order`; Q4 open): the Orders page lists what to cancel in Odoo by hand |

The integration user needs no write rights at all after this change (Q10).

## 2. Parts

- **Part A — the send.** Payload builder, the two API methods, the one-row-per-order table, holds, retries, the Orders
  page reworked, the old send removed.
- **Part B — when to send.** A scheduled task that sends the orders that may go and reads the status of the orders
  that are due; two settings that switch it on and say from when.
- **Part C — showing the status.** The customer's and admin's order pages, the admin order list column, the courier
  tracking table. Its own spec (§9 D1).

Parts A and B are one batch: one build, one test run.

## 3. The payload

```json
{"payload": {
  "store_id": 2, "order_number": "NOP-50031", "note": "…",
  "destinations": [
    {"key": "D4711", "kind": "A", "shipping": {"method": "Standard", "charge": 12.00}},
    {"key": "D4712", "kind": "C", "packnames": [{"ref": "PN-28", "name": "James Pan"}],
     "address": {"name": "James Pan", "company": "…", "street": "…", "street2": false, "city": "…", "zip": "…",
                 "state_code": "QLD", "country_code": "AU", "phone": "…", "email": "…"},
     "shipping": {"method": "Standard", "charge": 9.95}}],
  "lines": [
    {"line_id": 5089, "product_id": 812, "quantity": 1, "branch_id": 26, "destination": "D4711",
     "packname": "James Pan", "department": "Science", "print_name": "James", "po_number": "PO-1",
     "cost_centre": "SEN-02", "unit_price": 87.04}]}}
```

| Field | From |
|---|---|
| `store_id` | `Odoo_StoreMapping` for `Order.StoreId`. None: held |
| `order_number` | `Order.CustomOrderNumber` (the mask is set per site before the first real order, Q8) |
| `note` | §3.3 |
| `lines[].line_id` | `OrderItem.Id` |
| `lines[].product_id` | the variant: `ResolveVariantIdAsync` as today (combination link, else the product's single variant). None: held |
| `lines[].quantity` | `OrderItem.Quantity` |
| `lines[].branch_id` | a packname line: `PackNameOrderItem.BranchId` → `Branch.CardCode`. A plain order: the customer's branch (`IBranchService.GetBranchByCustomerIdAsync`) → `CardCode`, **not** walked up to the head office. No branch, or a card code that is not an Odoo id: held |
| `lines[].destination` | the key of the line's destination (§3.1) |
| `lines[].packname`, `department`, `cost_centre`, `po_number` | the `PackNameOrderItem` snapshot (`PackName`, `Department`, `CostCenter`, `POEntry`); left out when empty |
| `lines[].print_name` | the text of the line's mapping of `OdooSettings.PrintNameProductAttributeId` in `AttributesXml`; left out when empty or when no print name attribute is set |
| `lines[].unit_price` | `OrderItem.PriceExclTax ÷ Quantity`, to cents (Q3, Q17: the name extra is inside it) |

Empty optional fields are left out, never sent as `""` or `false` (PP18c refuses unknown fields; an empty value is not
an unknown field, but leaving it out is what the brief shows).

### 3.1 Destinations and their kind

**One destination per delivery address** (our answers §1): the packnames that share an address share a destination,
and their shipping charges add up. A packname order's destinations come from its `OrderShipping` rows, grouped by
(pickup, `ShippingAddressId`): placement copies each chosen address once per order, so packnames that chose the same
address share one copy (`OrderProcessingOverrideService`, the inserted-address maps). CW.Core's own destinations
(`GetOrderShippingDestinationsAsync`) also split by shipping method; the send does not use them.

**Key:** `D{ShippingAddressId}`, or `P` for a pickup. Stable on every resend (the brief's resend rule), and the status
answer's `destination` is matched back to it.

**Kind** of a packname destination, from the rows' `DeliveryAddressSource` and `SourceAddressId` (CW.Core, recorded at
placement, `PackName_Order_Shipments.md` §3.7):

| Source | Kind | Address sent | `packnames` |
|---|---|---|---|
| `Branch`, and `SourceAddressId` is the address the branch sync maintains (`Odoo.BranchAddressId` on the branch) | A | no | yes, without `ref` |
| `Branch`, any other address of the branch | B | yes | yes, without `ref` |
| `PackName` | C | yes | yes, each with `ref` |
| `PackNameCustomer` | D | yes | yes, each with `ref` |
| `None` (a row saved before the columns existed) | — | — | held: "where the address came from is not recorded" |
| pickup | — | — | held: kind P is for plain orders only (answers §4) |

The rows of one destination must agree on the kind (two packnames sharing a copied address chose the same source
address, so they do). If they do not, the order is held, naming the destination.

**Kind of a plain order** (no `OrderShipping` rows; one destination):

| Order | Kind |
|---|---|
| `PickupInStore` | P, no address, no shipping line |
| its shipping address equals, field by field, the address the customer's branch sync maintains | A |
| any other shipping address | E (held until Odoo confirms it takes kind E, §9 D4) |

**`ref`:** `PN-{PackNameId}`, stable for the packname (as the reply's example).

**Address** (B–E): `name` = first and last name (answers item 4), `company`, `street` = Address1, `street2` =
Address2 or left out, `city`, `zip`, `state_code` = the state's abbreviation, `country_code` = the two-letter ISO code,
`phone`, `email`; exactly as the order's copy holds them (reply: "send the address exactly as the order's copy holds
it"). No country: held.

**Shipping:** `method` = the method name as text; `charge` = the destination's `OrderShipping.ShippingExclTax` summed
(a plain order: `Order.OrderShippingExclTax`), to cents, sent even at 0 (answers item 3). Left out for P.

### 3.2 Exchange fees

An exchange replacement order with fees (`IExchangeService.GetExchangeFeesAmountsAsync`) sends each fee as one line on
the exchange-fee product (`OdooSettings.ExchangeFeeProductCode`, decided 2026-12-01): `product_id` = that product,
`quantity` 1, `unit_price` = the fee, `branch_id` and `destination` of the order's first line, no packname and **no
`line_id`** (the brief makes `line_id` required: a fee has no nop order item, so this is one of the points to confirm
with Odoo, §10). The product is looked up once per run; not found: the order is held. Odoo has been asked to create it
and confirm the import takes the line (second batch).

### 3.3 The note

One text, lines joined by new lines: "nop order {n}, placed {date} UTC"; "Placed by {name}, {email}" (Q14); "Exchange
replacement for order {original}" (Q6); subsidy for goods, for shipping, store credit (from the settlement row); each
destination's shipping charge ("Shipping charged in nop for D101: 10.00 excl. tax (Standard)."); the subtotal discount
(excl. tax) and the order discount; "Paid in nop ({method})" or "On account". Nothing in the note is invoiced (Q5):
those amounts get their own fields once the accountant answers. The shipping lines are there because an Odoo without
the destinations contract ignores `destinations`, and with it the charge (Odoo's reply: "Until it is installed, Odoo
ignores the new fields"); the note is then the only place the charge shows.

## 4. The answer, the states and the table

**`estore_import_order`** answers with the status (the brief §1) or an error. **`estore_order_status`** answers with
the status, `found: false` for an unknown number, and (with PP18c) `contract_version` in every answer.

New table **`Odoo_OrderSend`**, one row per nop order (unique `NopOrderId`):

| Column | Meaning |
|---|---|
| `NopOrderId`, `StoreId` | the order |
| `StateId` | `Held` 10, `Failed` 20 (retry), `Refused` 30 (no retry), `Sent` 40 |
| `Message` | why held, failed or refused; Odoo's message as given |
| `Attempts`, `LastAttemptOnUtc` | the sends tried |
| `NextAttemptOnUtc` | when a `Failed` or `Held` order is tried again by the scheduled task |
| `SentOnUtc` | the first accepted send |
| `StatusJson` | the last status answer, as Odoo sent it |
| `StatusReadOnUtc`, `NextStatusReadOnUtc` | the read schedule (§5); indexed |
| `ProgressId` | what the status says, for the list: `None` 0, `InProgress` 10, `Shipped` 20, `Invoiced` 30, `Cancelled` 40 (`OdooOrderPayloadRules.Summarise`) |
| `OdooOrderNames` | the status's `sale_order` references, comma separated (400) |
| `DoneOnUtc` | when the status first showed the order invoiced or cancelled: the 30 days of daily reads count from it |
| `CreatedOnUtc`, `UpdatedOnUtc` | |

**Progress:** a branch order not cancelled whose `delivery_status` is not `full` (or `false`, nothing to deliver)
makes it `InProgress`; all delivered, `Shipped`; and every one of them named in a posted invoice's `branch_orders`
(type `invoice`; a credit note does not count), `Invoiced`. Every branch order cancelled: `Cancelled`.

**Retry rule (the brief):** a network error, a timeout or HTTP 5xx is `Failed`, retried at 5, 15, 60 minutes, then
hourly. An HTTP 4xx is `Refused`, Odoo's message kept, never retried until an admin presses *Send again* (after fixing
the data), except 401, 403, 404, 408 and 429: a key, set-up, timeout or rate-limit problem changes nothing in the order,
so those are `Failed` and tried again. A failure while the payload is built (a lookup in nop or Odoo) is `Failed` on
the same schedule. A held order is checked again every 30 minutes on its first day, then every 6 hours, or at once from
the Orders page. A scheduled run logs a hold's reason only when it changes, so an order that stays held does not fill
the sync log; a send from the Orders page always logs it.

**An answer Odoo gave is never a failed send.** Once `estore_import_order` answers without an error the row is `Sent`,
even when the answer cannot be read: the JSON is kept and read again in 30 minutes (a resend would make nothing and
answer the same). `contract_version` reads as none when Odoo sends `false` or anything that is not a number.

**Resend is safe** (the brief): sending the same `order_number` again answers the existing status and makes nothing.
So a send whose answer was lost is simply sent again.

**Placement.** nop writes an order in steps with no transaction: the order row first (with an empty number and the
payment status already set), then its lines, packname snapshots and settlement, and last the approval hold, on
`OrderPlacedEvent`. An order is therefore sent only once it has its number and is **5 minutes old**
(`OdooOrderPayloadRules.PlacementSettle`), in the scheduled query and in the send itself; a younger order is held with
"placed moments ago". Without this a scheduled run could catch an order part-way, send it without some lines, before
its approval hold, or with no number, and Odoo would keep it as it was.

`Odoo_OrderMapping` is dropped (§9 D3).

## 5. When (Part B)

A scheduled task, **"Odoo: send orders and read their status"**, every 5 minutes, installed and removed with the plugin.

**An order may go when** all of: the automatic send is on (`OdooSettings.SendOrdersAutomatically`, off until saved);
it was placed at or after `OdooSettings.SendOrdersFromUtc` (so a site never sends its history); it is not deleted or
cancelled; it is not held for approval (`IOrderApprovalService.IsOrderHeldAsync`, Q7); it is paid, or its payment
method is one of `OdooSettings.OnAccountPaymentMethods` (default `Payments.CheckMoneyOrder`; the brief: "when paid, or
placed for account customers"); it is at least 5 minutes old (§4 *Placement*); it has no row, or a `Held` or `Failed`
row that is due. At most 50 orders and 50 status reads per run, oldest first: orders never tried and failed sends that
are due first, held orders that are due filling what is left, so orders that stay held (no contract version, kind E, a
customer in no branch) never crowd new ones out. A run stops starting new work after 60 seconds (nop's task request
gives up after 100), and what is left goes on the next run. A run with nothing to do writes nothing to the sync log;
one that has work writes one event, "Order Send (scheduled)". With *Send orders automatically* switched on and no date
typed, the date is set to the moment of the save; with no date at all nothing is sent automatically.

**Contract version:** once per run, before the first order that needs it, the send reads `estore_order_status` for a
number Odoo cannot know (`NOP-CONTRACT-CHECK`) and notes `contract_version`. Without version 2, only orders whose every
destination is kind A are sent (our answers item 18: no non-branch destination without version 2); the others are
held, "Odoo does not report contract version 2".

**Status reads:** after a send, then every 30 minutes until every branch order is fully delivered, every 6 hours while
it waits for its invoice, then daily for 30 days after it is invoiced (or cancelled), then no more. *Refresh status* on
the Orders page reads one order now. A status answer with `found: false` (Odoo no longer has the order: deleted there
on purpose, or the nop store is now linked to another Odoo store) turns the row `Refused`, with that reason: it is not
sent again on its own, only from the Orders page by an admin who knows it should be in Odoo.

**One send at a time.** The task runs only while no send is queued or running from the Orders page, and a send cannot
be queued while the task runs (the queue's claim on `OrderSend`, `IOdooSyncQueue.TryClaim`).

The buttons on the Orders page send through the same code at once, whatever the automatic switch says; an order
Odoo took is never sent again, a refused one is.

## 6. The Orders page

The grid keeps its columns; "Odoo orders" lists the branch orders of the last status (`sale_order`), the status column
reads Not sent / Held / Failed / Refused / Sent / Shipped / Invoiced / Cancelled in Odoo. Filters: All, Not sent,
Needs attention (held, failed, refused), Sent, **To cancel in Odoo** (sent, then cancelled or deleted in nop, while the
last status shows a branch order not cancelled). Buttons: *Send*, *Send again* (a refused order), *Refresh status*;
*Cancel in Odoo* goes.

## 7. What is removed

`OdooSaleOrderDraft.cs` (draft, builder), `OdooSaleOrderResponse`, the sale-order and partner API methods
(`FindSaleOrderByOriginAsync`, `GetSaleOrderAsync`, `CreateSaleOrderAsync`, `ConfirmSaleOrderAsync`,
`CancelSaleOrderAsync`, `FindDeliveryPartnerAsync`, `CreatePartnerAsync`, `GetCountryIdByCodeAsync`,
`GetStateIdByCodeAsync`), `OdooOrderMapping`, `OdooOrderStatus`, `CancelOrdersAsync`, `SyncEventType.OrderCancel`
(its log rows stay readable), `OdooSettings.DeliveryProductCode` and its resources, and the diagnostics lines for
`sale.order` and `res.partner` writes. Their tests go with them. `OdooOrderSyncSummary` stays, rewritten for the new
states (change 22).

## 8. Feature switches

The send reads CW.Core data whatever its switches say: a packname order exists only where PackName was on when it was
placed, and its snapshot is what was ordered. Approvals: `IsOrderHeldAsync` answers false for an order that never
needed approval. No CW.Core feature gates the send (`Feature_Toggles_Reference.md` §1: the plugin reads no switch,
`Odoo_Plugin_Reference.md` §3).

## 9. Decisions

**All six decided by Eduardo on 2026-12-02, each as recommended.** D6 adds a question for the manager: does any
packname store collect in store?

| # | Question | Recommendation (taken) |
|---|---|---|
| D1 | Split: Parts A+B now, Part C (showing the status on the order pages, the list column, the courier table) as its own spec once A+B are tested? | **Yes.** A+B are already large, the stored status is all C needs, and C's pages are best designed against real status answers from staging |
| D2 | Contract version: without `contract_version` 2, send kind-A-only orders and hold the rest? | **Yes**, as agreed in our answers item 18. Staging lacks the version today, so only branch-addressed orders can be tested until Odoo adds it |
| D3 | Replace `Odoo_OrderMapping` with the one-row-per-order `Odoo_OrderSend`, dropping the old rows? | **Yes.** Pre-production; the old rows describe sale orders the old send made on the old Odoo. The status answer replaces everything they held |
| D4 | Kind E (a plain order to the customer's own address): hold until Odoo confirms, or send now? | **Hold**, with the reason on the Orders page. Odoo's last answer lists only `branch_extra` and `packname`; sending E to an Odoo that refuses it would only give refused orders |
| D5 | When: a scheduled task that scans for orders that may go, rather than event consumers plus a pending list? | **The task.** The scan is the pending list: an approval released, a payment recorded or a setting fixed is picked up on the next run with no event to miss. nop publishes no event when CW.Core releases an approved order |
| D6 | Packname pickup: hold? | **Hold** ("pickup is for plain orders only"). Ask the manager whether any packname store collects |

## 10. Staging, and what is still to check

**Read-only checks on staging, 2026-12-02:**
- The addon is now `cityweb_estore` **20.0.4.0.1**.
- `estore_order_status` for an unknown number (store 2) answers
  `{"order_number": …, "found": false, "branches": [], "invoices": []}`: still **no `contract_version`**. Under D2
  only kind-A orders can be sent to staging until it appears.
- Odoo has made its freight-fee product: **"eStore Shipping Fee", `ESTORE-SHIP`** (service, id 234). The send names no
  shipping product; Odoo adds the line itself.
- **No exchange-fee product** exists yet (the service products are `Delivery_007`, `ESTORE-SHIP`, a donation and an
  unrelated one). An order with exchange fees is held until Odoo makes one and its code is saved on Configure.
- On the dev site neither product code is saved.

**Still to check with the Odoo side** (their current contract document has been asked for; every field name of §3 and
§4 is checked against it when it arrives):
- the field names of `destinations`, `address`, `shipping` and `packnames`, taken from their reply's example;
- an exchange-fee line has no `line_id` (§3.2);
- `contract_version` in every `estore_order_status` answer (asked again 2026-12-01);
- kind E (held until confirmed, D4);
- whether 20.0.4.0.1 already adds the freight line from `destinations[].shipping` (if it ignores the field, the
  charge is only in the note until it does: T3 checks it on staging).

**For the accountant, with Q5 and P14:** the exchange fee goes as `unit_price`, which the contract defines as tax
excluded, but nop's fee is the amount the customer paid (CW.Core adds it to the payable as it stands,
`OrderTotalCalculationOverrideService`), so Odoo adds GST on top. The old send did the same. Whether the fee is taken
as tax-included and divided, or entered net in nop, is the accountant's call with the GST basis of prices.

---

## 11. The exact changes

All in `Plugins/Nop.Plugin.Integration.Odoo`; **CW.Core does not change.** Apply 1 to 35 in order, then build once.
No change needs another to be pasted first: they only compile together.

**Labels.** **DELETE FILE** — the file goes, nothing replaces it. **ADD FILE** — a new file, given whole.
**WHOLE FILE** — an existing file, replaced whole. **REPLACE `name`** — the FIND is a whole member (or the named
block) and the REPLACE WITH is its new text. **REPLACE** — a FIND / REPLACE WITH pair of whole lines. Every FIND gives
the lines it sits at, counted in the file as it stands when the change is reached; the blocks of one file are listed
bottom to top, so applying them in order never moves the lines of the next. Every FIND that anchors a member starts at
its doc comment.

**Version.** `plugin.json` goes to **`2026_12_02_DATA_2.0`** (change 34; its description changes too). The update:
- runs `OrderSendMigration` (an `Update`-time migration, `NoMatter`): drops `Odoo_OrderMapping`, creates
  `Odoo_OrderSend` with its two indexes;
- installs the new resources and deletes the three removed ones (`DeliveryProductCode`, its hint, `Orders.CancelConfirm`);
- deletes the `odoosettings.deliveryproductcode` setting;
- installs the scheduled task *Odoo: send orders and read their status* (every 5 minutes, enabled; it does nothing
  until *Send orders automatically* is on, except read the status of orders already sent).

The `.csproj` needs no change: new `.cs` files are compiled by default, and no view or script is added.

**Old sync log rows.** Events of the removed "Order Cancel" type (event type 5) stay in `Odoo_LogEvent` and show their
number as the type; the *Event type* filter no longer offers it.

| # | File | Label |
|---|---|---|
| 1–6 | `Domain/OdooOrderMapping.cs`, `Domain/OdooOrderStatus.cs`, `Data/Mapping/OdooOrderMappingBuilder.cs`, `Data/Migrations/OrderMappingMigration.cs`, `Services/OdooSaleOrderDraft.cs`, `Models/Responses/OdooSaleOrderResponse.cs` | DELETE FILE |
| 7–9 | `Domain/OdooOrderSend.cs`, `OdooOrderSendState.cs`, `OdooOrderProgress.cs` | ADD FILE |
| 10, 11 | `Domain/OdooSettings.cs`, `Domain/SyncEventType.cs` | WHOLE FILE |
| 12, 13 | `Data/Mapping/OdooOrderSendBuilder.cs`, `Data/Migrations/OrderSendMigration.cs` | ADD FILE |
| 14, 15 | `Data/DataNameCompatibility.cs`, `Data/MigrationVersions.cs` | REPLACE |
| 16, 17 | `Models/Responses/OdooOrderStatusResponse.cs`, `Services/OdooOrderPayload.cs` | ADD FILE |
| 18, 19 | `Services/OdooApiService.cs`, `Services/IOdooApiService.cs` | REPLACE |
| 20 | `Services/IProductSyncQueue.cs` | REPLACE |
| 21–23 | `Services/IOrderSyncService.cs`, `OdooOrderSyncSummary.cs`, `OrderSyncService.cs` | WHOLE FILE |
| 24 | `Services/SendOdooOrdersTask.cs` | ADD FILE |
| 25 | `Services/ProductSyncBackgroundService.cs` | REPLACE |
| 26 | `OdooIntegrationPlugin.cs` | WHOLE FILE |
| 27–29 | `Infrastructure/OdooLocaleResources.cs`, `Models/ConfigurationModel.cs`, `Models/Orders/OdooOrderModel.cs` | REPLACE |
| 30–33 | `Controllers/OdooAdminController.cs`, `Views/OdooAdmin/Configure.cshtml`, `Views/OdooAdmin/Orders.cshtml`, `Content/Admin/Odoo/odoo-admin.js` | REPLACE |
| 34 | `plugin.json` | REPLACE |
| 35 | `Infrastructure/NopStartup.cs` | REPLACE (a comment) |

After change 33, empty `Presentation/Nop.Web/wwwroot/bundles` (a `.js` edit, `CLAUDE.md` §9.11).

### Change 1 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooOrderMapping.cs`

**1. DELETE FILE** — nothing replaces it.

### Change 2 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooOrderStatus.cs`

**2. DELETE FILE** — nothing replaces it.

### Change 3 — `Plugins/Nop.Plugin.Integration.Odoo/Data/Mapping/OdooOrderMappingBuilder.cs`

**3. DELETE FILE** — nothing replaces it.

### Change 4 — `Plugins/Nop.Plugin.Integration.Odoo/Data/Migrations/OrderMappingMigration.cs`

**4. DELETE FILE** — nothing replaces it.

### Change 5 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooSaleOrderDraft.cs`

**5. DELETE FILE** — nothing replaces it.

### Change 6 — `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooSaleOrderResponse.cs`

**6. DELETE FILE** — nothing replaces it.

### Change 7 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooOrderSend.cs`

**7. ADD FILE (110 lines)**

```csharp
using Nop.Core;

namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Where one nop order stands with Odoo: one row per order, written by the order send. Odoo keeps the order by its
/// number (<c>Order.CustomOrderNumber</c>), and sending the same number again makes nothing, so this row is the
/// record of what was tried and what Odoo last said, not the guard against a second Odoo order.
/// </summary>
public class OdooOrderSend : BaseEntity
{
    /// <summary>
    /// Gets or sets the nop order id (unique).
    /// </summary>
    public int NopOrderId { get; set; }

    /// <summary>
    /// Gets or sets the nop store of the order.
    /// </summary>
    public int StoreId { get; set; }

    /// <summary>
    /// Gets or sets the state identifier.
    /// </summary>
    public int StateId { get; set; }

    /// <summary>
    /// Gets or sets why the order is held, failed or refused (Odoo's message as given); null once sent.
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    /// Gets or sets how many times the order was sent to Odoo.
    /// </summary>
    public int Attempts { get; set; }

    /// <summary>
    /// Gets or sets when the order was last sent to Odoo (UTC).
    /// </summary>
    public DateTime? LastAttemptOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when the scheduled task tries a failed or held order again (UTC); null once sent or refused.
    /// </summary>
    public DateTime? NextAttemptOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when Odoo first took the order (UTC).
    /// </summary>
    public DateTime? SentOnUtc { get; set; }

    /// <summary>
    /// Gets or sets Odoo's last status answer for the order, as it sent it (JSON).
    /// </summary>
    public string StatusJson { get; set; }

    /// <summary>
    /// Gets or sets when the status was last read (UTC).
    /// </summary>
    public DateTime? StatusReadOnUtc { get; set; }

    /// <summary>
    /// Gets or sets when the status is read next (UTC); null when it is no longer read.
    /// </summary>
    public DateTime? NextStatusReadOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the progress identifier: what the last status says, for the list.
    /// </summary>
    public int ProgressId { get; set; }

    /// <summary>
    /// Gets or sets Odoo's sales orders of the order (one per branch and destination), comma separated, from the last
    /// status.
    /// </summary>
    public string OdooOrderNames { get; set; }

    /// <summary>
    /// Gets or sets when the status first showed the order done: delivered and invoiced, or cancelled (UTC).
    /// </summary>
    public DateTime? DoneOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time of creation (UTC).
    /// </summary>
    public DateTime CreatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time of the last update (UTC).
    /// </summary>
    public DateTime UpdatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the state.
    /// </summary>
    public OdooOrderSendState State
    {
        get => (OdooOrderSendState)StateId;
        set => StateId = (int)value;
    }

    /// <summary>
    /// Gets or sets the progress.
    /// </summary>
    public OdooOrderProgress Progress
    {
        get => (OdooOrderProgress)ProgressId;
        set => ProgressId = (int)value;
    }
}
```

### Change 8 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooOrderSendState.cs`

**8. ADD FILE (22 lines)**

```csharp
namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Where the send of one nop order stands. An order with no <see cref="OdooOrderSend"/> row was never tried.
/// </summary>
public enum OdooOrderSendState
{
    /// <summary>Not sent: something the order needs is missing in nop, in the settings or in Odoo. The message says
    /// what; every run checks it again.</summary>
    Held = 10,

    /// <summary>The send did not reach Odoo, or Odoo failed (a network error, a timeout, HTTP 5xx). Tried again
    /// later.</summary>
    Failed = 20,

    /// <summary>Odoo refused the order (HTTP 4xx). The message is Odoo's; sent again only from the Orders page,
    /// after the data is fixed.</summary>
    Refused = 30,

    /// <summary>Odoo took the order. Never sent again; its status is read.</summary>
    Sent = 40
}
```

### Change 9 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooOrderProgress.cs`

**9. ADD FILE (22 lines)**

```csharp
namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// What Odoo's last status answer says about a sent order, summed up for the Orders page.
/// </summary>
public enum OdooOrderProgress
{
    /// <summary>No status read yet.</summary>
    None = 0,

    /// <summary>A branch order is not fully delivered.</summary>
    InProgress = 10,

    /// <summary>Every branch order not cancelled is fully delivered; one is not invoiced yet.</summary>
    Shipped = 20,

    /// <summary>Every branch order not cancelled is fully delivered and invoiced.</summary>
    Invoiced = 30,

    /// <summary>Every branch order is cancelled in Odoo.</summary>
    Cancelled = 40
}
```

### Change 10 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs`

**10. WHOLE FILE (74 lines)**

```csharp
using Nop.Core.Configuration;

namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Global settings for the Odoo Integration plugin.
/// Stored via NopCommerce's ISettingService and scoped globally (StoreId = 0).
/// </summary>
public class OdooSettings : ISettings
{
    /// <summary>
    /// The base URL of the Odoo instance, e.g. https://mycompany.odoo.com
    /// </summary>
    public string OdooUrl { get; set; } = string.Empty;

    /// <summary>
    /// The Odoo database name (for SaaS this is the subdomain, e.g. mycompany).
    /// Required as the X-Odoo-Database header when the instance hosts multiple databases.
    /// </summary>
    public string DatabaseName { get; set; } = string.Empty;

    /// <summary>
    /// The Odoo login / username (email address) of the API user.
    /// Stored for reference only – the JSON-2 API authenticates via API key, not username+password.
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// API key generated from the Odoo user profile
    /// (Settings → Technical → API Keys).
    /// Transmitted as the Authorization: bearer {ApiKey} HTTP header.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;


    public DateTime? LastSyncDateTime { get; set; }

    /// <summary>
    /// Internal reference (<c>default_code</c>) of the Odoo service product used for exchange fee lines.
    /// </summary>
    public string ExchangeFeeProductCode { get; set; } = string.Empty;

    /// <summary>
    /// Whether the scheduled task sends the orders that may go. Off until saved: a site sends nothing on its own until
    /// an admin switches it on.
    /// </summary>
    public bool SendOrdersAutomatically { get; set; }

    /// <summary>
    /// The scheduled task sends only orders placed at or after this time (UTC), so a site never sends its history. Set
    /// to the moment of the save when the automatic send is switched on without a date.
    /// </summary>
    public DateTime? SendOrdersFromUtc { get; set; }

    /// <summary>
    /// The payment methods (system names, comma separated) of customers who pay on account: their orders go when
    /// placed. Any other order goes when it is paid.
    /// </summary>
    public string OnAccountPaymentMethods { get; set; } = "Payments.CheckMoneyOrder";

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option (<c>product.template.estore_print_name</c>):
    /// the product sync gives a product a text box mapping of it, required or not, or removes it. 0 = print names are
    /// not synced.
    /// </summary>
    public int PrintNameProductAttributeId { get; set; }

    /// <summary>
    /// The nop product attribute of the "add a name" checkbox a product with an optional print name gets, priced at
    /// the extra Odoo charges for the name; the name's text box shows, and is required, only when it is ticked.
    /// 0 = an optional print name is a plain text box with no charge.
    /// </summary>
    public int PrintNameChoiceProductAttributeId { get; set; }
}
```

### Change 11 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/SyncEventType.cs`

**11. WHOLE FILE (17 lines)**

```csharp
namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Identifies the type of synchronization event.
/// </summary>
public enum SyncEventType
{
    Product = 0,
    Branch = 1,
    Store = 2,
    Department = 3,

    /// <summary>
    /// Sends nop orders to Odoo through the addon's import, and reads their status back.
    /// </summary>
    OrderSend = 4
}
```

### Change 12 — `Plugins/Nop.Plugin.Integration.Odoo/Data/Mapping/OdooOrderSendBuilder.cs`

**12. ADD FILE (27 lines)**

```csharp
using FluentMigrator.Builders.Create.Table;
using Nop.Data.Mapping.Builders;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Mapping;

public class OdooOrderSendBuilder : NopEntityBuilder<OdooOrderSend>
{
    public override void MapEntity(CreateTableExpressionBuilder table)
    {
        table
            .WithColumn(nameof(OdooOrderSend.NopOrderId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.StoreId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.StateId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.Message)).AsString(int.MaxValue).Nullable()
            .WithColumn(nameof(OdooOrderSend.Attempts)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.LastAttemptOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.NextAttemptOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.SentOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.StatusJson)).AsString(int.MaxValue).Nullable()
            .WithColumn(nameof(OdooOrderSend.StatusReadOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.NextStatusReadOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.ProgressId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.OdooOrderNames)).AsString(400).Nullable()
            .WithColumn(nameof(OdooOrderSend.DoneOnUtc)).AsDateTime2().Nullable();
    }
}
```

### Change 13 — `Plugins/Nop.Plugin.Integration.Odoo/Data/Migrations/OrderSendMigration.cs`

**13. ADD FILE (57 lines)**

```csharp
using FluentMigrator;
using Nop.Data.Extensions;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Migrations;

/// <summary>
/// Adds <c>Odoo_OrderSend</c>, one row per nop order sent to Odoo through the addon's import, and drops
/// <c>Odoo_OrderMapping</c>, the record of the sale orders the earlier send made one by one. Runs on install and on
/// update (<see cref="MigrationProcessType.NoMatter"/>) and creates nothing that already exists.
/// </summary>
[NopMigration(MigrationVersions.OrderSend, "Integration.Odoo order send", MigrationProcessType.NoMatter)]
public class OrderSendMigration : Migration
{
    /// <summary>
    /// The table of the earlier send, named here because its entity is gone.
    /// </summary>
    private const string OrderMappingTable = "Odoo_OrderMapping";

    /// <summary>
    /// Apply schema changes.
    /// </summary>
    public override void Up()
    {
        if (Schema.Table(OrderMappingTable).Exists())
            Delete.Table(OrderMappingTable);

        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (Schema.Table(table).Exists())
            return;

        this.CreateTableIfNotExists<OdooOrderSend>();

        // One row per order: a send updates it, never adds a second
        Create.Index($"IX_{table}_{nameof(OdooOrderSend.NopOrderId)}")
            .OnTable(table)
            .OnColumn(nameof(OdooOrderSend.NopOrderId)).Ascending()
            .WithOptions().Unique();

        // The scheduled task looks for the statuses that are due
        Create.Index($"IX_{table}_{nameof(OdooOrderSend.NextStatusReadOnUtc)}")
            .OnTable(table)
            .OnColumn(nameof(OdooOrderSend.NextStatusReadOnUtc)).Ascending();
    }

    /// <summary>
    /// Revert schema changes.
    /// </summary>
    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (Schema.Table(table).Exists())
            Delete.Table(table);
    }
}
```

### Change 14 — `Plugins/Nop.Plugin.Integration.Odoo/Data/DataNameCompatibility.cs`

**14a. REPLACE**

**FIND (lines 15–19)**

```csharp
        { typeof(OdooLogEvent), "Odoo_LogEvent" },
        { typeof(OdooStoreMapping), "Odoo_StoreMapping" },
        { typeof(OdooOrderMapping), "Odoo_OrderMapping" },
    };

```

**REPLACE WITH (5 lines)**

```csharp
        { typeof(OdooLogEvent), "Odoo_LogEvent" },
        { typeof(OdooStoreMapping), "Odoo_StoreMapping" },
        { typeof(OdooOrderSend), "Odoo_OrderSend" },
    };

```

### Change 15 — `Plugins/Nop.Plugin.Integration.Odoo/Data/MigrationVersions.cs`

**15a. REPLACE**

**FIND (lines 16–21)**

```csharp

    /// <summary>
    /// <c>Odoo_OrderMapping</c>: the Odoo sale orders made from nop orders.
    /// </summary>
    public const string AddOrderMapping = "2026/11/13 00:00:00";
}
```

**REPLACE WITH (6 lines)**

```csharp

    /// <summary>
    /// <c>Odoo_OrderSend</c>: one row per nop order sent through the addon's import; drops <c>Odoo_OrderMapping</c>.
    /// </summary>
    public const string OrderSend = "2026/12/02 00:00:00";
}
```

### Change 16 — `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooOrderStatusResponse.cs`

**16. ADD FILE (114 lines)**

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// The parts of Odoo's order status answer (<c>estore_import_order</c>, <c>estore_order_status</c>) the order send
/// reads. The whole answer is kept as Odoo sent it (<c>OdooOrderSend.StatusJson</c>); what a page shows is read from
/// there.
/// </summary>
public class OdooOrderStatusResponse
{
    [JsonPropertyName("order_number")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string OrderNumber { get; set; }

    /// <summary>False when Odoo has no order with the number: not sent yet, or the send failed.</summary>
    [JsonPropertyName("found")]
    public bool Found { get; set; }

    /// <summary>The version of the contract Odoo answers by; null when it does not say.</summary>
    [JsonPropertyName("contract_version")]
    [JsonConverter(typeof(OdooOptionalIntJsonConverter))]
    public int? ContractVersion { get; set; }

    /// <summary>One entry per Odoo sales order: a branch and a destination.</summary>
    [JsonPropertyName("branches")]
    public List<OdooOrderStatusBranch> Branches { get; set; } = new();

    /// <summary>Posted invoices and credit notes.</summary>
    [JsonPropertyName("invoices")]
    public List<OdooOrderStatusInvoice> Invoices { get; set; } = new();
}

/// <summary>
/// One Odoo sales order of a nop order.
/// </summary>
public class OdooOrderStatusBranch
{
    /// <summary>The sales order reference, e.g. S00231.</summary>
    [JsonPropertyName("sale_order")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string SaleOrder { get; set; }

    /// <summary><c>sale</c> confirmed, <c>cancel</c> cancelled.</summary>
    [JsonPropertyName("state")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string State { get; set; }

    /// <summary><c>pending</c>, <c>partial</c>, <c>full</c>, or null when there is nothing to deliver.</summary>
    [JsonPropertyName("delivery_status")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DeliveryStatus { get; set; }

    /// <summary>The destination key the send gave.</summary>
    [JsonPropertyName("destination")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Destination { get; set; }
}

/// <summary>
/// A posted invoice or credit note of a nop order.
/// </summary>
public class OdooOrderStatusInvoice
{
    [JsonPropertyName("number")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Number { get; set; }

    /// <summary><c>invoice</c> or a credit note.</summary>
    [JsonPropertyName("type")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Type { get; set; }

    [JsonPropertyName("state")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string State { get; set; }

    /// <summary>The sales orders the invoice covers.</summary>
    [JsonPropertyName("branch_orders")]
    public List<string> BranchOrders { get; set; } = new();
}

/// <summary>
/// Reads an optional Odoo number: a number, a number in a string, or null when Odoo sends <c>false</c>, <c>null</c> or
/// anything else, so an answer is never refused for the shape of a field the send only notes.
/// </summary>
public class OdooOptionalIntJsonConverter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetInt32(out var number) ? number : null;
            case JsonTokenType.String:
                return int.TryParse(reader.GetString(), out var parsed) ? parsed : null;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value is int number)
            writer.WriteNumberValue(number);
        else
            writer.WriteNullValue();
    }
}
```

### Change 17 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderPayload.cs`

**17. ADD FILE (338 lines)**

```csharp
using System.Text.Json.Serialization;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The order <c>estore.store/estore_import_order</c> takes. A null property is left out of the JSON: Odoo refuses a
/// field it does not know, and an empty optional field is simply not sent.
/// </summary>
public class OdooImportPayload
{
    [JsonPropertyName("store_id")]
    public int StoreId { get; set; }

    [JsonPropertyName("order_number")]
    public string OrderNumber { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; }

    [JsonPropertyName("destinations")]
    public List<OdooImportDestination> Destinations { get; set; } = new();

    [JsonPropertyName("lines")]
    public List<OdooImportLine> Lines { get; set; } = new();
}

/// <summary>
/// One delivery address of an order, with its kind and its shipping charge.
/// </summary>
public class OdooImportDestination
{
    /// <summary>Stable for the order: the status answer names it back.</summary>
    [JsonPropertyName("key")]
    public string Key { get; set; }

    /// <summary>A, B, C, D, E or P (<see cref="OdooOrderPayloadRules"/>).</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    /// <summary>The packnames whose goods go there; each with its <c>ref</c> for kinds C and D.</summary>
    [JsonPropertyName("packnames")]
    public List<OdooImportPackName> PackNames { get; set; }

    /// <summary>For kinds B to E; null for A (the branch itself) and P (collected).</summary>
    [JsonPropertyName("address")]
    public OdooImportAddress Address { get; set; }

    /// <summary>Null for P.</summary>
    [JsonPropertyName("shipping")]
    public OdooImportShipping Shipping { get; set; }
}

public class OdooImportPackName
{
    [JsonPropertyName("ref")]
    public string Ref { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }
}

/// <summary>
/// A delivery address, exactly as the order's copy holds it.
/// </summary>
public class OdooImportAddress
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("company")]
    public string Company { get; set; }

    [JsonPropertyName("street")]
    public string Street { get; set; }

    [JsonPropertyName("street2")]
    public string Street2 { get; set; }

    [JsonPropertyName("city")]
    public string City { get; set; }

    [JsonPropertyName("zip")]
    public string Zip { get; set; }

    [JsonPropertyName("state_code")]
    public string StateCode { get; set; }

    [JsonPropertyName("country_code")]
    public string CountryCode { get; set; }

    [JsonPropertyName("phone")]
    public string Phone { get; set; }

    [JsonPropertyName("email")]
    public string Email { get; set; }
}

/// <summary>
/// A destination's shipping: the fee nop charged, tax excluded, and the method's name as text. Odoo adds the line on
/// its own freight-fee product.
/// </summary>
public class OdooImportShipping
{
    [JsonPropertyName("method")]
    public string Method { get; set; }

    [JsonPropertyName("charge")]
    public decimal Charge { get; set; }
}

/// <summary>
/// One order line.
/// </summary>
public class OdooImportLine
{
    /// <summary>The nop order item id; an exchange fee line has none.</summary>
    [JsonPropertyName("line_id")]
    public int? LineId { get; set; }

    /// <summary>The Odoo variant (<c>product.product</c>).</summary>
    [JsonPropertyName("product_id")]
    public int ProductId { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    /// <summary>The Odoo contact of the line's branch.</summary>
    [JsonPropertyName("branch_id")]
    public int BranchId { get; set; }

    [JsonPropertyName("destination")]
    public string Destination { get; set; }

    [JsonPropertyName("packname")]
    public string PackName { get; set; }

    [JsonPropertyName("department")]
    public string Department { get; set; }

    [JsonPropertyName("print_name")]
    public string PrintName { get; set; }

    [JsonPropertyName("po_number")]
    public string PoNumber { get; set; }

    [JsonPropertyName("cost_centre")]
    public string CostCentre { get; set; }

    /// <summary>What the customer paid for one, tax excluded.</summary>
    [JsonPropertyName("unit_price")]
    public decimal UnitPrice { get; set; }
}

/// <summary>
/// The rules of the order send that need no nop or Odoo call, so they are unit-tested.
/// </summary>
public static class OdooOrderPayloadRules
{
    /// <summary>The branch contact itself.</summary>
    public const string KindBranch = "A";

    /// <summary>Another address of the branch.</summary>
    public const string KindBranchExtra = "B";

    /// <summary>The packname's own address.</summary>
    public const string KindPackName = "C";

    /// <summary>An address of the packname's login account.</summary>
    public const string KindPackNameCustomer = "D";

    /// <summary>A plain order's address from the customer's own address book.</summary>
    public const string KindCustomer = "E";

    /// <summary>Collected in store (plain orders only).</summary>
    public const string KindPickup = "P";

    /// <summary>
    /// The contract version from which Odoo takes destinations other than the branch itself.
    /// </summary>
    public const int ContractVersionWithDestinations = 2;

    /// <summary>
    /// How long the status of a done order (delivered and invoiced, or cancelled) is still read, once a day.
    /// </summary>
    public static readonly TimeSpan ReadDoneOrdersFor = TimeSpan.FromDays(30);

    /// <summary>
    /// How old an order must be before it is sent: nop writes an order in steps with no transaction (its number,
    /// lines, packname snapshots and approval hold come after the order row), and this is far longer than that takes.
    /// </summary>
    public static readonly TimeSpan PlacementSettle = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Whether nop has finished writing an order: it has its number, and it is older than <see cref="PlacementSettle"/>.
    /// </summary>
    public static bool IsPlacementDone(string customOrderNumber, DateTime createdOnUtc, DateTime nowUtc) =>
        !string.IsNullOrWhiteSpace(customOrderNumber) && nowUtc - createdOnUtc >= PlacementSettle;

    /// <summary>
    /// How long a held order waits before the scheduled task checks it again: every 30 minutes on its first day, every
    /// six hours after that, so orders that stay held cost little.
    /// </summary>
    /// <param name="heldFor">How long the order has had its send row</param>
    public static TimeSpan HeldRecheck(TimeSpan heldFor) =>
        heldFor < TimeSpan.FromDays(1) ? TimeSpan.FromMinutes(30) : TimeSpan.FromHours(6);

    /// <summary>
    /// A destination's key: <c>P</c> for a pickup, else <c>D</c> and the id of the order's copy of the address. The
    /// copy belongs to the order, so the key is the same on every resend.
    /// </summary>
    public static string DestinationKey(bool pickupInStore, int? shippingAddressId) =>
        pickupInStore ? KindPickup : $"D{shippingAddressId ?? 0}";

    /// <summary>
    /// The kind of a packname destination, from where the checkout offered its address.
    /// </summary>
    /// <param name="source">Where the address came from, recorded at placement</param>
    /// <param name="sourceAddressId">The address chosen at checkout, before it was copied</param>
    /// <param name="maintainedAddressId">The address the branch sync keeps in step with the branch's Odoo contact</param>
    /// <returns>The kind; null when the source was not recorded</returns>
    public static string PackNameKind(DeliveryAddressSource source, int? sourceAddressId, int? maintainedAddressId) => source switch
    {
        DeliveryAddressSource.Branch => sourceAddressId is int id && id > 0 && id == maintainedAddressId ? KindBranch : KindBranchExtra,
        DeliveryAddressSource.PackName => KindPackName,
        DeliveryAddressSource.PackNameCustomer => KindPackNameCustomer,
        _ => null
    };

    /// <summary>
    /// Whether two addresses are the same place: street, second line, city, postcode and country, ignoring case and
    /// spaces around them. A plain order whose address is its branch's own goes to the branch (kind A).
    /// </summary>
    public static bool SamePlace(string street1, string street1Other, string street2, string street2Other,
        string city, string cityOther, string zip, string zipOther, int? countryId, int? countryIdOther)
    {
        static bool Same(string a, string b) =>
            string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        return Same(street1, street1Other) && Same(street2, street2Other) && Same(city, cityOther) && Same(zip, zipOther)
            && (countryId ?? 0) == (countryIdOther ?? 0);
    }

    /// <summary>
    /// The text of an optional field, trimmed; null when empty, so it is left out of the JSON.
    /// </summary>
    public static string Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// An amount to cents, as Odoo keeps prices.
    /// </summary>
    public static decimal Money(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// A line's unit price excl. tax: nop's line total over its quantity, to cents.
    /// </summary>
    public static decimal UnitPrice(decimal lineTotalExclTax, int quantity) =>
        quantity > 0 ? Money(lineTotalExclTax / quantity) : 0m;

    /// <summary>
    /// Whether the payment methods setting names a method: comma separated, case and spaces ignored.
    /// </summary>
    public static bool IsListed(string commaList, string systemName) =>
        !string.IsNullOrWhiteSpace(systemName)
        && (commaList ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(systemName.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// How long a failed send waits before the next try: 5, 15 and 60 minutes, then hourly.
    /// </summary>
    /// <param name="attempts">The tries so far, this one included</param>
    public static TimeSpan RetryDelay(int attempts) => attempts switch
    {
        <= 1 => TimeSpan.FromMinutes(5),
        2 => TimeSpan.FromMinutes(15),
        _ => TimeSpan.FromMinutes(60)
    };

    /// <summary>
    /// Whether an HTTP status means Odoo refused the order (4xx: the data must change before it is sent again), as
    /// against a failure worth trying again (5xx, or no answer at all). A key or set-up problem (401, 403, 404), a
    /// timeout (408) and a rate limit (429) are tried again: fixing them changes nothing in the order.
    /// </summary>
    public static bool IsRefusal(int? httpStatus) =>
        httpStatus is >= 400 and < 500 and not (401 or 403 or 404 or 408 or 429);

    /// <summary>
    /// What a status answer says about the order, and its sales orders' references.
    /// </summary>
    public static (OdooOrderProgress Progress, string OrderNames) Summarise(OdooOrderStatusResponse status)
    {
        var branches = status?.Branches ?? new List<OdooOrderStatusBranch>();
        var names = string.Join(", ", branches.Select(branch => branch.SaleOrder).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct());

        if (branches.Count == 0)
            return (OdooOrderProgress.InProgress, names);

        var live = branches.Where(branch => !string.Equals(branch.State, "cancel", StringComparison.OrdinalIgnoreCase)).ToList();
        if (live.Count == 0)
            return (OdooOrderProgress.Cancelled, names);

        // A branch order with nothing to deliver has no delivery status
        if (live.Any(branch => branch.DeliveryStatus != null && !string.Equals(branch.DeliveryStatus, "full", StringComparison.OrdinalIgnoreCase)))
            return (OdooOrderProgress.InProgress, names);

        var invoiced = (status.Invoices ?? new List<OdooOrderStatusInvoice>())
            .Where(invoice => string.Equals(invoice.Type, "invoice", StringComparison.OrdinalIgnoreCase)
                && string.Equals(invoice.State, "posted", StringComparison.OrdinalIgnoreCase))
            .SelectMany(invoice => invoice.BranchOrders ?? new List<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return live.All(branch => branch.SaleOrder != null && invoiced.Contains(branch.SaleOrder))
            ? (OdooOrderProgress.Invoiced, names)
            : (OdooOrderProgress.Shipped, names);
    }

    /// <summary>
    /// When the status of a sent order is read next: every 30 minutes until it is delivered, every six hours while it
    /// waits for its invoice, then once a day for 30 days after it is done (invoiced or cancelled), then never.
    /// </summary>
    /// <param name="progress">What the last status said</param>
    /// <param name="doneOnUtc">When the order was first seen done; null when it is not</param>
    /// <param name="nowUtc">Now</param>
    public static DateTime? NextStatusRead(OdooOrderProgress progress, DateTime? doneOnUtc, DateTime nowUtc)
    {
        if (progress == OdooOrderProgress.Shipped)
            return nowUtc.AddHours(6);

        if (progress is not (OdooOrderProgress.Invoiced or OdooOrderProgress.Cancelled))
            return nowUtc.AddMinutes(30);

        var done = doneOnUtc ?? nowUtc;

        return nowUtc - done < ReadDoneOrdersFor ? nowUtc.AddDays(1) : null;
    }
}
```

### Change 18 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**18a. REPLACE `OdooApiException, whole class`**

**FIND (lines 1064–1072)**

```csharp
/// <summary>
/// Thrown when the Odoo API returns an error response.
/// </summary>
public class OdooApiException : Exception
{
    public OdooApiException(string message) : base(message) { }
    public OdooApiException(string message, Exception innerException) : base(message, innerException) { }
}

```

**REPLACE WITH (22 lines)**

```csharp
/// <summary>
/// Thrown when the Odoo API returns an error response.
/// </summary>
public class OdooApiException : Exception
{
    public OdooApiException(string message) : base(message) { }
    public OdooApiException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>
    /// An error answer of Odoo's, with its HTTP status.
    /// </summary>
    public OdooApiException(string message, int httpStatus) : base(message)
    {
        HttpStatus = httpStatus;
    }

    /// <summary>
    /// The HTTP status of Odoo's error answer; null when the error was not an answer of Odoo's.
    /// </summary>
    public int? HttpStatus { get; }
}

```

**18b. REPLACE `CheckAccessAsync, whole method, with a new method before it`**

**FIND (lines 989–1003)**

```csharp
    }

    /// <inheritdoc/>
    public async Task<IList<OdooAccessCheck>> CheckAccessAsync()
    {
        var checks = new List<OdooAccessCheck>();

        foreach (var (name, model, operations, fields) in AccessRequirements)
            checks.Add(await CheckModelAsync(name, model, operations, fields));

        checks.Add(await CheckProductCodeAsync("Delivery product", _settings.DeliveryProductCode));
        checks.Add(await CheckProductCodeAsync("Exchange fee product", _settings.ExchangeFeeProductCode));

        return checks;
    }
```

**REPLACE WITH (43 lines)**

```csharp
    }

    /// <summary>
    /// Checks that the addon's order status method answers, and which contract version it reports, by asking for an
    /// order number no order has. Read-only.
    /// </summary>
    private async Task<OdooAccessCheck> CheckOrderMethodsAsync()
    {
        const string name = "Order methods (estore_order_status)";

        try
        {
            var stores = await CallAsync<List<JsonElement>>("estore.store", "search_read",
                new { domain = Array.Empty<object>(), fields = new[] { "id" }, limit = 1 });
            if (FirstId(stores) is not int storeId)
                return new(name, false, "Odoo has no eStore store to ask about");

            var status = JsonSerializer.Deserialize<OdooOrderStatusResponse>(
                await GetOrderStatusAsync(storeId, "NOP-DIAGNOSTICS"), _jsonOptions);

            return status?.ContractVersion >= OdooOrderPayloadRules.ContractVersionWithDestinations
                ? new(name, true, $"Answers, contract version {status.ContractVersion}")
                : new(name, true, $"Answers, but reports no contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}: only orders delivered to the branch itself are sent");
        }
        catch (Exception ex)
        {
            return new(name, false, $"Could not be checked: {ex.Message}");
        }
    }

    /// <inheritdoc/>
    public async Task<IList<OdooAccessCheck>> CheckAccessAsync()
    {
        var checks = new List<OdooAccessCheck>();

        foreach (var (name, model, operations, fields) in AccessRequirements)
            checks.Add(await CheckModelAsync(name, model, operations, fields));

        checks.Add(await CheckOrderMethodsAsync());
        checks.Add(await CheckProductCodeAsync("Exchange fee product", _settings.ExchangeFeeProductCode));

        return checks;
    }
```

**18c. REPLACE `AccessRequirements, whole field`**

**FIND (lines 903–927)**

```csharp
    /// <summary>
    /// What the API user needs, per model: the operations the plugin runs on it and the fields it names.
    /// </summary>
    private static readonly (string Name, string Model, string[] Operations, string[] Fields)[] AccessRequirements =
    {
        ("sale.order", "sale.order", new[] { "read", "create", "write" }, SaleOrderFields),
        ("sale.order.line", "sale.order.line", new[] { "read", "create", "write" }, Array.Empty<string>()),
        ("res.partner", "res.partner", new[] { "read", "create", "write" }, PartnerFields),
        ("res.country", "res.country", new[] { "read" }, Array.Empty<string>()),
        ("res.country.state", "res.country.state", new[] { "read" }, Array.Empty<string>()),
        ("estore.store", "estore.store", new[] { "read" }, new[] { "name", "active", "sequence", "url", "logo", "pricelist_id",
            "warehouse_ids", "department_ids", "partner_ids", "partner_link_ids", "estore_sync_revision", "write_date" }),
        ("estore.department", "estore.department", new[] { "read" },
            new[] { "name", "active", "sequence", "store_id", "estore_sync_revision" }),
        ("product.template", "product.template", new[] { "read" }, CoreProductFields),
        ("product.template (eStore fields)", "product.template", new[] { "read" },
            new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_style_code", "estore_print_name" }),
        ("product.product", "product.product", new[] { "read" }, new[] { "default_code", "barcode", "lst_price",
            "qty_available", "free_qty", "product_template_attribute_value_ids", "image_variant_1920", "image_1920" }),
        ("product.template.attribute.line", "product.template.attribute.line", new[] { "read" }, Array.Empty<string>()),
        ("product.template.attribute.value", "product.template.attribute.value", new[] { "read" }, Array.Empty<string>()),
        ("product.attribute", "product.attribute", new[] { "read" }, Array.Empty<string>()),
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>()),
        ("res.company", "res.company", new[] { "read" }, Array.Empty<string>())
    };
```

**REPLACE WITH (21 lines)**

```csharp
    /// <summary>
    /// What the API user needs, per model: the operations the plugin runs on it and the fields it names.
    /// </summary>
    private static readonly (string Name, string Model, string[] Operations, string[] Fields)[] AccessRequirements =
    {
        ("res.partner", "res.partner", new[] { "read" }, PartnerFields),
        ("estore.store", "estore.store", new[] { "read" }, new[] { "name", "active", "sequence", "url", "logo", "pricelist_id",
            "warehouse_ids", "department_ids", "partner_ids", "partner_link_ids", "estore_sync_revision", "write_date" }),
        ("estore.department", "estore.department", new[] { "read" },
            new[] { "name", "active", "sequence", "store_id", "estore_sync_revision" }),
        ("product.template", "product.template", new[] { "read" }, CoreProductFields),
        ("product.template (eStore fields)", "product.template", new[] { "read" },
            new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_style_code", "estore_print_name" }),
        ("product.product", "product.product", new[] { "read" }, new[] { "default_code", "barcode", "lst_price",
            "qty_available", "free_qty", "product_template_attribute_value_ids", "image_variant_1920", "image_1920" }),
        ("product.template.attribute.line", "product.template.attribute.line", new[] { "read" }, Array.Empty<string>()),
        ("product.template.attribute.value", "product.template.attribute.value", new[] { "read" }, Array.Empty<string>()),
        ("product.attribute", "product.attribute", new[] { "read" }, Array.Empty<string>()),
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>()),
        ("res.company", "res.company", new[] { "read" }, Array.Empty<string>())
    };
```

**18d. REPLACE `the Sale order endpoints region, whole (it becomes the Order endpoints region)`**

**FIND (lines 667–814)**

```csharp
    #endregion

    #region Sale order endpoints

    /// <summary>
    /// The sale.order fields the order send reads back.
    /// </summary>
    private static readonly string[] SaleOrderFields = { "id", "name", "state", "amount_untaxed" };

    /// <summary>
    /// The id of the first record of a <c>search_read</c> that asked for <c>id</c> only, or null.
    /// </summary>
    private static int? FirstId(List<JsonElement> records) =>
        records?.Count > 0 ? records[0].GetProperty("id").GetInt32() : null;

    /// <inheritdoc/>
    public async Task<int?> GetProductVariantIdByCodeAsync(string defaultCode)
    {
        var records = await CallAsync<List<JsonElement>>("product.product", "search_read", new
        {
            domain = new object[] { new object[] { "default_code", "=", defaultCode } },
            fields = new[] { "id" },
            limit = 1
        });

        return FirstId(records);
    }

    /// <inheritdoc/>
    public async Task<OdooSaleOrderResponse> FindSaleOrderByOriginAsync(string origin)
    {
        var orders = await CallAsync<List<OdooSaleOrderResponse>>("sale.order", "search_read", new
        {
            domain = new object[]
            {
                new object[] { "origin", "=", origin },
                new object[] { "state", "!=", "cancel" }
            },
            fields = SaleOrderFields,
            limit = 1,
            order = "id"
        });

        return orders?.FirstOrDefault();
    }

    /// <inheritdoc/>
    public async Task<OdooSaleOrderResponse> GetSaleOrderAsync(int saleOrderId)
    {
        var orders = await CallAsync<List<OdooSaleOrderResponse>>("sale.order", "search_read", new
        {
            domain = new object[] { new object[] { "id", "=", saleOrderId } },
            fields = SaleOrderFields,
            limit = 1
        });

        return orders?.FirstOrDefault();
    }

    /// <inheritdoc/>
    public async Task<int> CreateSaleOrderAsync(IDictionary<string, object> values)
    {
        var ids = await CallAsync<List<int>>("sale.order", "create", new { vals_list = new[] { values } });

        return ids?.Count > 0 ? ids[0] : throw new OdooApiException("Odoo created no sale order and gave no reason.");
    }

    /// <inheritdoc/>
    public Task ConfirmSaleOrderAsync(int saleOrderId) =>
        CallAsync<JsonElement>("sale.order", "action_confirm", new { ids = new[] { saleOrderId } });

    /// <inheritdoc/>
    public Task CancelSaleOrderAsync(int saleOrderId) =>
        // disable_cancel_warning: cancel at once rather than answer with the confirmation wizard
        CallAsync<JsonElement>("sale.order", "action_cancel", new
        {
            ids = new[] { saleOrderId },
            context = new { disable_cancel_warning = true }
        });

    /// <inheritdoc/>
    public async Task<int?> FindDeliveryPartnerAsync(int companyPartnerId, string street, string zip, string city)
    {
        var domain = new List<object>
        {
            "|",
            new object[] { "id", "=", companyPartnerId },
            new object[] { "parent_id", "=", companyPartnerId },
            Condition("street", street),
            Condition("zip", zip),
            Condition("city", city)
        };

        var records = await CallAsync<List<JsonElement>>("res.partner", "search_read", new
        {
            domain,
            fields = new[] { "id" },
            limit = 1,
            order = "id"
        });

        return FirstId(records);

        // An empty nop field matches an empty Odoo field; text matches whatever its case.
        static object[] Condition(string field, string value) => string.IsNullOrWhiteSpace(value)
            ? new object[] { field, "=", false }
            : new object[] { field, "=ilike", value.Trim() };
    }

    /// <inheritdoc/>
    public async Task<int> CreatePartnerAsync(IDictionary<string, object> values)
    {
        var ids = await CallAsync<List<int>>("res.partner", "create", new { vals_list = new[] { values } });

        return ids?.Count > 0 ? ids[0] : throw new OdooApiException("Odoo created no contact and gave no reason.");
    }

    /// <inheritdoc/>
    public async Task<int?> GetCountryIdByCodeAsync(string twoLetterIsoCode)
    {
        var records = await CallAsync<List<JsonElement>>("res.country", "search_read", new
        {
            domain = new object[] { new object[] { "code", "=", twoLetterIsoCode.ToUpperInvariant() } },
            fields = new[] { "id" },
            limit = 1
        });

        return FirstId(records);
    }

    /// <inheritdoc/>
    public async Task<int?> GetStateIdByCodeAsync(int countryId, string code)
    {
        var records = await CallAsync<List<JsonElement>>("res.country.state", "search_read", new
        {
            domain = new object[]
            {
                new object[] { "country_id", "=", countryId },
                new object[] { "code", "=ilike", code }
            },
            fields = new[] { "id" },
            limit = 1
        });

        return FirstId(records);
    }

    #endregion
```

**REPLACE WITH (42 lines)**

```csharp
    #endregion

    #region Order endpoints

    /// <summary>
    /// The id of the first record of a <c>search_read</c> that asked for <c>id</c> only, or null.
    /// </summary>
    private static int? FirstId(List<JsonElement> records) =>
        records?.Count > 0 ? records[0].GetProperty("id").GetInt32() : null;

    /// <inheritdoc/>
    public async Task<int?> GetProductVariantIdByCodeAsync(string defaultCode)
    {
        var records = await CallAsync<List<JsonElement>>("product.product", "search_read", new
        {
            domain = new object[] { new object[] { "default_code", "=", defaultCode } },
            fields = new[] { "id" },
            limit = 1
        });

        return FirstId(records);
    }

    /// <summary>
    /// A request body as the API service sends it: null properties left out.
    /// </summary>
    internal static string SerializeBody(object body) => JsonSerializer.Serialize(body, _jsonOptions);

    /// <summary>
    /// The body of <c>estore_import_order</c>: the order under <c>payload</c>.
    /// </summary>
    internal static object ImportBody(OdooImportPayload payload) => new { payload };

    /// <inheritdoc/>
    public Task<string> ImportOrderAsync(OdooImportPayload payload) =>
        CallRawAsync("estore.store", "estore_import_order", ImportBody(payload));

    /// <inheritdoc/>
    public Task<string> GetOrderStatusAsync(int storeId, string orderNumber) =>
        CallRawAsync("estore.store", "estore_order_status", new { store_id = storeId, order_number = orderNumber });

    #endregion
```

**18e. REPLACE**

**FIND (lines 195–198)**

```csharp
    }

    private static string NormaliseUrl(string url)
    {
```

**REPLACE WITH (28 lines)**

```csharp
    }

    /// <summary>
    /// Calls an Odoo method and answers its JSON as Odoo sent it. An error answer throws with its HTTP status, so the
    /// caller can tell a refusal (4xx) from a failure worth trying again (5xx); no answer at all throws the HTTP
    /// client's own exception.
    /// </summary>
    /// <param name="model">The Odoo model to target.</param>
    /// <param name="method">The method to invoke on the specified model.</param>
    /// <param name="body">The request payload.</param>
    /// <returns>A task representing the asynchronous operation, containing the answer's JSON.</returns>
    /// <exception cref="OdooApiException">Thrown when the API response indicates an error.</exception>
    private async Task<string> CallRawAsync(string model, string method, object body)
    {
        var endpoint = $"{NormaliseUrl(_settings.OdooUrl)}/json/2/{model}/{method}";

        var response = await SendRequestAsync(endpoint, SerializeBody(body));
        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}",
                (int)response.StatusCode);

        return content;
    }

    private static string NormaliseUrl(string url)
    {
```

### Change 19 — `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`

**19a. REPLACE `the Sale order endpoints section, to the end of the interface`**

**FIND (lines 90–148)**

```csharp
    Task<List<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds);

    // ── Sale order endpoints ─────────────────────────────────────────────────

    /// <summary>
    /// The product.product id of the active product with the given internal reference (default_code), or null.
    /// </summary>
    Task<int?> GetProductVariantIdByCodeAsync(string defaultCode);

    /// <summary>
    /// The sale order with the given origin that is not cancelled, or null.
    /// </summary>
    Task<OdooSaleOrderResponse> FindSaleOrderByOriginAsync(string origin);

    /// <summary>
    /// The sale order with the given id, or null when it no longer exists.
    /// </summary>
    Task<OdooSaleOrderResponse> GetSaleOrderAsync(int saleOrderId);

    /// <summary>
    /// Creates a sale order with its lines in one call (one transaction in Odoo).
    /// </summary>
    /// <param name="values">The sale.order values, lines included as one2many create commands.</param>
    /// <returns>The new sale.order id.</returns>
    Task<int> CreateSaleOrderAsync(IDictionary<string, object> values);

    /// <summary>
    /// Confirms a quotation (action_confirm).
    /// </summary>
    Task ConfirmSaleOrderAsync(int saleOrderId);

    /// <summary>
    /// Cancels a sale order (action_cancel), without Odoo's confirmation wizard.
    /// </summary>
    Task CancelSaleOrderAsync(int saleOrderId);

    /// <summary>
    /// The company itself or one of its contacts at the given street, postcode and city (case ignored; an empty
    /// value matches an empty field), or null.
    /// </summary>
    Task<int?> FindDeliveryPartnerAsync(int companyPartnerId, string street, string zip, string city);

    /// <summary>
    /// Creates a res.partner.
    /// </summary>
    /// <returns>The new res.partner id.</returns>
    Task<int> CreatePartnerAsync(IDictionary<string, object> values);

    /// <summary>
    /// The res.country id of a two-letter ISO code, or null.
    /// </summary>
    Task<int?> GetCountryIdByCodeAsync(string twoLetterIsoCode);

    /// <summary>
    /// The res.country.state id of a state code within a country, or null.
    /// </summary>
    Task<int?> GetStateIdByCodeAsync(int countryId, string code);
}

```

**REPLACE WITH (28 lines)**

```csharp
    Task<List<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds);

    // ── Order endpoints ──────────────────────────────────────────────────────

    /// <summary>
    /// The product.product id of the active product with the given internal reference (default_code), or null.
    /// </summary>
    Task<int?> GetProductVariantIdByCodeAsync(string defaultCode);

    /// <summary>
    /// Sends a nop order to the addon (<c>estore.store/estore_import_order</c>). Odoo checks every line first and makes
    /// all of its sales orders or none; sending the same order number again makes nothing and answers the status.
    /// </summary>
    /// <param name="payload">The order.</param>
    /// <returns>Odoo's answer, the order's status, as Odoo sent it (JSON).</returns>
    /// <exception cref="OdooApiException">Odoo answered with an error; <see cref="OdooApiException.HttpStatus"/> says
    /// which.</exception>
    Task<string> ImportOrderAsync(OdooImportPayload payload);

    /// <summary>
    /// Reads a nop order's status from the addon (<c>estore.store/estore_order_status</c>). Read-only.
    /// </summary>
    /// <param name="storeId">The Odoo store.</param>
    /// <param name="orderNumber">The nop order number.</param>
    /// <returns>Odoo's answer as it sent it (JSON); <c>found</c> is false for an order Odoo does not have.</returns>
    Task<string> GetOrderStatusAsync(int storeId, string orderNumber);
}

```

### Change 20 — `Plugins/Nop.Plugin.Integration.Odoo/Services/IProductSyncQueue.cs`

**20a. REPLACE**

**FIND (lines 66–69)**

```csharp
    }

    public void SetSyncCompleted(SyncEventType syncType) => _claimed.TryRemove(syncType, out _);
}
```

**REPLACE WITH (6 lines)**

```csharp
    }

    public bool TryClaim(SyncEventType syncType) => _claimed.TryAdd(syncType, 0);

    public void SetSyncCompleted(SyncEventType syncType) => _claimed.TryRemove(syncType, out _);
}
```

**20b. REPLACE**

**FIND (lines 27–30)**

```csharp
    ValueTask<Guid?> TryEnqueueSyncAsync(SyncEventType syncType, IReadOnlyList<int> entityIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases the sync type. Called by the background service when processing finishes, whatever
```

**REPLACE WITH (13 lines)**

```csharp
    ValueTask<Guid?> TryEnqueueSyncAsync(SyncEventType syncType, IReadOnlyList<int> entityIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims the sync type without queuing anything, for work that runs where it is started (the scheduled order
    /// send): while it holds the claim, the same type cannot be queued, and it cannot start while one is queued or
    /// running. The caller releases it with <see cref="SetSyncCompleted"/>.
    /// </summary>
    /// <param name="syncType">The sync to claim.</param>
    /// <returns>Whether the claim was taken.</returns>
    bool TryClaim(SyncEventType syncType);

    /// <summary>
    /// Releases the sync type. Called by the background service when processing finishes, whatever
```

**20c. REPLACE**

**FIND (lines 7–11)**

```csharp
/// <summary>
/// Represents a queued sync request with a type discriminator. <see cref="EntityIds"/> are the nop records the
/// request is for (the orders of an order send or cancel); null for the syncs that read everything from Odoo.
/// </summary>
public record OdooSyncRequest(Guid RequestId, DateTime QueuedAtUtc, SyncEventType SyncType, IReadOnlyList<int> EntityIds = null);
```

**REPLACE WITH (5 lines)**

```csharp
/// <summary>
/// Represents a queued sync request with a type discriminator. <see cref="EntityIds"/> are the nop records the
/// request is for (the orders of an order send); null for the syncs that read everything from Odoo.
/// </summary>
public record OdooSyncRequest(Guid RequestId, DateTime QueuedAtUtc, SyncEventType SyncType, IReadOnlyList<int> EntityIds = null);
```

### Change 21 — `Plugins/Nop.Plugin.Integration.Odoo/Services/IOrderSyncService.cs`

**21. WHOLE FILE (80 lines)**

```csharp
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The sync-state filter of the Orders page.
/// </summary>
public enum OdooOrderSyncFilter
{
    /// <summary>Every order.</summary>
    All = 0,

    /// <summary>Never tried: no send recorded.</summary>
    NotSent = 1,

    /// <summary>Taken by Odoo.</summary>
    Sent = 2,

    /// <summary>Held, failed or refused: something stops the order going.</summary>
    NeedsAttention = 3,

    /// <summary>Cancelled or deleted in nop after Odoo took it, while Odoo's last status shows it not cancelled.</summary>
    ToCancel = 4
}

/// <summary>
/// Sends nop orders to Odoo through the addon's import, one call per order, and reads their status back.
/// </summary>
public interface IOrderSyncService
{
    /// <summary>
    /// One page of the Orders page's list, newest first: every order, sent or not, plus deleted orders Odoo took and
    /// has not cancelled.
    /// </summary>
    /// <param name="paymentStatusId">0 all, otherwise a nop payment status.</param>
    Task<IPagedList<Order>> SearchOrdersAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0,
        int pageIndex = 0, int pageSize = int.MaxValue);

    /// <summary>
    /// The ids of the orders the list shows with these filters that a send would act on: not cancelled or deleted,
    /// and not yet taken by Odoo.
    /// </summary>
    Task<IList<int>> GetSendableOrderIdsAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0);

    /// <summary>
    /// The send rows of the given orders.
    /// </summary>
    Task<IList<OdooOrderSend>> GetSendsAsync(IList<int> orderIds);

    /// <summary>
    /// Sends the given orders now, whatever the automatic send says: an order Odoo refused is sent again, one it took
    /// is left alone, one that cannot go is held with the reason.
    /// </summary>
    Task<OrderSyncResult> SendOrdersAsync(int logEventId, IReadOnlyList<int> orderIds);

    /// <summary>
    /// Reads one sent order's status from Odoo now.
    /// </summary>
    /// <returns>What happened, for the admin.</returns>
    Task<string> RefreshStatusAsync(int orderId);

    /// <summary>
    /// The scheduled run: sends the orders that may go (when the automatic send is on) and reads the statuses that are
    /// due. Writes a sync log event only when there is something to do.
    /// </summary>
    Task RunScheduledAsync();
}

/// <summary>
/// The result of an order run, per nop order: Created when Odoo took it, Updated when its status was read, Skipped
/// otherwise (held, failed, refused, nothing to do).
/// </summary>
public record OrderSyncResult(int Created, int Updated, int Skipped)
{
    public int Processed => Created + Updated + Skipped;
}
```

### Change 22 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderSyncSummary.cs`

**22. WHOLE FILE (57 lines)**

```csharp
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Where a nop order stands with Odoo, as one row of the Orders page shows it, and what may be done with it from
/// there. Pure: built from the order's state and its send row, so it is unit-tested.
/// </summary>
/// <param name="Status">The words shown in the status column.</param>
/// <param name="CanSend">Whether the row offers Send: the order is live in nop and Odoo has not taken it.</param>
/// <param name="CanRefresh">Whether the row offers Refresh status: Odoo took the order.</param>
public record OdooOrderSyncSummary(string Status, bool CanSend, bool CanRefresh)
{
    public const string NotSent = "Not sent";
    public const string Held = "Held";
    public const string Failed = "Failed";
    public const string Refused = "Refused";
    public const string Sent = "Sent";
    public const string Shipped = "Shipped";
    public const string Invoiced = "Invoiced";
    public const string CancelledInOdoo = "Cancelled in Odoo";
    public const string ToCancel = "To cancel in Odoo";
    public const string NotSentCancelled = "Not sent (cancelled)";

    /// <summary>
    /// The summary of one order.
    /// </summary>
    /// <param name="cancelledOrDeleted">Whether the order is cancelled or deleted in nop.</param>
    /// <param name="send">Its send row; null when it was never tried.</param>
    public static OdooOrderSyncSummary For(bool cancelledOrDeleted, OdooOrderSend send)
    {
        var sent = send?.State == OdooOrderSendState.Sent;

        // Odoo has no cancel the eStore may call: a cancelled order Odoo took is cancelled there by hand
        if (cancelledOrDeleted)
            return sent
                ? new(send.Progress == OdooOrderProgress.Cancelled ? CancelledInOdoo : ToCancel, CanSend: false, CanRefresh: true)
                : new(NotSentCancelled, false, false);

        if (send == null)
            return new(NotSent, CanSend: true, CanRefresh: false);

        return send.State switch
        {
            OdooOrderSendState.Held => new(Held, true, false),
            OdooOrderSendState.Failed => new(Failed, true, false),
            OdooOrderSendState.Refused => new(Refused, true, false),
            _ => new(send.Progress switch
            {
                OdooOrderProgress.Shipped => Shipped,
                OdooOrderProgress.Invoiced => Invoiced,
                OdooOrderProgress.Cancelled => CancelledInOdoo,
                _ => Sent
            }, false, true)
        };
    }
}
```

### Change 23 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`

**23. WHOLE FILE (1134 lines)**

```csharp
using System.Globalization;
using System.Text.Json;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Orders;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <inheritdoc />
/// <remarks>
/// One <c>estore_import_order</c> per nop order: Odoo checks every line and makes all of the order's sales orders or
/// none, one per (branch, destination). Sending the same order number again makes nothing and answers the status, so
/// a send whose answer was lost is simply sent again. What was tried and Odoo's last status are kept in
/// <see cref="OdooOrderSend"/>, one row per order.
/// </remarks>
public class OrderSyncService : IOrderSyncService
{
    #region Fields

    /// <summary>The most orders one scheduled run sends, and the most statuses it reads.</summary>
    protected const int ScheduledBatchSize = 50;

    /// <summary>
    /// How long a scheduled run starts new work: nop's task request gives up after 100 seconds, and the run must end
    /// before it does.
    /// </summary>
    protected static readonly TimeSpan ScheduledRunBudget = TimeSpan.FromSeconds(60);

    /// <summary>An order number no order has, to ask Odoo which contract version it answers by.</summary>
    protected const string ContractCheckOrderNumber = "NOP-CONTRACT-CHECK";

    protected static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    protected readonly IAddressService _addressService;
    protected readonly IBranchService _branchService;
    protected readonly ICountryService _countryService;
    protected readonly ICustomerService _customerService;
    protected readonly ICWOrderService _cwOrderService;
    protected readonly IExchangeService _exchangeService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IOdooApiService _odooApiService;
    protected readonly IOdooLogService _odooLog;
    protected readonly IOdooStoreMapService _storeMapService;
    protected readonly IOrderApprovalService _orderApprovalService;
    protected readonly IOrderService _orderService;
    protected readonly IProductAttributeParser _productAttributeParser;
    protected readonly IProductService _productService;
    protected readonly IRepository<OdooOrderSend> _sendRepository;
    protected readonly IRepository<Order> _orderRepository;
    protected readonly IStateProvinceService _stateProvinceService;
    protected readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OrderSyncService(
        IAddressService addressService,
        IBranchService branchService,
        ICountryService countryService,
        ICustomerService customerService,
        ICWOrderService cwOrderService,
        IExchangeService exchangeService,
        IGenericAttributeService genericAttributeService,
        IOdooApiService odooApiService,
        IOdooLogService odooLog,
        IOdooStoreMapService storeMapService,
        IOrderApprovalService orderApprovalService,
        IOrderService orderService,
        IProductAttributeParser productAttributeParser,
        IProductService productService,
        IRepository<OdooOrderSend> sendRepository,
        IRepository<Order> orderRepository,
        IStateProvinceService stateProvinceService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _branchService = branchService;
        _countryService = countryService;
        _customerService = customerService;
        _cwOrderService = cwOrderService;
        _exchangeService = exchangeService;
        _genericAttributeService = genericAttributeService;
        _odooApiService = odooApiService;
        _odooLog = odooLog;
        _storeMapService = storeMapService;
        _orderApprovalService = orderApprovalService;
        _orderService = orderService;
        _productAttributeParser = productAttributeParser;
        _productService = productService;
        _sendRepository = sendRepository;
        _orderRepository = orderRepository;
        _stateProvinceService = stateProvinceService;
        _settings = settings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// What one run looks up once and reuses for every order.
    /// </summary>
    protected sealed class SendRun
    {
        /// <summary>Whether the scheduled task runs it, rather than an admin from the Orders page.</summary>
        public bool Scheduled { get; init; }

        /// <summary>The Odoo store of each nop store.</summary>
        public Dictionary<int, int> OdooStoreByNopStore { get; init; } = new();

        /// <summary>Whether Odoo's contract version has been asked this run.</summary>
        public bool ContractChecked { get; set; }

        /// <summary>The contract version Odoo answers by; null when it does not say.</summary>
        public int? ContractVersion { get; set; }

        /// <summary>Whether the exchange-fee product has been looked up this run.</summary>
        public bool FeeProductChecked { get; set; }

        /// <summary>The Odoo exchange-fee product; null when none is set or found.</summary>
        public int? FeeProductId { get; set; }

        /// <summary>The Odoo contact of each branch, or why it has none.</summary>
        public Dictionary<int, (int? ContactId, string Reason)> ContactByBranch { get; } = new();

        /// <summary>The address the branch sync maintains, per branch (0 when none).</summary>
        public Dictionary<int, int> MaintainedAddressByBranch { get; } = new();
    }

    /// <summary>
    /// An order turned into what Odoo takes, and why it cannot go yet.
    /// </summary>
    protected sealed class BuiltOrder
    {
        public OdooImportPayload Payload { get; init; }

        public List<string> HoldReasons { get; } = new();

        /// <summary>Whether every destination is the branch itself (kind A): such an order needs no contract version.</summary>
        public bool OnlyBranchDestinations => Payload.Destinations.Count > 0
            && Payload.Destinations.All(destination => destination.Kind == OdooOrderPayloadRules.KindBranch);
    }

    #region Lookups

    /// <summary>
    /// The Odoo id in an <c>ODOO_{id}</c> link, or null.
    /// </summary>
    protected static int? ParseOdooLink(string link) =>
        link != null
        && link.StartsWith(OdooConstants.OdooLinkPrefix, StringComparison.Ordinal)
        && int.TryParse(link[OdooConstants.OdooLinkPrefix.Length..], out var id) ? id : null;

    /// <summary>
    /// The Odoo variant an order item is for: its combination's link, else the product's single variant.
    /// Null when the product did not come from Odoo or the variant is unknown.
    /// </summary>
    protected async Task<int?> ResolveVariantIdAsync(Product product, string attributesXml)
    {
        if (ParseOdooLink(product.ManufacturerPartNumber) is null)
            return null;

        if (!string.IsNullOrEmpty(attributesXml))
        {
            var combination = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
            if (ParseOdooLink(combination?.ManufacturerPartNumber) is int variantId)
                return variantId;
        }

        var singleVariantId = await _genericAttributeService.GetAttributeAsync<int>(product, OdooConstants.ProductVariantIdAttribute);

        return singleVariantId > 0 ? singleVariantId : null;
    }

    /// <summary>
    /// A branch's Odoo contact: its card code, which the branch sync sets to the contact's id.
    /// </summary>
    protected async Task<(int? ContactId, string Reason)> ResolveBranchContactAsync(SendRun run, Branch branch)
    {
        if (run.ContactByBranch.TryGetValue(branch.Id, out var known))
            return known;

        (int? ContactId, string Reason) result = int.TryParse(branch.CardCode, out var contactId) && contactId > 0
            ? (contactId, null)
            : (null, $"Branch '{branch.Name}' is not linked to an Odoo contact: its card code is not an Odoo id.");
        run.ContactByBranch[branch.Id] = result;

        return result;
    }

    /// <summary>
    /// The address the branch sync keeps in step with the branch's Odoo contact; 0 when none is recorded.
    /// </summary>
    protected async Task<int> GetMaintainedAddressIdAsync(SendRun run, Branch branch)
    {
        if (run.MaintainedAddressByBranch.TryGetValue(branch.Id, out var known))
            return known;

        var addressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);
        run.MaintainedAddressByBranch[branch.Id] = addressId;

        return addressId;
    }

    /// <summary>
    /// The Odoo exchange-fee product, looked up once per run. A lookup that fails throws, and is asked again by the
    /// next order: a failure is never taken for "no such product".
    /// </summary>
    protected async Task<int?> GetFeeProductIdAsync(SendRun run)
    {
        if (!run.FeeProductChecked)
        {
            run.FeeProductId = string.IsNullOrWhiteSpace(_settings.ExchangeFeeProductCode)
                ? null
                : await _odooApiService.GetProductVariantIdByCodeAsync(_settings.ExchangeFeeProductCode.Trim());
            run.FeeProductChecked = true;
        }

        return run.FeeProductId;
    }

    /// <summary>
    /// The contract version Odoo answers by, asked once per run with an order number no order has. A failure to ask
    /// reads as no version: only orders to the branch itself go.
    /// </summary>
    protected async Task<int?> GetContractVersionAsync(SendRun run, int logEventId, int odooStoreId)
    {
        if (run.ContractChecked)
            return run.ContractVersion;

        run.ContractChecked = true;
        try
        {
            var status = JsonSerializer.Deserialize<OdooOrderStatusResponse>(
                await _odooApiService.GetOrderStatusAsync(odooStoreId, ContractCheckOrderNumber), JsonOptions);
            run.ContractVersion = status?.ContractVersion;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"Could not ask Odoo for its contract version: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Order");
        }

        if (run.ContractVersion is null)
            await _odooLog.InformationAsync("Odoo reports no contract version: only orders delivered to the branch itself are sent.",
                logEventId, entityType: "Order");

        return run.ContractVersion;
    }

    #endregion

    #region Building

    /// <summary>
    /// A delivery address as Odoo takes it: exactly as the order's copy holds it.
    /// </summary>
    protected async Task<OdooImportAddress> BuildAddressAsync(int? addressId, string key, ICollection<string> reasons)
    {
        if (addressId is not int id || await _addressService.GetAddressByIdAsync(id) is not Address address)
        {
            reasons.Add($"Destination {key} has no delivery address.");
            return null;
        }

        var country = address.CountryId is int countryId ? await _countryService.GetCountryByIdAsync(countryId) : null;
        if (string.IsNullOrWhiteSpace(country?.TwoLetterIsoCode))
            reasons.Add($"The delivery address of destination {key} has no country.");

        var state = address.StateProvinceId is int stateId ? await _stateProvinceService.GetStateProvinceByIdAsync(stateId) : null;
        var name = string.Join(" ", new[] { address.FirstName, address.LastName }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));

        return new OdooImportAddress
        {
            Name = OdooOrderPayloadRules.Optional(name) ?? OdooOrderPayloadRules.Optional(address.Company),
            Company = OdooOrderPayloadRules.Optional(address.Company),
            Street = OdooOrderPayloadRules.Optional(address.Address1),
            Street2 = OdooOrderPayloadRules.Optional(address.Address2),
            City = OdooOrderPayloadRules.Optional(address.City),
            Zip = OdooOrderPayloadRules.Optional(address.ZipPostalCode),
            StateCode = OdooOrderPayloadRules.Optional(state?.Abbreviation),
            CountryCode = OdooOrderPayloadRules.Optional(country?.TwoLetterIsoCode)?.ToUpperInvariant(),
            Phone = OdooOrderPayloadRules.Optional(address.PhoneNumber),
            Email = OdooOrderPayloadRules.Optional(address.Email)
        };
    }

    /// <summary>
    /// The destinations of a packname order, one per delivery address, and the destination of each packname. The
    /// rows of the packnames that chose the same address share one copy of it (placement copies an address once per
    /// order), so grouping by the copy groups by address.
    /// </summary>
    protected async Task<Dictionary<int, string>> AddPackNameDestinationsAsync(SendRun run, Order order, BuiltOrder built,
        IReadOnlyDictionary<int, PackNameOrderItem> snapshots)
    {
        var destinationByPackName = new Dictionary<int, string>();
        var shippings = (await _cwOrderService.GetOrderShippingAsync(order.Id)).Where(shipping => shipping.PackNameId != null).ToList();

        // Who each packname is, and its branch, as they were at placement
        var packNames = snapshots.Values.GroupBy(snapshot => snapshot.PackNameId).ToDictionary(group => group.Key, group => group.First());

        foreach (var group in shippings.GroupBy(shipping => OdooOrderPayloadRules.DestinationKey(shipping.PickupInStore, shipping.ShippingAddressId)))
        {
            var key = group.Key;
            var rows = group.ToList();
            foreach (var row in rows)
                destinationByPackName[row.PackNameId.Value] = key;

            if (rows[0].PickupInStore)
            {
                built.HoldReasons.Add($"Destination {key} is collected in store, which Odoo takes on plain orders only.");
                continue;
            }

            var kinds = new List<string>();
            foreach (var row in rows)
            {
                var maintained = packNames.TryGetValue(row.PackNameId.Value, out var snapshot)
                    && await _branchService.GetBranchByIdAsync(snapshot.BranchId) is Branch branch
                    ? await GetMaintainedAddressIdAsync(run, branch)
                    : 0;
                kinds.Add(OdooOrderPayloadRules.PackNameKind(row.DeliveryAddressSource, row.SourceAddressId, maintained));
            }

            if (kinds.Any(kind => kind == null))
            {
                built.HoldReasons.Add($"Where the address of destination {key} came from is not recorded.");
                continue;
            }

            if (kinds.Distinct().Count() > 1)
            {
                built.HoldReasons.Add($"The packnames of destination {key} chose its address from different places ({string.Join(", ", kinds.Distinct())}).");
                continue;
            }

            var kind = kinds[0];
            var withRef = kind is OdooOrderPayloadRules.KindPackName or OdooOrderPayloadRules.KindPackNameCustomer;
            var methods = rows.Select(row => row.ShippingMethod).Where(method => !string.IsNullOrWhiteSpace(method)).Distinct().ToList();

            built.Payload.Destinations.Add(new OdooImportDestination
            {
                Key = key,
                Kind = kind,
                PackNames = rows.Select(row => row.PackNameId.Value).Distinct()
                    .Where(packNames.ContainsKey)
                    .Select(packNameId => new OdooImportPackName
                    {
                        Ref = withRef ? $"PN-{packNameId}" : null,
                        Name = packNames[packNameId].PackName
                    })
                    .ToList(),
                Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(rows[0].ShippingAddressId, key, built.HoldReasons),
                Shipping = new OdooImportShipping
                {
                    Method = methods.Count > 0 ? string.Join(", ", methods) : null,
                    Charge = OdooOrderPayloadRules.Money(rows.Sum(row => row.ShippingExclTax))
                }
            });
        }

        return destinationByPackName;
    }

    /// <summary>
    /// The one destination of a plain order: collected (P), its branch's own address (A), or the customer's own
    /// address (E), which waits until Odoo confirms it takes it.
    /// </summary>
    protected async Task<string> AddPlainDestinationAsync(SendRun run, Order order, Branch branch, BuiltOrder built)
    {
        var key = OdooOrderPayloadRules.DestinationKey(order.PickupInStore, order.ShippingAddressId);

        if (order.PickupInStore)
        {
            built.Payload.Destinations.Add(new OdooImportDestination { Key = key, Kind = OdooOrderPayloadRules.KindPickup });
            return key;
        }

        var address = order.ShippingAddressId is int addressId ? await _addressService.GetAddressByIdAsync(addressId) : null;
        if (address == null)
        {
            built.HoldReasons.Add("The order has no shipping address.");
            return key;
        }

        var maintained = branch == null ? null : await _addressService.GetAddressByIdAsync(await GetMaintainedAddressIdAsync(run, branch));
        var kind = maintained != null && OdooOrderPayloadRules.SamePlace(address.Address1, maintained.Address1, address.Address2,
            maintained.Address2, address.City, maintained.City, address.ZipPostalCode, maintained.ZipPostalCode,
            address.CountryId, maintained.CountryId)
            ? OdooOrderPayloadRules.KindBranch
            : OdooOrderPayloadRules.KindCustomer;

        if (kind == OdooOrderPayloadRules.KindCustomer)
            built.HoldReasons.Add("The order goes to the customer's own address (kind E), which Odoo has not confirmed it takes yet.");

        built.Payload.Destinations.Add(new OdooImportDestination
        {
            Key = key,
            Kind = kind,
            Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(address.Id, key, built.HoldReasons),
            Shipping = new OdooImportShipping
            {
                Method = OdooOrderPayloadRules.Optional(order.ShippingMethod),
                Charge = OdooOrderPayloadRules.Money(order.OrderShippingExclTax)
            }
        });

        return key;
    }

    /// <summary>
    /// The text of a line's print name: its value of the print name attribute; null when it has none.
    /// </summary>
    protected async Task<string> GetPrintNameAsync(string attributesXml)
    {
        if (_settings.PrintNameProductAttributeId <= 0 || string.IsNullOrEmpty(attributesXml))
            return null;

        var mapping = (await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml))
            .FirstOrDefault(mapping => mapping.ProductAttributeId == _settings.PrintNameProductAttributeId);

        return mapping == null ? null : OdooOrderPayloadRules.Optional(_productAttributeParser.ParseValues(attributesXml, mapping.Id).FirstOrDefault());
    }

    /// <summary>
    /// The note Odoo shows on the order's sales orders. Nothing in it is invoiced.
    /// </summary>
    /// <remarks>
    /// Each destination's shipping charge is also written here: an Odoo without the destinations contract ignores
    /// <c>destinations</c>, and with it the charge, so the note is then the only place it shows.
    /// </remarks>
    protected async Task<string> BuildNoteAsync(Order order, IList<string> originalOrderNumbers, IList<OdooImportDestination> destinations)
    {
        static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

        var lines = new List<string>
        {
            $"nop order {order.CustomOrderNumber}, placed {order.CreatedOnUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC."
        };

        if (await _customerService.GetCustomerByIdAsync(order.CustomerId) is { } customer)
        {
            var who = string.Join(", ", new[] { await _customerService.GetCustomerFullNameAsync(customer), customer.Email }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            if (who.Length > 0)
                lines.Add($"Placed by {who}.");
        }

        if (originalOrderNumbers.Count > 0)
            lines.Add($"Exchange replacement for order {string.Join(", ", originalOrderNumbers)}.");

        if (await _cwOrderService.GetOrderSettlementAsync(order.Id) is { } settlement)
        {
            if (settlement.SubsidyStockAmount > 0)
                lines.Add($"Subsidy paid {Money(settlement.SubsidyStockAmount)} of the goods (incl. tax).");
            if (settlement.SubsidyShippingAmount > 0)
                lines.Add($"Subsidy paid {Money(settlement.SubsidyShippingAmount)} of the shipping (incl. tax).");
            if (settlement.CreditNoteAmount > 0)
                lines.Add($"Store credit paid {Money(settlement.CreditNoteAmount)} (incl. tax).");
        }

        foreach (var destination in destinations.Where(destination => destination.Shipping != null))
            lines.Add($"Shipping charged in nop for {destination.Key}: {Money(destination.Shipping.Charge)} excl. tax"
                + (string.IsNullOrWhiteSpace(destination.Shipping.Method) ? "." : $" ({destination.Shipping.Method})."));

        if (order.OrderSubTotalDiscountExclTax > 0)
            lines.Add($"Subtotal discount {Money(order.OrderSubTotalDiscountExclTax)} (excl. tax).");

        if (order.OrderDiscount > 0)
            lines.Add($"Order discount {Money(order.OrderDiscount)}.");

        var method = string.IsNullOrWhiteSpace(order.PaymentMethodSystemName) ? string.Empty : $" ({order.PaymentMethodSystemName})";
        lines.Add(order.PaymentStatus == PaymentStatus.Paid ? $"Paid in nop{method}." : $"On account{method}.");

        return string.Join("\n", lines);
    }

    /// <summary>
    /// The order as Odoo takes it, and every reason it cannot go yet.
    /// </summary>
    protected async Task<BuiltOrder> BuildAsync(SendRun run, Order order)
    {
        var built = new BuiltOrder { Payload = new OdooImportPayload { OrderNumber = order.CustomOrderNumber } };

        if (run.OdooStoreByNopStore.TryGetValue(order.StoreId, out var odooStoreId))
            built.Payload.StoreId = odooStoreId;
        else
            built.HoldReasons.Add("The order's store is not linked to an Odoo store: run the store sync.");

        var items = await _orderService.GetOrderItemsAsync(order.Id);

        // Who each line is for, its branch and PO number, as they were at placement
        var snapshots = new Dictionary<int, PackNameOrderItem>();
        foreach (var item in items)
            if (await _cwOrderService.GetPackNameOrderItemAsync(item.Id) is { } snapshot)
                snapshots[item.Id] = snapshot;

        // A plain order goes to the ordering customer's own branch, not to the branch above it
        Branch customerBranch = null;
        Dictionary<int, string> destinationByPackName = null;
        string plainDestination = null;

        if (await _cwOrderService.IsPackNameOrderAsync(order.Id))
            destinationByPackName = await AddPackNameDestinationsAsync(run, order, built, snapshots);
        else
        {
            customerBranch = await _branchService.GetBranchByCustomerIdAsync(order.CustomerId);
            if (customerBranch == null)
                built.HoldReasons.Add("The customer is in no branch, so there is no Odoo branch to send the order to.");

            plainDestination = await AddPlainDestinationAsync(run, order, customerBranch, built);
        }

        foreach (var item in items)
        {
            var product = await _productService.GetProductByIdAsync(item.ProductId);
            var variantId = product == null ? null : await ResolveVariantIdAsync(product, item.AttributesXml);
            if (variantId == null)
                built.HoldReasons.Add($"'{product?.Name ?? $"Product {item.ProductId}"}' is not linked to an Odoo product variant.");

            snapshots.TryGetValue(item.Id, out var snapshot);

            string destination;
            Branch branch;
            if (destinationByPackName != null)
            {
                if (snapshot == null || !destinationByPackName.TryGetValue(snapshot.PackNameId, out destination))
                {
                    built.HoldReasons.Add($"Order line {item.Id} belongs to no packname destination.");
                    continue;
                }

                branch = await _branchService.GetBranchByIdAsync(snapshot.BranchId);
                if (branch == null)
                    built.HoldReasons.Add($"The branch of packname '{snapshot.PackName}' no longer exists.");
            }
            else
            {
                destination = plainDestination;
                branch = customerBranch;
            }

            int? contactId = null;
            if (branch != null)
            {
                var (id, reason) = await ResolveBranchContactAsync(run, branch);
                contactId = id;
                if (reason != null)
                    built.HoldReasons.Add(reason);
            }

            built.Payload.Lines.Add(new OdooImportLine
            {
                LineId = item.Id,
                ProductId = variantId ?? 0,
                Quantity = item.Quantity,
                BranchId = contactId ?? 0,
                Destination = destination,
                PackName = OdooOrderPayloadRules.Optional(snapshot?.PackName),
                Department = OdooOrderPayloadRules.Optional(snapshot?.Department),
                PrintName = await GetPrintNameAsync(item.AttributesXml),
                PoNumber = OdooOrderPayloadRules.Optional(snapshot?.POEntry),
                CostCentre = OdooOrderPayloadRules.Optional(snapshot?.CostCenter),
                UnitPrice = OdooOrderPayloadRules.UnitPrice(item.PriceExclTax, item.Quantity)
            });
        }

        if (items.Count == 0)
            built.HoldReasons.Add("The order has no lines.");

        // An exchange replacement: its fees go as lines on the exchange-fee product, with the first line's branch
        var returnItems = await _exchangeService.GetReturnRequestItemsForOrderItemsAsync(items.Select(item => item.Id).ToArray());
        var originalOrderNumbers = new List<string>();
        if (returnItems.Count > 0)
        {
            foreach (var returnedItemId in returnItems.Select(returnItem => returnItem.ReturnedOrderItemId).Distinct())
                if (await _orderService.GetOrderItemByIdAsync(returnedItemId) is { } returnedItem
                    && await _orderService.GetOrderByIdAsync(returnedItem.OrderId) is { } original
                    && !originalOrderNumbers.Contains(original.CustomOrderNumber))
                    originalOrderNumbers.Add(original.CustomOrderNumber);

            var first = built.Payload.Lines.FirstOrDefault();
            foreach (var (feeType, amount) in await _exchangeService.GetExchangeFeesAmountsAsync(order))
            {
                if (amount <= 0)
                    continue;

                if (await GetFeeProductIdAsync(run) is not int feeProductId)
                {
                    built.HoldReasons.Add("The order has exchange fees, but no exchange-fee product is set on the Odoo Settings page, or Odoo has no product with its code.");
                    break;
                }

                if (first != null)
                    built.Payload.Lines.Add(new OdooImportLine
                    {
                        ProductId = feeProductId,
                        Quantity = 1,
                        BranchId = first.BranchId,
                        Destination = first.Destination,
                        UnitPrice = OdooOrderPayloadRules.Money(amount)
                    });
            }
        }

        built.Payload.Note = await BuildNoteAsync(order, originalOrderNumbers, built.Payload.Destinations);

        return built;
    }

    #endregion

    #region Sending

    /// <summary>
    /// Saves a send row, inserting it the first time.
    /// </summary>
    protected async Task SaveSendAsync(OdooOrderSend send)
    {
        send.UpdatedOnUtc = DateTime.UtcNow;

        if (send.Id == 0)
            await _sendRepository.InsertAsync(send, false);
        else
            await _sendRepository.UpdateAsync(send, false);
    }

    /// <summary>
    /// Keeps a status answer on the row: the JSON as Odoo sent it, what it says, and when to read it next.
    /// </summary>
    protected static void ApplyStatus(OdooOrderSend send, OdooOrderStatusResponse status, string json, DateTime nowUtc)
    {
        var (progress, names) = OdooOrderPayloadRules.Summarise(status);

        send.StatusJson = json;
        send.StatusReadOnUtc = nowUtc;
        send.Progress = progress;
        send.OdooOrderNames = names.Length > 400 ? names[..400] : names;

        var done = progress is OdooOrderProgress.Invoiced or OdooOrderProgress.Cancelled;
        send.DoneOnUtc = done ? send.DoneOnUtc ?? nowUtc : null;
        send.NextStatusReadOnUtc = OdooOrderPayloadRules.NextStatusRead(progress, send.DoneOnUtc, nowUtc);
    }

    /// <summary>
    /// Keeps a status answer, or, when it cannot be read, keeps the JSON and reads it again later: an answer Odoo gave
    /// is never taken for a failed send.
    /// </summary>
    /// <returns>Whether the answer could be read.</returns>
    protected async Task<bool> TryApplyStatusAsync(int? logEventId, OdooOrderSend send, string json, DateTime nowUtc)
    {
        try
        {
            ApplyStatus(send, JsonSerializer.Deserialize<OdooOrderStatusResponse>(json, JsonOptions), json, nowUtc);
            return true;
        }
        catch (JsonException ex)
        {
            send.StatusJson = json;
            send.StatusReadOnUtc = nowUtc;
            send.NextStatusReadOnUtc = nowUtc.AddMinutes(30);

            if (logEventId is int eventId)
                await _odooLog.WarningAsync($"Order {send.NopOrderId}: Odoo's status answer could not be read: {ex.Message}",
                    eventId, fullMessage: json, entityType: "Order", nopEntityId: send.NopOrderId);

            return false;
        }
    }

    /// <summary>
    /// Holds an order with its reason, to be checked again later (sooner while the hold is new). A scheduled run logs
    /// the reason only when it is new, so an order that stays held does not fill the log; a send from the Orders page
    /// always says why.
    /// </summary>
    protected async Task HoldAsync(SendRun run, int logEventId, Order order, OdooOrderSend send, string reason)
    {
        var known = send.State == OdooOrderSendState.Held && send.Message == reason;
        var now = DateTime.UtcNow;

        send.State = OdooOrderSendState.Held;
        send.Message = reason;
        send.NextAttemptOnUtc = now.Add(OdooOrderPayloadRules.HeldRecheck(now - send.CreatedOnUtc));
        await SaveSendAsync(send);

        if (!known || !run.Scheduled)
            await _odooLog.WarningAsync($"Order {order.CustomOrderNumber} held: {reason}", logEventId, entityType: "Order", nopEntityId: order.Id);
    }

    /// <summary>
    /// Marks a send failed, to be tried again on the retry schedule.
    /// </summary>
    protected async Task FailAsync(int logEventId, Order order, OdooOrderSend send, Exception ex, DateTime nowUtc)
    {
        send.State = OdooOrderSendState.Failed;
        send.Message = ex.Message;
        send.NextAttemptOnUtc = nowUtc.Add(OdooOrderPayloadRules.RetryDelay(send.Attempts));
        await SaveSendAsync(send);

        await _odooLog.ErrorAsync($"Order {order.CustomOrderNumber} not sent, tried again later: {ex.Message}",
            logEventId, fullMessage: ex.ToString(), entityType: "Order", nopEntityId: order.Id);
    }

    /// <summary>
    /// Sends one order, unless Odoo already took it.
    /// </summary>
    /// <returns>Created when Odoo took it, Skipped otherwise.</returns>
    /// <remarks>Private: <see cref="SyncOutcome"/> is internal to the plugin.</remarks>
    private async Task<SyncOutcome> SendOrderAsync(SendRun run, int logEventId, Order order)
    {
        if (order.Deleted || order.OrderStatus == OrderStatus.Cancelled)
        {
            await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} is deleted or cancelled in nop; not sent.",
                logEventId, entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }

        var send = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == order.Id)
            ?? new OdooOrderSend { NopOrderId = order.Id, StoreId = order.StoreId, CreatedOnUtc = DateTime.UtcNow };

        if (send.State == OdooOrderSendState.Sent)
        {
            await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} is already in Odoo ({send.OdooOrderNames}).",
                logEventId, entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }

        // nop writes an order in steps with no transaction: its number, lines, snapshots and approval hold come after
        // the order row. An order caught part-way would go without them, and Odoo would then keep it as it was.
        if (!OdooOrderPayloadRules.IsPlacementDone(order.CustomOrderNumber, order.CreatedOnUtc, DateTime.UtcNow))
        {
            await HoldAsync(run, logEventId, order, send, "The order was placed moments ago; it is sent once its placement has finished.");
            return SyncOutcome.Skipped;
        }

        // The order is not placed for the warehouse while it waits for an approver
        if (await _orderApprovalService.IsOrderHeldAsync(order.Id))
        {
            await HoldAsync(run, logEventId, order, send, "The order is held for approval.");
            return SyncOutcome.Skipped;
        }

        if (order.PaymentStatus != PaymentStatus.Paid && !OdooOrderPayloadRules.IsListed(_settings.OnAccountPaymentMethods, order.PaymentMethodSystemName))
        {
            await HoldAsync(run, logEventId, order, send, "The order is not paid, and its payment method is not one of the on-account methods on the Odoo Settings page.");
            return SyncOutcome.Skipped;
        }

        BuiltOrder built;
        int? contractVersion = null;
        try
        {
            built = await BuildAsync(run, order);
            if (built.HoldReasons.Count == 0 && !built.OnlyBranchDestinations)
                contractVersion = await GetContractVersionAsync(run, logEventId, built.Payload.StoreId);
        }
        catch (Exception ex)
        {
            // A lookup in nop or Odoo failed: the order is tried again on the retry schedule, not every run
            send.Attempts++;
            send.LastAttemptOnUtc = DateTime.UtcNow;
            await FailAsync(logEventId, order, send, ex, DateTime.UtcNow);
            return SyncOutcome.Skipped;
        }

        if (built.HoldReasons.Count > 0)
        {
            await HoldAsync(run, logEventId, order, send, string.Join(" ", built.HoldReasons.Distinct()));
            return SyncOutcome.Skipped;
        }

        if (!built.OnlyBranchDestinations && !(contractVersion >= OdooOrderPayloadRules.ContractVersionWithDestinations))
        {
            await HoldAsync(run, logEventId, order, send,
                $"Odoo does not report contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}, so only orders delivered to the branch itself are sent.");
            return SyncOutcome.Skipped;
        }

        var now = DateTime.UtcNow;
        send.Attempts++;
        send.LastAttemptOnUtc = now;

        string json;
        try
        {
            json = await _odooApiService.ImportOrderAsync(built.Payload);
        }
        catch (OdooApiException ex) when (OdooOrderPayloadRules.IsRefusal(ex.HttpStatus))
        {
            send.State = OdooOrderSendState.Refused;
            send.Message = ex.Message;
            send.NextAttemptOnUtc = null;
            await SaveSendAsync(send);

            await _odooLog.ErrorAsync($"Order {order.CustomOrderNumber} refused by Odoo: {ex.Message}",
                logEventId, fullMessage: JsonSerializer.Serialize(built.Payload), entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }
        catch (Exception ex)
        {
            await FailAsync(logEventId, order, send, ex, now);
            return SyncOutcome.Skipped;
        }

        // Odoo took the order: it is sent, whatever its answer turns out to hold
        send.State = OdooOrderSendState.Sent;
        send.Message = null;
        send.NextAttemptOnUtc = null;
        send.SentOnUtc ??= now;
        await TryApplyStatusAsync(logEventId, send, json, now);
        await SaveSendAsync(send);

        await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} → Odoo {send.OdooOrderNames}.",
            logEventId, entityType: "Order", nopEntityId: order.Id);

        return SyncOutcome.Created;
    }

    /// <summary>
    /// Reads one sent order's status and keeps it. An order Odoo no longer has is not sent again on its own: it is
    /// refused, for an admin to send again from the Orders page if it should be there.
    /// </summary>
    /// <returns>Whether the status was read, and what happened.</returns>
    protected async Task<(bool Read, string Message)> ReadStatusAsync(SendRun run, int? logEventId, OdooOrderSend send)
    {
        var now = DateTime.UtcNow;
        var order = await _orderService.GetOrderByIdAsync(send.NopOrderId);

        if (order == null || !run.OdooStoreByNopStore.TryGetValue(order.StoreId, out var odooStoreId))
        {
            send.NextStatusReadOnUtc = null;
            await SaveSendAsync(send);
            return (false, "The order no longer exists, or its store is not linked to an Odoo store; its status is no longer read.");
        }

        string json;
        try
        {
            json = await _odooApiService.GetOrderStatusAsync(odooStoreId, order.CustomOrderNumber);
        }
        catch (Exception ex)
        {
            send.NextStatusReadOnUtc = now.AddMinutes(30);
            await SaveSendAsync(send);
            return (false, $"The status could not be read: {ex.Message}");
        }

        if (!await TryApplyStatusAsync(logEventId, send, json, now))
        {
            await SaveSendAsync(send);
            return (false, "Odoo's status answer could not be read; it is read again later.");
        }

        if (JsonSerializer.Deserialize<OdooOrderStatusResponse>(json, JsonOptions)?.Found != true)
        {
            // Cancelled and deleted in Odoo on purpose, or the store now points at another Odoo store
            send.State = OdooOrderSendState.Refused;
            send.Message = "Odoo no longer has the order (deleted there, or the store is now linked to another Odoo store). Send it again from the Orders page if it should be in Odoo.";
            send.NextAttemptOnUtc = null;
            send.NextStatusReadOnUtc = null;
            await SaveSendAsync(send);
            return (false, send.Message);
        }

        await SaveSendAsync(send);
        return (true, $"Status read: {send.Progress} ({send.OdooOrderNames}).");
    }

    /// <summary>
    /// A run's lookups: the Odoo store of each nop store.
    /// </summary>
    protected async Task<SendRun> StartRunAsync(bool scheduled) => new()
    {
        Scheduled = scheduled,
        OdooStoreByNopStore = (await _storeMapService.GetNopStoreIdLookupAsync())
            .ToDictionary(pair => pair.Value, pair => pair.Key)
    };

    /// <summary>
    /// The orders a scheduled run sends, oldest first: placed since the automatic send's start and long enough ago for
    /// their placement to have finished, live, paid or on account. Orders never tried and failed sends that are due
    /// come first; held orders that are due fill what is left, so orders that stay held never crowd new ones out.
    /// </summary>
    protected async Task<IList<int>> GetDueOrderIdsAsync(DateTime nowUtc)
    {
        if (_settings.SendOrdersFromUtc is not DateTime fromUtc)
            return new List<int>();

        var placedBefore = nowUtc - OdooOrderPayloadRules.PlacementSettle;
        var held = (int)OdooOrderSendState.Held;
        var failed = (int)OdooOrderSendState.Failed;
        var paid = (int)PaymentStatus.Paid;
        var cancelled = (int)OrderStatus.Cancelled;
        var onAccount = (_settings.OnAccountPaymentMethods ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var sends = _sendRepository.Table;

        var mayGo = _orderRepository.Table
            .Where(order => !order.Deleted && order.OrderStatusId != cancelled
                && order.CreatedOnUtc >= fromUtc && order.CreatedOnUtc <= placedBefore
                && (order.PaymentStatusId == paid || onAccount.Contains(order.PaymentMethodSystemName)));

        var ids = await mayGo
            .Where(order => !sends.Any(send => send.NopOrderId == order.Id)
                || sends.Any(send => send.NopOrderId == order.Id && send.StateId == failed && send.NextAttemptOnUtc <= nowUtc))
            .OrderBy(order => order.CreatedOnUtc)
            .Select(order => order.Id)
            .Take(ScheduledBatchSize)
            .ToListAsync();

        if (ids.Count < ScheduledBatchSize)
            ids.AddRange(await mayGo
                .Where(order => sends.Any(send => send.NopOrderId == order.Id && send.StateId == held && send.NextAttemptOnUtc <= nowUtc))
                .OrderBy(order => order.CreatedOnUtc)
                .Select(order => order.Id)
                .Take(ScheduledBatchSize - ids.Count)
                .ToListAsync());

        return ids;
    }

    /// <summary>
    /// Sends the given orders. A scheduled run stops starting new ones when its time is up, so it finishes before
    /// nop's task request gives up on it; the orders left go on the next run.
    /// </summary>
    /// <remarks>Private: <see cref="SyncTally"/> is internal to the plugin.</remarks>
    private async Task<OrderSyncResult> SendOrdersAsync(SendRun run, int logEventId, IReadOnlyList<int> orderIds, DateTime? stopAtUtc)
    {
        var tally = new SyncTally();

        foreach (var orderId in (orderIds ?? Array.Empty<int>()).Distinct())
        {
            if (stopAtUtc is DateTime stop && DateTime.UtcNow >= stop)
                break;

            var outcome = SyncOutcome.Skipped;
            try
            {
                var order = await _orderService.GetOrderByIdAsync(orderId);
                if (order == null)
                    await _odooLog.WarningAsync($"Order {orderId} does not exist.", logEventId, entityType: "Order", nopEntityId: orderId);
                else
                    outcome = await SendOrderAsync(run, logEventId, order);
            }
            catch (Exception ex)
            {
                await _odooLog.ErrorAsync($"Order {orderId} could not be sent: {ex.Message}",
                    logEventId, fullMessage: ex.ToString(), entityType: "Order", nopEntityId: orderId);
            }
            finally
            {
                tally.Add(outcome);
            }
        }

        return new OrderSyncResult(tally.Created, tally.Updated, tally.Skipped);
    }

    #endregion

    #region Listing

    /// <summary>
    /// The orders the Orders page lists with these filters: every order not deleted, and a deleted one Odoo took
    /// and has not cancelled (it has to be cancelled there by hand).
    /// </summary>
    protected IQueryable<Order> FilterOrders(int storeId, DateTime? createdFromUtc, DateTime? createdToUtc,
        OdooOrderSyncFilter syncFilter, int paymentStatusId)
    {
        var held = (int)OdooOrderSendState.Held;
        var failed = (int)OdooOrderSendState.Failed;
        var refused = (int)OdooOrderSendState.Refused;
        var sent = (int)OdooOrderSendState.Sent;
        var cancelledInOdoo = (int)OdooOrderProgress.Cancelled;
        var orderCancelled = (int)OrderStatus.Cancelled;

        var sends = _sendRepository.Table;
        var query = _orderRepository.Table.Where(order => !order.Deleted
            || sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent && send.ProgressId != cancelledInOdoo));

        if (storeId > 0)
            query = query.Where(order => order.StoreId == storeId);
        if (createdFromUtc.HasValue)
            query = query.Where(order => order.CreatedOnUtc >= createdFromUtc.Value);
        if (createdToUtc.HasValue)
            query = query.Where(order => order.CreatedOnUtc < createdToUtc.Value);
        if (paymentStatusId > 0)
            query = query.Where(order => order.PaymentStatusId == paymentStatusId);

        // Not sent, sent and needs attention are about live orders; a cancelled or deleted order reads as "to
        // cancel in Odoo", "cancelled in Odoo" or "not sent (cancelled)", and only All lists the last two
        return syncFilter switch
        {
            OdooOrderSyncFilter.NotSent => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && !sends.Any(send => send.NopOrderId == order.Id)),
            OdooOrderSyncFilter.Sent => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent)),
            OdooOrderSyncFilter.NeedsAttention => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && sends.Any(send => send.NopOrderId == order.Id && (send.StateId == held || send.StateId == failed || send.StateId == refused))),
            OdooOrderSyncFilter.ToCancel => query.Where(order => (order.Deleted || order.OrderStatusId == orderCancelled)
                && sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent && send.ProgressId != cancelledInOdoo)),
            _ => query
        };
    }

    #endregion

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<IPagedList<Order>> SearchOrdersAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0,
        int pageIndex = 0, int pageSize = int.MaxValue)
    {
        return await FilterOrders(storeId, createdFromUtc, createdToUtc, syncFilter, paymentStatusId)
            .OrderByDescending(order => order.CreatedOnUtc)
            .ToPagedListAsync(pageIndex, pageSize);
    }

    /// <inheritdoc />
    public async Task<IList<int>> GetSendableOrderIdsAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0)
    {
        var sent = (int)OdooOrderSendState.Sent;
        var orderCancelled = (int)OrderStatus.Cancelled;
        var sends = _sendRepository.Table;

        return await FilterOrders(storeId, createdFromUtc, createdToUtc, syncFilter, paymentStatusId)
            .Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && !sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent))
            .OrderBy(order => order.CreatedOnUtc)
            .Select(order => order.Id)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<IList<OdooOrderSend>> GetSendsAsync(IList<int> orderIds)
    {
        if (orderIds == null || orderIds.Count == 0)
            return new List<OdooOrderSend>();

        return await _sendRepository.Table.Where(send => orderIds.Contains(send.NopOrderId)).ToListAsync();
    }

    /// <inheritdoc />
    public async Task<OrderSyncResult> SendOrdersAsync(int logEventId, IReadOnlyList<int> orderIds) =>
        await SendOrdersAsync(await StartRunAsync(scheduled: false), logEventId, orderIds, stopAtUtc: null);

    /// <inheritdoc />
    public async Task<string> RefreshStatusAsync(int orderId)
    {
        var send = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == orderId);
        if (send?.State != OdooOrderSendState.Sent)
            return "Odoo has not taken the order, so it has no status to read.";

        return (await ReadStatusAsync(await StartRunAsync(scheduled: false), null, send)).Message;
    }

    /// <inheritdoc />
    public async Task RunScheduledAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.OdooUrl) || string.IsNullOrWhiteSpace(_settings.ApiKey))
            return;

        var now = DateTime.UtcNow;
        var sent = (int)OdooOrderSendState.Sent;

        var orderIds = _settings.SendOrdersAutomatically ? await GetDueOrderIdsAsync(now) : new List<int>();
        var dueReads = await _sendRepository.Table
            .Where(send => send.StateId == sent && send.NextStatusReadOnUtc != null && send.NextStatusReadOnUtc <= now)
            .OrderBy(send => send.NextStatusReadOnUtc)
            .Take(ScheduledBatchSize)
            .ToListAsync();

        // A run with nothing to do leaves no trace in the sync log
        if (orderIds.Count == 0 && dueReads.Count == 0)
            return;

        // Finish well before nop's task request gives up: what is left goes on the next run
        var stopAt = now.Add(ScheduledRunBudget);
        var logEvent = await _odooLog.CreateLogEventAsync("Order Send (scheduled)", SyncEventType.OrderSend);
        var run = await StartRunAsync(scheduled: true);
        var sendResult = new OrderSyncResult(0, 0, 0);
        int read = 0, notRead = 0;

        try
        {
            if (orderIds.Count > 0)
                sendResult = await SendOrdersAsync(run, logEvent.Id, orderIds.ToList(), stopAt);

            foreach (var send in dueReads)
            {
                if (DateTime.UtcNow >= stopAt)
                    break;

                var (ok, message) = await ReadStatusAsync(run, logEvent.Id, send);
                if (ok)
                    read++;
                else
                {
                    notRead++;
                    await _odooLog.WarningAsync($"Order {send.NopOrderId}: {message}", logEvent.Id, entityType: "Order", nopEntityId: send.NopOrderId);
                }
            }
        }
        finally
        {
            await _odooLog.CompleteLogEventAsync(logEvent.Id, sendResult.Created, sendResult.Updated + read,
                sendResult.Skipped + notRead, sendResult.Processed + read + notRead);
        }
    }

    #endregion
}
```

### Change 24 — `Plugins/Nop.Plugin.Integration.Odoo/Services/SendOdooOrdersTask.cs`

**24. ADD FILE (65 lines)**

```csharp
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Services.ScheduleTasks;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The scheduled task that sends the orders that may go and reads the statuses that are due
/// (<see cref="IOrderSyncService.RunScheduledAsync"/>).
/// </summary>
/// <remarks>
/// Installed by the plugin's install and update, removed by its uninstall; nop finds it by <see cref="TypeName"/>.
/// It runs only while no order send is queued or running from the Orders page, so the two never send the same order
/// at once.
/// </remarks>
public class SendOdooOrdersTask : IScheduleTask
{
    #region Fields

    /// <summary>The task's name in nop's schedule.</summary>
    public const string TaskName = "Odoo: send orders and read their status";

    /// <summary>The type name nop finds the task by.</summary>
    public const string TypeName = "Nop.Plugin.Integration.Odoo.Services.SendOdooOrdersTask, Nop.Plugin.Integration.Odoo";

    /// <summary>Every five minutes.</summary>
    public const int Seconds = 300;

    protected readonly IOdooSyncQueue _syncQueue;
    protected readonly IOrderSyncService _orderSyncService;

    #endregion

    #region Ctor

    public SendOdooOrdersTask(IOdooSyncQueue syncQueue, IOrderSyncService orderSyncService)
    {
        _syncQueue = syncQueue;
        _orderSyncService = orderSyncService;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Executes the task
    /// </summary>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task ExecuteAsync()
    {
        if (!_syncQueue.TryClaim(SyncEventType.OrderSend))
            return;

        try
        {
            await _orderSyncService.RunScheduledAsync();
        }
        finally
        {
            _syncQueue.SetSyncCompleted(SyncEventType.OrderSend);
        }
    }

    #endregion
}
```

### Change 25 — `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncBackgroundService.cs`

**25a. REPLACE**

**FIND (lines 123–132)**

```csharp

                case SyncEventType.OrderSend:
                case SyncEventType.OrderCancel:
                    var orderSyncService = scope.ServiceProvider.GetRequiredService<IOrderSyncService>();
                    var orderIds = request.EntityIds ?? Array.Empty<int>();
                    var orderResult = request.SyncType == SyncEventType.OrderSend
                        ? await orderSyncService.SendOrdersAsync(logEventId, orderIds)
                        : await orderSyncService.CancelOrdersAsync(logEventId, orderIds);
                    totalCreated = orderResult.Created;
                    totalUpdated = orderResult.Updated;
```

**REPLACE WITH (6 lines)**

```csharp

                case SyncEventType.OrderSend:
                    var orderSyncService = scope.ServiceProvider.GetRequiredService<IOrderSyncService>();
                    var orderResult = await orderSyncService.SendOrdersAsync(logEventId, request.EntityIds ?? Array.Empty<int>());
                    totalCreated = orderResult.Created;
                    totalUpdated = orderResult.Updated;
```

**25b. REPLACE**

**FIND (lines 69–73)**

```csharp
            SyncEventType.Department => "Department Sync",
            SyncEventType.OrderSend => "Order Send",
            SyncEventType.OrderCancel => "Order Cancel",
            _ => "Unknown Sync"
        };
```

**REPLACE WITH (4 lines)**

```csharp
            SyncEventType.Department => "Department Sync",
            SyncEventType.OrderSend => "Order Send",
            _ => "Unknown Sync"
        };
```

### Change 26 — `Plugins/Nop.Plugin.Integration.Odoo/OdooIntegrationPlugin.cs`

**26. WHOLE FILE (142 lines)**

```csharp
using Nop.Core.Domain.ScheduleTasks;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Infrastructure;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Services.ScheduleTasks;

namespace Nop.Plugin.Integration.Odoo;

/// <summary>
/// Entry point for the Odoo Integration plugin.
/// </summary>
public class OdooIntegrationPlugin : BasePlugin
{
    #region Fields

    /// <summary>
    /// Resources and settings an earlier version installed that nothing reads any more; the update deletes them.
    /// </summary>
    protected static readonly string[] RemovedResources =
    {
        $"{OdooLocaleResources.Prefix}.Fields.DeliveryProductCode",
        $"{OdooLocaleResources.Prefix}.Fields.DeliveryProductCode.Hint",
        $"{OdooLocaleResources.Prefix}.Orders.CancelConfirm"
    };

    protected static readonly string[] RemovedSettings =
    {
        // The Orders page lists every order; the start date that limited it is gone with its setting
        "odoosettings.ordersyncstartdateutc",
        // Odoo adds the shipping line on its own freight-fee product
        "odoosettings.deliveryproductcode"
    };

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IScheduleTaskService _scheduleTaskService;
    protected readonly IWebHelper _webHelper;

    #endregion

    #region Ctor

    public OdooIntegrationPlugin(
        ISettingService settingService,
        ILocalizationService localizationService,
        IScheduleTaskService scheduleTaskService,
        IWebHelper webHelper)
    {
        _settingService = settingService;
        _localizationService = localizationService;
        _scheduleTaskService = scheduleTaskService;
        _webHelper = webHelper;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Adds the scheduled order send, unless it is there.
    /// </summary>
    protected async Task InstallScheduleTaskAsync()
    {
        if (await _scheduleTaskService.GetTaskByTypeAsync(SendOdooOrdersTask.TypeName) != null)
            return;

        await _scheduleTaskService.InsertTaskAsync(new ScheduleTask
        {
            Name = SendOdooOrdersTask.TaskName,
            Seconds = SendOdooOrdersTask.Seconds,
            Type = SendOdooOrdersTask.TypeName,
            Enabled = true,
            LastEnabledUtc = DateTime.UtcNow,
            StopOnError = false
        });
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public override string GetConfigurationPageUrl()
        => $"{_webHelper.GetStoreLocation()}Admin/{OdooConstants.AdminController}/Configure";

    /// <inheritdoc />
    public override async Task InstallAsync()
    {
        // Persist default (empty) settings so the settings page has a record to load
        await _settingService.SaveSettingAsync(new OdooSettings(), storeId: 0);

        await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

        await InstallScheduleTaskAsync();

        await base.InstallAsync();
    }

    /// <summary>
    /// Update plugin; a version containing <c>DATA</c> reinstalls the locale resources.
    /// </summary>
    /// <param name="currentVersion">Current version of plugin</param>
    /// <param name="targetVersion">New version of plugin</param>
    public override async Task UpdateAsync(string currentVersion, string targetVersion)
    {
        if (targetVersion.Contains("DATA"))
        {
            await _localizationService.AddOrUpdateLocaleResourceAsync(OdooLocaleResources.All);

            // The resources were first installed under "Plugins.Integration.Odoo"; nothing reads that prefix any more
            await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.PreviousPrefix);
            await _localizationService.DeleteLocaleResourcesAsync(RemovedResources.ToList());

            foreach (var name in RemovedSettings)
                if (await _settingService.GetSettingAsync(name) is { } setting)
                    await _settingService.DeleteSettingAsync(setting);
        }

        await InstallScheduleTaskAsync();

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <inheritdoc />
    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<OdooSettings>();

        await _localizationService.DeleteLocaleResourcesAsync(OdooLocaleResources.Prefix);

        if (await _scheduleTaskService.GetTaskByTypeAsync(SendOdooOrdersTask.TypeName) is { } task)
            await _scheduleTaskService.DeleteTaskAsync(task);

        await base.UninstallAsync();
    }

    #endregion
}
```

### Change 27 — `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs`

**27a. REPLACE**

**FIND (lines 55–59)**

```csharp
        [$"{Prefix}.Orders.List.Status"] = "Odoo sync",
        [$"{Prefix}.Orders.List.PaymentStatus"] = "Payment status",
        [$"{Prefix}.Orders.CancelConfirm"] = "The order's sales orders in Odoo will be cancelled. This cannot be undone from nop.",

        // Sync events grid
```

**REPLACE WITH (4 lines)**

```csharp
        [$"{Prefix}.Orders.List.Status"] = "Odoo sync",
        [$"{Prefix}.Orders.List.PaymentStatus"] = "Payment status",

        // Sync events grid
```

**27b. REPLACE**

**FIND (lines 37–44)**

```csharp
        [$"{Prefix}.Fields.ApiKey"] = "API Key",
        [$"{Prefix}.Fields.ApiKey.Hint"] = "Generate an API key in Odoo: Settings → Technical → API Keys",
        [$"{Prefix}.Fields.DeliveryProductCode"] = "Odoo delivery product",
        [$"{Prefix}.Fields.DeliveryProductCode.Hint"] = "Internal reference of the Odoo product used for shipping lines, e.g. Delivery_007.",
        [$"{Prefix}.Fields.ExchangeFeeProductCode"] = "Odoo exchange fee product",
        [$"{Prefix}.Fields.ExchangeFeeProductCode.Hint"] = "Internal reference of the Odoo service product used for exchange fee lines.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
```

**REPLACE WITH (12 lines)**

```csharp
        [$"{Prefix}.Fields.ApiKey"] = "API Key",
        [$"{Prefix}.Fields.ApiKey.Hint"] = "Generate an API key in Odoo: Settings → Technical → API Keys",
        [$"{Prefix}.Fields.ExchangeFeeProductCode"] = "Odoo exchange fee product",
        [$"{Prefix}.Fields.ExchangeFeeProductCode.Hint"] = "Internal reference of the Odoo service product used for exchange fee lines. An exchange order with fees is held until Odoo has a product with this reference.",
        [$"{Prefix}.Fields.SendOrdersAutomatically"] = "Send orders automatically",
        [$"{Prefix}.Fields.SendOrdersAutomatically.Hint"] = "Send each order to Odoo on its own once it may go: paid (or placed, for the on-account payment methods), not held for approval, placed on or after the date below. Checked every five minutes. Off, orders are sent only from the Orders page.",
        [$"{Prefix}.Fields.SendOrdersFrom"] = "Send orders placed from",
        [$"{Prefix}.Fields.SendOrdersFrom.Hint"] = "Only orders placed on or after this time are sent automatically, so the site's earlier orders never go. Left empty when the automatic send is switched on, it is set to that moment.",
        [$"{Prefix}.Fields.OnAccountPaymentMethods"] = "On-account payment methods",
        [$"{Prefix}.Fields.OnAccountPaymentMethods.Hint"] = "System names of the payment methods of customers who pay on account, comma separated (e.g. Payments.CheckMoneyOrder). Their orders go when placed; any other order goes when it is paid.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
```

### Change 28 — `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs`

**28a. REPLACE `DeliveryProductCode and ExchangeFeeProductCode`**

**FIND (lines 52–67)**

```csharp
    public string TestResultMessage { get; set; }

    /// <summary>
    /// Internal reference of the Odoo product used for shipping lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.DeliveryProductCode")]
    public string DeliveryProductCode { get; init; }

    /// <summary>
    /// Internal reference of the Odoo service product used for exchange fee lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ExchangeFeeProductCode")]
    public string ExchangeFeeProductCode { get; init; }

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
```

**REPLACE WITH (29 lines)**

```csharp
    public string TestResultMessage { get; set; }

    /// <summary>
    /// Internal reference of the Odoo service product used for exchange fee lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ExchangeFeeProductCode")]
    public string ExchangeFeeProductCode { get; init; }

    /// <summary>
    /// Whether the scheduled task sends the orders that may go.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.SendOrdersAutomatically")]
    public bool SendOrdersAutomatically { get; init; }

    /// <summary>
    /// The automatic send's start, in the admin's time zone: earlier orders are not sent on their own.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.SendOrdersFrom")]
    [UIHint("DateTimeNullable")]
    public DateTime? SendOrdersFrom { get; init; }

    /// <summary>
    /// The payment methods whose orders go when placed, comma separated.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.OnAccountPaymentMethods")]
    public string OnAccountPaymentMethods { get; init; }

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
```

### Change 29 — `Plugins/Nop.Plugin.Integration.Odoo/Models/Orders/OdooOrderModel.cs`

**29a. REPLACE `CanSend to Message`**

**FIND (lines 32–51)**

```csharp

    /// <summary>
    /// Whether the row offers Sync.
    /// </summary>
    public bool CanSend { get; set; }

    /// <summary>
    /// Whether the row offers Cancel in Odoo.
    /// </summary>
    public bool CanCancel { get; set; }

    /// <summary>
    /// The Odoo order references.
    /// </summary>
    public string OdooOrders { get; set; }

    /// <summary>
    /// Why it is held or failed, or the warnings of the send.
    /// </summary>
    public string Message { get; set; }
```

**REPLACE WITH (20 lines)**

```csharp

    /// <summary>
    /// Whether the row offers Send.
    /// </summary>
    public bool CanSend { get; set; }

    /// <summary>
    /// Whether the row offers Refresh status.
    /// </summary>
    public bool CanRefresh { get; set; }

    /// <summary>
    /// Odoo's sales orders of the order, from its last status.
    /// </summary>
    public string OdooOrders { get; set; }

    /// <summary>
    /// Why it is held, failed or refused.
    /// </summary>
    public string Message { get; set; }
```

### Change 30 — `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs`

**30a. REPLACE `CancelOrder, whole action, replaced by RefreshOrderStatus`**

**FIND (lines 642–648)**

```csharp
    }

    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public Task<IActionResult> CancelOrder(int id) => QueueSyncAsync(SyncEventType.OrderCancel, "Order cancel", new List<int> { id });

    #endregion
```

**REPLACE WITH (18 lines)**

```csharp
    }

    /// <summary>
    /// Reads the status of one order Odoo took, now, for a row's Refresh status button. Answers
    /// <c>{ ConnectionStatus, TestResultMessage }</c> like the send buttons; ConnectionStatus is Done or Failed.
    /// </summary>
    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public async Task<IActionResult> RefreshOrderStatus(int id)
    {
        var settings = await _settingService.LoadSettingAsync<OdooSettings>();
        if (!IsConnectionConfigured(settings))
            return Json(new { ConnectionStatus = "Failed", TestResultMessage = "Please fill in Odoo URL, Database Name, and API Key first." });

        return Json(new { ConnectionStatus = "Done", TestResultMessage = await _orderSyncService.RefreshStatusAsync(id) });
    }

    #endregion
```

**30b. REPLACE `OrderList, whole action`**

**FIND (lines 569–618)**

```csharp
    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public async Task<IActionResult> OrderList(OdooOrderSearchModel searchModel)
    {
        var (fromUtc, toUtc) = await ToUtcRangeAsync(searchModel);
        var orders = await _orderSyncService.SearchOrdersAsync(searchModel.StoreId, fromUtc, toUtc,
            (OdooOrderSyncFilter)searchModel.SyncState, searchModel.PaymentStatusId, searchModel.Page - 1, searchModel.PageSize);

        var mappings = (await _orderSyncService.GetMappingsAsync(orders.Select(order => order.Id).ToList()))
            .ToLookup(mapping => mapping.NopOrderId);
        var storeNames = (await _storeService.GetAllStoresAsync()).ToDictionary(store => store.Id, store => store.Name);

        var model = await new OdooOrderListModel().PrepareToGridAsync(searchModel, orders, () =>
        {
            return orders.SelectAwait(async order =>
            {
                var rows = mappings[order.Id].OrderBy(mapping => mapping.DestinationKey).ToList();
                var summary = OdooOrderSyncSummary.For(order.Deleted || order.OrderStatus == OrderStatus.Cancelled, rows);

                return new OdooOrderModel
                {
                    Id = order.Id,
                    CustomOrderNumber = order.CustomOrderNumber,
                    StoreName = storeNames.TryGetValue(order.StoreId, out var storeName) ? storeName : string.Empty,
                    CreatedOn = await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc),
                    OrderTotal = order.OrderTotal.ToString("0.00", CultureInfo.InvariantCulture),
                    OrderStatus = order.Deleted ? "Deleted" : await _localizationService.GetLocalizedEnumAsync(order.OrderStatus),
                    PaymentStatus = await _localizationService.GetLocalizedEnumAsync(order.PaymentStatus),
                    OdooStatus = summary.Status,
                    CanSend = summary.CanSend,
                    CanCancel = summary.CanCancel,
                    OdooOrders = string.Join(", ", rows.Where(mapping => !string.IsNullOrEmpty(mapping.OdooOrderName)).Select(mapping => mapping.OdooOrderName)),
                    Message = string.Join(" | ", rows.Where(mapping => !string.IsNullOrEmpty(mapping.Message)).Select(mapping => mapping.Message))
                };
            });
        });

        return Json(model);
    }

    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public async Task<IActionResult> SendSelectedOrders(ICollection<int> selectedIds)
    {
        if (selectedIds == null || selectedIds.Count == 0)
            return NoContent();

        return await QueueSyncAsync(SyncEventType.OrderSend, "Order send", selectedIds.Distinct().ToList());
    }

```

**REPLACE WITH (50 lines)**

```csharp
    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public async Task<IActionResult> OrderList(OdooOrderSearchModel searchModel)
    {
        var (fromUtc, toUtc) = await ToUtcRangeAsync(searchModel);
        var orders = await _orderSyncService.SearchOrdersAsync(searchModel.StoreId, fromUtc, toUtc,
            (OdooOrderSyncFilter)searchModel.SyncState, searchModel.PaymentStatusId, searchModel.Page - 1, searchModel.PageSize);

        var sends = (await _orderSyncService.GetSendsAsync(orders.Select(order => order.Id).ToList()))
            .ToDictionary(send => send.NopOrderId);
        var storeNames = (await _storeService.GetAllStoresAsync()).ToDictionary(store => store.Id, store => store.Name);

        var model = await new OdooOrderListModel().PrepareToGridAsync(searchModel, orders, () =>
        {
            return orders.SelectAwait(async order =>
            {
                sends.TryGetValue(order.Id, out var send);
                var summary = OdooOrderSyncSummary.For(order.Deleted || order.OrderStatus == OrderStatus.Cancelled, send);

                return new OdooOrderModel
                {
                    Id = order.Id,
                    CustomOrderNumber = order.CustomOrderNumber,
                    StoreName = storeNames.TryGetValue(order.StoreId, out var storeName) ? storeName : string.Empty,
                    CreatedOn = await _dateTimeHelper.ConvertToUserTimeAsync(order.CreatedOnUtc, DateTimeKind.Utc),
                    OrderTotal = order.OrderTotal.ToString("0.00", CultureInfo.InvariantCulture),
                    OrderStatus = order.Deleted ? "Deleted" : await _localizationService.GetLocalizedEnumAsync(order.OrderStatus),
                    PaymentStatus = await _localizationService.GetLocalizedEnumAsync(order.PaymentStatus),
                    OdooStatus = summary.Status,
                    CanSend = summary.CanSend,
                    CanRefresh = summary.CanRefresh,
                    OdooOrders = send?.OdooOrderNames,
                    Message = send?.Message
                };
            });
        });

        return Json(model);
    }

    [HttpPost]
    [CheckPermission(OdooPermissionConfigManager.SEND_ORDERS)]
    public async Task<IActionResult> SendSelectedOrders(ICollection<int> selectedIds)
    {
        if (selectedIds == null || selectedIds.Count == 0)
            return NoContent();

        return await QueueSyncAsync(SyncEventType.OrderSend, "Order send", selectedIds.Distinct().ToList());
    }

```

**30c. REPLACE**

**FIND (lines 551–555)**

```csharp
            (OdooOrderSyncFilter.NotSent, OdooOrderSyncSummary.NotSent),
            (OdooOrderSyncFilter.Sent, OdooOrderSyncSummary.Sent),
            (OdooOrderSyncFilter.NeedsAttention, "Held, failed or in progress"),
            (OdooOrderSyncFilter.ToCancel, OdooOrderSyncSummary.ToCancel)
        })
```

**REPLACE WITH (5 lines)**

```csharp
            (OdooOrderSyncFilter.NotSent, OdooOrderSyncSummary.NotSent),
            (OdooOrderSyncFilter.Sent, OdooOrderSyncSummary.Sent),
            (OdooOrderSyncFilter.NeedsAttention, "Held, failed or refused"),
            (OdooOrderSyncFilter.ToCancel, OdooOrderSyncSummary.ToCancel)
        })
```

**30d. REPLACE**

**FIND (lines 391–395)**

```csharp
        model.AvailableEventTypes.Add(new SelectListItem { Text = "All", Value = "-1" });
        foreach (var type in new[] { SyncEventType.Store, SyncEventType.Department, SyncEventType.Product, SyncEventType.Branch,
                     SyncEventType.OrderSend, SyncEventType.OrderCancel })
            model.AvailableEventTypes.Add(new SelectListItem { Text = type.ToString(), Value = ((int)type).ToString() });

```

**REPLACE WITH (5 lines)**

```csharp
        model.AvailableEventTypes.Add(new SelectListItem { Text = "All", Value = "-1" });
        foreach (var type in new[] { SyncEventType.Store, SyncEventType.Department, SyncEventType.Product, SyncEventType.Branch,
                     SyncEventType.OrderSend })
            model.AvailableEventTypes.Add(new SelectListItem { Text = type.ToString(), Value = ((int)type).ToString() });

```

**30e. REPLACE `Configure (POST), whole action`**

**FIND (lines 242–282)**

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        // The checkbox and the text box are two mappings of one product, so they need two attributes
        if (model.PrintNameChoiceProductAttributeId > 0 && model.PrintNameChoiceProductAttributeId == model.PrintNameProductAttributeId)
            ModelState.AddModelError(nameof(ConfigurationModel.PrintNameChoiceProductAttributeId),
                await _localizationService.GetResourceAsync("Integration.Odoo.Fields.PrintNameChoiceProductAttributeId.SameAsPrintName"));

        if (!ModelState.IsValid)
        {
            // The attribute lists are not posted back; without them the dropdowns would come back empty
            model.AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource);
            model.AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource);
            return PluginView("Configure", model);
        }

        var settings = await _settingService.LoadSettingAsync<OdooSettings>();

        settings.OdooUrl = model.OdooUrl.TrimEnd('/');
        settings.DatabaseName = model.DatabaseName.Trim();
        settings.Username = model.Username.Trim();

        // Only overwrite the stored API key if the user supplied a new one
        if (!string.IsNullOrWhiteSpace(model.ApiKey))
            settings.ApiKey = model.ApiKey.Trim();

        settings.DeliveryProductCode = model.DeliveryProductCode?.Trim() ?? string.Empty;
        settings.ExchangeFeeProductCode = model.ExchangeFeeProductCode?.Trim() ?? string.Empty;
        settings.PrintNameProductAttributeId = Math.Max(model.PrintNameProductAttributeId, 0);
        settings.PrintNameChoiceProductAttributeId = Math.Max(model.PrintNameChoiceProductAttributeId, 0);

        // StoreId = 0 → global setting (not store-scoped)
        await _settingService.SaveSettingAsync(settings, storeId: 0);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }
```

**REPLACE WITH (48 lines)**

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        // The checkbox and the text box are two mappings of one product, so they need two attributes
        if (model.PrintNameChoiceProductAttributeId > 0 && model.PrintNameChoiceProductAttributeId == model.PrintNameProductAttributeId)
            ModelState.AddModelError(nameof(ConfigurationModel.PrintNameChoiceProductAttributeId),
                await _localizationService.GetResourceAsync("Integration.Odoo.Fields.PrintNameChoiceProductAttributeId.SameAsPrintName"));

        if (!ModelState.IsValid)
        {
            // The attribute lists are not posted back; without them the dropdowns would come back empty
            model.AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource);
            model.AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource);
            return PluginView("Configure", model);
        }

        var settings = await _settingService.LoadSettingAsync<OdooSettings>();

        settings.OdooUrl = model.OdooUrl.TrimEnd('/');
        settings.DatabaseName = model.DatabaseName.Trim();
        settings.Username = model.Username.Trim();

        // Only overwrite the stored API key if the user supplied a new one
        if (!string.IsNullOrWhiteSpace(model.ApiKey))
            settings.ApiKey = model.ApiKey.Trim();

        settings.ExchangeFeeProductCode = model.ExchangeFeeProductCode?.Trim() ?? string.Empty;
        settings.OnAccountPaymentMethods = string.Join(",", (model.OnAccountPaymentMethods ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        // The automatic send never sends what was placed before it started: switched on with no date, it starts now
        settings.SendOrdersAutomatically = model.SendOrdersAutomatically;
        settings.SendOrdersFromUtc = model.SendOrdersFrom.HasValue
            ? _dateTimeHelper.ConvertToUtcTime(model.SendOrdersFrom.Value, await _dateTimeHelper.GetCurrentTimeZoneAsync())
            : model.SendOrdersAutomatically ? DateTime.UtcNow : null;
        settings.PrintNameProductAttributeId = Math.Max(model.PrintNameProductAttributeId, 0);
        settings.PrintNameChoiceProductAttributeId = Math.Max(model.PrintNameChoiceProductAttributeId, 0);

        // StoreId = 0 → global setting (not store-scoped)
        await _settingService.SaveSettingAsync(settings, storeId: 0);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }
```

**30f. REPLACE `PrepareConfigurationModelAsync, whole method`**

**FIND (lines 125–145)**

```csharp
    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
    /// goes to the view.
    /// </summary>
    protected async Task<ConfigurationModel> PrepareConfigurationModelAsync(OdooSettings settings) => new()
    {
        OdooUrl = settings.OdooUrl,
        DatabaseName = settings.DatabaseName,
        Username = settings.Username,
        ApiKey = string.Empty,
        HasApiKey = !string.IsNullOrWhiteSpace(settings.ApiKey),
        LastSyncDateTime = settings.LastSyncDateTime.HasValue
            ? await _dateTimeHelper.ConvertToUserTimeAsync(settings.LastSyncDateTime.Value, DateTimeKind.Utc)
            : null,
        DeliveryProductCode = settings.DeliveryProductCode,
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
        PrintNameChoiceProductAttributeId = settings.PrintNameChoiceProductAttributeId,
        AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource),
        AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource)
    };
```

**REPLACE WITH (25 lines)**

```csharp
    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
    /// goes to the view.
    /// </summary>
    protected async Task<ConfigurationModel> PrepareConfigurationModelAsync(OdooSettings settings) => new()
    {
        OdooUrl = settings.OdooUrl,
        DatabaseName = settings.DatabaseName,
        Username = settings.Username,
        ApiKey = string.Empty,
        HasApiKey = !string.IsNullOrWhiteSpace(settings.ApiKey),
        LastSyncDateTime = settings.LastSyncDateTime.HasValue
            ? await _dateTimeHelper.ConvertToUserTimeAsync(settings.LastSyncDateTime.Value, DateTimeKind.Utc)
            : null,
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode,
        SendOrdersAutomatically = settings.SendOrdersAutomatically,
        SendOrdersFrom = settings.SendOrdersFromUtc.HasValue
            ? await _dateTimeHelper.ConvertToUserTimeAsync(settings.SendOrdersFromUtc.Value, DateTimeKind.Utc)
            : null,
        OnAccountPaymentMethods = settings.OnAccountPaymentMethods,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
        PrintNameChoiceProductAttributeId = settings.PrintNameChoiceProductAttributeId,
        AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource),
        AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource)
    };
```

### Change 31 — `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml`

**31a. REPLACE `the body of the Orders to Odoo card`**

**FIND (lines 100–122)**

```cshtml
                        <div class="card-body">
                            <p>
                                Orders are sent from the Orders page. These products give the shipping and exchange fee lines of an Odoo order.
                            </p>
                            <hr />

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="DeliveryProductCode" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="DeliveryProductCode" type="text" class="form-control" placeholder="Delivery_007" />
                                </div>
                            </div>

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="ExchangeFeeProductCode" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>
```

**REPLACE WITH (41 lines)**

```cshtml
                        <div class="card-body">
                            <p>
                                Each order goes to Odoo whole, once, and Odoo makes its sales orders, one per branch and delivery address. Orders are sent from the Orders page, and on their own once the automatic send is on. Odoo adds the shipping line itself; exchange fees go on the product below.
                            </p>
                            <hr />

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="SendOrdersAutomatically" />
                                </div>
                                <div class="col-md-9">
                                    <nop-editor asp-for="SendOrdersAutomatically" />
                                </div>
                            </div>

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="SendOrdersFrom" />
                                </div>
                                <div class="col-md-9">
                                    <nop-editor asp-for="SendOrdersFrom" />
                                </div>
                            </div>

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="OnAccountPaymentMethods" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="OnAccountPaymentMethods" type="text" class="form-control" placeholder="Payments.CheckMoneyOrder" />
                                </div>
                            </div>

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="ExchangeFeeProductCode" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>
```

### Change 32 — `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Orders.cshtml`

**32a. REPLACE**

**FIND (lines 148–151)**

```cshtml
    </div>
</section>

<nop-action-confirmation asp-button-id="odoo-cancel-order" asp-additional-confirm="Integration.Odoo.Orders.CancelConfirm" />
```

**REPLACE WITH (2 lines)**

```cshtml
    </div>
</section>
```

**32b. REPLACE**

**FIND (lines 127–131)**

```cshtml
                                new ColumnProperty(nameof(OdooOrderModel.OdooStatus))
                                {
                                    Title = "Odoo sync",
                                    Width = "200",
                                    Render = new RenderCustom("renderOdooSyncStatus")
```

**REPLACE WITH (5 lines)**

```cshtml
                                new ColumnProperty(nameof(OdooOrderModel.OdooStatus))
                                {
                                    Title = "Odoo",
                                    Width = "200",
                                    Render = new RenderCustom("renderOdooSyncStatus")
```

**32c. REPLACE**

**FIND (lines 90–96)**

```cshtml
                    <div class="card-body">
                        <p class="text-muted">
                            Every order, sent to Odoo or not. <em>Sync all listed</em> sends the orders the filters list, on every page,
                            that are not yet sent; orders already sent, cancelled or deleted are left out. A run happens in the background:
                            follow it on the Sync Log page, then search again to refresh this list.
                        </p>
                        @await Html.PartialAsync("Table", new DataTablesModel
```

**REPLACE WITH (8 lines)**

```cshtml
                    <div class="card-body">
                        <p class="text-muted">
                            Every order, sent to Odoo or not. <em>Send all listed</em> sends the orders the filters list, on every page,
                            that Odoo has not taken; orders already sent, cancelled or deleted are left out. A send happens in the background:
                            follow it on the Sync Log page, then search again to refresh this list. Odoo cannot be asked to cancel an order:
                            one cancelled in nop after Odoo took it is listed as <em>To cancel in Odoo</em>, to be cancelled there by hand.
                        </p>
                        @await Html.PartialAsync("Table", new DataTablesModel
```

**32d. REPLACE**

**FIND (lines 22–29)**

```cshtml
    <div class="float-right">
        <button type="button" id="odoo-send-selected" class="btn btn-primary">
            <i class="fas fa-paper-plane"></i> Sync selected
        </button>
        <button type="button" id="odoo-send-all" class="btn btn-info ml-1">
            <i class="fas fa-paper-plane"></i> Sync all listed
        </button>
    </div>
```

**REPLACE WITH (8 lines)**

```cshtml
    <div class="float-right">
        <button type="button" id="odoo-send-selected" class="btn btn-primary">
            <i class="fas fa-paper-plane"></i> Send selected
        </button>
        <button type="button" id="odoo-send-all" class="btn btn-info ml-1">
            <i class="fas fa-paper-plane"></i> Send all listed
        </button>
    </div>
```

**32e. REPLACE**

**FIND (lines 12–16)**

```cshtml
     data-send-selected-url="@Url.Action("SendSelectedOrders", "OdooAdmin")"
     data-send-all-url="@Url.Action("SendAllOrders", "OdooAdmin")"
     data-cancel-url="@Url.Action("CancelOrder", "OdooAdmin")"
     data-nothing-selected="@T("Admin.Common.Alert.NothingSelected")"
     style="display: none;"></div>
```

**REPLACE WITH (5 lines)**

```cshtml
     data-send-selected-url="@Url.Action("SendSelectedOrders", "OdooAdmin")"
     data-send-all-url="@Url.Action("SendAllOrders", "OdooAdmin")"
     data-refresh-url="@Url.Action("RefreshOrderStatus", "OdooAdmin")"
     data-nothing-selected="@T("Admin.Common.Alert.NothingSelected")"
     style="display: none;"></div>
```

### Change 33 — `Plugins/Nop.Plugin.Integration.Odoo/Content/Admin/Odoo/odoo-admin.js`

**33a. REPLACE `initOrders, whole function`**

**FIND (lines 159–252)**

```csharp
    function initOrders($cfg) {
        var $result = $('#odoo-orders-result');

        // One request at a time: while one runs, every order button is disabled and a further press is ignored,
        // so a second answer can never overwrite the first in the message box. The row buttons are found when
        // the request starts, so rows the grid redraws meanwhile come back enabled.
        var busy = false;
        var $buttons = $();

        function setBusy(value) {
            busy = value;
            if (value)
                $buttons = $('#odoo-send-selected, #odoo-send-all, #odoo-orders-grid .odoo-send-order, #odoo-orders-grid .odoo-cancel-order');
            $buttons.prop('disabled', value);
        }

        // Every order action queues a background run and answers { ConnectionStatus, TestResultMessage },
        // or 204 when nothing was selected.
        function queue(url, data) {
            if (busy)
                return;

            setBusy(true);
            $result.show();
            $('#odooOrdersStatus').removeClass('badge-success badge-danger').text('Loading...');
            $('#odooOrdersMessage').text('');

            $.ajax({
                url: url,
                type: 'POST',
                data: addAntiForgeryToken(data),
                traditional: true,
                success: function (answer, textStatus, jqXHR) {
                    if (jqXHR.status === 204) {
                        setBadge($('#odooOrdersStatus'), 'Nothing selected', false);
                        $('#odooOrdersMessage').text($cfg.data('nothingSelected'));
                        return;
                    }
                    var ok = answer.ConnectionStatus === 'Queued';
                    setBadge($('#odooOrdersStatus'), ok ? 'Queued' : 'Failed', ok);
                    $('#odooOrdersMessage').text(answer.TestResultMessage || answer.error || '');
                },
                error: function (xhr, status, error) {
                    setBadge($('#odooOrdersStatus'), 'Error', false);
                    $('#odooOrdersMessage').text('An error occurred: ' + error);
                },
                complete: function () {
                    setBusy(false);
                }
            });
        }

        // selectedIds is the grid's checkbox state (nop's Table partial).
        $('#odoo-send-selected').on('click', function () {
            queue($cfg.data('sendSelectedUrl'), { selectedIds: selectedIds });
            return false;
        });

        $('#odoo-send-all').on('click', function () {
            queue($cfg.data('sendAllUrl'), {
                StoreId: $('#StoreId').val(),
                SyncState: $('#SyncState').val(),
                PaymentStatusId: $('#PaymentStatusId').val(),
                CreatedFrom: $('#CreatedFrom').val(),
                CreatedTo: $('#CreatedTo').val()
            });
            return false;
        });

        // Cancelling in Odoo cannot be undone from here, so it waits for nop's confirmation dialog
        // (nop-action-confirmation, opened from the row button below). The order it is for is kept here.
        var cancelOrderId = null;
        var $cancelConfirmation = $('#odoo-cancel-order-action-confirmation');

        $('#odoo-cancel-order-action-confirmation-submit-button').off('.odoo').on('click.odoo', function () {
            $cancelConfirmation.modal('hide');
            if (cancelOrderId !== null)
                queue($cfg.data('cancelUrl'), { id: cancelOrderId });
            cancelOrderId = null;
            return false;
        });

        // The grid's rows are redrawn on every page, so the row buttons are delegated from the table, which stays.
        $('#odoo-orders-grid').off('.odoo')
            .on('click.odoo', '.odoo-send-order', function () {
                queue($cfg.data('sendUrl'), { id: $(this).data('id') });
                return false;
            })
            .on('click.odoo', '.odoo-cancel-order', function () {
                cancelOrderId = $(this).data('id');
                $cancelConfirmation.modal('show');
                return false;
            });
    }
```

**REPLACE WITH (82 lines)**

```csharp
    function initOrders($cfg) {
        var $result = $('#odoo-orders-result');

        // One request at a time: while one runs, every order button is disabled and a further press is ignored,
        // so a second answer can never overwrite the first in the message box. The row buttons are found when
        // the request starts, so rows the grid redraws meanwhile come back enabled.
        var busy = false;
        var $buttons = $();

        function setBusy(value) {
            busy = value;
            if (value)
                $buttons = $('#odoo-send-selected, #odoo-send-all, #odoo-orders-grid .odoo-send-order, #odoo-orders-grid .odoo-refresh-order');
            $buttons.prop('disabled', value);
        }

        // Every order action answers { ConnectionStatus, TestResultMessage }, or 204 when nothing was selected. A send
        // is queued (Queued); a status refresh is done at once (Done), so the grid is drawn again with the new status.
        function queue(url, data) {
            if (busy)
                return;

            setBusy(true);
            $result.show();
            $('#odooOrdersStatus').removeClass('badge-success badge-danger').text('Loading...');
            $('#odooOrdersMessage').text('');

            $.ajax({
                url: url,
                type: 'POST',
                data: addAntiForgeryToken(data),
                traditional: true,
                success: function (answer, textStatus, jqXHR) {
                    if (jqXHR.status === 204) {
                        setBadge($('#odooOrdersStatus'), 'Nothing selected', false);
                        $('#odooOrdersMessage').text($cfg.data('nothingSelected'));
                        return;
                    }
                    var ok = answer.ConnectionStatus === 'Queued' || answer.ConnectionStatus === 'Done';
                    setBadge($('#odooOrdersStatus'), ok ? answer.ConnectionStatus : 'Failed', ok);
                    $('#odooOrdersMessage').text(answer.TestResultMessage || answer.error || '');
                    if (answer.ConnectionStatus === 'Done')
                        updateTable('#odoo-orders-grid');
                },
                error: function (xhr, status, error) {
                    setBadge($('#odooOrdersStatus'), 'Error', false);
                    $('#odooOrdersMessage').text('An error occurred: ' + error);
                },
                complete: function () {
                    setBusy(false);
                }
            });
        }

        // selectedIds is the grid's checkbox state (nop's Table partial).
        $('#odoo-send-selected').on('click', function () {
            queue($cfg.data('sendSelectedUrl'), { selectedIds: selectedIds });
            return false;
        });

        $('#odoo-send-all').on('click', function () {
            queue($cfg.data('sendAllUrl'), {
                StoreId: $('#StoreId').val(),
                SyncState: $('#SyncState').val(),
                PaymentStatusId: $('#PaymentStatusId').val(),
                CreatedFrom: $('#CreatedFrom').val(),
                CreatedTo: $('#CreatedTo').val()
            });
            return false;
        });

        // The grid's rows are redrawn on every page, so the row buttons are delegated from the table, which stays.
        $('#odoo-orders-grid').off('.odoo')
            .on('click.odoo', '.odoo-send-order', function () {
                queue($cfg.data('sendUrl'), { id: $(this).data('id') });
                return false;
            })
            .on('click.odoo', '.odoo-refresh-order', function () {
                queue($cfg.data('refreshUrl'), { id: $(this).data('id') });
                return false;
            });
    }
```

**33b. REPLACE `renderOdooSyncStatus, whole function`**

**FIND (lines 23–53)**

```csharp

/**
 * Renders the Odoo sync column of the Orders page (named by RenderCustom, so it must be global). data is
 * OdooOrderSyncSummary's status text. A row with something to do shows only its button, worded for its status;
 * any other row shows only the status as text.
 */
function renderOdooSyncStatus(data, type, row) {
    // Sorting and searching read the plain status
    if (type !== 'display')
        return data;

    // The buttons carry the order id only; the clicks are handled in initOrders.
    var id = parseInt(row.Id, 10);
    var send = {
        'Not sent': { text: 'Sync', css: 'btn-primary' },
        'Failed': { text: 'Failed: sync again', css: 'btn-danger' },
        'Held': { text: 'Held: sync again', css: 'btn-warning' },
        'In progress': { text: 'Finish sync', css: 'btn-info' }
    }[data] || { text: 'Sync', css: 'btn-primary' };

    if (row.CanSend)
        return '<button type="button" class="btn ' + send.css + ' btn-xs text-nowrap odoo-send-order" data-id="' + id + '">' +
            '<i class="fas fa-paper-plane"></i> ' + send.text + '</button>';
    if (row.CanCancel)
        return '<button type="button" class="btn btn-outline-danger btn-xs text-nowrap odoo-cancel-order" data-id="' + id + '">' +
            '<i class="fas fa-ban"></i> Cancel in Odoo</button>';

    var css = data === 'Sent' ? 'text-success' : 'text-muted';
    return '<span class="text-nowrap ' + css + '">' + $('<div>').text(data || '').html() + '</span>';
}

```

**REPLACE WITH (37 lines)**

```csharp

/**
 * Renders the Odoo column of the Orders page (named by RenderCustom, so it must be global). data is
 * OdooOrderSyncSummary's status text. A row Odoo has not taken shows its Send button, worded for its status; a row
 * Odoo took shows the status with a Refresh status button; any other row shows only the status as text.
 */
function renderOdooSyncStatus(data, type, row) {
    // Sorting and searching read the plain status
    if (type !== 'display')
        return data;

    // The buttons carry the order id only; the clicks are handled in initOrders.
    var id = parseInt(row.Id, 10);
    var text = $('<div>').text(data || '').html();

    if (row.CanSend) {
        var send = {
            'Not sent': { text: 'Send', css: 'btn-primary' },
            'Failed': { text: 'Failed: send again', css: 'btn-danger' },
            'Refused': { text: 'Refused: send again', css: 'btn-danger' },
            'Held': { text: 'Held: send again', css: 'btn-warning' }
        }[data] || { text: 'Send', css: 'btn-primary' };

        return '<button type="button" class="btn ' + send.css + ' btn-xs text-nowrap odoo-send-order" data-id="' + id + '">' +
            '<i class="fas fa-paper-plane"></i> ' + send.text + '</button>';
    }

    var css = data === 'To cancel in Odoo' ? 'text-danger' : data === 'Not sent (cancelled)' ? 'text-muted' : 'text-success';
    var status = '<span class="text-nowrap ' + css + '">' + text + '</span>';

    if (row.CanRefresh)
        status += ' <button type="button" class="btn btn-outline-secondary btn-xs text-nowrap odoo-refresh-order" data-id="' + id +
            '" title="Refresh status"><i class="fas fa-sync-alt"></i></button>';

    return status;
}

```

**33c. REPLACE**

**FIND (lines 4–9)**

```csharp
 * Configure page (.odoo-configure-config): the Run Diagnostics button.
 * Sync Log page (.odoo-synclog-config): the sync buttons, Delete selected, and the grid's status column.
 * Orders page (.odoo-orders-config): Sync selected / Sync all listed, and each row's sync status, shown as its
 * Sync or Cancel in Odoo button when there is something to do.
 *
 * Server values come from the config divs (CLAUDE.md §9.14). The actions answer with C# names as declared:
```

**REPLACE WITH (6 lines)**

```csharp
 * Configure page (.odoo-configure-config): the Run Diagnostics button.
 * Sync Log page (.odoo-synclog-config): the sync buttons, Delete selected, and the grid's status column.
 * Orders page (.odoo-orders-config): Send selected / Send all listed, and each row's Odoo status, with its Send
 * button while Odoo has not taken the order and its Refresh status button once it has.
 *
 * Server values come from the config divs (CLAUDE.md §9.14). The actions answer with C# names as declared:
```

### Change 34 — `Plugins/Nop.Plugin.Integration.Odoo/plugin.json`

**34a. REPLACE**

**FIND (lines 9–12)**

```json
  "DependsOnSystemNames": [ "CW.Core" ],
  "FileName": "Nop.Plugin.Integration.Odoo.dll",
  "Description": "Connects NopCommerce to Odoo (19 and later; the client runs Odoo 20) via the JSON-2 API. Synchronises stores, departments, branches and products (variants, attributes, images) from Odoo, and sends orders to Odoo as sale orders."
}
```

**REPLACE WITH (4 lines)**

```json
  "DependsOnSystemNames": [ "CW.Core" ],
  "FileName": "Nop.Plugin.Integration.Odoo.dll",
  "Description": "Connects NopCommerce to Odoo (19 and later; the client runs Odoo 20) via the JSON-2 API. Synchronises stores, departments, branches and products (variants, attributes, images) from Odoo, and sends orders to the Odoo eStore addon, reading their status back."
}
```

**34b. REPLACE**

**FIND (lines 3–7)**

```json
  "FriendlyName": "Odoo Integration",
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_01_DATA_1.9",
  "SupportedVersions": [ "5.00" ],
  "Author": "Total Image Group",
```

**REPLACE WITH (5 lines)**

```json
  "FriendlyName": "Odoo Integration",
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_02_DATA_2.0",
  "SupportedVersions": [ "5.00" ],
  "Author": "Total Image Group",
```

### Change 35 — `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/NopStartup.cs`

**35a. REPLACE**

**FIND (lines 36–40)**

```csharp
        services.AddScoped<IDepartmentSyncService, DepartmentSyncService>();

        // Register the order send (nop orders → Odoo sale orders)
        services.AddScoped<IOrderSyncService, OrderSyncService>();

```

**REPLACE WITH (5 lines)**

```csharp
        services.AddScoped<IDepartmentSyncService, DepartmentSyncService>();

        // Register the order send (nop orders → the Odoo addon's order import)
        services.AddScoped<IOrderSyncService, OrderSyncService>();

```

---

## 12. Unit tests (Claude's)

`Tests/CW.Tests/Integration.Odoo/`. Written and run on a copy of the repository with the changes above (2026-12-02):
`dotnet test Tests/CW.Tests -p:SolutionDir=<repo root>`, **1,682 passed, 0 failed**. They go into the repository once
the changes are applied (the test project does not compile without them).

| File | What it pins |
|---|---|
| `OdooOrderBuilderTests.cs`, old `OdooOrderSyncSummaryTests.cs`, old `OrderSyncServiceTests.cs` | **Deleted** with the code they tested |
| `OdooOrderSyncSummaryTests.cs` (new, 13 cases) | The Orders page row: Send while Odoo has not taken a live order (not sent, held, failed, refused); Sent / Shipped / Invoiced / Cancelled in Odoo with Refresh once it has; *To cancel in Odoo* for an order cancelled in nop after Odoo took it, until Odoo shows it cancelled; nothing for a cancelled order Odoo never took |
| `OdooOrderPayloadRulesTests.cs` (new, 22 cases) | The destination key; the kind from the address source (A only for the maintained address, B for another branch address, C, D, none when not recorded); the same place ignoring case and spaces but not the country; the unit price to cents; the on-account list; the retry delays; a refusal is a 4xx about the order (not 401, 403, 404, 408, 429); the placement guard (number and five minutes); the held back-off; the progress of a status (in progress, shipped, invoiced only by a posted invoice, a credit note or draft does not count, cancelled branch orders left out); the read schedule (30 minutes, 6 hours once shipped, daily for 30 days once done); the payload's JSON names with empty fields left out; the import body under `payload` as the API service serialises it; the status JSON with `false` and no version |
| `OrderSyncServiceTests.cs` (new, 24 cases) | Against a fake Odoo: a plain order to its branch's address goes as kind A without a contract version, lines with the branch's Odoo contact and the unit price; to another address it is held as kind E; a pickup needs version 2; packnames sharing an address share one destination, their charges added, each with its `ref`, the address as the order holds it; a packname at the maintained address is kind A and one at another branch address (kind B) needs version 2; an address source not recorded holds the order; held for approval and not paid hold it, an on-account method sends it; an order placed moments ago or without its number waits; 4xx is refused with Odoo's message, 5xx, no answer, 401, 404 and 429 are failed and tried later; an answer that cannot be read still counts as sent; `contract_version: false` reads as none; a failed lookup while building is a failed send, not a hold; an exchange fee goes on the fee product with no `line_id`, and with no fee product the order is held; the note carries each destination's shipping; a send from the Orders page always logs why an order is held; an order Odoo took is never sent again; a line with no Odoo variant holds it; a status read keeps the answer, and `found: false` leaves the resend to an admin |

Not unit-tested, and covered by the dev-site run (§14): the queries (`GetDueOrderIdsAsync`, `FilterOrders`) against
SQL Server, the migration, the plugin update, the scheduled task and its time budget, the Configure and Orders pages.

## 13. Checks before the dev-site run

1. **Build** with the Razor views: done on the copy, `Integration.Odoo` builds with 0 errors and 0 warnings. The
   views compile at run time (`CLAUDE.md` §10.5 #5): `Configure.cshtml` and `Orders.cshtml` are opened in T1 and T2.
2. **The spec against the code**: every block of §11 applied to a fresh copy of the repository's plugin gives exactly
   the copy that built and passed the tests (compared file by file, line ends ignored).
3. **Registration.** `IOrderSyncService` keeps its registration (`NopStartup`); its constructor gains
   `ICustomerService`, `IOdooStoreMapService` and CW.Core's `IOrderApprovalService`, all registered, none depending on
   the order send, so no cycle. The scheduled task is built by nop from its type name with `IOdooSyncQueue`
   (singleton) and `IOrderSyncService` (scoped).
4. **Unit tests**: 1,682 (§12).
5. **Independent review** (§15).

## 14. Dev-site test plan

Against the staging instance. **Side effect: this run creates real sales orders on staging** (Odoo makes them when it
takes an order). That is what the brief's checks ask for, and Odoo agreed to test data (our answers item 12); the
orders are marked by the number prefix. Before T3, set *Configuration › Settings › Order settings › Custom order
number mask* on the dev site to `NOP-{ID}` (Q8), so the dev site's orders cannot collide with another site's numbers.

**Orders the old send pushed to staging** show as *Not sent* after the update (their record went with
`Odoo_OrderMapping`, D3), and the import cannot match them: the old send made them as plain sales orders. Never use
*Send all listed* without a *Placed from* date after the update, or they are made a second time on staging.

| # | Step | Expected |
|---|---|---|
| T1 | Update the plugin (`2026_12_02_DATA_2.0`); open *Odoo › Settings*; *Run Diagnostics*; *System › Schedule tasks* | The *Orders to Odoo* card has *Send orders automatically* (off), *Send orders placed from* (empty), *On-account payment methods* (`Payments.CheckMoneyOrder`), the exchange-fee product; no delivery product. Diagnostics: no `sale.order` / `res.country` lines; *Order methods*: "Answers, but reports no contract version 2…"; exchange-fee product "Not set". The task is listed, every 300 s, enabled. `Odoo_OrderMapping` is gone and `Odoo_OrderSend` exists |
| T2 | *Odoo › Orders* | Every order *Not sent* with a *Send* button; filters All / Not sent / Sent / Held, failed or refused / To cancel in Odoo; no *Cancel in Odoo* anywhere |
| T3 | A plain order (no packname) of a customer in a synced branch, shipped to that branch's own address, paid, more than 5 minutes old; *Send* | Sync Log: "Order NOP-… → Odoo S000…". Row *Sent* with the sales order; `Odoo_OrderSend.StatusJson` holds the answer; on staging (read-only) `estore_order_status` finds it. In Odoo: does the sales order have its freight line on `ESTORE-SHIP`? (If not, the charge is only in the note: record it for the Odoo side) |
| T4 | *Send* the same order again (select it, *Send selected*) | Not sent again: "already in Odoo"; staging still has one sales order |
| T5 | A plain order shipped to the customer's own address | *Held*: "kind E" |
| T6 | A packname order whose packname chose its own address (kind C) | *Held*: "contract version 2" (until staging reports it) |
| T7 | A packname order to the branch's maintained address (kind A) | *Sent*: one sales order per branch; the lines carry packname, department and PO |
| T8 | An order held for approval; then approve it | *Held*: "held for approval"; after approval, *Send* sends it |
| T9 | An order on Check / Money order, unpaid | Sent (on account). An unpaid order on another method: *Held*, "not paid" |
| T10 | *Refresh status* on T3's row | "Status read: InProgress (S000…)"; the grid redraws |
| T11 | Cancel T3's order in nop | Listed under *To cancel in Odoo* |
| T12 | *Send orders automatically* on, no date; save; place a new eligible order; *Send* it at once from the Orders page; then wait | The date is now set. The immediate *Send*: *Held*, "placed moments ago". Within 5–10 minutes the order goes on its own; Sync Log "Order Send (scheduled)". Runs with nothing to do leave no event |
| T13 | An exchange replacement with a fee | *Held*: no exchange-fee product |
| T14 | Automatic send off again; leave the site 10 minutes | No new order sent; statuses of T3 and T7 still read (their `StatusReadOnUtc` moves) |

## 15. Independent review

Reviewed 2026-12-02 by a sub-agent that did not write it, against the repository, the contract documents and the copy
with the changes applied. Its findings and what became of each (§1–§14 and the changes above are the corrected ones):

| # | Finding | Outcome |
|---|---|---|
| 1 | **High.** nop writes an order with no transaction (number, lines, snapshots and the approval hold after the order row); a scheduled run could send it part-way, before its hold, or with no number, and Odoo would keep it so | **Fixed**: sent only once it has its number and is 5 minutes old, in the query and in the send (`IsPlacementDone`); tests and T12 |
| 2 | **High.** Held orders, oldest first, could fill every batch and keep new orders out for good | **Fixed**: new and failed orders first, held ones fill what is left; a hold is rechecked every 30 minutes on its first day, then every 6 hours |
| 3 | **Medium.** An answer that cannot be parsed (`contract_version: false`, an unexpected field) turned an order Odoo took into a failed one, resent hourly | **Fixed**: `Sent` as soon as Odoo answers without an error; the JSON is kept and read again; `contract_version` read with a tolerant converter; the unused `branch_id` dropped |
| 4 | **Medium.** An error while the payload is built left the row untouched (picked up every run), and a failed fee-product lookup made later orders read "no fee product" | **Fixed**: a build failure is `Failed` on the retry schedule; the lookup is marked done only when it succeeds |
| 5 | **Medium.** Until Odoo takes `destinations`, the shipping charge never reaches it | **Fixed in part**: each destination's charge is in the note; asked of the Odoo side and checked in T3 (§10) |
| 6 | **Medium.** The exchange fee is sent as a price excluding tax, but nop's fee includes it | **For the accountant** (§10), with Q5 and the GST basis; the old send did the same |
| 7 | **Medium/Low.** `found: false` resent the order on its own, re-creating one Odoo deleted on purpose or making a duplicate after a store link change | **Fixed**: the row is `Refused` with that reason; only an admin sends it again |
| 8 | **Low.** Every 4xx counted as refused, a revoked key included | **Fixed**: 401, 403, 404, 408 and 429 are failed and tried again |
| 9 | **Low.** The note left out the subtotal discount | **Fixed**: subtotal discount added. Gift cards and reward points are left to the accountant's answer (Q5) |
| 10 | **Low.** A busy run could outlast nop's 100-second task request | **Fixed**: a run starts no new work after 60 seconds |
| 11 | **Low.** An order shipped but never invoiced was read every 30 minutes for ever | **Fixed**: every 6 hours once shipped |
| 12 | **Low.** *Held: send again* could leave a log event with no reason | **Fixed**: a send from the Orders page always logs the reason |
| 13 | **Low.** Orders the old send made show as *Not sent* and *Send all listed* would make them again on staging | **Noted** in §14, before the table |
| 14 | **Low.** Spec and comments disagreed with the code (`OdooOrderSyncSummary` kept, `NextAttemptOnUtc`, `NopStartup`, `plugin.json`) | **Fixed** (change 35, the description in change 34); the plugin reference is rewritten when the spec is retired |
| 15 | **Low.** Tests: the import body wrapper, the fee lines, the note, the contract check, the failed-build path were not covered | **Fixed**: 14 tests added; the body is built by `OdooApiService.ImportBody` and serialised by `SerializeBody`, both tested |

Checked and found fine by the review: the payload's names and shapes against the brief, the reply and the agreed
items; `ref` only for C and D; A with no address, P with no address or shipping; one destination per address copy;
the stable key; the contract-version rule; the approval, payment and on-account rules; the states and their schedule;
the Orders page filters; every LinqToDB query; the migration on install, update and uninstall; the scheduled task and
its claim; the settings defaults on a site with no setting row; DI with no cycle; the views and the script.
