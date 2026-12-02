# Integration.Odoo — plugin reference

What the plugin is and how it works, for a developer meeting it cold. The 5.00 port is recorded in
`CWPlans/Odoo_Port_Spec.md`; the 4.9 design with its per-phase test plans is in the 4.90 source's
`CWPlans/Odoo_Store_Department_Product_Sync_Spec.md` (`CLAUDE.md` §3.1).

## 1. What it does

A one-way sync from Odoo 19 to nopCommerce over Odoo's JSON-2 API (`POST {url}/json/2/{model}/{method}`,
`Authorization: bearer {api key}`, `X-Odoo-Database`). Nothing is written back to Odoo.

| Sync | Odoo source | nop / CW.Core target |
|---|---|---|
| Stores | `x_store` | nop `Store`, linked through `Odoo_StoreMapping` |
| Departments | `x_department` (its `x_studio_store`) | CW.Core `Department` and its `DEP_{storeId}_{name}` customer role |
| Products | `product.template` / `product.product`, attributes, images | nop `Product`, attributes, combinations, pictures, categories, store mappings, department ACL, the print-name text box (§4.1) and the "add a name" checkbox that prices an optional print name (§4.6) |
| Branches | `x_store.x_studio_companies` (`res.partner`, type company) and their delivery addresses | CW.Core `Branch`: the company a top-level Head Office, each delivery address a branch under it, except the eStore's own delivery addresses (§4.2) |

**Run order: Stores → Departments → Products → Branches.** Each sync resolves its parents from the ones before it;
a record whose parent is not mapped yet is logged and skipped. The Sync Log page shows the buttons in that order.

## 2. Rules carried from the 4.9 design

| # | Rule |
|---|---|
| D3 | A store with no URL in Odoo is still created, with empty Url / Hosts. |
| D4 | Only active stores and departments are created. nop stores are never deleted. |
| D5 | Incremental: a store or product is skipped only when **both** `x_studio_sync_revision` and `write_date` are unchanged. Stores keep them on the mapping row, products in the `Odoo.ProductSyncMarker` generic attribute (`revision|write_date`). Departments upsert every run. |
| D6 / O8 | Identity. Stores: `Odoo_StoreMapping` (one-to-one, unique on both columns). Departments: CW.Core's natural key (store, name). Products: `ManufacturerPartNumber = ODOO_{template id}` first, then SKU, never a product linked to another template. Combinations: `ODOO_{product.product id}`, then the 4.9 composite link, then the variant code. Branches: `CardCode` = Odoo partner id. |
| D8 | A department **is** a role: created through CW.Core (`IMultiStoreService`, `ICustomerOverrideService.SaveDepartmentCustomerRole`), never reimplemented here. |
| D10 | Products with no store or department still sync. |
| D11 | Archived in Odoo → reflected in nop: department deactivated, product unpublished (never deleted, so a reactivation finds it again) with its marker cleared, delivery address → branch deactivated, store → logged only. Archived records are never created. |
| D12 | Store updates never destroy nop configuration: an empty Odoo URL never blanks Url / Hosts, an Odoo host is added to the host list, `DisplayOrder` and `SslEnabled` are set on create only, and a new store never sorts ahead of the existing ones. |
| D13 | Head Office = top-level branch; the parent is re-applied on every update, since Odoo owns the hierarchy. A new branch then goes through CW.Core's `ProvisionNewBranchAsync`, as one created in the admin does: its default packname list, when the store uses branches as packname lists and has the PackName feature on (added in 5.00; 4.9 skipped it). |
| D14 | Images: Odoo sets a product's first image; after that nop owns the pictures. A later change to Odoo's main image is logged once (SHA-256 fingerprint in `Odoo.MainImageFingerprint`), never applied. |
| O3 | Product visibility fails **closed**: a new product is created restricted, and unresolved stores / departments restrict it to what did resolve; the marker is saved only when both resolved, so the product is retried. |

## 3. Structure

