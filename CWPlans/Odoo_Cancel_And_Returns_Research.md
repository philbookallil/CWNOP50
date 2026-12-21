# Odoo 20: cancelling a sales order, and customer returns

> Research for the Odoo plugin's open items **P22** (cancel an order in Odoo) and **P31** (returns and exchanges into
> Odoo), with **P27** (each delivery's direction), written 2026-12-14. It answers the Odoo team's request of 14 December
> (`Odoo_Open_Questions_For_Manager.md`, "Answers of 14 December (second message)", questions 2 and 10): find how standard
> Odoo 20 cancels a sales order and handles a return, so the eStore's design follows standard Odoo. This document is
> for a later spec. Nothing here is built, and the staging instance was not called.
>
> **Sources.** The Odoo source is `github.com/odoo/odoo`, branch **`20.0`**, commit `1bcd3d7` (2026-12-15). The
> documentation is `github.com/odoo/documentation`, branch **`20.0`**, commit `3e36c43`. Paths such as
> `sale/models/sale_order.py` L1802 are under `addons/` of that commit; §6 lists the files with links. The client runs
> Odoo 20.0+e (Enterprise). Enterprise adds apps on top of the same `sale`, `stock`, `mrp` and `account` modules, so
> what is said here applies to it, unless an Enterprise app the client has installed overrides these methods (question
> Q-C7).
>
> **Two labels are used throughout.** **Standard** means Odoo 20 does it as shipped. **Addon** means the client's
> `cityweb_estore` addon would have to add it.

---

## 0. Summary

1. **Odoo 20 cancels a sales order with `sale.order.action_cancel`, with no wizard.** The cancel wizard of Odoo 16–18
   (`sale.order.cancel`) was removed in 19.0. The button asks one confirmation question. It is refused only for a **locked**
   order, and an order is locked automatically on confirmation when the *Lock Confirmed Sales* setting is on (§1.2).
2. **A cancel does not check what has happened downstream.** It cancels every delivery that is not `done`, cancels
   **draft** invoices only, and sets the order to `cancel`. Done deliveries and posted invoices stay as they are
   (§1.3, §1.5).
3. **A cancel does not cancel a manufacturing order.** Odoo breaks the link between the MO and the delivery, so the MO
   goes on and its product goes to stock. It logs an exception note on the MO for its responsible user. A hidden
   system parameter (`stock.cancel_moves_origin`) changes this for moves, not the MO itself. This is the "order in
   production" the Odoo team mentioned (§1.4).
4. **So the eStore must decide what may be cancelled before it calls Odoo.** Odoo itself refuses almost nothing. The
   recommended design (§1.8): the addon gets one method that cancels a whole eStore order in Odoo only when no delivery
   is done, no invoice is posted and no MO has started. Anything else is refused with a reason and stays on the
   eStore's *To cancel in Odoo* list for a person to handle.
5. **Odoo 20 makes a return from the done delivery itself (`stock.picking.action_return`).** The *Reverse
   Transfer* wizard (`stock.return.picking`, still in 19.0) is gone from the 20.0 source, although the 20.0 user documentation still
   describes it (§2.1). The return is an `incoming` transfer (`picking_type_code = "incoming"`) linked to the delivery
   (`return_id`) and to the sales order (`sale_id`). So it appears among the order's transfers, which confirms P27
   (§2.2).
6. **Back to stock or to a reject bin is the return's destination location.** Odoo has no "reject" flag. The standard
   ways are: receive into a dedicated internal location (the reject bin), or receive into stock and then scrap (§2.3).
7. **A validated return lowers the order line's delivered quantity** (`to_refund`, on by default). For products
   invoiced on delivered quantities, the next *Create invoice* makes a credit note; otherwise accounting reverses the
   invoice (§2.4).
8. **Odoo 20 has an "Exchange" button on a return**, but it re-ships the same product. The eStore's replacement can be
   another size or style, so the replacement stays an ordinary eStore order, as the manager decided (§2.5).
9. **The addon needs two new methods**, `estore_cancel_order` and `estore_import_return`, and two new fields per
   delivery in `estore_order_status` (`picking_type_code`, `return_of`). With these, the integration user still needs
   no write right on any Odoo model (§1.7, §2.7, §2.10).

---

## 1. Cancelling a sales order (P22)

### 1.1 The states

| Record | States (Odoo 20) | Source |
|---|---|---|
| `sale.order` | `draft` (Quotation), `sent` (Quotation Sent), `sale` (Sales Order), `cancel` (Cancelled). Plus a separate `locked` boolean | `sale/models/sale_order.py` L26–31, L95–97 |
| `stock.picking` | `draft`, `waiting` (Waiting Another Operation), `confirmed` (Waiting), `assigned` (Ready), `done`, `cancel` | `stock/models/stock_picking.py` L54–60 |
| `mrp.production` | `draft`, `confirmed`, `progress` (In Progress: production started on the MO or a work order), `to_close`, `done`, `cancel` | `mrp/models/mrp_production.py` L182–188 |

There is no "partly done" state for a delivery. When a delivery is validated short, Odoo marks it `done` and moves the
rest into a **backorder**, a new transfer in its own state (`backorder_id`). An eStore order "partly shipped" is
therefore one `done` delivery plus one not-done backorder. The status answer already shows this (plugin reference §9.1,
`backorder_of`).

The eStore's orders are confirmed by the addon's import, so they reach Odoo in `sale` state (plugin reference §8).

### 1.2 The method

**Standard.** `sale.order.action_cancel()` (`sale/models/sale_order.py` L1802–1806):

- If any order in the set is `locked`, it raises *"You cannot cancel a locked order. Please unlock it first."*
- Otherwise it calls `_action_cancel()` (L1808–1811). That cancels the order's **draft** invoices (`button_cancel`) and
  writes `state = "cancel"`.

**No wizard.** In Odoo 16–18 the button opened a `sale.order.cancel` wizard, which offered to e-mail the customer. It
was removed in 19.0, and Odoo 20 has no such model (none in `sale/wizard/`). The form's **Cancel** button calls `action_cancel` straight away, after a
confirmation question. It shows on states `draft`, `sent` and `sale` when the order is not locked
(`sale/views/sale_order_views.xml` L375–384). The list view's mass cancel (`sale.mass.cancel.orders`,
`sale/wizard/mass_cancel_orders.py`) only calls `action_cancel` on the selected orders. *Set to Quotation*
(`action_draft`, L1522) brings a cancelled order back to `draft`.

