# A product follows its category in Odoo (P38) — Odoo plugin spec

**Date:** 2026-12-29. **Tier 2.** **Status:** approved and applied 2026-12-29; the dev-site run (§6) passed, T0 to T8, the same day. It corrected one limit in §2.3 (the first category); the code did not change. Closed 2026-12-29. **Open item:** P38 of the plugin reference (§7).
**Version:** the plugin stays at `2026_12_23_DATA_2.6`. There is nothing to install: build and restart are enough.

**How to read the changes (§4).** All seven are in one file. The numbers are the apply order, and it goes from the bottom of the file to the top, so
no change moves the lines of the next. Each one is a **REPLACE** (FIND → REPLACE WITH, whole lines). Build once, after change 7.

---

## 1. What happens today

When a product moves to another category in Odoo, the next sync puts it in the new nop category and **leaves it in the old one too**. Customers find it in
both. The sync does not remember which category it added, and nop does not say who added one, so it could not tell which to take away.

## 2. The new rule

**The sync remembers, for each product, the nop category it gave it.** When the category in Odoo changes, the product joins the new one and leaves
the remembered one. **Every other category the product is in stays.**

| In Odoo | In nop, at the next sync |
|---|---|
| The product moves from "Jackets" to "Coats" | It joins Coats and leaves Jackets |
| The same, and an admin had also put it in "Sale" | It joins Coats, leaves Jackets, stays in Sale |
| Nothing changes | Nothing changes. A category an admin took off by hand is not put back until the product changes in Odoo, as today |

The new category is added before the old one is taken away. So if something fails half way, the product is in both until the next sync, never in none.

### 2.1 Where this goes further than what I proposed

**1. A category renamed in Odoo.** Odoo does not mark the products of a renamed category as changed, so today the sync does not notice. The new rule alone
would make that worse: each product would leave the old category only when it next changes, one by one, and the range would be split between
two categories. So the sync also compares the category's name for unchanged products, and **all its products move at the next sync**. Once a product has its
record, that costs no extra database query. The same happens when a category above it is renamed, because Odoo sends the whole path ("Outdoor / Jackets"): then
**every category below it is made again in nop**.

A category made by the sync starts bare: published, visible in every store and to every customer role, with no parent, picture, text or discount. **To keep the nop
category, rename it in nop to Odoo's new full name before the next sync.** The sync then finds it by its new name and moves nothing.

**2. A product with no category in Odoo.** Odoo 20 allows it, and a category deleted in Odoo leaves its products without one. The product **leaves the category the sync gave it**, and is then only in the ones an
admin added, or in none. In none, customers still find it by searching.

**3. A category an admin added that Odoo then names too.** An admin puts a product in Coats, and later Odoo moves it to Coats. From then on Coats counts as Odoo's
category, so if Odoo moves the product again, **it leaves Coats**. This is the one case where a category added by hand goes. I recommend it because
Odoo did say Coats. Keeping it would leave the product in an old category, which is the problem we are fixing.

### 2.2 Products synced before this change

They have no record yet. **The first sync after the update writes it**, without syncing the product in full: it is the category Odoo names now. A product
that was moved, or lost its category, in Odoo *before* that first sync keeps its old category, because nobody can tell who added it. So does a product that has no category
in Odoo at that moment. An admin takes the old one off by hand. This query lists the synced products that are in more than one category:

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

### 2.3 Limits

- **The old category stays in nop, even when it is empty.** The sync never deletes or unpublishes a category: it can have a picture, a text or a discount of
  its own. An admin unpublishes it.
- **After a rename the new category starts bare** (§2.1, point 1). This is already so today for every category the sync creates.
- **A product with a tax problem does not move** until its tax is right, because the sync skips it before anything else. A product on no active store does not move
  either, but nobody sees it; it catches up when it is back on one.
- **The first category.** nop uses a product's first category for the path shown above the product, and the dashboard uses it for *Spend by category*, past orders
  included. The sync gives its category display order 0 and nop's admin pages give 1 or more, so Odoo's category is first. Only a category that an admin set to
  display order 0 comes before it after a move.
