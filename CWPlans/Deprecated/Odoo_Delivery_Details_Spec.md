# Packname delivery details and Odoo syncs: spec

> Written 2026-11-30. Two parts, one apply. **Part A** (CW.Core): a packname order records where each destination's
> address came from and each line's PO number at placement. **Part B** (Odoo plugin): Print Name in the product sync,
> the branch sync skips eStore delivery addresses, the order send reads the PO number from the order.
> Not in this spec (decided 2026-11-30): reading the order status back from Odoo, and one destination per delivery
> address. Both belong to the order-send spec, written once Odoo's updated contract arrives.

## 1. Decisions taken

| # | Decision | Why |
|---|---|---|
| 1 | Scope as above | Everything here is decided today; the send needs Odoo's contract |
| 2 | A plain order's kind (P / A / E) is worked out **at send**, not stored | nop copies the customer's address before CW sees the order, so there is no source to record |
| 3 | Print Name uses **one plugin setting**, *Odoo › Settings › Print Name attribute* | One Odoo product can be on several stores, and the CW store setting is per store. The CW store setting *"Print Name" Product Attribute* should point at the same attribute so the packname print-name prefill works |
| 4 | **Changed from what we told Odoo.** Our follow-up said the eStore records "the kind (A, B, C, D, or pickup)" at placement. CW.Core records the **source** instead (branch / packname / packname's account) and the id of the address chosen | CW.Core cannot tell A from B: only the Odoo plugin knows which branch address its branch sync maintains. The send turns source + address id into A–D. Odoo sees the same kinds; nothing to tell them |
| 5 | The migration is `MigrationProcessType.Update`, in a new folder `Data/Migrations/Orders/` | The five existing update migrations use `Update`; nop's install marks those as applied without running them, and a new install gets the columns from `SchemaMigration` |
| 6 | A marked Odoo contact that was synced as a branch earlier is **deactivated** (only `Active` and `UpdatedOnUtc` written) | Writing it through the normal update would copy a packname's or customer's address onto the branch |
| 7 | If the branch sync cannot ask Odoo whether `estore_address_type` exists, the run **fails** | Branches must not be made from contacts it cannot tell apart |
| 8 | A failed Print Name step keeps a created or updated product from being marked synced | Same rule as the attribute step: the next run retries it |
| 9 | Orders placed before the migration send **no** PO number (their lines have no snapshot) | Pre-production: only dev orders are affected |

## 2. Decisions for you

Each with my recommendation. Answer before applying; D1 changes which blocks you apply.

**Answered 2026-11-30: all six as recommended.** Apply A16 and A20 (not A16-alt). Follow-ups after this lands:
the exchange check for a required text box (D2 b; Done 2026-11-30 (`Deprecated/Exchange_PrintName_And_Odoo_Prep_Spec.md`)),
the "Print Name" specification if step 7 shows it twice (D3), and the dead-code cleanup (D6; Done 2026-11-30
(`Deprecated/Exchange_PrintName_And_Odoo_Prep_Spec.md`)).

| # | Question | Recommendation |
|---|---|---|
| D1 | **Found defect: an exchange replacement ships to the wrong destination.** CW.Core's replacement order takes the original order's order-level address and method. For a packname order that is the **first** destination's address and every destination's method joined (`Courier, Standard`). A replacement for a packname at destination 2 ships to destination 1. Details under part A, "Decision D1" | **Yes, fix it (A16 + A20):** take the pickup flag, address and method from the returned packname's own destination row; a plain order keeps today's code. If no: apply A16-alt instead of A16 and skip A20 |
| D2 | **A required print name blocks two CW flows.** (a) The bulk-order grid never sends a print name, so nop refuses a product whose print name is required. (b) The exchange check wants a chosen value for every required attribute; a text box has none, so the product can never be an exchange replacement | **Accept for this spec, and fix (b) as its own change next:** (a) is right as it is, because Odoo refuses such a line without a name anyway; (b) is a CW.Core defect that any required text box already triggers today. On staging only Summit Staff Polo is required |
| D3 | **"Print Name" shown twice.** Today the product sync turns an Odoo attribute that creates no variant (such as a "Print Name" attribute) into a read-only specification. With B-1 the product also gets the text box. The guide (§6.3) said the sync should stop making that specification | **Look at Summit Staff Polo on staging during the test** (test step 7) before deciding. If it shows both, stop the specification in a small follow-up |
| D4 | **The product sync now names `estore_print_name`.** Odoo refuses a request naming a field it does not have, so on an Odoo without the addon field **every** product fetch fails | **Accept.** Staging has it, and production must run the same addon version anyway. A conditional read (as the branch sync does) adds code for a case that should not exist |
| D5 | **PO number snapshot when the store hides PO numbers.** The snapshot is taken whatever `POEntryEnabled` says | **Yes:** a hidden field is empty anyway, and the send can check the setting if it ever needs to |
| D6 | **Dead code found while reading** (not in this spec): `ProductSyncService.GetMimeTypeFromFilePath` (no caller); `OdooPartnerResponse.CompanyType`, `Type`, `ParentId`, `ChildIds`, `Ref`, `IsCompany`, `Properties` and the class `OdooPartnerProperty` (never requested or read); `OdooApiService.FetchProductsAsync`'s commented-out code and its `endpoint` assigned twice; `ProductSyncService` line 1531 `var productId = 0; //245; // for testing purposes…`; two doc comments in `OdooApiService` (lines 63 and 835) missing `<summary>`, and `IOdooApiService` line 42 with lost characters; the unused `customer` and `storeId` parameters of `IsAddressValidForCheckoutAsync` | **Remove them in a small cleanup spec after this one lands**, so this apply stays about one thing |

## 3. Apply order and checks

1. Part A (A1–A20), then part B (B1–B17). B15 and B16 need part A. The solution does not build between B9 and B14.
2. Build once at the end, with the Razor views. Claude then makes the test change B16 forces
   (`OrderSyncServiceTests.cs`: the `IPackNameService` mock and its `using`), adds the unit tests below, and runs
   `dotnet test Tests/CW.Tests -p:SolutionDir=<repo root>` (CW.Core with `--filter FullyQualifiedName~CW.Tests.Core`,
   and Integration.Odoo).
3. Registration and cycle check: the new constructor dependencies are `OdooAdminController` ← `IProductAttributeService`
   (nop) and `ProductSyncService` ← `OdooSettings` (nop registers every `ISettings` as scoped); `OrderSyncService` drops
   `IPackNameService`. None of them depends back on the Odoo plugin, so there is no cycle.
4. Independent review: done 2026-11-30. All blocks were applied by script to a copy (every FIND matched at its lines),
   both plugins built with no new warnings, and 1458 tests passed. Its fixes are folded in.
5. Restart. nop runs both plugin updates (versions `2026_12_01_DATA_0.6` and `2026_12_01_DATA_1.8`): the migration
   adds the columns, the update recreates the cart view, the new resources are installed.

**Unit tests Claude adds:**
- `GetCheckoutAddressSourceAsync`: a branch address → Branch; a packname address with home delivery on → PackName;
  the packname customer's address → PackNameCustomer; home delivery off → None for both; an unknown address → None.
  `IsAddressValidForCheckoutAsync` agrees with it.
- `DeliveryAddressSource` values pinned (0–3), and the migration's version attribute.
- The print-name requirement parse: empty / `none` → none; `optional`; `required` (case and spaces ignored);
  anything else → unknown.
- `BranchSyncService.IsBranchContact`: no mark → branch; `packname`, `branch_extra`, `customer` → not.
- JSON: `estore_address_type` and `estore_print_name` read `false` as empty.
- The order send's PO number comes from `PackNameOrderItem.POEntry`.

## 4. Test plan on the dev site

Side effects: three test orders and one exchange on the local site; product attribute mappings on the synced
products; nothing is sent to Odoo except the reads of the two syncs (step 8 sends nothing). Nothing is deleted.

| # | Step | Expected |
|---|---|---|
| 1 | Database after the restart: `SELECT TOP 5 Id, OrderId, PackNameId, DeliveryAddressSourceId, SourceAddressId FROM CORE_PN_OrderShipping ORDER BY Id DESC`; `SELECT TOP 5 OrderItemId, PackNameId, POEntry FROM CORE_PN_PackNameOrderItem ORDER BY OrderItemId DESC` | Both run; existing rows read 0 / NULL |
| 2 | A packname order (home delivery on) with three packnames: one to a branch address, one to its own packname address, one to its account's address; give one packname a PO number | The three rows read 1, 2, 3 with the chosen address ids; that packname's lines carry the PO number |
| 3 | Change that packname's PO number in admin | The order's lines keep the old one |
| 4 | Home delivery off: the checkout offers only branch addresses; the order places | Rows read 1 |
| 5 | Exchange (D1): return an item of the packname at the **second** destination of a multi-destination order, let CW.Core place the replacement | It ships to that packname's address and method; its row carries the original row's source and address id; its line carries the PO number |
| 6 | *Odoo › Settings*: the new *Print Name attribute* list; choose the attribute the stores use; save | Saved; the page shows it again |
| 7 | *Sync Products* against staging | Summit Staff Polo gets a required text box, Summit Jacket an optional one, the other six none. Look at Summit Staff Polo's product page for D3 |
| 8 | Run *Sync Products* again; then set the attribute to None and run again | Second run: all Skipped, no change. With None: nothing changes on the products |
| 9 | *Sync Branches* | The log says the field is present and the filter is on; the summary line ends "0 eStore delivery address(es) not synced as branches" (no contact is marked on staging); branches unchanged |
| 10 | *Run Diagnostics* | The eStore product fields line is OK |
| 11 | Send the order of step 2 from *Odoo › Orders* to staging, **only if you want it** (the current send creates a sales order there, which item 2 of our answers asked to stop) | Skip by default; the unit test covers the PO number |
| 12 | Feature off: switch PackName off for the store and place a plain order | Places as before; the packname placement code is not reached |

After the test: fold what survives into `References/Odoo_Plugin_Reference.md`, the guide,
`CWPlans/PackName_Order_Shipments.md` and `CLAUDE.md` §10.3 (the three copied methods' "What we changed"), §13.1
(CW.Core version) and §14.2 (`OrderShipping`, `PackNameOrderItem`), and move this spec to `CWPlans/Deprecated/`.

---

# Part A — CW.Core

### Decision D1 — decide before applying A16 (recommendation: yes)

**Found defect.** An exchange replacement that CW.Core places itself (`PlaceReturnOrderAsync` → `PrepareReturnOrderDetails`) takes its delivery address from the original order's **order-level** `ShippingAddressId` (`OrderProcessingOverrideService.cs` lines 361–363) and its shipping method from the order-level `ShippingMethod` (line 366). For a packname order those are not one destination's:

- `SavePackNameOrderDetailsAsync` sets `order.ShippingAddressId = orderShippingList.FirstOrDefault()?.ShippingAddressId;` (line 1139) — the **first** destination's address copy.
- It sets `ShippingMethod = string.Join(", ", details.ShippingData.Select(x => x.ShippingMethodName))` (line 1069) — every destination's method joined, for example `Courier, Standard`.

So the replacement for a packname that was delivered to destination 2 ships to destination 1's address, and its order and its destination row carry the joined method name. `SaveReturnOrderDetailsAsync` then writes that address into the replacement's `OrderShipping` row under the returned item's packname (lines 698–715), so the destinations block, packing slip and e-mail all show destination 1's address for that packname.

`PrepareReturnOrderDetails` has the returned item (`returnRequestItem` is its second parameter), so the packname is reachable there: `_cwOrderService.GetPackNameOrderItemAsync(returnRequestItem.ReturnedOrderItemId)` gives it, and `_cwOrderService.GetOrderShippingAsync(originalOrder.Id)` gives the original order's destination rows.

**Recommendation: yes.** When the original order has a destination row for the returned item's packname, take the pickup flag, the address (pickup or delivery), the shipping method and the rate computation method from that row. When it has none (a plain order, which writes no `OrderShipping` rows), keep today's behaviour exactly. Why: the replacement must go where the employee's goods went, and part B sends this order to Odoo with the destination's source — without D1 the source recorded by A16 would describe one address while the order ships to another.

- **If Eduardo agrees to D1:** apply **A16** and **A20**.
- **If Eduardo declines D1:** apply **A16-alt instead of A16**, and skip A20. A16-alt records `None` on the replacement's destination row, because without D1 its address is not necessarily the one whose source the original row recorded.

### Labels used on every block

- **ADD** — a new file, given whole.
- **FIND (lines X–Y) / REPLACE WITH** — the FIND text is quoted verbatim, whole lines, at the line numbers it has when that change is reached (after every earlier change in this list). Replace exactly those lines with the REPLACE WITH text.
- Within one file the blocks are listed **bottom to top**; apply them in the order given and no block moves the lines of the next.

No block carries a byte-order mark. Each FIND starts and ends on a line boundary.

### Files touched

| # | File | What |
|---|---|---|
| A1 | `Plugins/Nop.Plugin.CW.Core/Domain/Orders/DeliveryAddressSource.cs` | ADD — the enum |
| A2 | `Plugins/Nop.Plugin.CW.Core/Domain/Orders/OrderShipping.cs` | two new columns and the enum property |
| A3 | `Plugins/Nop.Plugin.CW.Core/Domain/Orders/PackNameOrderItem.cs` | `POEntry` |
| A4 | `Plugins/Nop.Plugin.CW.Core/Data/Mapping/Orders/PackNameOrderItemBuilder.cs` | `POEntry` column, 255 |
| A5 | `Plugins/Nop.Plugin.CW.Core/Domain/Orders/Views/PackNameShoppingCartItem.cs` | `POEntry` |
| A6 | `Plugins/Nop.Plugin.CW.Core/Data/MigrationVersions.cs` | `PackNameOrderDeliveryDetails` |
| A7 | `Plugins/Nop.Plugin.CW.Core/Data/Migrations/Orders/PackNameOrderDeliveryDetailsMigration.cs` | ADD — the update migration (new folder `Orders/`) |
| A8 | `Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs` | the cart view selects `pn.POEntry` |
| A9–A10 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs` | `GetCheckoutAddressSourceAsync`; its `using` |
| A11 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs` | `GetCheckoutAddressSourceAsync`; `IsAddressValidForCheckoutAsync` calls it |
| A12–A18, A20 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` | the container, the packname placement, the exchange replacement; A20 is D1 |
| A19 | `Plugins/Nop.Plugin.CW.Core/plugin.json` | `2026_11_25_DATA_0.5` → `2026_12_01_DATA_0.6` |

Not touched, checked: `OrderShippingBuilder.cs` (see A2), `SchemaMigration.cs` (see A7), `Services/EventConsumer.cs` (it only updates `OrderShipping.ShippingStatus`), the other four callers of `IsAddressValidForCheckoutAsync` (see A11).

---

### A1 — ADD `Plugins/Nop.Plugin.CW.Core/Domain/Orders/DeliveryAddressSource.cs`

Depends on: nothing.

**ADD** (whole file):

```csharp
namespace Nop.Plugin.CW.Core.Domain.Orders;

/// <summary>
/// Where the delivery address of a packname order's destination was chosen from at checkout
/// </summary>
/// <remarks>
/// Stored as an int on the destination row, so a value keeps its number once rows carry it.
/// </remarks>
public enum DeliveryAddressSource
{
    /// <summary>
    /// Not recorded: a destination saved before the source was kept, or one with no delivery address
    /// </summary>
    None = 0,

    /// <summary>
    /// An address of the branch of the packname's list
    /// </summary>
    Branch = 1,

    /// <summary>
    /// One of the packname's own addresses
    /// </summary>
    PackName = 2,

    /// <summary>
    /// An address of the customer account the packname is linked to
    /// </summary>
    PackNameCustomer = 3
}
```

---

### A2 — `Plugins/Nop.Plugin.CW.Core/Domain/Orders/OrderShipping.cs`

Depends on: A1. Two blocks, bottom to top.

No change to `Data/Mapping/Orders/OrderShippingBuilder.cs`: on a new install nop's `CreateTableIfNotExists` adds a column for every public property the builder does not declare (`Nop.Data/Extensions/FluentMigratorExtensions.cs`, `propertiesToAutoMap`): `DeliveryAddressSourceId` (int) becomes `int NOT NULL`, `SourceAddressId` (int?) `int NULL`, and the enum property `DeliveryAddressSource` is skipped because its type is not in nop's type map — exactly as `ShippingStatus` is today. No foreign key on `SourceAddressId`, by design.

#### A2a — the enum property

**FIND** (lines 60–69):

```csharp
    /// <summary>
    /// Gets or sets the shipping status
    /// </summary>
    public ShippingStatus ShippingStatus
    {
        get => (ShippingStatus)ShippingStatusId;
        set => ShippingStatusId = (int)value;
    }

    #endregion
```

**REPLACE WITH** (19 lines):

```csharp
    /// <summary>
    /// Gets or sets the shipping status
    /// </summary>
    public ShippingStatus ShippingStatus
    {
        get => (ShippingStatus)ShippingStatusId;
        set => ShippingStatusId = (int)value;
    }

    /// <summary>
    /// Gets or sets where the delivery address was chosen from at checkout
    /// </summary>
    public DeliveryAddressSource DeliveryAddressSource
    {
        get => (DeliveryAddressSource)DeliveryAddressSourceId;
        set => DeliveryAddressSourceId = (int)value;
    }

    #endregion
```

#### A2b — the two columns

**FIND** (lines 53–56):

```csharp
    /// <summary>
    /// Gets or sets the shipping (exclude tax)
    /// </summary>
    public decimal ShippingExclTax { get; set; }
```

**REPLACE WITH** (17 lines):

```csharp
    /// <summary>
    /// Gets or sets the shipping (exclude tax)
    /// </summary>
    public decimal ShippingExclTax { get; set; }

    /// <summary>
    /// Gets or sets the identifier of where the delivery address was chosen from at checkout
    /// </summary>
    public int DeliveryAddressSourceId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the address chosen at checkout, before it was copied for the order
    /// </summary>
    /// <remarks>
    /// No foreign key: the chosen address may be deleted later, and the order keeps its own copy in ShippingAddressId.
    /// </remarks>
    public int? SourceAddressId { get; set; }
```

The file ends with 92 lines.

---

### A3 — `Plugins/Nop.Plugin.CW.Core/Domain/Orders/PackNameOrderItem.cs`

Depends on: nothing.

**FIND** (lines 27–28):

```csharp
    public string CostCenter { get; set; }
}
```

**REPLACE WITH** (7 lines):

```csharp
    public string CostCenter { get; set; }

    /// <summary>
    /// Gets or sets the packname's PO number as it was when the order was placed
    /// </summary>
    public string POEntry { get; set; }
}
```

---

### A4 — `Plugins/Nop.Plugin.CW.Core/Data/Mapping/Orders/PackNameOrderItemBuilder.cs`

Depends on: A3. Same size as `PackName.POEntry` (`PackNameBuilder`, `.AsString(255).Nullable()`), so a PO number always fits its snapshot.

**FIND** (lines 31–31):

```csharp
                .WithColumn(nameof(PackNameOrderItem.CostCenter)).AsString().Nullable();
