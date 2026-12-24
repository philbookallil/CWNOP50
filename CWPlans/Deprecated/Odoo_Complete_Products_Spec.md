# Nothing left out of a synced product: every variant, its category and its image — Odoo plugin spec

**Date:** 2026-12-23. **Tier 2.** **Status:** the 14 changes approved and applied 2026-12-24; the dev-site run passed (§8).
**Closed 2026-12-24.** **Plugin version:** stays `2026_12_23_DATA_2.6` (nothing to
install: no resource, setting or table).

**Asked by:** P34 and P35 of the Odoo reference (§7), both found while building P14.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH**: replace exactly the FIND lines, whole lines, at the
line numbers given. Line numbers are counted in the file as it stands when the change is reached. The changes to one file are
listed bottom to top, so none moves the lines of the next. The numbers are the apply order. A file keeps the line endings it has.

---

## 1. What is wrong, and what changes

| | Today | After the change |
|---|---|---|
| **P34.** A product with more than 200 variants | Only 200 are read. The others are not in the shop, and nothing says so | All are read, 100 at a time |
| **P35.** Its category could not be saved | Logged, but the product counts as synced. It stays without a category until someone changes it in Odoo | Logged, and tried again at the next sync |
| **P35.** Its main image could not be saved | The same | The same |
| A new product or category was saved, but its web address was not (found in the review) | It never gets one | It gets one at the next sync |

P34 is worse since P14. Odoo lists the variants by their code, so changing a code can change which 200 are read. A variant that
drops out of the 200 is then taken for one that is no longer in Odoo, and loses its own price.

---

## 2. Four points behind the changes

### 2.1 An image nop cannot read must not count as a failure

nop cannot read some images, such as an SVG (reference P5). Trying again never changes that. If such an image counted as a
failure, its product would be fully synced again at **every** run, for ever.

So the sync now reads the image first and saves it after:

| | The log says | The product |
|---|---|---|
| nop cannot read it | "…is not an image nop can read (an SVG, for example), so it was not added." | counts as synced, without a picture, as today |
| It could not be saved (disk, database) | "…could not be saved, tried again at the next sync" | is synced again at the next run |

A product that has no category in Odoo, or no image, counts as synced, as today.

### 2.2 Variants are read from the last id on

Reading "the next 100 after position 100" can miss a variant: when one is archived in Odoo between two reads, the others move up
a place. Reading "the next 100 with an id above the last one" cannot. If a read fails half way, no variant is touched and the
product is tried again at the next sync.

The sync also stops asking for each variant's `image_1920`. It never used it, and it made Odoo send every picture twice.

### 2.3 Beyond the two items: the category that only contains the name (change 6)

The comment in the code says "exact name match", but nop's search answers every category whose name **contains** the text, and the
sync takes the first. An Odoo category "Phones" puts its products in nop's "Cell phones". Now it takes the category with the same
name (capital letters ignored), and creates it when there is none.

**The other side of it:** if an admin renamed "Jackets" to "Rain jackets" in nop, the sync still found it. Now it creates
"Jackets" again and adds the product to it. The name in nop has to stay the one in Odoo.

I put it here because it is in the step P35 changes. **Nothing else depends on it: to leave it out, skip change 6** and tell me,
so I take its two tests out and correct T4 and T6 of the test plan, which would then end in "Cell phones". I recommend keeping it. On the dev site nothing moves: all eight products are in "Customised
Products", which is an exact match.

### 2.4 Also beyond the two items: a missing web address

When the sync creates a product or a category, nop saves the record first and its web address after. If the second save fails, the
next run finds the record and carries on. P35's retry would then record the product as complete, with no address for its page.

So one small method, `EnsureUrlAsync`, gives an address to any product or category that has none, on create and on update (changes
5, 7, 9 and 10). An address that is already there is never touched. If saving one fails, the
other steps still run, and the product is tried again at the next sync. On the dev site none is missing.

---

## 3. What I looked at and leave as it is

- **Products that are incomplete today** (over 200 variants, or a category, image or web address that failed) are repaired at their next full
  sync, not by the update itself. A site last synced before version 2.6 does that by itself: every product is synced again at the
  first run. On a site already on 2.6, save the product in Odoo once. The dev site has none with that many variants (12 at most).
