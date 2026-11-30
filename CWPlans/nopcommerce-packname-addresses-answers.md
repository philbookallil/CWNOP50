# Packname delivery addresses: eStore answers to the PP18c list

> For the Odoo team and their coding assistant. Answers from the eStore (nopCommerce 5.00) side to your list of PP18c
> points, which folded in our follow-up of 2026-11-27. Written 2026-11-29 from the eStore code.

In short: **all recommended, except item 1 and the method name in item 16**, with additions to items 15, 17, 18, 19 and 9.
The reason for the exceptions is first.

## 1. Shipping is a fee, not a method

The shipping charge in the eStore is **our allocated fee**. It has nothing to do with the courier or the shipping
method. That changes three things.

- **No mapping of method names (your item 1, our earlier point 6).** Add the fee on **one freight-fee product**. Send
  the method name as text only, for example as the line description. Odoo picks the courier from its own packing and
  shipping settings. An unknown name is then nothing to refuse, so drop the "NopCommerce name" on Odoo shipping methods.
  We take back our point 6, where we agreed to the refusal. (The eStore's current order send already works this way:
  one delivery product, with the method name as the line text.)
- **Pickup (your item 16).** No "Pickup in store" method is needed. `"kind": "P"` alone tells Odoo the order is
  collected.
- **One destination per delivery address.** The eStore groups shipping by address **and** fee method. Since the
  method means nothing to Odoo, the eStore will send **one destination per delivery address** and add up the fees of
  the packnames at that address. Two packnames at one address therefore never become two sales orders to the same
  place.

## 2. Splitting an order is the eStore's job

If a client wants an eStore checkout split into separate orders, the eStore will split it and send each part as its own
order, with its own `order_number`. Odoo treats them as ordinary separate orders. **This needs nothing in the contract
and is not part of PP18c.**

## 3. Answers, item by item

| # | Your recommendation | eStore answer |
|---|---|---|
| 1 | Refuse an unknown shipping method name | **No.** One freight-fee product; the method name is text only (section 1) |
| 2 | Archive the contacts our current send created on staging, with a Web Shell script | **Agreed.** Our branch sync also reads archived contacts and makes their eStore branches inactive, so the wrong branches go inactive on its next run. We will stop sending orders to staging with the current send, so no new ones appear |
| 15 | `destinations` allowed on any order; `packnames` empty or absent; plain-order address marked `customer`, inside the line's branch | **Agreed.** It needs its own kind (D requires `ref`, and a plain order has no packname). We suggest **`"kind": "E"`**: the customer's own address, address required, no `ref`. A plain order sent to the branch's own address is kind A |
| 16 | Pickup: branch as customer and delivery contact, no shipping line, "Pickup" on label and status, collected at the warehouse | **Agreed**, without the pickup method name (section 1) |
| 17 | B → `branch_extra`; C and D → `packname`; plain → `customer`; A and P → no new contact | **Agreed**, with **E → `customer`** |
| 18 | `"contract_version": 2` in every answer of both methods once PP18c is in; unknown fields refused from PP18c on | **Agreed, with one addition.** The eStore must know the version **before** it sends an order. Please put it in **every** `estore_order_status` answer, including one for an order number Odoo does not know and error answers. The eStore will ask once per send run and will not send non-branch destinations without version 2. Refusing unknown fields is what we want: any new field becomes a version change both sides agree on |
| 19 | `estore_address_type` readable by the integration user; nop switches its filter on together with PP18c | **Agreed, but no switch to time.** Before each branch sync the eStore asks Odoo whether `res.partner` has `estore_address_type` (`fields_get`) and filters on it only when it does. Please confirm the integration user may call `fields_get` on `res.partner` |
| 2 (GST) | GST added to the shipping charge from the shipping method's product | **Agreed**, from the freight-fee product. The eStore sends the fee tax excluded |
| 3 | A shipping line even at $0 | Agreed |
| 4 | Contact name = the address name; the company field not stored separately | Agreed. The eStore sends the person's first and last name as `name` |
| 5 | Phone and email stored on the contact | Agreed |
| 6 | A new address for the same person creates a new contact; the old one stays | Agreed |
| 7 | Unknown country refuses the line; unknown state left empty with a note | Agreed. The eStore sends ISO country and state codes |
| 8 | Packname and customer addresses hidden from Contacts by default | Agreed (Odoo side) |
| 9 | Order checks: destination missing or unknown; address missing for B, C or D; `ref` missing for C or D; no packname allowed on plain orders | **Agreed**, plus: **E requires an address and no `ref`** |
| 10 | Each destination follows the client's packing and shipping settings | Agreed (Odoo side) |
| 11 | Status keeps `branches`, with `destination` and `kind` on each entry | Agreed |
| 12 | Test data: Summit order NOP-50031 (branch line, home delivery, rear gate), a plain-order pickup, a repeat order that reuses the contact | **Agreed.** We will place the same orders on our test site so both sides test the same case. We will tell you if no eStore store uses pickup, in which case that case can be dropped |
| 13 | Delivery: `cityweb_estore` 20.0.3.0.0, full tests, then `TEST` | Agreed (Odoo side) |

## 4. The kinds, as both sides will use them

| Kind | Where the goods go | Address sent | `packnames` / `ref` | New contact marked |
|---|---|---|---|---|
| A | The branch contact itself | no | optional | none |
| B | Another address of the branch | yes | optional | `branch_extra` |
| C | The packname's own address | yes | required, with `ref` | `packname` |
| D | An address of the packname's login account | yes | required, with `ref` | `packname` |
| E | A plain order's address from the customer's own address book | yes | empty or absent | `customer` |
| P | Pickup in store (plain orders only) | no | empty or absent | none |

Please send the updated contract (sections 1b and 2) once these answers are in, and we will build from it.