```

**REPLACE WITH** (2 lines — the semicolon moves to the new last line):

```csharp
                .WithColumn(nameof(PackNameOrderItem.CostCenter)).AsString().Nullable()
                .WithColumn(nameof(PackNameOrderItem.POEntry)).AsString(255).Nullable();
```

---

### A5 — `Plugins/Nop.Plugin.CW.Core/Domain/Orders/Views/PackNameShoppingCartItem.cs`

Depends on: nothing; A8 must land in the same build (the view must select the column the entity now reads).

**FIND** (lines 33–34):

```csharp
    public string StoreName { get; set; }
}
```

**REPLACE WITH** (7 lines):

```csharp
    public string StoreName { get; set; }

    /// <summary>
    /// Gets or sets the packname's PO number
    /// </summary>
    public string POEntry { get; set; }
}
```

---

### A6 — `Plugins/Nop.Plugin.CW.Core/Data/MigrationVersions.cs`

Depends on: nothing.

**FIND** (lines 33–37):

```csharp
    /// <summary>
    /// The packname → customer key that clears the link, on a database installed when the key refused the customer's delete
    /// </summary>
    public const string PackNameCustomerForeignKey = "2026/11/25 12:00:00";
}
```

**REPLACE WITH** (11 lines):

```csharp
    /// <summary>
    /// The packname → customer key that clears the link, on a database installed when the key refused the customer's delete
    /// </summary>
    public const string PackNameCustomerForeignKey = "2026/11/25 12:00:00";

    /// <summary>
    /// The delivery address source of a packname order's destinations and the packname's PO number on its lines, on a
    /// database installed before the columns were in the schema
    /// </summary>
    public const string PackNameOrderDeliveryDetails = "2026/12/01 12:00:00";
}
```

---

### A7 — ADD `Plugins/Nop.Plugin.CW.Core/Data/Migrations/Orders/PackNameOrderDeliveryDetailsMigration.cs`

Depends on: A1, A2, A3, A6. New folder `Data/Migrations/Orders/`: both tables are `Domain/Orders` entities, and the existing folders follow the domain folder (`PackNames/` holds the packname table's key). The namespace stays `Nop.Plugin.CW.Core.Data.Migrations`, as in every other migration folder. The project globs `.cs` files, so there is no `.csproj` entry to add.

**`MigrationProcessType.Update`, not `NoMatter`**, as the five existing update migrations do: nop's install applies `Update` migrations version-only (`PluginService.InsertPluginData` → `ApplyUpMigrations(assembly, MigrationProcessType.Update, true)`), so a new install marks this one applied without running it and gets the columns from the entities through `SchemaMigration`'s `CreateTableIfNotExists` (both types are in `TablesInCreateOrder`); a plugin update runs it.

`DeliveryAddressSourceId` is added `NOT NULL` with a default of 0 so the existing rows can take it; they read `None`.

**ADD** (whole file):

```csharp
using FluentMigrator;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.Data.Migrations;

/// <summary>
/// Adds OrderShipping.DeliveryAddressSourceId and OrderShipping.SourceAddressId, and PackNameOrderItem.POEntry, to a
/// database installed before the columns were part of the schema
/// </summary>
/// <remarks>
/// An installation creates the columns from the entities and nop marks this migration as applied without running it;
/// a plugin update runs it, and it adds each column only when it is missing. Destination rows saved before it read
/// <see cref="DeliveryAddressSource.None"/> and lines saved before it have no PO number.
/// </remarks>
[NopMigration(MigrationVersions.PackNameOrderDeliveryDetails, "CW.Core packname order delivery address source and PO number", MigrationProcessType.Update)]
public class PackNameOrderDeliveryDetailsMigration : Migration
{
    public override void Up()
    {
        var orderShippingTable = NameCompatibilityManager.GetTableName(typeof(OrderShipping));

        if (!Schema.Table(orderShippingTable).Column(nameof(OrderShipping.DeliveryAddressSourceId)).Exists())
            Alter.Table(orderShippingTable).AddColumn(nameof(OrderShipping.DeliveryAddressSourceId))
                .AsInt32().NotNullable().WithDefaultValue((int)DeliveryAddressSource.None);

        if (!Schema.Table(orderShippingTable).Column(nameof(OrderShipping.SourceAddressId)).Exists())
            Alter.Table(orderShippingTable).AddColumn(nameof(OrderShipping.SourceAddressId)).AsInt32().Nullable();

        var packNameOrderItemTable = NameCompatibilityManager.GetTableName(typeof(PackNameOrderItem));

        if (!Schema.Table(packNameOrderItemTable).Column(nameof(PackNameOrderItem.POEntry)).Exists())
            Alter.Table(packNameOrderItemTable).AddColumn(nameof(PackNameOrderItem.POEntry)).AsString(255).Nullable();
    }

    public override void Down()
    {
        var packNameOrderItemTable = NameCompatibilityManager.GetTableName(typeof(PackNameOrderItem));

        if (Schema.Table(packNameOrderItemTable).Column(nameof(PackNameOrderItem.POEntry)).Exists())
            Delete.Column(nameof(PackNameOrderItem.POEntry)).FromTable(packNameOrderItemTable);

        var orderShippingTable = NameCompatibilityManager.GetTableName(typeof(OrderShipping));

        if (Schema.Table(orderShippingTable).Column(nameof(OrderShipping.SourceAddressId)).Exists())
            Delete.Column(nameof(OrderShipping.SourceAddressId)).FromTable(orderShippingTable);

        if (Schema.Table(orderShippingTable).Column(nameof(OrderShipping.DeliveryAddressSourceId)).Exists())
            Delete.Column(nameof(OrderShipping.DeliveryAddressSourceId)).FromTable(orderShippingTable);
    }
}
```

---

### A8 — `Plugins/Nop.Plugin.CW.Core/Services/DataBase/CWDatabaseService.cs`

Depends on: A5 (same build). The whole constant, one block (one new line, `pn.POEntry,` after `pn.Colour,`). The SQL is indented with **tabs** except the two lines `b.BranchCode,` and `b.Name as Branch,`, which are indented with **20 spaces** in the file today; the block keeps both exactly. The new line is five tabs, then `pn.POEntry,`. The view is recreated by the plugin update (`UpdateAsync` → `UpdateDatabaseScriptsAsync`, `CREATE OR ALTER VIEW`), which A19 triggers.

**FIND** (lines 848–889):

```csharp
    //View for supporting Shopping Cart Item for PackNames
    private static readonly string CreateViewPackNameShoppingCartItemSql =
        $@"CREATE OR ALTER VIEW {ViewPackNameShoppingCartItem}
			AS
				SELECT
					sci.Id,
					sci.CustomerId,
					sci.ProductId,
					sci.StoreId,
					sci.ShoppingCartTypeId,
					sci.AttributesXml,
					sci.CustomerEnteredPrice,
					sci.Quantity,
					sci.RentalStartDateUtc,
					sci.RentalEndDateUtc,
					sci.CustomWishlistId,
					sci.CreatedOnUtc,
					sci.UpdatedOnUtc,
					pnci.PackNameId,
					pn.Name,
					pn.[Group],
					pn.CustomerId as PackNameCustomerId,
					pn.Colour,
                    b.BranchCode,
                    b.Name as Branch,
					b.Id as BranchId,
					pnl.Id as PackNameListId,
					s.Name as StoreName,
					dep.Name as Department,
					ISNULL(dep.Id, 0) as DepartmentId,
					cc.Name as CostCenter,
					ISNULL(cc.Id, 0) as CostCenterId
				FROM {ShoppingCartItemTableName} sci
				INNER JOIN {PackNameCartItemTableName} pnci ON sci.Id = pnci.ShoppingCartItemId
				INNER JOIN {PackNameTableName} pn ON pnci.PackNameId = pn.Id
				INNER JOIN {ViewSubsidyPackNameCanOrder} pno ON pn.Id = pno.Id
				INNER JOIN {PackNameListTableName} pnl ON pn.PackNameListId = pnl.Id
				INNER JOIN {BranchTableName} b ON pnl.BranchId = b.Id AND b.Deleted = 0
				LEFT JOIN {DepartmentTableName} dep ON pn.DepartmentId = dep.Id
				LEFT JOIN {CostCenterTableName} cc ON pn.CostCenterId = cc.Id
				INNER JOIN {StoreTableName} s ON sci.StoreId = s.Id
				WHERE pn.Deleted = 0 AND pn.Active = 1 AND pnl.Deleted = 0 AND s.Deleted = 0 AND pno.CanOrder = 1";
```

**REPLACE WITH** (43 lines):

```csharp
    //View for supporting Shopping Cart Item for PackNames
    private static readonly string CreateViewPackNameShoppingCartItemSql =
        $@"CREATE OR ALTER VIEW {ViewPackNameShoppingCartItem}
			AS
				SELECT
					sci.Id,
					sci.CustomerId,
					sci.ProductId,
					sci.StoreId,
					sci.ShoppingCartTypeId,
					sci.AttributesXml,
					sci.CustomerEnteredPrice,
					sci.Quantity,
					sci.RentalStartDateUtc,
					sci.RentalEndDateUtc,
					sci.CustomWishlistId,
					sci.CreatedOnUtc,
					sci.UpdatedOnUtc,
					pnci.PackNameId,
					pn.Name,
					pn.[Group],
					pn.CustomerId as PackNameCustomerId,
					pn.Colour,
					pn.POEntry,
                    b.BranchCode,
                    b.Name as Branch,
					b.Id as BranchId,
					pnl.Id as PackNameListId,
					s.Name as StoreName,
					dep.Name as Department,
					ISNULL(dep.Id, 0) as DepartmentId,
					cc.Name as CostCenter,
					ISNULL(cc.Id, 0) as CostCenterId
				FROM {ShoppingCartItemTableName} sci
				INNER JOIN {PackNameCartItemTableName} pnci ON sci.Id = pnci.ShoppingCartItemId
				INNER JOIN {PackNameTableName} pn ON pnci.PackNameId = pn.Id
				INNER JOIN {ViewSubsidyPackNameCanOrder} pno ON pn.Id = pno.Id
				INNER JOIN {PackNameListTableName} pnl ON pn.PackNameListId = pnl.Id
				INNER JOIN {BranchTableName} b ON pnl.BranchId = b.Id AND b.Deleted = 0
				LEFT JOIN {DepartmentTableName} dep ON pn.DepartmentId = dep.Id
				LEFT JOIN {CostCenterTableName} cc ON pn.CostCenterId = cc.Id
				INNER JOIN {StoreTableName} s ON sci.StoreId = s.Id
				WHERE pn.Deleted = 0 AND pn.Active = 1 AND pnl.Deleted = 0 AND s.Deleted = 0 AND pno.CanOrder = 1";
```

---

### A9 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs` — the new method

Depends on: A1, A10. Two changes in this file: A9 (lower) first, then A10 (top).

**FIND** (lines 67–79):

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout based on the provided cardCode and packName
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="customer">The customer for whom the address is being validated.</param>
    /// <param name="storeId">The identifier of the store in which the validation is being performed.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, Customer customer, int storeId, MultiStoreSettings storeSettings);
```

**REPLACE WITH** (27 lines):

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout based on the provided cardCode and packName
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="customer">The customer for whom the address is being validated.</param>
    /// <param name="storeId">The identifier of the store in which the validation is being performed.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, Customer customer, int storeId, MultiStoreSettings storeSettings);

    /// <summary>
    /// Gets where an address offered at the packname checkout comes from
    /// </summary>
    /// <remarks>Read-only. The same checks, in the same order, as <see cref="IsAddressValidForCheckoutAsync"/>: an
    /// address of the branch first, then, with home delivery on, one of the packname's own addresses and then one of
    /// its customer's.</remarks>
    /// <param name="branchId">The identifier of the branch of the packname's list.</param>
    /// <param name="packNameId">The identifier of the packname.</param>
    /// <param name="addressId">The identifier of the address.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns>Where the address comes from, or <see cref="DeliveryAddressSource.None"/> when the checkout does not offer it
    /// to the packname.</returns>
    Task<DeliveryAddressSource> GetCheckoutAddressSourceAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings);
```

---

### A10 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs` — `using`

Depends on: nothing. `DeliveryAddressSource` lives in `Nop.Plugin.CW.Core.Domain.Orders`, which this file does not import (it imports only `…Domain.Orders.Views`).

**FIND** (lines 4–4):

```csharp
using Nop.Plugin.CW.Core.Domain.Orders.Views;
```

**REPLACE WITH** (2 lines):

```csharp
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Orders.Views;
```

---

### A11 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`

Depends on: A1, A9, A10. The file already has `using Nop.Plugin.CW.Core.Domain.Orders;` (line 12).

