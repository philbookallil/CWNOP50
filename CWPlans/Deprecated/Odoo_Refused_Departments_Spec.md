# A product with departments in Odoo must not be shown to everyone (O10) — spec

**Date:** 2026-12-30. **Tier 2.** **Status:** approved and applied on 2026-12-30; the dev-site run (§7) passed the same day. **Open item:** O10 of the plugin reference (§7).
**Version:** the plugin stays at `2026_12_23_DATA_2.6`. There is nothing to install: build and restart are enough.

**How to read the changes (§5).** Seven changes in three plugin files. The numbers are the apply order; inside a file they go from the bottom to the top, so no block
moves the lines of the next. Every block is **REPLACE**: the lines under FIND go, and the lines under WITH take their place. Changes 1 and 2 depend on nothing. Changes
3 to 7 go together: `ProductSyncService.cs` does not compile until change 7 is in.

---

## 1. What is wrong today

In Odoo a product can be given to departments, and then only their customers may see it. In two cases the sync **opens such a product to every customer of its stores**, says nothing, and marks it as
synced, so the next runs skip it.

**A. The department is archived in Odoo.** Odoo leaves archived records out of a list of ids unless the request asks for them, and our product read does not ask. A product whose departments are
all archived arrives with an empty list, exactly like a product for everyone. It happens the next time the product is changed in Odoo, or at its first sync.

**B. CW.Core refuses the department.** The sync finds the nop departments and passes them to CW.Core's `SaveAclDepartmentAsync`. That method leaves out an **inactive** department (unless
the product already had it) and a department of **a store the product is not on**. When it leaves out all of them, it takes the restriction off the product.

A smaller case: a department **without a customer role** does hide the product, but nobody is told.

**How sure this is.**

- B is reproduced with unit tests that use CW.Core's real access service. 14 of the 21 new tests fail on today's code.
- A comes from Odoo 20's public source (`odoo/orm/fields_relational.py`, where a list of linked records is filtered on *active*) and from the client's changeover document (§5.3), which asks for
  `active_test: false` on this read. It has **not** been seen on a real Odoo: the old staging has expired.
- The same document (§7) says Odoo does not let a product have a department of another store. So the archived department is the likely case, and the other store is a safeguard.
- No synced product on the dev site is affected today.

## 2. What changes

- **A product that arrives without departments is asked for again, archived departments included** (change 2). This is one more small request for each page of 25 products. The archived variants stay out, as today.
- **After saving, the sync reads the product's access records back** (change 4). They show which departments the product really got.
  - It got none of them: the product is hidden.
  - It got some: the product is restricted to those, as today.
  - In both cases a warning in the log names the refused departments, and the product is tried again at every sync until Odoo or nop is put right. Today the sync does the same for a department it cannot find.
- **A product that is already open by mistake is put right** (change 5). Its marker says "unchanged", so the sync would skip it. Now a product that has departments in Odoo and is open to everyone in
  nop is not skipped as unchanged.

### 2.1 What customers lose

**A product that customers see today only because of this defect disappears from the shop at the next sync.** It comes back when its department is made active again, or when the product is given an
active department of its own store in Odoo.

**A product cannot be opened to everyone while an archived department is still on it.** Odoo keeps an archived department on the product but does not show it, and clearing the field does not remove it (same source
file). So staff see no department, and nop still hides the product or keeps it restricted. To open it: make the department active in Odoo, take it off the product, and archive it again. I recommend this side of the
choice: nop cannot tell "archived and forgotten" from "meant for everyone", and hiding too much is safer than showing too much.

### 2.2 Where this goes further than O10

O10 only mentions the department of another store and the missing log line. This spec also covers the archived department, the department without a role and the products already open. They have
the same effect. The first draft did not have change 2: the first review found that an archived department never reaches the sync, so the rest would have missed the likeliest case.

## 3. Why this way

- **Reading back, not repeating the rule.** The sync could check itself whether a department is active and in the right store. The rule would then live in two places, and a later change in
  CW.Core would bring the defect back. The access records are what the shop itself uses.
- **CW.Core does not change.** `SaveAclDepartmentAsync` could return what it kept, but nop's product, category and manufacturer pages use it too.
- **A second request, not a setting on the product read.** `active_test: false` on the product read would also bring back the archived variants, which the sync must not see (P36).
- **Only for products without an active department.** A second draft read the archived departments of every product. The second review found why that is wrong: when staff move a product from an archived department to
  an active one, Odoo still keeps the old one unseen, and its customers would have kept their access.
- **Tried again at every run.** Making a department active does not change the product in Odoo. If the product counted as synced, it would stay hidden for good.

## 4. Checked

- **A product whose only department is archived after it was given keeps it, without a warning.** This is what O6 describes. With today's read it is probably not true: once the product changes in Odoo, the
  department disappears from the list and the access is deleted. A product that also has an active department loses the archived one, as today.
- **A role an admin gave the product stays**, as today. Customers with that role still see it, and the warning says so.
- **Other callers.** The changed and new methods are private, and no constructor changes, so the registration stays as it is. No setting, language resource, view or table changes.
- **Build and tests** in a scratch copy of the repository: it builds, and the whole suite passes in one run, 2,645 tests (2,624 before, 21 new). Six deliberate mistakes, tried one at a time, each made tests fail.
- **Two independent reviews.** The findings of both are in this version. The narrower read in change 2 is what the second one recommended; it was written after that review and is covered by the tests only.

### 4.1 Limits