**Locking.** With *Sales › Settings › Lock Confirmed Sales* on (group `sale.group_auto_done_setting`), every order is
locked when it is confirmed (`action_confirm` L1650, `_should_be_locked` L1656–1660). Only a Sales Administrator can
unlock (the *Unlock* button is limited to `sales_team.group_sale_manager`, `sale_order_views.xml` L365–369). Whether
the client's Odoo has the setting on decides whether a plain `action_cancel` can work at all (question Q-C1).

**The confirmation question is the only guard.** Standard Odoo does not check, before cancelling, whether goods were
delivered, invoiced or manufactured. §1.3–§1.5 show what it does to each.

### 1.3 What happens to the deliveries

**Standard.** `sale_stock` extends `_action_cancel` (`sale_stock/models/sale_order.py` L247–262). For an order in
`sale` state it collects the documents upstream of the order's moves, so it can warn them. It calls `action_cancel` on
every transfer of the order **that is not `done`**, then logs a "cancelled order" exception note on those upstream
documents, and calls the `sale` method above. A transfer's `action_cancel` (`stock/models/stock_picking.py` L832–840)
cancels its moves (`stock.move._action_cancel`, `stock/models/stock_move.py` L2284–2324): reservations are released and
picked quantities reset.

| Delivery state | What a sales-order cancel does to it |
|---|---|
| `draft` | cancelled |
| `waiting` (waits for another operation, e.g. pick → pack → ship, or a manufacturing order) | cancelled; the link to the operation it waited for is broken (§1.4) |
| `confirmed` (waiting for stock) | cancelled |
| `assigned` (Ready: stock reserved, perhaps already picked and packed) | cancelled; the reservation is released and picked quantities are reset. The goods are still on the packing bench, and someone must put them away |
| `done` | **left as it is.** A done move cannot be cancelled: `_action_cancel` raises *"You cannot cancel a stock move that has been set to 'Done'. Create a return in order to reverse the moves which took place."* (L2285–2286). `sale_stock` filters done transfers out, so the order is cancelled while its done deliveries stand |
| "partly done" (a done delivery + a backorder) | the done part stays done; the backorder is cancelled |

So standard Odoo **will** cancel an order whose goods have left the warehouse. The order then reads *Cancelled*, the
delivered quantity stays on its lines and no return exists. For the eStore that is the wrong outcome: goods that left
are a return (§2), not a cancel.

### 1.4 Manufacturing (and purchase) orders linked to the order

**Standard.** An eStore product made to order (route *Manufacture* + *Replenish on Order (MTO)*) gives a delivery move
whose origin is the MO's finished-product move (`move_orig_ids`). When the delivery move is cancelled
(`stock/models/stock_move.py` L2296–2324):

- A move's `propagate_cancel` (default on, `stock_move.py` L146–148) pushes its cancel **downstream** only, to the
  moves that follow it (`move_dest_ids`, L2298–2302). A delivery is the last move, so nothing is pushed upward.
- The link is cut: the moves become *make to stock* (`procure_method`), `move_orig_ids` cleared.
- Only if the system parameter **`stock.cancel_moves_origin`** is true does Odoo also cancel the origin moves that are
  not done (L2292, L2308–2309). This parameter is on no settings screen (Settings › Technical › System Parameters).
  Even then it cancels moves, not the MO record itself.
- The MO is warned instead: the note logged in §1.3 goes "up" to the first open upstream document. For a move made by
  an MO that is not done or cancelled, that document is the MO, with its responsible user
  (`mrp/models/stock_move.py` L565–569, `_get_upstream_documents_and_responsibles`).

So after a sales-order cancel **the MO carries on**, and its product goes to stock when it is finished. For a
personalised garment (a print name) that stock cannot be sold again. That is the Odoo team's point about orders in
production.

Cancelling the MO itself is a separate action (`mrp.production.action_cancel`, `mrp/models/mrp_production.py`
L2012–2016). It is refused only for a `done` MO. An MO in `progress` can be cancelled, and the components already
consumed stay consumed.