- **A product already in a wrong category** ("Cell phones") keeps it, and gets the right one too at its next full sync. Remove the
  wrong one by hand (P38).
- **Memory.** All the variants of one product are held together, with their pictures, while it is synced. That only matters with
  many hundreds of variants that each have a large picture of their own.
- **The other lists read from Odoo** have no limit, or are read page by page to the end.
- **A failed save can leave an unused picture** in nop's *Picture* table, one for each failed try. nop saves the row before the
  file.
- **A variant whose options have no match in nop** still does not count as a failure (P14's rule).
- **The views** do not change, so there is no Razor build for this one. No constructor or service registration changes either.

---

## 4. Found on the way, not changed here

These go to the reference's open list when this closes.

- **P37. The shop never shows the variants' own pictures.** The sync saves them, but nop only shows a variant's picture when it is
  also in the product's gallery, and the sync does not put it there. On the dev site all 47 are saved and none is in a
  gallery, so none can show in the shop, the cart or the admin. It is not part of P35 because it needs a decision: adding them to the gallery shows a customer up
  to ten more small pictures, most of them the same as the main one. **I recommend doing it next**, with one gallery picture for
  each *different* image. Until then a variant's picture that fails to save is not tried again: no one would see it either way.
- **P38. A product moved to another category in Odoo stays in the old one too.** The sync adds the new category and never
  removes one. To decide: an admin may have added categories by hand, and the sync cannot tell which are its own.
- **Dead code:** `ProductVariantResponse` has 250 properties, and the sync asks Odoo for nine of them. The rest are never filled, because the
  sync names the fields it wants. They can go in a clean-up of their own.

---

## 5. The changes

**Apply all 14, then build once.** The code does not build in between.

### Change 1: One reader for Odoo's images, which tells an unreadable image from a failed save

**Why:** nop's own insert reads the image and saves it in one call, so an SVG and a full disk look the same. Read first, the
two can be told apart. Replaces `DecodeBase64Image` and `InsertPicture`, which nothing else uses after changes 2 and 3.
Depends on: nothing. It does not build before changes 2 and 3.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 1966–1991)

```csharp
    private byte[] DecodeBase64Image(string base64)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64);
            return bytes.Length > 0 ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private async Task<Picture> InsertPicture(
        string name, byte[] imageBinary, string mimeType, string seoFilename)
    {
        //return new Picture();
        return await _pictureService.InsertPictureAsync(
            imageBinary,
            mimeType,
            seoFilename,
            altAttribute: name,
            titleAttribute: name,
            isNew: true,
            validateBinary: true);
    }
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Reads an Odoo image the way nop stores it: checked, and made smaller when it is above nop's maximum size. An image nop
    /// cannot read is logged here.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="base64Image">The image as Odoo sends it</param>
    /// <param name="description">What the image is, to begin the log line with</param>
    /// <param name="entityType">The type of the log line</param>
    /// <param name="odooEntityId">The Odoo record the image belongs to</param>
    /// <param name="nopEntityId">The nop record it is for</param>
    /// <returns>The image and its MIME type; a null image when nop cannot read it, such as an SVG</returns>
    private async Task<(byte[] Image, string MimeType)> ReadImageAsync(int logEventId, string base64Image, string description,
        string entityType, int odooEntityId, int nopEntityId)
    {
        try
        {
            var image = Convert.FromBase64String(base64Image);
            var mimeType = GetImageMimeType(image);

            return (await _pictureService.ValidatePictureAsync(image, mimeType, description), mimeType);
        }
        catch (Exception ex) when (ex is FormatException or NopException)
        {
            await _odooLog.WarningAsync($"_____{description} is not an image nop can read (an SVG, for example), so it was not added.",
                logEventId, fullMessage: ex.ToString(), entityType: entityType, odooEntityId: odooEntityId, nopEntityId: nopEntityId);

            return (null, null);
        }
    }

    /// <summary>
    /// Adds an image read by <see cref="ReadImageAsync"/> to nop's pictures.
    /// </summary>
    /// <param name="image">The image</param>
    /// <param name="mimeType">Its MIME type</param>
    /// <param name="name">The name of what it shows: its file name, alternative text and title</param>
    /// <returns>The picture</returns>
    private async Task<Picture> InsertPictureAsync(byte[] image, string mimeType, string name) =>
        await _pictureService.InsertPictureAsync(image, mimeType, await _pictureService.GetPictureSeNameAsync(name),
            altAttribute: name, titleAttribute: name, isNew: true, validateBinary: false);
```