- **A product with a refused department is synced in full at every run, with a warning.** For a product with only archived departments that it never had in nop, for example at a site's first sync, it stops when the
  department is made active or the product is given an active one.
- **Some open products are not reached.** The sync skips a product whose tax it cannot work out before it looks at the departments, so it stays open until the tax is solved. The same is true while an earlier step of its sync fails. A product no longer
  marked as sellable in Odoo is not read at all, as today.
- **The product is open for a moment while it is saved.** CW.Core takes the restriction off, and the sync puts it back right after, at every retry. If the site stops or the database fails in between, the
  product stays open until the next sync that reaches it.
- **An admin who saves a hidden product in nop opens it**, because the page has no department ticked. The next sync hides it again.
- **Lists on a site with no restricted product at all.** nop only filters its lists when at least one product has an access record. If every restricted product of the site is hidden this way, they
  still show in category pages and search, but their page does not open and they cannot be added to the cart. Today the same is true of a department that cannot be found.
- **If the second request fails, the product run stops**, as it does today when the product read fails. The next run starts again.
- `SubjectToAcl` has no effect on a site where nop's *Ignore ACL rules* is on.

### 4.2 Found on the way, not part of this

**Two Odoo departments with the same name in one store, one archived and one active, switch the nop department on and off.** The department sync matches by store and name, so both match the same nop
department. If Odoo lists the archived one last, the nop department ends inactive, although an active one exists. With this spec, products newly given to it are hidden instead of open.
I recommend a new open item (P40) with its own small spec: an archived department should not switch off a name that an active one also has.

## 5. Changes

### 1. What the list holds

`Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooProductResponse.cs`

**REPLACE**, line 94. Only the comment changes.

**FIND**

```csharp
    /// <summary>Many-to-many ids of the departments this product belongs to (→ estore.department).</summary>
```

**WITH**

```csharp
    /// <summary>Many-to-many ids of the departments this product belongs to; the archived ones when it has no other (→ estore.department).</summary>
```

### 2. The archived departments are read

`Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**REPLACE**, lines 347–348. The end of `FetchProductsAsync`, and a new method after it. `FetchArchivedProductsAsync` has the same `return` line at 612: that one stays.

**FIND**

```csharp
        return ReadRecordPage<OdooProductResponse>(content);
    }
```

**WITH**

```csharp
        var page = ReadRecordPage<OdooProductResponse>(content);
        await ReadArchivedDepartmentsAsync(page.Records);
        return page;
    }

    /// <summary>
    /// Gives a product whose departments are all archived those departments. Odoo leaves archived records out of a list of
    /// ids, so such a product looks like one without departments, which every customer may see. A product that also has an
    /// active department is left as read: Odoo keeps an archived one on it unseen, and nobody there can take it off.
    /// </summary>
    private async Task ReadArchivedDepartmentsAsync(IReadOnlyList<OdooProductResponse> products)
    {
        var withoutDepartments = products.Where(product => product.DepartmentIds is not { Count: > 0 }).ToList();
        if (withoutDepartments.Count == 0)
            return;

        var rows = await CallAsync<List<OdooProductResponse>>("product.template", "search_read", new
        {
            fields = new[] { "id", "estore_department_ids" },
            domain = new object[] { new object[] { "id", "in", withoutDepartments.Select(product => product.Id).ToArray() } },
            // Not on the product read itself: it would bring back the archived variants too
            context = new { active_test = false }
        });

        var departmentIds = rows.ToDictionary(row => row.Id, row => row.DepartmentIds);
        foreach (var product in withoutDepartments)
            if (departmentIds.TryGetValue(product.Id, out var ids))
                product.DepartmentIds = ids;
    }
```

### 3. The start of a run

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**REPLACE**, line 2579. The field has a new name (change 6).

**FIND**

```csharp
        _nopDeptIdCache.Clear();
```

**WITH**

```csharp
        _nopDepartmentCache.Clear();