A product bought to order (*Buy* + MTO) behaves the same way: the purchase order is not cancelled and is warned through
the same note. The eStore sells no such product as far as we know (question Q-C3).

### 1.5 Invoices

**Standard.** `_action_cancel` cancels **draft** invoices only (L1809–1810). A **posted** invoice stays. Reversing it
is accounting's job: the invoice's *Credit Note* button (`account.move.reversal`, `account/wizard/account_move_reversal.py`).
The eStore's orders are invoiced in Odoo (plugin reference §8.3, progress *Invoiced*), and an order on account may be
invoiced before the cancel is asked for.

### 1.6 Access rights

Odoo 20 keeps access rights and record rules together in `security/ir.access.csv` (one row per group and operation,
with an optional domain).

| What a cancel touches | Who may (Odoo 20) | Source |
|---|---|---|
| write `sale.order` | `sales_team.group_sale_salesman` (*Sales / User: Own Documents Only*): create, read, write on orders **where `user_id` is them or empty**; `group_sale_salesman_all_leads`: all orders; `group_sale_manager`: all, with delete | `sale/security/ir.access.csv` L32–34 |
| cancel the order's transfers (write `stock.picking`, `stock.move`) | `stock.group_stock_user` (*Inventory / User*) | `stock/security/ir.access.csv` L8 |
| cancel a draft invoice (write `account.move`) | the invoicing groups (`account.group_account_invoice`) | `account/security/ir.access.csv` |
| unlock a locked order | `sales_team.group_sale_manager` (the button's group) | `sale/views/sale_order_views.xml` L365–369 |
| every record | the multi-company rule: only records of the user's allowed companies | `sale_order_comp_rule`, `stock_picking_rule` |

`sale_stock` cancels the transfers **without `sudo()`**, so a direct `action_cancel` call needs both the sales right
and the inventory right.

### 1.7 Calling it over JSON-2

**Standard.** The external API is `POST /json/2/<model>/<method>`, with the API key as a bearer token, the record ids
in `ids` and the method's parameters by name (documentation `developer/reference/external_api.rst` L25–52; controller
`rpc/controllers/json2.py`). Each call runs in **its own transaction**, committed when it succeeds and rolled back when it
fails (`external_api.rst` L416–435). Only public methods can be called. A method whose name starts with `_`, or that is
marked `@api.private`, is refused with *"Private methods … cannot be called remotely"* (`odoo/orm/models.py` L199–209).

A direct cancel would therefore be:

```
POST /json/2/sale.order/action_cancel
{ "ids": [<sale.order id>, ...] }
```

**Why we should not do that.**

- The eStore does not know Odoo's ids. It knows its order number, and Odoo splits one eStore order into one sales order
  per branch and destination (plugin reference §8). The eStore would first `search_read` `sale.order`, which needs
  read rights it does not have today.
- The integration user would need *Sales / User* (with the "own orders" rule, it could cancel only orders whose
  salesperson is that user or nobody) plus *Inventory / User*. That is write access to every sales order and transfer
  the user can see. A leaked key could then cancel or change any of them (manager question Q10).
- `action_cancel` checks nothing that matters to us (§1.3–§1.5), so every check would have to live in the eStore,
  read through further rights.

**Addon.** The addon already takes orders this way: `estore.store/estore_import_order` and `estore_order_status` run
inside Odoo with the rights they need, so the integration user has no write right on `sale.order` (plugin reference
§8). A cancel should follow the same pattern:

```
POST /json/2/estore.store/estore_cancel_order
{ "store_id": 3, "order_number": "NOP-5055", "reason": "Cancelled in the eStore by <admin>" }
```

The parameters follow the addon's two methods today (`estore_order_status` takes `store_id` and `order_number`;
`OdooApiService.cs` L743).

What the addon method would do, as one transaction:

1. Find the sales orders this store's import made for `order_number`. None: answer `found: false`.
2. Check every one of them, and refuse the whole cancel if any check fails (one eStore order is cancelled whole or not
   at all):
   - not `locked` (or unlock it, if the Odoo team allows that for eStore orders: Q-C1);
   - no `done` outgoing transfer;
   - no posted customer invoice (`account.move` with `move_type = "out_invoice"` and `state = "posted"`);
   - no linked MO in `progress`, `to_close` or `done` (Q-C2 for an MO that is only `confirmed`).
3. If all pass: cancel each order with `action_cancel()` under `sudo()`, so the integration user needs no sales or
   inventory right, and, depending on Q-C2, cancel the linked MOs that have not started. Post the reason in each
   order's chatter.
4. Answer in the same shape as `estore_order_status`, plus `cancelled: true`, or `cancelled: false` with a `refusal`
   code per order (`locked`, `delivered`, `invoiced`, `in_production`) and a readable message. Calling it again on an
   order already cancelled answers `cancelled: true` and changes nothing, so the eStore can safely send it twice.

### 1.8 Recommended design: what goes to Odoo automatically

Today an order cancelled (or deleted) in nop after it was sent is listed under *To cancel in Odoo* on the plugin's
Orders page, and a person cancels it in Odoo (plugin reference §8.6).