### Change 2: The variant's image uses the reader

**Why:** `InsertPicture` is gone. What a variant's image does is unchanged (P37, §4). Two leftovers go with it: the fallback to
`Image1920`, which the only caller never reached, and a result and a parameter that nothing used. Depends on: change 1.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 1909–1943)

```csharp
    private async Task<bool> SyncVariantImageAsync(int logEventId,
        Product parentProduct, ProductVariantResponse variant, ProductAttributeCombination combination)
    {
        try
        {
            // Use variant-specific image if available, otherwise fall back to template image
            var imageData = !string.IsNullOrWhiteSpace(variant.ImageVariant1920)
                ? variant.ImageVariant1920
                : variant.Image1920;

            if (string.IsNullOrWhiteSpace(imageData))
                return false;

            var imageBinary = DecodeBase64Image(imageData);
            if (imageBinary == null) return false;

            var seoFilename = await _pictureService.GetPictureSeNameAsync(variant.DisplayName);
            var picture = await InsertPicture(variant.DisplayName, imageBinary, GetImageMimeType(imageBinary), seoFilename);
            if (picture == null) return false;

            var combinationPicture = new ProductAttributeCombinationPicture
            {
                PictureId = picture.Id,
                ProductAttributeCombinationId = combination.Id
            };
            await _productAttributeService.InsertProductAttributeCombinationPictureAsync(combinationPicture);
            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Failed to sync variant image for variant {variant.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Variant", odooEntityId: variant.Id);
            return false;
        }
    }
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Adds the own image of an Odoo variant to its new combination.
    /// </summary>
    private async Task SyncVariantImageAsync(int logEventId, ProductVariantResponse variant, ProductAttributeCombination combination)
    {
        try
        {
            var (image, mimeType) = await ReadImageAsync(logEventId, variant.ImageVariant1920,
                $"Odoo's image of variant '{variant.DisplayName}'", "Variant", variant.Id, combination.Id);
            if (image == null)
                return;

            var picture = await InsertPictureAsync(image, mimeType, variant.DisplayName);
            await _productAttributeService.InsertProductAttributeCombinationPictureAsync(new ProductAttributeCombinationPicture
            {
                PictureId = picture.Id,
                ProductAttributeCombinationId = combination.Id
            });
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Failed to sync variant image for variant {variant.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Variant", odooEntityId: variant.Id);
        }
    }
```

### Change 3: The main image step says whether it is finished

**Why:** P35, the image half. Both methods, `CheckMainImageOnUpdateAsync` and `SyncProductMainImageAsync`, are replaced.
Depends on: change 1.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 1849–1907)