| Part | Where |
|---|---|
| Admin pages | `Controllers/OdooAdminController` — Configure (settings, the *Products from Odoo* card, Test Connection, Run Diagnostics) and Sync Log (sync buttons, events grid with a child grid of traces, trace view). All actions `[CheckPermission(MANAGE_PLUGINS)]`. Views in `Views/OdooAdmin/`, script `Content/Admin/Odoo/odoo-admin.js` (server values through `.odoo-configure-config` / `.odoo-synclog-config`). |
| Background syncs | `IOdooSyncQueue` / `OdooSyncQueue` over a bounded channel; `OdooSyncBackgroundService` runs one request at a time, each in its own DI scope. A sync type is claimed when queued and released in a `finally` when done, so the same sync cannot be queued twice. |
| Odoo API | `IOdooApiService` / `OdooApiService` (named `HttpClient`, 30 s timeout). Responses in `Models/Responses/`; Odoo's `false` for an empty field and its `[id, name]` many-to-ones are read by the converters in `StringOrFalseJsonConverter.cs` and `OdooMany2OneConverter.cs`. A record that cannot be read is reported in the page's errors, not thrown. |
| Syncs | `StoreSyncService`, `DepartmentSyncService`, `ProductSyncService`, `BranchSyncService`; each counts every record once (`SyncTally`). |
| Sync log | `Odoo_LogEvent` (one row per sync run with its totals) and `Odoo_Log` (its traces); `IOdooLogService`. |
| Settings | `OdooSettings`, global (store 0): URL, database, username, API key, last sync, the delivery and exchange fee product codes of the order send, `PrintNameProductAttributeId` (§4.1) and `PrintNameChoiceProductAttributeId` (§4.6), both on the *Products from Odoo* card on Configure. |
| Locale | `Infrastructure/OdooLocaleResources.cs`, keys `Integration.Odoo.*` (`OdooLocaleResources.Prefix`), installed on install and on a DATA version update. Until 2026-11-17 the prefix was `Plugins.Integration.Odoo.*`; the update deletes what is left under it (`PreviousPrefix`). |

**CW.Core coupling** (`CLAUDE.md` §10.2 Pattern C): the `.csproj` references the built
`Presentation/Nop.Web/Plugins/CW.Core/Nop.Plugin.CW.Core.dll` with `Private=false` / `ExcludeAssets=runtime`, and
`NopCommerce.sln` builds CW.Core first. Without `Private=false` a second CW.Core DLL would land in this plugin's folder.
`plugin.json` declares `"DependsOnSystemNames": [ "CW.Core" ]`, so nop refuses to install the plugin before CW.Core:
installed without it, the plugin's types cannot load and **the site does not start**.
The services used: `IBranchService`, `IMultiStoreService`, `ICustomerOverrideService`, `IAclOverrideService`.

**Feature switches.** The plugin reads no CW.Core feature switch. Departments, branches and department ACL are written
whatever `MultiStoreSettings` says, as in 4.9: the sync fills the data, the switches decide what the store uses.

## 4. Print name, eStore delivery addresses and the PO number (2026-11-30)

Version `2026_12_01_DATA_1.8`. Tested on the dev site against the staging instance on 2026-11-30. The price of an
optional print name came the next day (§4.6, version `2026_12_01_DATA_1.9`).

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
- **When it runs.** On create and update, after attributes and variants: a failure keeps the product's marker unsaved,
  like a failed attribute step, so the next run retries it. On the unchanged (skipped) path it runs every time, because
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
- The chosen address is updated from the contact on every run (company name, street, city, postcode, country, state,
  phone, email). The marker is written only when its value changes, so a run that finds the same address writes no
  generic attribute row.
- Nothing reads the marker yet. The order send will: a destination whose `OrderShipping.SourceAddressId` is the marked
  address is the Odoo contact itself (kind A); any other address of the branch is an extra branch address (kind B)
  (§7 P6).

### 4.3 The order send's PO number

The send reads each line's PO number from CW.Core's snapshot `PackNameOrderItem.POEntry`, taken at placement, instead
of the packname's current `POEntry`. Changing a packname's PO number no longer changes what a placed order sends.
`OrderSyncService` no longer depends on `IPackNameService`. Lines placed before the snapshot existed send no PO number.
When every line of an Odoo order has the same PO it goes into the sales order's `client_order_ref`; otherwise each
line's text carries its own (`PO: …`).

### 4.4 Run Diagnostics

The *product.template (eStore fields)* line also checks `estore_print_name`; a new line checks that the API user may read
`res.company`.

### 4.5 Traps