| Case in the eStore | Recommendation | Why |
|---|---|---|
| cancelled in nop **before** it was sent | nothing goes to Odoo (as today: a cancelled order is never sent, §8.4) | Odoo has nothing |
| cancelled in nop after it was sent; Odoo's last status shows **no done delivery and no invoice** | **automatic**: the scheduled task calls `estore_cancel_order`; on `cancelled: true` the send row records it, and the next status read shows *Cancelled in Odoo* | the standard cancel is clean in that state: only not-done transfers and draft invoices are touched |
| the call is refused `in_production` | **manual**: stays on *To cancel in Odoo* with Odoo's reason | whether a started MO is scrapped, finished to stock or kept for a reorder is a production decision |
| refused `delivered` (some or all goods have left) | **manual**, and the eStore should not cancel such an order at all: what came back is a **return** (§2) | standard Odoo would cancel it and leave the delivery done, which records nothing that happened |
| refused `invoiced` | **manual**: accounting reverses the invoice (credit note) and cancels the order | a posted invoice is never touched by a cancel |
| refused `locked` | **manual**, unless Q-C1 allows the addon to unlock | unlocking is a Sales Administrator's right |
| part of an order (one line, one packname, one destination) | **manual** (not offered by the eStore) | nop cancels whole orders only; Odoo would need line quantity changes, which is another method |

Two points for the later spec, on the eStore side:

- **When the call is made.** nop's admin *Cancel order* changes the order at once and cannot wait for Odoo. The send
  row should therefore record a *cancel requested* state that the scheduled task works on, with the same retry rules
  as a send (plugin reference §8.3). A refusal is shown on the Orders page and the admin's Odoo card, with Odoo's
  reason.
- **Warn before cancelling.** The admin's Odoo card already holds the last status (§9.4). When it shows a done
  delivery, an invoice or an order in production, the card can warn that the cancel will not reach Odoo
  automatically, before the admin cancels.

---

## 2. Customer returns (P31)

### 2.1 How a return is made

**Standard.** The return is made from the done delivery:

1. **Return** on a `done` delivery (the button shows only on a done transfer, `stock/views/stock_picking_views.xml`
   L190) calls `stock.picking.action_return()` (`stock/models/stock_picking.py` L842–851). That calls `_create_return()`
   (L1009–1026), which makes a **new draft transfer**: a copy of the delivery with one move per delivered move, each
   with **demand 0** (L972; the 20.0 test `stock/tests/test_stock_return_picking.py` checks the 0) and linked to the
   move it returns (`origin_returned_move_id`).
2. The user enters the quantities coming back, or presses *Return all* (`action_return_all`, L853–866), which sets each
   move to what was delivered less what earlier returns already took back.
3. The user confirms and, once the goods are in, **validates** (`button_validate`). The goods are then moved.

`sale_stock` lets the return carry a **return reason** (`stock.picking.return_reason_id` → model `return.reason`, new
in Odoo 20: `sale_stock/models/return_reason.py`, `sale_stock/models/stock.py` L273, L357–367).

**Documentation differs from the source.** The 20.0 documentation (*Sales › Returns and refunds*,
`content/applications/sales/sales/products_prices/returns.rst`) still describes a *Reverse Transfer* pop-up where the
quantities are set before *Return* creates the transfer. That is the 16–19 `stock.return.picking` wizard. The 20.0
source has no such model: the `stock/wizard/` folder has no return wizard, and the tests call
`picking._create_return()`. The flow is otherwise the same (return from the done delivery, set quantities, validate). We
follow the source. Q-C7 asks the Odoo team to confirm on the client's instance.

**Portal returns (new in Odoo 20, not what we need).** With *Allow Spontaneous Returns* on the company
(`sale_stock/models/res_company.py` L10–11, default validity 14 days), a customer can pick lines and a reason on the
order's portal page and download a **return label**. That only prints the label and posts a note on the order
(`sale_stock/controllers/return_order.py`); it creates no return transfer. The eStore confirms returns itself, so this
setting should stay off for eStore orders (Q-R6).

### 2.2 The return transfer: operation type and direction

**Standard.**

- **Operation type.** The return takes the delivery type's *Returns Type* (`return_picking_type_id`), or the delivery
  type itself when none is set (`_prepare_return_picking_default_values`, L992–1007). A new warehouse sets *Delivery
  Orders* to return through *Receipts*, and *Receipts* to return through *Delivery Orders*
  (`stock/models/stock_warehouse.py` L367–369). An eStore return is therefore a **Receipt**: operation code
  `incoming`.
- **Direction field.** `stock.picking.picking_type_code` is the operation type's code: `incoming`, `outgoing` or
  `internal` (`stock_picking.py` L104–106, `stock_picking_type.py` L73–76). It is the field P27 asks for.
- **Locations.** The return goes from the delivery's destination (the customer location) to the return type's default
  destination when that type is `incoming` (normally `WH/Stock`, or `WH/Input` with two- or three-step receipts);
  otherwise to the delivery's source.
- **Links.** `return_id` points at the delivery it returns (`stock_picking.py` L45–47). Each move has
  `origin_returned_move_id`. `sale_stock` copies the sales order onto the return (`sale_id`) and each move's order line
  (`sale_line_id`) (`sale_stock/models/stock.py` L407–417).