`IsAddressValidForCheckoutAsync` keeps its signature — four callers besides the placement use it (`PackNameCheckoutController` lines 320 and 875, `PackNameCheckoutModelFactory` line 132, `OrderTotalCalculationOverrideService` line 192) — and becomes "the source is not None", so the check and the source cannot drift. The new method asks the same questions in the same order as today: today's code asks `GetCustomerPackNameAddressAsync`, which looks at the packname's own addresses first and then its customer's; the new method asks `GetPackNameAddressAsync` first to tell the two apart. The customer's address is then read directly (`GetPackNameByIdAsync`, then nop's `ICustomerService.GetCustomerAddressAsync`, a field of the base `ShoppingCartService`), so the packname's own addresses are not queried twice: nop's per-request cache does not keep a null result.

One behaviour difference: `ArgumentNullException.ThrowIfNull(storeSettings)`, as its neighbour `PackNameHasShippingAddressAsync` does. Today a null `storeSettings` returned true for a branch address and threw `NullReferenceException` otherwise; every caller passes loaded settings.

**FIND** (lines 1038–1066):

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout based on the provided cardCode and packName
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="customer">The customer for whom the address is being validated.</param>
    /// <param name="storeId">The identifier of the store in which the validation is being performed.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    public virtual async Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, Customer customer, int storeId, MultiStoreSettings storeSettings)
    {
        var validAddress = true;

        // Check if the address is a shipping address from the branch
        var branchAddress = await _branchService.GetBranchAddressAsync(branchId, addressId);
        validAddress = branchAddress != null;

        // If not a valid branch shipping address and branch addresses are not enforced, check packname addresses
        if (!validAddress && storeSettings.AllowHomeDelivery)
        {
            var packNameAddress = await _packNameService.GetCustomerPackNameAddressAsync(packNameId, addressId);
            validAddress = packNameAddress != null;
        }

        return validAddress;
    }
```

**REPLACE WITH** (48 lines):

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout based on the provided cardCode and packName
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="customer">The customer for whom the address is being validated.</param>
    /// <param name="storeId">The identifier of the store in which the validation is being performed.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    public virtual async Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, Customer customer, int storeId, MultiStoreSettings storeSettings)
    {
        return await GetCheckoutAddressSourceAsync(branchId, packNameId, addressId, storeSettings) != DeliveryAddressSource.None;
    }

    /// <summary>
    /// Gets where an address offered at the packname checkout comes from
    /// </summary>
    /// <remarks>Read-only. The same checks, in the same order, as <see cref="IsAddressValidForCheckoutAsync"/>: an
    /// address of the branch first, then, with home delivery on, one of the packname's own addresses and then one of
    /// its customer's.</remarks>
    /// <param name="branchId">The identifier of the branch of the packname's list.</param>
    /// <param name="packNameId">The identifier of the packname.</param>
    /// <param name="addressId">The identifier of the address.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns>Where the address comes from, or <see cref="DeliveryAddressSource.None"/> when the checkout does not offer it
    /// to the packname.</returns>
    public virtual async Task<DeliveryAddressSource> GetCheckoutAddressSourceAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings)
    {
        ArgumentNullException.ThrowIfNull(storeSettings);

        if (await _branchService.GetBranchAddressAsync(branchId, addressId) != null)
            return DeliveryAddressSource.Branch;

        if (!storeSettings.AllowHomeDelivery)
            return DeliveryAddressSource.None;

        if (await _packNameService.GetPackNameAddressAsync(packNameId, addressId) != null)
            return DeliveryAddressSource.PackName;

        var packNameCustomerId = (await _packNameService.GetPackNameByIdAsync(packNameId))?.CustomerId ?? 0;

        return packNameCustomerId > 0 && await _customerService.GetCustomerAddressAsync(packNameCustomerId, addressId) != null
            ? DeliveryAddressSource.PackNameCustomer
            : DeliveryAddressSource.None;
    }
```

Line count check: the FIND is 29 lines; the REPLACE is 48. The old method body (`var validAddress = true;` … `return validAddress;`) is gone; if it is still in the file, the replace was pasted as an add.

---

### A12 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `ShippingDataContainer`

Depends on: A1. This file takes A12–A18 (and A20 for D1), listed bottom to top. The file already has `using Nop.Plugin.CW.Core.Domain.Orders;` (line 16).

**FIND** (lines 2360–2364):

```csharp
        /// <summary>
        /// Gets or sets the shipping (exclude tax)
        /// </summary>
        public decimal ShippingExclTax { get; set; }
    }
```

**REPLACE WITH** (15 lines):

```csharp
        /// <summary>
        /// Gets or sets the shipping (exclude tax)
        /// </summary>
        public decimal ShippingExclTax { get; set; }

        /// <summary>
        /// Gets or sets where the delivery address was chosen from at checkout
        /// </summary>
        public DeliveryAddressSource DeliveryAddressSource { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the address chosen at checkout, before it is copied for the order
        /// </summary>
        public int? SourceAddressId { get; set; }
    }
```

---

### A13 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `MovePackNameShoppingCartItemsToOrderItemsAsync`: the PO number on the line

Depends on: A3, A5, A8.

**FIND** (lines 1272–1285):

```csharp
                var packNameOrderItem = new PackNameOrderItem
                {
                    OrderItemId = orderItem.Id,
                    PackNameId = sc.PackNameId,
                    PackName = sc.Name,
                    BranchId = sc.BranchId,
                    BranchCode = sc.BranchCode,
                    Branch = sc.Branch,
                    DepartmentId = sc.DepartmentId,
                    Department = sc.Department,
                    CostCenterId = sc.CostCenterId,
                    CostCenter = sc.CostCenter,
                    PackNameCustomerId = sc.PackNameCustomerId
                };
```

**REPLACE WITH** (15 lines):

```csharp
                var packNameOrderItem = new PackNameOrderItem
                {
                    OrderItemId = orderItem.Id,
                    PackNameId = sc.PackNameId,
                    PackName = sc.Name,
                    BranchId = sc.BranchId,
                    BranchCode = sc.BranchCode,
                    Branch = sc.Branch,
                    DepartmentId = sc.DepartmentId,
                    Department = sc.Department,
                    CostCenterId = sc.CostCenterId,
                    CostCenter = sc.CostCenter,
                    PackNameCustomerId = sc.PackNameCustomerId,
                    POEntry = sc.POEntry
                };
```

---

### A14 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `SavePackNameOrderDetailsAsync`: the source on the destination row

Depends on: A2, A12.

**FIND** (lines 1091–1100):

```csharp
            var orderShipping = new OrderShipping
            {
                PackNameId = shippingData.PackNameId,
                ShippingStatus = ShippingStatus.NotYetShipped,
                PickupInStore = false,
                ShippingMethod = shippingData.ShippingMethodName,
                ShippingRateComputationMethodSystemName = shippingData.ShippingRateComputationMethodSystemName,
                ShippingInclTax = shippingData.ShippingInclTax,
                ShippingExclTax = shippingData.ShippingExclTax,
            };
```

**REPLACE WITH** (12 lines):

```csharp
            var orderShipping = new OrderShipping
            {
                PackNameId = shippingData.PackNameId,
                ShippingStatus = ShippingStatus.NotYetShipped,
                PickupInStore = false,
                ShippingMethod = shippingData.ShippingMethodName,
                ShippingRateComputationMethodSystemName = shippingData.ShippingRateComputationMethodSystemName,
                ShippingInclTax = shippingData.ShippingInclTax,
                ShippingExclTax = shippingData.ShippingExclTax,
                DeliveryAddressSource = shippingData.DeliveryAddressSource,
                SourceAddressId = shippingData.SourceAddressId,
            };
```

---

### A15 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `PreparePackNamesShippingInfoAsync`: whole method

Depends on: A9, A11, A12. Two edits land in this method (the address check and the container), so it is given whole. The method has no doc comment; the FIND starts at its signature.

What changes: the `IsAddressValidForCheckoutAsync` call becomes `GetCheckoutAddressSourceAsync`; `None` throws the same `NopException` as today (a missing or zero address id also gives `None`); the container takes the source and `SourceAddressId = packNameAddressId.Value`. Everything else is as it is.

**FIND** (lines 731–789):

```csharp
    protected async Task PreparePackNamesShippingInfoAsync(PlacePackNameOrderContainer details, ProcessPaymentRequest processPaymentRequest, MultiStoreSettings storeSettings)
    {
        var packNameIds = details.PackNamesCart.Select(item => item.PackNameId).Distinct().ToList();
        var assignments = await _shippingAssignmentService.LoadAsync(details.Customer, processPaymentRequest.StoreId);

        var addressIds = packNameIds
            .Select(assignments.GetAddressId)
            .Where(id => id is > 0)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var addressMap = addressIds.Count > 0
            ? (await _addressRepository.Table.Where(a => addressIds.Contains(a.Id)).ToListAsync())
                .ToDictionary(a => a.Id)
            : new Dictionary<int, Address>();

        //There could be packnames with a different shipping address from the branch or same address from other branches
        //We need to check each packname and then group them by the address identifier and shipping method to make sure we group them even if they are from different branches.
        foreach (var packNameId in packNameIds)
        {
            var item = details.PackNamesCart.FirstOrDefault(item => item.PackNameId == packNameId);

            var branchId = item?.BranchId ?? 0;
            var store = item?.StoreName ?? string.Empty;

            var packName = await _packNameService.GetPackNameByIdAsync(packNameId) ?? throw new NopException($"No PackName could be loaded");

            //Selected shipping address
            var packNameAddressId = assignments.GetAddressId(packNameId);

            if (!packNameAddressId.HasValue || packNameAddressId.Value == 0 || !await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, packNameAddressId.Value, details.Customer, processPaymentRequest.StoreId, storeSettings))
                throw new NopException($"No Address allocated for {packName.Name}");

            var shippingAddress = addressMap.GetValueOrDefault(packNameAddressId.Value) ?? throw new NopException($"No Address allocated for {packName.Name}");

            if (!CommonHelper.IsValidEmail(shippingAddress.Email))
                throw new NopException($"Email is not valid for {packName.Name}");

            if (await _countryService.GetCountryByAddressAsync(shippingAddress) is Country shippingCountry && !shippingCountry.AllowsShipping)
                throw new NopException($"Country '{shippingCountry.Name}' is not allowed for shipping");

            //selected shipping method
            var shippingOption = assignments.GetSelectedOption(packNameId) ?? throw new NopException($"No Shipping method allocated for {packName.Name}");

            var shippingData = new ShippingDataContainer
            {
                PackNameId = packNameId,
                PackName = packName?.Name ?? string.Empty,
                Store = item.StoreName,
                ShippingAddress = shippingAddress,
                ShippingMethodName = shippingOption.Name,
                ShippingRateComputationMethodSystemName = shippingOption.ShippingRateComputationMethodSystemName,
                ShippingStatus = ShippingStatus.NotYetShipped
            };

            details.ShippingData.Add(shippingData);
        }
    }
```

**REPLACE WITH** (64 lines):

```csharp
    protected async Task PreparePackNamesShippingInfoAsync(PlacePackNameOrderContainer details, ProcessPaymentRequest processPaymentRequest, MultiStoreSettings storeSettings)
    {
        var packNameIds = details.PackNamesCart.Select(item => item.PackNameId).Distinct().ToList();
        var assignments = await _shippingAssignmentService.LoadAsync(details.Customer, processPaymentRequest.StoreId);

        var addressIds = packNameIds
            .Select(assignments.GetAddressId)
            .Where(id => id is > 0)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var addressMap = addressIds.Count > 0
            ? (await _addressRepository.Table.Where(a => addressIds.Contains(a.Id)).ToListAsync())
                .ToDictionary(a => a.Id)
            : new Dictionary<int, Address>();

        //There could be packnames with a different shipping address from the branch or same address from other branches
        //We need to check each packname and then group them by the address identifier and shipping method to make sure we group them even if they are from different branches.
        foreach (var packNameId in packNameIds)
        {
            var item = details.PackNamesCart.FirstOrDefault(item => item.PackNameId == packNameId);

            var branchId = item?.BranchId ?? 0;

            var packName = await _packNameService.GetPackNameByIdAsync(packNameId) ?? throw new NopException($"No PackName could be loaded");

            //Selected shipping address, and where the checkout offered it from
            var packNameAddressId = assignments.GetAddressId(packNameId);

            var addressSource = packNameAddressId is > 0
                ? await _shoppingCartService.GetCheckoutAddressSourceAsync(branchId, packNameId, packNameAddressId.Value, storeSettings)
                : DeliveryAddressSource.None;

            if (addressSource == DeliveryAddressSource.None)
                throw new NopException($"No Address allocated for {packName.Name}");

            var shippingAddress = addressMap.GetValueOrDefault(packNameAddressId.Value) ?? throw new NopException($"No Address allocated for {packName.Name}");

            if (!CommonHelper.IsValidEmail(shippingAddress.Email))
                throw new NopException($"Email is not valid for {packName.Name}");

            if (await _countryService.GetCountryByAddressAsync(shippingAddress) is Country shippingCountry && !shippingCountry.AllowsShipping)
                throw new NopException($"Country '{shippingCountry.Name}' is not allowed for shipping");

            //selected shipping method
            var shippingOption = assignments.GetSelectedOption(packNameId) ?? throw new NopException($"No Shipping method allocated for {packName.Name}");

            var shippingData = new ShippingDataContainer
            {
                PackNameId = packNameId,
                PackName = packName?.Name ?? string.Empty,
                Store = item.StoreName,
                ShippingAddress = shippingAddress,
                ShippingMethodName = shippingOption.Name,
                ShippingRateComputationMethodSystemName = shippingOption.ShippingRateComputationMethodSystemName,
                ShippingStatus = ShippingStatus.NotYetShipped,
                DeliveryAddressSource = addressSource,
                SourceAddressId = packNameAddressId.Value
            };

            details.ShippingData.Add(shippingData);
        }
    }
```

---

### A16 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `SaveReturnOrderDetailsAsync`: the replacement's destination row (**only if D1 is agreed**; otherwise A16-alt)

Depends on: A2. The replacement's row takes the source of the returned item's packname's row on the original order (none → `None` / null). `originalOrder` (line 628) is already loaded at the top of this method and was not used until now.

**FIND** (lines 698–715):

```csharp
        var destinationPackName = await _cwOrderService.GetPackNameOrderItemAsync(returnRequestItem.ReturnedOrderItemId);

        if (destinationPackName != null)
        {
            await _cwOrderService.InsertOrderShippingAsync(new OrderShipping
            {
                OrderId = order.Id,
                PackNameId = destinationPackName.PackNameId,
                ShippingStatus = details.ShippingStatus,
                PickupInStore = details.PickupInStore,
                PickupAddressId = pickupAddressId,
                ShippingAddressId = shippingAddressId,
                ShippingMethod = details.ShippingMethodName,
                ShippingRateComputationMethodSystemName = details.ShippingRateComputationMethodSystemName,
                ShippingInclTax = details.OrderShippingTotalInclTax,
                ShippingExclTax = details.OrderShippingTotalExclTax,
            });
        }
```

**REPLACE WITH** (27 lines):

```csharp
        var destinationPackName = await _cwOrderService.GetPackNameOrderItemAsync(returnRequestItem.ReturnedOrderItemId);

        if (destinationPackName != null)
        {
            //The replacement goes to the destination the returned item's packname had on the original order, so it
            //keeps where that destination's address was chosen from
            var originalDestination = (await _cwOrderService.GetOrderShippingAsync(originalOrder.Id))
                .FirstOrDefault(row => row.PackNameId == destinationPackName.PackNameId);

            await _cwOrderService.InsertOrderShippingAsync(new OrderShipping
            {
                OrderId = order.Id,
                PackNameId = destinationPackName.PackNameId,
                ShippingStatus = details.ShippingStatus,
                PickupInStore = details.PickupInStore,
                PickupAddressId = pickupAddressId,
                ShippingAddressId = shippingAddressId,
                ShippingMethod = details.ShippingMethodName,
                ShippingRateComputationMethodSystemName = details.ShippingRateComputationMethodSystemName,
                ShippingInclTax = details.OrderShippingTotalInclTax,
                ShippingExclTax = details.OrderShippingTotalExclTax,
                DeliveryAddressSource = shippingAddressId.HasValue
                    ? originalDestination?.DeliveryAddressSource ?? DeliveryAddressSource.None
                    : DeliveryAddressSource.None,
                SourceAddressId = shippingAddressId.HasValue ? originalDestination?.SourceAddressId : null,
            });
        }
```

#### A16-alt — only if D1 is declined (apply instead of A16)

Nothing to change: the replacement's row is left at `None` / null (the entity's defaults), because without D1 its address is the original order's first destination, not necessarily the one whose source the packname's row recorded. Skip A16 and go to A17.

---

### A17 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `BuildReturnOrderPackNameCartAsync`: the PO number on the replacement's cart line