| Trap | What happens |
|---|---|
| Odoo refuses a request naming a field it does not have | the whole `search_read` fails. So a field not every Odoo has is read only after `fields_get` finds it (`HasFieldAsync`): `estore_address_type`, `cp_print_name_attribute_id`. `estore_print_name` is read without a check (decided): an Odoo without that addon field fails **every** product fetch |
| nop's specification-attribute name search is a *contains* match | `GetSpecificationAttributesByNameAsync("Print Name")` also returns "Print Name Position". The print-name step deletes rows, so it keeps only the attribute whose name equals Odoo's exactly |
| The print-name setting and the CW store setting are separate | the sync uses the plugin's; CW.Core's prefill uses the store's. Point both at the same attribute |
| `Branch.DefaultAddressId` and `Odoo.BranchAddressId` are separate | the default is CW.Core's, set by an admin, and the packname checkout offers it first; the marker is the sync's, which never sets the default. They can name different addresses. The send spec must say which wins when they differ |
| The "add a name" checkbox only charges with CW.Core installed | nop puts a checkbox in the variant: a ticked line would match no combination, and a combination with its own price takes no option's price. CW.Core's two catalogue rules (§4.6) fix both. The checkbox needs no setting there, but without them the $7.50 is never charged and the line loses its variant |
| Odoo keeps a removed attribute value, deactivated, with its old price | only an active value (`ptav_active`) prices the checkbox; without the field the lowest id could be an old one |
| A changed *"Add a name" attribute* leaves no setting naming the old checkbox | the sync finds it through the print-name text box's condition (`ConditionAttributeXml`) and removes it; a checkbox found any other way would be left charging |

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
- **Tax.** On staging the company prices before tax (`res.company.account_price_include = tax_excluded`) and the
  jacket's 15% tax has `price_include = false`. The sync copies `list_price` into nop unchanged, so `price_extra` goes
  into the checkbox unchanged as well: both are on the same basis. The production basis is open (§7 P14).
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
- **The order send** (to be written) sends the line's price, the extra included, in `unit_price`, and no separate
  charge (Q17). Its spec checks on staging that Odoo does not add `price_extra` on top when a line has a print name.