So **a return is one of the order's transfers** (`sale.order.picking_ids` is every transfer whose `sale_id` is the
order). Any status answer built from the order's transfers lists it beside the deliveries. The Odoo team has confirmed
this (P27). Without a direction, the eStore would record a done return as another shipment.

### 2.3 Back to stock, or to the reject bin

Odoo has no "reject" flag on a return. Where the goods go is the destination location of the return's moves, and there
are three standard ways to send them to a reject bin:

| Option | How, in standard Odoo | Effect |
|---|---|---|
| **A. A reject location as the destination** | an internal location, e.g. `WH/Reject`, as a **sibling** of `WH/Stock` (not inside it); the return's moves that are rejected get it as destination before validating | the goods are on hand and counted, but deliveries do not reserve them: a delivery reserves from its source location and that location's children (`WH/Stock`; `stock_quant.py` `_get_gather_domain` L790–799, `child_of`), so a sibling is never taken. Later they can be scrapped, reworked or sent back to a supplier |
| **B. A second return operation type** | e.g. *Returns – Reject*, code `incoming`, default destination `WH/Reject` | the same as A, with the destination coming from the type instead of being set per move; but a return transfer has one type, so a return with both kinds of line becomes two transfers |
| **C. Receive into stock, then scrap** | validate into `WH/Stock`, then **Scrap** from the return (`stock.picking.action_scrap`, `stock_picking.py` L1750–1777) | in Odoo 20 a scrap is a `stock.move` with `is_scrap` (`stock_move.py` L2998–3007) to the company's scrap location (the first location with usage `inventory`, *Inventory adjustment*, `res_company.py` L64–68). The goods leave the stock count and their value is written off at once. This is disposal, not a bin to look at later (documentation `inventory/…/scrap_inventory.rst`) |

**Recommendation: option A**, with the reject location chosen per eStore store (or per warehouse) in Odoo and known to
the addon. It is the "reject bin location" the manager named. It keeps one return transfer per delivery whatever the
mix of lines. It keeps the decision to scrap, rework or return to a supplier inside Odoo, where the stock is.

### 2.4 The delivered quantity, and the refund

**Standard.**

- **Delivered quantity.** Each return move has `to_refund` ("Update quantities on SO/PO"), default **on**, copied from
  the move it returns (`stock_account/models/stock_move.py` L28–30, `stock_account/models/stock_picking.py` L12–15).
  When the return is done, the order line's delivered quantity is reduced by it (`sale_stock/models/sale_order_line.py`
  `_prepare_qty_delivered` L185–210, moves chosen in `_get_outgoing_incoming_moves`). The reduction happens whatever the
  destination, stock or reject.
- **Refund, products invoiced on delivered quantities** (invoice policy *Delivered quantities*): the order line's
  *to invoice* quantity becomes negative. *Create invoice* on the order then makes a **credit note**. Invoices are
  created with `final = True`, and a negative total switches the draft to a refund (`sale/models/sale_order.py`
  L2176–2182).
- **Refund, products invoiced on ordered quantities**, or once the invoice is posted and paid: accounting makes the
  credit note from the invoice (*Credit Note*, `account.move.reversal`). This is what the 20.0 documentation describes
  for a return after invoicing (`returns.rst`, "After invoicing").
- **Before invoicing:** when the return is done before the order is invoiced (policy *Delivered quantities*), the
  invoice simply covers what the customer kept (`returns.rst`, "Before invoicing").

Which invoice policy the eStore products have, and who makes the credit note, is for the Odoo team and the accountant
(Q-R4). It ties in with store credit: the eStore keeps store credit itself (manager, 14 December), so an Odoo credit
note for a returned line has to agree with the store credit the eStore gave for it.

### 2.5 Exchanges in standard Odoo

**Standard.** A return transfer that is `assigned` or `done` shows an **Exchange** button (`stock_picking_views.xml`
L191). `action_exchange()` (`stock_picking.py` L873–891) makes a *return of the return*: an outgoing transfer of the
**same products and quantities**, unlinked from the original moves, confirmed and reserved. It is meant for "same item,
new unit".

**For the eStore:** a replacement can be another size, another style, or the same product with a different print name,
and its price and subsidy are settled in the eStore. The manager decided that the replacement ships as an ordinary
delivery to the usual destination (Q20). The eStore already makes it a new nop order (*exchange replacement*, plugin
reference §8.1 note line "Exchange replacement for order …"), and the send already takes it. **Recommendation:** keep
that, and do not use Odoo's *Exchange* button for eStore returns.

### 2.6 Access rights for a return

| What a return touches | Who may (Odoo 20) |
|---|---|
| create and validate a return transfer, set destinations | `stock.group_stock_user` (*Inventory / User*), the rights the 20.0 return test runs with (`test_stock_return_picking.py` L10–13) |
| set a return reason | `return.reason` is readable by everyone, editable by internal users (`sale_stock/security/ir.access.csv` L18–19) |
| make a credit note | the invoicing groups |

As with the cancel: if the addon does it under `sudo()`, the integration user needs none of these.

### 2.7 How the eStore would send a confirmed return (addon method)

**What the eStore holds per returned line** (CW.Core, `Exchanges_Returns_CreditNotes_Reference.md` §5.2.2, §6.4):