```

### 4. The two department methods

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**REPLACE**, lines 609–700. `SyncProductDepartmentsAsync` and `ResolveNopDepartmentIdAsync`, both whole, with their comments. Two methods go and two come back: the second is now `ResolveNopDepartmentAsync`, and it returns the department instead of its id.

**FIND**

```csharp
    /// <summary>
    /// Maps the product to CW.Core department(s) from Odoo's <c>estore_department_ids</c> (m2m →
    /// estore.department). Each Odoo department id is resolved to a nop department id, then CW.Core's
    /// <see cref="IAclOverrideService.SaveAclDepartmentAsync{TEntity}"/> sets <c>SubjectToAcl</c>,
    /// inserts new department ACL records, and removes stale ones. An empty Odoo list clears the
    /// department ACL (product not department-restricted).
    ///
    /// Fails closed: when some Odoo departments do not resolve, the product is restricted to the ones
    /// that did — to nobody if none did — and is never opened up by the failure.
    /// </summary>
    /// <returns>True when every Odoo department resolved; false otherwise, and then the product must not
    /// be recorded as synced so it is retried on the next run.</returns>
    private async Task<bool> SyncProductDepartmentsAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        try
        {
            var odooDeptIds = odooProduct.DepartmentIds ?? new List<int>();
            var nopDeptIds = new List<int>();

            foreach (var odooDeptId in odooDeptIds)
            {
                // Logs its own warning when the department cannot be resolved.
                var nopDeptId = await ResolveNopDepartmentIdAsync(logEventId, odooDeptId, odooProduct.Id);
                if (nopDeptId.HasValue)
                    nopDeptIds.Add(nopDeptId.Value);
            }

            await _aclService.SaveAclDepartmentAsync(nopProduct, nopDeptIds);

            // SaveAclDepartmentAsync clears SubjectToAcl for an empty list (unless other roles remain).
            // That is right when Odoo lists no departments, and shows the product to every customer when
            // Odoo lists departments none of which resolved — so keep it subject to ACL with no dept roles.
            if (odooDeptIds.Count > 0 && nopDeptIds.Count == 0 && !nopProduct.SubjectToAcl)
            {
                nopProduct.SubjectToAcl = true;
                await _productService.UpdateProductAsync(nopProduct);
            }

            var unresolved = odooDeptIds.Count - nopDeptIds.Count;
            if (unresolved > 0)
                await _odooLog.WarningAsync(
                    $"_____{unresolved} of {odooDeptIds.Count} Odoo department(s) for product '{nopProduct.Name}' (ID: {nopProduct.Id}) did not resolve — restricted to " +
                    (nopDeptIds.Any() ? $"department(s) {string.Join(", ", nopDeptIds)}" : "no department (hidden)") + " until they do; retried next sync.",
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            else if (nopDeptIds.Any())
                await _odooLog.InformationAsync(
                    $"_____Department ACL applied for product '{nopProduct.Name}' (ID: {nopProduct.Id}): department(s) {string.Join(", ", nopDeptIds)}",
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);

            return unresolved == 0;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing department ACL for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Department", odooEntityId: odooProduct.Id);
            return false;
        }
    }

    /// <summary>
    /// Resolves an Odoo department id to a nop department id: look up the Odoo department (id → store,
    /// name), resolve its nop store via the store mapping, then find the CW.Core department by
    /// (StoreId, Name). Cached per sync run. Returns null if it cannot be resolved.
    /// </summary>
    private async Task<int?> ResolveNopDepartmentIdAsync(int logEventId, int odooDeptId, int odooProductId)
    {
        if (_nopDeptIdCache.TryGetValue(odooDeptId, out var cached))
            return cached;

        int? resolved = null;

        if (_odooDeptById.TryGetValue(odooDeptId, out var odooDept) && odooDept.Store != null)
        {
            var name = (odooDept.Name ?? odooDept.DisplayName)?.Trim();

            if (_nopStoreIdByOdooStoreId.TryGetValue(odooDept.Store.Id, out var nopStoreId)
                && !string.IsNullOrWhiteSpace(name))
            {
                var dept = await _multiStoreService.GetDepartmentByStoreAndNameAsync(nopStoreId, name);
                resolved = dept?.Id;
            }
        }

        if (resolved == null)
            await _odooLog.WarningAsync(
                $"_____Odoo department {odooDeptId} for product {odooProductId} could not be resolved to a nop department (run department sync first) — skipped",
                logEventId, entityType: "Department", odooEntityId: odooDeptId);

        _nopDeptIdCache[odooDeptId] = resolved;
        return resolved;
    }
```

**WITH**

```csharp
    /// <summary>
    /// Maps the product to CW.Core department(s) from Odoo's <c>estore_department_ids</c> (m2m →
    /// estore.department). Each Odoo department id is resolved to a nop department id, then CW.Core's
    /// <see cref="IAclOverrideService.SaveAclDepartmentAsync{TEntity}"/> sets <c>SubjectToAcl</c>,
    /// inserts new department ACL records, and removes stale ones. An empty Odoo list clears the
    /// department ACL (product not department-restricted).
    ///
    /// Fails closed: when some Odoo departments do not resolve, or CW.Core refuses them, the product is restricted to
    /// the ones it got — to nobody if it got none — and is never opened up by the failure.
    /// </summary>
    /// <returns>True when the product got every Odoo department; false otherwise, and then the product must not
    /// be recorded as synced so it is retried on the next run.</returns>
    private async Task<bool> SyncProductDepartmentsAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        try
        {
            var odooDeptIds = odooProduct.DepartmentIds ?? new List<int>();
            var departments = new List<Department>();

            foreach (var odooDeptId in odooDeptIds)
            {
                // Logs its own warning when the department cannot be resolved.
                var department = await ResolveNopDepartmentAsync(logEventId, odooDeptId, odooProduct.Id);
                if (department != null)
                    departments.Add(department);
            }

            await _aclService.SaveAclDepartmentAsync(nopProduct, departments.Select(department => department.Id).ToList());

            // SaveAclDepartmentAsync leaves out, without saying so, a department that is inactive (unless the product had it
            // already) or of a store the product is not on. The access records say which ones the product really got.
            var records = odooDeptIds.Count > 0 ? await _aclService.GetAclRecordsAsync(nopProduct) : [];
            var roleIds = records.Select(record => record.CustomerRoleId).ToHashSet();
            var given = departments.Where(department => department.CustomerRoleId is int roleId && roleIds.Contains(roleId)).ToList();
            var refused = departments.Where(department => !given.Contains(department)).ToList();

            // SaveAclDepartmentAsync clears SubjectToAcl when no department is left (unless other roles remain).
            // That is right when Odoo lists no departments, and shows the product to every customer when
            // Odoo lists departments and it got none of them — so keep it subject to ACL with no dept roles.
            if (odooDeptIds.Count > 0 && given.Count == 0 && !nopProduct.SubjectToAcl)
            {
                nopProduct.SubjectToAcl = true;
                await _productService.UpdateProductAsync(nopProduct);
            }

            var givenIds = string.Join(", ", given.Select(department => department.Id));
            var missing = odooDeptIds.Count - given.Count;
            if (missing > 0)
            {
                var refusedNames = string.Join(", ", refused.Select(department =>
                    $"'{department.Name}' (ID: {department.Id}, store {department.StoreId}, {(department.Active ? "active" : "inactive")})"));

                await _odooLog.WarningAsync(
                    $"_____{missing} of {odooDeptIds.Count} Odoo department(s) for product '{nopProduct.Name}' (ID: {nopProduct.Id}) could not be given to it — restricted to " +
                    (given.Any() ? $"department(s) {givenIds}" : records.Any() ? "its other customer roles" : "no department (hidden)") + " until they can; retried next sync." +
                    (refused.Any() ? $" Refused, because it is inactive, belongs to a store the product is not on, or has no customer role: {refusedNames}." : string.Empty),
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            }
            else if (given.Any())
                await _odooLog.InformationAsync(
                    $"_____Department ACL applied for product '{nopProduct.Name}' (ID: {nopProduct.Id}): department(s) {givenIds}",
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);

            return missing == 0;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing department ACL for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Department", odooEntityId: odooProduct.Id);
            return false;
        }
    }

    /// <summary>
    /// Resolves an Odoo department id to a nop department: look up the Odoo department (id → store,
    /// name), resolve its nop store via the store mapping, then find the CW.Core department by
    /// (StoreId, Name). Cached per sync run. Returns null if it cannot be resolved.
    /// </summary>
    private async Task<Department> ResolveNopDepartmentAsync(int logEventId, int odooDeptId, int odooProductId)
    {
        if (_nopDepartmentCache.TryGetValue(odooDeptId, out var cached))
            return cached;

        Department resolved = null;

        if (_odooDeptById.TryGetValue(odooDeptId, out var odooDept) && odooDept.Store != null)
        {
            var name = (odooDept.Name ?? odooDept.DisplayName)?.Trim();

            if (_nopStoreIdByOdooStoreId.TryGetValue(odooDept.Store.Id, out var nopStoreId)
                && !string.IsNullOrWhiteSpace(name))
                resolved = await _multiStoreService.GetDepartmentByStoreAndNameAsync(nopStoreId, name);
        }

        if (resolved == null)
            await _odooLog.WarningAsync(
                $"_____Odoo department {odooDeptId} for product {odooProductId} could not be resolved to a nop department (run department sync first) — skipped",
                logEventId, entityType: "Department", odooEntityId: odooDeptId);

        _nopDepartmentCache[odooDeptId] = resolved;
        return resolved;
    }