Depends on: A3, A5. The only place in code that builds a `PackNameShoppingCartItem` in memory; nothing reads its `POEntry` today (the replacement's order line is A18), it is carried so the projection matches the view.

**FIND** (lines 606–608):

```csharp
            CostCenterId = sourcePackName.CostCenterId,
            CostCenter = sourcePackName.CostCenter,
        }).ToList();
```

**REPLACE WITH** (4 lines):

```csharp
            CostCenterId = sourcePackName.CostCenterId,
            CostCenter = sourcePackName.CostCenter,
            POEntry = sourcePackName.POEntry,
        }).ToList();
```

---

### A18 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `MoveShoppingCartItemsToOrderItemsAsync`: the PO number on the replacement's line

Depends on: A3. This is the exchange replacement's line (the method takes the `ReturnRequestItem`), not `SaveReturnOrderDetailsAsync`. The PO number is the returned line's snapshot, not the packname's current one: the replacement belongs to the original order's purchase.

**FIND** (lines 530–543):

```csharp
                await _cwOrderService.InsertPackNameOrderItemAsync(new PackNameOrderItem
                {
                    OrderItemId = orderItem.Id,
                    PackNameId = sourcePackName.PackNameId,
                    PackName = sourcePackName.PackName,
                    BranchId = sourcePackName.BranchId,
                    BranchCode = sourcePackName.BranchCode,
                    Branch = sourcePackName.Branch,
                    DepartmentId = sourcePackName.DepartmentId,
                    Department = sourcePackName.Department,
                    CostCenterId = sourcePackName.CostCenterId,
                    CostCenter = sourcePackName.CostCenter,
                    PackNameCustomerId = sourcePackName.PackNameCustomerId
                });
```

**REPLACE WITH** (15 lines):

```csharp
                await _cwOrderService.InsertPackNameOrderItemAsync(new PackNameOrderItem
                {
                    OrderItemId = orderItem.Id,
                    PackNameId = sourcePackName.PackNameId,
                    PackName = sourcePackName.PackName,
                    BranchId = sourcePackName.BranchId,
                    BranchCode = sourcePackName.BranchCode,
                    Branch = sourcePackName.Branch,
                    DepartmentId = sourcePackName.DepartmentId,
                    Department = sourcePackName.Department,
                    CostCenterId = sourcePackName.CostCenterId,
                    CostCenter = sourcePackName.CostCenter,
                    PackNameCustomerId = sourcePackName.PackNameCustomerId,
                    POEntry = sourcePackName.POEntry
                });
```

---

### A19 — `Plugins/Nop.Plugin.CW.Core/plugin.json`

Depends on: everything above. The `DATA` version makes the next start run the plugin update: the migration (A7) first (`UpdatePluginsAsync` → `InsertPluginData(…, Update)`), then `UpdateAsync` → `UpdateDatabaseScriptsAsync`, which recreates the cart view (A8).

**FIND** (lines 5–5):

```json
  "Version": "2026_11_25_DATA_0.5",
```

**REPLACE WITH** (1 lines):

```json
  "Version": "2026_12_01_DATA_0.6",
```

---

### A20 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` — `PrepareReturnOrderDetails`: the replacement ships to the packname's destination (**only if D1 is agreed**)

Depends on: nothing of part A (it sits above every other change in the file, so its lines are as in the file before part A). The `else` branch is today's code, unchanged, one level deeper.

**FIND** (lines 345–372):

```csharp
        //shipping info
        if (await _shoppingCartService.ShoppingCartRequiresShippingAsync(details.Cart))
        {
            var pickupPoint = await _genericAttributeService.GetAttributeAsync<PickupPoint>(details.Customer,
                    NopCustomerDefaults.SelectedPickupPointAttribute, storeId);

            // If Pickup is allowed and the original order is set to it
            if (_shippingSettings.AllowPickupInStore && pickupPoint != null)
            {
                // Take the Pickup info from the Order from which this Return Request derivates
                details.PickupInStore = true;
                if (originalOrder.PickupAddressId.HasValue && await _addressService.GetAddressByIdAsync(originalOrder.PickupAddressId.Value) is Address pickupAddress)
                    details.PickupAddress = _addressService.CloneAddress(pickupAddress);
            }
            else
            {
                // If no Pickup options we take the Shipping address from the original order
                if (originalOrder.ShippingAddressId.HasValue && await _addressService.GetAddressByIdAsync(originalOrder.ShippingAddressId.Value) is Address shippingAddress)
                    details.ShippingAddress = _addressService.CloneAddress(shippingAddress);
            }

            details.ShippingMethodName = originalOrder.ShippingMethod;
            details.ShippingRateComputationMethodSystemName = originalOrder.ShippingRateComputationMethodSystemName;

            details.ShippingStatus = ShippingStatus.NotYetShipped;
        }
        else
            details.ShippingStatus = ShippingStatus.ShippingNotRequired;
```

**REPLACE WITH** (54 lines):

```csharp
        //shipping info
        if (await _shoppingCartService.ShoppingCartRequiresShippingAsync(details.Cart))
        {
            //A packname order ships each packname to its own destination; the order's own address is the first
            //destination's and its shipping method is every destination's joined. The replacement goes where the
            //returned item's packname was sent.
            var returnedPackName = await _cwOrderService.GetPackNameOrderItemAsync(returnRequestItem.ReturnedOrderItemId);
            var destination = returnedPackName == null
                ? null
                : (await _cwOrderService.GetOrderShippingAsync(originalOrder.Id)).FirstOrDefault(row => row.PackNameId == returnedPackName.PackNameId);

            if (destination != null)
            {
                details.PickupInStore = destination.PickupInStore;

                if (destination.PickupInStore)
                {
                    if (destination.PickupAddressId.HasValue && await _addressService.GetAddressByIdAsync(destination.PickupAddressId.Value) is Address destinationPickupAddress)
                        details.PickupAddress = _addressService.CloneAddress(destinationPickupAddress);
                }
                else if (destination.ShippingAddressId.HasValue && await _addressService.GetAddressByIdAsync(destination.ShippingAddressId.Value) is Address destinationShippingAddress)
                    details.ShippingAddress = _addressService.CloneAddress(destinationShippingAddress);

                details.ShippingMethodName = destination.ShippingMethod;
                details.ShippingRateComputationMethodSystemName = destination.ShippingRateComputationMethodSystemName;
            }
            else
            {
                var pickupPoint = await _genericAttributeService.GetAttributeAsync<PickupPoint>(details.Customer,
                        NopCustomerDefaults.SelectedPickupPointAttribute, storeId);

                // If Pickup is allowed and the original order is set to it
                if (_shippingSettings.AllowPickupInStore && pickupPoint != null)
                {
                    // Take the Pickup info from the Order from which this Return Request derivates
                    details.PickupInStore = true;
                    if (originalOrder.PickupAddressId.HasValue && await _addressService.GetAddressByIdAsync(originalOrder.PickupAddressId.Value) is Address pickupAddress)
                        details.PickupAddress = _addressService.CloneAddress(pickupAddress);
                }
                else
                {
                    // If no Pickup options we take the Shipping address from the original order
                    if (originalOrder.ShippingAddressId.HasValue && await _addressService.GetAddressByIdAsync(originalOrder.ShippingAddressId.Value) is Address shippingAddress)
                        details.ShippingAddress = _addressService.CloneAddress(shippingAddress);
                }

                details.ShippingMethodName = originalOrder.ShippingMethod;
                details.ShippingRateComputationMethodSystemName = originalOrder.ShippingRateComputationMethodSystemName;
            }

            details.ShippingStatus = ShippingStatus.NotYetShipped;
        }
        else
            details.ShippingStatus = ShippingStatus.ShippingNotRequired;
```

After A20, `SaveReturnOrderDetailsAsync` (A16) writes the address `details.ShippingAddress` now holds, and the destination row's source (A16) describes that same destination.

---

---

# Part B — Odoo plugin

### Files touched

| File | Changes |
|---|---|
| `OdooConstants.cs` | B1 |
| `Domain/OdooSettings.cs` | B2 |
| `Infrastructure/OdooLocaleResources.cs` | B3 |
| `Models/ConfigurationModel.cs` | B4 |
| `Controllers/OdooAdminController.cs` | B5 |
| `Views/OdooAdmin/Configure.cshtml` | B6 |
| `Models/Responses/OdooProductResponse.cs` | B7 |
| `Models/Responses/OdooPartnerResponse.cs` | B8 |
| `Services/IOdooApiService.cs` | B9 |
| `Services/OdooApiService.cs` | B10 |
| `Services/PrintNameRequirement.cs` (new) | B11 |
| `Services/ProductSyncService.cs` | B12 |
| `Services/IBranchSyncService.cs` | B13 |
| `Services/BranchSyncService.cs` | B14 |
| `Services/OrderSyncService.cs` | B15, B16 |
| `plugin.json` | B17 |

All paths below are under `C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\`.

**Labels.** *FIND (lines X–Y) / REPLACE WITH*: the FIND text is in the file today at those lines, counted when that
change is reached; replace it whole. *ADD (new file) — WHOLE FILE*: create the file with exactly this content. When a
file takes several blocks they are listed bottom to top; apply them in the order given and no block moves the lines of
the next. Every FIND starts and ends on a whole line.

**Build.** The solution does not build between B9 and B14 (B9 changes `GetDeliveryAddressesAsync`, B14 calls the new
form). Apply B1–B17, then build once. B16 also needs the test
change in §3, item 2 (Claude makes it in `Tests/CW.Tests`).

---

### B-1 Print name in the product sync

#### B1. Constant for the eStore address type field

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\OdooConstants.cs`

Depends on: nothing. (B8, B10 and B14 use it; it sits here so the field's name is written once.)

FIND (lines 35–41)

```csharp
    /// <summary>
    /// Generic attribute on a product whose Odoo template has exactly one variant: that variant's
    /// <c>product.product</c> id, which an order line needs. A product with variants keeps the id on each
    /// combination instead.
    /// </summary>
    public const string ProductVariantIdAttribute = "Odoo.ProductVariantId";
}
```

REPLACE WITH (14 lines)

```csharp
    /// <summary>
    /// Generic attribute on a product whose Odoo template has exactly one variant: that variant's
    /// <c>product.product</c> id, which an order line needs. A product with variants keeps the id on each
    /// combination instead.
    /// </summary>
    public const string ProductVariantIdAttribute = "Odoo.ProductVariantId";

    /// <summary>
    /// The <c>res.partner</c> field the eStore sets on a contact it made as one of its own delivery addresses (a
    /// packname's, an extra or a customer's). Such a contact is never a branch. Not every Odoo has the field, so it is
    /// read only after checking that it exists.
    /// </summary>
    public const string PartnerAddressTypeField = "estore_address_type";
}
```

#### B2. The print-name setting

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Domain\OdooSettings.cs`

Depends on: nothing. A database without the setting row reads 0, so nothing changes until it is saved.

FIND (lines 43–47)

```csharp
    /// <summary>
    /// Internal reference (<c>default_code</c>) of the Odoo service product used for exchange fee lines.
    /// </summary>
    public string ExchangeFeeProductCode { get; set; } = string.Empty;
}
```

REPLACE WITH (12 lines)

```csharp
    /// <summary>
    /// Internal reference (<c>default_code</c>) of the Odoo service product used for exchange fee lines.
    /// </summary>
    public string ExchangeFeeProductCode { get; set; } = string.Empty;

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option (<c>product.template.estore_print_name</c>):
    /// the product sync gives a product a text box mapping of it, required or not, or removes it. 0 = print names are
    /// not synced.
    /// </summary>
    public int PrintNameProductAttributeId { get; set; }
}
```

#### B3. Resources of the new field

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Infrastructure\OdooLocaleResources.cs`

Depends on: nothing. Installed by the DATA update of B17 (`OdooIntegrationPlugin.UpdateAsync` already reinstalls
`OdooLocaleResources.All` when the version contains `DATA`).

FIND (lines 41–42)

```csharp
        [$"{Prefix}.Fields.ExchangeFeeProductCode"] = "Odoo exchange fee product",
        [$"{Prefix}.Fields.ExchangeFeeProductCode.Hint"] = "Internal reference of the Odoo service product used for exchange fee lines.",
```

REPLACE WITH (5 lines)

```csharp
        [$"{Prefix}.Fields.ExchangeFeeProductCode"] = "Odoo exchange fee product",
        [$"{Prefix}.Fields.ExchangeFeeProductCode.Hint"] = "Internal reference of the Odoo service product used for exchange fee lines.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.None"] = "None (print names not synced)",
```

The quotes around *Print Name* in the hint are straight double quotes escaped with a backslash (`\"`), as C# needs
inside a string literal.

#### B4. The Configure page model

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Models\ConfigurationModel.cs`

Depends on: nothing. Two blocks, bottom to top.

**B4a.** FIND (lines 59–64)

```csharp
    /// <summary>
    /// Internal reference of the Odoo service product used for exchange fee lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ExchangeFeeProductCode")]
    public string ExchangeFeeProductCode { get; init; }
}
```

REPLACE WITH (17 lines)

```csharp
    /// <summary>
    /// Internal reference of the Odoo service product used for exchange fee lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ExchangeFeeProductCode")]
    public string ExchangeFeeProductCode { get; init; }

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.PrintNameProductAttributeId")]
    public int PrintNameProductAttributeId { get; init; }

    /// <summary>
    /// The product attributes to choose from, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableProductAttributes { get; set; } = new List<SelectListItem>();
}
```

**B4b.** FIND (lines 1–3)

```csharp
using System.ComponentModel.DataAnnotations;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;
```

REPLACE WITH (4 lines)

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;
```

#### B5. The Configure actions

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Controllers\OdooAdminController.cs`

Depends on: B2, B4. Four blocks, bottom to top. `IProductAttributeService` is nop's (registered by nop); nothing to
register.

**B5a.** The save also stores the attribute, and a refused post shows the dropdown again (without the list, the next
save would post nothing and switch print names off). REPLACE the `Configure(ConfigurationModel)` action.

FIND (lines 207–235)

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        if (!ModelState.IsValid)
            return PluginView("Configure", model);

        var settings = await _settingService.LoadSettingAsync<OdooSettings>();

        settings.OdooUrl = model.OdooUrl.TrimEnd('/');
        settings.DatabaseName = model.DatabaseName.Trim();
        settings.Username = model.Username.Trim();

        // Only overwrite the stored API key if the user supplied a new one
        if (!string.IsNullOrWhiteSpace(model.ApiKey))
            settings.ApiKey = model.ApiKey.Trim();

        settings.DeliveryProductCode = model.DeliveryProductCode?.Trim() ?? string.Empty;
        settings.ExchangeFeeProductCode = model.ExchangeFeeProductCode?.Trim() ?? string.Empty;

        // StoreId = 0 → global setting (not store-scoped)
        await _settingService.SaveSettingAsync(settings, storeId: 0);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }
```

REPLACE WITH (34 lines)

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        if (!ModelState.IsValid)
        {
            // The attribute list is not posted back; without it the dropdown would come back empty
            model.AvailableProductAttributes = await PrepareAvailableProductAttributesAsync();
            return PluginView("Configure", model);
        }

        var settings = await _settingService.LoadSettingAsync<OdooSettings>();

        settings.OdooUrl = model.OdooUrl.TrimEnd('/');
        settings.DatabaseName = model.DatabaseName.Trim();
        settings.Username = model.Username.Trim();

        // Only overwrite the stored API key if the user supplied a new one
        if (!string.IsNullOrWhiteSpace(model.ApiKey))
            settings.ApiKey = model.ApiKey.Trim();

        settings.DeliveryProductCode = model.DeliveryProductCode?.Trim() ?? string.Empty;
        settings.ExchangeFeeProductCode = model.ExchangeFeeProductCode?.Trim() ?? string.Empty;
        settings.PrintNameProductAttributeId = Math.Max(model.PrintNameProductAttributeId, 0);

        // StoreId = 0 → global setting (not store-scoped)
        await _settingService.SaveSettingAsync(settings, storeId: 0);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }
```

**B5b.** REPLACE `PrepareConfigurationModelAsync`, and ADD `PrepareAvailableProductAttributesAsync` above it (two
methods in the block).

FIND (lines 94–110)

```csharp
    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
    /// goes to the view.
    /// </summary>
    protected async Task<ConfigurationModel> PrepareConfigurationModelAsync(OdooSettings settings) => new()
    {
        OdooUrl = settings.OdooUrl,
        DatabaseName = settings.DatabaseName,
        Username = settings.Username,
        ApiKey = string.Empty,
        HasApiKey = !string.IsNullOrWhiteSpace(settings.ApiKey),
        LastSyncDateTime = settings.LastSyncDateTime.HasValue
            ? await _dateTimeHelper.ConvertToUserTimeAsync(settings.LastSyncDateTime.Value, DateTimeKind.Utc)
            : null,
        DeliveryProductCode = settings.DeliveryProductCode,
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode
    };
```

REPLACE WITH (39 lines)

```csharp
    /// <summary>
    /// The product attributes the print-name setting can name, "None" (0) first.
    /// </summary>
    protected async Task<IList<SelectListItem>> PrepareAvailableProductAttributesAsync()
    {
        var items = new List<SelectListItem>
        {
            new()
            {
                Text = await _localizationService.GetResourceAsync("Integration.Odoo.Fields.PrintNameProductAttributeId.None"),
                Value = "0"
            }
        };

        foreach (var productAttribute in await _productAttributeService.GetAllProductAttributesAsync())
            items.Add(new SelectListItem { Text = productAttribute.Name, Value = productAttribute.Id.ToString() });

        return items;
    }

    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
    /// goes to the view.
    /// </summary>
    protected async Task<ConfigurationModel> PrepareConfigurationModelAsync(OdooSettings settings) => new()
    {
        OdooUrl = settings.OdooUrl,
        DatabaseName = settings.DatabaseName,
        Username = settings.Username,
        ApiKey = string.Empty,
        HasApiKey = !string.IsNullOrWhiteSpace(settings.ApiKey),
        LastSyncDateTime = settings.LastSyncDateTime.HasValue
            ? await _dateTimeHelper.ConvertToUserTimeAsync(settings.LastSyncDateTime.Value, DateTimeKind.Utc)
            : null,
        DeliveryProductCode = settings.DeliveryProductCode,
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
        AvailableProductAttributes = await PrepareAvailableProductAttributesAsync()
    };
```

**B5c.** REPLACE the Fields and Ctor regions (one field, one parameter, one assignment added).

FIND (lines 38–74)

```csharp
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly IOdooApiService _odooApiService;
    protected readonly IOdooSyncQueue _syncQueue;
    protected readonly IOdooLogService _odooLogService;
    protected readonly IDateTimeHelper _dateTimeHelper;
    protected readonly IOrderSyncService _orderSyncService;
    protected readonly IStoreService _storeService;

    #endregion

    #region Ctor

    public OdooAdminController(
        ISettingService settingService,
        ILocalizationService localizationService,
        INotificationService notificationService,
        IOdooApiService odooApiService,
        IOdooSyncQueue syncQueue,
        IOdooLogService odooLogService,
        IDateTimeHelper dateTimeHelper,
        IOrderSyncService orderSyncService,
        IStoreService storeService)
    {
        _settingService = settingService;
        _localizationService = localizationService;
        _notificationService = notificationService;
        _odooApiService = odooApiService;
        _syncQueue = syncQueue;
        _odooLogService = odooLogService;
        _dateTimeHelper = dateTimeHelper;
        _orderSyncService = orderSyncService;
        _storeService = storeService;
    }