| eStore data | Where | Use in Odoo |
|---|---|---|
| the original order's number | `Order.CustomOrderNumber` of `ReturnCase.OrderId` | finds the sales orders the import made |
| the return's key | `ReturnCase.CaseNumber` (or the case id) | the return's reference in Odoo, and the key that makes a resend harmless |
| the line returned | `ReturnCaseLine.OrderItemId` = the import's `line_id` | finds the order line (`sale.order.line`) |
| the quantity | `ReturnCaseLine.Quantity` | the return quantity |
| accepted | `ReturnCaseLine.Disposition = Accepted` (with nop's `ReturnRequest` status *Return authorized*) | only accepted lines are sent |
| back in stock or reject | worked out at approval from the status, reason and action rules (`ExchangesHelper.IsBackInStock`, `ReturnRequestWorkflowResult.ReturnToStock`); the trace that stays is nop's `ReturnRequest.ReturnedQuantity`, raised to the whole quantity when it goes back to stock (reference §8.1) | the destination: stock or the reject location |
| the reason | `ReturnCase.ReturnReasonId` / the line's return reason (nop's reason text) | Odoo's `return_reason_id`, by name, or the chatter note |
| the delivery it came in | the nop shipments recorded from Odoo carry the delivery's reference (`Odoo_OrderShipment.DeliveryReference`, plugin reference §9.3); a line may have come in several deliveries | optional: Odoo can find it itself (below) |

**One gap on the eStore side.** "Back in stock" is decided at approval and not stored on the case line: what remains is
nop's `ReturnedQuantity`. The later spec should store the decision per line (e.g. a `ReturnToStock` flag or a
disposition location on `ReturnCaseLine`), so the send does not have to work it out again from rules an admin may have
changed since. The other way, reading `ReturnedQuantity`, ties the send to nop's own stock adjustment.

**The addon method (proposed).**

```
POST /json/2/estore.store/estore_import_return
{
  "payload": {
    "store_id": 3,
    "order_number": "NOP-5055",
    "return_number": "RC-000123",
    "note": "Return RC-000123 confirmed in the eStore on 2026-12-14 by <admin>",
    "lines": [
      { "line_id": "5100", "quantity": 1, "disposition": "stock",  "reason": "Wrong size" },
      { "line_id": "5101", "quantity": 2, "disposition": "reject", "reason": "Faulty" }
    ]
  }
}
```

The shape follows `estore_import_order`, whose order goes under `payload` (`OdooApiService.cs` L733–739).

What it would do in Odoo, as one transaction under `sudo()`:

1. `return_number` already imported for this store: answer what was made, change nothing (the same rule as the order
   import).
2. For each line, find the sales-order line with this `line_id` and its **done outgoing** moves. Take the quantity from
   the moves that still have something returnable (delivered less already returned), oldest first. Odoo's own portal
   return computes the same amount (`stock.move._prepare_return_data`, `remaining_delivered_qty`, `sale_stock/models/stock.py`
   L235–250). Refuse the whole return when a line asks for more than is returnable.
3. Group the lines by the delivery they return. For each delivery, `_create_return()` (one return transfer per
   delivery, as standard), set each move's demand to the quantity, set the destination (stock, or the reject location
   of §2.3), set `return_reason_id` when a reason with that name exists, post the note.
4. Validate the return (or leave it *Ready*: Q-R1).
5. Answer, per return transfer: its reference, the delivery it returns (`return_of`), state, and per line the quantity
   and destination. Then answer the same order's `estore_order_status`, so the eStore's kept status is current.

`to_refund` stays on (standard), so the order lines' delivered quantities fall. Invoicing follows §2.4.

### 2.8 The order of events

The manager's order (14 December): the eStore confirms the return; then the exchange's order is sent, the return is
recorded in Odoo, and the returned stock goes back to stock or to the reject bin.

| # | Where | What |
|---|---|---|
| 1 | eStore | The customer asks for a return (CW.Core wizard); the goods come back; an admin checks them and authorises the lines (`ExecuteApprovedLineAsync`). The approval decides credit note and/or exchange, and back in stock or not |
| 2 | eStore | For an exchange: the replacement order is placed (pathway A at once, pathway B when the customer completes it, reference §6.4) |
| 3 | eStore → Odoo | The replacement order goes through the existing send (`estore_import_order`) as any other order, to the usual destination |
| 4 | eStore → Odoo | **New:** the return goes through `estore_import_return`, made by the same scheduled task after the order sends of the run. A return does not wait for its replacement: under pathway B the customer may never complete the replacement, while the goods have already come back |
| 5 | Odoo | The return transfer is validated: goods into stock or into the reject location; delivered quantities fall; refund per §2.4 |
| 6 | Odoo → eStore | The original order's next status read lists the return among its transfers, with `picking_type_code: incoming` and `return_of`. The eStore shows it on the Odoo card and **does not** record it as a shipment (P27) |

Two consequences for the later spec:

- The return send needs its own state per return case (like `Odoo_OrderSend` for orders): not sent, held (e.g. the
  original order was never sent, or was sent before returns existed and its lines carry no `line_id` that Odoo knows),
  failed, refused, sent.
- **Undo.** CW.Core can undo an approval (`UndoReturnRequestApprovalAsync`). Once the return is in Odoo, an undo in the
  eStore does not reach Odoo, so either the undo is refused after the send, or the return is reversed in Odoo by hand.
  Recommendation: refuse the undo once sent, with a message.