```

### 5. An open product is never "unchanged"

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**REPLACE**, lines 409–410. Two lines become four.

**FIND**

```csharp
                var currentMarker = GetSyncMarker(odooProduct, tax);
                if (!string.IsNullOrEmpty(storedMarker) && string.Equals(storedMarker, currentMarker, StringComparison.Ordinal))
```

**WITH**

```csharp
                var currentMarker = GetSyncMarker(odooProduct, tax);
                // A product Odoo gives to departments and nop shows to everyone is never unchanged, whatever its marker says
                var openToEveryone = odooProduct.DepartmentIds is { Count: > 0 } && !existingProduct.SubjectToAcl;
                if (!openToEveryone && !string.IsNullOrEmpty(storedMarker) && string.Equals(storedMarker, currentMarker, StringComparison.Ordinal))
```

### 6. The cache keeps the department

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**REPLACE**, lines 103–104.

**FIND**

```csharp
    /// <summary>Per-run cache: Odoo department id → resolved nop department id (null = unresolved).</summary>
    private readonly Dictionary<int, int?> _nopDeptIdCache = new();
```

**WITH**

```csharp
    /// <summary>Per-run cache: Odoo department id → resolved nop department (null = unresolved).</summary>
    private readonly Dictionary<int, Department> _nopDepartmentCache = new();
```

### 7. The `using` line

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**REPLACE**, line 7. One line becomes two.

**FIND**

```csharp
using Nop.Plugin.CW.Core.Services.Catalog;
```

**WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Catalog;
```

## 6. Unit tests

Claude puts these in `Tests/CW.Tests` together with the change. Before it, 14 of them fail and would break the suite.

| Test | Today |
|---|---|
| **`ProductSyncDepartmentTests`** (17 cases) | |
| A product whose only department is refused is hidden and tried again (inactive / other store, new / existing product: 4 cases) | Fails |
| A refused department that becomes active is given at the next run | Fails |
| A product keeps to the departments that were given (one of three) | Fails |
| A product moved to a refused department leaves the old one and is hidden | Fails |
| An unknown and a refused department are both counted | Fails |
| A department without a customer role does not open the product, and is reported | Fails |
| A role an admin gave is kept when the department is refused, and the warning says so | Fails |
| A product left open by a failed save is hidden at the next run | Fails |
| A product shown to everyone by an earlier version is put right though nothing changed in Odoo | Fails |
| A product that had the department before it was archived keeps it | Passes |
| A department nop does not know still hides the product | Passes |
| Two departments of the same name are one in nop | Passes |
| A product without departments in Odoo stays open to everyone | Passes |
| A product whose departments are all given is synced | Passes |
| **`OdooProductDepartmentReadTests`** (4 cases) | |
| A product with only archived departments has them, and no archived variant | Fails |
| A page whose archived departments cannot be read is not answered | Fails |
| A page where no product lacks departments needs no second read (with and without products: 2 cases) | Passes |

The access rules in these tests are CW.Core's own `AclOverrideService` over lists, not a copy. The code is in the appendix.

## 7. Dev-site run

