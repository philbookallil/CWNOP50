# Packnames and their delivery addresses: notes for the Odoo side

For the developers (and the AI assistant) building the Odoo `cityweb_estore` addon methods that receive orders from
the eStore (`estore.store/estore_import_order`, `estore.store/estore_order_status`). It explains one eStore concept the
order import has to handle, the **packname**, and the delivery addresses a packname's goods can go to. Today's import
contract has no field for those addresses.

Written 2026-11-26 from the eStore code. **nop** below means nopCommerce, the eStore platform; **CW.Core** is the
eStore's own plugin that adds packnames, branches and subsidies to it. Field and table names are nop's, so the two
sides can talk about the same thing.

---

## 1. Summary

- An eStore order is **not one person's order**. It is a basket of lines, each for one **packname** (normally one
  employee), and the packnames can belong to **different branches**.
- Each packname picks **its own delivery address and shipping method** at checkout. Goods go to that address, which is
  not necessarily the branch.
- That address can be one of four kinds (section 4). One is the branch's own address, synced from the Odoo contact. The
  other three are addresses kept only in nop: an extra branch address added in nop, the packname's own address (often
  the employee's home), and the address of the packname's login account.
- **The order send that exists today keeps these addresses.** For each destination it finds or creates an Odoo
  delivery contact and makes one `sale.order` per destination (section 6.1).
- **The new `estore_import_order` contract loses them.** It takes only `branch_id` per line, so in three of the four
  cases the goods would go to the branch instead of where the customer asked.
- Proposal (section 7): an optional **delivery address per line**. Odoo finds or creates a delivery contact for it and
  splits sale orders per branch **and** delivery address. When it is absent, the goods go to `branch_id`, as the brief
  says now.

---

## 2. The words

| eStore term | What it is | Odoo counterpart |
|---|---|---|
| **Store** | One eStore website (one customer brand, e.g. a school group) | `estore.store`; nop keeps the id in its store mapping |
| **Branch** | A site of the customer: head office, campus, office. Branches form a tree. `Branch.CardCode` holds the Odoo partner id | The customer company (as its head office) or one of its `res.partner` contacts with `type = delivery`, `parent_id` = the company. nop's branch sync creates the branches from these, with the contact's `name` as the branch name (e.g. "Junior Campus") |
| **Packname list** | A list of packnames belonging to one branch and one store | none |
| **Packname** | Who goods are ordered **for**: usually an employee who wears the uniform. It has a name, print name, gender, employee number, PO number, department, cost centre, and its own addresses. A **group** packname stands for a team rather than one person | none: it reaches Odoo as text on each line (`packname`, `department`, `print_name`) |
| **Packname with an account** | A packname linked to an eStore login. It can sign in and order for itself | none |
| **Packname without an account** | Only a name in a list. It cannot sign in; a manager orders for it | none |
| **Manager** | A packname marked as manager (a flag on the packname, not a login role). Its login may order for the packnames of the lists it manages, and those lists can be in **several branches** (for example a parent branch's manager) | none |
| **Department** / **Cost centre** | Labels on a packname, used for reporting and access rules | none |
| **Subsidy** | Credit the employer gives a packname to spend. Settled in nop before payment; Odoo sees only what the order's lines and note say | none |
| **Freight plugin** | The eStore's flat-rate shipping methods; each store or branch allows a list of them | none |

---

## 3. How a packname order is put together

1. A customer signs in. If their packname is a manager, a selector in the header lets them choose which packname they
   are shopping for; otherwise they shop for their own packname.
2. Every product added to the cart is tied to the selected packname. The manager switches packname and keeps adding.
   One cart, many packnames, possibly several branches.
3. At checkout the page shows **one box per packname**. In each box the customer picks that packname's **delivery
   address** and **shipping method**.
4. One eStore order is placed. For every line nop stores what the packname and its branch, department and cost centre
   were **at that moment** (they can change later; the order does not). For every packname it stores a delivery
   address (a copy, see section 4), the shipping method and the shipping status.
5. Packnames that chose **the same address and the same method** form one **shipping destination**. Shipping is priced
   once per destination, and the warehouse screens ship by destination: one shipment holds items of one destination
   only. (Each packname's row repeats its whole destination's charge, so adding up the rows counts it twice or more.)

So one order can hold, for example:

| Line | Product | Packname | Packname's branch | Delivery address chosen |
|---|---|---|---|---|
| 1 | Polo M ×2 | Anna Lee | Junior Campus | Junior Campus (the branch address, synced from Odoo) |
| 2 | Jacket L ×1 | Ben Ortiz | Junior Campus | 14 Hill St, Ben's home (Ben's own packname address) |
| 3 | Polo S ×1 | Carla Wu | Senior Campus | Senior Campus, rear gate (an extra address an admin added to the branch in nop) |