```csharp
    /// only reported as a warning (once per change) — NOP's pictures are never replaced.
    /// </summary>
    private async Task CheckMainImageOnUpdateAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        try
        {
            var fingerprint = GetImageFingerprint(odooProduct);
            var pictures = await _productService.GetProductPicturesByProductIdAsync(product.Id);

            if (pictures.Count == 0 && !string.IsNullOrWhiteSpace(odooProduct.Image1920))
            {
                await SyncProductMainImageAsync(logEventId, product, odooProduct.Image1920, product.Name);
            }
            else
            {
                // No fingerprint yet (product synced before this check existed): record a baseline, no warning.
                var recorded = await _genericAttributeService.GetAttributeAsync<string>(product, OdooImageFingerprintAttribute);
                if (recorded != null && !string.Equals(recorded, fingerprint, StringComparison.Ordinal))
                    await _odooLog.WarningAsync(
                        $"Odoo's main image for product '{product.Name}' (ID: {product.Id}) has changed since NOP last saw it. NOP keeps its own images — update the picture manually if the new one is wanted.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            }

            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, fingerprint);
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Could not check the main image for product {product.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", nopEntityId: product.Id);
        }
    }

    private async Task SyncProductMainImageAsync(int logEventId, Product product, string base64Image, string productName)
    {
        try
        {
            var imageBinary = DecodeBase64Image(base64Image);
            if (imageBinary == null) return;

            var seoFilename = await _pictureService.GetPictureSeNameAsync(productName);
            var picture = await InsertPicture(productName, imageBinary, GetImageMimeType(imageBinary), seoFilename);
            if (picture == null) return;

            var productPicture = new ProductPicture
            {
                ProductId = product.Id,
                PictureId = picture.Id,
                DisplayOrder = 0
            };
            await _productService.InsertProductPictureAsync(productPicture);
            await _odooLog.InformationAsync($"_____Synced main image for product {product.Name} (Picture ID: {picture.Id})",
                logEventId, entityType: "Product", nopEntityId: product.Id);
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Failed to sync main product image for {product.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", nopEntityId: product.Id);
        }
    }
```

**REPLACE WITH**

```csharp
    /// only reported as a warning (once per change) — NOP's pictures are never replaced.
    /// </summary>
    /// <returns>False when the step failed (logged): the product must then not be recorded as synced.</returns>
    private async Task<bool> CheckMainImageOnUpdateAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        try
        {
            var imageSynced = true;
            var fingerprint = GetImageFingerprint(odooProduct);
            var pictures = await _productService.GetProductPicturesByProductIdAsync(product.Id);

            if (pictures.Count == 0 && !string.IsNullOrWhiteSpace(odooProduct.Image1920))
            {
                imageSynced = await SyncProductMainImageAsync(logEventId, product, odooProduct);
            }
            else
            {
                // No fingerprint yet (product synced before this check existed): record a baseline, no warning.
                var recorded = await _genericAttributeService.GetAttributeAsync<string>(product, OdooImageFingerprintAttribute);
                if (recorded != null && !string.Equals(recorded, fingerprint, StringComparison.Ordinal))
                    await _odooLog.WarningAsync(
                        $"Odoo's main image for product '{product.Name}' (ID: {product.Id}) has changed since NOP last saw it. NOP keeps its own images — update the picture manually if the new one is wanted.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            }

            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, fingerprint);

            return imageSynced;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Could not check the main image for product {product.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", nopEntityId: product.Id);

            return false;
        }
    }

    /// <summary>
    /// Adds Odoo's main image to a product that has no picture.
    /// </summary>
    /// <returns>False when the image could not be saved (logged): the product must then not be recorded as synced, so that
    /// the next run tries again. An image nop cannot read does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductMainImageAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        try
        {
            var (image, mimeType) = await ReadImageAsync(logEventId, odooProduct.Image1920,
                $"Odoo's main image of product '{product.Name}'", "Product", odooProduct.Id, product.Id);
            if (image == null)
                return true;

            var picture = await InsertPictureAsync(image, mimeType, product.Name);
            await _productService.InsertProductPictureAsync(new ProductPicture
            {
                ProductId = product.Id,
                PictureId = picture.Id,
                DisplayOrder = 0
            });
            await _odooLog.InformationAsync($"_____Synced main image for product {product.Name} (Picture ID: {picture.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____The main image of product '{product.Name}' (ID: {product.Id}) could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return false;
        }
    }
```

### Change 4: The call for a variant's image

**Why:** the parameter removed in change 2. Depends on: change 2.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (line 1663)

```csharp
                    await SyncVariantImageAsync(logEventId, parentProduct, variant, combination);
```

**REPLACE WITH**

```csharp
                    await SyncVariantImageAsync(logEventId, variant, combination);
```

### Change 5: A new category gets its web address one step later

**Why:** §2.4. The address moves to change 7, which also gives one to a category that an earlier run left without it.
Depends on: change 7, same build.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 811–818)