Against the stand-in for Odoo (`CWPlans/TestData/OdooStandIn/`, not in git). I have already changed it for this run: it leaves archived departments out unless it is asked for them, as Odoo does, and `change.pl` can
now change a department (`d19 active=false`) and a list (`estore_department_ids=[19,20]`).

The product is "Test Svg Image" (Odoo 9002, nop 1057), on the Summit store (Odoo 2, nop 5). Departments: 19 *Members* and 20 *Staff* of Summit, 17 *Staff* of Acme (nop store 3).

**Setup:** copy `data.json`; switch off the task *Odoo: send orders and read their status*; point *Odoo › Settings* at the stand-in; note the state of products 1056 and 1057 and of their categories.
Both are unpublished on purpose, and the first sync may publish them again.

"Hidden" means: the product is published, `SubjectToAcl` is 1, it has no record in `AclRecord`, and at the Summit store's address its page does not open for a visitor. "Touch" means `perl change.pl p9002 touch`.

| # | Step | Expected |
|---|---|---|
| T0 | Product sync, nothing changed | No product changes its access. Apart from 1056 and 1057, what was skipped before is still skipped |
| T1 | Give the product 17 (another store) and touch it, sync | Hidden. A warning names *Staff*, store 3, and says "no department (hidden)" |
| T2 | Sync again | *Updated* 1, the same warning, still hidden |
| T3 | Archive 19, department sync, give the product 19 only and touch it, product sync | Hidden. The warning says *Members* is inactive. `requests.log` has the second read, with `active_test` |
| T4 | Make 19 active again, department sync, product sync | Restricted to *Members*, no warning. The next sync skips it |
| T5 | Archive 19 again, department sync, touch the product, product sync | Still restricted to *Members*, no warning |
| T6 | Give the product 20 as well (`[19,20]`, 19 still archived) and touch it, sync | Restricted to *Staff* only, no warning. The next sync skips it |
| T7 | Give the product 20 and 17 and touch it, sync | Restricted to Summit's *Staff*. The warning says "1 of 2" |
| T8 | Give it 20 only and touch it, sync. Then take the department off on nop's product page, save, and sync | Open after the save. The sync restricts it again, although nothing changed in Odoo |
| T9 | Take every department away and touch it, sync | Open to everyone, no warning. The next sync skips it |

**Undo:** put `data.json` back, run the department and product syncs, check that 19 is active, unpublish 1056 and 1057 again, put the Odoo address and the task back.
**Left behind:** log lines, and new markers on products 1056 and 1057. No order is placed and no e-mail is sent.

**On the new staging** (this does not hold up the change, but case A is only proved there): archive a department that a test product has, change the product, sync, and check in the log that the product keeps it.

## 8. When it lands

- Reference §7: close O10, correct O6 (§4), and add P40 if you agree (§4.2). Add the rule and its limits to the reference, and the two test classes to §6.
- The next-chat starter: this item closed, P40 open, and the check on the new staging.
- Move this spec to `CWPlans/Deprecated/`.

## Appendix: the test code

**`Tests/CW.Tests/Integration.Odoo/ProductSyncRunTestsBase.cs`** (the shared base; the other test classes behave as before):