### 2.9 What standard Odoo does for us, and what the addon adds

| Need | Standard Odoo 20 | Addon adds |
|---|---|---|
| a return linked to the delivery and order | `action_return` / `_create_return`, `return_id`, `sale_id` | finding the delivery from the eStore line; one call per eStore return |
| back to stock vs reject | the destination location of the return's moves; scrap | the per-line choice from `disposition`; knowing each store's reject location |
| the delivered quantity falls | `to_refund` | nothing |
| refund | credit note from the order (delivered policy) or from the invoice | nothing (accounting), unless Q-R4 wants it automatic |
| a resend is harmless | no | `return_number` as the key |
| the integration user has no write rights | no | `sudo()` inside the method |
| direction in the status answer | the data exists (`picking_type_code`, `return_id`) | adding it to `estore_order_status` |

### 2.10 P27: what the status answer needs

**Addon.** Each entry of `deliveries` in `estore_order_status` gets:

- `picking_type_code`: `outgoing`, `incoming` or `internal`, read from the transfer;
- `return_of`: the reference of the transfer it returns (`return_id.name`), or `false`;
- for an incoming return's items, the destination (`stock` or `reject`), so the eStore can show where the goods went.

**eStore.** The shipment recording (`OdooOrderShipmentRules.SelectDeliveries`, plugin reference §9.3) takes only
`picking_type_code == "outgoing"`. While the field is missing it should take **nothing new**, rather than everything,
once returns can be sent to Odoo. A missing field would then hold shipments back instead of recording a return as a
shipment. Until returns are sent, today's rule stands. The customer's and the admin's Odoo cards show returns apart, as
"Returned on {date}".

---

## 3. What the later spec would build

For orientation only; each is decided in its own spec.

| Side | Work |
|---|---|
| Addon (Odoo team) | `estore_cancel_order` (§1.7); `estore_import_return` (§2.7); `picking_type_code`, `return_of` and the return destination in `estore_order_status` (§2.10); a reject location per store or warehouse (§2.3) |
| Odoo setup (Odoo team) | *Lock Confirmed Sales* decision (Q-C1); invoice policy of eStore products (Q-R4); *Allow Spontaneous Returns* off (Q-R6) |
| Plugin (eStore) | a *cancel requested* state on the send row and the call from the scheduled task, with refusals on the Orders page and Odoo card (§1.8); a send state per return case and the return send (§2.8); the outgoing-only filter on recorded shipments (§2.10) |
| CW.Core (eStore) | the back-in-stock decision stored per case line (§2.7); the approval undo refused once the return is in Odoo (§2.8); a warning before cancelling an order Odoo cannot cancel automatically (§1.8) |

---

## 4. Questions for the Odoo team

Each has our recommendation. The numbers are this document's own (C = cancel, R = returns).

**Q-C1. Is *Lock Confirmed Sales* on in the client's Odoo?** When it is, every confirmed order is locked, and a cancel
is refused until a Sales Administrator unlocks it. *Recommendation:* the addon's cancel may unlock an eStore order
itself when every other check passes, and say so in the chatter. If the client wants locked orders to stay a human
decision, the addon refuses with `locked` and the order is cancelled by hand.

**Q-C2. What should happen to a manufacturing order when its eStore order is cancelled?** Standard Odoo leaves the MO
running and only notes the cancel on it (§1.4). *Recommendation:* the addon refuses the cancel when any linked MO has
started (`progress`, `to_close`, `done`): that is "in production". When the MO is only `confirmed` (not started), the
addon cancels it with the order, since a personalised item made to stock cannot be sold. If the client prefers that
every MO is a human decision, the addon refuses on any linked MO that is not cancelled.

**Q-C3. Are any eStore products bought to order (Buy + MTO) or dropshipped?** A cancel would leave the purchase order
open, as with an MO. *Recommendation:* if any are, the addon refuses the cancel when the purchase order is confirmed,
and an Odoo user decides.

**Q-C4. Is the reason for a refused cancel useful to your team as a chatter note too?** *Recommendation:* yes: the
addon posts "Cancel requested by the eStore, refused: delivered" on the order, so the person who handles it sees why it
was not done automatically.

**Q-R1. Should the addon validate the return straight away, or leave it *Ready* for the warehouse to validate?** The
manager's order says the eStore confirms the return after checking it. *Recommendation:* validate straight away when
the goods are checked by the people who use the eStore's admin. If the goods physically arrive at the Odoo warehouse
and are checked there, leave the return *Ready* and let the warehouse validate it on arrival. The eStore's confirmation
then only says what is expected.

**Q-R2. Where is the reject bin?** *Recommendation:* option A of §2.3: an internal location per warehouse, beside
`WH/Stock` (not inside it), named in the addon's store settings, so rejected goods are counted but never reserved for a
delivery. Scrapping, reworking or returning them to a supplier stays an Odoo decision.

**Q-R3. Return reasons.** Odoo 20 has a `return.reason` list. *Recommendation:* the eStore sends its reason text; the
addon sets `return_reason_id` when a reason of that name exists and puts the text in the note otherwise. Whether the two
lists should be kept the same is your choice.