```

REPLACE WITH (40 lines)

```csharp
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly IOdooApiService _odooApiService;
    protected readonly IOdooSyncQueue _syncQueue;
    protected readonly IOdooLogService _odooLogService;
    protected readonly IDateTimeHelper _dateTimeHelper;
    protected readonly IOrderSyncService _orderSyncService;
    protected readonly IStoreService _storeService;
    protected readonly IProductAttributeService _productAttributeService;

    #endregion

    #region Ctor

    public OdooAdminController(
        ISettingService settingService,
        ILocalizationService localizationService,
        INotificationService notificationService,
        IOdooApiService odooApiService,
        IOdooSyncQueue syncQueue,
        IOdooLogService odooLogService,
        IDateTimeHelper dateTimeHelper,
        IOrderSyncService orderSyncService,
        IStoreService storeService,
        IProductAttributeService productAttributeService)
    {
        _settingService = settingService;
        _localizationService = localizationService;
        _notificationService = notificationService;
        _odooApiService = odooApiService;
        _syncQueue = syncQueue;
        _odooLogService = odooLogService;
        _dateTimeHelper = dateTimeHelper;
        _orderSyncService = orderSyncService;
        _storeService = storeService;
        _productAttributeService = productAttributeService;
    }
```

**B5d.** FIND (lines 9–10)

```csharp
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Configuration;
```

REPLACE WITH (3 lines)

```csharp
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Catalog;
using Nop.Services.Configuration;
```

#### B6. The Configure page: a "Products from Odoo" card

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Views\OdooAdmin\Configure.cshtml`

Depends on: B4. The view is already in the `.csproj` (copied always); no project change.

FIND (lines 119–126)

```cshtml
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>
                        </div>
                    </nop-card>

                    @if (!string.IsNullOrEmpty(Model.ConnectionStatus))
```

REPLACE WITH (26 lines)

```cshtml
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>
                        </div>
                    </nop-card>

                    <nop-card asp-name="odoo-product-settings" asp-icon="fas fa-tags" asp-title="Products from Odoo" asp-hide-block-attribute-name="OdooSettingsPage.HideProductSettingsBlock" asp-hide="false" asp-advanced="false">
                        <div class="card-body">
                            <p>
                                The product sync gives each product the print name option Odoo sets on it: a text box for the name to print, optional or required, or none.
                            </p>
                            <hr />

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="PrintNameProductAttributeId" />
                                </div>
                                <div class="col-md-9">
                                    <nop-select asp-for="PrintNameProductAttributeId" asp-items="Model.AvailableProductAttributes" />
                                </div>
                            </div>
                        </div>
                    </nop-card>

                    @if (!string.IsNullOrEmpty(Model.ConnectionStatus))
```

#### B7. Read `estore_print_name` into the product response

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Models\Responses\OdooProductResponse.cs`

Depends on: nothing. Odoo sends a selection as its key, or `false` when empty: `StringOrFalseJsonConverter` reads
`false` as null (and a JSON `null` never reaches a converter for a string).

Line 618 holds a literal em dash character (U+2014) in "Change counter — used", as the file has it; the block keeps
it.

FIND (lines 618–621)

```csharp
    /// <summary>Change counter — used for incremental sync (stored per product as a generic attribute).</summary>
    [JsonPropertyName("estore_sync_revision")]
    public int SyncRevision { get; set; }
}
```

REPLACE WITH (12 lines)

```csharp
    /// <summary>Change counter — used for incremental sync (stored per product as a generic attribute).</summary>
    [JsonPropertyName("estore_sync_revision")]
    public int SyncRevision { get; set; }

    /// <summary>
    /// Whether the customer can type a name to print: <c>none</c>, <c>optional</c> or <c>required</c>; null when Odoo
    /// sends it empty.
    /// </summary>
    [JsonPropertyName("estore_print_name")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string PrintName { get; set; }
}
```

---

### B-2 The branch sync skips eStore delivery addresses

#### B8. Read `estore_address_type` into the partner response

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Models\Responses\OdooPartnerResponse.cs`

Depends on: B1 (`OdooConstants` is in the enclosing namespace, no `using` needed).

FIND (lines 86–91)

```csharp
    [JsonPropertyName("is_company")]
    public bool IsCompany { get; set; }

    [JsonPropertyName("properties")]
    public List<OdooPartnerProperty> Properties { get; set; } = new();
}
```

REPLACE WITH (15 lines)

```csharp
    [JsonPropertyName("is_company")]
    public bool IsCompany { get; set; }

    [JsonPropertyName("properties")]
    public List<OdooPartnerProperty> Properties { get; set; } = new();

    /// <summary>
    /// The eStore address type (<c>branch_extra</c>, <c>packname</c>, …) of a contact the eStore made as one of its own
    /// delivery addresses; null for any other contact, and when the field was not read (Odoo sends <c>false</c> when
    /// it is empty).
    /// </summary>
    [JsonPropertyName(OdooConstants.PartnerAddressTypeField)]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string AddressType { get; set; }
}
```

The `…` in the summary is a literal horizontal ellipsis character (U+2026), not three dots; either works.

#### B9. `HasFieldAsync`, and the address type on `GetDeliveryAddressesAsync`

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\IOdooApiService.cs`

Depends on: nothing. Two blocks, bottom to top. The only caller of `GetDeliveryAddressesAsync` is
`BranchSyncService` (B14); no test or fake implements the interface (the tests use `Mock<IOdooApiService>`).

**B9a.** REPLACE the `GetDeliveryAddressesAsync` declaration.

FIND (lines 61–67)

```csharp
    /// <summary>
    /// Retrieves all child partners of a given parent company that have type = "delivery".
    /// These map to nopCommerce Branches.
    /// </summary>
    /// <param name="parentPartnerId">The Odoo res.partner ID of the parent company.</param>
    /// <returns>List of delivery address partners.</returns>
    Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId);
```

REPLACE WITH (9 lines)

```csharp
    /// <summary>
    /// Retrieves all child partners of a given parent company that have type = "delivery".
    /// These map to nopCommerce Branches, except the ones the eStore marked as its own delivery addresses.
    /// </summary>
    /// <param name="parentPartnerId">The Odoo res.partner ID of the parent company.</param>
    /// <param name="readAddressType">Whether to read the eStore address type (<see cref="OdooPartnerResponse.AddressType"/>):
    /// only when <see cref="HasFieldAsync"/> found the field, since Odoo refuses a request naming a field it does not have.</param>
    /// <returns>List of delivery address partners.</returns>
    Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType);
```

**B9b.** ADD `HasFieldAsync` after `CheckAccessAsync`.

FIND (lines 24–29)

```csharp
    /// <summary>
    /// Checks what the saved API user may do, which of the fields the plugin names exist, and that the configured
    /// product codes find a product. Read-only: nothing is created or changed in Odoo. It covers the rights on each
    /// model, not the record rules that may hide single records.
    /// </summary>
    Task<IList<OdooAccessCheck>> CheckAccessAsync();
```

REPLACE WITH (13 lines)

```csharp
    /// <summary>
    /// Checks what the saved API user may do, which of the fields the plugin names exist, and that the configured
    /// product codes find a product. Read-only: nothing is created or changed in Odoo. It covers the rights on each
    /// model, not the record rules that may hide single records.
    /// </summary>
    Task<IList<OdooAccessCheck>> CheckAccessAsync();

    /// <summary>
    /// Whether an Odoo model has a field the API user can see (<c>fields_get</c>). Read-only.
    /// </summary>
    /// <param name="model">The Odoo model, e.g. <c>res.partner</c>.</param>
    /// <param name="field">The field's technical name.</param>
    Task<bool> HasFieldAsync(string model, string field);
```

#### B10. The API service

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\OdooApiService.cs`

Depends on: B1, B9. Four blocks, bottom to top. B10c and B10d are B-1's (print name); B10a and B10b are B-2's. They
are in one step because they are one file.

**B10a.** ADD `HasFieldAsync` at the end of the *Access check* region. `fields_get` with `allfields` answers only the
fields that exist; the call shape is `CheckModelAsync`'s, and an Odoo error (HTTP) throws `OdooApiException`.

FIND (lines 1016–1021)

```csharp
        checks.Add(await CheckProductCodeAsync("Exchange fee product", _settings.ExchangeFeeProductCode));

        return checks;
    }

    #endregion
```

REPLACE WITH (15 lines)

```csharp
        checks.Add(await CheckProductCodeAsync("Exchange fee product", _settings.ExchangeFeeProductCode));

        return checks;
    }

    /// <inheritdoc/>
    public async Task<bool> HasFieldAsync(string model, string field)
    {
        var existing = await CallAsync<JsonElement>(model, "fields_get",
            new { allfields = new[] { field }, attributes = new[] { "type" } });

        return MissingFields(new[] { field }, existing).Count == 0;
    }

    #endregion
```

**B10b.** The *Run Diagnostics* check of the eStore product fields names `estore_print_name` too.

FIND (lines 935–936)

```csharp
        ("product.template (eStore fields)", "product.template", new[] { "read" },
            new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_style_code" }),
```

REPLACE WITH (2 lines)

```csharp
        ("product.template (eStore fields)", "product.template", new[] { "read" },
            new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_style_code", "estore_print_name" }),
```

**B10c.** REPLACE `GetDeliveryAddressesAsync` (new parameter; the field list is built per call, `PartnerFields` is
unchanged for the other callers).

FIND (lines 601–639)

```csharp
    /// <inheritdoc/>
    public async Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId)
    {
        try
        {
            var endpoint = $"{_settings.OdooUrl}/json/2/res.partner/search_read";

            var bodyObj = new
            {
                domain = new object[]
                {
                    new object[] { "parent_id", "in", parentPartnerId },
                    new object[] { "type", "=", "delivery" },
                    // Include archived addresses so their branches can be deactivated in NOP.
                    new object[] { "active", "in", new[] { true, false } }
                },
                fields = PartnerFields
            };

            var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);
            var response = await SendRequestAsync(endpoint, json);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

            return JsonSerializer.Deserialize<List<OdooPartnerResponse>>(content, _jsonOptions)
                ?? new List<OdooPartnerResponse>();
        }
        catch (OdooApiException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching delivery addresses for Odoo partner {PartnerId}", parentPartnerId);
            throw new OdooApiException($"Failed to fetch delivery addresses for partner {parentPartnerId}", ex);
        }
    }
```

REPLACE WITH (43 lines)

```csharp
    /// <inheritdoc/>
    public async Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType)
    {
        try
        {
            var endpoint = $"{_settings.OdooUrl}/json/2/res.partner/search_read";

            var bodyObj = new
            {
                domain = new object[]
                {
                    new object[] { "parent_id", "in", parentPartnerId },
                    new object[] { "type", "=", "delivery" },
                    // Include archived addresses so their branches can be deactivated in NOP.
                    new object[] { "active", "in", new[] { true, false } }
                },
                // Odoo refuses the whole request when a field does not exist, so the address type is named only
                // when the caller found it.
                fields = readAddressType
                    ? PartnerFields.Append(OdooConstants.PartnerAddressTypeField).ToArray()
                    : PartnerFields
            };

            var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);
            var response = await SendRequestAsync(endpoint, json);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

            return JsonSerializer.Deserialize<List<OdooPartnerResponse>>(content, _jsonOptions)
                ?? new List<OdooPartnerResponse>();
        }
        catch (OdooApiException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching delivery addresses for Odoo partner {PartnerId}", parentPartnerId);
            throw new OdooApiException($"Failed to fetch delivery addresses for partner {parentPartnerId}", ex);
        }
    }
```

**B10d.** The product fetch reads `estore_print_name`.

FIND (lines 292–294)

```csharp
        var fields = CoreProductFields
            .Concat(new[] { "estore_ids", "estore_department_ids", "estore_sync_revision" })
            .ToArray();
```

REPLACE WITH (3 lines)

```csharp
        var fields = CoreProductFields
            .Concat(new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_print_name" })
            .ToArray();
```

#### B11. The print-name requirement

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\PrintNameRequirement.cs`

Depends on: nothing. A `.cs` file needs no `.csproj` entry (SDK project).

ADD (new file) — WHOLE FILE (17 lines)

```csharp
namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// What Odoo's <c>product.template.estore_print_name</c> asks of a product: whether the customer can, or must, type a
/// name to print.
/// </summary>
internal enum PrintNameRequirement
{
    /// <summary>No print name: the product has no mapping of the print-name attribute.</summary>
    None,

    /// <summary>The customer may type a name to print.</summary>
    Optional,

    /// <summary>The customer must type a name to print.</summary>
    Required
}
```

#### B12. The product sync

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\ProductSyncService.cs`

Depends on: B2, B7, B11. Six blocks, bottom to top.

How the setting reaches a run: nop registers every `ISettings` class as **scoped**, loaded from `ISettingService` when
the scope first asks for it (`Presentation/Nop.Web.Framework/Infrastructure/NopStartup.cs` lines 274–282). Each queued
sync runs in its own scope (`OdooSyncBackgroundService.ProcessRequestAsync` line 61), and the Configure save calls
`ClearCacheAsync`, so the next run reads the saved value. `OdooApiService` already takes `OdooSettings` the same way.
The run reads it once into `_printNameAttributeId` (B12a) and checks the attribute still exists, so a deleted
attribute gives one warning per run instead of one per product.

**B12a.** Per-run check of the attribute, in `SyncOdooProductsAsync`.

FIND (lines 1525–1527)

```csharp
        _productIdByOdooLink = await LoadOdooLinkedProductsAsync();

        // Every Odoo template the run looks at is counted exactly once (see SyncTally).
```

REPLACE WITH (13 lines)

```csharp
        _productIdByOdooLink = await LoadOdooLinkedProductsAsync();

        // The print-name attribute, checked once per run: one deleted from nop since it was chosen syncs nothing.
        _printNameAttributeId = _settings.PrintNameProductAttributeId;
        if (_printNameAttributeId > 0 && await _productAttributeService.GetProductAttributeByIdAsync(_printNameAttributeId) == null)
        {
            await _odooLog.WarningAsync(
                $"The print name attribute set on the Odoo Settings page (ID {_printNameAttributeId}) no longer exists in nop. Print names are not synced in this run.",
                logEventId, entityType: "ProductSync");
            _printNameAttributeId = 0;
        }

        // Every Odoo template the run looks at is counted exactly once (see SyncTally).
```

**B12b.** ADD a *Print name sync* region between *Attribute and variant sync* and *Variant sync*: the parse helper
(`internal static`, for the unit tests) and the step.

Decisions in this block:

- A mapping of the chosen attribute that is **not a text box** is left alone with a warning, on every path, `none`
  included. An admin who picks an attribute the variant sync also maps (say *Size*) must not have its mapping, values
  and combinations deleted by a `none`.
- The new mapping goes after the product's existing mappings (`DisplayOrder` = highest + 1).
- An unknown value logs a warning and is treated as `none` (the decided design).
- The step returns `(Succeeded, Changed)`: `Succeeded` feeds the "mark synced" decision on create and update; `Changed`
  turns an unchanged product into Updated on the skipped path, so the run's totals show the change.

FIND (lines 1098–1104)

```csharp
        await _specificationAttributeService.InsertSpecificationAttributeOptionAsync(nopValue);
        return nopValue;
    }

    #endregion

    #region Variant sync
```

REPLACE WITH (109 lines)