```csharp
        await _categoryService.InsertCategoryAsync(nopCategory);

        // Generate and save the SEO slug so the category has a proper URL
        var seName = await _urlRecordService.ValidateSeNameAsync(nopCategory, string.Empty, nopCategory.Name, ensureNotEmpty: true);
        await _urlRecordService.SaveSlugAsync(nopCategory, seName, 0);

        await _odooLog.InformationAsync(
            $"_____Created Category: '{nopCategory.Name}' (ID: {nopCategory.Id}, Slug: {seName})",
```

**REPLACE WITH**

```csharp
        await _categoryService.InsertCategoryAsync(nopCategory);

        await _odooLog.InformationAsync(
            $"_____Created Category: '{nopCategory.Name}' (ID: {nopCategory.Id})",
```

### Change 6: The nop category is the one with the same name

**Why:** §2.3. nop's search answers every category whose name **contains** the text, and the sync took the first one.
Depends on: nothing. **This change goes beyond P34 and P35, and nothing else depends on it.**

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 789–794)

```csharp
        // Search existing categories by exact name match
        var existingCategories = await _categoryService.GetAllCategoriesAsync(
            categoryName: categoryName, showHidden: true, pageSize: 1);

        if (existingCategories.Any())
            return existingCategories.First();
```

**REPLACE WITH**

```csharp
        // nop answers every category whose name contains the text ("Cell phones" for "Phones"): take the one that is the same
        var existingCategory = (await _categoryService.GetAllCategoriesAsync(categoryName: categoryName, showHidden: true))
            .FirstOrDefault(category => string.Equals(category.Name?.Trim(), categoryName, StringComparison.OrdinalIgnoreCase));

        if (existingCategory != null)
            return existingCategory;
```

### Change 7: The category step says whether it is finished

**Why:** P35, the category half. The FIND runs from the method's doc comment to the doc comment of the
method after it, and `EnsureUrlAsync` is added between the two (§2.4). Depends on: changes 5, 9, 10 and 11, same build.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 721–784)

```csharp
    /// and ensures a <see cref="ProductCategory"/> mapping exists for the product.
    /// </summary>
    private async Task SyncProductCategory(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        if (odooProduct.CategId == null)
        {
            await _odooLog.InformationAsync(
                $"_____No category assigned for Odoo product {odooProduct.Id}",
                logEventId, entityType: "Category", odooEntityId: odooProduct.Id);
            return;
        }

        try
        {
            var odooCategoryName = odooProduct.CategId.Name?.Trim();
            if (string.IsNullOrWhiteSpace(odooCategoryName))
            {
                await _odooLog.WarningAsync(
                    $"_____Odoo category ID {odooProduct.CategId.Id} has no name — skipping category sync for product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id);
                return;
            }

            // Step 1: Find or create the nopCommerce Category by name
            var nopCategory = await FindOrCreateCategoryAsync(logEventId, odooProduct.CategId);

            // Step 2: Check if the product-category mapping already exists
            var existingMappings = await _categoryService.GetProductCategoriesByProductIdAsync(nopProduct.Id, showHidden: true);
            var alreadyMapped = existingMappings.Any(pc => pc.CategoryId == nopCategory.Id);

            if (alreadyMapped)
            {
                await _odooLog.InformationAsync(
                    $"_____Product {nopProduct.Id} is already mapped to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
                return;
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
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing category for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Category", odooEntityId: odooProduct.CategId?.Id);
        }
    }

    /// <summary>
    /// Finds an existing nopCommerce <see cref="Category"/> by name, or creates a new one.
    /// Also generates and saves a valid SEO-friendly URL slug for new categories.
    /// </summary>
```

**REPLACE WITH**

```csharp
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

    /// <summary>
    /// Gives a product or a category its web address when it has none: a new one, and one that an earlier run created but
    /// stopped before giving it its address.
    /// </summary>
    /// <returns>False when the address could not be saved (logged): the product must then not be recorded as synced.</returns>
    private async Task<bool> EnsureUrlAsync<T>(int logEventId, T entity, string name) where T : BaseEntity, ISlugSupported
    {
        try
        {
            if (string.IsNullOrEmpty(await _urlRecordService.GetSeNameAsync(entity, 0)))
            {
                var seName = await _urlRecordService.ValidateSeNameAsync(entity, string.Empty, name, ensureNotEmpty: true);
                await _urlRecordService.SaveSlugAsync(entity, seName, 0);
            }

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"_____The web address of '{name}' could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: typeof(T).Name, nopEntityId: entity.Id);

            return false;
        }
    }

    /// <summary>
    /// Finds an existing nopCommerce <see cref="Category"/> by name, or creates a new one.
    /// </summary>
```

