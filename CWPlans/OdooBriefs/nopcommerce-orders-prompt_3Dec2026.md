# Prompt for the NopCommerce 5.0 project: send orders to Odoo and show their status

> Copy everything below the line into the NopCommerce 5.0 coding assistant.
> (This is for the new NopCommerce 5.0 site. It has nothing to do with Inventory Connect.)

---

## What to build

A NopCommerce 5.0 plugin part that:

1. **Sends each paid order to Odoo once, as a whole**, with every line's branch, packname, department, Print Name,
   PO number and cost centre, and the order's delivery addresses and shipping fees (`destinations`). Odoo splits the
   order itself: one Odoo sales order per branch and delivery address (all or none).
2. **Reads the order's status back from Odoo** (branch orders, deliveries with address, courier, con note numbers
   and tracking links, boxes and packnames, what is still to come, invoices) and shows it to the customer and to
   store admins, including the invoice number(s).

NopCommerce always calls Odoo. Odoo never calls NopCommerce.

The stores, departments and products are already synced from Odoo (sync revision, see the existing sync code).
This part only adds orders.

## Connecting to Odoo (Odoo 20)

- Use the Odoo **JSON-2 API**: `POST https://<odoo-host>/json/2/<model>/<method>`
  - Headers: `Authorization: bearer <API key>`, `Content-Type: application/json`, and
    `X-Odoo-Database: <database>` when the server has several databases.
  - The body is a JSON object with the method's arguments by name.
  - The answer is the method's result as JSON. An error answers with an HTTP error code and a JSON body with a
    `message` (show it to an admin, log it, and retry later only for network errors or HTTP 5xx).
- The API key belongs to the Odoo user in the group **eStore / Integration** (the same user the product sync
  uses). That user can read the catalogue and call the two order methods below. It cannot change anything else.
- Keep the Odoo host, database and API key in the plugin settings (per NopCommerce installation), never in code.

## IDs you need (all Odoo IDs)

| What | Where it comes from in Odoo | Notes |
|---|---|---|
| Store | `estore.store` `id` | Each NopCommerce store is mapped to one Odoo store (existing sync). |
| Product | `product.product` `id` (the **variant**: colour / size) | Not the `product.template` id. Read `product.product` with `product_tmpl_id`, `default_code`, `barcode`, `product_template_variant_value_ids` to map variants. |
| Branch | `res.partner` `id` of the contact the goods go to | The customer company itself, or one of its delivery contacts (campuses, sites, offices). |

**Branches.** A customer company (e.g. "Summit Schools") orders from one store (`res.partner.estore_id`). Its
branches are its contacts (`res.partner` with `parent_id` = the company, `type` = `delivery`). Every contact of the
company has `estore_inherited_id` = the store. To list a store's branches, read
`res.partner` with domain `[["estore_inherited_id", "=", <store id>]]` and fields
`id, name, parent_id, type, street, street2, city, zip, state_id, country_id, active`.
A customer account in NopCommerce is linked to one branch (or chooses one at checkout); send that branch's id on
each line.

**Delivery addresses are not branches (Odoo PP18c, `cityweb_estore` 20.0.3.0.0).** Odoo creates a delivery contact *inside* a branch for each
packname or extra branch address it receives (section 1, `destinations`). Those contacts carry
`estore_address_type` (`branch_extra` or `packname`); a branch has it empty. Add
`["estore_address_type", "=", false]` to the branch list domain, and never send such a contact as `branch_id`
(Odoo refuses it).

**Print Name products.** Read `product.template.estore_print_name` (with the product sync):

- `none`: no Print Name. Do not send one.
- `optional`: the customer may type a name (it costs extra: Odoo prices it).
- `required`: the customer must type a name. Odoo refuses a line without one.

## 1. Send the order: `estore.store` / `estore_import_order`

Send it once, when the order is paid (or placed, for account customers who pay on invoice).

```http
POST /json/2/estore.store/estore_import_order
Authorization: bearer <API key>
Content-Type: application/json

{
  "payload": {
    "store_id": 3,
    "order_number": "NOP-50012",
    "note": "Term 1 staff uniforms",
    "lines": [
      {"line_id": 1, "product_id": 812, "quantity": 1, "branch_id": 57,
       "packname": "Staff - J. Taylor", "department": "Teaching", "print_name": "Jess Taylor"},
      {"line_id": 2, "product_id": 840, "quantity": 2, "branch_id": 57,
       "packname": "Staff - J. Taylor", "department": "Teaching"},
      {"line_id": 3, "product_id": 840, "quantity": 2, "branch_id": 58,
       "packname": "Staff - A. Nguyen", "department": "Science", "unit_price": 24.50}
    ]
  }
}
```