- **What an admin set on the product inside the old category goes with it:** *Is featured product* and *Display order*.
- **Do not rename a synced category in nop** (the existing rule, reference §13.3). A product that then changes in Odoo gets the old name again, in a new
  category, and from now on it also leaves the renamed one.
- **The language of the Odoo user counts as a rename.** Odoo sends category names in the language of the integration user. Change it, and every product
  whose category has a translation moves.

## 3. How it works

The product gets a generic attribute `Odoo.Category`, in the form `{nop category id}|{name in Odoo}`, for example `18|Customised Products`. It sits next to the ones
the sync already keeps (`Odoo.ProductSyncMarker`, `Odoo.MainImageFingerprint`).

- **Two nop categories with the same name:** the product keeps the one it was given, even when an admin changes their order.
- **Full sync of a product** (new, or changed in Odoo): find or create the category, add the product to it, take it out of the recorded one if that is another,
  save the record.
- **Unchanged product:** the recorded name is compared with Odoo's. Only when they differ does the category step run. The product then counts as
  *Updated* if a category was added or taken away, else as *Skipped*.
- **When something fails:** the record is not saved, or it is saved without the name when only the category's web address failed. Either way it does not match,
  and the next sync tries again.

**Other ways considered**

| Way | Why not |
|---|---|
| Take the product out of every category but Odoo's | It removes the ones an admin added |
| Keep Odoo's category id too, and rename the nop category when Odoo renames its own | It would keep the picture and the limits. But the nop category can be one an admin made, or serve two Odoo categories, and the sync would rename it for both. Renaming it by hand first (§2.1) gives the same result |
| Treat a category as the sync's when its description says "Synced from Odoo" | The sync also uses categories that already existed, and an admin can edit the text or add such a category by hand |
| Put the category in the sync marker, so a rename syncs the product in full | It needs the record as well, and it would sync every product of the site in full once, pictures included |

**Also checked**

- nop's own events clear the caches when a product leaves a category, CW.Core's packname catalogue and bulk ordering included. The dashboard's
  figures follow within minutes.
- No other code of ours writes a product's categories.
- No code becomes dead. The old method is replaced whole.

## 4. Changes

All in `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`.

### 1. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — Which category is taken when two have the same name

**REPLACE, lines 826–835.** FIND:

```csharp
    /// <summary>
    /// Finds an existing nopCommerce <see cref="Category"/> by name, or creates a new one.
    /// </summary>
    private async Task<Category> FindOrCreateCategoryAsync(int logEventId, Many2One odooCategory)
    {
        var categoryName = odooCategory.Name.Trim();

        // nop answers every category whose name contains the text ("Cell phones" for "Phones"): take the one that is the same
        var existingCategory = (await _categoryService.GetAllCategoriesAsync(categoryName: categoryName, showHidden: true))
            .FirstOrDefault(category => string.Equals(category.Name?.Trim(), categoryName, StringComparison.OrdinalIgnoreCase));
```

REPLACE WITH:

```csharp
    /// <summary>
    /// Finds an existing nopCommerce <see cref="Category"/> by name, or creates a new one. Of several with the same name it takes
    /// the one the sync gave the product before (<paramref name="recordedCategoryId"/>), else the first nop lists.
    /// </summary>
    private async Task<Category> FindOrCreateCategoryAsync(int logEventId, Many2One odooCategory, int recordedCategoryId)
    {
        var categoryName = odooCategory.Name.Trim();

        // nop answers every category whose name contains the text ("Cell phones" for "Phones"): take the one that is the same
        var existingCategory = (await _categoryService.GetAllCategoriesAsync(categoryName: categoryName, showHidden: true))
            .Where(category => string.Equals(category.Name?.Trim(), categoryName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(category => category.Id == recordedCategoryId)
            .FirstOrDefault();
```

The start of `FindOrCreateCategoryAsync`, up to the search. The rest of the method stays. Depends on: change 2, which passes the new parameter.

### 2. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — The category step (the whole method)

**REPLACE, lines 729–798.** FIND:

```csharp
    /// <summary>
    /// Syncs the Odoo product category to nopCommerce.
    /// Odoo's <c>categ_id</c> is a Many2One field containing [id, "Category Name"].
    /// This method finds or creates the matching nopCommerce <see cref="Category"/>
    /// and ensures a <see cref="ProductCategory"/> mapping exists for the product.
    /// </summary>
    /// <returns>False when the step failed (logged): the product must then not be recorded as synced, so that the next run
    /// tries again. A product without a category in Odoo does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductCategoryAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        if (odooProduct.CategId == null)
        {
            await _odooLog.InformationAsync(
                $"_____No category assigned for Odoo product {odooProduct.Id}",
                logEventId, entityType: "Category", odooEntityId: odooProduct.Id);
            return true;
        }

        try
        {
            var odooCategoryName = odooProduct.CategId.Name?.Trim();
            if (string.IsNullOrWhiteSpace(odooCategoryName))
            {
                await _odooLog.WarningAsync(
                    $"_____Odoo category ID {odooProduct.CategId.Id} has no name — skipping category sync for product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id);
                return true;
            }

            // Step 1: Find or create the nopCommerce Category by name
            var nopCategory = await FindOrCreateCategoryAsync(logEventId, odooProduct.CategId);
            var urlSaved = await EnsureUrlAsync(logEventId, nopCategory, nopCategory.Name);

            // Step 2: Check if the product-category mapping already exists
            var existingMappings = await _categoryService.GetProductCategoriesByProductIdAsync(nopProduct.Id, showHidden: true);
            var alreadyMapped = existingMappings.Any(pc => pc.CategoryId == nopCategory.Id);

            if (alreadyMapped)
            {
                await _odooLog.InformationAsync(
                    $"_____Product {nopProduct.Id} is already mapped to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
                return urlSaved;
            }

            // Step 3: Create the product-category mapping
            var productCategory = new ProductCategory
            {
                ProductId = nopProduct.Id,
                CategoryId = nopCategory.Id,
                IsFeaturedProduct = false,
                DisplayOrder = 0
            };
            await _categoryService.InsertProductCategoryAsync(productCategory);

            await _odooLog.InformationAsync(
                $"_____Mapped product {nopProduct.Name} (ID: {nopProduct.Id}) to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);

            return urlSaved;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing category for product {odooProduct.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Category", odooEntityId: odooProduct.CategId?.Id);

            return false;
        }
    }
```

REPLACE WITH:

```csharp
    /// <summary>
    /// Which nop category the sync gave a product, stored with the product. An admin can put the product in more categories, and
    /// nop does not say who added which, so this tells the one to take away when Odoo moves the product.
    /// </summary>
    /// <param name="NopCategoryId">The nop category; 0 when the product has none in Odoo</param>
    /// <param name="OdooName">The name of the category in Odoo; empty when it has none, or when a step has to be tried again</param>
    private sealed record CategoryRecord(int NopCategoryId, string OdooName)
    {
        /// <summary>Reads the stored text; an empty record when nothing is stored, or nothing that can be read</summary>
        public static CategoryRecord Parse(string stored)
        {
            // The name comes last because it can hold any character
            var parts = (stored ?? string.Empty).Split('|', 2);

            return parts.Length == 2 && int.TryParse(parts[0], out var categoryId)
                ? new CategoryRecord(categoryId, parts[1])
                : new CategoryRecord(0, string.Empty);
        }

        /// <summary>The text to store</summary>
        public override string ToString() => $"{NopCategoryId}|{OdooName}";
    }

    /// <summary>
    /// Reads which nop category the sync gave a product.
    /// </summary>
    private async Task<CategoryRecord> GetCategoryRecordAsync(Product product) =>
        CategoryRecord.Parse(await _genericAttributeService.GetAttributeAsync<string>(product, OdooCategoryAttribute));

    /// <summary>
    /// Whether the sync already gave the product the category it has in Odoo, by the category's name, or already knows that it
    /// has none. False also for a product with a category in Odoo that was synced before the category was recorded.
    /// </summary>
    private async Task<bool> IsCategoryUpToDateAsync(Product product, OdooProductResponse odooProduct)
    {
        var record = await GetCategoryRecordAsync(product);
        var odooName = odooProduct.CategId?.Name?.Trim() ?? string.Empty;

        // A record of a category without its name is one to try again, also when the product now has no category in Odoo
        return string.Equals(record.OdooName, odooName, StringComparison.Ordinal) && (record.NopCategoryId > 0) == (odooName.Length > 0);
    }

    /// <summary>
    /// Puts the product in the nop category with the name of its Odoo category (<c>categ_id</c>), created when there is none, and
    /// takes it out of the one the sync gave it before. Categories an admin added stay. The new category is added before the
    /// old one is taken away, so a failure never leaves the product without either.
    /// </summary>
    /// <returns>Whether the step completed (false: the error is logged, and the product must not be recorded as synced, so that
    /// the next run tries again), and whether it changed the product's categories. A category without a name in Odoo counts as
    /// completed: trying again would not change that.</returns>
    private async Task<(bool Succeeded, bool Changed)> SyncProductCategoryAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        var changed = false;

        try
        {
            var record = await GetCategoryRecordAsync(nopProduct);

            if (odooProduct.CategId == null)
            {
                await _odooLog.InformationAsync(
                    $"_____No category assigned for Odoo product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.Id);

                if (record.NopCategoryId > 0)
                {
                    changed = await RemoveFromCategoryAsync(logEventId, nopProduct, record.NopCategoryId, odooProduct.Id);
                    await SaveCategoryRecordAsync(nopProduct, new CategoryRecord(0, string.Empty));
                }

                return (true, changed);
            }

            var odooCategoryName = odooProduct.CategId.Name?.Trim();
            if (string.IsNullOrWhiteSpace(odooCategoryName))
            {
                await _odooLog.WarningAsync(
                    $"_____Odoo category ID {odooProduct.CategId.Id} has no name — skipping category sync for product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id);
                return (true, false);
            }

            var nopCategory = await FindOrCreateCategoryAsync(logEventId, odooProduct.CategId, record.NopCategoryId);
            var urlSaved = await EnsureUrlAsync(logEventId, nopCategory, nopCategory.Name);

            var existingMappings = await _categoryService.GetProductCategoriesByProductIdAsync(nopProduct.Id, showHidden: true);
            if (existingMappings.Any(pc => pc.CategoryId == nopCategory.Id))
            {
                await _odooLog.InformationAsync(
                    $"_____Product {nopProduct.Id} is already mapped to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
            }
            else
            {
                await _categoryService.InsertProductCategoryAsync(new ProductCategory
                {
                    ProductId = nopProduct.Id,
                    CategoryId = nopCategory.Id,
                    IsFeaturedProduct = false,
                    DisplayOrder = 0
                });
                changed = true;

                await _odooLog.InformationAsync(
                    $"_____Mapped product {nopProduct.Name} (ID: {nopProduct.Id}) to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
            }

            if (record.NopCategoryId > 0 && record.NopCategoryId != nopCategory.Id)
                changed |= await RemoveFromCategoryAsync(logEventId, nopProduct, record.NopCategoryId, odooProduct.Id);

            // Without the name the record is never up to date, so an unchanged product tries the web address again too
            await SaveCategoryRecordAsync(nopProduct, new CategoryRecord(nopCategory.Id, urlSaved ? odooCategoryName : string.Empty));

            return (urlSaved, changed);
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing category for product {odooProduct.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Category", odooEntityId: odooProduct.CategId?.Id);

            return (false, changed);
        }
    }

    /// <summary>
    /// Takes a product out of a category the sync gave it. The category itself stays, even when it has no product left.
    /// </summary>
    /// <returns>Whether the product was in it: an admin can have taken it out already.</returns>
    private async Task<bool> RemoveFromCategoryAsync(int logEventId, Product product, int categoryId, int odooProductId)
    {
        var mappings = (await _categoryService.GetProductCategoriesByProductIdAsync(product.Id, showHidden: true))
            .Where(pc => pc.CategoryId == categoryId)
            .ToList();

        foreach (var mapping in mappings)
            await _categoryService.DeleteProductCategoryAsync(mapping);

        if (mappings.Count == 0)
            return false;

        var category = await _categoryService.GetCategoryByIdAsync(categoryId);
        await _odooLog.InformationAsync(
            $"_____Removed product {product.Name} (ID: {product.Id}) from category '{category?.Name}' (ID: {categoryId}): it is no longer its category in Odoo",
            logEventId, entityType: "Category", odooEntityId: odooProductId, nopEntityId: categoryId);

        return true;
    }

    /// <summary>
    /// Records which nop category the sync gave a product. Written only when it changed.
    /// </summary>
    private async Task SaveCategoryRecordAsync(Product product, CategoryRecord record)
    {
        if (await GetCategoryRecordAsync(product) != record)
            await _genericAttributeService.SaveAttributeAsync(product, OdooCategoryAttribute, record.ToString());
    }
```

