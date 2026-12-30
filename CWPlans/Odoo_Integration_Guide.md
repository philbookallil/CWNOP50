# Odoo integration: a guide for getting up to speed

2026-11-26. Written for Eduardo, who is taking over the order sync. It explains what Odoo is, what the
`Nop.Plugin.Integration.Odoo` plugin does today, how to watch each sync on both sides, and what the manager's
order brief (`CWPlans/OdooBriefs/nopcommerce-orders-prompt26Nov26.md`) changes.

**Updated 2026-12-28.** The order send of sections 5 and 6 has since been rebuilt around the addon and tested on
staging. Sections 1, 3 and 8.1 give the current state. Section 5 now describes only the old send, as history. The send
as built is `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §8, the status shown and the
shipments recorded from Odoo are §9, GST on synced products is §12, the variants' pictures are §14, and the open items are §7 there.

The staging instance's address is in `CLAUDE.local.md`, not here: this repository is public (`CLAUDE.md` §0.9). In the
examples it is written `<odoo-host>`. The API key is on nop's *Odoo › Settings* page; it is never written into a file.

**Contents**

1. Where things stand, in one page
2. Odoo in 15 minutes
3. The plugin: architecture and admin pages
4. The four catalogue syncs, and how to compare them
5. The order send as built before the addon (history)
6. The manager's brief: what has to change
7. The CW business rules the order send has to respect
8. Proposed next steps and the questions to ask first
9. Cheat sheet: SQL, API calls, Odoo screens

---

## 1. Where things stand, in one page

| Area | State |
|---|---|
| Connection | JSON-2 API, bearer key, already configured on *Odoo › Settings* against the staging instance (the new `cityweb_estore` addon database). Since 2026-12-11 the key is stored protected with Data Protection (P1 closed, reference §10.1) |
| Stores, departments, products, branches (Odoo → nop) | **Working on the new addon** (run 2026-11-25: 2 stores, 6 departments, 6 products / 37 variants, 7 branches; change, archive and untag tests pass). **Added 2026-11-30:** the print-name text box from `estore_print_name`, without the duplicate "Print Name" specification (6.3), and the branch sync skips the eStore's own delivery addresses (`estore_address_type`, 4.4) and records which branch address it maintains (`Odoo.BranchAddressId`, 7.4a). **Added 2026-12-01:** an optional print name gets an "Add Name" checkbox priced from Odoo's `price_extra` (Q17, 6.3). **Since 2026-12-11** the branch sync, and since 2026-12-21 the department sync, saves and counts only real changes (P12, P28). **Since 2026-12-23** prices are converted to nop's *Prices include tax* and each product gets its tax category (P14, `2026_12_23_DATA_2.6`, reference §12; tested against a stand-in, the staging had expired). **Each site needs its GST set up first** (reference §12.3). **Since 2026-12-24** every variant is read, however many, and a category, main image or web address that could not be saved is tried again (P34, P35, reference §13). **Since 2026-12-28** each colour shows its own picture in the shop (P37, reference §14), and a variant archived in Odoo can no longer be ordered in nop (P36, reference §15). **Since 2026-12-29** a product moved to another category in Odoo leaves the old one (P38, reference §16). Still open: price from the store's pricelist, stock from the store's warehouses, one revision number, hard deletes |
| Order send (nop → Odoo) | **Built 2026-12-02 on the addon** (in `2026_12_02_DATA_2.1`). Each nop order is one `estore.store/estore_import_order` call, with its destinations and their kind (A–E, P). Odoo splits the order by branch and destination. States are kept in `Odoo_OrderSend`: Held, Failed, Refused or Sent. Tested on staging: S00139–S00149. Reference §8 |
| Delivery details at placement (CW.Core) | **Built 2026-11-30.** Each packname destination records where its address came from (branch / packname / packname's account) and the id of the address chosen; each line keeps the packname's PO number. An exchange replacement now ships to the returned packname's own destination. The send decides each destination's kind from these (`PackName_Order_Shipments.md` §3.7) |
| Order status (Odoo → nop) | **Shown and recorded, built 2026-12-04** (version `2026_12_04_DATA_2.2`, P21 closed). The task reads `estore_order_status` on a schedule and keeps the answer and a progress value (In progress, Shipped, Invoiced, Cancelled). An Odoo card shows it on the admin and customer order pages, a badge on the admin order lists. Each delivery Odoo has done becomes a nop shipment, shipped with nop's "Shipped" e-mail. **Since 2026-12-21** the task marks it delivered, with the "Delivered" e-mail, a set number of days after Odoo shipped it (3), and the "Shipped" e-mail can show the con notes as links (P29, `2026_12_14_DATA_2.4`). Reference §9, §11 |
| Automatic send | **Built**: the scheduled task "Odoo: send orders and read their status" runs every 5 minutes. It sends only while *Send orders automatically* is on, which is off on the dev site. The buttons on *Odoo › Orders* send whatever the switch says (reference §8.4) |
| Shipping (2026-12-03) | A synced product is shipped unless Odoo's `product.template.type` is `service` (reference §4.7, P20 closed). Its returns open once Odoo's delivery is recorded as a nop shipment (reference §9.3), except on an on-account order while nop's *Return requests for completed orders only* is on (P26) |
| Contract | The 3 December brief (`CWPlans/OdooBriefs/nopcommerce-orders-prompt_3Dec2026.md`). Staging reports no `contract_version`. The setting *Odoo takes delivery addresses* stands in for it (P17) |

**In short:** the catalogue syncs, the order send and the status back all worked against the staging instance, which has
since expired (it lasts one month); the manager is getting a new one. What is left waits mostly on it (P14, P24) and on
answers from the manager, the accountant and the Odoo side: the open items in the reference's §7 (P14, P17, P19, P22–P24,
P27, P30, P31 and P33), and `Odoo_Open_Questions_For_Manager.md`.

---

## 2. Odoo in 15 minutes

### 2.1 What Odoo is

Odoo is the client's ERP: sales, stock, invoicing and accounting in one database. In this project **Odoo is the
master of the catalogue and of fulfilment**. nop is the web shop in front of it. Odoo owns the products, stores,
departments and customer companies. nop owns the shopping experience: packnames, subsidies, approvals, exchanges.

Everything in Odoo is a **record of a model**. A model is a table with a dotted name (`sale.order`), every record has an
integer `id`, and every screen is a view of one model. The API works on models and their methods, so once you know the
model names you can find anything.

### 2.2 The models this integration touches

| Model | What it is | Odoo menu | nop counterpart |
|---|---|---|---|
| `estore.store` | One web store (the addon's own model) | eStore app › Stores | nop `Store` (`Odoo_StoreMapping`) |
| `estore.department` | A department of one store | eStore app › Departments | CW.Core `Department` + its `DEP_` customer role |
| `product.template` | A product as people think of it ("Staff Polo") | Sales › Products › Products | nop `Product`, `ManufacturerPartNumber = ODOO_{template id}` |
| `product.product` | A **variant** of a template ("Staff Polo, L, Navy"). A template with no variants still has one `product.product` | Sales › Products › Product Variants (needs the *Variants* setting) | nop `ProductAttributeCombination` (`ODOO_{variant id}`), or the generic attribute `Odoo.ProductVariantId` for a single-variant product |
| `product.attribute` / `.value` | Size, Colour, … | Sales › Configuration › Attributes | nop product attributes |
| `res.partner` | **Any** contact: a company, a person, an address. `type` = `contact`, `invoice`, `delivery` or `other`; `parent_id` = the company it belongs to | Contacts | CW.Core `Branch`, `CardCode` = partner id |
| `sale.order` | A sales order ("S00231") | Sales › Orders | nop `Order` |
| `sale.order.line` | Its lines | inside the order | nop `OrderItem` |
| `stock.picking` | A transfer; a **delivery** is a picking of type *Delivery Orders* ("WH/OUT/00412") | Inventory › Operations › Deliveries | nop `Shipment`: each done delivery is recorded as one (`Odoo_OrderShipment`, reference §9.3) |
| `account.move` | An invoice or credit note ("INV/2026/00187") | Invoicing › Customers › Invoices | shown on the Odoo card (number, state, payment state, amount); nop's payment status is not changed |

**Product vs variant is the classic trap.** An order line is always on a `product.product` (the variant). The
template id and the variant id are different numbers, even for a product without variants.

**Companies and branches.** A customer company (e.g. "Summit Schools") is a `res.partner` with `is_company = true`.
Its campuses or sites are `res.partner` records with `parent_id` = the company and `type = delivery`. A company is
linked to one store (`estore_id`); every contact under it inherits that store (`estore_inherited_id`). In nop, the
company becomes a top-level CW.Core branch (the "head office") and each delivery contact a branch beneath it. Both
keep the Odoo partner id in `Branch.CardCode`.

### 2.3 Finding your way in the Odoo screens

- **Developer mode.** Add `?debug=1` to the address (e.g. `https://<odoo-host>/odoo?debug=1`), or *Settings ›
  Activate the developer mode*. It shows technical field names on hover, and a bug icon with *View Fields* and *View
  Metadata*, which gives a record's id and XML id. Turn it on: you need it to compare with nop.
- **A record's id is in the address bar.** Opening sale order S00126 shows something like `/odoo/sales/126`, and 126 is
  the `sale.order` id. The same goes for contacts (`/odoo/contacts/57`) and products.