**Q-R4. Refunds.** Are eStore products invoiced on delivered or on ordered quantities, and who makes the credit note
for a return? *Recommendation:* leave the credit note to accounting at first (standard). If products are invoiced on
delivered quantities and the return is done before invoicing, the invoice is simply smaller (§2.4). Tell us whether a
credit note made in Odoo for a return must be reported to the eStore. The eStore gives the customer store credit or a
replacement itself, and the two must not both pay.

**Q-R5. The status answer.** Can `estore_order_status` add `picking_type_code` and `return_of` to each entry of
`deliveries`, and the destination (stock or reject) to a return's items (§2.10)? *Recommendation:* yes, before the first
return is sent. Without them the eStore cannot tell a return from a delivery.

**Q-R6. Portal returns.** Odoo 20's *Allow Spontaneous Returns* lets a customer print a return label from Odoo's portal
(§2.1). *Recommendation:* keep it off for the companies whose orders come from the eStore, so returns are asked for in
one place only.

**Q-C7 (both). Do any installed apps or customisations change these flows?** For example Enterprise apps, the client's
own modules, or a *Return* button that still opens a *Reverse Transfer* window on your instance. *Recommendation:* tell
us of any, since this research reads the standard 20.0 source.

---

## 5. Not covered

- Partial cancels (one line or one destination of an order).
- Returns of orders sent before the import kept `line_id` (none in production: the send of `2026_12_02_DATA_2.0` sends
  `line_id` on every line).
- The accounting of store credit against Odoo credit notes (manager question Q5, settled as "store credit stays in the
  eStore").
- Odoo's *Repair* app (repair instead of return).

## 6. Sources

Odoo source, branch `20.0`, commit `1bcd3d7dd296bb72b02d5f07f97d026e1feaeb6d`. Each path opens at
`https://github.com/odoo/odoo/blob/1bcd3d7dd296bb72b02d5f07f97d026e1feaeb6d/<path>`.

| Path | Read for |
|---|---|
| `addons/sale/models/sale_order.py` | states (L26–31), `locked` (L95–97), `action_draft` (L1522), lock on confirm (L1650–1660), `action_cancel` / `_action_cancel` (L1802–1811), refunds from `_create_invoices` (L2176–2182) |
| `addons/sale/views/sale_order_views.xml` | the Cancel and Unlock buttons (L365–384) |
| `addons/sale/wizard/mass_cancel_orders.py` | the list's mass cancel |
| `addons/sale/security/ir.access.csv` | sales order rights (L29–35) |
| `addons/sale_stock/models/sale_order.py` | `_action_cancel` (L247–262), `_is_portal_return_allowed` (L274) |
| `addons/sale_stock/models/sale_order_line.py` | delivered quantity (L185–210, L340–360) |
| `addons/sale_stock/models/stock.py` | return data (L235–250), `return_reason_id` (L273), `_create_return` (L357–367), return defaults (L407–417) |
| `addons/sale_stock/models/return_reason.py`, `res_company.py`, `controllers/return_order.py` | return reasons, portal returns |
| `addons/stock/models/stock_picking.py` | states (L54–60), `return_id` (L45–47), `picking_type_code` (L104–106), `action_cancel` (L832–840), `action_return` (L842–851), `action_return_all` (L853–866), `action_exchange` (L873–891), return values (L941–1007), `_create_return` (L1009–1026), `action_scrap` (L1750–1777) |
| `addons/stock/views/stock_picking_views.xml` | Return and Exchange buttons (L190–191) |
| `addons/stock/models/stock_quant.py` | reservation from a location and its children (L790–799) |
| `addons/stock/models/stock_move.py` | `propagate_cancel` (L146–148), `_action_cancel` (L2284–2324), upstream documents (L2585–2594), `_action_scrap` (L2998–3007) |
| `addons/stock/models/stock_picking_type.py`, `stock_warehouse.py`, `res_company.py` | operation codes (L73–76), return types (L367–369), scrap location (L22–23, L64–68) |
| `addons/stock/security/ir.access.csv` | transfer rights (L8) |
| `addons/stock/tests/test_stock_return_picking.py` | how 20.0 creates a return (L10–13, L45–55) |
| `addons/stock_account/models/stock_move.py`, `stock_picking.py` | `to_refund` (L28–30; L12–15) |
| `addons/mrp/models/mrp_production.py`, `stock_move.py` | MO states (L182–188), MO cancel (L2012–2016), the MO as upstream document (L565–569) |
| `addons/rpc/controllers/json2.py`, `odoo/orm/models.py` | the JSON-2 endpoint; private methods refused (L199–209) |

Odoo documentation, branch `20.0`, commit `3e36c432c5f4ffe86e1d6be3219f6ad0ede7dd57`
(`https://github.com/odoo/documentation/blob/3e36c432c5f4ffe86e1d6be3219f6ad0ede7dd57/<path>`):

| Path | Read for |
|---|---|
| `content/applications/sales/sales/products_prices/returns.rst` | returns before and after invoicing; credit notes (still shows the old *Reverse Transfer* window, §2.1) |
| `content/applications/inventory_and_mrp/inventory/warehouses_storage/inventory_management/scrap_inventory.rst` | scrap orders and the scrap location |
| `content/developer/reference/external_api.rst` | JSON-2 request (L25–52), one transaction per call (L416–435) |