```csharp
        await _specificationAttributeService.InsertSpecificationAttributeOptionAsync(nopValue);
        return nopValue;
    }

    #endregion

    #region Print name sync

    /// <summary>
    /// What Odoo's <c>estore_print_name</c> asks of a product. Empty (Odoo sends <c>false</c>) is none; a value this
    /// code does not know is null, which the caller logs and treats as none.
    /// </summary>
    internal static PrintNameRequirement? ParsePrintNameRequirement(string value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            null or "" or "none" => PrintNameRequirement.None,
            "optional" => PrintNameRequirement.Optional,
            "required" => PrintNameRequirement.Required,
            _ => null
        };

    /// <summary>
    /// Makes the product's mapping of the print-name attribute match Odoo's <c>estore_print_name</c>: none removes it;
    /// optional and required keep a text box the customer may, or must, fill in. nop treats a text box as
    /// non-combinable, so the combinations an order line is matched against are not affected. Mappings of other
    /// attributes are not touched, nor is a mapping of the print-name attribute that is not a text box. Does nothing
    /// while no print-name attribute is set.
    /// </summary>
    /// <returns>Whether the step completed (false: the error is logged, and the product must not be recorded as
    /// synced), and whether it changed the product's mappings.</returns>
    private async Task<(bool Succeeded, bool Changed)> SyncPrintNameAttributeAsync(int logEventId, Product product,
        OdooProductResponse odooProduct)
    {
        if (_printNameAttributeId <= 0)
            return (true, false);

        try
        {
            var requirement = ParsePrintNameRequirement(odooProduct.PrintName);
            if (requirement == null)
                await _odooLog.WarningAsync(
                    $"_____Odoo print name '{odooProduct.PrintName}' of product '{product.Name}' (ID: {product.Id}) is not none, optional or required; treated as none.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
            var mapping = mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameAttributeId);

            if (mapping != null && mapping.AttributeControlType != AttributeControlType.TextBox)
            {
                await _odooLog.WarningAsync(
                    $"_____The print name attribute of product '{product.Name}' (ID: {product.Id}) is a {mapping.AttributeControlType}, not a text box. Left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, false);
            }

            if (requirement is null or PrintNameRequirement.None)
            {
                if (mapping == null)
                    return (true, false);

                await _productAttributeService.DeleteProductAttributeMappingAsync(mapping);
                await _odooLog.InformationAsync(
                    $"_____Removed the print name attribute from product '{product.Name}' (ID: {product.Id}): it has no print name in Odoo.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            var isRequired = requirement == PrintNameRequirement.Required;
            var requiredText = isRequired ? "required" : "optional";

            if (mapping == null)
            {
                mapping = new ProductAttributeMapping
                {
                    ProductId = product.Id,
                    ProductAttributeId = _printNameAttributeId,
                    AttributeControlType = AttributeControlType.TextBox,
                    IsRequired = isRequired,
                    // After the attributes the product already has
                    DisplayOrder = mappings.Count == 0 ? 0 : mappings.Max(m => m.DisplayOrder) + 1
                };
                await _productAttributeService.InsertProductAttributeMappingAsync(mapping);
                await _odooLog.InformationAsync(
                    $"_____Added the print name attribute to product '{product.Name}' (ID: {product.Id}), {requiredText}.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            if (mapping.IsRequired == isRequired)
                return (true, false);

            mapping.IsRequired = isRequired;
            await _productAttributeService.UpdateProductAttributeMappingAsync(mapping);
            await _odooLog.InformationAsync(
                $"_____The print name of product '{product.Name}' (ID: {product.Id}) is now {requiredText}.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (true, true);
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"_____Error syncing the print name attribute of product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (false, false);
        }
    }

    #endregion

    #region Variant sync
```

**B12c.** REPLACE `SyncOdooProductAsync` (three places: the skipped path, the update path, the create path).

On the **skipped** path the step runs every time, so a failure there is logged and simply tried again on the next run;
the marker is already stored and stays. On **create and update** a failed step is ANDed into the value passed to
`SyncVisibilityAndMarkSyncedAsync`, exactly as `SyncAttributesAndVariants`' result is: the marker is not written and
the next run processes the product in full.

FIND (lines 301–407)

```csharp
    /// <summary>
    /// Synchronizes an Odoo product with the local product database, updating or creating records as needed.
    /// </summary>
    /// <param name="odooProduct">The Odoo product data to synchronize.</param>
    /// <returns>What happened to the product, for the run's totals.</returns>
    private async Task<SyncOutcome> SyncOdooProductAsync(int logEventId, OdooProductResponse odooProduct)
    {
        try
        {
            if (odooProduct == null)
            {
                await _odooLog.WarningAsync("Cannot sync product - OdooProductResponse is null", logEventId, entityType: "Product");
                return SyncOutcome.Skipped;
            }

            if (string.IsNullOrWhiteSpace(odooProduct.DisplayName) && string.IsNullOrWhiteSpace(odooProduct.Name))
            {
                await _odooLog.WarningAsync($"Skipped product (ID: {odooProduct.Id}) - Product name is required.", logEventId,
                    entityType: "Product", odooEntityId: odooProduct.Id);
                return SyncOutcome.Skipped;
            }

            var odooSku = GetOdooSku(odooProduct);

            // Find the product by its Odoo link first, then by SKU
            var (existingProduct, skuTakenBy) = await FindExistingProductAsync(odooProduct);
            if (skuTakenBy != null)
                await _odooLog.WarningAsync(
                    $"SKU {odooSku} is already used by a product linked to another Odoo template ({skuTakenBy}); creating a separate product for Odoo template {odooProduct.Id}.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);

            // A product is published while it is on an active store; on none, nobody may see it.
            if (!IsOnActiveStore(odooProduct.StoreIds, _activeOdooStoreIds))
                return await UnpublishProductOnNoStoreAsync(logEventId, existingProduct, odooProduct);

            if (existingProduct != null)
            {
                // Incremental: skip only when BOTH the revision and write_date match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
                var currentMarker = GetSyncMarker(odooProduct);
                if (!string.IsNullOrEmpty(storedMarker) && string.Equals(storedMarker, currentMarker, StringComparison.Ordinal))
                {
                    // A product synced before the variant id was recorded gets it without a full resync.
                    await SaveSingleVariantIdAsync(existingProduct, odooProduct);

                    // Odoo decides what is published, so one unpublished in NOP is published again.
                    if (!existingProduct.Published)
                    {
                        existingProduct.Published = true;
                        await _productService.UpdateProductAsync(existingProduct);
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), published again: it is on an active Odoo store.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }

                    await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}). Skipped.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                    return SyncOutcome.Skipped;
                }

                await _odooLog.InformationAsync($"Product with SKU {odooSku} already exists (ID: {existingProduct.Id}). Updating.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct);
                await SaveSingleVariantIdAsync(existingProduct, odooProduct);
                await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct);
                await SyncProductCategory(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, attributesSynced);

                return SyncOutcome.Updated;
            }

            // Create new product
            var product = MapOdooToNopProduct(odooProduct, odooSku);
            await _productService.InsertProductAsync(product);
            _productIdByOdooLink[product.ManufacturerPartNumber] = product.Id;

            //search engine name
            var seName = await _urlRecordService.ValidateSeNameAsync(product, "", product.Name, true);
            await _urlRecordService.SaveSlugAsync(product, seName, 0);
            await _odooLog.InformationAsync($"Product created: {product.Name} (SKU: {product.Sku}, ID: {product.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            // Sync main image
            if (!string.IsNullOrWhiteSpace(odooProduct.Image1920))
                await SyncProductMainImageAsync(logEventId, product, odooProduct.Image1920, product.Name);
            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, GetImageFingerprint(odooProduct));
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct);

            // Sync category
            await SyncProductCategory(logEventId, product, odooProduct);

            // Sync store mapping (estore_ids) and department ACL (estore_department_ids)
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, attributesCreated);

            return SyncOutcome.Created;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"Error during product sync for product {odooProduct?.Id}_{odooProduct?.Name}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct?.Id);
            return SyncOutcome.Skipped;
        }
    }
```

REPLACE WITH (120 lines)

```csharp
    /// <summary>
    /// Synchronizes an Odoo product with the local product database, updating or creating records as needed.
    /// </summary>
    /// <param name="odooProduct">The Odoo product data to synchronize.</param>
    /// <returns>What happened to the product, for the run's totals.</returns>
    private async Task<SyncOutcome> SyncOdooProductAsync(int logEventId, OdooProductResponse odooProduct)
    {
        try
        {
            if (odooProduct == null)
            {
                await _odooLog.WarningAsync("Cannot sync product - OdooProductResponse is null", logEventId, entityType: "Product");
                return SyncOutcome.Skipped;
            }

            if (string.IsNullOrWhiteSpace(odooProduct.DisplayName) && string.IsNullOrWhiteSpace(odooProduct.Name))
            {
                await _odooLog.WarningAsync($"Skipped product (ID: {odooProduct.Id}) - Product name is required.", logEventId,
                    entityType: "Product", odooEntityId: odooProduct.Id);
                return SyncOutcome.Skipped;
            }

            var odooSku = GetOdooSku(odooProduct);

            // Find the product by its Odoo link first, then by SKU
            var (existingProduct, skuTakenBy) = await FindExistingProductAsync(odooProduct);
            if (skuTakenBy != null)
                await _odooLog.WarningAsync(
                    $"SKU {odooSku} is already used by a product linked to another Odoo template ({skuTakenBy}); creating a separate product for Odoo template {odooProduct.Id}.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);

            // A product is published while it is on an active store; on none, nobody may see it.
            if (!IsOnActiveStore(odooProduct.StoreIds, _activeOdooStoreIds))
                return await UnpublishProductOnNoStoreAsync(logEventId, existingProduct, odooProduct);

            if (existingProduct != null)
            {
                // Incremental: skip only when BOTH the revision and write_date match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
                var currentMarker = GetSyncMarker(odooProduct);
                if (!string.IsNullOrEmpty(storedMarker) && string.Equals(storedMarker, currentMarker, StringComparison.Ordinal))
                {
                    // A product synced before the variant id was recorded gets it without a full resync.
                    await SaveSingleVariantIdAsync(existingProduct, odooProduct);

                    // The print-name attribute also follows the plugin's setting, which can change while the product
                    // does not. This path runs it on every sync, so a failure (logged) is simply tried again.
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct);

                    // Odoo decides what is published, so one unpublished in NOP is published again.
                    if (!existingProduct.Published)
                    {
                        existingProduct.Published = true;
                        await _productService.UpdateProductAsync(existingProduct);
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), published again: it is on an active Odoo store.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }

                    if (printName.Changed)
                    {
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), its print name attribute brought up to date.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }

                    await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}). Skipped.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                    return SyncOutcome.Skipped;
                }

                await _odooLog.InformationAsync($"Product with SKU {odooSku} already exists (ID: {existingProduct.Id}). Updating.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct);
                await SaveSingleVariantIdAsync(existingProduct, odooProduct);
                await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct)).Succeeded;
                await SyncProductCategory(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, attributesSynced && printNameSynced);

                return SyncOutcome.Updated;
            }

            // Create new product
            var product = MapOdooToNopProduct(odooProduct, odooSku);
            await _productService.InsertProductAsync(product);
            _productIdByOdooLink[product.ManufacturerPartNumber] = product.Id;

            //search engine name
            var seName = await _urlRecordService.ValidateSeNameAsync(product, "", product.Name, true);
            await _urlRecordService.SaveSlugAsync(product, seName, 0);
            await _odooLog.InformationAsync($"Product created: {product.Name} (SKU: {product.Sku}, ID: {product.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            // Sync main image
            if (!string.IsNullOrWhiteSpace(odooProduct.Image1920))
                await SyncProductMainImageAsync(logEventId, product, odooProduct.Image1920, product.Name);
            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, GetImageFingerprint(odooProduct));
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants, then the print-name attribute
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct)).Succeeded;

            // Sync category
            await SyncProductCategory(logEventId, product, odooProduct);

            // Sync store mapping (estore_ids) and department ACL (estore_department_ids)
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, attributesCreated && printNameCreated);

            return SyncOutcome.Created;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"Error during product sync for product {odooProduct?.Id}_{odooProduct?.Name}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct?.Id);
            return SyncOutcome.Skipped;
        }
    }
```

**B12d.** REPLACE the constructor (one parameter, one assignment added). `OdooSettings` is nop-registered (scoped);
no registration to add.

FIND (lines 85–120)

```csharp
    public ProductSyncService(
        IProductService productService,
        IStoreService storeService,
        IStoreMappingService storeMappingService,
        IOdooLogService odooLogService,
        IProductAttributeService productAttributeService,
        IPictureService pictureService,
        ICategoryService categoryService,
        IUrlRecordService urlRecordService,
        ISpecificationAttributeService specificationAttributeService,
        INopFileProvider fileProvider,
        IOdooApiService odooApiService,
        IOdooStoreMapService storeMapService,
        IMultiStoreService multiStoreService,
        IAclOverrideService aclService,
        IGenericAttributeService genericAttributeService,
        IRepository<Product> productRepository)
    {
        _productService = productService;
        _storeService = storeService;
        _storeMappingService = storeMappingService;
        _odooLog = odooLogService;
        _productAttributeService = productAttributeService;
        _pictureService = pictureService;
        _categoryService = categoryService;
        _urlRecordService = urlRecordService;
        _specificationAttributeService = specificationAttributeService;
        _fileProvider = fileProvider;
        _odooApiService = odooApiService;
        _storeMapService = storeMapService;
        _multiStoreService = multiStoreService;
        _aclService = aclService;
        _genericAttributeService = genericAttributeService;
        _productRepository = productRepository;
    }
    #endregion
```

REPLACE WITH (38 lines)

```csharp
    public ProductSyncService(
        IProductService productService,
        IStoreService storeService,
        IStoreMappingService storeMappingService,
        IOdooLogService odooLogService,
        IProductAttributeService productAttributeService,
        IPictureService pictureService,
        ICategoryService categoryService,
        IUrlRecordService urlRecordService,
        ISpecificationAttributeService specificationAttributeService,
        INopFileProvider fileProvider,
        IOdooApiService odooApiService,
        IOdooStoreMapService storeMapService,
        IMultiStoreService multiStoreService,
        IAclOverrideService aclService,
        IGenericAttributeService genericAttributeService,
        IRepository<Product> productRepository,
        OdooSettings settings)
    {
        _productService = productService;
        _storeService = storeService;
        _storeMappingService = storeMappingService;
        _odooLog = odooLogService;
        _productAttributeService = productAttributeService;
        _pictureService = pictureService;
        _categoryService = categoryService;
        _urlRecordService = urlRecordService;
        _specificationAttributeService = specificationAttributeService;
        _fileProvider = fileProvider;
        _odooApiService = odooApiService;
        _storeMapService = storeMapService;
        _multiStoreService = multiStoreService;
        _aclService = aclService;
        _genericAttributeService = genericAttributeService;
        _productRepository = productRepository;
        _settings = settings;
    }
    #endregion
```

**B12e.** ADD the per-run field after `_activeOdooStoreIds`.

FIND (lines 62–65)

```csharp
    /// <summary>
    /// The ids of the active Odoo stores, loaded at the start of each run.
    /// </summary>
    private HashSet<int> _activeOdooStoreIds = new();
```

REPLACE WITH (10 lines)

```csharp
    /// <summary>
    /// The ids of the active Odoo stores, loaded at the start of each run.
    /// </summary>
    private HashSet<int> _activeOdooStoreIds = new();

    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
    /// checked at the start of each run; 0 when print names are not synced.
    /// </summary>
    private int _printNameAttributeId;
```

**B12f.** ADD the settings field.

FIND (lines 41–42)

```csharp
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IRepository<Product> _productRepository;
```

REPLACE WITH (3 lines)

```csharp
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IRepository<Product> _productRepository;
    private readonly OdooSettings _settings;
```

#### B13. The branch sync result's counting rule

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\IBranchSyncService.cs`

Depends on: nothing. The doc comment names what Skipped holds; an eStore delivery address is one more case.

FIND (lines 25–29)

```csharp
/// <summary>
/// Aggregated result of a full branch sync run. Every Odoo partner the run handled — head-office
/// companies and delivery addresses — is counted exactly once (Skipped = archived and never synced, or
/// failed), so Processed is their sum by construction. Stores are the containers, not what is counted.
/// </summary>
```

REPLACE WITH (7 lines)

```csharp
/// <summary>
/// Aggregated result of a full branch sync run. Every Odoo partner the run handled — head-office
/// companies and delivery addresses — is counted exactly once (Skipped = archived and never synced, an eStore
/// delivery address with no active branch to deactivate, or failed; Updated includes a branch deactivated because its
/// contact became an eStore delivery address), so Processed is their sum by construction. Stores are the containers,
/// not what is counted.
/// </summary>
```

The two dashes around "head-office companies and delivery addresses" are literal em dash characters
(U+2014), as in the file today.

#### B14. The branch sync

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\BranchSyncService.cs`

Depends on: B1, B8, B9, B10. Three blocks, bottom to top.

Decisions in this step:

- **The field check** runs once per run, after the stores are fetched and before the store loop. When it throws, the
  existing outer `catch` logs "Branch sync failed: …" and returns `Success = false`; nothing is created. Without the
  field (an older addon) the run logs a warning and syncs every delivery contact as today.
- **Deactivation is a direct write of `Active` (and `UpdatedOnUtc`), not `UpdateBranchAsync`.** The helper copies the
  partner's name, parent and address onto the branch; for a contact that is now a packname's or a customer's delivery
  address that would overwrite the branch with someone's home address. Only the flag changes.
- **Tally:** a deactivation is **Updated** (the run changed a branch); a marked contact with no branch, or whose branch
  is already inactive, is **Skipped**. The summary line also counts the marked contacts, so a run that skips many of
  them says why.

**B14a.** REPLACE `SyncAllBranchesAsync`.

FIND (lines 217–409)