- **Searching.** Every list has a search box with filters. On Sales › Orders, type a nop number and pick *Source
  Document* (the field `origin`, which today's send fills with `nop {number}`) or *Customer Reference*
  (`client_order_ref`). The addon's new method fills Customer Reference and an "eStore Order" field with the nop
  number.
- **Smart buttons** across the top of a form jump to related records: on a sales order, *Delivery* (its pickings) and
  *Invoices*.
- **Archived records** are hidden. Use the filter *Archived* to see them. "Archived" is Odoo's soft delete
  (`active = false`).

### 2.4 States you will meet

| Record | States (UI label → API value) |
|---|---|
| Sales order | Quotation → `draft`; Quotation Sent → `sent`; Sales Order → `sale`; Cancelled → `cancel` |
| Delivery (picking) | Draft → `draft`; Waiting → `waiting` / `confirmed`; Ready → `assigned`; Done → `done`; Cancelled → `cancel` |
| Invoice | Draft → `draft`; Posted → `posted`; Cancelled → `cancel`. Payment: `not_paid`, `in_payment`, `paid`, `partial`, `reversed` |

**Backorders.** When the warehouse ships only part of a delivery, Odoo asks whether to create a backorder: a second
delivery for what is left. The status call reports it with `backorder_of` = the first delivery.

### 2.5 The API

The plugin uses only Odoo's **JSON-2 API**: `POST https://<odoo-host>/json/2/<model>/<method>`, with headers
`Authorization: bearer <API key>` and `Content-Type: application/json` (plus `X-Odoo-Database` when the server hosts
several databases). The body is a JSON object of named arguments, and the answer is plain JSON. The generic methods are
`search_read` (domain + fields), `read` (ids + fields), `search`, `create`, `write`. The addon adds its own:
`estore_import_order` and `estore_order_status`.

A **domain** is Odoo's filter syntax: a list of `[field, operator, value]`, e.g.
`[["estore_inherited_id", "=", 3], ["type", "=", "delivery"]]`.

Two facts that bite:

- **One unknown field fails the whole call.** Ask `search_read` for a field the instance does not have and the
  request is refused. *Odoo › Settings › Run Diagnostics* in nop lists which fields exist.
- **API keys expire** after at most three months. An expired key fails every sync and *Test Connection*.

Section 9.2 has a small PowerShell helper so you can call the API yourself and look at what Odoo returns.

---

## 3. The plugin: architecture and admin pages

### 3.1 Where it sits

`Plugins/Nop.Plugin.Integration.Odoo`, SystemName `Integration.Odoo`, version `2026_12_23_DATA_2.6`. It is CW-owned
(`CLAUDE.md` §2) and compiles against the **built CW.Core DLL** (`CLAUDE.md` §10.2 Pattern C, `DependsOnSystemNames:
CW.Core`). It may call CW.Core services directly: `IBranchService`, `IMultiStoreService`, `ICWOrderService`,
`IExchangeService`, …. Never install it without CW.Core: the site would not start (lessons #22).

nop always calls Odoo. Odoo never calls nop. Everything runs from nop, either from a button or from the scheduled task
`SendOdooOrdersTask` (reference §8.4).

### 3.2 The admin pages (menu **Odoo** in nop's admin)

| Page | URL | What you do there | Permission |
|---|---|---|---|
| **Settings** | `/Admin/OdooAdmin/Configure` | URL, database, username, API key; the *Orders to Odoo* card (*Send orders automatically*, *Send orders placed from*, *On-account payment methods*, the exchange fee product code, *Odoo takes delivery addresses*); *Products from Odoo › Print name attribute* and *"Add a name" attribute* (6.3); *Courier tracking addresses* (reference §9.7); *Mark delivered after (days)* (reference §11.2); **Test Connection** (database, user, product count); **Run Diagnostics** (what the API user may read, create and write; which requested fields exist; whether the product codes are found). Read-only checks | *Manage plugins* |
| **Sync Log** | `/Admin/OdooAdmin/SyncLogs` | Buttons **Sync Stores → Sync Departments → Sync Products → Sync Branches** (run them in that order). A grid of runs (one row per run, with counts), each with a child grid of traces (one line per record: created, updated, skipped, warning, error). *View* opens one trace in full | *Manage plugins* |
| **Orders** | `/Admin/OdooAdmin/Orders` | Every nop order with its state: Not sent, Held, Failed, Refused, Sent (status not read yet), In progress, Shipped, Invoiced, Cancelled in Odoo. Buttons: *Send* on each row, *Send selected*, *Send all listed*, *Refresh status*. Filters: All, Not sent, Needs attention, Sent, To cancel in Odoo. The plugin has no cancel, because the integration user cannot write `sale.order` (P22). Reference §8.6 | *Send orders to Odoo* (`Integration.Odoo.SendOrders`) |
| **Order pages** (nop's own) | *Sales › Orders › Edit*, *My account › Order details*, the order lists | The Odoo card on the admin and customer order pages; an "Odoo: {status}" badge in the order status cell on *Sales › Orders* and on the customer's *Orders* tab. Reference §9.4–§9.6 | *Orders › View* (admin); the order's own customer (storefront) |

### 3.3 How a run works inside

Each button queues a request on `IOdooSyncQueue` (an in-memory channel, `Services/IProductSyncQueue.cs`), and
`ProductSyncBackgroundService` runs one request at a time, each in its own DI scope. The page answers at once, and the
run writes a **log event** (`Odoo_LogEvent`) with **traces** (`Odoo_Log`). Refresh the Sync Log to follow it.

Two limits matter for the order work:

- **One run per type at a time.** A second `OrderSend` while one is queued or running is refused (`null`). The page
  uses that as its double-click guard.
- **The queue lives in memory.** A restart loses what is queued. An automatic trigger therefore needs somewhere
  durable to wait (section 8).

### 3.4 Code map

| What | File |
|---|---|
| HTTP calls, every Odoo model and method used | `Services/OdooApiService.cs` (`CallAsync` is the generic JSON-2 call) |
| The syncs | `Services/StoreSyncService.cs`, `DepartmentSyncService.cs`, `ProductSyncService.cs`, `BranchSyncService.cs` |
| Order send and status read | `Services/OrderSyncService.cs`, `Services/OdooOrderPayload.cs` (the payload records and `OdooOrderPayloadRules`, pure, unit-tested), `Services/SendOdooOrdersTask.cs` (the scheduled task), `Domain/OdooOrderSend.cs` |
| Row text and buttons on *Orders* | `Services/OdooOrderSyncSummary.cs` |
| Shipments from Odoo's deliveries | `Services/OdooShipmentService.cs` (one delivery per transaction), `Services/OdooOrderShipmentRules.cs` (which deliveries and which units; pure, unit-tested), `Services/OdooTransaction.cs`, `Domain/OdooOrderShipment.cs`. The con notes in the shipment e-mails: `Services/OdooShipmentTokenConsumer.cs`, `OdooShipmentTokenScope.cs` |
| Status shown on nop's order pages | `Components/` (admin card, customer card, list badges), `Factories/OdooOrderStatusModelFactory.cs`, `Services/OdooOrderBadge.cs`, `Services/OdooTrackingLinks.cs` (the courier table), `Views/Order/*.cshtml`, `Content/Admin/Odoo/odoo-order-status.js` / `odoo-order-badges.js` / `odoo-order-status.css` (admin), `Content/Odoo/odoo-order-status.css` (customer) |
| Queue and background run | `Services/IProductSyncQueue.cs`, `Services/ProductSyncBackgroundService.cs`, `Domain/SyncEventType.cs` |
| Admin controller, views, script | `Controllers/OdooAdminController.cs`, `Views/OdooAdmin/*.cshtml`, `Content/Admin/Odoo/odoo-admin.js` |
| Tables | `Odoo_StoreMapping`, `Odoo_OrderSend`, `Odoo_OrderShipment` (each delivery recorded, since `2026_12_04_DATA_2.2`), `Odoo_LogEvent`, `Odoo_Log` (`Data/`). `Odoo_OrderMapping` was dropped with `2026_12_02_DATA_2.0` |
| Settings | `Domain/OdooSettings.cs` (global, store 0). The API key is stored protected with Data Protection (`ApiKeyProtected`, `dp1:…`), read only through `Services/OdooApiKeyProtector.cs`. A server whose key ring cannot read it refuses every Odoo action until the key is typed again (reference §10.1, and its §4.5 trap) |
| Locale | `Infrastructure/OdooLocaleResources.cs`, keys `Integration.Odoo.*`; a new key needs a DATA bump in `plugin.json` |
| Tests | `Tests/CW.Tests/Integration.Odoo/`: `dotnet test Tests/CW.Tests -p:SolutionDir=<repo root> --filter "FullyQualifiedName~Odoo"` |

Documents:
- `References/Odoo_Plugin_Reference.md`: the one current reference. It covers the syncs, the print name, shipping, the order send (§8), the status and shipments from Odoo (§9), shipments delivered later (§11) and the open items (§7).
- `CWPlans/OdooBriefs/`: the manager's briefs. The 3 December one is the current contract.
- The client's changeover document: `Plugins/Nop.Plugin.Integration.Odoo/NopCommerce_eStore_Odoo_Changeover.md`.

History, in `CWPlans/Deprecated/`:
- `Odoo_Order_Sync_Spec.md`: the old send, with decisions A1–A19 and B1–B7.
- `Odoo_eStore_Addon_Changeover_Spec.md`: the move to the addon.
- `Handover/Odoo_Order_Sync_Handover.md`.
- The specs of each change since then.

---

## 4. The four catalogue syncs, and how to compare them

Run them in order: **Stores → Departments → Products → Branches.** Each needs the ones before it (a product whose store
is not mapped yet is skipped and logged).

### 4.1 Stores

| Odoo (`estore.store`) | nop |
|---|---|
| `id` | `Odoo_StoreMapping.OdooStoreId` ↔ `NopStoreId` |
| `name` | `Store.Name` |
| `url` | added to `Store.Url` / `Hosts`, never blanked |
| `active = false` | **logged only**; nop stores are never deleted |
| `estore_sync_revision`, `write_date` | kept on the mapping row; both unchanged = skipped |

**Compare:** eStore app › Stores in Odoo against *Configuration › Stores* in nop and `SELECT * FROM Odoo_StoreMapping`.

### 4.2 Departments

| Odoo (`estore.department`) | nop |
|---|---|
| `store_id`, `name` | CW.Core `Department` (store, name) — the natural key; no Odoo id is stored |
| — | a customer role `DEP_{storeId}_{name}` (a department **is** a role, `CLAUDE.md` §15.2) |
| `active = false` | department deactivated: no new assignments, and its packnames no longer see the products restricted to it. Not when another Odoo department of the same store and name is active |

The same name on two stores gives two nop departments. Each run compares every department and its
role with Odoo and writes only what differs; the rest count *Skipped* (reference §11.1).

**Compare:** eStore app › Departments against nop *CW Admin › Manage Store › Departments*, and `CORE_Department`.

### 4.3 Products

| Odoo | nop |
|---|---|
| `product.template.id` | `Product.ManufacturerPartNumber = ODOO_{id}` |
| `name`, `default_code`, `list_price`, `description_sale`, `weight`, `barcode` | name, SKU, price, description, weight, GTIN |
| the name of `categ_id` | the nop category with the **same name**, created when there is none. Do not rename a synced category in nop: the sync would create the old name again (reference §13.3). A product moved in Odoo leaves the category the sync gave it; those an admin added stay. When Odoo renames a category, rename it in nop first to keep it (reference §16) |
| `taxes_id` → `account.tax` | the tax category, or tax exempt; every price above and below is converted to nop's *Prices include tax*. A product whose rate nop does not charge is not synced (reference §12) |
| `type` (`consu`, `service`, `combo`) | *Shipping enabled*: on unless the product is a `service` (decided 2026-12-03). The weight no longer decides it |
| `estore_ids` (stores) | store mappings. **On at least one active store = published; on none = unpublished** (decided 2026-11-25) |
| `estore_department_ids` | department ACL: none = the whole store sees it; some = only those department roles |
| attribute lines that create variants | nop attributes + combinations, each `ODOO_{product.product id}` |
| attributes with `create_variant = no_variant` | a **read-only specification**. Except Odoo's print-name attribute (`res.company.cp_print_name_attribute_id`) on a product whose print name is optional or required: that product gets the text box instead (6.3) |
| `estore_print_name` (`none` / `optional` / `required`) | the print-name text box: none, optional or required (6.3) |
| a template with one variant | the generic attribute `Odoo.ProductVariantId` = its `product.product` id |
| `qty_available` on variants | stock on each combination (all warehouses; per-store stock is open) |
| `image_1920` | first picture only; afterwards nop owns the pictures. An SVG cannot be read by nop: the product syncs without a picture |
| `image_variant_1920` | the picture of its colour: one gallery picture for each different image, shown when the colour is chosen, in the cart, and on order and return pages that show pictures. A variant that has a picture in nop keeps it (reference §14) |
| archived template | unpublished, marker cleared (never deleted) |
| archived variant | its combination stays, but the cart refuses it from the next sync on (reference §15) |
| `standard_price` (cost) | **no longer copied** |

A product is skipped when its `estore_sync_revision`, `write_date`, tax and list of variants all match its marker (generic attribute
`Odoo.ProductSyncMarker`; `unfinished` there means its last sync stopped halfway, or a step such as its category or main image failed, and it is done again). Even then it is
published again, and its *Shipping enabled* and tax category set back, when one differs from what Odoo says, so an
admin's change to any of them does not last (plugin reference §4.7, §12.2). Its category is compared too, because a rename in Odoo does not
change the product (generic attribute `Odoo.Category`, reference §16).

**Shipped products and returns.** An order of a shipped product can be returned only once a nop shipment holds its
units. Since 2026-12-04 each delivery Odoo has done is recorded as a nop shipment at the next status read (plugin
reference §9.3); it is shipped at once and delivered some days later (§11.2 there), and a return needs only the first. An on-account order still cannot be returned while nop's *Return requests for
completed orders only* is on: it is never paid in nop, so it never becomes Complete (§7 P26 there).

**Compare:** in Odoo open the product (Sales › Products) and its *Variants* smart button; in nop open the product by
SKU, look at *Product attributes › Attribute combinations* (each combination's MPN is `ODOO_{variant id}`), *Stores* /
*Access control* and *Shipping › Shipping enabled* (off only for a product whose *Product Type* in Odoo is *Service*).

**Try it:** change a product's sales price in Odoo, run *Sync Products*: the Sync Log shows that product updated and
the others skipped. Untag it from its store (`estore_ids`), sync: it is unpublished. Re-tag, sync: published.

### 4.4 Branches

| Odoo (`res.partner`) | nop (CW.Core `Branch`) |
|---|---|
| each company in the store's `partner_link_ids` | a top-level branch (head office), `CardCode` = company id, `BranchCode = ODOO_{id}` |
| each of its contacts with `type = delivery` | a branch under the head office, `CardCode` = contact id, with its address |
| archived delivery contact | branch deactivated |
| a delivery contact with `estore_address_type` set (an eStore delivery address: a packname's, an extra, a customer's) | **not a branch**; a branch made from it earlier is deactivated (only `Active` is written) |

A new branch goes through CW.Core's provisioning (its default packname list when the store uses branches as packname
lists). Every branch is compared on every run, and a branch or its address is saved only when an Odoo field differs;
otherwise the log says "is unchanged" and it counts *Skipped* (reference §10.2). The address fields belong to Odoo: an
edit in nop lasts until the next sync, so complete the contact in Odoo (first and last name are nop's own; reference
§10.3). Each run first checks that `res.partner` has `estore_address_type`
(`fields_get`); without it every delivery contact syncs as before, and if the check fails the run fails. The summary line
ends "N eStore delivery address(es) not synced as branches".

**Compare:** Contacts › the company › tab *Contacts & Addresses* against nop *CW Admin › Branches* (or Manage Store ›
Branches), and `SELECT Id, Name, ParentBranchId, CardCode, StoreId FROM CORE_Branch`.

**Why this matters for orders:** the manager's brief sends each line with `branch_id` = an Odoo `res.partner` id. That
is exactly `Branch.CardCode`, so the branch sync is what makes orders sendable.

### 4.5 Making test data in Odoo

- **A product for a store:** Sales › Products › New; set the eStore stores (and departments if you want it
  restricted); for sizes, add an attribute line on the *Attributes & Variants* tab. Save, then *Sync Products*.
- **A branch:** Contacts › open the company › *Contacts & Addresses* › Add › type *Delivery Address*, with a full
  address. Then *Sync Branches*.
- **A department:** eStore app › Departments › New, on a store. Then *Sync Departments*.
- Archive (Action › Archive) rather than delete: the plugin cannot see hard deletes yet.

---

## 5. The order send as built before the addon (history)

**Replaced on 2026-12-02**, see reference §8. This section describes the send the previous developer built
(`CWPlans/Deprecated/Odoo_Order_Sync_Spec.md` §6). It is kept only to explain old sales orders on staging and the
decisions that came from it. None of its code (`OdooSaleOrderDraft`, `Odoo_OrderMapping`, the partner creation) is
left in the plugin.

### 5.1 What happens when you press *Sync*

`OrderSyncService.SendOrdersAsync` → `SendOrderAsync` → `BuildDraftsAsync` + `SendDraftAsync`:

1. **Destinations.** A packname order is split into one Odoo order per CW.Core destination
   (`ICWOrderService.GetOrderShippingDestinationsAsync`: packnames that share an address and shipping method). A plain
   order has one destination (key 0).
2. **Customer.** The ordering customer's branch, walked up to the head office; its `CardCode` is `partner_id`. No
   branch, or a card code that is not a number: the order is **Held**.
3. **Lines.** The variant id (combination `ODOO_` link, else `Odoo.ProductVariantId`), the quantity, the unit price
   `PriceExclTax ÷ quantity`. The line text carries nop's attribute description (so the print name), a "For: … ·
   Branch: … · Dept: … · CC: …" line from the `PackNameOrderItem` snapshot, and the PO when it differs between lines
   (the snapshot's `POEntry` since 2026-11-30; one PO shared by every line goes into `client_order_ref` instead).
   A product not linked to Odoo holds that destination.
4. **Shipping** as a line on the delivery product (`Delivery_007`).
5. **First destination only:** exchange fee lines, and a note with the nop number, the UTC date, "Exchange replacement
   order", the subsidy and store credit amounts, "Paid in nop".
6. **Send:** a `Pending` row in `Odoo_OrderMapping` first; then look for an existing Odoo order by `origin`
   (`nop {number}`, plus `/ {key}` when there are several destinations); otherwise `sale.order/create`; save the id;
   `action_confirm`; read back. `Confirmed` only when Odoo says `sale`. Odoo's untaxed total is compared with nop's
   (more than one cent apart = a warning).
7. **Delivery address:** found in Odoo by street, postcode and city under the company, or **created** as a new
   delivery contact.

Cancel (*Cancel in Odoo*): `action_cancel` on each open Odoo order, then read back.

### 5.2 How to watch it

- In nop: *Odoo › Orders* (the row's status and message), *Odoo › Sync Log* (an *Order Send* run with a trace per
  order), and `SELECT * FROM Odoo_OrderMapping`.
- In Odoo: Sales › Orders, search *Source Document* = `nop {number}`. Open it: customer, delivery address, lines, the
  *Other Info* tab and the note. The *Delivery* smart button shows the picking that confirming created.

### 5.3 Testing it now (only if you want to see it work before it is replaced)

You need a nop order whose customer is in a branch from the new Odoo, with products synced from the new Odoo. The
test-data scripts (`CWPlans/Deprecated/Handover/TestData/`) were written for the **old** Odoo's ids, so they need new ids first.
Every send creates a **real confirmed sales order** on staging; cancel it afterwards (from nop, or in Odoo: open the
order › Cancel).

Since the brief replaces this mechanism, I would not spend time re-running the 20 old cases. Section 8 suggests
checking the two new addon methods directly instead.

---

## 6. The manager's brief: what has to change

The brief (`CWPlans/OdooBriefs/nopcommerce-orders-prompt26Nov26.md`) replaced the old contract. The addon now does in Odoo what the
plugin did by hand: it splits by branch, creates and confirms the orders, and guards against duplicates.

**The current contract is the 3 December brief** (`CWPlans/OdooBriefs/nopcommerce-orders-prompt_3Dec2026.md`, with the
manager's notes). It keeps the two methods below and adds `destinations` (each with its kind, address and shipping)
to the import. What it changed in nop is built and tested (version `2026_12_02_DATA_2.1`, sales orders S00145–S00148):
a destination is a delivery address **and** a shipping method, with its charge read once; an address with no country is
sent and Odoo flags it (`address_to_check`); and, since staging reports no `contract_version`, the admin setting
*Odoo takes delivery addresses* says when Odoo takes destinations other than the branch. The send as built is
`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §8; the comparison below is the 26 November
starting point.

### 6.1 The two addon methods

**Send:** `POST /json/2/estore.store/estore_import_order` with `{"payload": {store_id, order_number, note, lines[]}}`,
each line `{line_id, product_id, quantity, branch_id, packname, department, print_name, unit_price}`. Odoo checks every
line first, so **all or nothing**. It makes one confirmed sales order per branch, all carrying the nop number. Sending
the same `order_number` again changes nothing and returns the status, so a retry is safe.

**Status:** `POST /json/2/estore.store/estore_order_status` with `{store_id, order_number}`. The answer gives, per
branch: the Odoo order name, its state, `delivery_status`, every line (ordered / shipped / to come), the deliveries
(address, carrier, con notes with links, boxes, satchels per packname, backorders) and the invoices. `found: false`
means Odoo does not have the order: send it again.

### 6.2 Today against the brief

| Topic | Today | The brief | Consequence |
|---|---|---|---|
| Call | `sale.order` create + confirm, `res.partner` create, per destination | One `estore_import_order` per nop order | `SendDraftAsync`, `ResolveShippingPartnerAsync`, the origin search and the confirm logic go |
| Split | nop splits by destination (address + method) | Odoo splits by **branch** | `GetDestinationsAsync` goes; no destination keys |
| Customer | head office company of the **ordering customer** | `branch_id` **per line** (the contact the goods go to) | per line: the packname's branch (`PackNameOrderItem.BranchId` → `Branch.CardCode`); a plain order: the customer's branch, **not** walked up |
| Store | not sent | `store_id` required | read `Odoo_StoreMapping` for `order.StoreId`; no mapping = held |
| Product | variant id | variant id, tagged to the store | unchanged (`ResolveVariantIdAsync` stays) |
| Packname, department | free text in the line description | structured `packname`, `department` per line | from the `PackNameOrderItem` snapshot |
| Print name | in the attribute description text | `print_name` per line; Odoo **refuses** a line without one when the product's `estore_print_name = required` | the product sync reads `estore_print_name` and gives nop a text box (built, section 6.3); the send still has to send it |
| Price | nop's `PriceExclTax ÷ qty` always | `unit_price` optional; leave it out to use the store's Odoo pricelist | **decision** (section 8.2) |
| Shipping | a delivery line on `Delivery_007` | no shipping field | **question** |
| Exchange fees, subsidy, store credit | fee lines + note | no field except `note` | note only, or a question |
| Home / packname addresses | a delivery contact created in Odoo | the goods go to `branch_id`; the integration user creates nothing | **question** (Q2): three of the four kinds of address a packname can choose are not an Odoo contact (7.4a) |
| Duplicate guard | `origin` search | `order_number` unique per store | simpler; `order_number` = nop's `CustomOrderNumber` |
| When | by hand | automatically when paid (or placed, for pay-on-account) | event + durable pending list + scheduled task |
| Cancel | `action_cancel` from the Orders page | **not in the brief**; the user "cannot change anything else" | **question** |
| Status back | nothing | `estore_order_status` after sending, every 30 min until shipped and invoiced, then daily for 30 days, and when a page opens | new: stored JSON, a scheduled task, display. **Built**: read and stored 2026-12-02, read when the admin order page opens 2026-12-04 (reference §8.3, §9.4) |
| Display | *Odoo › Orders* only | customer order page and admin order page per branch; an "Odoo" column on nop's admin order list | widgets (section 6.4). **Built 2026-12-04**; the list shows a badge in the status cell, since nop's grids offer no column seam (reference §9.4–§9.6) |
| Courier links | — | a table of courier tracking addresses in the settings, used when `url` is `false` | new setting. **Built 2026-12-04** (reference §9.7) |
| Errors | Odoo's message on the row | show to an admin, log it, retry later **only** for network errors and HTTP 5xx | retry policy: a 4xx is final until someone fixes the data and presses *Send again* |

### 6.3 Print Name, in detail

**Built 2026-11-30** (product sync; tested on staging). The detail is in `References/Odoo_Plugin_Reference.md` §4.1.

- Odoo: `product.template.estore_print_name` is `none`, `optional` (costs extra; Odoo prices it) or `required`.
- **One plugin setting** (decided): *Odoo › Settings › Products from Odoo › Print name attribute* names the nop product
  attribute. Set the CW store setting *"Print Name" Product Attribute* (`MultiStoreSettings.PrintNameProductAttributeId`)
  to the same attribute, so `PrintNamePrefillEventConsumer` pre-fills it with the packname's `PrintName`.
- The product sync gives each product a **text box** mapping of that attribute: none for `none`, optional for `optional`,
  required for `required`. It touches only text box mappings of that attribute, runs on every sync (unchanged products
  included), and a failure leaves the product to be retried.
- **No duplicate specification.** The sync reads Odoo's print-name attribute from `res.company.cp_print_name_attribute_id`
  (staging: "Print Name", value "Add Name"). For a product with an optional or required print name it makes no
  specification from it and removes the one made before. A product whose print name is `none` keeps the specification.
- On staging: Summit Staff Polo has a required text box, Summit Jacket an optional one, the other six none. A second run
  changes nothing; setting the attribute to None changes nothing on the products.
- Still to do: the send reads the value from the line's `AttributesXml` and sends it as `print_name` (the send spec).
- **The price of an optional print name (Q17, built and tested 2026-12-01).** A second setting, *"Add a name"
  attribute*, gives an optional print name an "Add Name" checkbox priced at Odoo's `price_extra` (the jacket: +$7.50).
  The name box shows, and must be filled in, only when it is ticked; a required print name stays free. CW.Core finds
  the variant without the checkbox and adds its price to the variant's, so the line's price (the `unit_price` the send
  will put in Odoo) includes the extra, and subsidy pays it like the rest of the line (to confirm with the manager).
  The detail is in `References/Odoo_Plugin_Reference.md` §4.6; the extra is converted to nop's tax basis like the price
  (§12), and subsidy pays it (P16).
- The bulk-order grid sends no print name, so nop refuses a product whose print name is required there (accepted).
  With "Add Name" ticked the card sends the customer to the product page, which has nop's own form for a product that
  takes text.
- **Exchanges (built 2026-11-30, CW.Core).** A same-style or different-style exchange replacement takes the returned
  line's print name, so a product with a required print name can be a replacement
  (`Exchanges_Returns_CreditNotes_Reference.md` §7.2). A replacement whose print name is required is refused only when
  the returned line has none. Since 2026-12-01 a replacement's "Add Name" checkbox is ticked when it carries a name
  and left unticked when it carries none; the picker never offers it.

### 6.4 Where the status shows in nop

**Built 2026-12-04** (version `2026_12_04_DATA_2.2`). The plugin is a widget plugin, hidden from nop's widget list;
the update switches it on. The detail is the plugin reference §9.4–§9.6.

| Place | Hook | What it shows |
|---|---|---|
| Customer *My account › Order details* | `PublicWidgetZones.OrderDetailsPageBeforeproducts`, in CW.Core's fork of the page (after the shipments, before the products). CW.Core draws its approval status in `OrderDetailsPageTop` | "Delivery progress": per branch order, its lines and deliveries (date, address, carrier, con notes as links, boxes), and the posted invoices. Nothing the warehouse alone needs (send state, Odoo state, address check) |
| Admin order page | `AdminWidgetZones.OrderDetailsBlock` (beside CW.Core's packname card) | the Odoo card: where the order stands, per branch order its lines and deliveries, the nop shipment each delivery became, the invoices; *Refresh status* and *Send* with *Send orders to Odoo* |
| Admin order lists | `AdminWidgetZones.OrderListButtons` (*Sales › Orders*) and `CustomerDetailsButtons` (a customer's *Orders* tab), with a script that runs after each grid draw | an "Odoo: {status}" badge in the order status cell, coloured by status, the sales orders or the message as its title. Built as CW.Core's E / R badges are |

The last answer is stored on the nop side (`Odoo_OrderSend.StatusJson`), so a page never waits on Odoo. The admin
order page asks for a fresh read after it has loaded, when the stored answer is more than 15 minutes old. The customer's
page never calls Odoo.

---

## 7. The CW business rules the order send has to respect

A summary of the packname, subsidy, approval, exchange and credit-note documents, limited to what bears on sending an
order to Odoo. The full stories are in `CWDocs/*_Functional_Guide.md` and the references in `CWPlans/`.

### 7.1 The words, in one line each

| Term | Meaning |
|---|---|
| **Store** | One client's shop. Every CW feature is switched on per store: PackName, Subsidy, CreditNotes, Exchanges, BulkOrder, Approvals |
| **Branch** (`CORE_Branch`) | A site of the client, in a tree (`ParentBranchId`). Has addresses, an optional list of shipping methods, and `CardCode` = the Odoo `res.partner` id. A customer is linked to one branch (`CORE_CustomerBranch`) |
| **Department** (`CORE_Department`) | A store-wide group that cuts across branches ("Nursing"); a hidden `DEP_` role decides which products its people see |
| **Cost centre** | Where a line's cost is charged; store-wide or one branch's |
| **Packname list** | A group of packnames inside a branch; decides which managers reach them |
| **Packname** | One person (or group) uniforms are ordered **for**. Has a department, cost centre, `PrintName`, `POEntry`, `EmployeeNumber`. With an account the person orders for themselves; a **manager** orders for everyone they reach |
| **Packname selector** | The "Order for" bar managers use; each cart line belongs to the packname selected when it was added |
| **Subsidy** | What the client gives each packname to spend in an ordering period: free units and money per product group, plus general money (which may pay delivery). Used before store credit |
| **Credit note** | Store credit: money owed to a customer (from an approved return, or by hand), spent automatically at checkout |
| **Exchange / return** | The customer sends items back through CW's wizard. When authorised: subsidy comes back, paid money becomes a credit note, and an exchange produces a **replacement order** |
| **Order approval** | An order paid on account (default `Payments.CheckMoneyOrder`; never a card order) that a branch or department rule covers is **held** until an approver accepts it |
| **Bulk ordering** | Only a faster way to fill the cart; the order is an ordinary one |

### 7.2 How each kind of order is placed

| Kind | At placement | When "paid" | Odoo bearing |
|---|---|---|---|
| **Plain order** (no packname lines) | nop's checkout. Card (NAB): Paid → Processing. Check / money order: Pending / Pending. $0 (all store credit): Paid | Card at once; on account when an admin marks it paid | Line's branch = the customer's branch. **Settlement is written after `OrderPlacedEvent`**: wait for CW's `PlainOrderSettledEvent` before reading it |
| **Packname order** | CW's packname checkout: one nop order, many packnames, one destination per (address, shipping method). Writes a `PackNameOrderItem` snapshot per line and one `OrderShipping` row per packname, all before `OrderPlacedEvent` | As above; $0 payable = Paid | Each line carries its own packname, branch and department: a natural fit for the brief's per-line fields. **Cannot be edited** in admin, only cancelled |
| **Exchange replacement, nothing to pay** (Pathway A) | Placed automatically by the exchange workflow (`PlaceReturnOrderAsync`; the code calls it the "return order"): **Processing + Paid** whatever happens, no shipping, packname copied from the returned item, an order note "Related to Return Request ID …" | Always | Goods to ship: send it. Possibly $0. An **E** badge in admin |
| **Exchange replacement with a balance or fees** (Pathway B) | The replacement goes into the cart; the customer checks out normally. Fees are added to `OrderTotal` | As a normal order | Fees are inside `OrderTotal`, read through `IExchangeService.GetExchangeFeesAmountsAsync(order)` |
| **Order held for approval** | Placed as above, stays **Pending**; a `CORE_APR_OrderApproval` row (Pending) records the hold. Admin cannot change its status, ship or edit it | Accept → Processing (payment still Pending); decline or expiry → Cancelled and the lines go back to the cart | **Never send while held.** Send when accepted |

No order is created for the goods coming **back** in a return: the original order stays as it was, and the return
shows only as restored subsidy and credit notes. So Odoo never learns of a return today (open item B6).

### 7.3 The money

- nop's order columns `OrderSubtotal*`, `OrderShipping*`, `OrderTax` stay **gross**. **`Order.OrderTotal` is what the
  customer pays.**
- `CORE_PN_OrderSettlement` (one row per order that subsidy or store credit helped pay, all incl. tax):
  `SettleableAmount`, `SubsidyStockAmount`, `SubsidyShippingAmount`, `CreditNoteAmount`. Read it through
  `ICWOrderService.GetOrderSettlementAsync`, never from the ledgers.
- Exchange fees are not a nop column and not an order item; they are inside `OrderTotal`.
- So a gross Odoo order (nop prices) will be **higher** than what the customer paid by the subsidy, the store credit
  and any order-level discount. That is by design until the accountant decides how Odoo carries them (A9). The
  brief's only place for it is `note`, and the Odoo side warns that `note` is never invoiced: anything that should
  change the invoice travels as a line (8.2, Q5 and Q15).

### 7.4 What a placed order holds, per line

| Brief field | Where it comes from in nop | Note |
|---|---|---|
| `line_id` | `OrderItem.Id` | |
| `product_id` | combination `ODOO_{id}` or `Odoo.ProductVariantId` | as today |
| `quantity` | `OrderItem.Quantity` | |
| `branch_id` | packname line: `PackNameOrderItem.BranchId` → `CORE_Branch.CardCode`; plain line: the customer's branch's `CardCode` | the snapshot keeps the branch id and name, **not** the card code: read it live |
| `packname` | `PackNameOrderItem.PackName` | snapshot |
| `department` | `PackNameOrderItem.Department` | snapshot; `DepartmentId` 0 = none |
| `print_name` | the line's `AttributesXml`, value of the attribute `MultiStoreSettings.PrintNameProductAttributeId` | the product sync makes it a text box since 2026-11-30 (6.3); the attribute is the Odoo setting's, which should equal the store's |
| `unit_price` | `PriceExclTax ÷ Quantity` | if we send it (Q3) |
| — cost centre | `PackNameOrderItem.CostCenter` | no field in the brief: `note`, or ask |
| — PO number | `PackNameOrderItem.POEntry`, the packname's PO **as it was at placement** (since 2026-11-30; older lines have none) | Odoo's answer to Q12: a `po_number` per line |
| — destination address | `OrderShipping.ShippingAddressId` per packname (the order's copy), with `DeliveryAddressSource` and `SourceAddressId` saying where it was chosen from (since 2026-11-30) | Odoo's answer to Q2: the `destinations` list (PP18c). Only one of the four kinds of address below matches an Odoo contact (7.4a) |

Trap: on a packname order `Order.ShippingAddressId` is only the first packname's address and `Order.ShippingMethod`
is a joined string ("Standard, Express"). Never read them as the order's delivery.

### 7.4a Where a packname's goods go: the addresses it can choose

At the packname checkout every packname picks **its own** delivery address and shipping method (`_PackNameBox`).
Packnames sharing an address and method form one destination (`PackName_Order_Shipments.md` §2). The addresses offered
come from `PackNameCheckoutModelFactory.PrepareAvailableAddressesAsync`, and placement accepts only those
(`ShoppingCartOverrideService.IsAddressValidForCheckoutAsync`):

| # | Source | Table | Offered when | Who adds it | Known to Odoo? |
|---|---|---|---|---|---|
| 1 | The packname's **branch**: its default address first, then its other addresses | `CORE_BranchAddresses` | always | the branch sync (one address per synced branch); an admin can add more on *Manage Store › Branches* or *CW Admin › Branches* | **Only the synced one** (the address `Odoo.BranchAddressId` names). It is the Odoo contact whose id is `Branch.CardCode`. An address added in nop has no Odoo contact |
| 2 | The **packname's own** addresses | `CORE_PN_PackNameAddresses` | `AllowHomeDelivery` | an admin (*Manage Store › packname › Addresses*); a manager, through the add form's address block or the Excel import's address columns; the customer at checkout (*Add new address*, needs `AllowCustomersToAddAddress` as well) | No |
| 3 | The addresses of the packname's **customer account** (when it has one), minus those whose content repeats one of 2 | nop `CustomerAddresses` | `AllowHomeDelivery` | nop's My Account / admin customer page; a packname registration gives the account its own copy of the packname's address | No |
| — | Cost centre addresses | `CORE_PN_CostCenterAddresses` | **never**: they are kept on the admin screens but nothing at the checkout offers them | admin | — |

So `AllowHomeDelivery` decides whether a store's orders can go anywhere other than a branch. With it off, every
destination is a branch address. Most of the time that is the synced address, the Odoo contact itself, so the brief's
"the goods go to `branch_id`" holds. With it on, a destination can be a person's home that Odoo has never heard of.

What this means for the send:

- **`branch_id` alone loses the address** in three cases: a nop-only branch address (1, added in nop), a packname
  address (2) and a customer address (3). The brief gives the import no address field, and the integration user cannot
  create contacts, so today the goods would go to the branch. Today's code covers these cases by creating a delivery
  contact in Odoo (`ResolveShippingPartnerAsync`); the brief removes that code.
- **Which branch:** the line's packname's branch at placement (`PackNameOrderItem.BranchId`, from the packname list's
  `BranchId`), never the branch the address belongs to. A packname of branch A shipping to its own home address is still
  A's line.
- **A plain order** has one nop shipping address picked from the customer's own addresses at nop's checkout. That address
  is not a branch address either, so the same question applies. (Since 2026-12-22 a linked store delivers it only to the
  branch: reference §7 P18.)
- **Telling the cases apart** at send time is not an id comparison. Placement stores a **copy** of each destination
  address (`CWAddressService.InsertCheckoutAddressAsync`, a new `Address` row with no link back to the one chosen), so
  `OrderShipping.ShippingAddressId` never equals the branch's address id. **Built 2026-11-30:** placement now records
  the source (`DeliveryAddressSource`: branch / packname / packname's account) and the id of the address chosen
  (`SourceAddressId`), and the send works out the kind from them. A branch source is the Odoo contact itself (kind A)
  only when `SourceAddressId` is the address the branch sync maintains; any other address of the branch is kind B.
- **The branch sync marks the address it maintains (built 2026-11-30).** It records the address in the generic attribute
  `Odoo.BranchAddressId` on the branch and updates that one while the branch still has it. A branch synced before the
  marker existed takes its oldest address once. If the marked address is removed from the branch, the sync creates a
  new one, so an address an admin added is never overwritten (`References/Odoo_Plugin_Reference.md` §4.2). This was
  the hazard found while checking this section: the sync used to update the oldest address, whoever had added it.
  Nothing reads the marker yet: the send spec will, and must say which wins when the branch's `DefaultAddressId`
  (CW.Core, the admin's default) names another address.

### 7.5 Events that decide when to send

| Moment | Event in nop 5.00 | Use |
|---|---|---|
| Paid | `OrderPaidEvent` | the brief's main trigger |
| Placed (pay on account) | `OrderPlacedEvent`; for a plain order wait for `PlainOrderSettledEvent` | order of consumers is not guaranteed: the approval hold is applied by **another** `OrderPlacedEvent` consumer, so check `IOrderApprovalService.IsOrderHeldAsync` (or the `CORE_APR_OrderApproval` row) rather than trusting the moment |
| Approval accepted | no CW event: `OrderStatusChangedEvent` from Pending to Processing, after the approval row reads Approved | pick held orders up here |
| Cancelled | `OrderStatusChangedEvent` to Cancelled (**nop 5.00 has no `OrderCancelledEvent`**; the handover names one) | cancel path (Q4) |
| Deleted | `EntityDeletedEvent<Order>` / the soft delete | cancel path |

Since the handler order is not guaranteed and the queue is in memory, the simplest safe shape is: the events only
**mark** an order as pending, and a scheduled task decides each time whether it may be sent (not held, not cancelled,
paid or on account, store mapped).

### 7.6 Loose ends in the CW documents that touch Odoo

- `CWPlans/Order_Approval_Analysis.md` §9.4 / O1: the current Odoo send would send a held order (it skips only
  cancelled and deleted). The new send must check the hold.
- The credit-note views ignore `Order.Deleted`: a deleted, not cancelled, order still uses up store credit.
- A Pathway A replacement is Paid even when a balance was left over (logged, never collected), so Odoo may see a paid
  order whose `OrderTotal` is above 0.
- **Today's send overcharges shipping on a shared destination.** Each packname's `OrderShipping` row carries the whole
  destination's charge (`OrderProcessingOverrideService`, the loop over `details.ShippingData` after `GetShoppingCartShippingTotalsAsync`), and
  `OrderSyncService.GetDestinationsAsync` adds those rows up. So a destination shared by three packnames sends three times
  its shipping to Odoo. The new send must take one row's charge per destination, and any other reader of these rows
  needs checking for the same mistake.
- `ExchangesLogic` still has a `// TODO Sync the new order to the ERP` at the Pathway A placement, and some exchange
  documents still say Jim2 where they mean the ERP.

---

## 8. Proposed next steps and the questions to ask first

### 8.1 Steps

| # | Step | Who | Output |
|---|---|---|---|
| 0 | **Look at the two addon methods on staging, read-only.** Confirm `estore_order_status` answers (`found: false` for a made-up number), and that `estore.store`, `res.partner.estore_inherited_id` and `product.template.estore_print_name` are readable by the plugin's key. Add them to *Run Diagnostics* | me, with your go-ahead | proof the contract exists on staging |
| 1 | **Ask the questions in 8.2** (manager / client) | you | answers recorded in the spec |
| 2 | **Spec, part A: the send.** Payload builder; `estore_import_order` call; reshaped `Odoo_OrderMapping` (one row per nop order: state, message, attempts, sent, last status JSON, last read, next read); the print-name product sync (**built 2026-11-30**); held reasons (no store mapping, no branch, unlinked product, missing required print name); retry rule (5xx and network only); the *Orders* page reworked to the new states; remove the sale-order, partner and destination code | me (Tier 2: spec + independent review) | **Done 2026-12-02**: `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §8 |
| 3 | **Spec, part B: when to send.** Event consumers mark orders pending (section 7.5); a scheduled task drains the pending list through the queue, sending only what may go (not held for approval, not cancelled, paid or on account, store mapped) | me | **Done 2026-12-02**, as a scheduled task that scans for the orders that may go (no event consumers): the same reference, §8.4 |
| 4 | **Spec, part C: status back.** A scheduled task reads `estore_order_status` on the brief's schedule; storage; customer and admin widgets; the list column; the courier table on Configure | me | Reading and storing the status **done 2026-12-02** (the same reference, §8.3); showing it (the widgets, the list badges, the courier table) and recording nop shipments from Odoo's deliveries **done 2026-12-04** (`2026_12_04_DATA_2.2`, the same reference, §9; P21 closed) |
| 5 | Apply, build, unit tests (I write and run the tests), install the update on your site | you apply, I test | **Done 2026-12-02** for steps 2–3 (version `2026_12_02_DATA_2.0`) |
| 6 | **Live test against staging**, the brief's five checks plus ours (packname orders, print name, approvals, exchanges) | together | **Done 2026-12-02** for steps 2–3: two dev-site runs, sales orders S00139–S00144; the print-name price is still to check (reference §7 P24) |
| 7 | Fold everything into `References/Odoo_Plugin_Reference.md`; move the old specs to `CWPlans/Deprecated/` (`CLAUDE.md` §0.4) | me | **Done 2026-12-02** for steps 2–3 and the status read: the send's spec and its two fixes are in `CWPlans/Deprecated/` |
| 8 | **The 3 December brief** (section 6): destinations by address and method with the charge read once, no hold for a missing country, the *Odoo takes delivery addresses* setting | me (spec + review), you apply | **Done 2026-12-02** (`2026_12_02_DATA_2.1`): dev-site run S00145–S00148; folded into the reference §8.2 / §8.6, spec in `CWPlans/Deprecated/Odoo_Order_Send_Brief3Dec_Spec.md` |

Parts A and C are independent once the mapping table is designed, so they can be applied in two batches.

**Done so far (2026-11-30):** step 0 (below). Ahead of the send spec, the parts that did not wait for Odoo's updated
contract were built, applied and tested on the dev site against staging: the print-name product sync with no duplicate
specification (6.3), the branch-sync filter on `estore_address_type` (4.4), and in CW.Core the delivery address source,
the PO number snapshot and the exchange replacement's destination (7.4, 7.4a). Diagnostics now checks
`estore_print_name` and `res.company`. **Still for step 2:** reading the status back, one destination per delivery
address, the A–D decision from `SourceAddressId` and the address the branch sync maintains (recorded in
`Odoo.BranchAddressId` since 2026-11-30, 7.4a), and sending `print_name` and `po_number`. Also built the same day: an
exchange replacement takes the returned line's print name (6.3), and the dead-code cleanup
(`References/Odoo_Plugin_Reference.md` §7 P11). The Q17 change (P7) was built and tested on 2026-12-01
(6.3; spec and test plan `Deprecated/Odoo_PrintName_Charge_Spec.md`). Also open: kind E's address type, `contract_version` on staging, GST on the
print-name extra (8.2, the second batch of 2026-12-01), and two branch-sync findings
(`References/Odoo_Plugin_Reference.md` §7 P12, P13), both closed on 2026-12-11 (reference §10.2, §10.3).

#### Step 0 result (2026-11-30, staging instance, read-only)

Run with the key and URL from *Odoo › Settings*; nothing was created or changed in Odoo.

| Check | Result |
|---|---|
| Addon | `cityweb_estore` installed, version **20.0.4.0.0** (the Odoo list's item 13 names 20.0.3.0.0 for PP18c, so their numbering has moved on: ask which version carries PP18c). **Answered 2026-12-01:** 20.0.4.0.0 or higher carries PP18c, already on their test system and on staging |
| `estore_order_status`, made-up number | Answers `{"order_number": …, "found": false, "branches": [], "invoices": []}`. **No `contract_version`**. Since PP18c is on staging (row above), this contradicts the agreed item 18; asked again 2026-12-01. Still none on 20.0.4.0.1 (2026-12-02); the setting *Odoo takes delivery addresses* stands in for it (reference §7 P17) |
| `fields_get` | Allowed on `res.partner`, `product.template` and `estore.store`. Our item 19 question is answered: the plugin's user may call it |
| `res.partner.estore_address_type` | **Already exists**, a selection with `branch_extra` and `packname` only (by design, Odoo's answer of 2026-12-01: C and D are both `packname`; kind E asked again). No contact carries it. `estore_packname_ref` exists too. So the field's presence does not mean PP18c is in; `contract_version` remains the signal, and the branch-sync filter can be switched on now (it skips nothing today) |
| `product.template.estore_print_name` | Readable: `none` / `optional` / `required`. On staging Summit Staff Polo is `required`, Summit Jacket `optional`, the other six `none` |
| Stores | Odoo has three, all active, all mapped in `Odoo_StoreMapping`: Odoo 1 → nop 3 (Acme), Odoo 2 → nop 5 (Summit), Odoo 3 → nop 4 (Coastal Council) |
| `res.partner` by `estore_inherited_id = 1` | The Acme company and its two delivery contacts (Northside, Southside) |
| Other fields seen | `res.partner`: `estore_invoice_mode`, `estore_ready_mode`, `estore_packing`, `estore_box_limit`, `estore_company_name`; `estore.store`: `invoice_mode`, `pricelist_id`, `warehouse_ids`. `estore_invoice_mode` bears on Q15 |

### 8.2 Questions to ask before the spec

Each has my recommendation.

**Answered by the Odoo side (2026-11-27 to 2026-11-29):** Q1 (shipping: a fee per destination on one freight-fee
product), Q2 (addresses: the `destinations` list, step PP18c) and Q12 (`po_number` and `cost_centre` per line). See
`nopcommerce-packname-addresses-reply.md` and `nopcommerce-packname-addresses-answers.md`. Q13–Q15 were added on
2026-11-29, Q16 and Q17 on 2026-11-30.

**The Odoo side's feedback on Q3–Q17 (2026-12-01)**, relayed by the manager and recorded question by question in
`Odoo_Open_Questions_For_Manager.md`: they agree with Q3, Q6–Q9, Q13, Q14, Q16 and Q17, and disagree with "note only"
for Q5. Settled: Q3, Q6 (the exchange fee on its own fee product, decided 2026-12-01), Q7, Q8, Q9, Q14, Q17. Still
open: Q13 (will a store allow self-registration), Q16 (does the client want the order PO), Q5 and Q15 (the
accountant), and Q4, Q10, Q11 (their answers still to come). What the send spec takes from the answers:

- **Price** (Q3, Q17): `unit_price` = `PriceExclTax ÷ Quantity`, as planned. Odoo's pricelist then has no effect on
  eStore orders. An optional print name's `price_extra` is inside that price since the Q17 change (6.3), so the send
  puts it in `unit_price` and adds no separate charge; its spec checks on staging that Odoo does not add `price_extra`
  on top. The sync converts both from Odoo's own tax setting since 2026-12-23 (plugin reference §12).
- **Nothing in `note` is invoiced** (Q5, Q6). The exchange fee travels as one line on the exchange-fee product
  (`OdooSettings.ExchangeFeeProductCode`, already a setting; decided 2026-12-01). Odoo is asked to create the product
  and confirm `estore_import_order` accepts a line on it. The shipping travels as the destination's freight fee (Q1).
  Subsidy, store credit and order discounts wait on the accountant: the proposal is the company invoiced gross for
  subsidy, negative or discount lines for store credit and order discounts.
- **Card payments** (Q15): Odoo's proposal is a payment block in the import (amount, reference, method), recorded on
  the invoice from an "eStore Payments" journal, so a card order shows paid or part paid. Contract change, after the
  accountant confirms.
- **Order PO** (Q16): an optional order-level `po_number` in the payload, the reference of every branch order and ahead
  of the line POs. The client wants it (2026-12-14) and the eStore keeps it on the order since 2026-12-22
  (`Order_Approval_Analysis.md` §14). Left: the Odoo side names the field, then the send fills it in (P30).
- **Order number** (Q8): the prefix (`OrderSettings.CustomOrderNumberMask`) must be set before the first real order,
  on each site, because Odoo matches a resent order by its number. The dev site's prefix is set before step 6.
- **Default branch** (Q13): if a store gets one, it may only be a branch synced from Odoo; Odoo refuses a delivery
  contact as `branch_id`. A branch an admin created in nop is not a candidate either.
- **Placed by** (Q14): `note`. A field later means a contract version change (PP18e).

**Second batch, 2026-12-01** (manager's relay; detail and the questions sent back in `Odoo_Open_Questions_For_Manager.md`,
last section):

- **Exchange-fee product:** "check it exists, and generate it in Odoo if it doesn't". Open: who creates it. The eStore
  creating it would need the live integration user to create products, against Q10. Recommended: Odoo creates it once
  (or their import does when it is missing); the eStore's diagnostics check it is there.
- **GST on the print-name extra:** Odoo says the extra includes GST; staging says the opposite (company
  `tax_excluded`, 15% tax not included). Settled 2026-12-14: read Odoo's own tax setting. Built 2026-12-23: the product
  sync converts both, whichever basis Odoo uses (plugin reference §12).
- **Addon version:** 20.0.4.0.0 or higher carries PP18c. So the order-send spec can be written against PP18c; the
  missing `contract_version` on staging is asked again (Step 0 table).
- **Address types:** `branch_extra` (B) and `packname` (C and D) only, by design; A is the branch itself; the kind
  sent with each order is kept for tracing. Answered: `packname` for C and D is fine. Open: kind **E** (a plain order to
  the customer's own address, agreed 29 November as items 15 and 17), which their table leaves out. Until it is
  confirmed, the send spec treats E as not yet supported: a plain order to a non-branch address is held with a reason.
  **Settled 2026-12-22:** Odoo will not take E, and in a store linked to Odoo the checkout now delivers a plain order only
  to the customer's branch (reference §7 P18). The hold stays as a safety net.

| # | Question | Recommendation |
|---|---|---|
| Q1 | **Shipping.** The import has no shipping field. nop charges shipping per destination (CW.Freight). Does Odoo add its own delivery charge, or should the shipping travel as a line? | Ask. If Odoo charges by its own rules, send nothing and mention nop's shipping in `note` |
| Q2 | **Addresses that are not an Odoo contact** (7.4a). Three kinds: a packname's own address and its customer's (both only with `AllowHomeDelivery`), and a branch address added in nop. A plain order's address is a fourth. The import only knows `branch_id`, and the integration user cannot create contacts. Where do those goods go? | Ask the client for an **optional address on each line** (or per branch group) in `estore_import_order`, with Odoo creating or reusing a delivery contact under the branch. That keeps home delivery working, which today's code handles by creating the contact itself. Until then, send to the branch with the address in `note` and flag the order on the *Orders* page. Also ask whether any store will actually switch home delivery on: if none will, a note is enough |
| Q3 | **Price.** Send `unit_price` (nop's price is what the customer saw and paid) or let Odoo's pricelist price it? | **Send `unit_price`**: the invoice must match what nop charged, and per-store pricelist prices are not in nop yet (changeover C7). Revisit when nop shows pricelist prices. **Settled 2026-12-01** (Odoo agrees; it has no price method for nop to call yet) |
| Q4 | **Cancel.** The brief has no cancel method, and the integration user cannot write `sale.order`. How does a nop cancellation reach Odoo? | Ask for an `estore_cancel_order` method, or agree that cancellations are done by hand in Odoo and nop only flags them |
| Q5 | **Subsidy, store credit, exchange fees, order discounts.** No fields. Is the note enough for the accountant (open item A9)? | ~~Note for now~~. **Odoo disagrees (2026-12-01):** a note does not change the invoice. Now asked of the accountant per amount: subsidy invoiced to the company gross; store credit and order discounts as negative or discount lines; exchange fees on their fee product |
| Q6 | **Exchange replacement orders** (section 7.2: placed by the workflow as Paid, no shipping, possibly $0; or checked out with fees). Send them like any order, and how should Odoo know the goods coming back? | Send them (goods ship), with "Exchange replacement for order N" in `note`. Returns into Odoo stay a later phase (B6). **Agreed 2026-12-01**, with: fees in `note` are never invoiced; the exchange fee needs its own fee product; receiving returns later is a standard Odoo return. **Decided 2026-12-01:** the exchange fee is one line on the exchange-fee product (`OdooSettings.ExchangeFeeProductCode`); Odoo to create it and confirm the import accepts the line |
| Q12 | **PO number and cost centre.** CW has a PO per packname (live, not snapshotted) and a cost centre per line; the brief has no field for either | Ask whether Odoo needs them. If yes: ask for `po` and `cost_centre` line fields, and snapshot the PO at placement in CW.Core |
| Q7 | **Orders held for approval.** | Send only once approved: a held order is not "placed" for the warehouse. **Settled 2026-12-01** |
| Q8 | **The order number.** nop's `CustomOrderNumber` is the order id unless the mask is set. Do they want a prefix such as `NOP-`? | Set nop's *Custom order number mask* (`OrderSettings.CustomOrderNumberMask`) per environment, and send `CustomOrderNumber` unchanged. **Settled 2026-12-01**: set it before the first real order; a later change breaks the resend match |
| Q9 | **Write-back into nop.** Should Odoo's shipments update nop (create nop `Shipment` records, mark shipped / delivered), and should a posted, paid invoice mark a pay-on-account order paid? | Show only in this version, as the brief says; nop's order status untouched. Ask whether they want more later. **Settled 2026-12-01** (for now). **Changed 2026-12-04:** nop now records a shipment for each done delivery (D2, option A, so the goods can be returned), which changes nop's shipping status; the invoice still changes nothing. Put to the manager as Q18 in `Odoo_Open_Questions_For_Manager.md` |
| Q10 | **The production API user.** The brief says the integration user can read the catalogue and call the two order methods. Today's send needs create rights; the new one does not | Good news: the new design needs no write rights. Confirm the two methods are allowed for the integration group |
| Q11 | **Branch list source.** The brief lists branches by `estore_inherited_id = store`; the branch sync reads the store's `partner_link_ids` and their delivery contacts | Keep the sync as it is. **Checked on staging 2026-11-30:** on all three stores the two give the same contacts (Acme 22, 23, 24; Summit 26–29; Coastal Council 30–32), archived ones included. Only the live system remains to confirm |
| Q13 | **Customers without a branch.** Odoo's customer is always a branch: a packname line carries the packname's branch, a plain order the ordering customer's branch (`CORE_CustomerBranch` → `Branch.CardCode`). A customer gets a branch only from the admin customer page, a packname save or the storefront packname forms; one who signs up on nop's normal registration page has none, and the order is **held** ("The customer is in no branch"). Will any store let customers register themselves, and which branch should they get? | Ask. If no store allows self-registration, the held reason is enough. If one does, give the store a default branch for new customers (a store setting), rather than holding their orders. **Odoo agrees (2026-12-01)**: the default must be a real branch, never a delivery contact. **Answered (manager, 2026-12-14) and built (2026-12-21):** stores will allow it, and the registration form asks for the branch whenever the store has an active branch (`MultiStore_Management_Reference.md` §8i), so a registered customer's orders are not held. A customer registered before then, or by an external sign-in, still needs the admin to link a branch |
| Q14 | **Who placed the order.** Neither the brief nor today's send tells Odoo the ordering customer's name or email; Odoo sees only branches, packnames and delivery contacts. A manager ordering for others is not named anywhere | Put "Placed by {name}, {email}" in `note`, and ask the manager whether Odoo staff need more (for example a field on the sales order). **Settled 2026-12-01**: the note; a field later is a contract version change (PP18e) |
| Q15 | **Invoices for orders paid in nop.** Odoo invoices the branch / company. For a pay-on-account order that is right; for an order an employee paid by card in nop, Odoo only gets "Paid in nop" in `note`, so the company could be invoiced for goods already paid | Ask with Q5 (the accountant): how Odoo should invoice an order paid in nop, for example a field marking it paid, or a payment registered against the invoice. **Odoo's proposal (2026-12-01):** invoice the company; a payment block in the import (amount, reference, method) recorded from an "eStore Payments" journal, so the invoice is paid or part paid. The accountant confirms first |
| Q16 | **The 4.6 order PO (CustRef).** 4.6 (`NOP46/Nop.Plugin.Jim2.BE`) had one PO per order in a store-chosen checkout attribute: `Jim2DefaultSettings.CustRefMethodId` (None / `StoreCustRef` / `OrderId`), `CustRefCheckAttributeId`, `CustRefOnApproval` (the approver enters it: `OrderApprovalModelFactory.cs:227`, `ApprovalController.cs:511`). With one packname in the cart and the company's `POEntryEnabled` on, the box defaults to that packname's `POEntry`, editable (`ShoppingCartOverrideModelFactory.cs:1525-1578`); plain orders show the same box, empty. Sent to Jim2 as every job's `CustRefNo` (`JimOrdersService.cs:1379`, `:1572`); a quote's reference is copied into it (`Jim2ShoppingCartController.cs:1502`); the attribute cannot be deleted while a setting uses it (`CustRefCheckoutAttributeFilter`). 4.6 also had `OurRef` and an item-description attribute the same way. 5.00 has none of it: its only PO is `PackName.POEntry`, kept per line at placement (`PackNameOrderItem.POEntry`), so a plain order sends none | **Port it as 4.6 had it:** a per-store setting naming the checkout attribute (on, required by the attribute); default from the single packname's `POEntry`; an "enter at approval" option on CW.Core's approval engine; the attribute protected from deletion. The send uses it as the order's PO (`client_order_ref`, and `po_number` on lines without their own), keeping each packname's PO on its lines. New work, outside the delivery-details spec; ask whether `OurRef` is needed too. **Odoo agrees (2026-12-01)**, with a different shape: an optional order-level `po_number` in the payload (not `client_order_ref`), the reference of every branch order, ahead of the line POs. Contract change. **The client wants it (2026-12-14); the checkout and approver parts are built (2026-12-22, `Order_Approval_Analysis.md` §14).** Still open: the name of the Odoo field (P30) |
| Q17 | **Price extra of an optional print name.** Odoo prices the print name per product: `cp_print_name_mode` is "Optional (price extra)" or "Required (in the price)", and the template value of its print-name attribute (`res.company.cp_print_name_attribute_id`, "Print Name") carries `price_extra` (Summit Jacket "Add Name" +$7.50; Summit Staff Polo $0). The synced nop text box has no price, so nop does not charge it, and with Q3's `unit_price` Odoo records the line without it | Charge it: model an optional print name as a checkbox value "Add name (+price_extra)" with the text box conditional on it (nop attribute conditions), the price from Odoo; required stays a plain required text box. Its own change, after the manager answers with Q3 (`References/Odoo_Plugin_Reference.md` §7, P7). **Settled 2026-12-01**: Odoo agrees; the integration user can read `price_extra`, and `unit_price` must include it. **Built and tested 2026-12-01** (6.3; plugin reference §4.6) |

---

## 9. Cheat sheet

### 9.1 SQL (local database, `CLAUDE.local.md`)

```sql
-- Settings (the key is shown as its length only)
SELECT Name, CASE WHEN Name LIKE '%apikey%' THEN CONCAT('<', LEN(Value), ' chars>') ELSE Value END
FROM Setting WHERE Name LIKE 'odoosettings.%';

-- Store links and branches from Odoo
SELECT * FROM Odoo_StoreMapping;
SELECT Id, Name, ParentBranchId, CardCode, BranchCode, StoreId, Active FROM CORE_Branch WHERE Deleted = 0;

-- Products from Odoo and their variant links
SELECT Id, Name, Sku, ManufacturerPartNumber, Published FROM Product WHERE ManufacturerPartNumber LIKE 'ODOO[_]%';
SELECT ProductId, Sku, ManufacturerPartNumber FROM ProductAttributeCombination WHERE ManufacturerPartNumber LIKE 'ODOO[_]%';
SELECT EntityId AS ProductId, [Key], Value FROM GenericAttribute
WHERE KeyGroup = 'Product' AND [Key] IN ('Odoo.ProductVariantId', 'Odoo.ProductSyncMarker', 'Odoo.Category');

-- Order send state, the deliveries recorded as nop shipments, and the last runs
SELECT NopOrderId, StateId, ProgressId, OdooOrderNames, Message, OdooStoreId, StatusReadOnUtc, NextStatusReadOnUtc
FROM Odoo_OrderSend ORDER BY UpdatedOnUtc DESC;
SELECT NopOrderId, DeliveryReference, SaleOrder, ShipmentId, Note, CreatedOnUtc FROM Odoo_OrderShipment ORDER BY Id DESC;
SELECT TOP 20 * FROM Odoo_LogEvent ORDER BY Id DESC;

-- What a packname order carries per line
SELECT oi.Id, oi.ProductId, oi.Quantity, oi.PriceExclTax, oi.AttributeDescription,
       p.PackName, p.BranchId, p.Branch, p.Department, p.CostCenter
FROM OrderItem oi LEFT JOIN CORE_PN_PackNameOrderItem p ON p.OrderItemId = oi.Id
WHERE oi.OrderId = @orderId;
```

`sqlcmd` needs `-I` (the CW tables have filtered indexes).

### 9.2 Calling Odoo yourself (PowerShell)

Paste the key from *Odoo › Settings* when asked; it stays in the session only.

```powershell
$odoo = "https://<odoo-host>"
$key  = Read-Host "Odoo API key"
$headers = @{ Authorization = "bearer $key" }
function Invoke-Odoo($model, $method, $body) {
    Invoke-RestMethod -Method Post -Uri "$odoo/json/2/$model/$method" -Headers $headers `
        -ContentType "application/json" -Body ($body | ConvertTo-Json -Depth 10)
}
```

Then, for example (all read-only):

```powershell
Invoke-Odoo "estore.store" "search_read" @{ domain = @(); fields = @("id","name","active","partner_link_ids") }
```

```powershell
Invoke-Odoo "res.partner" "search_read" @{ domain = @(,@("estore_inherited_id","=",3)); fields = @("id","name","parent_id","type","city","active") }
```

```powershell
Invoke-Odoo "product.template" "search_read" @{ domain = @(,@("estore_ids","!=",$false)); fields = @("id","name","default_code","estore_ids","estore_print_name","product_variant_ids") }
```

```powershell
Invoke-Odoo "estore.store" "estore_order_status" @{ store_id = 3; order_number = "DOES-NOT-EXIST" }
```

The last one should answer `found: false`. **Do not call `estore_import_order` from here**: it makes real sales orders.
PowerShell needs `@(,@(...))` to keep a one-condition domain as a list of lists.

### 9.3 Odoo screens to keep open while testing

| To check | Odoo |
|---|---|
| Stores, departments | eStore app |
| A product, its stores, departments, print-name setting | Sales › Products › the product (eStore fields) and its *Variants* button |
| A variant's id | Sales › Products › Product Variants › open it; id in the address bar |
| A branch | Contacts › company › *Contacts & Addresses* |
| The orders a nop order made | Sales › Orders, search by Customer Reference (the nop number) |
| Shipping it (for status tests) | the sales order › *Delivery* button › set quantities › *Validate* (partial → *Create Backorder*); courier and tracking on the delivery's *Additional Info* tab |
| Invoicing it | the sales order › *Create Invoice* › *Confirm* (posts it) |
