# Integration.Odoo — plugin reference

What the plugin is and how it works, for a developer meeting it cold. The 5.00 port is recorded in
`CWPlans/Deprecated/Odoo_Port_Spec.md`; the 4.9 design with its per-phase test plans is in the 4.90 source's
`CWPlans/Odoo_Store_Department_Product_Sync_Spec.md` (`CLAUDE.md` §3.1).

## 1. What it does

A sync from Odoo 19 to nopCommerce over Odoo's JSON-2 API (`POST {url}/json/2/{model}/{method}`,
`Authorization: bearer {api key}`, `X-Odoo-Database`), and the order send the other way: nop's orders go to Odoo through
the eStore addon's import method (§8). Nothing else is written to Odoo. What Odoo reports back is shown on nop's order
pages and recorded as nop shipments (§9).

| Sync | Odoo source | nop / CW.Core target |
|---|---|---|
| Stores | `x_store` | nop `Store`, linked through `Odoo_StoreMapping` |
| Departments | `x_department` (its `x_studio_store`) | CW.Core `Department` and its `DEP_{storeId}_{name}` customer role |
| Products | `product.template` / `product.product`, attributes, images | nop `Product`, attributes, combinations, pictures, categories, store mappings, department ACL, the print-name text box (§4.1) and the "add a name" checkbox that prices an optional print name (§4.6); shipped unless Odoo calls the product a service (§4.7) |
| Branches | `x_store.x_studio_companies` (`res.partner`, type company) and their delivery addresses | CW.Core `Branch`: the company a top-level Head Office, each delivery address a branch under it, except the eStore's own delivery addresses (§4.2) |
| Orders (nop → Odoo) | `estore.store/estore_import_order`, read back with `estore_order_status` | nop orders become Odoo sales orders, one per (branch, destination); the state and last status kept in `Odoo_OrderSend` (§8) |
| Order status (Odoo → nop) | `estore_order_status`: branch orders, lines, deliveries, invoices | an Odoo card on the admin and customer order pages, a badge on the admin order lists, and a nop shipment for each delivery Odoo has done (`Odoo_OrderShipment`, §9) |

**Run order: Stores → Departments → Products → Branches.** Each sync resolves its parents from the ones before it;
a record whose parent is not mapped yet is logged and skipped. The Sync Log page shows the buttons in that order.

## 2. Rules carried from the 4.9 design

| # | Rule |
|---|---|
| D3 | A store with no URL in Odoo is still created, with empty Url / Hosts. |
| D4 | Only active stores and departments are created. nop stores are never deleted. |
| D5 | Incremental: a store or product is skipped only when **both** `x_studio_sync_revision` and `write_date` are unchanged. Stores keep them on the mapping row, products in the `Odoo.ProductSyncMarker` generic attribute (`revision|write_date|tax|variants`; the tax part since 2026-12-23, §12.2, the variants since 2026-12-28, §15.2). The category of an unchanged product is compared too (§16). Departments and branches are compared on every run and saved only when something differs (§10.2, §11.1). |
| D6 / O8 | Identity. Stores: `Odoo_StoreMapping` (one-to-one, unique on both columns). Departments: CW.Core's natural key (store, name). Products: `ManufacturerPartNumber = ODOO_{template id}` first, then SKU, never a product linked to another template. Combinations: `ODOO_{product.product id}`, then the 4.9 composite link, then the variant code. Branches: `CardCode` = Odoo partner id. |
| D8 | A department **is** a role: created through CW.Core (`IMultiStoreService`, `ICustomerOverrideService.SaveDepartmentCustomerRole`), never reimplemented here. |
| D10 | Products with no store or department still sync. |
| D11 | Archived in Odoo → reflected in nop: department deactivated, product unpublished (never deleted, so a reactivation finds it again) with its marker cleared, delivery address → branch deactivated, store → logged only. Archived records are never created. |
| D12 | Store updates never destroy nop configuration: an empty Odoo URL never blanks Url / Hosts, an Odoo host is added to the host list, `DisplayOrder` and `SslEnabled` are set on create only, and a new store never sorts ahead of the existing ones. |
| D13 | Head Office = top-level branch; the parent is re-applied on every update, since Odoo owns the hierarchy. A new branch then goes through CW.Core's `ProvisionNewBranchAsync`, as one created in the admin does: its default packname list, when the store uses branches as packname lists and has the PackName feature on (added in 5.00; 4.9 skipped it). |
| D14 | Images: Odoo sets a product's first image; after that nop owns the pictures. A later change to Odoo's main image is logged once (SHA-256 fingerprint in `Odoo.MainImageFingerprint`), never applied. An image that could not be saved is tried again at the next sync; one nop cannot read is not (§13.2). The variants' own pictures follow the same rule: one gallery picture for each different image, and a variant that has a picture in nop keeps it (§14). |
| O3 | Product visibility fails **closed**: a new product is created restricted, and unresolved stores / departments restrict it to what did resolve; the marker is saved only when both resolved and every step before them succeeded (§13.2), so the product is retried. |

## 3. Structure

| Part | Where |
|---|---|
| Admin pages | `Controllers/OdooAdminController` — Configure (settings, the *Products from Odoo* card, Test Connection, Run Diagnostics) and Sync Log (sync buttons, events grid with a child grid of traces, trace view), `[CheckPermission(MANAGE_PLUGINS)]`. The Orders page and its sends need *Send orders to Odoo* (§8.6); `OrderStatusCard` and `OrderBadges`, which serve the order pages, need nop's *Orders › View* (§9). Views in `Views/OdooAdmin/`, script `Content/Admin/Odoo/odoo-admin.js` (server values through `.odoo-configure-config` / `.odoo-synclog-config`). |
| Order status display | `OdooIntegrationPlugin` is also a widget plugin (hidden in the widget list): `Components/OdooOrderStatusAdminViewComponent`, `OdooOrderStatusViewComponent`, `OdooOrderListBadgesViewComponent`; `Factories/OdooOrderStatusModelFactory`; views in `Views/Order/`; scripts and styles in `Content/Admin/Odoo/` and `Content/Odoo/`. §9 |
| Shipments from Odoo | `IOdooShipmentService` / `OdooShipmentService`, the pure rules in `OdooOrderShipmentRules` and `OdooTrackingLinks`, the transaction helper `OdooTransaction`; the e-mail token in `OdooShipmentTokenConsumer` and `OdooShipmentTokenScope`; table `Odoo_OrderShipment`. §9.3, §11 |
| Background syncs | `IOdooSyncQueue` / `OdooSyncQueue` over a bounded channel; `OdooSyncBackgroundService` runs one request at a time, each in its own DI scope. A sync type is claimed when queued and released in a `finally` when done, so the same sync cannot be queued twice. |
| Odoo API | `IOdooApiService` / `OdooApiService` (named `HttpClient`, 30 s timeout). Responses in `Models/Responses/`; Odoo's `false` for an empty field and its `[id, name]` many-to-ones are read by the converters in `StringOrFalseJsonConverter.cs` and `OdooMany2OneConverter.cs`. A record that cannot be read is reported in the page's errors, not thrown. |
| Syncs | `StoreSyncService`, `DepartmentSyncService`, `ProductSyncService`, `BranchSyncService`; each counts every record once (`SyncTally`). |
| Sync log | `Odoo_LogEvent` (one row per sync run with its totals) and `Odoo_Log` (its traces); `IOdooLogService`. |
| Order send | `OrderSyncService`, `SendOdooOrdersTask` (scheduled, every 5 minutes), `Odoo_OrderSend`; the *Odoo › Orders* page (`OdooAdminController.Orders`, `Views/OdooAdmin/Orders.cshtml`). §8 |
| Settings | `OdooSettings`, global (store 0): URL, database, username, the API key (protected with Data Protection, `ApiKeyProtected`, read only through `IOdooApiKeyProtector`; §10.1), last sync, the order send's settings (automatic send, placed from, on-account payment methods, the exchange fee product code; §8.6), the courier tracking addresses (§9.7), the days until a shipment is marked delivered (§11.2), `PrintNameProductAttributeId` (§4.1) and `PrintNameChoiceProductAttributeId` (§4.6), both on the *Products from Odoo* card on Configure. |
| Locale | `Infrastructure/OdooLocaleResources.cs`, keys `Integration.Odoo.*` (`OdooLocaleResources.Prefix`), installed on install and on a DATA version update. Until 2026-11-17 the prefix was `Plugins.Integration.Odoo.*`; the update deletes what is left under it (`PreviousPrefix`). |

**CW.Core coupling** (`CLAUDE.md` §10.2 Pattern C): the `.csproj` references the built
`Presentation/Nop.Web/Plugins/CW.Core/Nop.Plugin.CW.Core.dll` with `Private=false` / `ExcludeAssets=runtime`, and
`NopCommerce.sln` builds CW.Core first. Without `Private=false` a second CW.Core DLL would land in this plugin's folder.
`plugin.json` declares `"DependsOnSystemNames": [ "CW.Core" ]`, so nop refuses to install the plugin before CW.Core:
installed without it, the plugin's types cannot load and **the site does not start**.
The services used: `IBranchService`, `IMultiStoreService`, `ICustomerOverrideService`, `IAclOverrideService`.

**Feature switches.** The plugin reads no CW.Core feature switch. Departments, branches and department ACL are written
whatever `MultiStoreSettings` says, as in 4.9: the sync fills the data, the switches decide what the store uses.

## 4. Print name, eStore delivery addresses, the PO number and shipping (2026-11-30)

Version `2026_12_01_DATA_1.8`. Tested on the dev site against the staging instance on 2026-11-30. The price of an
optional print name came the next day (§4.6, version `2026_12_01_DATA_1.9`), and the shipping rule on 2026-12-03 (§4.7,
no version change).

### 4.1 Print name in the product sync

Odoo's `product.template.estore_print_name` says whether the customer may type a name to print on the product: `none`,
`optional` or `required` (`false` when empty, read as none).

- **The setting.** *Odoo › Settings › Products from Odoo › Print name attribute* (`OdooSettings.PrintNameProductAttributeId`,
  0 = None). One plugin setting, not a store setting, because one Odoo product can be on several stores. The CW store
  setting *"Print Name" Product Attribute* (`MultiStoreSettings.PrintNameProductAttributeId`) should name the same
  attribute, so CW.Core's packname print-name prefill fills the box. With None the step does nothing.
- **Per run.** `SyncOdooProductsAsync` reads the setting once. An attribute deleted from nop since it was chosen gives one
  warning and the run syncs no print names.
- **Per product** (`SyncPrintNameAttributeAsync`): `none` removes the product's mapping of the attribute; `optional` /
  `required` add a **text box** mapping (after the product's other mappings) or set its *Is required*. Only a text box
  mapping of that attribute is touched: a mapping of another control type is left alone with a warning, so an admin who
  picks an attribute the variant sync also uses (such as *Size*) loses nothing. A value the code does not know
  (`ParsePrintNameRequirement`, case and spaces ignored) is logged and treated as none. nop treats a text box as
  non-combinable, so combinations are not affected. While an *"Add a name" attribute* is set, an `optional` print
  name also gets a priced checkbox, and the text box is shown by it (§4.6); `GetPrintNameShape` decides which.
- **When it runs.** On create and update, after attributes and variants: after a failure no matching marker is saved,
  as after a failed attribute step, so the next run retries it. On the unchanged (skipped) path it runs every time, because
  the setting can change while the product does not; a change there makes the product count Updated.
- **No duplicate specification.** Odoo names its print-name attribute per company in
  `res.company.cp_print_name_attribute_id` (on staging `[9, "Print Name"]`, value "Add Name"). While a print-name
  attribute is set, the run reads those ids (`IOdooApiService.GetPrintNameAttributeIdsAsync`; empty when `res.company`
  has no such field) and finds the nop specification attributes the attribute step made from them, by exact name.
  For a product whose `estore_print_name` is optional or required, the attribute step makes no specification from
  that attribute (unless its `create_variant` is `always`), and the print-name step deletes the product's rows of those specification
  attributes (counted Updated). A product whose print name is none keeps the specification: it has no text box, so the
  specification is its only sign of the print name. The specification attribute itself is never deleted. A failure to
  read the company setting is a warning, and the run syncs specifications as before.
- **Going back to None** removes nothing. A product's specification comes back only when Odoo next changes the product,
  since its marker has not moved.

### 4.2 The branch sync skips eStore delivery addresses

The eStore addon marks a `res.partner` contact it made as one of its own delivery addresses (a packname's, an extra
branch address, a customer's) with `estore_address_type`. Such a contact is never a branch (`IsBranchContact`: any
value means not a branch).

- Once per run, before the store loop, the sync asks Odoo whether the field exists (`IOdooApiService.HasFieldAsync`,
  `fields_get`). Present: the delivery addresses are read with it and the log says the filter is on. Absent (an older
  addon): a warning, and every delivery contact is synced as today. **If the check itself fails, the run fails**: no
  branches are made from contacts it cannot tell apart.
- A marked contact whose branch exists and is active: that branch is **deactivated**, writing only `Active` and
  `UpdatedOnUtc`, never through the normal update, which would copy a packname's or customer's address onto it. Counted
  Updated. A marked contact with no branch, or an inactive one, is Skipped. The summary line ends with
  "N eStore delivery address(es) not synced as branches".

**The address it maintains** (added 2026-11-30, no version change; `CWPlans/Deprecated/Exchange_PrintName_And_Odoo_Prep_Spec.md`
part 2). A branch can have several nop addresses: the one the sync keeps in step with the branch's Odoo contact, and
any an admin adds. The sync records which one is its own in the generic attribute `Odoo.BranchAddressId` on the branch
(`OdooConstants.BranchAddressIdAttribute`, key group `Branch`).

- `SyncAddressAsync` picks the address with `SelectMaintainedAddress`. While the recorded address is still one of the
  branch's addresses (`CORE_BranchAddresses`), it is that one. With nothing recorded yet (a branch synced before the
  marker existed), it is the oldest of them. When the branch has no address, or the recorded one was removed from the
  branch, the sync inserts a new address and links it. So an address added in nop is never taken over.
- The chosen address is compared with the contact on every run (company name, street, street 2, city, postcode,
  country, state, phone, email), and saved only when one of them differs (§10.2). Those fields belong to Odoo: an edit
  in nop lasts until the next branch sync, and only first and last name are nop's own (§10.3). The marker is written
  only when its value changes, so a run that finds the same address writes no generic attribute row.
- The order send reads the marker: a destination whose `OrderShipping.SourceAddressId` is the marked address is the
  Odoo contact itself (kind A); any other address of the branch is an extra branch address (kind B) (§8.2).

### 4.3 The order send's PO number

The send reads each line's PO number from CW.Core's snapshot `PackNameOrderItem.POEntry`, taken at placement, instead
of the packname's current `POEntry`. Changing a packname's PO number no longer changes what a placed order sends.
`OrderSyncService` does not depend on `IPackNameService`. Lines placed before the snapshot existed send no PO number.
Each line sends its own as `po_number` (§8.1), and Odoo sets the sales order's customer reference from it: staging's
S00143 reads `PO-ODOO-A`, and S00142, whose line had none, reads the nop order number.

### 4.4 Run Diagnostics

The *product.template (eStore fields)* line also checks `estore_print_name`; a new line checks that the API user may read
`res.company`.

### 4.5 Traps

| Trap | What happens |
|---|---|
| Odoo refuses a request naming a field it does not have | the whole `search_read` fails. So a field not every Odoo has is read only after `fields_get` finds it (`HasFieldAsync`): `estore_address_type`, `cp_print_name_attribute_id`. `estore_print_name` is read without a check (decided): an Odoo without that addon field fails **every** product fetch |
| nop's specification-attribute name search is a *contains* match | `GetSpecificationAttributesByNameAsync("Print Name")` also returns "Print Name Position". The print-name step deletes rows, so it keeps only the attribute whose name equals Odoo's exactly |
| The print-name setting and the CW store setting are separate | the sync uses the plugin's; CW.Core's prefill uses the store's. Point both at the same attribute |
| `Branch.DefaultAddressId` and `Odoo.BranchAddressId` are separate | the default is CW.Core's, set by an admin, and the packname checkout offers it first; the marker is the sync's, which never sets the default. They can name different addresses. The order send reads only the marker: kind A is the marked address whatever the default says (§8.2) |
| The "add a name" checkbox only charges with CW.Core installed | nop puts a checkbox in the variant: a ticked line would match no combination, and a combination with its own price takes no option's price. CW.Core's two catalogue rules (§4.6) fix both. The checkbox needs no setting there, but without them the $7.50 is never charged and the line loses its variant |
| Odoo keeps a removed attribute value, deactivated, with its old price | only an active value (`ptav_active`) prices the checkbox; without the field the lowest id could be an old one |
| A changed *"Add a name" attribute* leaves no setting naming the old checkbox | the sync finds it through the print-name text box's condition (`ConditionAttributeXml`) and removes it; a checkbox found any other way would be left charging |
| An admin's *Shipping enabled* on a synced product | the next sync sets it back to the rule (shipped unless Odoo calls the product a service), logged and counted *Updated*, as an unpublished product is published again (§4.7) |
| The API key belongs to one server's Data Protection key ring and one site folder | a new server, a lost or replaced key ring (`App_Data/DataProtectionKeys`), or the site moved to another folder cannot read the key. nop sets no application name, so Data Protection tells sites apart by content root path. Configure then shows a red line, and every Odoo action is refused until the key is typed again. On a live site: keep the key ring across deployments, share it between servers, and keep the site folder. `ExternalAuth.SSO` needs the same for its secrets (§10.1) |