### Change 8: The marker waits for every step

**Why:** the parameter now stands for all the steps before this one, so its name and the comment say so. Depends on: nothing.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 509–520)

```csharp
    /// Applies the product's store visibility and department ACL, then records it as synced — but
    /// only when both resolved completely and the attributes/variants step completed
    /// (<paramref name="attributesSynced"/>). Otherwise no matching marker is saved, so it is
    /// re-processed on the next run (it stays restricted meanwhile; both visibility steps fail closed).
    /// </summary>
    private async Task SyncVisibilityAndMarkSyncedAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        OdooProductTax tax, bool attributesSynced)
    {
        var storesResolved = await SyncProductStoreMappingAsync(logEventId, product, odooProduct);
        var departmentsResolved = await SyncProductDepartmentsAsync(logEventId, product, odooProduct);

        if (storesResolved && departmentsResolved && attributesSynced)
```

**REPLACE WITH**

```csharp
    /// Applies the product's store visibility and department ACL, then records it as synced — but
    /// only when both resolved completely and every step before them completed: the web address, the main image, the attributes and
    /// variants, the print name and the category (<paramref name="earlierStepsSynced"/>). Otherwise no matching marker is
    /// saved, so it is re-processed on the next run (it stays restricted meanwhile; both visibility steps fail closed).
    /// </summary>
    private async Task SyncVisibilityAndMarkSyncedAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        OdooProductTax tax, bool earlierStepsSynced)
    {
        var storesResolved = await SyncProductStoreMappingAsync(logEventId, product, odooProduct);
        var departmentsResolved = await SyncProductDepartmentsAsync(logEventId, product, odooProduct);

        if (storesResolved && departmentsResolved && earlierStepsSynced)
```

### Change 9: A new product passes on the results of its image and category

**Why:** P35 on create, and the shared method for the web address. Depends on: changes 3, 7 and 8.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 472–492)

```csharp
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
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct, tax)).Succeeded;

            // Sync category
            await SyncProductCategory(logEventId, product, odooProduct);

            // Sync store mapping (estore_ids) and department ACL (estore_department_ids)
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, tax, attributesCreated && printNameCreated);
```

**REPLACE WITH**

```csharp
            var urlCreated = await EnsureUrlAsync(logEventId, product, product.Name);
            await _odooLog.InformationAsync($"Product created: {product.Name} (SKU: {product.Sku}, ID: {product.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            // Sync main image
            var imageCreated = string.IsNullOrWhiteSpace(odooProduct.Image1920)
                || await SyncProductMainImageAsync(logEventId, product, odooProduct);
            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, GetImageFingerprint(odooProduct));
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants, then the print-name attribute
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct, tax)).Succeeded;

            // Sync category
            var categoryCreated = await SyncProductCategoryAsync(logEventId, product, odooProduct);

            // Sync store mapping (estore_ids) and department ACL (estore_department_ids)
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, tax,
                urlCreated && imageCreated && attributesCreated && printNameCreated && categoryCreated);
```

### Change 10: A changed product passes them on too

**Why:** P35 on update, and a web address for a product left without one. Depends on: changes 3, 7 and 8.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (lines 456–462)

```csharp
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct, tax);
                await SaveSingleVariantIdAsync(existingProduct, odooProduct);
                await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                await SyncProductCategory(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax, attributesSynced && printNameSynced);
```

**REPLACE WITH**

```csharp
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct, tax);
                var urlSynced = await EnsureUrlAsync(logEventId, existingProduct, existingProduct.Name);
                await SaveSingleVariantIdAsync(existingProduct, odooProduct);
                var imageSynced = await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                var categorySynced = await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax,
                    urlSynced && imageSynced && attributesSynced && printNameSynced && categorySynced);
```