One method becomes six members: the record `CategoryRecord` and the methods `GetCategoryRecordAsync`, `IsCategoryUpToDateAsync`, `SyncProductCategoryAsync` (the one replaced), `RemoveFromCategoryAsync` and `SaveCategoryRecordAsync`. Depends on: changes 1, 3, 4 and 7 (they do not compile without each other).

### 3. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — A new product reads the step's answer

**REPLACE, line 493.** FIND:

```csharp
            var categoryCreated = await SyncProductCategoryAsync(logEventId, product, odooProduct);
```

REPLACE WITH:

```csharp
            var categoryCreated = (await SyncProductCategoryAsync(logEventId, product, odooProduct)).Succeeded;
```

Depends on: change 2.

### 4. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — A changed product reads the step's answer

**REPLACE, line 466.** FIND:

```csharp
                var categorySynced = await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);
```

REPLACE WITH:

```csharp
                var categorySynced = (await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct)).Succeeded;
```

Depends on: change 2.

### 5. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — An unchanged product whose category was brought up to date counts as updated

**REPLACE, lines 440–445.** FIND:

```csharp
                    if (printName.Changed)
                    {
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), its print name attribute brought up to date.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }
```

REPLACE WITH:

```csharp
                    if (printName.Changed || category.Changed)
                    {
                        // A category step that stopped halfway has logged its own error
                        var broughtUpToDate = new List<string>();
                        if (printName.Changed)
                            broughtUpToDate.Add("print name attribute");
                        if (category is { Succeeded: true, Changed: true })
                            broughtUpToDate.Add("category");

                        if (broughtUpToDate.Count > 0)
                            await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), its {string.Join(" and ", broughtUpToDate)} brought up to date.",
                                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }
```

Depends on: change 6.

### 6. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — An unchanged product looks at its category

**REPLACE, line 416.** FIND:

```csharp
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax);
```

REPLACE WITH:

```csharp
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax);

                    // A category renamed in Odoo does not touch its products there. A failure (logged) is tried again on every run
                    var category = await IsCategoryUpToDateAsync(existingProduct, odooProduct)
                        ? (Succeeded: true, Changed: false)
                        : await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);
```

The same line, and four new ones after an empty line. Depends on: change 2.

### 7. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` — The name of the new attribute

**REPLACE, line 122.** FIND:

```csharp
    private const string OdooMainImageAttribute = "Odoo.MainImageFingerprint";
```

REPLACE WITH:

```csharp
    private const string OdooMainImageAttribute = "Odoo.MainImageFingerprint";

    /// <summary>
    /// Generic-attribute key storing which nop category the sync gave a product, see <see cref="CategoryRecord"/>.
    /// </summary>
    private const string OdooCategoryAttribute = "Odoo.Category";
```

The same line, and five new ones after an empty line. Depends on: nothing.

## 5. Unit tests

I add these to `Tests/CW.Tests` when the change is applied; there is nothing for you to do. `Integration.Odoo/ProductSyncCategoryTests.cs` is new, with 25 cases, and
the stand-in nop of `ProductSyncRunTestsBase.cs` learns to take a product out of a category.