### 4.6 The "add a name" checkbox: the price of an optional print name (2026-12-01)

Version `2026_12_01_DATA_1.9` (four locale resources). Manager question Q17: Odoo charges extra for an optional print
name (Summit Jacket: "Add Name" +$7.50), and the line's `unit_price` sent to Odoo must include it. Tested on the dev
site against the staging instance on 2026-12-01 (T1–T16, all passed).

- **What the customer sees.** On a product whose print name is optional, an "Add Name [+$7.50]" checkbox; the name
  box is hidden until it is ticked, and must then be filled in. Ticking it adds the extra to the price. A required
  print name stays a required name box at no charge, as Odoo prices it into the product. With CW.Core's print name
  setting pointing at the same attribute, the hidden box arrives pre-filled with the packname's print name, and a line
  added unticked carries no name (nop drops the text of a condition that is not met).
- **The setting.** *Odoo › Settings › Products from Odoo › "Add a name" attribute*
  (`OdooSettings.PrintNameChoiceProductAttributeId`), next to the print name attribute. 0 (None, the default until the
  page is saved) keeps an optional print name a plain text box with no charge. The page refuses the print name
  attribute in both lists ("Choose an attribute other than the print name attribute."): nop allows one mapping per
  attribute per product, and CW.Core finds the print name by attribute. The run reads it once, after the print name
  attribute: ignored without one, or when it names the same attribute; an attribute deleted from nop gives one warning
  and the run syncs optional print names as plain text boxes.
- **The checkbox** is a nop `Checkboxes` mapping with exactly one value, named and priced as the value of Odoo's
  print-name attribute on the template (`res.company.cp_print_name_attribute_id`; "Add Name" on staging, `price_extra`
  7.50 on the jacket). The text box stays the print name mapping, **required, with a condition on that value**
  (`ConditionAttributeXml`), so nop's own conditional attributes do the rest: the page hides the box, the cart drops
  the text and skips the required check while the box is unticked.
- **Per product** (`SyncPrintNameAttributeAsync`, then `SyncPrintNameChoiceAsync`):
  - The checkbox is created where the text box is (the text box moves after it). The value is kept to one: extra values
    are deleted, and the name and price follow Odoo's value. The price is rounded to nop's four decimals so it is not
    a change on every run, and is never a percentage or pre-selected.
  - Odoo's value is `FindPrintNameValue`: an **active** value (`ptav_active`) of the print-name attribute, the lowest id
    when there are several. With none, no checkbox is created or repriced, a warning is logged and the product is
    **not** recorded as synced, so the next run tries again (a checkbox priced at 0 would charge nothing silently). A
    checkbox of a previous attribute has already been removed by then, so the text box's condition can name a deleted
    mapping until a run finds Odoo's value.
  - The checkbox is removed when the print name is no longer optional, and when the setting is set to None or to
    another attribute. The old checkbox is found through the text box's condition, since the setting no longer names
    it (log: "Removed the "add a name" checkbox of another attribute…").
  - When the product's mapping of the checkbox attribute is not a checkbox, the product's print name is left as it
    is (checkbox and text box), with a warning.
- **Read on every run.** `price_extra` lives on `product.template.attribute.value`; changing it may not move the
  template's revision or `write_date`. The print-name step already runs on the unchanged path, so the value is read
  there too: one read per product with an optional print name per run. A changed price counts the product Updated.
- **Tax.** `price_extra` is on the same basis as the product's price in Odoo, so it is converted to nop's *Prices include
  tax* with the product's own tax, like every other price (§12). On staging that is a 15% tax not included in the price.