```diff
@@ -64,6 +64,13 @@ public abstract class ProductSyncRunTestsBase
     protected int _failingCombinationId;
     protected bool _mainPictureFails;
     protected bool _valuePicturesFail;
+    protected List<OdooDepartmentResponse> _odooDepartments = null!;
+    protected Dictionary<int, int> _nopStoreIds = null!;
+    protected IMultiStoreService _multiStores = null!;
+    protected IStoreMappingService _storeMappings = null!;
+    protected IAclOverrideService _acl = null!;
+    protected bool _savedSubjectToAcl;
+    protected bool _hidingFails;
 
     /// <summary>What nop makes of an image it has checked, such as a smaller copy</summary>
     protected static readonly byte[] CheckedImage = [9, 9];
@@ -107,6 +114,13 @@ public abstract class ProductSyncRunTestsBase
         _failingCombinationId = 0;
         _mainPictureFails = false;
         _valuePicturesFail = false;
+        _odooDepartments = new();
+        _nopStoreIds = new() { [2] = 5 };
+        _multiStores = Mock.Of<IMultiStoreService>();
+        _storeMappings = Mock.Of<IStoreMappingService>();
+        _acl = Mock.Of<IAclOverrideService>();
+        _savedSubjectToAcl = false;
+        _hidingFails = false;
         _options =
         [
             new ProductTemplateAttributeValueResponse { Id = 92, Name = "XXL", PriceExtra = 5, PtavActive = true, Attribute = new Many2One { Id = 9, Name = "Size" } },
@@ -145,7 +159,7 @@ public abstract class ProductSyncRunTestsBase
     protected Task<ProductSyncResult> RunAsync()
     {
         var odoo = new Mock<IOdooApiService>();
-        odoo.Setup(o => o.FetchDepartmentsAsync()).ReturnsAsync([]);
+        odoo.Setup(o => o.FetchDepartmentsAsync()).ReturnsAsync(() => _odooDepartments);
         odoo.Setup(o => o.FetchStoresAsync()).ReturnsAsync([new OdooStoreResponse { Id = 2, Active = true }]);
         odoo.Setup(o => o.FetchProductsAsync(It.IsAny<int>(), It.IsAny<int>()))
             .ReturnsAsync(new OdooRecordPage<OdooProductResponse>([_jacket], []));
@@ -169,7 +183,15 @@ public abstract class ProductSyncRunTestsBase
         var products = new Mock<IProductService>();
         products.Setup(p => p.GetProductByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => _products.FirstOrDefault(p => p.Id == id));
         products.Setup(p => p.InsertProductAsync(It.IsAny<Product>())).Callback<Product>(p => { p.Id = 1052; _products.Add(p); });
-        products.Setup(p => p.UpdateProductAsync(It.IsAny<Product>())).Callback(() => _productUpdates++);
+        products.Setup(p => p.UpdateProductAsync(It.IsAny<Product>())).Returns((Product product) =>
+        {
+            if (_hidingFails && product.SubjectToAcl)
+                return Task.FromException(new InvalidOperationException("deadlock"));
+
+            _productUpdates++;
+            _savedSubjectToAcl = product.SubjectToAcl;
+            return Task.CompletedTask;
+        });
 
         products.Setup(p => p.GetProductPicturesByProductIdAsync(1052)).ReturnsAsync(() => _pictures.ToList());
         products.Setup(p => p.InsertProductPictureAsync(It.IsAny<ProductPicture>())).Returns((ProductPicture picture) =>
@@ -320,7 +342,7 @@ public abstract class ProductSyncRunTestsBase
             });
 
         var storeMap = new Mock<IOdooStoreMapService>();
-        storeMap.Setup(s => s.GetNopStoreIdLookupAsync()).ReturnsAsync(new Dictionary<int, int> { [2] = 5 });
+        storeMap.Setup(s => s.GetNopStoreIdLookupAsync()).ReturnsAsync(() => _nopStoreIds);
 
         var log = new Mock<IOdooLogService>();
         log.Setup(l => l.ErrorAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
@@ -336,7 +358,7 @@ public abstract class ProductSyncRunTestsBase
         repository.Setup(r => r.Table).Returns(() => _products.AsQueryable());
 
         var taxes = new Mock<IOdooProductTaxService>();
-        taxes.Setup(t => t.LoadRulesAsync(new[] { 5 })).ReturnsAsync(() => new OdooProductTaxRules(
+        taxes.Setup(t => t.LoadRulesAsync(It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(_nopStoreIds.Values)))).ReturnsAsync(() => new OdooProductTaxRules(
             [new OdooTaxResponse { Id = 1, Name = "10% GST", Amount = 10, AmountType = "percent" }], _nopPricesIncludeTax,
             new TaxCategory { Id = 6, Name = "GST" }, [_nopRate]));
 
@@ -351,9 +373,9 @@ public abstract class ProductSyncRunTestsBase
         specifications.Setup(s => s.GetSpecificationAttributesByNameAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
             .ReturnsAsync(new PagedList<SpecificationAttribute>([], 0, 10));
 
-        return new ProductSyncService(products.Object, Mock.Of<IStoreMappingService>(), log.Object, attributes.Object,
+        return new ProductSyncService(products.Object, _storeMappings, log.Object, attributes.Object,
             pictures.Object, categories.Object, urls.Object, specifications.Object, odoo.Object,
-            storeMap.Object, Mock.Of<IMultiStoreService>(), Mock.Of<IAclOverrideService>(), generic.Object, repository.Object, parser.Object,
+            storeMap.Object, _multiStores, _acl, generic.Object, repository.Object, parser.Object,
             taxes.Object, new OrderableCombinationService(generic.Object, parser.Object, attributes.Object), _settings).SyncOdooProductsAsync(1);
     }
 
```

**`Tests/CW.Tests/Integration.Odoo/ProductSyncDepartmentTests.cs`** (new file):