The brief already sends `branch_id`, `packname` and `department` per line. What it does not send is the last column.
The branch of a line is always the **packname's** branch, even when the goods go to a home address.

**A plain order** (a store without packnames, or a customer with no packname) has one delivery address for the whole
order, chosen from the customer's own address book at nop's normal checkout, or pickup in store. Its branch is the
customer's branch. Its address may also be one Odoo does not know. Packname orders are never pickup in store.

---

## 4. The addresses a packname can choose

At checkout nop offers each packname the addresses below and refuses any other.

| # | Source | Offered when | Who creates it |
|---|---|---|---|
| A | The packname's **branch**: its default address first (normally the one synced from the Odoo contact) | always | nop's branch sync creates and updates one address per branch from the Odoo contact |
| B | **Other addresses of the same branch** | always | an administrator in nop (a side entrance, a store room, a second building) |
| C | The **packname's own** addresses | store setting **Allow home delivery** | an administrator; a manager adding a packname (form or Excel import), or an administrator's Excel import, when the store allows home delivery; at checkout, the packname's customer or its manager ("Add new address", needs the extra setting **Allow customers to add address**) |
| D | The addresses of the packname's **login account**, minus those that repeat one of C | **Allow home delivery** | the employee in My Account; an administrator; a copy of C made when the account is created with the packname |

Notes:

- With **Allow home delivery** off, only A and B are offered: the goods always go to a branch site.
- With it on, C and D are typically **employees' homes**. That is the point of the setting: the uniform is posted to the
  person.
- **Which ones Odoo already knows:** A is the branch contact itself (the `branch_id` sent). B, C and D are kept only in
  nop. Those sent by today's order send may already exist in Odoo as delivery contacts created by nop (section 6.1).
- **Company:** when nop's company field is on, addresses created with a packname (the manager's form, both Excel
  imports) take the branch's name as the company, and an address added at checkout takes it when the company was left
  empty. Addresses an administrator adds, and those in My Account, carry whatever was typed. The person's name is in
  first and last name.
- Cost centres also have addresses in nop, but nothing at checkout offers them. Ignore them.
- **The order keeps a copy.** At placement nop copies each chosen address into a new address record for the order, with
  no link back to the original (packnames sharing one address share one copy). Editing or deleting the packname's
  address later does not change the order. Send the address **content**, never a nop address id: the id means nothing to
  Odoo and is not stable.

---

## 5. What nop can send per line

| Field | Source in nop | Always present? |
|---|---|---|
| `branch_id` | `Branch.CardCode` of the packname's branch at placement | yes, for a branch synced from Odoo |
| `packname` | the packname's name at placement | yes on a packname order |
| `department` | the department's name at placement | when the packname has one |
| `print_name` | the text the customer typed for the line's print-name option | when the product takes one |
| `unit_price` | nop's line price, tax excluded | yes |
| cost centre | the cost centre's name at placement | when the packname has one; no field in the brief |
| PO number | the packname's PO number | when used; no field in the brief |
| **delivery address** | the order's copy of the address chosen for that packname: first name, last name, company, street, street 2, city, postcode, state, country (ISO code), phone, email (always present: checkout requires it) | always on a shippable line; **no field in the brief** |
| **delivery kind** | A, B, C or D above, worked out by nop at send time by comparing the address with the branch's synced one | always |
| shipping method and charge | per destination (the freight method's name and nop's price) | always; **no field in the brief** (a separate open question) |

---

## 6. Today and the brief

### 6.1 The order send that exists today