| Field | Required | Meaning |
|---|---|---|
| `store_id` | yes | Odoo store id. |
| `order_number` | yes | The NopCommerce order number (text). Unique per store. It is the key: sending the same number again changes nothing. |
| `note` | no | Shown on the Odoo orders. |
| `lines[].line_id` | yes | The NopCommerce order item id (kept on the Odoo line). |
| `lines[].product_id` | yes | Odoo `product.product` id, tagged to this store. |
| `lines[].quantity` | yes | More than 0. |
| `lines[].branch_id` | yes | Odoo contact id of the branch the item goes to. It must order from this store. |
| `lines[].packname` | no | Who (or what) the item is packed for, e.g. a staff member, a student or a team. Odoo packs each packname's items in a satchel, and the satchels in the branch's box. Leave empty when not used. |
| `lines[].department` | no | Shown with the packname on the satchel label and the sort list. |
| `lines[].print_name` | see above | The text on a personalised item (badge, embroidered name). It is **not** the packname. Send it for every item that has one; one line per different name (a line with quantity 2 gets the same name on both). |
| `lines[].unit_price` | no | The price the customer paid (tax excluded, as NopCommerce sells it). Leave it out to use the store's Odoo pricelist. |

**What Odoo does:** it checks every line first (store, branch, product on the store, quantity, Print Name). If any
line is wrong, **nothing** is made and the call answers with an error naming the line. Otherwise it makes one
confirmed sales order per branch, all carrying the order number (customer reference and "eStore Order"), and
answers with the status below.

### 1b. Delivery addresses and shipping: `destinations` (Odoo PP18c, `cityweb_estore` 20.0.3.0.0)

Each packname chooses a delivery address and shipping method at checkout. Packnames with the same address and the
same method form one **destination** (as NopCommerce already groups them). Send the destinations once on the order
and give each line its destination key. (Older Odoo versions, before `cityweb_estore` 20.0.3.0.0, ignore these
fields and ship to the branch.)

```json
{
  "payload": {
    "store_id": 3,
    "order_number": "NOP-50031",
    "destinations": [
      {"key": "D1", "kind": "A",
       "shipping": {"method": "Standard flat rate", "charge": 12.00}},
      {"key": "D2", "kind": "C",
       "packnames": [{"ref": "PN-881", "name": "Ben Ortiz"}],
       "address": {"name": "Ben Ortiz", "company": "Junior Campus", "street": "14 Hill St", "street2": false,
                   "city": "Springfield", "zip": "4000", "state_code": "QLD", "country_code": "AU",
                   "phone": "0400 000 000", "email": "ben@example.com"},
       "shipping": {"method": "Standard flat rate", "charge": 9.95}}
    ],
    "lines": [
      {"line_id": 1, "product_id": 812, "quantity": 2, "branch_id": 57, "destination": "D1",
       "packname": "Anna Lee", "department": "Science", "print_name": "ANNA", "unit_price": 39.95},
      {"line_id": 2, "product_id": 840, "quantity": 1, "branch_id": 57, "destination": "D2",
       "packname": "Ben Ortiz", "department": "Admin", "po_number": "PO-7781", "cost_centre": "ADM-01",
       "unit_price": 89.00}
    ]
  }
}
```

