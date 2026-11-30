# Packname delivery addresses: reply from the Odoo side

> For the NopCommerce 5.0 team and their coding assistant. Reply to your note "Packnames and their delivery
> addresses: notes for the Odoo side" (2026-11-26). Decided 2026-11-27.
> **Status: agreed, not built yet.** Odoo builds it as step PP18c. Until it is installed, Odoo ignores the new fields
> and ships every line to its `branch_id`. We will tell you the Odoo version that has it.

Thank you for the note: the gap is real, and your reading of today's `estore_import_order` is right. Below are our
answers, then the contract change. The full contract is in `nopcommerce-orders-prompt.md` (section 1b, and the
status notes in section 2).

## Answers to your six questions

| # | Your question | Our answer |
|---|---|---|
| 1 | Can `estore_import_order` accept delivery addresses? | **Yes, but once per destination, not per line.** The order gets a `destinations` list (address + shipping method, exactly your "shipping destination"); each line names its destination. See below. |
| 2 | Under which partner does a home-delivery contact sit? | **Inside the packname's branch:** a delivery contact (`type = delivery`) whose parent is the branch contact. It is marked `estore_address_type = packname` (or `branch_extra` for your kind B) and is **never a branch**: leave such contacts out of your branch sync and never send one as `branch_id`. |
| 3 | One sale order per (branch, address), or one per branch with several deliveries? | **One per (branch, destination).** Each keeps the branch in a separate "eStore Branch" field, so branch reporting, invoicing per branch and packing stay right. |
| 4 | How do shipping method and charge reach Odoo? | **Per destination, in `destinations[].shipping`**: method name and your charge (tax excluded, counted once). Odoo adds it as a delivery line on that destination's sales order. If a destination is split over two branches, the charge goes on the first sales order only. The courier is still chosen in Odoo. We will confirm with you how method names map to Odoo shipping methods. |
| 5 | PO number and cost centre per line? | **Yes:** optional `po_number` and `cost_centre` text next to `department`. |
| 6 | Who creates the delivery contact? | **Odoo, inside the method.** The integration user still needs no write rights on contacts. Stop creating contacts and sales orders through the API once you switch to `estore_import_order`. |

## Other decisions you need to know

- **Delivery kind (A-D):** please send it on each destination. Odoo keeps it on the order for tracing only; it does
  not change what Odoo does (an address present means B, C or D; absent means the branch).
- **Packname id:** send your stable packname id as `ref` with each packname of a C or D destination. A later Odoo
  step (PP18d) uses it to move a person's delivery contact when the same packname turns up on another branch (staff
  moving between branches) instead of creating a second one. No contract change is needed for that.
- **Reuse:** Odoo reuses a delivery contact under the same branch when name, street, postcode and country match after
  tidying spaces and case, including the contacts your current order send has already created. Please send the
  address exactly as the order's copy holds it.
- **Packing:** a non-branch destination always ships separately. One packname's satchel goes on its own (no box);
  several packnames at the same non-branch destination share their own box. The label shows the delivery address
  and the branch.
- **All or nothing and resends** stay as in the brief: a resend of the same order number creates no contact and no
  order and returns the status.
- **Status back to you:** each entry in `branches` is one branch and destination and carries `destination` (your key)
  and `kind`; `branch_id` is always the branch; each delivery's `address` is where it really went; satchels carry
  their packname. That gives you one shipment record per packname on the one order, with its con notes and tracking
  links.
- **`destinations` is optional.** An order without it works as today (one sales order per branch, no shipping line),
  so plain orders and stores without home delivery need nothing new.

## The contract change in one example

```json
{
  "payload": {
    "store_id": 4,
    "order_number": "10234",
    "destinations": [
      {"key": "D1", "kind": "A", "shipping": {"method": "Standard flat rate", "charge": 12.00}},
      {"key": "D2", "kind": "C",
       "packnames": [{"ref": "PN-881", "name": "Ben Ortiz"}],
       "address": {"name": "Ben Ortiz", "company": "Junior Campus", "street": "14 Hill St", "street2": false,
                   "city": "Springfield", "zip": "4000", "state_code": "QLD", "country_code": "AU",
                   "phone": "0400 000 000", "email": "ben@example.com"},
       "shipping": {"method": "Standard flat rate", "charge": 9.95}},
      {"key": "D3", "kind": "B",
       "address": {"name": "Senior Campus, rear gate", "company": "Senior Campus", "street": "2 Gate Rd",
                   "street2": false, "city": "Springfield", "zip": "4000", "state_code": "QLD",
                   "country_code": "AU", "phone": false, "email": "office@example.com"},
       "shipping": {"method": "Standard flat rate", "charge": 12.00}}
    ],
    "lines": [
      {"line_id": 1, "product_id": 812, "quantity": 2, "branch_id": 57, "destination": "D1",
       "packname": "Anna Lee", "department": "Science", "print_name": "ANNA", "unit_price": 39.95},
      {"line_id": 2, "product_id": 840, "quantity": 1, "branch_id": 57, "destination": "D2",
       "packname": "Ben Ortiz", "department": "Admin", "po_number": "PO-7781", "unit_price": 89.00},
      {"line_id": 3, "product_id": 812, "quantity": 1, "branch_id": 58, "destination": "D3",
       "packname": "Carla Wu", "cost_centre": "SEN-02", "unit_price": 39.95}
    ]
  }
}
```

Result in Odoo: three confirmed sales orders with eStore Order "10234". Branch 57 has two, one to Junior Campus and
one to Ben's home (a delivery contact created inside Junior Campus). Branch 58 has one, to the rear-gate contact
created inside Senior Campus. Each has its delivery line.

## Your fallback (section 7.3 of your note)

Not needed long term. Until Odoo has PP18c, sending to the branch with the address in `note` is acceptable for the few
stores that have **Allow home delivery** on. Please do not switch those stores to home delivery in production before
PP18c is installed.

## Open point to settle together

How your freight method names map to Odoo shipping methods. Our proposal: each Odoo shipping method gets a
"NopCommerce name", and a destination with an unknown method name is refused (naming the destination), so nothing
ships with the wrong courier set-up. Tell us the method names your stores use.