```csharp
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Security;
using Nop.Core.Infrastructure;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// A product Odoo gives to departments is never shown to everyone because CW.Core refused them. The access rules are CW.Core's
/// own service over lists, so a change of its rules reaches these tests.
/// </summary>
[TestFixture]
public class ProductSyncDepartmentTests : ProductSyncRunTestsBase
{
    private const string Synced = "17|2026-11-30 01:50:16|tax 10% ex>inc category 6|1 variants DB55DA3FC309";
    private const int OtherRole = 3;

    private List<Department> _departments = null!;
    private List<AclRecord> _records = null!;

    [SetUp]
    public void DepartmentsAndAccess()
    {
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _odooDepartments =
        [
            new OdooDepartmentResponse { Id = 20, Name = "Staff", Active = true, Store = new Many2One { Id = 2, Name = "Summit" } },
            new OdooDepartmentResponse { Id = 21, Name = "Grounds", Active = false, Store = new Many2One { Id = 2, Name = "Summit" } },
            new OdooDepartmentResponse { Id = 30, Name = "Council staff", Active = true, Store = new Many2One { Id = 3, Name = "Coastal" } }
        ];
        _departments =
        [
            new Department { Id = 120, StoreId = 5, Name = "Staff", Active = true, CustomerRoleId = 17 },
            new Department { Id = 121, StoreId = 5, Name = "Grounds", Active = false, CustomerRoleId = 18 },
            new Department { Id = 130, StoreId = 4, Name = "Council staff", Active = true, CustomerRoleId = 19 }
        ];
        _records = [];
        _nopStoreIds[3] = 4;

        var multiStores = new Mock<IMultiStoreService>();
        multiStores.Setup(m => m.GetDepartmentsByStoreIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((int storeId, string name, int _, int _) => new PagedList<Department>(
                _departments.Where(d => d.StoreId == storeId && d.Name.Contains(name)).ToList(), 0, int.MaxValue));
        _multiStores = multiStores.Object;

        // The jacket is on Odoo store 2, nop store 5
        var storeMappings = new Mock<IStoreMappingService>();
        storeMappings.Setup(s => s.GetStoresIdsWithAccessAsync(It.IsAny<Product>())).ReturnsAsync([5]);
        _storeMappings = storeMappings.Object;

        var customers = new Mock<ICustomerOverrideService>();
        customers.Setup(c => c.GetDepartmentCustomerRoleIdsAsync())
            .ReturnsAsync(() => _departments.Where(d => d.CustomerRoleId.HasValue).Select(d => d.CustomerRoleId!.Value).ToHashSet());

        var records = new Mock<IRepository<AclRecord>>();
        records.Setup(r => r.Table).Returns(() => _records.AsQueryable());
        records.Setup(r => r.InsertAsync(It.IsAny<AclRecord>(), It.IsAny<bool>())).Callback((AclRecord record, bool _) => _records.Add(record));
        records.Setup(r => r.DeleteAsync(It.IsAny<AclRecord>(), It.IsAny<bool>())).Callback((AclRecord record, bool _) => _records.Remove(record));

        var departments = new Mock<IRepository<Department>>();
        departments.Setup(r => r.Table).Returns(() => _departments.AsQueryable());

        var database = new Mock<INopDataProvider>();
        database.Setup(d => d.UpdateEntityAsync(It.IsAny<Product>())).Callback((Product product) => _savedSubjectToAcl = product.SubjectToAcl);

        _acl = new AclOverrideService(new CatalogSettings(), customers.Object, database.Object, records.Object,
            Mock.Of<IStaticCacheManager>(), new Lazy<IWorkContext>(Mock.Of<IWorkContext>), departments.Object, _storeMappings,
            new Lazy<IPackNameCatalogGate>(Mock.Of<IPackNameCatalogGate>));
    }

    private Product Jacket => _products.Single();

    private int[] Roles => _records.Select(r => r.CustomerRoleId).Order().ToArray();

    [TestCase(21, "Grounds", true)]
    [TestCase(21, "Grounds", false)]
    [TestCase(30, "Council staff", true)]
    [TestCase(30, "Council staff", false)]
    public async Task A_product_whose_only_department_is_refused_is_hidden_and_tried_again(int odooDepartment, string name, bool isNew)
    {
        if (!isNew)
            SyncedBefore();
        _jacket.DepartmentIds = [odooDepartment];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue("Odoo restricts it, so it is not for everyone");
        _savedSubjectToAcl.Should().BeTrue("the shop reads the database");
        Roles.Should().BeEmpty();
        _attributes.GetValueOrDefault(MarkerKey).Should().NotBe(Synced);
        _warnings.Should().ContainSingle(line => line.Contains(name) && line.Contains("no department (hidden)") && line.Contains("retried next sync"));
        _information.Should().NotContain(line => line.Contains("Department ACL applied"));

        (await RunAsync()).Updated.Should().Be(1, "it is tried again");
        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task A_refused_department_that_becomes_active_is_given_at_the_next_run()
    {
        _jacket.DepartmentIds = [21];
        await RunAsync();

        _departments.Single(d => d.Id == 121).Active = true;
        await RunAsync();

        Roles.Should().Equal(18);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes[MarkerKey].Should().Be(Synced);
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_keeps_to_the_departments_that_were_given()
    {
        _jacket.DepartmentIds = [20, 21, 30];

        await RunAsync();

        Roles.Should().Equal(17);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
        _warnings.Should().ContainSingle(line => line.Contains("2 of 3") && line.Contains("Grounds") && line.Contains("Council staff")
            && line.Contains("restricted to department(s) 120 "));
    }

    [Test]
    public async Task A_product_that_had_the_department_before_it_was_archived_keeps_it()
    {
        SyncedBefore().SubjectToAcl = true;
        _records.Add(new AclRecord { EntityId = 1052, EntityName = nameof(Product), CustomerRoleId = 18 });
        _jacket.DepartmentIds = [21];

        await RunAsync();

        Roles.Should().Equal(18);
        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().NotContain(line => line.Contains("Grounds"));
    }

    [Test]
    public async Task A_department_without_a_customer_role_does_not_open_the_product()
    {
        _departments.Single(d => d.Id == 120).CustomerRoleId = null;
        _jacket.DepartmentIds = [20];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
        _warnings.Should().Contain(line => line.Contains("Staff") && line.Contains("no department (hidden)"));
    }

    [Test]
    public async Task A_department_nop_does_not_know_still_hides_the_product()
    {
        _jacket.DepartmentIds = [99];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
    }

    [Test]
    public async Task A_role_an_admin_gave_is_kept_when_the_department_is_refused()
    {
        SyncedBefore().SubjectToAcl = true;
        _records.Add(new AclRecord { EntityId = 1052, EntityName = nameof(Product), CustomerRoleId = OtherRole });
        _jacket.DepartmentIds = [21];

        await RunAsync();

        Roles.Should().Equal(OtherRole);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes[MarkerKey].Should().NotBe(Synced);
        _warnings.Should().ContainSingle(line => line.Contains("Grounds") && line.Contains("restricted to its other customer roles "));
    }

    [Test]
    public async Task A_product_moved_to_a_refused_department_leaves_the_old_one_and_is_hidden()
    {
        _jacket.DepartmentIds = [20];
        await RunAsync();
        Roles.Should().Equal(17);

        _jacket.DepartmentIds = [21];
        _jacket.WriteDate = "2026-12-01 08:00:00";
        await RunAsync();

        Roles.Should().BeEmpty();
        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task Two_departments_of_the_same_name_are_one_in_nop()
    {
        _odooDepartments.Add(new OdooDepartmentResponse { Id = 22, Name = "Staff", Active = true, Store = new Many2One { Id = 2, Name = "Summit" } });
        _jacket.DepartmentIds = [20, 22];

        await RunAsync();

        Roles.Should().Equal(17);
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task An_unknown_and_a_refused_department_are_both_counted()
    {
        _jacket.DepartmentIds = [99, 21];

        await RunAsync();

        _savedSubjectToAcl.Should().BeTrue();
        _warnings.Should().ContainSingle(line => line.Contains("2 of 2") && line.Contains("Grounds"));
    }

    [Test]
    public async Task A_product_left_open_by_a_failed_save_is_hidden_at_the_next_run()
    {
        SyncedBefore();
        _jacket.DepartmentIds = [21];
        _hidingFails = true;
        await RunAsync();
        _errors.Should().ContainSingle(line => line.Contains("department ACL"));
        _savedSubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().NotBe(Synced);

        // As the next run reads it from the database
        _hidingFails = false;
        Jacket.SubjectToAcl = false;
        await RunAsync();

        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task A_product_shown_to_everyone_by_an_earlier_version_is_put_right_though_nothing_changed_in_odoo()
    {
        await RunAsync();
        Jacket.SubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().Be(Synced);

        // As the earlier version left it: the department in Odoo, the marker saved, the product open
        _jacket.DepartmentIds = [20];
        (await RunAsync()).Updated.Should().Be(1);

        Roles.Should().Equal(17);
        Jacket.SubjectToAcl.Should().BeTrue();
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_without_departments_in_odoo_stays_open_to_everyone()
    {
        await RunAsync();

        Jacket.SubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().NotContain(line => line.Contains("department"));
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_whose_departments_are_all_given_is_synced()
    {
        _jacket.DepartmentIds = [20];

        await RunAsync();

        Roles.Should().Equal(17);
        _attributes[MarkerKey].Should().Be(Synced);
        _information.Should().ContainSingle(line => line.Contains("Department ACL applied") && line.Contains("120"));
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }
}
```