### Change 11: The namespace of `ISlugSupported`

**Why:** change 7 needs it. Depends on: nothing.

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**FIND** (line 3)

```csharp
using Nop.Core.Domain.Media;
```

**REPLACE WITH**

```csharp
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Seo;
```

### Change 12: Run Diagnostics no longer asks for the field the sync stopped reading

**Why:** the list says what the sync needs, and change 13 stops reading `image_1920` of a variant. Depends on: nothing.

`Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**FIND** (line 842)

```csharp
            "qty_available", "free_qty", "product_template_attribute_value_ids", "image_variant_1920", "image_1920" }),
```

**REPLACE WITH**

```csharp
            "qty_available", "free_qty", "product_template_attribute_value_ids", "image_variant_1920" }),
```

### Change 13: Every variant is read, 100 at a time

**Why:** P34. The two parameters it loses, `limit` and `offset`, were accepted and ignored. Depends on: change 14, same build.

`Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**FIND** (lines 357–389)

```csharp
    /// <summary>
    /// Retrieves a list of product variants for the specified product template asynchronously.
    /// </summary>
    /// <param name="productId">The identifier of the product template to retrieve variants for.</param>
    /// <param name="limit">The maximum number of product variants to return.</param>
    /// <param name="offset">The number of product variants to skip before starting to collect the result set.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of product variant responses.</returns>
    public async Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId, int limit = 100, int offset = 0)
    {
        var endpoint = $"{_settings.OdooUrl}/json/2/product.product/search_read";

        var bodyObj = new
        {
            // Only the fields the variant sync reads. Without a list Odoo returns every product.product
            // field (~175 KB per product, the image at five sizes), and each one must then match the
            // response class exactly — one Odoo-side type change (e.g. "tracking" = false) failed the
            // whole product's variants.
            fields = new[] { "id", "display_name", "active", "default_code", "barcode", "lst_price",
                "qty_available", "product_template_attribute_value_ids", "image_variant_1920", "image_1920" },
            domain = new object[] { new object[] { "product_tmpl_id", "=", productId } },
            limit = 200,
        };

        var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);
        var response = await SendRequestAsync(endpoint, json);
        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return JsonSerializer.Deserialize<List<ProductVariantResponse>>(content, _jsonOptions)
            ?? new List<ProductVariantResponse>();
    }
```

**REPLACE WITH**

```csharp
    /// <inheritdoc/>
    public async Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId)
    {
        const int pageSize = 100;
        var variants = new List<ProductVariantResponse>();

        while (true)
        {
            // From the last id read on, not by position: a variant archived in Odoo between two reads would move the next
            // ones up a place, and one of them would be missed
            var page = await CallAsync<List<ProductVariantResponse>>("product.product", "search_read", new
            {
                // Only the fields the variant sync reads. Without a list Odoo returns every product.product
                // field (~175 KB per product, the image at five sizes), and each one must then match the
                // response class exactly — one Odoo-side type change (e.g. "tracking" = false) failed the
                // whole product's variants.
                fields = new[] { "id", "display_name", "active", "default_code", "barcode", "lst_price",
                    "qty_available", "product_template_attribute_value_ids", "image_variant_1920" },
                domain = new object[]
                {
                    new object[] { "product_tmpl_id", "=", productId },
                    new object[] { "id", ">", variants.LastOrDefault()?.Id ?? 0 }
                },
                limit = pageSize,
                order = "id"
            });

            variants.AddRange(page);

            if (page.Count < pageSize)
                return variants;
        }
    }
```

### Change 14: The interface

**Why:** the signature of change 13. Depends on: change 13, same build.

`Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`

**FIND** (line 54)

```csharp
    Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId, int limit = 100, int offset = 0);
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Fetches every active variant (<c>product.product</c>) of a product template, however many there are. Read-only.
    /// </summary>
    /// <param name="productId">The id of the Odoo template</param>
    /// <returns>The variants, in the order of their ids</returns>
    Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId);
```

---

## 6. Tests