- **Seen to fail first:** 15 of the first 17 failed on today's code. The other two check things that must not change.
- **The independent review found five faults in the first version,** all corrected and each with a test that failed before: two categories with the same name, a log line
  that reported a failed step as done, a rare case that never settled, a record that cannot be read, and a comment that was not true. The comment needs no test.
- **The new code broken on purpose** in eight ways. Two breaks went unnoticed at first (a name with the separator in it, and the record not cleared when Odoo takes
  the category away). One test is now stricter and one is new, and all eight are caught.
- **The whole suite in a copy of the repository, in one run:** 2,613 pass (2,588 before).
- No view changes, so there is no Razor to compile, and no constructor changes, so there is nothing new to register.

## 6. Test plan on the dev site

With the stand-in for Odoo, because the new staging is not here yet. You build, restart and sign in as the administrator at store 1. I do the rest.

**Side effects.** Everything below is put back at the end, unless it says otherwise.

- The Odoo address on *Odoo › Settings* points to the stand-in during the run.
- The two test products, "Test Many Variants" (1056) and "Test Svg Image" (1057), change category and are published. At the end they are unpublished and back in the
  categories they have now, changed on their admin pages.
- "Test Svg Image" is put in the category "Running" by hand.
- One database trigger, for T7 only, makes nop refuse to take a product out of a category.
- The sync makes two categories, "Test phones renamed" and "Test coats". They are published, so the shop can show them during the run; I unpublish them at the end.
- **What stays:** those two categories, unpublished, the new `Odoo.Category` attributes, and the sync log.

The eight real products have no category in the stand-in. They are in "Customised Products" from the old staging and have no record, so **they must stay there**; T8 checks it.

"Move" below means that the product's date in Odoo changes too, as in a real Odoo.

| # | Step | Expected |
|---|---|---|
| T0 | Sync, then sync again | Two updated, eight skipped: the two test products get their record and are published. 1056 stays in "Test workwear" and "Phones", since it was moved before this change. The second sync skips all ten |
| T1 | Move 1057 from "Test workwear" to "Phones"; sync | One updated, nine skipped. It is in "Phones" only; the admin pages of both categories show the same. The log names the category it left |
| T2 | Put 1057 in "Running" by hand on its admin page; move it to "Test coats"; sync | It is in "Running" and "Test coats" |
| T3 | Rename "Phones" to "Test phones renamed", **without** changing any product's date; sync twice | 1056 leaves "Phones" and joins the new one, counted updated; it stays in "Test workwear". The second sync skips all ten |
| T4 | Take the category of 1057 away, **without** changing its date, as when a category is deleted in Odoo; sync twice | One updated: it is in "Running" only. The second sync skips all ten |
| T5 | Move 1057 to "Running"; sync. Move it to "Test workwear"; sync | First "Running" only, then "Test workwear" only (§2.1, point 3) |
| T6 | Rename "Test phones renamed" to "Test phones again" in nop, then in the stand-in, without changing dates; sync | All ten skipped, and no new category: the way to keep a category when Odoo renames it (§2.1, point 1) |
| T7 | With the trigger on, move 1057 to "Test coats"; sync. Take the trigger away; sync twice | First: an error in the Odoo log that says "tried again at the next sync", and the product in both. Then in "Test coats" only. The last sync skips all ten |
| T8 | The eight real products, the Odoo log and nop's error log | Their categories are as before the run. The Odoo log has no error but T7's, and nop's log has no new error |

**Not covered:** a real Odoo. On the new staging, move one product and rename one category, and sync after each.

## 7. Documents, when it closes

- **Plugin reference:** a new §16 with the rule, the limits and the query; §7 P38 closed; §13.2–§13.4 and rule D5 in §2, which say how a category is given today; §6, the tests.
- **`CWPlans/Odoo_Integration_Guide.md`:** in 4.3 the row of `categ_id`, what an unchanged product still gets, and the SQL that lists the attributes; the list of open items.
- **`CWPlans/Odoo_Next_Chat_Starter.md`:** P38 closed, the check on the new staging, and the state of the test products and categories.
- **`CLAUDE.md` §3.2:** the Odoo row.
- This file moves to `CWPlans/Deprecated/`.
