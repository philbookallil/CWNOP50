# Packname delivery addresses: follow-up from the eStore side

> For the Odoo team and their coding assistant. Reply to your "Packname delivery addresses: reply from the Odoo side"
> (decided 2026-11-27). Written 2026-11-27 from the eStore (nopCommerce 5.00) code.

Thank you. We agree with the design: one `destinations` list per order, each line naming its destination, matches how
the eStore already groups shipping (same delivery address and same shipping method = one destination). We will build
our side to it.

Six points are still open before we can write our change. Each has our suggestion.

## Questions

| # | Point | Our suggestion |
|---|---|---|
| 1 | **The full contract.** Your reply points to `nopcommerce-orders-prompt.md`, section 1b and section 2. Our copy (26 November) has no section 1b and does not show `destinations`, `kind` or the new status fields. | Please send the current file. We will build from it and drop the older copy. |
| 2 | **Plain orders.** An order without packnames (a store without packnames, or a customer with none) also has a delivery address, often from the customer's own address book and unknown to Odoo, and a shipping charge. It can also be **pickup in store**. Sent without `destinations`, its goods would go to the branch and the charge would be lost. | The eStore sends **one destination for every plain order** too. Please confirm that `destinations` is accepted on an order whose lines have no `packname`, and tell us what to send for pickup in store. We suggest `"kind": "P"`, no `address`, and no shipping line. |
| 3 | **What `kind` does.** Your reply says the kind is kept "for tracing only" and changes nothing, but a new contact is marked `estore_address_type = packname` or `branch_extra`, which can only come from the kind. Two cases are not covered: kind **D** (an address from the packname's login account, normally the employee's own address book), and a plain-order destination, which has **no packname** to send as `ref`. | Please confirm the mapping: **B → `branch_extra`, C and D → `packname`**, and the mark for a plain order's address (we suggest `packname`, or a third value such as `customer`). Please confirm that `packnames` may be empty or absent on a plain order's destination. |
| 4 | **Reuse of the contacts our current send created.** You reuse a contact "under the same branch". Our current order send creates its delivery contacts with `parent_id` = the branch's **head-office company**, not the branch contact. So they will not be found under the branch. | Either also match a contact under the head-office company (and move it under the branch), or clean those contacts up on the staging instance before PP18c is tested. Either is fine for us. Only the staging instance has them; the eStore 5.00 is not live. |
| 5 | **Before PP18c, the new fields are ignored silently.** An order sent with `destinations` to an Odoo without PP18c returns success, and every line ships to its branch. Nothing tells us the addresses were dropped. | Please return something we can check: for example the addon version in every response, or `destinations` echoed back in the status. The eStore will then refuse to send an order with non-branch destinations to an Odoo that cannot take them, instead of shipping it to the wrong place. |
| 6 | **Shipping method names.** The name we send is the eStore freight method's **name**, as the store administrator typed it. It is free text and can be renamed in the eStore. | We agree with your proposal: a "NopCommerce name" on each Odoo shipping method, and an order with an unknown name refused, naming the destination. A rename then fails loudly, which is what we want. We will send you the method names each store uses (they come from each store's freight set-up, which we are collecting). |

## What the eStore will do on its side

So that both assistants work from the same assumptions:

- **Branch sync.** It reads every delivery contact (`type = delivery`) of a customer company as a branch. It will skip
  any contact that has `estore_address_type` set, so a packname or extra address never becomes a branch. **The
  integration user must be able to read `estore_address_type` on `res.partner`.** Until that field exists, the sync
  cannot tell the two apart. This also stops a problem today: the contacts our current order send creates under the
  company are read back as branches.
- **Kind.** The eStore will record the kind (A, B, C, D, or pickup) when the order is placed, rather than work it out
  at send time. An address is sent only for B, C and D, exactly as the order's copy holds it.
- **Destination key.** Each destination's `key` is stable for the order (the same on every resend), so the status you
  return can be matched back to it.
- **Shipping charge.** Sent once per destination, tax excluded. The destination charges add up to the order's shipping
  total. (Our current send can count one destination's charge more than once; the new send does not.)
- **`po_number` and `cost_centre`.** Sent as text on each line when the packname has them, as they were when the
  order was placed.
- **Old send retired.** Once we switch to `estore_import_order`, the eStore stops creating contacts and sales orders
  through the API.
- **Home delivery in production.** No store will have **Allow home delivery** on in production before PP18c is
  installed. The eStore 5.00 is not in production yet, so we expect to wait for PP18c and send `destinations` from
  the start, with no `note` fallback.