- **CW.Core does the charging** (`CLAUDE.md` §13.4). nop puts a checkbox in the variant, so on its own a ticked line
  matches no combination and loses the variant's price, SKU, stock and picture, and the Odoo variant the send names;
  and a combination with its own price (`OverriddenPrice`, Odoo's variant price) takes no option's price adjustment.
  `ProductAttributeParserOverride.FindProductAttributeCombinationAsync` finds the combination without the checkboxes
  no combination is made of. `ShoppingCartOverrideService.GetUnitPriceAsync` adds their price to the combination's
  (a percentage of the combination's price for a percentage adjustment; rounded as nop rounds; no discount on it).
  Both return to nop at once for a line that ticks no checkbox. Every line price goes through the second: cart,
  checkout, both placement paths, subsidy allocation, re-order, wishlist, the product page's live price
  (`ShoppingCartController.cs:932`) and the exchange's price difference. So a packname's subsidy and store credit
  settle the $7.50 like the rest of the line (to confirm with the manager, §7 P16). This plugin's product sync takes
  `IProductAttributeParser` too (for the condition XML), and DI gives it CW.Core's override.
- **Exchanges** (CW.Core, `Exchanges_Returns_CreditNotes_Reference.md` §7.2). The picker never offers the checkbox.
  A replacement gets it ticked when it carries the returned line's name and left unticked when it carries none: a
  same-style jacket for a jacket bought with a name keeps the name and the $7.50 (no difference); a polo with a name
  exchanged for the jacket pays the $7.50 in the difference; a jacket bought without a name is replaced without one.
- **Bulk ordering.** The list puts the checkbox as a pin above the grid: unticked, the grid orders as before; ticked,
  the card sends the customer to the product page, which has nop's own form for any product that takes text
  (`BulkOrdering_Design.md` §19.4).
- **The order send** sends the line's price, the extra included, in `unit_price`, and no separate charge (Q17; §8.1).
  Whether Odoo adds `price_extra` on top when a line has a print name is still to check on staging (§7 P24).
- *Generate all combinations* in nop's admin makes no combination for the checkbox: CW.Core's parser leaves out only
  checkboxes, so a new dropdown or colour still matches nothing, as the duplicate check of *Generate all combinations*
  and *Add combination* needs.

### 4.7 Shipping: a synced product is shipped unless Odoo calls it a service (2026-12-03)

No plugin update: no resource, setting or migration. Tested on the dev site against the staging instance on 2026-12-03.

- **The rule.** `ProductSyncService.IsShipped(type)`: a synced product is shipped (`IsShipEnabled`) unless its
  `product.template.type` is `service`. Odoo 18 to 20 have `consu`, `service` and `combo`; Odoo 17 also had `product`.
  A missing or unknown type reads as shipped. The weight no longer decides it (it is still copied; CW.Freight's flat
  rates never read it). `type` is in `OdooApiService.CoreProductFields`, so the product fetch and *Run Diagnostics*
  read it.
- **All three paths.** A new product and a changed one (its marker moved) take the rule. An unchanged product (the
  marker matches) is updated when its flag differs from the rule, as an unpublished product is published again. The
  line reads "Product SKU … unchanged (marker), marked as shipped", "marked as not shipped: it is a service in Odoo" or
  "published again: it is on an active Odoo store", joined by `; ` when two apply, and counts *Updated*. The next sync
  skips it.
- **Odoo owns the flag.** An admin's *Shipping enabled* on a synced product is set back by the next sync (§4.5).
- **Orders.** An order of these products asks for a delivery address and a CW.Freight method and pays its charge; with
  *Include shipping on subsidy* on, subsidy pays it too. A plain order now has a shipping address, so the send gives it a
  kind (§8.2). A plain order of services alone has none and is still held ("no shipping address", §7 P20).
- **Returns wait for a nop shipment.** CW.Core offers a shipped product's units for return only once a nop shipment
  holds them (`ExchangeService.GetReturnableQuantitiesAsync`), and nop's *Return requests for completed orders only*
  waits for *Complete*. Since 2026-12-04 the plugin records a nop shipment for each delivery Odoo has done (option A,
  decided 2026-12-03; §9.3), so an admin no longer adds it by hand. An on-account order still never becomes *Complete*
  (§7 P26). The flag is read at the return, not at the order, so orders placed before the sync changed it are affected
  too.
- **The dev-site run.** The 8 synced products (all `consu` on staging) were marked as shipped by the first sync and
  skipped by the second; an admin's untick was put back by the next. A plain order of the jacket to the Junior Campus
  branch address (NOP-5057) went as S00149, kind A, with "Shipping: Standard Delivery" at 9.95. Its return page offered
  nothing until a shipment was added and delivered. Staging has no eStore product of type `service`, so the unit tests
  cover that case (§6).
- **Only a customer without a packname placed a plain order** at the time of this run, and so it is still. Since
  2026-12-22 a linked store delivers it only to the customer's branch (§7 P18). A customer with a packname
  always orders as one: clearing the selector selects their own packname. On the dev site every registered customer
  but the admin has one, so the run placed the plain order as the admin, put in an Odoo branch for the run.

## 5. Odoo 19 and Odoo 20

Checked 2026-10-28 against the client's Odoo 20.0+e test instance and Odoo's 19.0 / 20.0 documentation.

- **API.** The plugin uses only the JSON-2 API (`POST /json/2/<model>/<method>`, bearer key, named parameters) and the
  unauthenticated `/web/version`. Odoo's JSON-2 page is the same for 19.0 and 20.0. What Odoo 20 changed is the legacy
  XML-RPC / JSON-RPC API (its `db` service removed; `common` / `object` removed in Odoo 22), which the plugin does not use.
- **Models and fields.** Every model, field, filter field and method the plugin uses exists on Odoo 20 with the type
  it expects (`product.template`, `product.product`, `product.template.attribute.line` / `.value`, `product.attribute`,
  `res.partner`, `res.users.context_get`, `x_store`, `x_department`).
- **Images.** Odoo 20 returns every binary field as an object `{content, size}`; the 4.9 run on Odoo 19 saw that shape
  only for some records. All three image fields read go through `OdooBinaryJsonConverter`, which takes both forms.
- **Attribute display types.** Odoo 20 offers `radio`, `pills`, `select`, `color`, `multi`, `image` and `range`. The
  plugin maps the first four; any other becomes a nop dropdown. The test instance uses only `radio` and `color`.
- **Partner types** are `contact`, `invoice`, `delivery`, `other`; the plugin reads `delivery`.
- **Instance prerequisites, either version.** External API access needs a Custom Odoo plan. An API key lasts at most
  three months, so the key in *Odoo › Settings* must be renewed before it expires (an expired key fails every sync and
  Test Connection). Odoo refuses a `search_read` that names a field it does not have, so the instance needs the apps
  whose fields the plugin reads: **Website / eCommerce** (`description_ecommerce`,
  `website_description`, `compare_list_price` on templates) and **Inventory** (`qty_available` on variants, which sets
  each combination's stock quantity).
- **Client contract.** The Studio models are the client's, not Odoo's: on the test instance `x_studio_companies` is a
  one2many (via `res.partner.x_studio_estore`). The unused `x_studio_external_id` and `x_studio_contract_version`
  requests were removed on 2026-10-28.
- **Reading one more Odoo field.** Add the property to the response class **and** the field to the request in `OdooApiService`. Odoo sends only
  the fields a request names, so a property nobody asks for stays empty with no error. `OdooRequestedFieldsTests` fails when the two differ.

## 6. Tests

`Tests/CW.Tests/Integration.Odoo/`: the sync queue (claim, refusal, release, release on a failed write), `SyncTally`,
and the Odoo JSON converters. `OdooRequestedFieldsTests` checks that each read asks Odoo for exactly the fields its response class
holds (P39). `ProductSyncDepartmentTests` runs the product sync over CW.Core's own access service, `DepartmentSyncSameNameTests` the archived and
the active department of one name (§11.7), and `OdooProductDepartmentReadTests` covers
the read of archived departments (§17). `BranchSyncUnnamedContactTests` (18 cases) runs the branch sync against a fake Odoo that answers over HTTP: contacts without
a name, contacts that cannot be read, and a request that fails (§18). On 2027-01-02 the whole of `Tests/CW.Tests` is 2,879 cases. The syncs themselves need a live Odoo and are tested by hand (4.9 spec §5.6, §6.5, §7.5,
§8.3).

`PrintNameAndBranchContactTests` pins the `estore_print_name` parse, `IsBranchContact` and the `false`-as-empty reads of
both new fields; `Many2OneIdsTests` the company print-name attribute ids; `OrderSyncServiceTests` that the PO number
comes from `PackNameOrderItem.POEntry`. CW.Core's `CheckoutAddressSourceTests` cover the address source a packname
order records. `BranchAddressMarkerTests` pins `SelectMaintainedAddress`: the recorded address while the branch still
has it (even when it is not the oldest), none when it was removed, the oldest when nothing is recorded, and none for a
branch without addresses.

`PrintNameChoiceTests` pins `GetPrintNameShape` (required; optional with and without the checkbox attribute; none and an
unknown value) and `FindPrintNameValue` (the print-name attribute's active value, the lowest id of several, a
deactivated one skipped, none when the template has none). CW.Core's `ProductAttributeParserOverrideTests` run nop's own
attribute XML to show a ticked line finds its combination, where nop's parser finds none. The sync's database writes and
the unit price are covered by the dev-site run (§4.6).

The order send (§8): `OdooOrderPayloadRulesTests` pins the pure rules: the destination key, the kind from the address
source, the same place, the unit price, the on-account list, the retry delays and which 4xx refuse, the placement guard,
the held back-off and a hold that ends at a known time (`HeldNextAttemptOnUtc`), progress, the read schedule, the
payload's JSON names with empty fields left out, and the status JSON. `OrderSyncServiceTests` runs the send against a
fake Odoo: kinds A–E and P, shared destinations, the contract version, approval and payment holds, the placement hold
and its next attempt, the retry and refusal paths, the fee lines, the note, and that `GetDueOrderIdsAsync` takes a
placement-held order a second after its five minutes and not a minute before. `OdooOrderSyncSummaryTests` pins the
Orders page row. CW.Core's `PackNameDeliveryAddressEmailTests` pins §8.5's e-mail rule through
`PreparePackNamesShippingInfoAsync`. The queries against SQL Server, the migration, the task and the pages are covered
by the dev-site runs of 2026-12-02.

The 3 December brief (§8.2): `OdooOrderPayloadRulesTests` pins `PackNameDestinations` (the grouping by address and
method, the `-1` / `-2` numbering by smallest packname id, pickups as `P`, rows of no packname left out, the charge read
once) and `TakesDestinations` both ways. `OrderSyncServiceTests` sends two packnames sharing an address and a method as
one destination charged once, one address by two methods as two destinations with each packname's lines keyed to its
own, an address with no country without `country_code`, and, with the setting ticked, a kind C order without asking
Odoo its version.

`ProductShippingTests` pins `IsShipped` (§4.7: `consu`, `combo`, `product`, empty and missing are shipped; `service`,
in either case, is not) and that `CoreProductFields` asks for `type`. The three paths that write the flag are covered by
the dev-site run of 2026-12-03.

The status and shipments (§9), against the four real answers from staging in
`Tests/CW.Tests/Integration.Odoo/Fixtures/OdooStatus/`, embedded in the test assembly and read through `OdooStatusFixtures`:
- `OdooStatusParseTests`: the four answers parse (line ids, the satchel and its con note, the backorder link, the
  invoice's branch orders, `false` addresses, a `waiting` delivery with no items, `found: false`), and an answer with
  `null`, a number for text or `false` for a list parses with those fields empty.
- `OdooStatusJsonConverterTests`: each lenient converter on every JSON token.
- `OdooOrderShipmentRulesTests`: `SelectDeliveries` (done only, no cancelled branch order, nothing recorded twice, oldest
  first with the backorder after its first) and `PlanShipment` (unknown line, another order's line, a product not
  shipped, a fractional quantity, a line listed twice, a quantity cut to what nop can still add, nothing left).
- `OdooTrackingLinksTests`: Odoo's http(s) link first, a `javascript:` one ignored, the courier match, the escaped number,
  a stray `{` in an address, and the table's check.
- `OdooShipmentServiceTests`, against fakes of nop's services that undo their writes when the transaction rolls back:
  one shipment per done delivery, shipped with notify on and Odoo's date; nothing on a second call; a
  row with no shipment when hand shipments cover the delivery; a pickup; a deleted and a cancelled order; a failure
  that leaves the order's later deliveries for the next read, also after nop has shipped; a commit that fails counts
  nothing.
- `OrderSyncServiceTests`: the try stamped before every call (an unmapped store included), the row's Odoo store over
  the mapping, the 6-hour retry warned once, `found: false`, recording only after a found read, the admin log event
  only when there is something to log, a send that never records, the card's read only when stale, configured, not
  cancelled and unlocked, and a read that finds another one recording the order.
- `OdooOrderStatusModelFactoryTests`: the customer card leaves out what Odoo cancelled and draws nothing when that is
  everything; the admin card's shipment links. `OdooOrderBadgeTests` and `OdooOrderSyncSummaryTests`: the badge and
  "In progress". `OdooOrderPayloadRulesTests`: `IsStatusStale`.

The pages, the migration and nop's real shipment flow are covered by the dev-site run of 2026-12-04 (§9.10).

The API key and the branch sync's changes (§10), with `EphemeralDataProtectionProvider`:
- `OdooApiKeyProtectorTests`: the round trip with the prefix; empty in, empty out; a plain, foreign or damaged value
  read as false with no exception.
- `OdooApiKeyResolveTests`: `ResolveApiKey` throws the "enter it again" message for an unreadable key.
- `OdooApiKeyUpdateTests`: `OdooPlainApiKey.ProtectAsync` protects a plain key and deletes every old row. It keeps a
  readable protected key, and replaces an unreadable one with the plain key. An empty row or no row is handled. When
  the protector, or even the warning, throws, nothing is thrown, saved or deleted. `DeleteRowsAsync` is pinned too.
- `BranchSyncChangeTests`: both `ApplyPartner…` helpers, field by field (null against empty is no change, case is a
  change), and a whole `SyncAllBranchesAsync` run over mocks:
  - nothing changed: nothing saved, both branches skipped;
  - one field changed: one updated;
  - the marker alone: no change;
  - a new address: updated.
- `OrderSyncServiceTests`: with an unreadable key, a due read or a due order logs one error and touches no send row;
  nothing due logs nothing; the card reads nothing.
- `OdooOrderStatusModelFactoryTests`: `ReadOnOpen` with a readable, an unreadable and no key.

The update, the pages and the task are covered by the dev-site run of 2026-12-11 (§10.4).

The department sync's changes and the delivered step (§11):
- `DepartmentSyncChangeTests`: `ApplyOdooToDepartment` (no change, a change of case, a reactivation, both), and the
  service over mocks: an unchanged department writes nothing and counts skipped, a misnamed role is saved without the
  department, a missing role saves both.
- `OdooShipmentServiceTests`: a shipped order waits, with 0 days it is delivered at once, a pickup order always is; a
  late read delivers in the same read; the step's choice of shipments (due, not due, delivered, a hand shipment, a
  cancelled, deleted or pickup order), its batch size and deadline, 0 days with a backlog; a failure rolls back, stamps
  the row and skips the order's other shipments, the 6-hour backoff, a success clearing the stamp; the order's
  per-request cache entry removed after a rollback.
- `OdooShipmentTokenConsumerTests`: the links of an Odoo shipment, a hand shipment's number as text, the encoding, no
  number, and when the token is listed.
- `OdooTrackingLinksTests` (`ForDelivery`, `FromStatus`, `ToHtml`), `OdooOrderShipmentRulesTests` (the 0–60 range, the
  clamp, the note), `OrderSyncServiceTests` (`MarkShipmentsDeliveredAsync` runs with no readable key, logs only when
  something happened, never throws) and `SendOdooOrdersTaskTests` (the delivered step first, the send after it).

The pages, the real e-mails and the task are covered by the dev-site run of 2026-12-21 (§11.6).

The tax of the prices (§12):

- `OdooProductTaxTests`: the conversion both ways, that Odoo gets back the price it sent (4,286 prices at 10% and 15%, with
  and without an extra), the marker, and which tax a product has or why it is not synced.
- `OdooProductTaxServiceTests`: what is read from Odoo and nop, and when a run stops.
- `ProductSyncTaxTests`: whole product syncs against a fake Odoo. Its stand-in for nop's generic attributes reads a
  product's rows once per run, as nop does outside a web request (§12.5).

Complete products (§13), over the same fake Odoo and nop (`ProductSyncRunTestsBase`):

- `OdooVariantReadTests`: 0 to 250 variants all read once, one archived between two reads hides no other, a read that fails
  half way gives no half list, each picture asked for once.
- `ProductSyncRetryTests`: an image, a category or a web address that failed is tried again, for a new and for a synced
  product; an image nop cannot read is not; the category with the same name is taken; variants that cannot be read leave
  those in nop as they are.
- `ProductSyncVariantPictureTests` (§14): each rule with its exception; main images replaced, deleted or added later, in Odoo
  and in nop; an admin's own choices; the colour's picture; a product synced before; a link or a picture that could not be
  saved, tried again. The fake nop answers only pictures that are in the gallery, as nop does.
- `ProductSyncArchivedVariantTests` (§15): a variant archived, restored, or deleted and created again; options added, removed and
  renamed in Odoo; an option nop has and Odoo does not; which combination a variant takes. The refusal itself is CW.Core's:
  `OrderableCombinationServiceTests`, `OrderableOptionsCartTests`, `BulkOrderGridOrderableTests`, `ReturnSubmissionCheckTests` and
  `ExchangeApprovalReasonTests`.
- `ProductSyncCategoryTests` (§16): a product moved, a category renamed, taken away or deleted in Odoo; categories an admin added; a step that
  fails; a record that cannot be read; two nop categories with the same name.

## 7. Open items

| # | Item |
|---|---|
| O1 / O2 | Meaning of `x_studio_external_id`, and first-run matching to stores that already exist in nop (by host, then name). |
| O4 | `write_date` is the template's: an edit that touches only a variant or an attribute value's `price_extra` is skipped until the template is next written. Except the print-name value's `price_extra`, which is read on every run (§4.6), and a variant added, archived or restored, which syncs the product at the next run (§15.2). |
| O6 | **Closed (CW.Core design).** CW.Core 5.00 defines an inactive department as "no new assignments": a product keeps the access record it has for the department, but **the packnames of the department no longer see the product**, because CW.Core gives a packname no role for an inactive department (`CustomerOverrideService.GetDepartmentRoleIdAsync`; corrected 2026-12-30). So an archived Odoo department keeps the product ACL it had, and `SaveAclDepartmentAsync` adds no new inactive department. Since 2026-12-30 this holds when the product changes in Odoo too, while it has no active department (§17). |
| O10 | **Closed 2026-12-30: a product with departments in Odoo is never opened to everyone because nop could not give it one** (§17). It ran against a stand-in; the archived department is still to be checked on the new staging. |
| P1 | **Closed 2026-12-11: the API key is protected** with Data Protection (`OdooSettings.ApiKeyProtected`, §10.1). The update protected the plain key and deleted its row; a key this server cannot read is refused everywhere with one message, and the scheduled task then touches no send. |
| P2 | **Closed 2026-11-02.** The plugin list showed CW.Core's logo for Odoo. The cause was stale files in `Plugins/Integration.Odoo/` (CW.Core's `Areas/`, `Content/`, DLLs and `logo.png`, left by an earlier build); the current build writes only the plugin's own files plus `refs/Nop.Plugin.CW.Core.dll`, which Razor runtime compilation needs. The plugin now ships its own `logo.png` (CW style, "ODOO"), copied by a `.csproj` entry. A checkout whose output still holds the old files needs that folder emptied and rebuilt. |
| P3 | **Run 2026-10-28** against the client's Odoo test instance (Odoo 20.0+e; address in `CLAUDE.local.md`): all four syncs, a no-change second run and a change run pass (`CWPlans/Deprecated/Odoo_Port_Spec.md` §5.1). |
| P4 | **Closed 2026-10-28.** The Store and Department fetches requested `x_studio_external_id`, which nothing read; an Odoo without it refused the whole request. Removed from both requests and response classes. A field the plugin requests must exist in every Odoo it syncs from: Odoo fails the whole `search_read` on one unknown field. |
| P5 | An Odoo image nop cannot decode (an SVG, such as Odoo's default *Expenses* icon) is logged as a warning and the product syncs without a picture. It counts as synced, so it is not tried again at every run (§13.2). |
| P6 | **Closed 2026-12-02: the order send** (§8). One import per nop order with its destinations and their kind, the status read back, a scheduled task; the marker decides kind A over the branch's default address. What it leaves open is P17–P25. |
| P7 | **Closed 2026-12-01: the price extra of an optional print name** (manager question Q17). The "add a name" checkbox, priced from Odoo's `price_extra`, and CW.Core's two catalogue rules (§4.6). Option B (charge whenever a name is typed, no checkbox) was set aside: the eStore pre-fills the name box with the packname's print name, so every optional print name would be charged unless the customer cleared it. |
| P8 | **A required print name in CW.Core's exchanges and bulk ordering.** Exchanges **closed 2026-11-30**: a same-style or different-style replacement takes the returned line's print name, so a product with a required print name can be a replacement (CW.Core; `CWPlans/Exchanges_Returns_CreditNotes_Reference.md` §7.2). The bulk-order grid sends no print name, so nop refuses such a product there; accepted, since Odoo refuses the line without a name too. |
| P9 | **Odoo's `estore_address_type` has no `customer` value yet** (staging has `branch_extra` and `packname`). The filter treats any value as "not a branch", so a new value needs no change here. |
| P10 | **Closed 2026-12-01: addon version.** Odoo's list named 20.0.3.0.0 for PP18c; the Odoo side answered that 20.0.4.0.0 or higher carries it. Staging runs `cityweb_estore` 20.0.4.0.1 (2026-12-02), yet its status answer still has no `contract_version` (P17). |
| P11 | **Closed 2026-11-30: dead code removed** (`CWPlans/Deprecated/Exchange_PrintName_And_Odoo_Prep_Spec.md` part 3). `ProductSyncService.GetMimeTypeFromFilePath`, the unused `visibility` local and the `INopFileProvider` dependency; the test variable `productId` in `SyncOdooProductsAsync` and, with it, `FetchProductsAsync`'s `odooProductId` parameter; `FetchProductsAsync`'s commented-out code and its second `endpoint` assignment; `OdooPartnerResponse.CompanyType`, `Type`, `ParentId`, `ChildIds`, `Ref`, `IsCompany`, `Properties` and the class `OdooPartnerProperty`; the broken doc comments in `OdooApiService` and `IOdooApiService`. In CW.Core, the unused `customer` and `storeId` parameters of `IShoppingCartOverrideService.IsAddressValidForCheckoutAsync` and of `PackNameCheckoutModelFactory.ResolvePackNameAddressIdAsync`. |
| P12 | **Closed 2026-12-11: the branch sync saves and counts only real changes** (§10.2). Before, every branch was counted *Updated* and saved, with its address, on every run (seen 2026-11-30). A run that changes nothing now reports every branch *Skipped*, with an "is unchanged" line each, and writes nothing. |
| P13 | **Closed 2026-12-11, no code: the address the sync keeps belongs to Odoo** (§10.3). A branch address the sync created cannot be saved in *CW Admin › Branches › Edit address* until first name, last name, email, postcode and phone are filled in (seen 2026-11-30). The sync owns every field but the names, so the contact is completed in Odoo. |
| P14 | **Built 2026-12-23: the sync converts Odoo's prices to nop's tax basis and sets the product's tax category** (§12). The dev-site run used a stand-in for Odoo, because the staging had expired. **Still open, on the new staging:** 1. *Run Diagnostics* shows `account.tax` allowed; 2. one product sync; 3. one plain and one packname order sent, compared with Odoo's own totals. **Also open, for the AUD database:** a tax that is included in Odoo's price is covered by unit tests only. With it, one question for the Odoo team: the send gives `unit_price` without tax. When Odoo's own tax is "included in price", does their import add the tax to it? If not, the order is short by the GST in Odoo. Nothing in the eStore can settle this. |
| P15 | **A cart line keeps a removed checkbox** (pre-production, a note). Changing or clearing the *"Add a name" attribute* deletes the old checkbox; a line already in a cart still names it, so it keeps the name and loses the charge. Lines ordered before 2026-12-01 with a typed name have no checkbox: exchanging one now ticks it, so the difference includes the extra. A replacement registered before then keeps its saved options until it is edited. |
| P16 | **Closed 2026-12-14, no code: subsidy pays the print-name extra.** The $7.50 is part of the line's price, so a packname's subsidy and store credit settle it like the rest of the line. The manager confirmed it, for a dollar-value subsidy too (`CWPlans/Odoo_Open_Questions_For_Manager.md`, "Answers of 14 December"). |
| P17 | **Staging reports no contract version 2** (checked 2026-12-02, addon `cityweb_estore` 20.0.4.0.1). **Narrowed 2026-12-02** by the setting *Odoo takes delivery addresses* (§8.2): ticked, B, C, D and plain P orders go without the version (dev site: S00145, S00148). What stays open is only that Odoo does not report the version, so the admin has to say when the addon is new enough; once it does, the setting no longer matters. Asked of the Odoo side again 2026-12-01. **2026-12-14:** the Odoo side did not know what the version means; explained again in `CWPlans/Odoo_Open_Questions_For_Manager.md`, "Answers of 14 December (second message)". |
| P18 | **Closed 2026-12-22: the checkout no longer takes kind E orders** (a plain order shipped anywhere but its branch's maintained address), which Odoo will not accept (2026-12-14). In a store linked to Odoo an order without a packname goes only to the customer's own branch, at the address in `Odoo.BranchAddressId`; a customer without such a branch and a visitor are refused in the cart. The rule is CW.Core's (`CWPlans/PackName_Order_Shipments.md` §9.0b, `2026_12_22_DATA_0.11`); this plugin says which stores and which address (`OdooBranchDeliveryProvider`, `IOdooStoreMapService.IsNopStoreMappedAsync`, `2026_12_22_DATA_2.5`). The hold (§8.2) stays as a safety net for orders placed before, orders whose address or branch changed since, and some exchange replacements. Whether Odoo accepts an order from a customer of a **child** branch is still to be asked. |
| P19 | **Exchange fees.** Staging has no exchange-fee product, so a replacement with fees is held (seen on the dev site, orders 5043 and 2015). To confirm with Odoo: the fee line has no `line_id`. For the accountant (with Q5 and P14): the fee goes as `unit_price`, which the contract defines as tax excluded, while nop's fee is what the customer paid, tax included. **2026-12-14, the manager:** the Odoo team creates the exchange-fee products; the eStore syncs them like other products and sends its own price per store, which replaces Odoo's default; the person exchanging pays the fee by card or another online method, and sees it including GST. Open: how fee products from Odoo fit CW.Core's fee rules per store, which set the amounts today. |
| P20 | **Closed 2026-12-03: synced products are shipped** unless Odoo calls them a service (§4.7). What stays open: a plain order of services alone has no shipping address and is held ("no shipping address"). Whether it should go to the customer's branch instead waits for a real service product on the eStore (manager question: is a service ever sold there?). **2026-12-14:** none is planned, so no rule is needed. |
| P21 | **Closed 2026-12-04: the status is shown and nop shipments are recorded** (§9). An Odoo card on the admin and customer order pages, a badge on the admin order lists, the courier tracking table, and one nop shipment per delivery Odoo has done (option A). Status reads no longer stop when a store loses its mapping. What it leaves open is P26 and P27. |
| P22 | **No cancel in Odoo.** The integration user cannot write `sale.order` (manager question Q4, open), so the Orders page lists *To cancel in Odoo* and an admin cancels there by hand (§8.6). **2026-12-14, the manager:** explore Odoo's standard way of cancelling; to ask the Odoo side. **2026-12-14 (Odoo side):** research Odoo 20's standard cancel ourselves; an order already in production may not be cancellable, depending on its state. |
| P23 | **Orders the old send made** (before `2026_12_02_DATA_2.0`) show as *Not sent*: their records went with `Odoo_OrderMapping`, and the import cannot match the plain sales orders the old send made. On a site the old send ran on, never use *Send all listed* without a *Placed from* date. |
| P24 | **Still to check on staging:** that Odoo does not add the print-name `price_extra` on top of a line whose `unit_price` already includes it (§4.6); the names of `destinations`, `address`, `shipping` and `packnames` against the Odoo side's current contract document (asked for). A packname pickup is held (§8.2): does any packname store collect in store (manager question)? **2026-12-14:** the print-name extra is confirmed for a required name (in the price); the manager asked what "collect in store" means, explained in `CWPlans/Odoo_Open_Questions_For_Manager.md`, "Answers of 14 December". **2026-12-14 (second answer):** 99% of stores will not offer pickup, so pickup stays off and the packname pickup hold stays; the Odoo side says leave the $7.50 alone and there is no format document, so the field-name check is against the staging answers only. |
| P25 | **Closed 2026-12-23, no code: the case cannot happen.** The item said an admin's edit of a packname order's shipping total does not reach Odoo. CW.Core refuses that edit: `PackNameOrderAdminGuardFilter` blocks nop's `EditOrderTotals` and `EditShippingMethod` on a packname order, and its order page draws no *Edit order totals* button. On a plain order the edit is allowed, and the send reads the edited value (`Order.OrderShippingExclTax`). |
| P26 | **An on-account order never becomes *Complete*, so its returns stay closed** while nop's *Return requests for completed orders only* is on (it is on the dev site). The recorded shipments make its units returnable for CW.Core, but nop completes an order only when it is also *Paid*, and nothing marks an on-account order paid. Asked as Q19 in `CWPlans/Odoo_Open_Questions_For_Manager.md`: either untick the setting (CW.Core already limits returns to shipped units), or mark the order paid when Odoo's invoice is paid, by hand or by reading Odoo's `payment_state: paid` into nop (new work). Seen on the dev site: NOP-5055, *Delivered*, offered nothing to return until the setting was unticked (§9.10). **Closed 2026-12-14, no code:** the manager chose to untick the setting on the packname stores (a go-live step). |
| P27 | **Can a return transfer appear in `deliveries`?** The status answer carries no transfer type, so nop would record a `done` return (goods coming back) as a shipment. The brief's "one per shipment to the branch" reads as outgoing only; to confirm with the Odoo side, and if returns can appear, to ask for `picking_type_code` so nop records only `outgoing`. Meanwhile the cap (§9.3) keeps the harm small: a return can only add units nop has not shipped yet. Asked as Q20 in `CWPlans/Odoo_Open_Questions_For_Manager.md`. **More pressing since 2026-12-14:** returns are to go into Odoo as Odoo returns (P31), so return transfers will exist; still to ask the Odoo side. **2026-12-14 (Odoo side):** yes, returns will appear among the deliveries; the direction (`picking_type_code`) is needed before returns go into Odoo. |
| P28 | **Closed 2026-12-21: the department sync saves and counts only real changes** (§11.1). Before, every active department was counted *Updated* and saved, with its role, on every run. A missing or misnamed customer role is still repaired, now on its own. |
| P29 | **Closed 2026-12-21: shipped first, delivered later** (§11.2–§11.4; manager's answer to Q18). A done delivery becomes a shipment that is shipped only; the scheduled task marks it delivered the set number of days after Odoo shipped it (3), and the token `%Shipment.TrackingLinks%` puts the con notes in the "Shipped" e-mail. What stays open: Odoo's own delivered date (P33) and, at go-live, the template line (§11.5). |
| P30 | **The order-level PO number** (manager's answer to Q16, 2026-12-14: yes). The 4.6 checkout box for the whole order (switched on and made required per store, pre-filled from the packname's PO number when the order has one packname, optionally typed by the approver), sent to Odoo as the order's PO number. CW.Core work for the box; a field the Odoo side adds to the import. **2026-12-14 (Odoo side):** yes, they add it. **2026-12-22:** the box is built in CW.Core (`CWPlans/Order_Approval_Analysis.md` §14). The number is on the nop order, in the checkout attribute the store chooses; `IOrderPONumberService.GetOrderPONumberAsync(order)` reads it. **Still open:** the send does not carry it, because the Odoo side has not named the field yet |
| P31 | **Returns and exchanges into Odoo** (manager's answer to Q20, 2026-12-14). A return goes into Odoo through Odoo's own return system; an exchange's replacement ships as a normal delivery, to the same delivery location as other orders. New work on both sides: a method in the addon to take a return, and the send of nop's return cases. Ties in with store credit (Q5: if Odoo holds the store-credit liability, the eStore reports credit used) and with P27. **2026-12-14 (Odoo side):** we research how Odoo 20 handles returns and how the eStore enters them. The order: the eStore confirms the return; then the exchange's order is sent, the return recorded in Odoo, and the returned stock put back in stock or in the reject bin location. |
| P32 | **Closed 2026-12-21: self-registration with branch, department and optional subsidy** (manager's answer to Q13, 2026-12-14), built in CW.Core (`CWPlans/MultiStore_Management_Reference.md` §8i): every customer who registers on a store with an active branch is linked to one. Not checked: an order from a customer of a child branch reaching Odoo (the dev store is linked to no Odoo store). The request as it stood: A CW.Core feature, not this plugin's: a registration screen offering the store's branches and departments, and, switched on per store, a choice among eligible subsidies, so every registered customer has a branch and their orders can be sent. The 4.1 code is `NOP41/Nop.Plugin.TIG.Base` (`BusinessLogic/Customers/RegisterLogic.cs` `PrepareRegisterModel`, `Models/Customers/TIGRegisterModel.cs`, `Views/Customer/Register.cshtml`, `Views/_Registration.cshtml`). Store self-registration was deleted from 5.00 in phase 8 Part 1. |
| P33 | **Odoo's own delivered date.** The Odoo side can report a delivered date per delivery (2026-12-14); its name and format are to agree. Proposed: `date_delivered`, in the format of `date_done`. Then a shipment is delivered at that date, and the wait of §11.2 stays only for a delivery with no date. |
| P34 | **Closed 2026-12-24: every variant is read** (§13.1). Before, a product's variants above the first 200 were not created in nop, and nothing said so. The page-by-page read ran against a stand-in; one product sync on the new staging confirms it. |
| P35 | **Closed 2026-12-24: a category, main image or web address that could not be saved is tried again** at the next sync (§13.2). Before, the error was logged but the product still counted as synced. |
| P36 | **Closed 2026-12-28: a variant archived in Odoo can no longer be ordered in nop** (§15). Its combination stays, so past orders and returns read correctly. Before, nop kept selling it, and the sync did not notice the archiving. It ran against a stand-in; on the new staging, archive one variant, sync, check that it is refused, restore it and sync. |
| P37 | **Closed 2026-12-28: the shop shows each colour's own picture** (§14): one gallery picture for each different image, linked to its variants and to the colour. Before, the sync saved the pictures but nop never showed them. It ran against a stand-in; one product sync on the new staging, the query of §14.5 and a look at a product with two colours confirm it. |
| P38 | **Closed 2026-12-29: a product moved to another category in Odoo leaves the old one** (§16). The sync remembers the category it gave each product and takes only that one away. It ran against a stand-in; on the new staging, move one product and rename one category, and sync after each. |
| P39 | **Closed 2026-12-30: unused code removed**, about 1,600 lines. The five product response classes keep only the fields the sync uses (`ProductVariantResponse` had 250 properties and keeps 9; `OdooProductResponse` had 194 and keeps 27), and the requests stop asking for eight fields nobody read. Three log methods nobody called went too. *Run Diagnostics* no longer checks the fields the sync stopped asking for. The syncs do the same as before: checked on the dev site against a stand-in that refuses unknown fields; the next syncs on the new staging confirm it. |
| P40 | **Closed 2026-12-30: an archived department does not switch off an active one of the same name** (§11.7). It ran against a stand-in. Still to look at on the new staging: whether Odoo lets a store have two departments with one name, and which one it takes when an order names it. |
| P41 | **Closed 2027-01-02: a delivery address without a name in Odoo no longer stops the branch sync of its company** (§18). It becomes a branch named after its company and city, and the log asks for the name. It ran against a stand-in. **Still open:** a client site reported the error, and nobody has confirmed yet that a missing name caused it there. Once this is deployed there, run the branch sync: the log says what is wrong, if anything still is. |

## 8. The order send (2026-12-02)

Version `2026_12_02_DATA_2.0`. One call per nop order to the eStore addon's `estore.store/estore_import_order`; Odoo
splits it into one sales order per (branch, destination) and makes the delivery contacts. `estore.store/estore_order_status`
reads it back. The integration user needs no write right on any Odoo model. Tested on the dev site against the staging
instance on 2026-12-02 (sales orders S00139–S00144), with the two fixes of §8.5 the same day. The 3 December brief
(`CWPlans/OdooBriefs/nopcommerce-orders-prompt_3Dec2026.md`) is the current contract: version `2026_12_02_DATA_2.1`
added the *Odoo takes delivery addresses* setting, grouped destinations by address and method with the charge read once,
and stopped holding an address with no country (§8.2); tested on the dev site the same day (S00145–S00148).

`Services/OrderSyncService` builds and sends; `Services/OdooOrderPayload.cs` holds the payload records and
`OdooOrderPayloadRules` (the pure rules: kind, key, unit price, retry and read schedules, progress); `SendOdooOrdersTask`
is the scheduled task; `Domain/OdooOrderSend` the table. CW.Core services read: `IBranchService`, `ICWOrderService`,
`IExchangeService`, `IOrderApprovalService`.

### 8.1 The payload

| Field | From |
|---|---|
| `store_id` | `Odoo_StoreMapping` for `Order.StoreId`. None: held |
| `order_number` | `Order.CustomOrderNumber`. Set the order number mask per site before the first real order (dev site: `NOP-{ID}`), so two sites' numbers cannot collide in one Odoo |
| `note` | one text, lines joined by new lines: "nop order {n}, placed {date} UTC"; "Placed by {name}, {email}"; "Exchange replacement for order {original}"; subsidy for goods and for shipping (in the word the order's store reads, "Subsidy" or "Allowance": CW.Core's `ISubsidyWordingService`) and store credit (the settlement row); each destination's shipping charge; the subtotal and order discounts; "Paid in nop ({method})" or "On account ({method})". Nothing in the note is invoiced |
| `lines[].line_id`, `product_id`, `quantity` | `OrderItem.Id`; the Odoo variant (`ResolveVariantIdAsync`: the combination's link, else the product's single variant; none: held); `OrderItem.Quantity` |
| `lines[].branch_id` | a packname line: its snapshot's branch (`PackNameOrderItem.BranchId`) → `Branch.CardCode`. A plain order: the ordering customer's branch → `CardCode`, not walked up to the head office. No branch, or a card code that is not a number: held |
| `lines[].destination` | the key of the line's destination (§8.2) |
| `lines[].packname`, `department`, `cost_centre`, `po_number` | the `PackNameOrderItem` snapshot taken at placement (§4.3); left out when empty |
| `lines[].print_name` | the line's text for `OdooSettings.PrintNameProductAttributeId`; left out when empty |
| `lines[].unit_price` | `OrderItem.PriceExclTax ÷ Quantity`, to cents. The print-name extra is inside it (§4.6) |

Empty optional fields are left out, never sent as `""` or `false`. An exchange replacement's fees go as one line each on
the exchange-fee product (`OdooSettings.ExchangeFeeProductCode`): quantity 1, the fee as `unit_price`, the first line's
branch and destination, no packname and no `line_id`. With no fee product the order is held (§7 P19).

### 8.2 Destinations and their kind

**One destination per delivery address and shipping method** (the 3 December brief, §1b). A packname order's
destinations are its `OrderShipping` rows grouped by pickup, the order's copy of the address (`ShippingAddressId`) and
the method's name (`OdooOrderPayloadRules.PackNameDestinations`), which is how the checkout rates them
(`OrderTotalCalculationOverrideService.GetShippingTotalsByPackNames`) and the admin order page lists them. Placement
copies each chosen address once per order, so packnames that chose the same address and method share one copy and one
destination. A pickup is one destination, `P` (placement never writes one on a packname row; it would be held anyway).

**The key** is `D{ShippingAddressId}`, or `P` for a pickup. When packnames sent goods to one address by different
methods, each method's destination adds `-1`, `-2`… in the order of its smallest packname id (`D5160-1`, `D5160-2`).
The rows never change after placement, so the key is the same on every resend; the status answer's `destination` is
matched back to it.

**The charge is read once.** The checkout gives each packname row of a destination the destination's whole charge
(`OrderProcessingOverrideService.CalculateShippingTotalsAsync`), so the send takes one row's
(`OdooPackNameDestination.ChargeExclTax`), never the sum. Before `2026_12_02_DATA_2.1` the rows were added up, and two
packnames at one address and method went to Odoo charged twice; no order sent before the fix had such a destination.

| Packname row (`DeliveryAddressSource`, `SourceAddressId`) | Kind | Address sent | `packnames` |
|---|---|---|---|
| `Branch`, and the address is the one the branch sync maintains (`Odoo.BranchAddressId`, §4.2) | A | no | yes, without `ref` |
| `Branch`, another address of the branch | B | yes | yes, without `ref` |
| `PackName` / `PackNameCustomer` | C / D | yes | yes, each with `ref` `PN-{PackNameId}` |
| `None` (a row saved before the columns existed) | — | — | held: where the address came from is not recorded |
| pickup | — | — | held: kind P is for plain orders only |

The rows of one destination must agree on the kind, or the order is held naming the destination. A **plain order** has
one destination: P for a pickup (no address, no shipping); A when its shipping address equals, field by field (case and
spaces ignored; the country must match), the address its customer's branch sync maintains; any other address is E, held
(§7 P18).

**Address** (B–E), exactly as the order's copy holds it: `name` (first and last name), `company`, `street`, `street2`,
`city`, `zip`, `state_code`, `country_code`, `phone`, `email`. **An address with no country is sent** without
`country_code`: the brief says an address that looks wrong never stops an order; Odoo makes the delivery contact with
what it got and flags the order (`"address_to_check": "no country"` in the status; dev site, S00148). Still held: a
destination of kind B, C or D with no address at all (the brief lists it among Odoo's refusals) and kind E.
**Shipping:** `method` the method name, `charge` the destination's charge read once (above; a plain order:
`Order.OrderShippingExclTax`), to cents, sent even at 0; none for P. Staging adds the charge as a line on its own
freight product (`ESTORE-SHIP`); the note repeats it for an Odoo that ignores `destinations`.

**Contract version, or the setting.** An order whose every destination is kind A goes at once. Any other goes when
`OdooOrderPayloadRules.TakesDestinations` says so: *Odoo takes delivery addresses* is ticked (§8.6), or Odoo reports
contract version 2 or later. With the setting ticked Odoo is not asked. Unticked, once per run before the first order
that needs it, the send reads `estore_order_status` for a number Odoo cannot know (`NOP-CONTRACT-CHECK`) and notes
`contract_version` (`false`, or anything not a number, reads as none); without version 2 the order is held, and the
message and the Sync Log name the setting. The setting exists because an addon before 20.0.4.0.0 ignores destinations
and ships everything to the branch with no error, and staging's 20.0.4.0.1 takes them but reports no version (§7 P17).
Ticking it does not release orders already held: they go at their next check (within six hours) or at once with *Send*.
A packname pickup and kind E still wait whatever it says.

### 8.3 What is kept, and the states

`Odoo_OrderSend`, one row per nop order (unique `NopOrderId`): `StateId` (`Held` 10, `Failed` 20, `Refused` 30, `Sent`
40), `Message` (why held, failed or refused; Odoo's message as given), `Attempts`, `LastAttemptOnUtc`,
`NextAttemptOnUtc`, `SentOnUtc`, `StatusJson` (the last status answer as Odoo sent it), `StatusReadOnUtc` and
`NextStatusReadOnUtc`, `ProgressId` (`None` 0, `InProgress` 10, `Shipped` 20, `Invoiced` 30, `Cancelled` 40),
`OdooOrderNames` (the status's `sale_order` references), `DoneOnUtc`; since `2026_12_04_DATA_2.2` also `OdooStoreId`
(the Odoo store that took the order) and `StatusTriedOnUtc` (the last status read tried, answered or not; §9.2). The
update to `2026_12_02_DATA_2.0` dropped `Odoo_OrderMapping`.

- **Sent.** Once `estore_import_order` answers without an error the row is `Sent`, even when the answer cannot be read
  (the JSON is kept and read again in 30 minutes). Resending a number Odoo has makes nothing and answers its status, so
  a send whose answer was lost is simply sent again; an order Odoo took is never sent again from nop.
- **Failed** (tried again at 5, 15 and 60 minutes, then hourly): a network error, a timeout, HTTP 5xx, and the 4xx that
  change nothing in the order (401, 403, 404, 408, 429); also an error while the payload is built.
- **Refused** (never retried until an admin presses *Send again*): any other 4xx, and a status read that answers
  `found: false` (Odoo no longer has the order: deleted on purpose; for a row sent before `OdooStoreId` was kept, also
  the store now linked to another Odoo store, §9.2).
- **Held**: the reasons above (no store mapping, no branch, no variant, kind, contract version, no fee product), held for
  approval, not paid on a method that is not on account, placed moments ago (§8.5). Checked again every 30 minutes on
  its first day, then every 6 hours, except a hold that ends at a known time (§8.5); at once from the Orders page. A
  scheduled run logs a hold's reason only when it changes; a send from the Orders page always logs it.
- **Progress** from the status: a branch order not cancelled and not fully delivered makes it `InProgress`; all
  delivered, `Shipped`; every one named in a posted invoice (a credit note does not count), `Invoiced`; every one
  cancelled, `Cancelled`. Status is read after a send, then every 30 minutes until shipped, every 6 hours while it waits
  for its invoice, daily for 30 days after `DoneOnUtc`, then no more. A row whose Odoo store is not known is read again
  in 6 hours (§9.2). Each read also records the deliveries Odoo has done as nop shipments (§9.3).

### 8.4 When: the scheduled task

**"Odoo: send orders and read their status"**, every 5 minutes, installed and removed with the plugin. An order goes
when all of: *Send orders automatically* is on; it was placed at or after *Send orders placed from* (switching the send
on with no date sets it to the moment of the save, so a site never sends its history); it is not deleted or cancelled;
it is not held for approval (`IOrderApprovalService.IsOrderHeldAsync`); it is paid, or its payment method is listed under
*On-account payment methods* (default `Payments.CheckMoneyOrder`); its placement has finished (§8.5); it has no row, or
a `Held` or `Failed` row that is due (`GetDueOrderIdsAsync`). At most 50 orders and 50 status reads a run: orders never
tried and failed sends that are due first, held ones filling what is left, so orders that stay held never crowd new
ones out. A run starts no new work after 60 seconds (nop's task request gives up after 100). A run with nothing to do
writes nothing to the Sync Log; one with work writes one event, "Order Send (scheduled)". Status reads go on with the
automatic send off. Before the sends, each run marks the due shipments delivered, with no call to Odoo (§11.3).

**One send at a time:** the task runs only while no send is queued or running from the Orders page, and a send cannot
be queued while the task runs (the queue's claim on `OrderSend`, `IOdooSyncQueue.TryClaim`). No CW.Core feature switch
gates the send: a packname order exists only where PackName was on when it was placed, and its snapshot is what was
ordered.

### 8.5 Placement

**Five minutes.** nop writes an order in steps with no transaction: the order row (with an empty number and the payment
status already set), then its lines, packname snapshots and settlement, and last the approval hold on `OrderPlacedEvent`.
An order is therefore sent only once it has its number and is `OdooOrderPayloadRules.PlacementSettle` (5 minutes) old,
in the scheduled query and in the send itself. A younger one is held: "The order was placed moments ago; it can go once
its placement has finished, five minutes after it was placed." The message names no sender, since the task takes it
only under §8.4's conditions. Such a hold is due again when the five minutes end
(`OdooOrderPayloadRules.HeldNextAttemptOnUtc`, `HoldAsync`'s `endsOnUtc`), so the first scheduled run after them sends it;
every other hold keeps the back-off. An old order that never got its number falls back to the back-off. Tested on the
dev site: NOP-5051, sent at once and held, was due at placement + 5 minutes and sent by the next run.

**A delivery address with no e-mail** (CW.Core, `OrderProcessingOverrideService.PreparePackNamesShippingInfoAsync`).
The branch sync copies the Odoo contact's e-mail, and the branch contacts have none, so kind A — the one order Odoo takes
today — went to an address placement refused ("Email is not valid for …"). The order's copy of such an address now takes
the ordering customer's e-mail (the signed-in or impersonated customer); the order is refused only when the customer has
none either. The address itself never changes, and packnames sharing it still share one copy
(`CWPlans/PackName_Order_Shipments.md` §3.7).

### 8.6 Settings and the Orders page

The *Orders to Odoo* card on Configure: *Send orders automatically* (off until saved), *Send orders placed from*,
*On-account payment methods* (comma list of payment method system names), the exchange-fee product code, and **Odoo
takes delivery addresses** (`OdooSettings.OdooTakesDestinations`, off until saved, §8.2), then the courier tracking
addresses (§9.7) and *Mark delivered after (days)* (§11.2). Run Diagnostics reports
whether the exchange-fee product is found and one of three answers on the contract version: Odoo reports version 2;
it does not, but the setting is ticked, so orders to other addresses are sent too; it does not and the setting is
unticked (with what to tick).

*Odoo › Orders* lists nop orders with their state: Not sent, Held, Failed, Refused, Sent (status not read yet), In
progress, Shipped, Invoiced, Cancelled in Odoo, and the sales orders of the last status. Filters: All, Not sent, Needs attention (held, failed or refused), Sent,
**To cancel in Odoo** (sent, then cancelled or deleted in nop, while the last status shows a branch order not
cancelled). *Send*, *Send selected* and *Send all listed* send through the same code at once, whatever the automatic
switch says. A send is queued: the grid shows the new state after a refresh, and the Sync Log has the result.
*Refresh status* reads one order now and redraws the grid.

### 8.7 Traps

| Trap | What happens |
|---|---|
| An order caught part-way | without §8.5's five minutes a scheduled run could send an order before its lines, its approval hold or its number exist, and Odoo would keep it as sent |
| Kind A is the address the sync maintains, not the branch's default | `Branch.DefaultAddressId` is not read; a branch address an admin added is B even when it is the default (§4.5) |
| An address copy shared by packnames | it is one object at placement; setting a field on it (the e-mail, §8.5) changes it for every packname that chose it, which is what keeps them one destination |
| *Send all listed* | sends every order the filters list, history included: give it a *Placed from* date on a site with older orders (§7 P23) |
| A destination's charge is on each of its rows | the checkout rates a destination once and gives every packname row of it the whole charge, so the rows are never added up: two packnames at one address by one method are charged 9.95, not 19.90 (§8.2) |
| One nop order, several sales orders, one note | the note belongs to the nop order, so each sales order Odoo makes from it repeats every destination's charge; the shipping line on each is its own (dev site, NOP-5055 → S00146 and S00147) |
| *Odoo takes delivery addresses* on an older addon | an addon before 20.0.4.0.0 ignores the destinations and ships everything to the branch, with no error: tick the setting only once the addon is new enough (§8.2) |

## 9. The Odoo status on nop's pages, and nop shipments from Odoo's deliveries (2026-12-04)

Version `2026_12_04_DATA_2.2` (P21). What `estore_order_status` answers is shown on the admin and customer order pages
and on the admin order lists. Each delivery Odoo has done becomes a nop shipment, so CW.Core's returns open without an
admin adding the shipment by hand (option A, decided 2026-12-03). Tested on the dev site against the staging instance on
2026-12-04 (§9.10).

**The decisions** (approved 2026-12-04):

| # | Decision |
|---|---|
| D1 | One nop shipment per Odoo delivery in state `done`, shipped at Odoo's `date_done` and delivered later (§11.2; until 2026-12-21, delivered at once). Units a nop shipment already holds (one an admin added) are not recorded twice. A nop shipment is never edited or deleted |
| D2 | Option A is built as decided on 3 December, although manager question Q9 said "show only": it changes nop's shipping status. The manager is told (Q18 in `CWPlans/Odoo_Open_Questions_For_Manager.md`) |
| D3 | nop's own "Shipped" and "Delivered" e-mails go, each when its step happens: "Shipped" when the delivery is recorded, "Delivered" when the shipment is marked delivered (§11.2) |
| D4 | Con notes are shown, with no second tracking line (`tracking` only when a delivery has no con note). A setting holds courier tracking addresses for when Odoo sends no link |
| D5 | A store that loses its mapping no longer stops the status reads: the send row keeps the Odoo store that took the order |

### 9.1 The status answer

Real answers read from staging on 2026-12-04 are kept in `Tests/CW.Tests/Integration.Odoo/Fixtures/OdooStatus/` (README there). The same files are
embedded in the test assembly and read through `OdooStatusFixtures`. What they taught:

| Fact | Consequence |
|---|---|
| A line's `line_id` is nop's `OrderItem.Id`, as a string (`"5100"`) | the key from a delivery's items to the nop order items (`OdooOrderStatusItem.OrderItemId`) |
| Empty values are `false`: `tracking`, `url`, `backorder_of`, `date_done`, `po_number`, a box's `number`, an address's `zip` / `country` | every field reads `false`, `null` or a wrong shape as empty, never as an error |
| A delivery's `state` is `done`, `assigned`, `waiting`, `confirmed`, `draft` or `cancel`; a `waiting` delivery has `items: []` | only `done` is recorded; the customer sees "Shipped on {date}", "Ready to ship" or "Being prepared" |
| A satchel's con note is the delivery's con note (NOP-5054: `TESTBOX148` on `SAT000001`) | the nop shipment takes the con note numbers as its tracking number |
| A backorder is a further `done` delivery with `backorder_of` (WH/OUT/00153 of 00150) | each delivery is its own nop shipment, oldest first |
| One invoice can cover two branch orders (`branch_orders`) | the invoice is shown once, with the orders it covers |
| The invoice's `currency` is `USD` on staging while the nop order is AUD | amounts show with Odoo's own currency code, never converted (asked as Q21 in `CWPlans/Odoo_Open_Questions_For_Manager.md`) |
| `date_done` is UTC, `yyyy-MM-dd HH:mm:ss`; an invoice's `date` is a date alone | parsed invariant; a value that cannot be parsed reads as empty |

`OdooOrderStatusResponse` and the classes beside it read the whole answer. Every field reads **leniently**
(`Models/Responses/OdooStatusJsonConverters.cs`): `OdooTextJsonConverter` (a number as its text; `false`, `null`, `true`,
an object or an array as null), `OdooNumberJsonConverter` (a number or a string holding one) and
`OdooListJsonConverterFactory` (`false` or anything not an array as an empty list; an element that reads as null, or
an object list's element that is not an object, is dropped). One unexpected value no longer leaves the whole answer
unread. `found` stays a strict `bool`. The product and partner reads keep `StringOrFalseJsonConverter`, which names
the field that was wrong.

### 9.2 Reading the status

Three readers, each going through `OrderSyncService.ReadStatusAsync`: the scheduled task (on §8.3's schedule),
*Refresh status* (the Orders page and the admin card) and the admin card when it opens on a stale status (§9.4).

- **Every read stamps `StatusTriedOnUtc` before Odoo is called**, so a read that fails, times out or has no store to
  read through still counts as a try. `StatusReadOnUtc` still means "last answer read".
- **The Odoo store.** `SendOrderAsync` keeps the store Odoo took the order in (`OdooStoreId`). A read uses it, whatever
  `Odoo_StoreMapping` says now; a row sent before the column existed reads through today's mapping, and a found answer
  saves that store on the row. With neither, the row's message says the store is not linked and the read is tried
  again in 6 hours (`OdooOrderPayloadRules.UnmappedStoreRetry`), never stopped. The warning is logged only when the
  message changes to it.
- **`found: false`** still refuses the row (§8.3).
- **Re-armed reads.** The update's migration set `NextStatusReadOnUtc` on every *Sent* row that had none, done orders
  included, since they too have deliveries to record. After one read, an order done more than 30 days ago stops again.
- **A send never records.** `SendOrderAsync` runs in the background queue, with no request for nop's e-mail links and
  consumers. When its answer already holds a `done` delivery, it sets the next read to now and the next scheduled run
  records it (within five minutes).

### 9.3 Recording nop shipments

After a read that found the order, `OdooShipmentService.RecordDeliveriesAsync` records what Odoo has done. It runs under
nop's `ILocker`, key `Odoo.OrderShipments.{orderId}` (10 minutes), whoever reads: a reader that finds the lock taken
records nothing, and the holder records and logs the same deliveries. Without the lock, two readers on a database that
reads committed snapshots (Azure SQL's default) could both see the same units as still unshipped.

**Which deliveries** (`OdooOrderShipmentRules.SelectDeliveries`): state `done`, a reference of at most 64 characters, a
branch order Odoo has not cancelled, not already in `Odoo_OrderShipment` for the order; oldest `date_done` first, then
by reference, so a backorder follows the delivery it completes. Nothing is shipped on an order deleted in nop. On an
order cancelled in nop, each such delivery gets a row with no shipment and the note "The order is cancelled in nop;
Odoo delivered it anyway. Cancel it in Odoo by hand.", warned once (§7 P22).

**What goes in the shipment** (`OdooOrderShipmentRules.PlanShipment`, from the delivery's `items`; boxes are not read):

| Item | Treatment |
|---|---|
| `line_id` not a number, or not an item of this order | left out, with a warning |
| a product nop does not ship (`IsShipEnabled` false) | left out, with a warning |
| a quantity that is not a whole number above 0 | left out, with a warning |
| the same line twice | the quantities added up |
| more than nop can still add (`GetTotalNumberOfItemsCanBeAddedToShipmentAsync`: ordered less every shipment) | cut to what nop can still add, with a note ("Line 5101: 1 of 2 already in nop shipments; 1 recorded", or "Line 5101: all 1 already in nop shipments."). This is D1's "not twice" |

**Each delivery in its own transaction** (`OdooTransaction.Begin`: read committed, flowing across awaits, 60 seconds),
in `RecordDeliveryAsync`:
1. Insert the `Odoo_OrderShipment` row (order, reference, sales order). Its unique index on (`NopOrderId`,
   `DeliveryReference`) is the last guard against recording a delivery twice.
2. Plan the shipment **after** the insert, so it is planned from committed shipments.
3. With nothing left: the row's note ("Nothing left to record." and the reasons), no shipment.
4. Otherwise the shipment, made the way nop's *Add shipment* makes one: tracking number (the con notes, comma
   separated, distinct; else Odoo's `tracking`), weight from nop's item weights (Odoo's kg weight is not copied), the
   admin comment "Recorded from Odoo delivery {reference} ({sale order}).", one item per planned line at the product's
   warehouse, the order note "Shipment# {id} recorded from Odoo delivery {reference}.", nop's shipment events. The
   row's `ShipmentId` is saved as soon as the shipment is inserted.
5. `ShipAsync` (`ReadyForPickupAsync` for a pickup order), notifying the customer, and its date set to `date_done`:
   nop's call stamps now and refuses a date set before it. `DeliverAsync` follows only when §11.2 says so. Then commit.

The caller counts a delivery only after its transaction has committed. A failure rolls back everything of that delivery
(shipment, items, notes, queued e-mails, row), and **that order's later deliveries wait for the next read**: nop
caches the order for the request, and after a rollback the cached instance keeps a status that was never saved. Other
orders go on.

**Logging.** The service logs nothing; it returns an `OdooShipmentRecordResult`, which `ReadStatusAsync` logs after the
transactions are over. A scheduled read logs into the run's event. An admin read has no event, so one, "Order status
(admin)", is made only when there is something to log.

**What follows in nop**, as when an admin adds the shipment and ships it, then marks it delivered later (§11.2):
- the shipping status moves (*Partially shipped*, *Shipped*, *Delivered*) and nop's order status check runs: an
  on-account order (*Pending* payment) moves to *Processing* and stays there (§7 P26); a paid order becomes *Complete*
  when everything is delivered, with "Order completed", reward points and the PDF if those are on;
- e-mails: nop's "Shipped" (or "Ready for pickup") for each shipment, and "Delivered" when it is marked delivered. While units are still to come,
  the order reads *Partially shipped*, and nop's default templates say "partially shipped" / "partially delivered"
  (`%Order.IsCompletelyShipped%` / `%Order.IsCompletelyDelivered%` in the template text);
- `ShipmentTrackingNumberSetEvent` makes PayPal Commerce send the number to PayPal when it tracks shipments.

**Not done here.** An admin's later edit or deletion of a recorded shipment is theirs: the row stays, so the delivery is
never recorded again. A delivery Odoo cancels after `done` is not undone in nop.

### 9.4 The admin order page: the Odoo card

`OdooOrderStatusAdminViewComponent`, in `AdminWidgetZones.OrderDetailsBlock` (the last zone of CW.Core's copy of nop's
order page, beside CW.Core's packname card). Nothing for a vendor, a user without nop's *Orders › View*, or an order
with no send row that is cancelled or deleted. Drawn from the kept `StatusJson`; the page never waits for Odoo.

- **Header:** where the order stands (§8.6's words), the message of a held, failed or refused order, when the status
  was last read. *Refresh status* (a sent order) and *Send to Odoo* / *Send again* (one that can go) show only with
  *Send orders to Odoo*.
- **Per branch order:** sales order, branch, destination key and kind, Odoo's order state, delivery status, "Address to
  check: {reason}" in red, and the lines (product, packname, PO number, ordered, shipped, to come).
- **Per delivery:** reference, state, "backorder of", scheduled and done dates, address, carrier, con notes as links
  (§9.7) or `tracking`, the boxes with their satchels and items, and **the nop shipment it became**: a link to nop's
  shipment page with *Orders › Shipments view*, else "Shipment #{id}"; "Shipment #{id} (deleted in nop)"; the note of a
  row with no shipment; or "Not recorded yet: it is recorded at the next status read."
- **Invoices:** number, type, state, payment state, amount with Odoo's currency, date, the orders it covers.

**Read on open.** When the status is stale (`OdooOrderPayloadRules.IsStatusStale`: *Sent*, not *Invoiced* or
*Cancelled*, last **tried** more than 15 minutes ago or never), the config div says `data-read-on-open="true"` and the
script posts `OdooAdmin/OrderStatusCard` once the page is ready. The action (*Orders › View*, nothing for a vendor) reads
only when the server also finds the status stale, the connection is configured and the order exists and is not
cancelled, under the lock `Odoo.OrderStatus.{orderId}` (2 minutes): requests that arrive together make one call, and
a crafted request cannot make nop call Odoo more than once per order per 15 minutes. It returns the inner card, which
replaces `#odoo-order-status-body`; anything that is not the card (the login page after an expired sign-in) counts as a
failed load. *Refresh status* forces a read through `RefreshOrderStatus`, then reloads the card the same way.

Files: `Views/Order/OdooOrderStatus.AdminFrame.cshtml` (the stable outer div with the config div), `_OdooOrderStatus.Admin.cshtml`
(the card), `Content/Admin/Odoo/odoo-order-status.js` (one IIFE, handlers delegated from the outer div with
`.off('.odooStatus')` first) and `odoo-order-status.css`.

### 9.5 The customer's order page: the Odoo card

`OdooOrderStatusViewComponent`, in `PublicWidgetZones.OrderDetailsPageBeforeproducts` (in CW.Core's fork of the page,
after the shipments and notes, before the products), titled "Delivery progress". Nothing in print mode, for an order
Odoo has not taken, for a status not read or not found, for an answer with no branch orders (even with invoices), or
when every branch order is cancelled and no invoice is posted. The customer card leaves out what Odoo cancelled (branch
orders and deliveries). The page never calls Odoo. The status is as fresh as the last read, whether that was the
scheduled read (every 30 minutes until shipped) or one made from the admin order page.

- **Per branch order:** "Order {sale order}", "Not shipped yet", "Partly shipped" or "Shipped", and the lines.
- **Per delivery:** "Shipped on {date}", "Ready to ship" or "Being prepared", the address, the carrier, the con notes as
  links, the boxes with their satchels' packnames and items.
- **Invoices** (Odoo sends posted ones only): number, "Invoice" or "Credit note", amount with currency, "Not paid",
  "Partly paid", "Paid", "In payment" or "Reversed", date.

No send state, message, Odoo order state, kind or "address to check": those are for the warehouse and the admins.
Texts are `Integration.Odoo.Order.*` resources; the card's styles are `Content/Odoo/odoo-order-status.css`.

### 9.6 The admin order lists: the Odoo badge

`OdooOrderListBadgesViewComponent`, in `AdminWidgetZones.OrderListButtons` (*Sales › Orders*) and
`CustomerDetailsButtons` (a customer's *Orders* tab), built as CW.Core's E / R badges are, since nop's grids offer no
column seam. After each draw of `#orders-grid` / `#order-grid`, `Content/Admin/Odoo/odoo-order-badges.js` posts the
page's order ids to `OdooAdmin/OrderBadges`, which reads at most 500 (*Orders › View*, an empty list to a vendor), and appends
"Odoo: {status}" to the order status cell, removing only its own `.odoo-order-badge`. Text and title are set as text,
never HTML: a title can hold Odoo's message.

| Status (`OdooOrderSyncSummary`) | Badge | Title (`OdooOrderBadge.For`) |
|---|---|---|
| Not sent | none: a site with history would badge every old order | — |
| Held / Failed, Refused | yellow / red | the message |
| Sent, In progress | blue | the sales orders |
| Shipped, Invoiced | green | the sales orders |
| Cancelled in Odoo | grey | the sales orders |
| To cancel in Odoo | red | "Cancelled in nop: cancel it in Odoo by hand." |

"In progress" is new in `OdooOrderSyncSummary`: a sent order whose progress is `InProgress`. "Sent" stays for one
whose status was never read. The Orders page uses the same words.

### 9.7 Courier tracking addresses

`OdooSettings.CourierTrackingUrls`, a text area on the *Orders to Odoo* card: one courier per line,
`Courier name | https://…{0}…`. The save refuses, naming the line, any line without a name, a `|`, an http(s) address or
`{0}` (`OdooTrackingLinks.ValidateTable`). `OdooTrackingLinks.For` picks a link:
1. Odoo's `url` (or a box's `con_note_url`) when it starts with `https://` or `http://`;
2. else the address of the courier named as the delivery's carrier (case, and spaces at either end, ignored), `{0}` replaced by the
   escaped number with `string.Replace`, never `string.Format`, so a stray `{` cannot throw while a page draws;
3. else none, and the number shows as text.

`OdooTrackingLinks.ForDelivery` gives a delivery's numbers with their links: its con notes, each once, else Odoo's
`tracking`. The order cards and the e-mail token (§11.4) both read it, so they cannot disagree.

Links open in a new tab (`rel="noopener noreferrer"`). Every Odoo text goes through Razor's encoding. Empty on the dev
site.

### 9.8 Plugin update

`2026_12_04_DATA_2.2`: the resources (the cards, the setting); `OrderStatusMigration` (adds `OdooStoreId` and
`StatusTriedOnUtc`, creates `Odoo_OrderShipment` and, checked on its own, its unique index
`IX_Odoo_OrderShipment_NopOrderId_DeliveryReference`, re-arms the stopped reads; its `Down` drops them); the plugin
added to nop's active widgets (install and update; removed on uninstall), without which nop draws none of the cards;
`CourierTrackingUrls` saved empty when it has no row.

`Odoo_OrderShipment`: `NopOrderId`, `DeliveryReference` (64), `SaleOrder` (64), `ShipmentId` (null when nothing was
shipped), `Note` (400), `CreatedOnUtc`; since `2026_12_14_DATA_2.4` also `DeliverFailedOnUtc` (§11.3). One row per Odoo
delivery seen done.

### 9.9 Traps

| Trap | What happens |
|---|---|
| Recorded shipments do not open returns of an on-account order | nop's *Return requests for completed orders only* waits for *Complete*, which needs *Paid* (§7 P26) |
| Option A changes nop's shipping status | an order Odoo delivered reads *Delivered* in nop, with nop's e-mails. That is the decision (D2), against manager question Q9's "show only" |
| A delivery reference over 64 characters | skipped without a warning (the column's length). Odoo's references look like `WH/OUT/00148` |
| A recorded shipment an admin deletes | is never recorded again; the card says "(deleted in nop)" |
| The shipment's weight | nop's item weights, often 0.00 for synced products; Odoo's kg weight is not copied |
| The invoice's currency | Odoo's code (USD on staging), never nop's (AUD) |
| Times on the cards | the user's time zone; `date_done` is UTC |
| A changed `.js` | empty `Presentation/Nop.Web/wwwroot/bundles` (`CLAUDE.md` §9.11) |

### 9.10 The dev-site run of 2026-12-04

Against the staging instance, status reads only. The scheduled task was off until T7, and every sent row was marked as
just tried, so nothing read before a step asked for it. The rows of NOP-5046 and 5049–5057 had been sent to Odoo store
2 from nop store 1, which the store sync had since unlinked; the run set their `OdooStoreId`. Results (tracker: the
"P21 dev-site run" artifact):

- T1: the update ran, the table and its unique index exist, the cards show (widget active).
- T2–T6: a hand shipment of item 5101 on NOP-5055 (#3014); *Refresh* on 5054 recorded WH/OUT/00148 as #3015
  (`TESTBOX148`, shipped and delivered at Odoo's time, both e-mails, CW.Core's destination *Delivered*); on 5055
  WH/OUT/00150 → #3016 and the backorder 00153 → #3017, and 00149 a row with no shipment (#3014 covered it); a second
  *Refresh* changed nothing.
- T7: the scheduled run read the 8 due rows; no other order had a done delivery; each row's next read followed its
  progress.
- T8: the courier table made links; a `javascript:` line was refused.
- T9–T10: the customer cards of 5055 and 5054; the badges on both lists, CW.Core's E / R badges untouched.
- T11: a row with no Odoo store logged one warning and was read again in 6 hours; the next run logged nothing.
- T12: the card read once on open and not on the next open.
- T13: with *Return requests for completed orders only* on, NOP-5055 offered no return; off, all three jackets (the
  setting is back on).
- T14 (a role with *Orders › View* only) is Eduardo's.
- Not run by hand: two readers recording one delivery at the same moment, a failure mid-transaction, and a pickup
  order (none sent so far). The unit tests cover them (§6).

## 10. The API key protected, and the branch sync counting only real changes (2026-12-11)

Version `2026_12_09_DATA_2.3` (P1, P12, P13). The design and its review are in
`CWPlans/Deprecated/Odoo_ApiKey_And_Branch_Sync_Spec.md`.

### 10.1 The API key

The key is stored protected with ASP.NET Core Data Protection, the way `ExternalAuth.SSO` stores its secrets
(`SsoSecretsService`). nop's `IEncryptionService` was not used because its key is itself a setting in the same table, so
a copy of the database would carry both. The Data Protection key ring is kept outside the database, in
`App_Data/DataProtectionKeys` (gitignored).

- **The setting.** `OdooSettings.ApiKeyProtected` (row `odoosettings.apikeyprotected`, store 0) holds `dp1:` followed
  by the protected text. The old `ApiKey` property (row `odoosettings.apikey`) is gone. Nothing reads the value except
  `IOdooApiKeyProtector`.
- **`IOdooApiKeyProtector` / `OdooApiKeyProtector`** (scoped), purpose `Nop.Plugin.Integration.Odoo.ApiKey.v1`:
  - `Protect` turns an empty key into an empty value.
  - `TryUnprotect` never throws. It answers false, with an empty key, for a value without the prefix, a value from
    another key ring, or a damaged value.
  - `CanRead` answers whether a key is saved and readable. Everything that decides whether to call Odoo asks it.
  - `UnreadableMessage` is the one text every refusal shows: "The saved Odoo API key cannot be read on this
    server (it was saved on another server or in another site folder, or this server's data protection keys changed).
    Enter it again on the Odoo settings page." Changing the purpose would make every stored key unreadable.
- **Calls.** `OdooApiService` reads the key once per scope through `ResolveApiKey`. That method throws
  `OdooApiException(UnreadableMessage)` when the key cannot be read; a background sync already queued is the only real
  way to reach it. The key is never logged. `TestConnectionAsync()` tests the saved connection; the unused
  `databaseName` / `apiKey` parameters of `CallAsync` and `CountProductsAsync`, and
  `OdooConnectionResult.DatabaseName`, were removed.
- **The admin pages** (`OdooAdminController`):
  - `GetConnectionProblem` answers "Please fill in…" when nothing is saved, and the unreadable message when a key is
    saved but cannot be read. Every sync button, *Send*, *Refresh status*, *Test Connection* and *Run Diagnostics*
    asks it, so nothing is queued that would fail order by order.
  - On Configure, a key that cannot be read shows a red line under the key box (`Integration.Odoo.Fields.ApiKey.Unreadable`).
    A failed save keeps it.
  - Saving a typed key protects it, and also deletes any `odoosettings.apikey` row still there.
- **The scheduled task** (`OrderSyncService.RunScheduledAsync`) handles an unreadable key this way:
  - When nothing is due, it writes nothing, as before.
  - When something is due, it logs one error ("N order(s) not sent and M status read(s) not made: …") and touches no
    send row. Without this, every due order would be marked *Failed* with growing delays, and every status read
    pushed back.
  - The order cards (`GetStatusCardAsync`, `ReadOnOpen`) read nothing when the key cannot be read; they show what is
    kept.
- **The update** (`Services/OdooPlainApiKey.ProtectAsync`, first thing in `UpdateAsync`, on every version):
  - It protects the plain store-0 value when `ApiKeyProtected` is empty or cannot be read here, then deletes every
    `odoosettings.apikey` row, whatever its store.
  - It never throws, not even when its warning cannot be written. nop runs plugin updates in `AppStartedEvent` and
    rethrows there, so a throw would stop the site from starting.
  - If protecting fails, it logs a warning and leaves the plain row. Saving the key on Configure then deletes that row.
  - Uninstall deletes the old rows too (`DeleteRowsAsync`), since `DeleteSettingAsync<OdooSettings>()` matches only
    current property names.

### 10.2 The branch sync saves only what changed

Two pure helpers in `BranchSyncService` bring a record into line with the Odoo contact. Each returns the changed
fields in order, and assigns nothing when nothing differs:
- `ApplyPartnerToBranch`: name, active and parent.
- `ApplyPartnerToAddress`: company, street, street 2, city, postcode, country, state, phone and email.

Text is compared ordinally, with null equal to empty, so Odoo's `false` never counts as a change against a `NULL`
column. A new address is built by the same helper.

`UpdateBranchAsync` saves the branch only when a field changed, and logs "Updated branch 'X' (ID n) from Odoo
partner p: name, parent." `SyncAddressAsync` does the same for the address: "Updated address of branch 'X' (ID n):
phone." When neither changed, the log has one line, "Branch 'X' (ID n) is unchanged (Odoo partner p).", and the branch
counts *Skipped*.

The `Odoo.BranchAddressId` marker is still written only when it moves, and on its own it is not a change. So a sync
that changes nothing writes nothing, and `UpdatedOnUtc` stays put. The deactivation of an eStore delivery address
(§4.2) is unchanged.

### 10.3 The address the sync keeps belongs to Odoo (P13)

The sync writes company, street, street 2, city, postcode, country, state, phone and email from the Odoo contact, so
an edit to those fields in nop lasts only until the next branch sync. **A synced branch's address is changed in
Odoo.** First and last name are the exception: the sync never writes them, so an admin may type them in nop and they
stay.

*CW Admin › Branches › Edit address* requires first name, last name and email. nop's address settings also require
postcode and phone by default. So the form refuses to save until those fields are filled. The answer is to complete
the contact in Odoo. Filling names or placeholder values from the sync was rejected: Odoo has one name for a contact,
and made-up e-mails or phone numbers would reach orders that copy the branch address.

### 10.4 The dev-site run of 2026-12-11

Against the staging instance; staging calls were reads only. Every step run passed (tracker: the "Odoo API key and
branch sync test run" artifact).
- **T0–T1:** the update replaced the 44-character plain row with one `odoosettings.apikeyprotected` row (`dp1:`,
  180 characters), and logged no warning.
- **T2:** no warning on Configure; *Test Connection* connected; Diagnostics passed.
- **T3–T4:** the first branch sync created one branch (below) and found the other ten unchanged. The second reported
  0 created, 0 updated and 11 skipped, and no `UpdatedOnUtc` moved.
- **T5:** a name and a phone changed by SQL came back from Odoo, with one *Updated* and a log line naming each field.
- **T6:** *Refresh status* on NOP-5055 read the status.
- **T7:** with the key spoiled by one character, Configure showed the red line, and every button was refused with the
  message. *Run now* logged one error ("0 order(s) not sent and 1 status read(s) not made"), and all 14
  `Odoo_OrderSend` rows stayed byte-for-byte the same.
- **T8:** the key restored, the held read of 5055 was made by the next run.
- T9 (typing the key on Configure) is Eduardo's.

**Found:**
- Staging gained a contact after the 1 December sync: partner 129 "Southside", under Acme Sports Club. The sync made
  it branch 27 (`ODOO_129`) beside branch 19 "Southside" (partner 24). This is staging data, to ask the client about.
- The store sync updated all three stores. Those were real changes: the last store sync was on 27 November, and
  Odoo's stores had been written since (D5's revision and `write_date` test).

**Not run on the dev site:** a key ring that cannot be written, which would leave the plain row and log a warning.
`OdooApiKeyUpdateTests` pins that the update then throws nothing, saves nothing and deletes nothing.

## 11. The department sync counting only real changes, and shipments delivered later (2026-12-21)

Version `2026_12_14_DATA_2.4` (P28, P29). The design and its two reviews are in
`CWPlans/Deprecated/Odoo_Department_Sync_And_Delivered_Spec.md`.

### 11.1 The department sync saves only what changed

`ApplyOdooToDepartment` brings a department into line with Odoo and returns what changed: `name` (compared ordinally,
so a change of case counts) and `active`. The role is then checked: *recreated* when `CustomerRoleId` points at none,
*renamed* when its name is not CW.Core's `DepartmentCustomerRoleName`.

- Nothing in the list: no write, "Department 'X' (ID n, store s) is unchanged.", counted *Skipped*.
- Otherwise the role is saved when it is missing or misnamed, and the department when its name or active flag changed
  or its role was recreated (the new `CustomerRoleId` must be stored). The log names each change: "Updated department
  'X' (ID n, store s) from Odoo department d: name, customer role renamed."

**The role check mirrors CW.Core's `SaveDepartmentCustomerRole`.** If that method ever checks more, this check must
follow, or the sync skips a repair without a word.

### 11.2 Shipped first, delivered later

Odoo reports when a delivery leaves the warehouse, not when it arrives. *Mark delivered after (days)*
(`OdooSettings.MarkDeliveredAfterDays`, default 3, 0 to 60) says how long after Odoo's done date a shipment is taken as
delivered. Every reader takes the days from `OdooOrderShipmentRules.DeliveredAfterDays`, which clamps a value typed
into *All settings*.

| Case | When delivered | Delivered date |
|---|---|---|
| A shipped order | by the scheduled task, once the days have passed (§11.3) | when the task marks it |
| A status read late: Odoo did the delivery longer ago than the days | in the same read, with the note of §11.3 | when it is read |
| 0 days | in the same read | Odoo's done date |
| A pickup order | in the same read, whatever the setting: Odoo marks a counter pickup done when the goods are handed over | Odoo's done date |

**What this means for the order.** A paid order stays *Processing* until its last shipment is delivered, and only then
becomes *Complete*. Until then it counts among CW.Dashboard's *Open orders*, and nop's "Order completed" e-mail and
reward points wait with it. A packname order's shipping rows turn *Delivered* through CW.Core's handler of the
delivered event, once nothing for that address is outstanding: packnames that share an address turn together.

### 11.3 The delivered step

`SendOdooOrdersTask` calls `IOrderSyncService.MarkShipmentsDeliveredAsync` first, then the sends and reads. The step
never calls Odoo, so it runs with no URL or an unreadable key. It never throws: an error is logged and the send goes on.

`OdooShipmentService.MarkDueShipmentsDeliveredAsync` takes at most 50 shipments, oldest first, for at most 20 seconds:
recorded from Odoo (a shipment added by hand is never touched), shipped at least the set days ago, not delivered, on an
order that is not deleted, cancelled or a pickup. With 0 days every waiting shipment is due, so lowering the setting
leaves none behind.

Each is delivered under the order's recording lock (§9.3) and in its own transaction: nop's `DeliverAsync`, notifying
the customer, and the order note "Shipment# {id} marked delivered: Odoo shipped it on {date} UTC; after the {n}-day wait
it is taken as delivered. Odoo has not reported the delivery." A failure rolls back, stamps the row's
`DeliverFailedOnUtc` and leaves the order's other shipments for a later run. A stamped shipment is tried again after 6
hours, so one that keeps failing cannot fill every batch; a success clears the stamp.

After a rollback the order's entry in nop's per-request cache is removed (`ForgetCachedOrder`). It may hold values that
were never saved, and a later save in the same run would write them.

The Sync Log gets an event, "Shipments delivered (scheduled)", only when something happened.

### 11.4 The token `%Shipment.TrackingLinks%`

`OdooShipmentTokenConsumer` adds it to every shipment e-mail: the con notes as links (§9.7), or as text when they have
none. A shipment that is not Odoo's gives its tracking number as text. Numbers and links are HTML-encoded, and the token
is empty when there is no number. nop lists it among the template's allowed tokens and on its *Test template* page.

The code that ships or delivers a shipment hands its links to the token through `OdooShipmentTokenScope`, an async-local
value. The token then reads no table inside the open transaction, where a read could wait on another order's rows. In
any other e-mail, such as one an admin sends again, it reads the kept status.

### 11.5 Update and go-live

The update adds the resources, `Odoo_OrderShipment.DeliverFailedOnUtc` and the index `IX_Odoo_OrderShipment_ShipmentId`
(`DeliveredStepMigration`), and saves the setting as 3 when it has no row. Shipments recorded before it are already
delivered and stay so.

**Go-live step.** No code changes nop's message templates, so an admin's own text is never overwritten. On each site,
add this line to the **body** of *ShipmentSent.CustomerNotification*:

```
Con note: %Shipment.TrackingLinks%
```

Never put it in the subject: the token is HTML. The dev site has it.

### 11.6 The dev-site run of 2026-12-21

Against the staging instance; staging calls were reads only. All 14 steps passed (tracker: the "Department sync and
delivered-later test run" artifact).
- **T0–T2:** two department syncs skipped all 6 departments; a name and two role names changed by SQL came back, with 2
  updated and 4 skipped.
- **T3–T4:** 61 and -1 refused; the token offered in the template and on its test page.
- **T5–T7:** NOP-5054 at 30 days: shipped only, one "Shipped" e-mail with the con note as a link. At 3 days the task
  delivered it, with the note and the "Delivered" e-mail; the next run did nothing.
- **T8:** NOP-5055: a waiting shipment delivered when the days became 0; a delivery recorded under 0 shipped and
  delivered at once.
- **T9:** a hand shipment with a tracking number, shipped 4 days before, was not touched.
- **T10–T11:** the cards show the con notes as before; the packname rows read *Delivered*.
- **T12:** two shipments stamped as just failed both waited; the one stamped 7 hours back was delivered.
- **T13:** a delivery read late was shipped and delivered in the same read.

**Not shown:** an order turning *Complete* (the test orders are unpaid), a pickup order (none sent so far), a real
failure in the step, and a recreated role. The unit tests cover the last three.

### 11.7 Two departments with the same name (2026-12-30)

nop finds a department by its store and name, so an archived Odoo department and an active one with the same name are one department in nop. The active one decides, whatever order Odoo
lists them in: the archived one is counted *Skipped*, and the log names the active one. Before, the archived one switched the nop department off when Odoo listed it last, and the packnames of the
department lost its products. An archived department without an active one of the same name is still switched off.

- The new department takes over the packnames and products of the old one. If it is meant for other people, it needs another name in Odoo.
- Two *active* departments whose names differ only in upper and lower case still rename the nop department at every run. Rename one in Odoo.

The dev-site run passed T0–T5 against the stand-in (tracker: the "Odoo same-name departments test run" artifact): both orders with nothing saved, a department switched off in nop that came back once,
both archived, and one made active again.

## 12. GST on synced products (2026-12-23)

Version `2026_12_23_DATA_2.6`. Spec, with every change: `CWPlans/Deprecated/Odoo_PriceTaxBasis_Spec.md`.

Before this, the sync copied Odoo's price as it was and gave the product no tax category. Odoo's $91.52 before tax was
shown and charged as $91.52, and Odoo added its tax on top.

### 12.1 What the sync does

1. It reads each product's sales tax (`product.template.taxes_id` → `account.tax`: `amount`, `amount_type`,
   `price_include`).
2. It adds the tax to every price, or takes it out, when Odoo and nop's *Prices include tax* differ. Every price is the
   product's price and old price, each variant's price, each option's extra and the print-name extra.
3. It gives the product the category of *Tax category of taxed products* (*Odoo › Settings*). A product with no sales tax
   in Odoo, or a 0% one, is marked tax exempt instead.

**No matching tax, no sync.** nop takes the tax out of a price with its own rate, so it must charge the same rate as Odoo.
When it does not, the product stays as it is in nop, a new one is not created, and the log has one line that says why. It
is tried again at every sync.

| The product is not synced when | |
|---|---|
| No category is chosen | "no nop tax category is chosen for taxed products" |
| The rates differ | "is 15%, but nop charges 0% for the tax category 'GST'" |
| Its Odoo tax is not one percentage | two sales taxes, a fixed amount or a group of taxes |
| It is a combo | Odoo keeps the tax on its parts |

Two cases stop the whole run before anything is written: Odoo's taxes cannot be read, and the linked stores differ in
*Prices include tax* (a nop product has one price for every store).

### 12.2 Rules behind it

- **Which nop rate:** the active tax provider's rate for the category, once per linked store, at the store's default tax
  address.
- **Four decimals, not cents.** The jacket is 105.248 in the database, and nop shows and charges $105.25. Rounding here
  would round the price and an extra separately, and Odoo could get a cent more or less.
- **The marker carries the tax,** so a new rate, or a switch in Odoo or nop, converts the product at the next sync.
- **A tax category changed by hand in nop is put back,** as *Published* and *Shipping enabled* are.
- **An option's extra follows Odoo** on every full sync; before, it was written only when the option was created.
- **A sync that stops halfway is done again.** The marker is `unfinished` from the start of an update until everything
  succeeded: each variant, and since 2026-12-24 the category, the main image and the web address too (§13.2).
- **A variant that Odoo no longer sends loses its own price.** Nothing would convert it. nop then charges the product's
  price plus its options' extras. Since 2026-12-28 it can no longer be ordered (§15).
- **Products without tax are named in one line of the log.** A tax the API user may not read looks the same as none.
- **The order send did not change.** It sends `PriceExclTax`, which nop can now work out.

The code: `OdooProductTaxService` reads the taxes and nop's rates once per run, `OdooProductTaxRules` decides a product's
tax or the reason not to sync it, and `OdooProductTax` converts a price.

### 12.3 To do on each site before the first sync

After the update **no taxed product syncs** until this is done.

1. *Configuration › Tax categories*: add "GST".
2. *Configuration › Tax providers*: give it Odoo's rate (10%), as a **fixed rate**. Rates by country are checked at one
   address only, the default tax address, while the checkout uses the customer's own. If a site needs them, set *Tax based
   on* to the default address, and give that address its country.
3. *Tax settings*: *Tax display type* on "Including tax" (a new nop site has "Excluding tax"), and *Prices include tax* the
   same in every linked store. If shipping carries GST, choose the category as its tax category too. nop refuses to save
   this page for all stores until the default tax address has a postcode.
4. *Odoo › Settings*: choose "GST" as *Tax category of taxed products*. *Run Diagnostics*: `account.tax` must be allowed.
5. Run the product sync and read its log, the line of products without tax included.

### 12.4 Limits

- **An exact exchange of something sold before this change** keeps its old price, which had no GST in it, and nop now takes
  GST out of it. It concerns test orders only.
- **Several units** can differ by a cent: nop works from the shown price, Odoo from the price before tax.
- **Not part of it:** the tax of shipping, payment fees and exchange fees (P19), tier prices and other prices typed in nop.
- **A packname order with a discount** can show too little GST: `CWPlans/Subsidy_PackName_Open_Items.md` 4.27.

### 12.5 Traps

- **Outside a web request, a generic attribute that was deleted cannot be saved again in the same scope.** nop keeps an
  entity's attributes as first read. The event that clears that copy looks for it in the root container, not in the sync's
  scope. So a save after a delete updates a row that is gone, with no error. A new row is not seen either: saving a new key
  twice makes two rows. Overwrite a value, never delete it and save it again; save a new key once.
- **Outside a web request, nop builds a plugin once** and keeps its settings until the site restarts. The tax check
  therefore builds the tax provider in its own scope, not through nop's plugin manager.

### 12.6 The dev-site run of 2026-12-23

The staging had expired, so a small stand-in on the dev computer answered for Odoo: the eight products as last read, with a
15% tax not included in the price. All 12 steps passed (tracker: the "Odoo GST test run" artifact).

- **T0–T3:** the setting, the diagnostics, and eight clear errors without a category and with the wrong rate; no price
  changed.
- **T4–T6:** eight products and 47 variants went up by exactly 15% (jacket $105.25); a repeat skipped all eight; a tax
  category changed by hand came back. T5 failed at first (the marker was lost, §12.5) and passed after the fix.
- **T7–T9:** stores that differ stopped the run; prices followed *Prices include tax* both ways while the shop showed
  $105.25; a change of the provider's rates was seen without a restart.
- **T10–T11:** a plain order of one jacket (6084: $105.25, of which $13.73 GST) and a packname order of two (6085: the subsidy
  paid $210.50) sent 91.52 per unit.

**Not shown:** anything on Odoo's side (P14).

## 13. Nothing left out of a synced product (2026-12-24)

Version still `2026_12_23_DATA_2.6`: nothing to install. Spec, with every change:
`CWPlans/Deprecated/Odoo_Complete_Products_Spec.md`.

### 13.1 Every variant is read

`OdooApiService.GetProductVariantsAsync` reads 100 variants at a time, in the order of their ids, each time those with an id
above the last one read. Reading by position ("the next 100 after 100") could miss one: when a variant is archived in Odoo
between two reads, the others move up a place.

A read that fails half way gives nothing, so no variant is touched and the product is tried again at the next sync. A variant's
`image_1920` is no longer asked for. The sync never used it, and it made Odoo send every picture twice.

### 13.2 What did not work is tried again

The marker is saved only when all of this succeeded: the web address, the main image, the attributes and variants, the print
name, the category, the stores, the departments and, since 2026-12-28, the variants' pictures. One that fails stops none of
the others, except that the variants' pictures wait for the main image (§14.3).

| Case | The product |
|---|---|
| The main image, the category or a web address could not be saved | Logged "tried again at the next sync", and it is |
| nop cannot read the image (an SVG) | One warning. It counts as synced: trying again would not change it |
| It has no image or no category in Odoo | Counts as synced. A category the sync gave it before goes (§16.1) |
| A variant's own picture could not be saved | Logged "tried again at the next sync", and it is (§14.3) |

`EnsureUrlAsync` gives a web address to a product or category that has none, and never touches one that is there.

### 13.3 The category is the one with the same name

nop's search answers every category whose name *contains* the text, and the sync took the first: Odoo's "Phones" went into
nop's "Cell phones". Now it takes the category with the same name (capital letters ignored), and creates it when there is none.
So a synced category **keeps its Odoo name in nop**: rename it, and the next full sync of one of its products creates the old
name again, and that product leaves the renamed one (§16). When Odoo renames a category, rename it in nop too, before the next sync (§16.2).

### 13.4 Products synced before this change

They are repaired at their next full sync, not by the update. A site last synced before version 2.6 does that by itself, at the
first run. On a site already on 2.6, save the product in Odoo once. A product in a wrong category gets the right one and keeps
the other, unless the sync has recorded that it gave it (§16.3).

### 13.5 The dev-site run of 2026-12-24

Against the stand-in for Odoo of §12.6, which now also answers page by page, with two more products. All eight steps passed at
the first try (tracker: the "Odoo complete products test run" artifact).

- **T0–T2:** the eight products skipped; a product with 230 variants arrived whole in three requests, each variant with its own
  Odoo link and price; its last one (colour 23, 6XL) shows $67.85 in the shop.
- **T3:** an SVG gave one warning and no picture, and the next sync skipped the product.
- **T4–T5:** a database trigger made nop refuse the category, then the picture. Each was logged, added by the next sync, and
  the product skipped by the one after.
- **T6–T7:** "Phones" became a category of its own, with its web address; *Run Diagnostics* passes.

**Not shown:** the paged read against a real Odoo.

## 14. The variants' own pictures (2026-12-28)

Version still `2026_12_23_DATA_2.6`: nothing to install. Spec, with every change:
`CWPlans/Deprecated/Odoo_Variant_Pictures_Spec.md`. The code is the image region of `ProductSyncService`
(`SyncVariantPicturesAsync`, `SyncOptionPicturesAsync`).

nop shows a variant's picture only when it is also in the product's gallery. The sync saved one picture per variant and put
none there, so the shop never showed them (P37).

### 14.1 The rules

1. Variants with the same image in Odoo share **one** picture, added at the end of the gallery. The main picture stays first. It
   is named after the product and the options its variants share: "Acme Club Polo, White".
2. **A variant that looks like the product in Odoo is linked to the main picture.** Without the link, going from White to Navy
   would leave the white picture on screen. A variant with no image of its own counts as looking like the product.
3. When every variant looks like the product (one colour), nothing is linked: nop shows the first picture.
4. **A variant that has a picture in nop keeps it.** One exception, a colour photographed later: when all it shows is the main
   picture and Odoo now has its own image, it gets that one. So an admin's choice of only the main picture for such a colour is
   undone: the sync cannot tell the two apart.
5. A new size takes the picture most variants with the same image have in nop, or the main picture when it looks like the product.
6. **The colour gets the picture too** (the attribute value's picture), so the product page changes before a size is chosen,
   and CW's returns pages, which look only there, show the right one. The sync takes the option that decides the picture:
   each of its values has one image, and the images differ. A colour that has a picture keeps it.

### 14.2 How the sync knows the main picture

It remembers which nop picture shows each main image the product has had in Odoo, in the attribute that already held the
fingerprint, `Odoo.MainImageFingerprint`:

`<last seen fingerprint>|<fingerprint>:<picture id>|…` (0 = no picture)

A value with only the fingerprint comes from an earlier version: the product's first picture is taken to be that image. When an
admin put another picture first in nop, the variants that need the main picture get that one. When the admin only deleted it, the
first picture may be another colour's, so the variants get Odoo's main image again.

### 14.3 When a picture cannot be saved

One warning, "tried again at the next sync", and the product is. The new picture goes into the gallery after its variants are
linked, so a failed try does not show there. It leaves one unused picture row and its links in the database, which no page
shows. An image nop cannot read is a warning only. When the **main** image could not be saved, the variants' pictures wait
for the next sync; otherwise a colour's picture would become the product's first.

### 14.4 Limits

- **A product synced before this change** gets its pictures at its next full sync: save it in Odoo once.
- **A variant's image that changes later in Odoo is not taken over**, and the log does not say so. To take the new one,
  delete the colour's old picture from the gallery in nop and save the product in Odoo.
- A variant's picture an admin deletes comes back while Odoo has it. Remove it in Odoo, or give the variant another one.
- To give the main colour a better photo in nop, delete the old main picture, or tick the new one on its variants. Putting
  the new one first is not enough.
- When a main picture is deleted in nop, the next one becomes the product's first. The sync adds Odoo's main image back at the
  end: the admin sets the display order.
- A change of a variant's image alone may not reach nop until the product itself is saved in Odoo (O4).
- **The bulk-order grid does not change.** It shows a colour's swatch before a picture, and Odoo gives every colour one.
- The pictures saved before this change stay in the database, unused, with their links.

### 14.5 Traps

- nop caches each combination's and value's picture list. Change links on nop's pages, never by SQL: the sync would
  read the old list.
- `IProductAttributeService` inserts and updates a value's picture but has no delete, so the sync updates the row in place.
- Saving a product in nop's admin renames its pictures after the product alone; the colour in the file name is lost.
- In a background run, a generic attribute row inserted earlier in the same run is not seen by the next save (§12.5). The
  picture memory shares the fingerprint's row for that reason. A product must never have two rows:

```sql
SELECT EntityId, COUNT(*) FROM GenericAttribute
WHERE KeyGroup = 'Product' AND [Key] = 'Odoo.MainImageFingerprint'
GROUP BY EntityId HAVING COUNT(*) > 1
```

### 14.6 The dev-site run of 2026-12-28

Against the stand-in for Odoo of §12.6, with the pictures the real staging had sent. All ten steps passed (tracker: the "Odoo
variant pictures test run" artifact).

- **T0–T1:** three new pictures for the eight products, one each for the three with two colours; 22 variants and six colours
  linked, the five products of one colour untouched; the next sync skipped all.
- **T2:** Summit Staff Polo turns navy when Navy is chosen, before the size, and back to white.
- **T3:** a product with 230 variants and three photographed colours got three pictures; an 11th size took its colour's.
- **T4:** three cart lines, and order 5045 in the admin, each show their own colour.
- **T5:** a database trigger refused one link: two warnings and no change in the gallery; without it, one new picture.
- **T6–T7:** the pictures an admin gave one variant, and then all of them, were kept.
- **T8:** with the main picture deleted in nop, Navy got Odoo's main image again, not the black one.
- **T9:** the customer's return 4006 shows the navy polo.
- No product had two rows of the attribute.

**Not shown:** the same against a real Odoo.

## 15. A variant archived in Odoo is no longer sold (2026-12-28)

CW.Core `2026_12_28_DATA_0.12`, which installs one message; this plugin's version is still `2026_12_23_DATA_2.6`. Spec, with every
change: `CWPlans/Deprecated/Odoo_Archived_Variants_Spec.md`.

nop sells any choice of a product's options, also one that has no combination, unless it tracks stock per combination. So an
archived size stayed on sale. The order was then held because Odoo had no such variant or, when the product had one variant left,
went out as that one. Archiving does not change the product's own date in Odoo either, so the sync skipped it (P36).

### 15.1 The rule

After each full sync of a product, the plugin gives CW.Core the list of combinations that Odoo sells
(`RetireMissingVariantsAsync` → `IOrderableCombinationService.SetOrderableCombinationsAsync`). CW.Core keeps it on the product, in
the generic attribute `CW.OrderableCombinations`, and its cart refuses every other complete choice: "This item is not available in
the options you chose. Please choose others."

- **Where:** wherever a product enters a cart: the product page, the bulk-ordering grid (a dash), the subsidy catalogue, a
  re-order, an exchange, and a product an administrator adds to an order. It is checked again when the order is placed. The wishlist
  accepts it.
- **Nothing is deleted.** The combination stays without its own price, so past orders and returns read as before.
- **A product without a list is sold as nop sells it:** every product that is not from Odoo, and every Odoo product without options.
- The message comes only when the choice is complete. The print name and its checkbox do not count.
- **A choice that never existed in Odoo is refused too**, such as a colour made only in some sizes, and so is a choice with a list,
  radio or colour option that an administrator added in nop.
- An approved replacement already in the cart stays valid, because the customer cannot remove that line. An exchange that is
  approved after its variant was archived is refused, and the return page shows why.
- The rule has no switch.

### 15.2 How the sync notices

The marker (D5) carries the number of the product's variants and a short hash of their ids: `…|10 variants 0FCFCBAE3FAF`. Odoo sends
the ids of the variants that are not archived with every product, so this costs no extra call. A variant that is archived, restored
or added syncs its product at the next run. **The first sync after this version syncs every product once**, and writes the lists.

### 15.3 When a variant's options change in Odoo

nop finds the variant of a cart line, an order or a return by its options, so **the sync never changes the options of a combination
nop already has**. A variant with new options gets a new combination, and the earlier one stays with its Odoo link, so an order that
was not sent yet still finds its variant.

| In Odoo | In nop |
|---|---|
| A size is deleted and created again | The new variant takes over the old combination, which has the same options |
| A "Fit" is added | The page asks for Fit, and the new combinations have it |
| Size "S" is renamed "Small" | "Small" is sold. "S" stays on the page and is refused, until somebody deletes it there |
| "Fit" is removed | The page still asks for it, and the shirt is sold with the Fit it had |

**An option that nop has and Odoo does not** can leave variants that no choice reaches. The sync then logs a warning that names the
option and asks to delete it in nop, with the combinations that use it. It does not delete options itself: an administrator may
have added them. Until it is solved the product syncs in full, with the warning, at every run.

### 15.4 Limits

- nop's product page still lists the archived size, and refuses it on *Add to cart*.
- The packname checkout page opens with such a line in the cart. It shows the message, and refuses the order at *Confirm*.
- A sale stops at the next product sync, not at the moment of archiving. An order placed in between is held.
- An exact exchange of an item whose size was renamed in Odoo is refused. The customer chooses "same style" and the new name.
- Two variants that differ only by an option hidden in Odoo look the same in nop, which sells the first. When that one is archived
  the other takes its place, and an order for the first that is not sent yet goes out as the other.
- *Generate all combinations* in nop's admin replaces an Odoo product's combinations, and none can be ordered until its next full
  sync.
- If this plugin is uninstalled, the lists stay.

### 15.5 The dev-site run of 2026-12-28

Against the stand-in for Odoo of §12.6 (tracker: the "Odoo archived variants test run" artifact). Ten of the eleven steps pass, one in
part.

- **T0:** the first sync updated ten products and wrote nine lists, 278 combinations; the second skipped all ten.
- **T1–T3:** a size archived without touching the product's date was noticed. nop's checkout and the packname checkout refused the
  line already in the cart, and the product page refused a new one.
- **T4, in part:** the bulk-ordering grid shows a dash, and no column for a size archived in every colour. The subsidy catalogue was
  not tested, because no subsidy has a synced product.
- **T5:** order 5057 reads as before, a re-order does not add the item, the approval of its exchange is refused with the reason on
  the page (return 4014), and a new exchange is refused.
- **T6–T8:** restored, created again, and an option added and then removed.
- **T9:** an administrator could not add the archived choice to an order.

**Not shown:** the same against a real Odoo.

## 16. A product follows its category in Odoo (2026-12-29)

Version still `2026_12_23_DATA_2.6`: nothing to install. Spec, with every change:
`CWPlans/Deprecated/Odoo_Product_Category_Move_Spec.md`.

Before this, a product moved to another category in Odoo joined the new nop category and stayed in the old one too (P38). nop does
not say who put a product in a category, so the sync could not tell which one to take away.

### 16.1 The rule

The sync remembers the nop category it gave each product, in the generic attribute `Odoo.Category`: `{nop category id}|{name in Odoo}`.
When Odoo names another, the product joins that one and leaves the remembered one. **Every other category it is in stays.**

| In Odoo | In nop, at the next sync |
|---|---|
| The product moves to another category | It joins the new one and leaves the old one |
| Its category, or one above it, is renamed | The same, for all its products (§16.2) |
| Its category is taken away or deleted | It leaves the one the sync gave it, and may end in none. Customers still find it by searching |
| It moves to a category an admin had already added | That one counts as Odoo's from then on, and goes if Odoo moves the product again |

- The new category is added first and the record is saved last. A step that fails is logged and done again at the next sync; until then
  the product can be in both.
- An unchanged product runs the step only when the recorded name is not Odoo's. It counts as *Updated* if a category was added
  or taken away, else as *Skipped*.
- Of two nop categories with the same name, the product keeps the one it was given.

### 16.2 When Odoo renames a category

Odoo does not mark the products of a renamed category as changed, so the name is compared for unchanged products too. Odoo sends the whole
path ("Outdoor / Jackets"), so a renamed parent renames every category below it.

The sync creates a category for the new name. It is published, visible in every store and to every customer role, with no parent, picture,
text or discount. **To keep the nop category, rename it in nop to Odoo's new full name before the next sync:** nothing moves then.

### 16.3 Products synced before this version

The first sync writes their record, without a full sync, for every product that has a category in Odoo. A product that was moved before that
keeps its old category, and so does one with no category in Odoo at that moment. An admin takes it off by hand. This lists the
synced products in more than one category:

```sql
SELECT p.Id, p.Name, STRING_AGG(c.Name, ' + ') AS Categories
FROM Product p
JOIN Product_Category_Mapping m ON m.ProductId = p.Id
JOIN Category c ON c.Id = m.CategoryId
WHERE p.Deleted = 0 AND c.Deleted = 0 AND p.ManufacturerPartNumber LIKE 'ODOO[_]%'
GROUP BY p.Id, p.Name
HAVING COUNT(*) > 1;
```

If an admin had taken the Odoo category off by hand, the first sync puts it back once.

### 16.4 Limits

- The old category stays in nop, even when it is empty. An admin unpublishes it.
- A product that is not synced because of its tax (§12) does not move until its tax is right.
- *Is featured product* and *Display order*, set on the product in the old category, go with it.
- nop uses a product's first category for the path above it, and the dashboard for *Spend by category*, past orders included. The sync gives
  its category display order 0 and nop's admin pages give 1 or more, so Odoo's is first, unless an admin set another to 0.
- Odoo sends category names in the language of the integration user. Change that language, and every product whose category is translated moves.

### 16.5 The dev-site run of 2026-12-29

Against the stand-in for Odoo of §12.6. All nine steps passed (tracker: the "Odoo category moves test run" artifact).

- **T0:** the first sync wrote the records of the two test products; the second skipped all ten.
- **T1–T2:** a product moved, and then moved again with a category added by hand, which stayed.
- **T3–T4:** a category renamed, and one taken away, without touching the product's date: both noticed at the next sync, and settled.
- **T5–T6:** a hand-added category that Odoo then named, and a category renamed in nop first, which was kept.
- **T7:** a database trigger refused the removal: logged, the product in both, and finished by the next sync.
- **T8:** the eight real products, which have no category in the stand-in, stayed in "Customised Products".

**Not shown:** the same against a real Odoo.

## 17. A product with departments is never open to everyone by mistake (2026-12-30)

Until this version two cases opened a restricted product to every customer of its stores, without a word in the log, and marked it as synced:

- **Its departments were all archived in Odoo.** Odoo leaves archived records out of a list of ids, so the product arrived like one without departments.
- **CW.Core refused its departments.** `SaveAclDepartmentAsync` leaves out an inactive department (unless the product already had it) and a department of a store
  the product is not on, and takes the restriction off when nothing is left.

### 17.1 The rule

- `FetchProductsAsync` asks again, with `active_test: false`, for the products that came without departments. This is one more request for each page. A product that also has an
  active department is left as read: Odoo keeps an archived one on it unseen, and its customers must not get their access back. The product read itself does not use
  `active_test: false`, because it would bring back the archived variants (§15).
- After `SaveAclDepartmentAsync`, the sync reads the access records back. A department counts as given only when its customer role has a record.
- A product that got no department is hidden: `SubjectToAcl` without a record. One that got some is restricted to those. In both cases a warning names the refused
  departments, and the product is tried again at every sync.
- A product with departments in Odoo that is open to everyone in nop is never skipped as unchanged.

### 17.2 Limits

- **A product cannot be opened to everyone while an archived department is still on it.** Odoo does not show it, and clearing the field does not remove it. Make the
  department active in Odoo, take it off the product, and archive it again.
- A product with a refused department is synced in full at every run, with its warning, until Odoo or nop is put right.
- A product whose tax cannot be worked out (§12), or whose sync fails at an earlier step, does not reach the departments. If it was open, it stays open until then.
- CW.Core takes the restriction off for a moment before the sync puts it back.
- An admin who saves a hidden product in nop opens it until the next sync.
- nop filters its lists only when at least one product of the site has an access record. Without one, hidden products still show in lists, but cannot be opened or bought.
- With nop's *Ignore ACL rules* on (*Catalog settings*), nothing is hidden from anybody.
- If the second request fails, the product run stops, as when the product read fails.

### 17.3 The dev-site run of 2026-12-30

Against the stand-in for Odoo of §12.6, which now leaves archived departments out as Odoo does. All ten steps passed on the access data (tracker: the "Odoo refused departments test run"
artifact).

- **T0:** no product changed its access.
- **T1–T2:** a department of another store: hidden, with the warning, and tried again.
- **T3–T4:** an archived department: hidden; made active again: given at the next sync, although the product had not changed.
- **T5–T6:** the department archived after it was given: kept; an active one added: only the active one stays.
- **T7:** one department given and one refused: "1 of 2".
- **T8:** the department taken off on nop's product page: the next sync restricted the product again.
- **T9:** no departments left: open to everyone.

**The visitor:** the dev site has *Ignore ACL rules* on, so this was checked apart, with the setting off for a few minutes and the hidden state (`SubjectToAcl` without a record, as T1 leaves it) set by hand on the test product. The hidden product answered 404 and was not in the search; an open product still showed.

**Not shown:** an archived department on a real Odoo.

## 18. Contacts without a name (2027-01-02)

Odoo requires a name only for a contact of type "contact" (`res.partner`, constraint `_check_name`, the same in 19 and 20). A delivery address can be saved without one,
and Odoo then sends `false`. Until this version the plugin could not read that, and as it read all the addresses of a company in one go, one of them lost them all:
"Failed to fetch delivery addresses for partner …", with *Full message* empty.

### 18.1 The rule

- **The name of a branch** (`BranchSyncService.NameUnnamedContactAsync`). A contact without a name takes, in this order: the name its branch already has in nop; its
  company's name and its city ("Acme - Brisbane"); the company and the street; the company and the Odoo id. A company without a name takes its store's name instead of
  a company's. The company field of the branch's address gets the same name.
- **The warning** asks for the name at every sync, while the contact is active. It does not turn the sync red. When the name is typed in Odoo, the next sync renames the branch.
- **One by one.** `GetPartnersByIdsAsync` and `GetDeliveryAddressesAsync` return an `OdooRecordPage`. A contact that cannot be read is an error with its id and its field, and
  counts as skipped. When it is a company, its delivery addresses are not synced in that run.
- **The reason of an error.** Where the branch sync catches an exception, the message adds what caused it, and *Full message* has the details (`LogErrorAsync`).
- The eStore's own delivery addresses (§4.2), and an archived address that was never synced, still make no branch and give no warning.

### 18.2 Limits

- Two addresses without a name in the same city get the same branch name. Each is its own branch.
- A renamed branch leaves its first name on its packname list (in stores that name lists after the branch) and in the company field of the customers' own copies of its address.
- The store, department and product syncs were not checked for a name that is `false`.

### 18.3 The dev-site run of 2027-01-02

Against the stand-in for Odoo of §12.6, with one test company and its delivery addresses. T0–T6 passed (tracker: the "Odoo unnamed contacts test run" artifact): an address without
a name, the same sync again, the name typed and then emptied in Odoo, a postcode that cannot be read, a dropped connection, the branch pages, and the contacts archived.

With the Visual Studio debugger attached, the site pauses on "user-unhandled" `JsonException` at a value that cannot be read. The plugin handles it: the JSON library stands between the two, so the debugger does not see
the `catch`. Continue, and the sync finishes.

**Not shown:** a real Odoo.