```csharp
    /// <inheritdoc/>
    public async Task<BranchSyncResult> SyncAllBranchesAsync(int logEventId)
    {
        // Every Odoo partner handled — each company (as its head office) and each delivery address — is
        // counted exactly once (see SyncTally). Stores are only reported in the summary line.
        var tally = new SyncTally();
        var storesProcessed = 0;

        try
        {
            await LogInfoAsync("Starting branch sync across all Odoo stores.", logEventId, "Branch", null, null);

            // Pre-load country lookups; states are loaded lazily per country and cached.
            var allCountries = await _countryService.GetAllCountriesAsync(showHidden: true);
            var statesByCountryId = new Dictionary<int, IList<StateProvince>>();

            // Fetch all Odoo stores (estore.store) with their linked companies.
            var odooStores = await _odooApiService.FetchStoresAsync();
            if (odooStores.Count == 0)
            {
                const string msg = "No Odoo stores (estore.store) found. Branch sync skipped.";
                await LogWarningAsync(msg, logEventId, "Branch", null, null);
                return new BranchSyncResult(false, 0, 0, 0, msg);
            }

            await LogInfoAsync($"Found {odooStores.Count} Odoo store(s) to evaluate.", logEventId, "Branch", null, null);

            foreach (var odooStore in odooStores)
            {
                try
                {
                    // Only active stores are synced (matches store sync policy).
                    if (!odooStore.Active)
                        continue;

                    // Resolve the mapped nopCommerce store id (populated by store sync).
                    var nopStoreId = await _storeMapService.GetNopStoreIdAsync(odooStore.Id);
                    if (nopStoreId is null)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) is not mapped to a nopCommerce store (run store sync first). Skipping its branches.",
                            logEventId, "Branch", odooStore.Id, null);
                        continue;
                    }

                    var companyIds = odooStore.CompanyIds ?? new List<int>();
                    if (companyIds.Count == 0)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) has no linked companies.",
                            logEventId, "Branch", odooStore.Id, null);
                        storesProcessed++;
                        continue;
                    }

                    await LogInfoAsync(
                        $"Processing Odoo store '{odooStore.Name}' (ID {odooStore.Id}) → nop store ID {nopStoreId.Value}; {companyIds.Count} company/companies.",
                        logEventId, "Branch", odooStore.Id, null);

                    // Existing branches for this store, keyed by CardCode (= Odoo partner id).
                    var existingBranches = await _branchService.GetAllBranchesByStoreIdAsync(nopStoreId.Value);
                    var branchesByCardCode = existingBranches
                        .Where(b => !string.IsNullOrEmpty(b.CardCode))
                        .GroupBy(b => b.CardCode)
                        .ToDictionary(g => g.Key, g => g.First());

                    // Each company (res.partner, type company) is an invoiceable Head Office: a top-level
                    // branch. Its delivery addresses (type delivery) are branches beneath it.
                    var companies = await _odooApiService.GetPartnersByIdsAsync(companyIds);

                    foreach (var missingId in companyIds.Except(companies.Select(c => c.Id)))
                        await LogWarningAsync(
                            $"Odoo store '{odooStore.Name}' lists company {missingId}, which no longer exists in Odoo. Skipped.",
                            logEventId, "Branch", missingId, null);

                    foreach (var company in companies)
                    {
                        // The company itself, counted once as its head office.
                        var companyOutcome = SyncOutcome.Skipped;
                        Branch headOffice = null;
                        try
                        {
                            var headOfficeCode = company.Id.ToString();
                            branchesByCardCode.TryGetValue(headOfficeCode, out headOffice);

                            if (headOffice == null && !company.Active)
                            {
                                // Archived and never synced: nothing to create, and its addresses have no parent.
                                await LogInfoAsync(
                                    $"Odoo company '{company.Name}' (ID {company.Id}) is archived and has no head office in NOP. Skipped with its delivery addresses.",
                                    logEventId, "Branch", company.Id, null);
                                continue;
                            }

                            if (headOffice == null)
                            {
                                headOffice = await CreateBranchAsync(logEventId, company, headOfficeCode, nopStoreId.Value, null, allCountries, statesByCountryId);
                                branchesByCardCode[headOfficeCode] = headOffice;
                                companyOutcome = SyncOutcome.Created;
                            }
                            else
                            {
                                // Also deactivates the head office when the company is archived in Odoo.
                                await UpdateBranchAsync(logEventId, headOffice, company, null, allCountries, statesByCountryId);
                                companyOutcome = SyncOutcome.Updated;
                            }
                        }
                        catch (Exception ex)
                        {
                            await LogErrorAsync(
                                $"Failed to sync Odoo company '{company.Name}' (ID {company.Id}) as a head office: {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                        }
                        finally
                        {
                            tally.Add(companyOutcome);
                        }

                        // Its delivery addresses — only when a head office exists to parent them.
                        if (headOffice == null)
                            continue;

                        List<OdooPartnerResponse> deliveryAddresses;
                        try
                        {
                            deliveryAddresses = await _odooApiService.GetDeliveryAddressesAsync(company.Id);
                        }
                        catch (Exception ex)
                        {
                            // Nothing was retrieved, so there is nothing to count.
                            await LogErrorAsync(
                                $"Failed to fetch delivery addresses of Odoo company '{company.Name}' (ID {company.Id}): {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                            continue;
                        }

                        foreach (var partner in deliveryAddresses)
                        {
                            var outcome = SyncOutcome.Skipped;
                            try
                            {
                                var cardCode = partner.Id.ToString();
                                if (branchesByCardCode.TryGetValue(cardCode, out var existingBranch))
                                {
                                    // Also deactivates the branch when the address is archived in Odoo, and
                                    // re-parents branches created before head offices existed.
                                    await UpdateBranchAsync(logEventId, existingBranch, partner, headOffice.Id, allCountries, statesByCountryId);
                                    outcome = SyncOutcome.Updated;
                                }
                                else if (partner.Active)
                                {
                                    var newBranch = await CreateBranchAsync(logEventId, partner, cardCode, nopStoreId.Value, headOffice.Id, allCountries, statesByCountryId);
                                    branchesByCardCode[cardCode] = newBranch;
                                    outcome = SyncOutcome.Created;
                                }
                                // else: archived and never synced — nothing to create, counted as skipped.
                            }
                            catch (Exception ex)
                            {
                                await LogErrorAsync(
                                    $"Failed to sync delivery address '{partner.Name}' (Odoo ID {partner.Id}): {ex.Message}",
                                    logEventId, "Branch", partner.Id, null);
                            }
                            finally
                            {
                                tally.Add(outcome);
                            }
                        }
                    }

                    storesProcessed++;
                }
                catch (Exception ex)
                {
                    await LogErrorAsync(
                        $"Failed to process Odoo store '{odooStore.Name}' (ID {odooStore.Id}): {ex.Message}",
                        logEventId, "Branch", odooStore.Id, null);
                }
            }

            var result = new BranchSyncResult(true, tally.Created, tally.Updated, tally.Skipped, null);
            await LogInfoAsync(
                $"Branch sync complete: {storesProcessed} store(s) processed; {result.Processed} Odoo partner(s): {result.Created} created, {result.Updated} updated, {result.Skipped} skipped.",
                logEventId, "Branch", null, null);

            return result;
        }
        catch (Exception ex)
        {
            await LogErrorAsync($"Branch sync failed: {ex.Message}", logEventId, "Branch", null, null);
            return new BranchSyncResult(false, tally.Created, tally.Updated, tally.Skipped, ex.Message);
        }
    }
```

REPLACE WITH (230 lines)

```csharp
    /// <inheritdoc/>
    public async Task<BranchSyncResult> SyncAllBranchesAsync(int logEventId)
    {
        // Every Odoo partner handled — each company (as its head office) and each delivery address — is
        // counted exactly once (see SyncTally). Stores are only reported in the summary line.
        var tally = new SyncTally();
        var storesProcessed = 0;

        try
        {
            await LogInfoAsync("Starting branch sync across all Odoo stores.", logEventId, "Branch", null, null);

            // Pre-load country lookups; states are loaded lazily per country and cached.
            var allCountries = await _countryService.GetAllCountriesAsync(showHidden: true);
            var statesByCountryId = new Dictionary<int, IList<StateProvince>>();

            // Fetch all Odoo stores (estore.store) with their linked companies.
            var odooStores = await _odooApiService.FetchStoresAsync();
            if (odooStores.Count == 0)
            {
                const string msg = "No Odoo stores (estore.store) found. Branch sync skipped.";
                await LogWarningAsync(msg, logEventId, "Branch", null, null);
                return new BranchSyncResult(false, 0, 0, 0, msg);
            }

            await LogInfoAsync($"Found {odooStores.Count} Odoo store(s) to evaluate.", logEventId, "Branch", null, null);

            // A contact with an eStore address type is a delivery address the eStore made (a packname's, an extra
            // or a customer's), never a branch. Odoo refuses a request naming a field it does not have, so the type
            // is read only where the field exists. A failed check fails the run (outer catch) rather than create
            // branches from contacts it cannot tell apart.
            var readAddressType = await _odooApiService.HasFieldAsync("res.partner", OdooConstants.PartnerAddressTypeField);
            if (readAddressType)
                await LogInfoAsync(
                    $"Odoo contacts have {OdooConstants.PartnerAddressTypeField}: contacts marked with it are eStore delivery addresses and are not synced as branches.",
                    logEventId, "Branch", null, null);
            else
                await LogWarningAsync(
                    $"Odoo contacts have no {OdooConstants.PartnerAddressTypeField}: every delivery contact is synced as a branch.",
                    logEventId, "Branch", null, null);

            var storeAddressesSkipped = 0;

            foreach (var odooStore in odooStores)
            {
                try
                {
                    // Only active stores are synced (matches store sync policy).
                    if (!odooStore.Active)
                        continue;

                    // Resolve the mapped nopCommerce store id (populated by store sync).
                    var nopStoreId = await _storeMapService.GetNopStoreIdAsync(odooStore.Id);
                    if (nopStoreId is null)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) is not mapped to a nopCommerce store (run store sync first). Skipping its branches.",
                            logEventId, "Branch", odooStore.Id, null);
                        continue;
                    }

                    var companyIds = odooStore.CompanyIds ?? new List<int>();
                    if (companyIds.Count == 0)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) has no linked companies.",
                            logEventId, "Branch", odooStore.Id, null);
                        storesProcessed++;
                        continue;
                    }

                    await LogInfoAsync(
                        $"Processing Odoo store '{odooStore.Name}' (ID {odooStore.Id}) → nop store ID {nopStoreId.Value}; {companyIds.Count} company/companies.",
                        logEventId, "Branch", odooStore.Id, null);

                    // Existing branches for this store, keyed by CardCode (= Odoo partner id).
                    var existingBranches = await _branchService.GetAllBranchesByStoreIdAsync(nopStoreId.Value);
                    var branchesByCardCode = existingBranches
                        .Where(b => !string.IsNullOrEmpty(b.CardCode))
                        .GroupBy(b => b.CardCode)
                        .ToDictionary(g => g.Key, g => g.First());

                    // Each company (res.partner, type company) is an invoiceable Head Office: a top-level
                    // branch. Its delivery addresses (type delivery) are branches beneath it.
                    var companies = await _odooApiService.GetPartnersByIdsAsync(companyIds);

                    foreach (var missingId in companyIds.Except(companies.Select(c => c.Id)))
                        await LogWarningAsync(
                            $"Odoo store '{odooStore.Name}' lists company {missingId}, which no longer exists in Odoo. Skipped.",
                            logEventId, "Branch", missingId, null);

                    foreach (var company in companies)
                    {
                        // The company itself, counted once as its head office.
                        var companyOutcome = SyncOutcome.Skipped;
                        Branch headOffice = null;
                        try
                        {
                            var headOfficeCode = company.Id.ToString();
                            branchesByCardCode.TryGetValue(headOfficeCode, out headOffice);

                            if (headOffice == null && !company.Active)
                            {
                                // Archived and never synced: nothing to create, and its addresses have no parent.
                                await LogInfoAsync(
                                    $"Odoo company '{company.Name}' (ID {company.Id}) is archived and has no head office in NOP. Skipped with its delivery addresses.",
                                    logEventId, "Branch", company.Id, null);
                                continue;
                            }

                            if (headOffice == null)
                            {
                                headOffice = await CreateBranchAsync(logEventId, company, headOfficeCode, nopStoreId.Value, null, allCountries, statesByCountryId);
                                branchesByCardCode[headOfficeCode] = headOffice;
                                companyOutcome = SyncOutcome.Created;
                            }
                            else
                            {
                                // Also deactivates the head office when the company is archived in Odoo.
                                await UpdateBranchAsync(logEventId, headOffice, company, null, allCountries, statesByCountryId);
                                companyOutcome = SyncOutcome.Updated;
                            }
                        }
                        catch (Exception ex)
                        {
                            await LogErrorAsync(
                                $"Failed to sync Odoo company '{company.Name}' (ID {company.Id}) as a head office: {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                        }
                        finally
                        {
                            tally.Add(companyOutcome);
                        }

                        // Its delivery addresses — only when a head office exists to parent them.
                        if (headOffice == null)
                            continue;

                        List<OdooPartnerResponse> deliveryAddresses;
                        try
                        {
                            deliveryAddresses = await _odooApiService.GetDeliveryAddressesAsync(company.Id, readAddressType);
                        }
                        catch (Exception ex)
                        {
                            // Nothing was retrieved, so there is nothing to count.
                            await LogErrorAsync(
                                $"Failed to fetch delivery addresses of Odoo company '{company.Name}' (ID {company.Id}): {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                            continue;
                        }

                        foreach (var partner in deliveryAddresses)
                        {
                            var outcome = SyncOutcome.Skipped;
                            try
                            {
                                var cardCode = partner.Id.ToString();
                                branchesByCardCode.TryGetValue(cardCode, out var existingBranch);

                                if (!IsBranchContact(partner))
                                {
                                    storeAddressesSkipped++;

                                    // Its name and address are a packname's or a customer's, so a branch made from
                                    // it before it was marked is only deactivated, never updated from it.
                                    if (existingBranch is { Active: true })
                                    {
                                        existingBranch.Active = false;
                                        existingBranch.UpdatedOnUtc = DateTime.UtcNow;
                                        await _branchService.UpdateBranchAsync(existingBranch);

                                        await LogWarningAsync(
                                            $"Deactivated branch '{existingBranch.Name}' (ID {existingBranch.Id}): Odoo contact {partner.Id} is an eStore delivery address ({partner.AddressType}), not a branch.",
                                            logEventId, "Branch", partner.Id, existingBranch.Id);
                                        outcome = SyncOutcome.Updated;
                                    }
                                    // else: not a branch, counted as skipped.
                                }
                                else if (existingBranch != null)
                                {
                                    // Also deactivates the branch when the address is archived in Odoo, and
                                    // re-parents branches created before head offices existed.
                                    await UpdateBranchAsync(logEventId, existingBranch, partner, headOffice.Id, allCountries, statesByCountryId);
                                    outcome = SyncOutcome.Updated;
                                }
                                else if (partner.Active)
                                {
                                    var newBranch = await CreateBranchAsync(logEventId, partner, cardCode, nopStoreId.Value, headOffice.Id, allCountries, statesByCountryId);
                                    branchesByCardCode[cardCode] = newBranch;
                                    outcome = SyncOutcome.Created;
                                }
                                // else: archived and never synced — nothing to create, counted as skipped.
                            }
                            catch (Exception ex)
                            {
                                await LogErrorAsync(
                                    $"Failed to sync delivery address '{partner.Name}' (Odoo ID {partner.Id}): {ex.Message}",
                                    logEventId, "Branch", partner.Id, null);
                            }
                            finally
                            {
                                tally.Add(outcome);
                            }
                        }
                    }

                    storesProcessed++;
                }
                catch (Exception ex)
                {
                    await LogErrorAsync(
                        $"Failed to process Odoo store '{odooStore.Name}' (ID {odooStore.Id}): {ex.Message}",
                        logEventId, "Branch", odooStore.Id, null);
                }
            }

            var result = new BranchSyncResult(true, tally.Created, tally.Updated, tally.Skipped, null);
            await LogInfoAsync(
                $"Branch sync complete: {storesProcessed} store(s) processed; {result.Processed} Odoo partner(s): {result.Created} created, {result.Updated} updated, {result.Skipped} skipped; {storeAddressesSkipped} eStore delivery address(es) not synced as branches.",
                logEventId, "Branch", null, null);

            return result;
        }
        catch (Exception ex)
        {
            await LogErrorAsync($"Branch sync failed: {ex.Message}", logEventId, "Branch", null, null);
            return new BranchSyncResult(false, tally.Created, tally.Updated, tally.Skipped, ex.Message);
        }
    }
```

**B14b.** ADD `IsBranchContact` at the top of *Utilities* (`internal static`, for the unit tests).

FIND (lines 66–69)

```csharp
    #region Utilities

    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
    /// delivery address.</param>
```

REPLACE WITH (10 lines)

```csharp
    #region Utilities

    /// <summary>
    /// Whether an Odoo delivery contact is a branch: it is, unless the eStore marked it as one of its own delivery
    /// addresses (<see cref="OdooPartnerResponse.AddressType"/> set, whatever the value).
    /// </summary>
    internal static bool IsBranchContact(OdooPartnerResponse partner) => string.IsNullOrWhiteSpace(partner.AddressType);

    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
    /// delivery address.</param>
```

**B14c.** The class summary says which contacts are not branches.

FIND (lines 20–21)

```csharp
///   - upsert each of that company's delivery addresses (res.partner, type delivery) as a Branch whose
///     parent is the Head Office.
```

REPLACE WITH (3 lines)

```csharp
///   - upsert each of that company's delivery addresses (res.partner, type delivery) as a Branch whose
///     parent is the Head Office; a contact the eStore marked as one of its own delivery addresses
///     (<c>estore_address_type</c>) is not a branch, and a branch made from it earlier is deactivated.
```

