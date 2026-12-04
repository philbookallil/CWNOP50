# Product sync: a synced product is shipped unless Odoo calls it a service — spec

Started 2026-12-03. **Stage: retired 2026-12-03.** Exact changes written (§4), applied by script to a copy of the
repository, built and unit-tested there (§6), independently reviewed and corrected (§8). Eduardo chose option A in §2.5
(2026-12-03). Applied to the repository by Claude at Eduardo's request (2026-12-03), byte for byte the verified copy,
with the §5 tests: 1,708 tests pass in the repository. Dev-site run T1–T8 passed the same day (§7, results under the
table). What survives is in `Odoo_Plugin_Reference.md` §4.7 and `Odoo_Integration_Guide.md` §4.3.

Open item P20 (`Odoo_Plugin_Reference.md` §7). Integration.Odoo's code only; CW.Core's code does not change, though its
returns treat these products as shipped from now on (§2.5). No plugin update is needed: nothing is installed, and
existing products are corrected by the next product sync (§2.3).

---

## 1. What happens today

The product sync marks a new product as shipped only when its Odoo template has a weight
(`ProductSyncService.MapOdooToNopProduct`, line 798: `IsShipEnabled = odooProduct.Weight > 0`). An update never
touches the flag (`UpdateExistingProduct` copies the weight, line 836, and nothing else about shipping).

None of staging's products has a weight, so every synced product is "not shipped" in nop:

- A **plain order** of them asks for no shipping address, so the order send holds it ("no shipping address").
- A **packname order** shows "Shipping: Not required" at checkout and records no destination (seen on the dev site:
  the jacket was marked as shipped by hand for every run).

## 2. The change

### 2.1 The rule

**A product synced from Odoo is shipped unless Odoo's product type is `service`.** Weight no longer decides it.

- Odoo's `product.template.type` is `consu` (goods), `service` or `combo` in Odoo 18 to 20; Odoo 17 and earlier also
  had `product` (storable). Every Odoo has the field, a required selection that never answers `false`, so the request
  cannot be refused for it. A service (a fee, an embroidery charge sold on
  its own, a voucher) is never shipped; everything else is.
- Weight was the wrong signal: Odoo's products often have none, and the eStore's shipping methods (CW.Freight) are flat
  rates that never read it. The weight is still copied, as today.
- An unknown or missing type reads as shipped: a product that should be shipped and is not is the failure we have
  today, and it is the worse one (the goods never get a delivery address).
- The rule is a new `ProductSyncService.IsShipped(odooType)`.

**Why not "every product is shipped"** (the first recommendation in P20, and question 1 to the manager). It is the same
answer for every product on staging today, and it ships a service the day Odoo has one. Reading the type answers
question 1 from Odoo's own data: a product Odoo calls a service is not shipped, without asking anyone.

### 2.2 Where it applies