- *Generate all combinations* in nop's admin makes no combination for the checkbox: CW.Core's parser leaves out only
  checkboxes, so a new dropdown or colour still matches nothing, as the duplicate check of *Generate all combinations*
  and *Add combination* needs.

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
  whose fields the plugin reads: **Website / eCommerce** (`is_published`, `description_ecommerce`,
  `website_description`, `compare_list_price` on templates) and **Inventory** (`qty_available` on variants, which sets
  each combination's stock quantity).
- **Client contract.** The Studio models are the client's, not Odoo's: on the test instance `x_studio_companies` is a
  one2many (via `res.partner.x_studio_estore`). Every requested field is read except the core `product_variant_ids`;
  the unused `x_studio_external_id` and `x_studio_contract_version` requests were removed on 2026-10-28.

## 6. Tests

`Tests/CW.Tests/Integration.Odoo/`: the sync queue (claim, refusal, release, release on a failed write), `SyncTally`,
and the Odoo JSON converters. The syncs themselves need a live Odoo and are tested by hand (4.9 spec §5.6, §6.5, §7.5,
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

## 7. Open items

| # | Item |
|---|---|
| O1 / O2 | Meaning of `x_studio_external_id`, and first-run matching to stores that already exist in nop (by host, then name). |
| O4 | `write_date` is the template's: an edit that touches only a variant or an attribute value's `price_extra` is skipped until the template is next written. Except the print-name value's `price_extra`, which is read on every run (§4.6). |
| O6 | **Closed (CW.Core design).** CW.Core 5.00 defines an inactive department as "no new assignments": access it already gives stays. So an archived Odoo department keeps the product ACL it had, and `SaveAclDepartmentAsync` adds no new inactive department. |
| O10 | `SaveAclDepartmentAsync` also drops a department whose store the product is not mapped to, and the sync still marks the product synced without logging it (as in 4.9). |
| P1 | `OdooSettings.ApiKey` is stored in plain text in `Setting`. |
| P2 | **Closed 2026-11-02.** The plugin list showed CW.Core's logo for Odoo. The cause was stale files in `Plugins/Integration.Odoo/` (CW.Core's `Areas/`, `Content/`, DLLs and `logo.png`, left by an earlier build); the current build writes only the plugin's own files plus `refs/Nop.Plugin.CW.Core.dll`, which Razor runtime compilation needs. The plugin now ships its own `logo.png` (CW style, "ODOO"), copied by a `.csproj` entry. A checkout whose output still holds the old files needs that folder emptied and rebuilt. |
| P3 | **Run 2026-10-28** against the client's Odoo test instance (Odoo 20.0+e; address in `CLAUDE.local.md`): all four syncs, a no-change second run and a change run pass (`CWPlans/Odoo_Port_Spec.md` §5.1). |
| P4 | **Closed 2026-10-28.** The Store and Department fetches requested `x_studio_external_id`, which nothing read; an Odoo without it refused the whole request. Removed from both requests and response classes. A field the plugin requests must exist in every Odoo it syncs from: Odoo fails the whole `search_read` on one unknown field. |
| P5 | An Odoo image nop cannot decode (an SVG, such as Odoo's default *Expenses* icon) is logged as a warning and the product syncs without a picture. |
| P6 | **Order send, still to be written** (once Odoo's updated contract arrives): read the order status back from Odoo; one Odoo destination per delivery address; the delivery kind (A–D) worked out at send from the destination's `OrderShipping.DeliveryAddressSource` and `SourceAddressId` (CW.Core, `CWPlans/PackName_Order_Shipments.md` §3.7) and the address the branch sync maintains. Since 2026-11-30 the branch sync records that address in `Odoo.BranchAddressId` (§4.2), so the send can tell the Odoo contact's own address (kind A) from an extra branch address (kind B). The send still has to read it, and to decide what wins when `Branch.DefaultAddressId` names another address (§4.5). |
| P7 | **Closed 2026-12-01: the price extra of an optional print name** (manager question Q17). The "add a name" checkbox, priced from Odoo's `price_extra`, and CW.Core's two catalogue rules (§4.6). Option B (charge whenever a name is typed, no checkbox) was set aside: the eStore pre-fills the name box with the packname's print name, so every optional print name would be charged unless the customer cleared it. |
| P8 | **A required print name in CW.Core's exchanges and bulk ordering.** Exchanges **closed 2026-11-30**: a same-style or different-style replacement takes the returned line's print name, so a product with a required print name can be a replacement (CW.Core; `CWPlans/Exchanges_Returns_CreditNotes_Reference.md` §7.2). The bulk-order grid sends no print name, so nop refuses such a product there; accepted, since Odoo refuses the line without a name too. |
| P9 | **Odoo's `estore_address_type` has no `customer` value yet** (staging has `branch_extra` and `packname`). The filter treats any value as "not a branch", so a new value needs no change here. |
| P10 | **Addon version.** Staging runs `cityweb_estore` 20.0.4.0.0, while Odoo's list names 20.0.3.0.0 for PP18c: which version carries PP18c is asked. |
| P11 | **Closed 2026-11-30: dead code removed** (`CWPlans/Deprecated/Exchange_PrintName_And_Odoo_Prep_Spec.md` part 3). `ProductSyncService.GetMimeTypeFromFilePath`, the unused `visibility` local and the `INopFileProvider` dependency; the test variable `productId` in `SyncOdooProductsAsync` and, with it, `FetchProductsAsync`'s `odooProductId` parameter; `FetchProductsAsync`'s commented-out code and its second `endpoint` assignment; `OdooPartnerResponse.CompanyType`, `Type`, `ParentId`, `ChildIds`, `Ref`, `IsCompany`, `Properties` and the class `OdooPartnerProperty`; the broken doc comments in `OdooApiService` and `IOdooApiService`. In CW.Core, the unused `customer` and `storeId` parameters of `IShoppingCartOverrideService.IsAddressValidForCheckoutAsync` and of `PackNameCheckoutModelFactory.ResolvePackNameAddressIdAsync`. |
| P12 | **Every branch sync counts every branch Updated** (seen 2026-11-30: all 10 staging branches "Updated" on a run that changed nothing). An existing branch always goes through `UpdateBranchAsync`, which saves the branch and its address and logs "Updated" whether or not anything differs. |
| P13 | **A branch address the sync created cannot be saved in *CW Admin › Branches › Edit address*** until first name, last name, email, postcode and phone are filled in (seen 2026-11-30). nop's address settings make them required; the sync writes no first or last name, and copies email, postcode and phone only when the Odoo contact has them. |
| P14 | **Tax basis of Odoo's prices.** Staging prices before tax, and the sync copies `list_price` and `price_extra` into nop unchanged. The manager's relay (2026-12-01) says the extra includes GST, which staging does not show; the production basis is asked (`CWPlans/Odoo_Open_Questions_For_Manager.md`, last section). The two stay on one basis whatever the answer, since Odoo keeps both by the same tax setting. Converting them to nop's *Prices include tax* (on, on the dev site, so nop reads $91.52 and $7.50 as tax-included) is a separate change to the product sync, for when the basis is known. |
| P15 | **A cart line keeps a removed checkbox** (pre-production, a note). Changing or clearing the *"Add a name" attribute* deletes the old checkbox; a line already in a cart still names it, so it keeps the name and loses the charge. Lines ordered before 2026-12-01 with a typed name have no checkbox: exchanging one now ticks it, so the difference includes the extra. A replacement registered before then keeps its saved options until it is edited. |
| P16 | **Subsidy pays the print-name extra: to confirm with the manager.** The $7.50 is part of the line's price, so a packname's subsidy and store credit settle it like the rest of the line. Recommended: accept, since it is what the line costs, and the accountant's Q5 decides how Odoo invoices subsidy. Separating it would need the settlement to know which part of a price is the name. Asked in `CWPlans/Odoo_Open_Questions_For_Manager.md`, last section. |