**`Tests/CW.Tests/Integration.Odoo/OdooProductDepartmentReadTests.cs`** (new file):

```csharp
using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The product read brings the departments of a product that has only archived ones, from a fake Odoo that leaves archived records out of every list
/// of ids unless the request says otherwise, as Odoo does.
/// </summary>
[TestFixture]
public class OdooProductDepartmentReadTests
{
    private const int Archived = 21;
    private const int ArchivedVariant = 421;

    private sealed class FakeOdoo(Dictionary<int, int[]> departments) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public bool SecondReadFails { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri!.AbsolutePath.Should().Be("/json/2/product.template/search_read");
            if (++Requests == 2 && SecondReadFails)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("{}") };

            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            var fields = body.GetProperty("fields").EnumerateArray().Select(f => f.GetString()!).ToHashSet();
            var archivedToo = body.TryGetProperty("context", out var context) && !context.GetProperty("active_test").GetBoolean();
            var ids = body.GetProperty("domain").EnumerateArray().Where(c => c[0].GetString() == "id")
                .SelectMany(c => c[2].EnumerateArray().Select(id => id.GetInt32())).ToList();

            var rows = departments.Where(p => ids.Count == 0 || ids.Contains(p.Key)).Select(p => new Dictionary<string, object>
            {
                ["id"] = p.Key,
                ["estore_department_ids"] = p.Value.Where(d => archivedToo || d != Archived),
                ["product_variant_ids"] = new[] { 420, ArchivedVariant }.Where(v => archivedToo || v != ArchivedVariant)
            }.Where(field => fields.Contains(field.Key)).ToDictionary());

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(rows), Encoding.UTF8, "application/json") };
        }
    }

    private static OdooApiService Service(FakeOdoo odoo)
    {
        var protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());
        var clients = new Mock<IHttpClientFactory>();
        clients.Setup(c => c.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(odoo, disposeHandler: false));

        return new OdooApiService(clients.Object, new OdooSettings { OdooUrl = "https://odoo.test", ApiKeyProtected = protector.Protect("key") },
            protector, NullLogger<OdooApiService>.Instance);
    }

    [Test]
    public async Task A_product_with_only_archived_departments_has_them_and_no_archived_variant()
    {
        var odoo = new FakeOdoo(new() { [42] = [Archived], [43] = [20, Archived], [44] = [] });

        var products = (await Service(odoo).FetchProductsAsync()).Records;

        products.Select(p => string.Join(",", p.DepartmentIds)).Should().Equal("21", "20", "");
        products.Should().OnlyContain(p => p.ProductVariantIds.SequenceEqual(new[] { 420 }));
        odoo.Requests.Should().Be(2, "one more read for the whole page");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_page_where_no_product_lacks_departments_needs_no_second_read(bool hasProducts)
    {
        var odoo = new FakeOdoo(hasProducts ? new() { [43] = [20, Archived] } : []);

        (await Service(odoo).FetchProductsAsync()).Records.Should().HaveCount(hasProducts ? 1 : 0);

        odoo.Requests.Should().Be(1);
    }

    [Test]
    public async Task A_page_whose_departments_cannot_be_read_is_not_answered()
    {
        var odoo = new FakeOdoo(new() { [42] = [Archived] }) { SecondReadFails = true };

        var act = () => Service(odoo).FetchProductsAsync();

        await act.Should().ThrowAsync<OdooApiException>();
    }
}
```