The eStore's Odoo plugin already sends orders, by hand from its admin page, using standard Odoo calls:

- one `sale.order` per **destination** (same address and same method), so two packnames of different branches at the
  same address end up in one Odoo order;
- the customer is the branch's head-office company; the delivery address is a `res.partner` with `type = delivery`
  under that company, **found** by street, postcode and city, or **created** by nop when none matches;
- nop's shipping charge travels as a delivery product line;
- the sale order is confirmed by nop and read back.

So today the integration user creates contacts and sale orders itself.

### 6.2 What the brief changes

The brief replaces all of that with one call, `estore_import_order`: the addon validates every line, splits **per
branch**, creates and confirms the sale orders itself, and is idempotent on `order_number`. That is simpler and safer
for nop. But the payload has no address and no shipping, and the brief says the integration user creates nothing. Home
delivery and extra branch addresses would stop working.

---

## 7. Proposal for `estore_import_order`

### 7.1 Contract change

Add one optional object per line, `delivery_address`. It is **omitted** (or `false`) when the goods go to the branch
contact itself (kind A), and **present** for kinds B, C and D.

```json
{
  "payload": {
    "store_id": 4,
    "order_number": "10234",
    "note": "…",
    "lines": [
      {"line_id": 1, "product_id": 812, "quantity": 2, "branch_id": 57,
       "packname": "Anna Lee", "department": "Science", "print_name": "ANNA", "unit_price": 39.95},
      {"line_id": 2, "product_id": 840, "quantity": 1, "branch_id": 57,
       "packname": "Ben Ortiz", "department": "Admin", "unit_price": 89.00,
       "delivery_address": {
         "name": "Ben Ortiz", "company": "Junior Campus",
         "street": "14 Hill St", "street2": false, "city": "Springfield", "zip": "4000",
         "state_code": "QLD", "country_code": "AU", "phone": "0400 000 000", "email": "ben@example.com"
       }}
    ]
  }
}
```

### 7.2 What Odoo would do with it

1. **Find or create a delivery contact** (`res.partner`, `type = delivery`) for each distinct `delivery_address`, reusing
   an existing one when the name and address match, including those nop created with today's send. An employee who
   orders every season then has one contact, not one per order. Whether it sits under the customer company or the
   branch contact is for the Odoo side to decide, as long as reporting still shows which branch the goods are for.
2. **Split per branch and delivery address**, not per branch only: a `sale.order` has one `partner_shipping_id`. Lines 1
   and 2 above are both branch 57 but go to two places, so they need two sale orders (or two deliveries).
3. Keep the call **all or nothing** and **idempotent on `order_number`**, as the brief says. A re-send must not create
   a second contact or a second sale order.
4. In `estore_order_status`, keep the delivery address on each delivery, as the brief already does. nop then shows
   "shipped to 14 Hill St" against Ben's line.

### 7.3 If Odoo cannot take addresses yet

nop sends the goods to `branch_id`, writes each non-branch address into `note` (packname and address), and flags the
order on its admin *Odoo › Orders* page so staff can fix the delivery in Odoo by hand. This only works while few stores
turn **Allow home delivery** on. It does not scale, and the courier tracking the customer sees would show the branch,
not their home.

---

## 8. Questions for the Odoo side

| # | Question | Our suggestion |
|---|---|---|
| 1 | Can `estore_import_order` accept an optional `delivery_address` per line (7.1)? | Yes, with find-or-create of a delivery contact |
| 2 | Under which partner should a home-delivery contact sit: the customer company or the branch contact? | Whichever keeps branch reporting right; nop does not mind |
| 3 | One sale order per (branch, delivery address), or one per branch with several deliveries? | One per (branch, address): simplest, and it matches `partner_shipping_id` |
| 4 | How should nop's shipping method and charge reach Odoo? nop prices shipping per destination | A shipping line per destination with nop's charge (as today), or Odoo's own delivery rules, but decide once for both sides |
| 5 | Should the PO number and cost centre travel per line? | Optional `po_number` and `cost_centre` text fields next to `department` |
| 6 | Who creates the delivery contact under the new method? Today nop does it through the API | The addon, inside the method, so the integration user needs no write rights on partners |