| Path | Today | After |
|---|---|---|
| New product (`MapOdooToNopProduct`) | `Weight > 0` | `IsShipped(type)` |
| Changed product (`UpdateExistingProduct`, Odoo's marker moved) | not touched | `IsShipped(type)` |
| Unchanged product (the marker matches; the "Skipped" path) | not touched | set when it differs from `IsShipped(type)`, logged, counted *Updated* |

The product fetch and *Run Diagnostics* gain `type` (`OdooApiService.CoreProductFields`).

### 2.3 Existing products: the unchanged path

The products already in nop were synced with the weight rule, and their markers (`{revision}|{write_date}`) match, so
the next sync skips them. The unchanged path already corrects one thing Odoo decides without a resync: a product
unpublished in nop is published again. Shipping joins it: when the flag differs from the rule, the product is updated
once, and the log line says what changed ("marked as shipped", "marked as not shipped: it is a service in Odoo",
"published again: it is on an active Odoo store", joined by `; ` when both). The next sync finds them equal and skips
them, as today. When the same run would also bring a product's print-name attribute up to date, the log names only the
shipping or publishing change (the print-name step still runs, above it); the first run after the change does this for
every product whose print name also changed, as publishing already did.

**Consequence, by design:** an admin who unticks *Shipping enabled* on a synced product in nop sees it ticked again by
the next sync, as an unpublished product is published again. Odoo owns the product.

**Rejected alternative.** Clear every product's marker in a plugin update so the next sync rewrites every product in
full. It would reach the same flag, but it rewrites names, prices, attributes and categories of every product at once
for one flag, and it is a one-time fix: a product edited in nop later would not follow Odoo again.

### 2.4 What does not change

| Point | Why |
|---|---|
| A plain order with no shipping address is still held | Now only an order of services alone; the order send's rule is unchanged. Whether such an order should go to the branch (the second half of P20) waits for a real service product |
| CW.Core's code | Not touched. Its behaviour for these products changes, as for any product marked as shipped: the next three rows |
| **Returns and exchanges** (§2.5) | `ExchangeService.GetReturnableQuantitiesAsync` (CW.Core, lines 989–1000) offers a shipped product's units only once a nop shipment holds them, and reads the product's flag now, not at the order. Nothing records nop shipments from Odoo yet, so an order of synced products cannot be returned or exchanged until an admin adds a shipment by hand. Dev orders already placed are hit too once the next sync flips the flag |
| Shipping charges | Orders of these products now ask for a delivery address and a CW.Freight method and pay its charge; with *Include shipping on subsidy* on, the subsidy pays it too. Intended: it is what the order send expects |
| Orders already held for "no shipping address" | Stay held: they were placed without an address, and none appears later. Only orders placed after the sync go |
| Feature switches | The product sync reads no CW.Core feature's data (`CLAUDE.md` §0.4) |
| Plugin version | No resource, setting or migration: no update needs to run (`CLAUDE.md` §10.5 #8) |

### 2.5 Returns need a shipment in nop (a decision for Eduardo)

nop and CW.Core both take a return of shipped goods only once they are shipped in nop: CW.Core counts the units in the
order's nop shipments (above), and nop's *Return requests for completed orders only* also waits for the order to be
*Complete*, which a shipped order reaches once it is delivered. Odoo ships the goods, and its status answer already
says what was delivered and when (`deliveries`, stored by the order send, reference §8.3), but nothing turns that
into nop shipments.

| Option | What it means |
|---|---|
| **A. Apply now; record nop shipments from Odoo's status in the status spec (P21)** *(recommended)* | Synced products ship from the next sync. Until P21, an admin adds a shipment on the order page before a return. P21 already reads the deliveries it would need, so it adds no new call to Odoo |
| B. Hold P20 until P21 records shipments | Returns keep working on today's orders, but every order of synced products keeps "Shipping: Not required" and plain orders stay held |
| C. Ignore the shipped units for synced products in CW.Core's returnable quantity | Returns open before the goods leave the warehouse; a CW.Core rule bent for one plugin |

*Recommendation: A.* Shipping is what the goods do, and a return before delivery is what CW.Core's rule exists to stop.
The gap is the missing link from Odoo's deliveries to nop's shipments, which belongs with the status work. Until then
returns are rare (no live orders yet) and an admin can add the shipment.

**Decided 2026-12-03: A.** P20 is applied now; the status spec (P21) records nop shipments from Odoo's deliveries.

## 3. Files in scope (all read for this spec)

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` (the three paths, the helpers region),
`Services/OdooApiService.cs` (`CoreProductFields`, the fetch at line 304 and the access check at line 831 that use it),
`Models/Responses/OdooProductResponse.cs` (`Type`, line 161–162, already declared and never read),
`Plugins/Nop.Plugin.CW.Freight` (no weight read anywhere), `Tests/CW.Tests/Integration.Odoo/` (the style of
`ProductPublishingTests` and `PrintNameChoiceTests`). Readers of the flag checked for side effects:
`Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs` (`GetReturnableQuantitiesAsync`), nop's
`OrderProcessingService.IsReturnRequestAllowedAsync`, and the order send's "no shipping address" hold
(`Services/OrderSyncService.cs`).

## 4. The exact changes

**Labels.** **REPLACE**: a FIND / REPLACE WITH pair of whole lines. **ADD**: a REPLACE whose REPLACE WITH keeps the
FIND's lines and adds new ones after them. Every FIND gives the lines it sits at, counted in the file as it stands when
the change is reached; the blocks of one file are listed bottom to top, so no block moves the lines of the next.

| # | File | Blocks | Depends on |
|---|---|---|---|
| 1 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs` | 1a REPLACE | nothing |
| 2 | `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` | 2a ADD, 2b REPLACE, 2c REPLACE, 2d ADD | nothing (2a–2c call the helper 2d adds; all four are one file) |

### Change 1 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**1a. REPLACE** — the product fields: `type` added, and the list made `internal` so a test can check it. Four lines
stay four.

**FIND (lines 812–815)**

```csharp
    private static readonly string[] CoreProductFields =
    {
        "id", "name", "display_name", "default_code", "is_published", "active", "sale_ok",
        "categ_id", "weight", "barcode", "create_date", "write_date",
```

**REPLACE WITH (4 lines)**

```csharp
    internal static readonly string[] CoreProductFields =
    {
        "id", "name", "display_name", "default_code", "is_published", "active", "sale_ok", "type",
        "categ_id", "weight", "barcode", "create_date", "write_date",
```

### Change 2 — `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**2a. ADD** — a changed product follows the rule. One line becomes two.

**FIND (lines 836–836)**

```csharp
        product.Weight = (decimal)odooProduct.Weight;
```

**REPLACE WITH (2 lines)**

```csharp
        product.Weight = (decimal)odooProduct.Weight;
        product.IsShipEnabled = IsShipped(odooProduct.Type);
```

**2b. REPLACE** — a new product follows the rule. One line stays one.

**FIND (lines 798–798)**

```csharp
            IsShipEnabled = odooProduct.Weight > 0,
```

**REPLACE WITH (1 line)**

```csharp
            IsShipEnabled = IsShipped(odooProduct.Type),
```

**2c. REPLACE** — the unchanged path corrects the flag as it publishes again (§2.3). Nine lines become eighteen; the
print-name block below it is untouched.

**FIND (lines 376–384)**

```csharp
                    // Odoo decides what is published, so one unpublished in NOP is published again.
                    if (!existingProduct.Published)
                    {
                        existingProduct.Published = true;
                        await _productService.UpdateProductAsync(existingProduct);
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), published again: it is on an active Odoo store.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }
```

**REPLACE WITH (18 lines)**

```csharp
                    // Odoo decides what is published and what is shipped (its product type), so a product changed in
                    // NOP follows Odoo again without a full resync.
                    var shipped = IsShipped(odooProduct.Type);
                    if (!existingProduct.Published || existingProduct.IsShipEnabled != shipped)
                    {
                        var changes = new List<string>();
                        if (!existingProduct.Published)
                            changes.Add("published again: it is on an active Odoo store");
                        if (existingProduct.IsShipEnabled != shipped)
                            changes.Add(shipped ? "marked as shipped" : "marked as not shipped: it is a service in Odoo");

                        existingProduct.Published = true;
                        existingProduct.IsShipEnabled = shipped;
                        await _productService.UpdateProductAsync(existingProduct);
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), {string.Join("; ", changes)}.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }
```

**2d. ADD** — the rule, after `IsOnActiveStore`. Five lines become thirteen.

**FIND (lines 299–303)**

```csharp
    /// <summary>
    /// Whether a product is on at least one active Odoo store, which is what publishes it.
    /// </summary>
    internal static bool IsOnActiveStore(IEnumerable<int> productStoreIds, ICollection<int> activeStoreIds) =>
        productStoreIds?.Any(activeStoreIds.Contains) ?? false;
```

**REPLACE WITH (13 lines)**

```csharp
    /// <summary>
    /// Whether a product is on at least one active Odoo store, which is what publishes it.
    /// </summary>
    internal static bool IsOnActiveStore(IEnumerable<int> productStoreIds, ICollection<int> activeStoreIds) =>
        productStoreIds?.Any(activeStoreIds.Contains) ?? false;

    /// <summary>
    /// Whether a product synced from Odoo is shipped: every product but a service. Its weight does not decide it: Odoo's
    /// products often have none, and the eStore's shipping methods do not charge by weight.
    /// </summary>
    /// <param name="odooType">The template's <c>type</c>: <c>consu</c> (goods), <c>service</c> or <c>combo</c>; null when not read</param>
    internal static bool IsShipped(string odooType) =>
        !string.Equals(odooType, "service", StringComparison.OrdinalIgnoreCase);
```

## 5. Unit tests (Claude's)

A new file, `Tests/CW.Tests/Integration.Odoo/ProductShippingTests.cs`, added once §4 is applied (it calls the new
helper and the now-internal field list):

```csharp
using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which products synced from Odoo are shipped: every one but a service, whatever its weight
/// </summary>
[TestFixture]
public class ProductShippingTests
{
    [TestCase("consu", true)]
    [TestCase("combo", true)]
    [TestCase("product", true)]
    [TestCase("", true)]
    [TestCase(null, true)]
    [TestCase("service", false)]
    [TestCase("Service", false)]
    public void Every_product_but_a_service_is_shipped(string? odooType, bool shipped) =>
        ProductSyncService.IsShipped(odooType!).Should().Be(shipped);

    [Test]
    public void The_product_sync_reads_the_product_type() =>
        OdooApiService.CoreProductFields.Should().Contain("type");
}
```

The three paths that write the flag run against the database and a live Odoo; the dev-site run covers them (§7). The
tests pin the rule and the field; reverting 2a, 2b or 2c alone (say, back to `Weight > 0`) fails no test, only the
dev-site steps.

## 6. Checks

Run on the copy of the repository (`Plugins`, `Tests` and `CWLibraries` refreshed from the working tree, build output
left out), 3 December 2026.

1. **The spec against the code.** The apply script applied every block of §4 at the lines given, refusing any FIND that
   did not match exactly and any REPLACE WITH whose line count differs from its heading.
2. **Build.** `Nop.Plugin.CW.Core` first (Integration.Odoo compiles against its DLL), then `Nop.Plugin.Integration.Odoo`.
3. **Registration and cycles.** No constructor changes, no new service.
4. **Unit tests**, with §5 added: `dotnet test Tests/CW.Tests`.

Results:
1. All 5 blocks matched at their lines and applied.
2. CW.Core: 0 errors. Integration.Odoo: **0 warnings, 0 errors**.
3. Nothing to register.
4. **1,708 passed, 0 failed** (1,700 before, plus the 8 cases of §5).

## 7. Dev-site test plan

After the rebuild and restart; no plugin update runs. **Side effects:** the dev site's synced products become shipped
(intended, permanent); the product sync only reads Odoo, and only T7 writes to staging (below the table).

| # | Step | Expected |
|---|---|---|
| T1 | *Odoo › Settings › Run Diagnostics* | The `product.template` row passes: `type` is readable |
| T2 | SQL: `SELECT Id, Name, IsShipEnabled FROM Product WHERE ManufacturerPartNumber LIKE 'ODOO[_]%' AND Deleted = 0` | Note the flags: all 0 expected (the jacket was put back to 0 after the 2 December run) |
| T3 | *Odoo › Sync Log*: run the product sync | Each product whose flag was 0 and whose Odoo type is not `service` is logged "unchanged (…), marked as shipped" and counted *Updated*; T2's query shows 1 for them. Read each product's type on staging (the log does not print it) |
| T4 | Run the product sync again | No "marked as" line; the unchanged products are *Skipped* |
| T5 | *Catalog › Products*: untick *Shipping enabled* on one synced product, save; run the product sync | It is ticked again, logged "marked as shipped" |
| T6 | Impersonate Steve; his cart line for packname 28 (a synced product); open the packname checkout | The line asks for a delivery address and a shipping method; no "Shipping: Not required". Leave the line in the cart |
| T7 | A customer **without a packname** (a customer with one always orders as one: clearing the selector selects their own), in an Odoo branch: a plain order of one synced product to the branch's maintained address (kind A), *Check / Money Order*. After five minutes, *Odoo › Orders › Send* | The checkout asks for a shipping address and method. The order is *Sent* as kind A (not held "no shipping address"); one sales order on staging with its shipping line. If the address offered is not the branch's maintained one, it is held as kind E instead: record which |
| T8 | *Sales › Orders*: open T7's order; set it to *Complete* if the return rules need it; as T7's customer, open its return page | No units offered (§2.5). Add a shipment for the line in admin and mark it delivered; the return page then offers the units |

**Side effects added by T7:** one plain order on the dev site and one sales order on staging (test data, as before).
Make every setting change before impersonating (lesson P3). A `service` product is not on staging; the unit tests cover
it. If T3 finds one, it stays 0 and is logged only when it was 1.

**Results, 3 December 2026 (times UTC, 4 December), one running site, no restart: all eight pass.**
- T1: connected (Odoo 20.0+e); the `product.template` row allowed.
- T2: all 8 synced products (1048–1055) at 0. T3: 8 lines "unchanged (…), marked as shipped", 8 *Updated*, all at 1; all
  8 are `consu` on staging (its only `service` templates are not eStore products). T4: 8 *Skipped*, no "marked as" line.
- T5: the Acme Cap (1049) unticked in admin; the next sync logged "ACMEACMECAP unchanged (…), marked as shipped",
  1 *Updated*, 7 *Skipped*.
- T6: as Steve, packname 28's jacket line at the packname checkout offered 4 addresses and 3 methods.
- T7: run as the admin (every registered customer on the dev site has a packname), put in branch 25 with a copy of its
  maintained address. NOP-5057, the jacket (M) by Standard Delivery, not held for approval, was sent as S00149, D5165,
  kind A: the jacket at 91.52 and "Shipping: Standard Delivery" at 9.95, 101.47 as in nop. The first attempt as Steve
  showed the wording above was wrong; it was corrected after the run.
- T8: NOP-5057 *Complete* with no shipment: its return page listed no product. After shipment 3013 was added, shipped
  and delivered: the jacket offered, 0–1.
- Setup (order number mask `NOP-{ID}`, Odoo store 2 on nop store 1, the jacket on store 1, address 5123 completed, the
  admin's branch, address and parked cart lines) undone and checked in SQL; the products stay shipped. NOP-5057, its
  shipment and S00149 stay as test data. Tracker: the artifact "Odoo Products Shipped Run".

## 8. Independent review

Reviewed 2026-12-03 by a sub-agent that did not see the spec written, against the repository and the copy with §4
applied. **No defect in the code.** It confirmed:
- All five FINDs match at their lines, the blocks run bottom to top, and the line counts are right.
- `InternalsVisibleTo CW.Tests` exists, so the internal field list compiles for the test.
- `OdooProductResponse.Type` is a plain string, and `type` never answers `false`.
- The archived-product fetch (id and code only) and the variant read need no `type`.
- The unpublish path clears the marker, so a re-listed product goes through the full update.
- CW.Freight reads no weight.
- The restructured unchanged path publishes as before, and the print-name step still runs.

| # | Finding | What became of it |
|---|---|---|
| 1 | Returns: CW.Core offers a shipped product's units only once a nop shipment holds them, and nothing records nop shipments from Odoo, so orders of synced products cannot be returned until an admin adds a shipment | **Verified** in `ExchangeService.cs` 989–1000 and nop's `IsReturnRequestAllowedAsync`. Added as §2.4's row and §2.5, a decision for Eduardo with a recommendation; T8 tests it |
| 2 | §2.4 left out the new shipping charges (and subsidy on them) and that orders already held stay held | **Added** to §2.4 |
| 3 | §7 did not test the reason for the change: a plain order now sent | **Added** T7 |
| 4 | The Odoo versions of `type` were wrong (Odoo 17 has `product`; 18 dropped it) | **Corrected** in §2.1 |
| 5 | T2's `LIKE 'ODOO_%'`: `_` is a wildcard | **Corrected** to `'ODOO[_]%'` |
| 6 | The log does not print the type | **Changed**: T3 reads the type on staging |
| 7 | A print-name change in the same run is not logged | **Said** in §2.3; accepted, as publishing already did it |
| 8 | No test fails if one path alone is reverted | **Said** in §5; the dev-site steps cover the paths |
| 9 | The 2c comment described history ("synced before the type was read") | **Changed**: the comment describes the code; same line count |

## 9. Documents, when the spec is retired

- `Odoo_Plugin_Reference.md`: §1 or §4 (the product sync's shipping rule), §4.5 traps (an admin's *Shipping enabled*
  is overwritten), §6 (the test), §7 P20 (closed, or narrowed to "an order of services alone is held").
- `Odoo_Integration_Guide.md` §4.3 (products).
- The manager's doc, question 1: answered from Odoo's product type; ask only whether a service is ever sold.
- P21 gains nop shipments recorded from Odoo's delivered status, so returns of synced products open without an
  admin (§2.5, option A).
- This spec to `CWPlans/Deprecated/`.