| Field | Required | Meaning |
|---|---|---|
| `destinations[].key` | yes | Your key for the destination within this order (any text, unique in the order). |
| `destinations[].kind` | yes | `A` the branch's own address, `B` another address of the branch kept in NopCommerce, `C` the packname's own address, `D` the packname's login account address. Kept on the Odoo order for tracing only. |
| `destinations[].address` | for B, C, D | The order's copy of the chosen address (content, never a NopCommerce address id): `name` (first + last), `company`, `street`, `street2`, `city`, `zip`, `state_code`, `country_code` (ISO), `phone`, `email`. Leave it out for kind A: the goods go to the line's `branch_id`. |
| `destinations[].packnames` | for C, D | The packnames shipping there: `ref` (NopCommerce's packname id, stable) and `name`. Odoo uses `ref` to follow a packname that later moves branch (`cityweb_estore` 20.0.3.1.0): when the same `ref` arrives with the **same address** on another branch of the **same customer**, Odoo moves that person's delivery contact to the new branch instead of making a second one. Another address, another customer or another `ref` makes a new contact (the same packname name on two branches can be two people). |
| `destinations[].shipping` | no | `method` (your shipping option's name, shown on the Odoo line) and `charge` (the shipping fee NopCommerce charged for this destination, tax excluded, counted once). A fee above 0 becomes an "eStore Shipping Fee" line ("Shipping: <method>") on the destination's sales order. A fee of 0, or no `shipping`, is free shipping: no line. NopCommerce does not choose a courier: Odoo ships every order and chooses the courier itself. |
| `lines[].destination` | when `destinations` is sent | The key of the line's destination. |
| `lines[].po_number`, `lines[].cost_centre` | no | Text, shown on the Odoo line and the label. When a sales order has one PO number, it becomes the order's reference (with a single cost centre: "PO-7781 · ADM-01") and shows on the invoice; when it has several, each invoice line shows its own. |

What Odoo does with them:
- For an address (B, C, D) it finds or creates a **delivery contact inside the line's branch** (same name, street,
  postcode and country after tidying spaces, case and street types such as Street / St: an employee who orders every
  season keeps one contact; new phone and email numbers are taken, the address itself is never changed). It is
  marked as a delivery address, never a branch. `company` is kept on it and printed on the label.
- **An address that looks wrong never stops the order** (unknown country or state code, no name, street, city or
  postcode): Odoo makes the contact with what it got and marks the order "Address to check" for a person to fix.
  The status call shows it (`address_to_check`). Please still send complete addresses.
- **Refused (nothing is made, the error names it):** a line whose `destination` is not in `destinations`, a line
  without `destination` when `destinations` is sent, a key used twice, kind B, C or D without an address, a delivery
  address contact sent as `branch_id`.
- One confirmed sales order per **branch and destination**; the order keeps its branch ("eStore Branch") and ships
  to the destination's address. A destination used by packnames of two branches makes two sales orders; its
  shipping fee goes on the first one (the branch of the destination's first line).
- A non-branch destination ships on its own: one packname's satchel alone, or its own box for several packnames.
- All checks still run first and the call stays all or nothing; a resend creates no contact and no order.

**Retrying is safe.** If the call times out, send the same order again: Odoo finds the order number and answers
with its status without making anything twice.

**Splitting in NopCommerce is not needed** (and not wanted): send the whole order. Odoo keeps the branch orders
together, can invoice them as one, and reports them together.

## 2. Read the status: `estore.store` / `estore_order_status`

```http
POST /json/2/estore.store/estore_order_status
Authorization: bearer <API key>
Content-Type: application/json

{"store_id": 3, "order_number": "NOP-50012"}
```

Answer (one branch shown in full):

```json
{
  "order_number": "NOP-50012",
  "found": true,
  "branches": [
    {"branch_id": 57, "branch": "Summit Schools, Junior Campus", "sale_order": "S00231", "state": "sale",
     "delivery_status": "partial",
     "lines": [
       {"line_id": "1", "product_id": 812, "product": "[SUMMITPO-NAVY-L] Summit Staff Polo (L, Navy)",
        "packname": "Staff - J. Taylor", "ordered": 1.0, "shipped": 1.0, "to_come": 0.0},
       {"line_id": "2", "product_id": 840, "product": "[SUMMITTE-WHITE-L] Summit Sports Tee (L)",
        "packname": "Staff - J. Taylor", "ordered": 2.0, "shipped": 0.0, "to_come": 2.0}
     ],
     "deliveries": [
       {"reference": "WH/OUT/00412", "state": "done", "scheduled_date": "2026-11-27 23:00:00",
        "date_done": "2026-11-28 03:12:44", "backorder_of": false,
        "address": {"name": "Junior Campus", "street": "10 Junior Campus Road", "street2": false,
                    "city": "Sydney", "zip": "2000", "state": "New South Wales", "country": "AU"},
        "carrier": "StarTrack", "tracking": "ST123456789,ST123456790",
        "con_notes": [
          {"number": "ST123456789", "url": "https://startrack.example/track/ST123456789", "boxes": []},
          {"number": "ST123456790", "url": "https://startrack.example/track/ST123456790", "boxes": []}
        ],
        "weight": 2.4,
        "boxes": [
          {"name": "BOX000001", "type": "Box", "number": 1, "weight": 2.4,
           "con_note": false, "con_note_url": false,
           "satchels": [
             {"name": "SAT000001", "packname": "Staff - J. Taylor", "department": "Teaching",
              "items": [{"line_id": "1", "product_id": 812, "product": "[SUMMITPO-NAVY-L] Summit Staff Polo (L, Navy)",
                         "quantity": 1.0}]}
           ],
           "items": []}
        ],
        "items": [{"line_id": "1", "product_id": 812, "product": "[SUMMITPO-NAVY-L] Summit Staff Polo (L, Navy)",
                   "quantity": 1.0}]},
       {"reference": "WH/OUT/00418", "state": "assigned", "scheduled_date": "2026-11-29 23:00:00",
        "date_done": false, "backorder_of": "WH/OUT/00412", "address": {"name": "Junior Campus", "...": "..."},
        "carrier": false, "tracking": false, "con_notes": [], "weight": 0.5, "boxes": [], "items": []}
     ]}
  ],
  "invoices": [
    {"number": "INV/2026/00187", "type": "invoice", "state": "posted", "payment_state": "not_paid",
     "amount_total": 412.5, "currency": "AUD", "date": "2026-11-28", "branch_orders": ["S00231", "S00232"]}
  ]
}
```

- With destinations (PP18c), each entry in `branches` is one branch **and destination**: it adds
  `"destination": "D2", "kind": "C"` and `"address_to_check"` (false, or what is wrong with the address),
  `branch_id` stays the branch (never the home address), each delivery's `address` is where it actually goes (with
  `company`), and each line carries `po_number` and `cost_centre`. Satchels keep their `packname`, so a shipment can be recorded per packname
  on the one NopCommerce order, with its con notes.
- `found: false` means Odoo has no such order (not sent yet, or it failed): send it again.
- `state` (sales order): `sale` confirmed, `cancel` cancelled.
- `delivery_status`: `pending`, `partial`, `full` (or `false` when there is nothing to deliver).
- `lines`: every order line with what was ordered, shipped so far and is still to come (match them to the
  NopCommerce order items by `line_id`).
- `deliveries`: one per shipment to the branch. When a branch ships in parts, the rest is a **backorder**: a
  further delivery whose `backorder_of` names the first one.
  - `state`: `assigned` ready to ship, `done` shipped (`date_done`), `cancel`. Other values mean waiting.
  - `address`: where it goes (the branch). `country` is the ISO code.
  - `carrier`: the courier. `tracking`: the delivery's tracking reference as Odoo has it.
  - **`con_notes`**: the courier consignment note numbers, each with its tracking link (`url`) and the boxes it
    covers (`boxes`, empty when it covers the whole delivery). A delivery can have several con notes (several
    boxes). They are filled by Odoo's shipping connector, or typed in by the warehouse (on the delivery, or a
    con note per box). When `url` is `false`, build the link from the courier name and the number (keep a small
    table of courier tracking addresses in the plugin settings); if the courier is unknown, show the number only.
  - `weight` (kg) of the delivery and each box.
  - `boxes`: the outer boxes (or satchels / packages not in a box), each with its own `con_note` (and
    `con_note_url`) when boxes go on separate con notes; `satchels` inside it, one per packname, with their items;
    `items` loose in the box.
  - `items`: everything in the delivery (also when nothing was boxed).