---

### B-3 The order send reads the PO number from the order

#### B15. `BuildDraftsAsync` reads `PackNameOrderItem.POEntry`

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\OrderSyncService.cs`

Depends on: **part A** (`PackNameOrderItem.POEntry`). Two places change inside the method, so the whole method is
given: the lookup of the packnames' current PO numbers (4 lines and a blank) goes, and the line's PO number is
`packNameItem?.POEntry`.

FIND (lines 367–515)

```csharp
    /// <summary>
    /// One draft per destination of the order. A draft that cannot be sent carries the reason; partners in
    /// Odoo are not resolved here, since resolving one may create a contact.
    /// </summary>
    protected async Task<IList<OdooSaleOrderDraft>> BuildDraftsAsync(SendRun run, Order order)
    {
        var items = await _orderService.GetOrderItemsAsync(order.Id);
        var itemsById = items.ToDictionary(item => item.Id);
        var destinations = await GetDestinationsAsync(order, items);
        var (companyId, companyReason) = await ResolveCompanyAsync(run, order.CustomerId);

        // A line in no destination would be left out of every Odoo order
        var uncovered = items.Count(item => !destinations.Any(destination => destination.OrderItemIds.Contains(item.Id)));
        var uncoveredReason = uncovered > 0
            ? $"{uncovered} order line(s) belong to no delivery destination, so the order would be sent incomplete."
            : null;

        // Who each line is for, as it was at placement, and the packnames' PO numbers as they are now
        var packNameItems = new Dictionary<int, PackNameOrderItem>();
        foreach (var item in items)
            if (await _cwOrderService.GetPackNameOrderItemAsync(item.Id) is { } packNameItem)
                packNameItems[item.Id] = packNameItem;

        var packNameIds = packNameItems.Values.Select(packNameItem => packNameItem.PackNameId).Distinct().ToArray();
        var purchaseOrderByPackNameId = packNameIds.Length == 0
            ? new Dictionary<int, string>()
            : (await _packNameService.GetPackNamesByIdsAsync(packNameIds)).ToDictionary(packName => packName.Id, packName => packName.POEntry);

        var isExchange = (await _exchangeService.GetReturnRequestItemsForOrderItemsAsync(items.Select(item => item.Id).ToArray())).Any();
        var fees = isExchange
            ? await _exchangeService.GetExchangeFeesAmountsAsync(order)
            : new Dictionary<FeeType, decimal>();
        var settlement = await _cwOrderService.GetOrderSettlementAsync(order.Id);

        var drafts = new List<OdooSaleOrderDraft>();

        foreach (var destination in destinations)
        {
            var draft = new OdooSaleOrderDraft
            {
                DestinationKey = destination.Key,
                Origin = OdooOrderBuilder.Origin(order.CustomOrderNumber, destination.Key, destinations.Count > 1),
                OrderDateUtc = order.CreatedOnUtc,
                ShippingAddressId = destination.ShippingAddressId
            };
            var isFirst = drafts.Count == 0;
            drafts.Add(draft);

            if (companyId is not int company)
            {
                draft.HoldReason = companyReason;
                continue;
            }

            draft.CustomerPartnerId = company;
            var reasons = new List<string>();
            if (uncoveredReason != null)
                reasons.Add(uncoveredReason);

            // Product lines
            var lines = new List<(OrderItem Item, Product Product, int VariantId, string PackNameInfo, string PurchaseOrder)>();
            foreach (var itemId in destination.OrderItemIds)
            {
                if (!itemsById.TryGetValue(itemId, out var item))
                    continue;

                var product = await _productService.GetProductByIdAsync(item.ProductId);
                if (product == null || await ResolveVariantIdAsync(product, item.AttributesXml) is not int variantId)
                {
                    reasons.Add($"'{product?.Name ?? $"Product {item.ProductId}"}' is not linked to an Odoo product variant.");
                    continue;
                }

                packNameItems.TryGetValue(item.Id, out var packNameItem);
                var purchaseOrder = packNameItem != null && purchaseOrderByPackNameId.TryGetValue(packNameItem.PackNameId, out var po) ? po : null;
                var info = packNameItem == null
                    ? null
                    : OdooOrderBuilder.PackNameInfo(packNameItem.PackName, packNameItem.Branch, packNameItem.Department, packNameItem.CostCenter);

                lines.Add((item, product, variantId, info, purchaseOrder));
            }

            draft.ClientOrderRef = OdooOrderBuilder.CommonPurchaseOrder(lines.Select(line => line.PurchaseOrder).ToList());

            foreach (var line in lines)
                draft.Lines.Add(new OdooSaleOrderLineDraft
                {
                    ProductId = line.VariantId,
                    Quantity = line.Item.Quantity,
                    PriceUnit = OdooOrderBuilder.UnitPrice(line.Item.PriceExclTax, line.Item.Quantity),
                    Name = OdooOrderBuilder.LineName(line.Product.Name, line.Item.AttributeDescription, line.PackNameInfo,
                        draft.ClientOrderRef == null ? line.PurchaseOrder : null)
                });

            draft.NopUntaxed = lines.Sum(line => line.Item.PriceExclTax);

            // Shipping line
            if (!destination.PickupInStore && (destination.ShippingExclTax > 0 || !string.IsNullOrWhiteSpace(destination.ShippingMethod)))
            {
                if (run.DeliveryProductId is int deliveryProductId)
                {
                    draft.Lines.Add(new OdooSaleOrderLineDraft
                    {
                        ProductId = deliveryProductId,
                        Quantity = 1,
                        PriceUnit = Math.Round(destination.ShippingExclTax, 2, MidpointRounding.AwayFromZero),
                        Name = string.IsNullOrWhiteSpace(destination.ShippingMethod) ? "Shipping" : destination.ShippingMethod,
                        IsDelivery = true
                    });
                    draft.NopUntaxed += destination.ShippingExclTax;
                }
                else if (destination.ShippingExclTax > 0)
                    reasons.Add("Shipping is charged, but no Odoo delivery product is set on the Odoo Settings page.");
            }

            // The fees and the notes of the whole order go on its first Odoo order
            if (isFirst)
            {
                foreach (var (feeType, amount) in fees.Where(fee => fee.Value > 0))
                {
                    if (run.FeeProductId is int feeProductId)
                    {
                        draft.Lines.Add(new OdooSaleOrderLineDraft
                        {
                            ProductId = feeProductId,
                            Quantity = 1,
                            PriceUnit = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
                            Name = FeeName(feeType)
                        });
                        draft.NopUntaxed += amount;
                    }
                    else
                        reasons.Add("The order has exchange fees, but no Odoo exchange fee product is set on the Odoo Settings page.");
                }

                AddOrderNotes(draft, order, destinations.Count, isExchange, settlement);
            }
            else
                draft.NoteLines.Add($"Part of nop order {order.CustomOrderNumber}; its notes are on the Odoo order with origin '{drafts[0].Origin}'.");

            if (draft.Lines.Count == 0)
                reasons.Add("Nothing to send: no line of this destination is linked to Odoo.");

            if (reasons.Count > 0)
                draft.HoldReason = string.Join(" ", reasons.Distinct());
        }

        return drafts;
    }
```

REPLACE WITH (144 lines)

```csharp
    /// <summary>
    /// One draft per destination of the order. A draft that cannot be sent carries the reason; partners in
    /// Odoo are not resolved here, since resolving one may create a contact.
    /// </summary>
    protected async Task<IList<OdooSaleOrderDraft>> BuildDraftsAsync(SendRun run, Order order)
    {
        var items = await _orderService.GetOrderItemsAsync(order.Id);
        var itemsById = items.ToDictionary(item => item.Id);
        var destinations = await GetDestinationsAsync(order, items);
        var (companyId, companyReason) = await ResolveCompanyAsync(run, order.CustomerId);

        // A line in no destination would be left out of every Odoo order
        var uncovered = items.Count(item => !destinations.Any(destination => destination.OrderItemIds.Contains(item.Id)));
        var uncoveredReason = uncovered > 0
            ? $"{uncovered} order line(s) belong to no delivery destination, so the order would be sent incomplete."
            : null;

        // Who each line is for, and the packname's PO number, as they were at placement
        var packNameItems = new Dictionary<int, PackNameOrderItem>();
        foreach (var item in items)
            if (await _cwOrderService.GetPackNameOrderItemAsync(item.Id) is { } packNameItem)
                packNameItems[item.Id] = packNameItem;

        var isExchange = (await _exchangeService.GetReturnRequestItemsForOrderItemsAsync(items.Select(item => item.Id).ToArray())).Any();
        var fees = isExchange
            ? await _exchangeService.GetExchangeFeesAmountsAsync(order)
            : new Dictionary<FeeType, decimal>();
        var settlement = await _cwOrderService.GetOrderSettlementAsync(order.Id);

        var drafts = new List<OdooSaleOrderDraft>();

        foreach (var destination in destinations)
        {
            var draft = new OdooSaleOrderDraft
            {
                DestinationKey = destination.Key,
                Origin = OdooOrderBuilder.Origin(order.CustomOrderNumber, destination.Key, destinations.Count > 1),
                OrderDateUtc = order.CreatedOnUtc,
                ShippingAddressId = destination.ShippingAddressId
            };
            var isFirst = drafts.Count == 0;
            drafts.Add(draft);

            if (companyId is not int company)
            {
                draft.HoldReason = companyReason;
                continue;
            }

            draft.CustomerPartnerId = company;
            var reasons = new List<string>();
            if (uncoveredReason != null)
                reasons.Add(uncoveredReason);

            // Product lines
            var lines = new List<(OrderItem Item, Product Product, int VariantId, string PackNameInfo, string PurchaseOrder)>();
            foreach (var itemId in destination.OrderItemIds)
            {
                if (!itemsById.TryGetValue(itemId, out var item))
                    continue;

                var product = await _productService.GetProductByIdAsync(item.ProductId);
                if (product == null || await ResolveVariantIdAsync(product, item.AttributesXml) is not int variantId)
                {
                    reasons.Add($"'{product?.Name ?? $"Product {item.ProductId}"}' is not linked to an Odoo product variant.");
                    continue;
                }

                packNameItems.TryGetValue(item.Id, out var packNameItem);
                var purchaseOrder = packNameItem?.POEntry;
                var info = packNameItem == null
                    ? null
                    : OdooOrderBuilder.PackNameInfo(packNameItem.PackName, packNameItem.Branch, packNameItem.Department, packNameItem.CostCenter);

                lines.Add((item, product, variantId, info, purchaseOrder));
            }

            draft.ClientOrderRef = OdooOrderBuilder.CommonPurchaseOrder(lines.Select(line => line.PurchaseOrder).ToList());

            foreach (var line in lines)
                draft.Lines.Add(new OdooSaleOrderLineDraft
                {
                    ProductId = line.VariantId,
                    Quantity = line.Item.Quantity,
                    PriceUnit = OdooOrderBuilder.UnitPrice(line.Item.PriceExclTax, line.Item.Quantity),
                    Name = OdooOrderBuilder.LineName(line.Product.Name, line.Item.AttributeDescription, line.PackNameInfo,
                        draft.ClientOrderRef == null ? line.PurchaseOrder : null)
                });

            draft.NopUntaxed = lines.Sum(line => line.Item.PriceExclTax);

            // Shipping line
            if (!destination.PickupInStore && (destination.ShippingExclTax > 0 || !string.IsNullOrWhiteSpace(destination.ShippingMethod)))
            {
                if (run.DeliveryProductId is int deliveryProductId)
                {
                    draft.Lines.Add(new OdooSaleOrderLineDraft
                    {
                        ProductId = deliveryProductId,
                        Quantity = 1,
                        PriceUnit = Math.Round(destination.ShippingExclTax, 2, MidpointRounding.AwayFromZero),
                        Name = string.IsNullOrWhiteSpace(destination.ShippingMethod) ? "Shipping" : destination.ShippingMethod,
                        IsDelivery = true
                    });
                    draft.NopUntaxed += destination.ShippingExclTax;
                }
                else if (destination.ShippingExclTax > 0)
                    reasons.Add("Shipping is charged, but no Odoo delivery product is set on the Odoo Settings page.");
            }

            // The fees and the notes of the whole order go on its first Odoo order
            if (isFirst)
            {
                foreach (var (feeType, amount) in fees.Where(fee => fee.Value > 0))
                {
                    if (run.FeeProductId is int feeProductId)
                    {
                        draft.Lines.Add(new OdooSaleOrderLineDraft
                        {
                            ProductId = feeProductId,
                            Quantity = 1,
                            PriceUnit = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
                            Name = FeeName(feeType)
                        });
                        draft.NopUntaxed += amount;
                    }
                    else
                        reasons.Add("The order has exchange fees, but no Odoo exchange fee product is set on the Odoo Settings page.");
                }

                AddOrderNotes(draft, order, destinations.Count, isExchange, settlement);
            }
            else
                draft.NoteLines.Add($"Part of nop order {order.CustomOrderNumber}; its notes are on the Odoo order with origin '{drafts[0].Origin}'.");

            if (draft.Lines.Count == 0)
                reasons.Add("Nothing to send: no line of this destination is linked to Odoo.");

            if (reasons.Count > 0)
                draft.HoldReason = string.Join(" ", reasons.Distinct());
        }

        return drafts;
    }
```

#### B16. Remove `IPackNameService` from `OrderSyncService` (dead after B15)

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\Services\OrderSyncService.cs`

Depends on: B15. After B15 nothing in the class reads `_packNameService` (its only use was the lookup B15 removed),
and nothing else in the file uses the `Nop.Plugin.CW.Core.Services.PackNames` namespace. DI needs nothing: the
container builds the class from its constructor. The test fixture passes the parameter today; Claude changes it
(§3, item 2). Three blocks, bottom to top.

**B16a.** REPLACE the constructor (parameter and assignment removed).

FIND (lines 56–90)

```csharp
    public OrderSyncService(
        IAddressService addressService,
        IBranchService branchService,
        ICountryService countryService,
        ICWOrderService cwOrderService,
        IExchangeService exchangeService,
        IGenericAttributeService genericAttributeService,
        IOdooApiService odooApiService,
        IOdooLogService odooLog,
        IOrderService orderService,
        IPackNameService packNameService,
        IProductAttributeParser productAttributeParser,
        IProductService productService,
        IRepository<OdooOrderMapping> orderMappingRepository,
        IRepository<Order> orderRepository,
        IStateProvinceService stateProvinceService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _branchService = branchService;
        _countryService = countryService;
        _cwOrderService = cwOrderService;
        _exchangeService = exchangeService;
        _genericAttributeService = genericAttributeService;
        _odooApiService = odooApiService;
        _odooLog = odooLog;
        _orderService = orderService;
        _packNameService = packNameService;
        _productAttributeParser = productAttributeParser;
        _productService = productService;
        _orderMappingRepository = orderMappingRepository;
        _orderRepository = orderRepository;
        _stateProvinceService = stateProvinceService;
        _settings = settings;
    }
```

REPLACE WITH (33 lines)

```csharp
    public OrderSyncService(
        IAddressService addressService,
        IBranchService branchService,
        ICountryService countryService,
        ICWOrderService cwOrderService,
        IExchangeService exchangeService,
        IGenericAttributeService genericAttributeService,
        IOdooApiService odooApiService,
        IOdooLogService odooLog,
        IOrderService orderService,
        IProductAttributeParser productAttributeParser,
        IProductService productService,
        IRepository<OdooOrderMapping> orderMappingRepository,
        IRepository<Order> orderRepository,
        IStateProvinceService stateProvinceService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _branchService = branchService;
        _countryService = countryService;
        _cwOrderService = cwOrderService;
        _exchangeService = exchangeService;
        _genericAttributeService = genericAttributeService;
        _odooApiService = odooApiService;
        _odooLog = odooLog;
        _orderService = orderService;
        _productAttributeParser = productAttributeParser;
        _productService = productService;
        _orderMappingRepository = orderMappingRepository;
        _orderRepository = orderRepository;
        _stateProvinceService = stateProvinceService;
        _settings = settings;
    }
```

**B16b.** FIND (lines 43–45)

```csharp
    protected readonly IOrderService _orderService;
    protected readonly IPackNameService _packNameService;
    protected readonly IProductAttributeParser _productAttributeParser;
```

REPLACE WITH (2 lines)

```csharp
    protected readonly IOrderService _orderService;
    protected readonly IProductAttributeParser _productAttributeParser;
```

**B16c.** FIND (lines 12–14)

```csharp
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.Integration.Odoo.Domain;
```

REPLACE WITH (2 lines)

```csharp
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
```

---

### B-4 Version

#### B17. DATA version, so the update installs the new resources

`C:\Users\edpab\source\repos\CW50\Plugins\Nop.Plugin.Integration.Odoo\plugin.json`

Depends on: nothing (B3 is why it is needed).

FIND (line 5)

```json
  "Version": "2026_11_25_DATA_1.7",
```

REPLACE WITH (1 line)

```json
  "Version": "2026_12_01_DATA_1.8",
```

---