I update `Tests/CW.Tests/Integration.Odoo` when the changes are applied. The two go together: the current tests do not build with
change 14.

- **New `OdooVariantReadTests`** (9 cases): 0 to 250 variants all read once; one archived between two reads hides no other; a read
  that fails half way gives no half list; each picture asked for once.
- **New `ProductSyncRetryTests`** (18 cases): an image or a category that failed is tried again, once, for a new and for a synced
  product; an image nop cannot read is not; a picture already in nop is kept; the category with the same name is taken; a missing
  web address is given at the next run, and failing to save one stops no other step; variants that cannot be read leave those in nop as they are.
- **`ProductSyncRunTestsBase`** is new and holds the fake Odoo and nop that were inside `ProductSyncTaxTests`, whose tests stay
  as they are.

**Result on a copy of the repository with every change applied: 2,381 pass, 0 fail** (2,354 before, 27 new). With the old
behaviour put back piece by piece, 19 of the new cases fail; the other 8 guard what was already right.

### Test plan on the dev site

With the stand-in for Odoo again. It gets two more products, a "Phones" and a "Test workwear" category, and it learns to answer
variants page by page, as Odoo does. Each change made in its data also changes the product's `write_date`, as in Odoo.
**Side effects:** the Odoo address on
*Odoo › Settings* changes for the run and is put back; the two test products and the two categories stay in nop,
switched off at the end (nothing is deleted). For T4 and T5 a temporary database trigger makes nop's save fail, and is removed
right after.

| # | Step | Expected |
|---|---|---|
| T0 | Product sync with nothing changed | Eight skipped as unchanged |
| T1 | Sync a new product with 230 variants (23 colours, 10 sizes) | 230 combinations, each linked to its own Odoo variant and priced. Three requests for variants |
| T2 | Open its product page and choose the last variant, then sync again | Its own price and SKU. The sync skips the product |
| T3 | Sync a new product whose image is an SVG, twice | One warning that names the product; no picture; the second run skips it |
| T4 | Trigger on `Product_Category_Mapping`; move the 230-variant product to "Phones" in Odoo's data, sync. Remove the trigger, sync twice | An error "tried again at the next sync"; then updated and in "Phones" (and still in "Test workwear", P38); then skipped |
| T5 | Trigger on `Picture`; give the T3 product a PNG in Odoo's data, sync. Remove the trigger, sync twice | A warning "could not be saved"; then updated, with its picture; then skipped |
| T6 | Look at the categories after T4 | A new category "Phones" with its own web address; nop's "Cell phones" got no product |
| T7 | *Run Diagnostics* | `product.product` still allowed |

---

## 7. Documents, when it closes

Odoo reference: D14, P5 and §12.2 (the marker), §6 (tests), §7 (P34 and P35 closed, P37 and P38 added); the integration guide and
the next-chat starter; the `CLAUDE.md` row. This spec then moves to `CWPlans/Deprecated/`.

---

## 8. The dev-site run of 2026-12-24

All eight steps passed at the first try, against the stand-in for Odoo.

| # | Result |
|---|---|
| T0 | Eight skipped as unchanged |
| T1 | 230 combinations with 230 different Odoo links, in three requests. Price 59 + 15% = $67.85 |
| T2 | The product page shows the bulk-order grid, 23 colours by 10 sizes, every cell open to order. The last one is TMV-23-6XL at $67.85. The next sync skipped the product |
| T3 | One warning that names the product, no picture; the second run skipped it |
| T4 | The error "tried again at the next sync", with the marker `unfinished`; then updated and in "Phones", still in "Test workwear" too (P38); then skipped |
| T5 | The warning "could not be saved"; then updated, with its picture; then skipped |
| T6 | "Phones" is a category of its own, with the address `phones`. "Cell phones" still has only its five demo products |
| T7 | `product.product` "Allowed: read"; `image_1920` no longer asked for variants |

**Put back:** the Odoo address; both triggers removed; the eight products' prices unchanged; no error in nop's log.
**Left, unpublished:** products 1056 and 1057, categories 19 and 20.
**Not shown:** the paged read against a real Odoo. One product sync on the new staging confirms it.