- `invoices`: posted invoices and credit notes. Each Odoo store (and, if set, each customer) chooses how its orders
  are invoiced: **one invoice for the whole order**, **one per branch**, **one per delivery address**, **one per
  packname** or **one per cost centre** (`branch_orders` lists which branch orders an invoice covers). Only show
  `posted` ones to customers.
- Times are UTC. Quantities are in the product's unit (normally units).
- Con note documents (PDFs) are not available through this call.

**When to read it:** after sending the order, then on a schedule (e.g. every 30 minutes for orders that are not
fully shipped and invoiced, then once a day for 30 days), and when a customer or admin opens the order.

## What to show in NopCommerce

- Order details (customer "My account" and admin), per branch:
  - the Odoo order number and delivery status, and per line what was ordered, shipped and is still to come;
  - each shipment: shipped date, delivery address, courier, the **con note number(s) as tracking links**, and the
    boxes with the packnames (satchels) and items in each;
  - the invoice number(s) with amount and payment state.
- Admin order list: a column "Odoo" with Sent / Error (with the message and a "Send again" button) / In progress /
  Shipped / Invoiced.
- Keep the last status answer on the NopCommerce order (JSON) so pages do not call Odoo each time.

## Checks before going live

1. Map every NopCommerce store to its Odoo store id, and every customer account to its branch contact id.
2. Send a test order with two branches, two packnames, a Print Name product and a plain product. Odoo shows two
   confirmed sales orders with the same "eStore Order" number. Send it again: nothing new appears in Odoo.
3. Send an order with a product that is not on the store: the error names the line, and Odoo has nothing.
4. In Odoo, ship one branch with a courier and con note (or two boxes with a con note each) and post the invoice;
   the status call shows the shipment, the con notes with their links, the boxes and the invoice; NopCommerce shows
   them on the order.
5. Ship part of a branch: the status shows the shipped delivery, a backorder (`backorder_of`) and per line what is
   still to come.
6. An order with one branch line (kind A) and one home delivery (kind C) for the same branch, each with a shipping
   fee: Odoo shows two sales orders with the same eStore Branch, the home one shipping to the packname's address,
   each with its "Shipping: ..." line. Send it again: no new contact, no new order. Send a later order for the same
   person and address: the same delivery contact is used.
7. Send a home delivery with a wrong country code: the order still arrives, and the status shows `address_to_check`.
