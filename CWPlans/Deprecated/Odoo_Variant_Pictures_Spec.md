# The right picture for each colour — Odoo plugin spec

**Date:** 2026-12-24. **Tier 2.** **Status:** the seven changes approved and applied 2026-12-28; the dev-site run
passed (Odoo reference §14.6). **Closed 2026-12-28.** **Plugin version:** stays `2026_12_23_DATA_2.6` (nothing to
install: no resource, setting or table).

**Asked by:** P37 of the Odoo reference (§7). Eduardo chose one gallery picture for each different image (2026-12-24).

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH**: replace exactly the FIND lines, whole lines, at the
line numbers given. They are all in one file and listed bottom to top, so none moves the lines of the next. The numbers are the
apply order. The file only compiles with all seven in place. It keeps the line endings it has.

---

## 1. What is wrong, and what changes

The sync saves a picture for each variant, but nop shows a variant's picture only when it is also in the product's gallery. The
sync never put it there. So a customer who chooses White still sees the navy polo, in the shop, the cart and the order.

| | Today | After the change |
|---|---|---|
| Choosing White on the product page | The main picture stays | The white picture |
| A white polo in the cart, and on order pages that show pictures | The main picture | The white picture |
| The gallery (the small pictures under the main one) | The main picture only | The main picture, then one for each *different* image |
| Pictures saved in nop | One for each variant, five copies of the same one for five sizes | One for each different image |

**On the dev site** the 47 variants carry only 11 different images, and 8 of those are the main pictures the products already
have. So the galleries grow by 3 pictures, not 47:

| Product | Variants | Pictures in the gallery |
|---|---|---|
| Acme Club Polo | 10 (navy, white) | 2 |
| Summit Staff Polo | 10 (white, navy) | 2 |
| Acme Cap | 2 (navy, black) | 2 |
| The other five | 5 each, one colour | 1, as today |

---

## 2. How it works

### 2.1 The rules

1. Variants with the same image in Odoo share one picture in nop. It goes to the end of the gallery, so the main picture stays
   first.
2. **A variant that looks like the product in Odoo gets the product's main picture.** It needs that link: when a customer goes from
   White to Navy and Navy has no picture of its own, nop leaves the white one on screen.
3. When *every* variant looks like the product (one colour), nothing is linked. nop then shows the first picture, also after an
   admin replaces it.
4. **A variant that has a picture in nop keeps it.** After the first one, nop owns the pictures, as with the main image.
   **One exception, a colour photographed later:** until then it shows the main picture (rule 2). Once Odoo has its own image, the
   next full sync gives it that one. An admin who chose the main picture, and only that one, for a colour with its own image in Odoo
   sees that choice undone: the sync cannot tell the two apart. I think a colour stuck on the wrong photo is the worse of the two.
5. A new size of White takes the picture most white variants have in nop. A new size of the colour that looks like the product
   takes the main picture.
6. The picture is named after the product and the options its variants share: "Acme Club Polo, White". Today it carries one
   variant's name, "…S, White".

**How the sync knows the main picture.** It remembers, for each main image a product has had in Odoo, which nop picture shows it. This
goes in the product attribute that already holds the main image's fingerprint, so there is nothing to install. A product synced by
an earlier version has only the fingerprint: its first picture is taken to be that image.

- When an admin replaced the main picture in nop (deleted it and put another one first), the variants that need it get the new first
  picture.
- When an admin only deleted it, the first picture may now be another colour's. A picture that a variant with another image shows is
  never used: the variants get Odoo's main image again.
- When Odoo's main image was replaced, the new one is added for the variants that need it. The log still says that the image changed.

*This replaced my first design, which took the first picture, or the one most variants show, for the main one. The review found
cases where that gave a colour another colour's picture for good.*

### 2.2 A failure is tried again

A variant's picture that could not be saved was not tried again, because no one saw it either way. Now it is, like the main image
and the category. A new picture goes into the gallery last, after its variants are linked, so
a failed try leaves no extra picture there. When a colour is moving from the main picture to its own (rule 4) and that fails half
way, the variants already moved have no picture until the next sync. An image nop cannot
read (an SVG) is still a warning and not a failure.

When the **main** image could not be saved, the variants' pictures wait for the next sync. Otherwise the white picture would be the
first in the gallery, and so become the product's main picture.

### 2.3 Beyond what P37 asked: the colour gets the picture too

A variant is only known once the colour *and* the size are chosen. Until then nop looks at the picture of the **colour**. CW's
returns pages and the options of a replacement look only there.

So the sync also gives each colour its picture (`SyncOptionPicturesAsync`). It does not know which option is the colour. It takes the
option that decides the picture: every one of its values has one image, and the images differ. A size that comes in navy and in white
decides nothing. A colour that has a picture keeps it.

**I recommend keeping it.** Without it the picture changes only after the size is chosen, and a returned white polo shows the navy
one. To leave this part out, tell me before you approve: I take out one method, its call and its tests.

**The bulk-order grid does not change.** For an option it shows the colour swatch first and a picture only when there is no swatch,
and Odoo gives every colour one. On a product page that shows the grid, the customer finds the white picture in the gallery under the
main one, and then in the cart.

---

## 3. What I looked at and leave as it is

- **Products synced before this change** get their pictures at their next full sync. On a site already on version 2.6 a product that
  did not change in Odoo is skipped, so save it in Odoo once. On the new staging every product is new, so nothing is needed.
- **The 47 pictures saved so far** stay in the database, not used and not seen. They are about 4 KB each. The new code does not make
  more of them, except one for each failed try, as with the main image.
- **A variant's image that changes later in Odoo is not taken over**, by rule 4, and the log does not say so (for the main image it
  does). To take the new one, delete that colour's old picture from the product's gallery in nop. The next full sync of the product
  brings Odoo's. A colour that shows the main picture gets its new image by itself (rule 4).
- **The other side of that:** a variant's picture an admin deletes comes back at the next full sync while Odoo has it. To be rid of
  it, remove it in Odoo, or give the variant another picture.
- **A product with no main image, or one nop cannot read,** gets a variant's picture as its first one, instead of no picture. A main
  image Odoo gets later is then added only for the variants that look like it, at the end of the gallery.
- **When a main picture is deleted in nop, the next one becomes the product's first**, in the catalogue too. If the sync adds Odoo's
  main image again for its variants, it goes to the end. The admin sets the display order.
- **To give the main colour a better photo in nop**, delete the old main picture, or tick the new one on its variants. Only putting
  the new one first is not enough: choosing Navy would show the old one again. After Odoo's main image changed, tick it on the
  variants: they would otherwise get Odoo's new image.
- **A main image that changed in Odoo before this version** cannot be recognised: the earlier version stored the new image's
  fingerprint and kept the old picture. A colour that looks like the new image then gets the old picture. The Odoo log has a line
  "has changed since NOP last saw it" for each such product: the dev site has none, and the new staging starts clean.
- **A variant with no image of its own and no picture in nop shows Odoo's main image, also when that is another colour's**, as Odoo
  itself does.
- **A visitor who opens a variant in the moment between its link and its picture** may see the main picture until nop's cache ends.
  It is rare, and it ends by itself.
- **A change of a variant's image alone** may not reach nop until the product itself is saved in Odoo (reference O4).
- **Catalogue pages** show the first picture only, unless nop's *Display all pictures on catalog pages* is on (off on the dev site).
- **Time:** one small read for each variant, and only for products whose variants differ. Each different image is decoded once,
  where today it is once per variant.
- **The views** do not change, so there is no Razor build for this one. No constructor or service registration changes either.

---

## 4. Found on the way, not changed here

Nothing new. P36, P38 and P39 stay open as they are.

---

## 5. The changes

### Change 1: The main image is remembered, and the variants' pictures are one step

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 1867–1976. Depends on: changes 2 to 7; the file compiles once all are in.

The four members from `GetImageFingerprint` to `SyncVariantImageAsync` are replaced: the first three change, the last one goes. New are `MainImageRecord`, `VariantPictures`, `NoImage`, `SyncVariantPicturesAsync`, `IsStandIn`, `MostShown`, `InsertVariantPictureAsync` and `SyncOptionPicturesAsync`.

**FIND**

```csharp
    /// <summary>
    /// A fingerprint of the Odoo template's main image ("none" when it has none), stored when the
    /// product is synced so a later change in Odoo can be detected without keeping the image itself.
    /// </summary>
    private static string GetImageFingerprint(OdooProductResponse odooProduct) =>
        string.IsNullOrWhiteSpace(odooProduct.Image1920)
            ? "none"
            : Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(odooProduct.Image1920)));

    /// <summary>
    /// Odoo sets a product's first image; after that NOP owns its images. On update: a product with
    /// no picture yet gets Odoo's image as its first one; otherwise a change to Odoo's main image is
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

**REPLACE WITH**

```csharp
    /// <summary>
    /// What the sync knows of a product's main image, stored with the product: the image last seen in Odoo, and which nop
    /// picture shows each main image Odoo has had. nop owns the pictures after the first one, so the gallery alone does not tell
    /// which of them came from Odoo's main image.
    /// </summary>
    private sealed class MainImageRecord
    {
        /// <summary>The fingerprint of the main image Odoo had when the product was last synced</summary>
        public string LastSeen { get; set; }

        /// <summary>The nop picture of each main image, by its fingerprint; 0 for an image that has none</summary>
        public Dictionary<string, int> Pictures { get; } = new();

        /// <summary>Reads the stored text; null when nothing is stored</summary>
        public static MainImageRecord Parse(string stored)
        {
            if (string.IsNullOrEmpty(stored))
                return null;

            var parts = stored.Split('|');
            var record = new MainImageRecord { LastSeen = parts[0] };
            foreach (var picture in parts.Skip(1).Select(part => part.Split(':')))
                record.Pictures[picture[0]] = int.Parse(picture[1]);

            return record;
        }

        /// <summary>The text to store</summary>
        public override string ToString() =>
            string.Join('|', Pictures.Select(picture => $"{picture.Key}:{picture.Value}").Prepend(LastSeen));
    }

    /// <summary>
    /// A variant of a nop product and the pictures it shows.
    /// </summary>
    private sealed class VariantPictures
    {
        public int CombinationId { get; init; }

        /// <summary>The variant in Odoo; null when it is not active there, or was added in nop</summary>
        public ProductVariantResponse Variant { get; init; }

        /// <summary>The fingerprint of the image the variant shows in Odoo: its own, else the product's main one</summary>
        public string Image { get; init; }

        /// <summary>The variant's pictures that are in the product's gallery; nop shows the first</summary>
        public List<ProductAttributeCombinationPicture> Links { get; init; }

        /// <summary>The picture nop shows for the variant, this run's change included; 0 for none</summary>
        public int PictureId { get; set; }
    }

    /// <summary>What <see cref="GetImageFingerprint"/> answers for no image</summary>
    private const string NoImage = "none";

    /// <summary>
    /// A fingerprint of an Odoo image, stored so that the image can be recognised later without keeping it.
    /// </summary>
    private static string GetImageFingerprint(string base64Image) =>
        string.IsNullOrWhiteSpace(base64Image)
            ? NoImage
            : Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(base64Image)));

    /// <summary>
    /// Odoo sets a product's first image; after that NOP owns its images. On update: a product with
    /// no picture yet gets Odoo's image as its first one; otherwise a change to Odoo's main image is
    /// only reported as a warning (once per change) — NOP's pictures are never replaced.
    /// </summary>
    /// <returns>What is known of the main image; null when the step failed (logged): the product must then not be recorded as
    /// synced.</returns>
    private async Task<MainImageRecord> CheckMainImageOnUpdateAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        try
        {
            var imageSynced = true;
            var fingerprint = GetImageFingerprint(odooProduct.Image1920);
            var pictures = await _productService.GetProductPicturesByProductIdAsync(product.Id);

            // Nothing stored (product synced before this check existed): record a baseline, no warning.
            var mainImage = MainImageRecord.Parse(await _genericAttributeService.GetAttributeAsync<string>(product, OdooMainImageAttribute))
                ?? new MainImageRecord { LastSeen = fingerprint };

            // Synced when only the image last seen was stored: the product's first picture is that image
            if (mainImage.Pictures.Count == 0)
                mainImage.Pictures[mainImage.LastSeen] = pictures.FirstOrDefault()?.PictureId ?? 0;

            if (pictures.Count == 0)
                imageSynced = await SyncProductMainImageAsync(logEventId, product, odooProduct, mainImage);
            else if (!string.Equals(mainImage.LastSeen, fingerprint, StringComparison.Ordinal))
                await _odooLog.WarningAsync(
                    $"Odoo's main image for product '{product.Name}' (ID: {product.Id}) has changed since NOP last saw it. NOP keeps its own images — update the picture manually if the new one is wanted.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            mainImage.LastSeen = fingerprint;
            await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, mainImage.ToString());

            return imageSynced ? mainImage : null;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Could not check the main image for product {product.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", nopEntityId: product.Id);

            return null;
        }
    }

    /// <summary>
    /// Adds Odoo's main image to a product that has no picture, and notes in <paramref name="mainImage"/> which picture it is.
    /// </summary>
    /// <returns>False when the image could not be saved (logged): the product must then not be recorded as synced, so that
    /// the next run tries again. No image, or one nop cannot read, does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductMainImageAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        MainImageRecord mainImage)
    {
        var fingerprint = GetImageFingerprint(odooProduct.Image1920);
        if (fingerprint == NoImage)
        {
            mainImage.Pictures[fingerprint] = 0;
            return true;
        }

        try
        {
            var (image, mimeType) = await ReadImageAsync(logEventId, odooProduct.Image1920,
                $"Odoo's main image of product '{product.Name}'", "Product", odooProduct.Id, product.Id);
            if (image == null)
            {
                mainImage.Pictures[fingerprint] = 0;
                return true;
            }

            var picture = await InsertPictureAsync(image, mimeType, product.Name);
            await _productService.InsertProductPictureAsync(new ProductPicture
            {
                ProductId = product.Id,
                PictureId = picture.Id,
                DisplayOrder = 0
            });
            mainImage.Pictures[fingerprint] = picture.Id;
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

    /// <summary>
    /// Gives every variant without a picture the one it has in Odoo. nop shows a variant's picture only when it is in the
    /// product's gallery, so each different image is added there once, after the pictures the product has, and the variants
    /// that share it are linked to the same one. A variant that has a picture keeps it: after the first one nop owns them. Only
    /// the main picture, which a variant shows while Odoo has no image of its own for it, makes way for that image.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="odooProduct">The Odoo product, for its main image</param>
    /// <param name="mainImage">What is known of the product's main image</param>
    /// <param name="variants">The product's variants in Odoo</param>
    /// <param name="templateAttrValues">The product's options in Odoo</param>
    /// <param name="attrValueLookup">The nop option of each Odoo option</param>
    /// <returns>False when a picture could not be saved (logged): the product must then not be recorded as synced</returns>
    private async Task<bool> SyncVariantPicturesAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        MainImageRecord mainImage, List<ProductVariantResponse> variants, List<ProductTemplateAttributeValueResponse> templateAttrValues,
        Dictionary<int, int> attrValueLookup)
    {
        var mainFingerprint = GetImageFingerprint(odooProduct.Image1920);
        var activeVariants = variants.Where(variant => variant.Active).ToList();

        // They all look like the product: nop shows its first picture for a variant without one
        if (activeVariants.All(variant => string.IsNullOrWhiteSpace(variant.ImageVariant1920) || variant.ImageVariant1920 == odooProduct.Image1920))
            return true;

        try
        {
            var gallery = (await _productService.GetProductPicturesByProductIdAsync(product.Id)).ToList();
            var variantByLink = activeVariants.ToDictionary(variant => OdooLink(variant.Id));
            var shown = new List<VariantPictures>();
            foreach (var combination in await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id))
            {
                var variant = variantByLink.GetValueOrDefault(combination.ManufacturerPartNumber ?? string.Empty);
                var links = (await _productAttributeService.GetProductAttributeCombinationPicturesAsync(combination.Id))
                    .Where(link => gallery.Any(picture => picture.PictureId == link.PictureId))
                    .ToList();
                shown.Add(new VariantPictures
                {
                    CombinationId = combination.Id,
                    Variant = variant,
                    Image = variant == null ? null
                        : string.IsNullOrWhiteSpace(variant.ImageVariant1920) ? mainFingerprint : GetImageFingerprint(variant.ImageVariant1920),
                    Links = links,
                    PictureId = links.FirstOrDefault()?.PictureId ?? 0
                });
            }

            // The picture of Odoo's main image. When that one was deleted in nop, the product's first picture took its place,
            // unless it is the picture of a variant with another image. A main image not seen before has no picture yet.
            var mainPictureId = mainImage.Pictures.GetValueOrDefault(mainFingerprint);
            if (mainImage.Pictures.ContainsKey(mainFingerprint) && gallery.All(picture => picture.PictureId != mainPictureId))
            {
                mainPictureId = gallery.FirstOrDefault()?.PictureId ?? 0;
                if (shown.Any(variant => variant.Image != mainFingerprint && variant.Links.Any(link => link.PictureId == mainPictureId)))
                    mainPictureId = 0;
            }

            foreach (var variantsOfImage in shown.Where(variant => variant.Variant != null).GroupBy(variant => variant.Image))
            {
                var isMainImage = variantsOfImage.Key == mainFingerprint;
                var toLink = variantsOfImage
                    .Where(variant => variant.PictureId == 0
                        || (!isMainImage && IsStandIn(mainImage, variant.Links.Select(link => link.PictureId).ToList(), variant.Image)))
                    .ToList();
                if (toLink.Count == 0)
                    continue;

                var pictureId = isMainImage ? mainPictureId : MostShown(variantsOfImage.Except(toLink));

                // An image that was the product's main one has its picture already
                if (pictureId == 0 && mainImage.Pictures.TryGetValue(variantsOfImage.Key, out var knownPictureId)
                    && gallery.Any(picture => picture.PictureId == knownPictureId))
                    pictureId = knownPictureId;

                var isNewPicture = pictureId == 0 && variantsOfImage.Key != NoImage;
                if (isNewPicture)
                    pictureId = await InsertVariantPictureAsync(logEventId, product, odooProduct,
                        variantsOfImage.Select(variant => variant.Variant).ToList(), isMainImage, templateAttrValues);

                // No image in Odoo, or one nop cannot read
                if (pictureId == 0)
                    continue;

                foreach (var variant in toLink)
                {
                    var link = new ProductAttributeCombinationPicture
                    {
                        Id = variant.Links.FirstOrDefault()?.Id ?? 0,
                        PictureId = pictureId,
                        ProductAttributeCombinationId = variant.CombinationId
                    };
                    if (link.Id == 0)
                        await _productAttributeService.InsertProductAttributeCombinationPictureAsync(link);
                    else
                        await _productAttributeService.UpdateProductAttributeCombinationPictureAsync(link);

                    variant.PictureId = pictureId;
                }

                // Into the gallery last: when a link above fails, the next run adds the image again, and a picture that is not in
                // the gallery is not shown
                if (isNewPicture)
                {
                    var productPicture = new ProductPicture
                    {
                        ProductId = product.Id,
                        PictureId = pictureId,
                        DisplayOrder = gallery.Count == 0 ? 0 : gallery.Max(picture => picture.DisplayOrder) + 1
                    };
                    await _productService.InsertProductPictureAsync(productPicture);
                    gallery.Add(productPicture);
                }

                if (isMainImage && mainImage.Pictures.GetValueOrDefault(mainFingerprint) != pictureId)
                {
                    mainImage.Pictures[mainFingerprint] = pictureId;
                    await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, mainImage.ToString());
                }

                await _odooLog.InformationAsync(
                    $"_____{toLink.Count} variant(s) of {product.Name} got {(isNewPicture ? "a new picture" : "a picture the product has")} (Picture ID: {pictureId})",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            }

            await SyncOptionPicturesAsync(shown, mainImage, templateAttrValues, attrValueLookup, gallery);

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____The variants' pictures of product '{product.Name}' (ID: {product.Id}) could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return false;
        }
    }

    /// <summary>
    /// Whether a variant or an option shows the picture of a main image only because Odoo had no image of its own for it: that
    /// picture is the only one it has, and it holds another image than the one Odoo has now.
    /// </summary>
    private static bool IsStandIn(MainImageRecord mainImage, List<int> pictureIds, string image) =>
        pictureIds.Count == 1
        && mainImage.Pictures.ContainsValue(pictureIds[0])
        && mainImage.Pictures.GetValueOrDefault(image) != pictureIds[0];

    /// <summary>
    /// The picture most of the variants show, the lowest identifier on a draw; 0 when none of them has a picture.
    /// </summary>
    private static int MostShown(IEnumerable<VariantPictures> variants) =>
        variants
            .Where(variant => variant.PictureId != 0)
            .GroupBy(variant => variant.PictureId)
            .OrderByDescending(variantsOfPicture => variantsOfPicture.Count())
            .ThenBy(variantsOfPicture => variantsOfPicture.Key)
            .FirstOrDefault()?.Key ?? 0;

    /// <summary>
    /// Adds the image that some of a product's variants share to nop's pictures, named after the product and the options those
    /// variants have in common ("Staff Polo, White").
    /// </summary>
    /// <returns>The picture's identifier; 0 when nop cannot read the image (logged)</returns>
    private async Task<int> InsertVariantPictureAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        List<ProductVariantResponse> variants, bool isMainImage, List<ProductTemplateAttributeValueResponse> templateAttrValues)
    {
        var commonOptions = templateAttrValues
            .Where(value => variants.All(variant => variant.ProductTemplateAttributeValueIds?.Contains(value.Id) == true))
            .Select(value => value.Name ?? value.DisplayName ?? "Unknown");
        var name = string.Join(", ", commonOptions.Prepend(product.Name));

        var (image, mimeType) = await ReadImageAsync(logEventId, isMainImage ? odooProduct.Image1920 : variants[0].ImageVariant1920,
            $"Odoo's image of '{name}'", "Product", odooProduct.Id, product.Id);

        return image == null ? 0 : (await InsertPictureAsync(image, mimeType, name)).Id;
    }

    /// <summary>
    /// Gives the values of the option that decides the picture, such as the colour, the picture their variants show, so that the
    /// picture also follows a customer who chose the colour and no size yet. An option decides it when each of its values has
    /// one image in Odoo and the images differ. A value keeps the picture it has, except a main one once Odoo has an image for it.
    /// </summary>
    /// <param name="shown">The product's variants and the pictures they show</param>
    /// <param name="mainImage">What is known of the product's main image</param>
    /// <param name="templateAttrValues">The product's options in Odoo</param>
    /// <param name="attrValueLookup">The nop option of each Odoo option</param>
    /// <param name="gallery">The product's gallery</param>
    private async Task SyncOptionPicturesAsync(List<VariantPictures> shown, MainImageRecord mainImage,
        List<ProductTemplateAttributeValueResponse> templateAttrValues, Dictionary<int, int> attrValueLookup, List<ProductPicture> gallery)
    {
        foreach (var option in templateAttrValues.GroupBy(value => value.Attribute.Id))
        {
            var variantsByValue = option
                .Select(value => (value.Id, Variants: shown
                    .Where(variant => variant.Variant?.ProductTemplateAttributeValueIds?.Contains(value.Id) == true)
                    .ToList()))
                .Where(value => value.Variants.Count > 0)
                .ToList();

            if (variantsByValue.Any(value => value.Variants.DistinctBy(variant => variant.Image).Count() > 1)
                || variantsByValue.DistinctBy(value => value.Variants[0].Image).Count() < 2)
                continue;

            foreach (var (odooValueId, variants) in variantsByValue)
            {
                var pictureId = MostShown(variants);
                if (pictureId == 0 || !attrValueLookup.TryGetValue(odooValueId, out var valueId))
                    continue;

                var links = (await _productAttributeService.GetProductAttributeValuePicturesAsync(valueId))
                    .Where(link => gallery.Any(picture => picture.PictureId == link.PictureId))
                    .ToList();
                if (links.Count > 0 && (links[0].PictureId == pictureId
                    || !IsStandIn(mainImage, links.Select(link => link.PictureId).ToList(), variants[0].Image)))
                    continue;

                var newLink = new ProductAttributeValuePicture
                {
                    Id = links.FirstOrDefault()?.Id ?? 0,
                    PictureId = pictureId,
                    ProductAttributeValueId = valueId
                };
                if (newLink.Id == 0)
                    await _productAttributeService.InsertProductAttributeValuePictureAsync(newLink);
                else
                    await _productAttributeService.UpdateProductAttributeValuePictureAsync(newLink);
            }
        }
    }
```

### Change 2: A new variant no longer saves a picture by itself

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 1690–1695. Depends on: change 1.

These four lines go, the empty one after them included. The two lines around them stay.

**FIND**

```csharp

                // Sync variant image
                if (!string.IsNullOrWhiteSpace(variant.ImageVariant1920))
                    await SyncVariantImageAsync(logEventId, variant, combination);

                synced++;
```

**REPLACE WITH**

```csharp

                synced++;
```

### Change 3: The step runs after the variants

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, line 1074. Depends on: changes 1 and 4.

**FIND**

```csharp
                return await SyncProductVariantsAsync(logEventId, nopProduct, variants, templateAttrValues, attributeMappingLookup, attrValueLookup, tax);
```

**REPLACE WITH**

```csharp
                var variantsSynced = await SyncProductVariantsAsync(logEventId, nopProduct, variants, templateAttrValues, attributeMappingLookup, attrValueLookup, tax);

                // Step 4: Give the variants their pictures
                return mainImage != null
                    && await SyncVariantPicturesAsync(logEventId, nopProduct, odooProduct, mainImage, variants, templateAttrValues, attrValueLookup)
                    && variantsSynced;
```

### Change 4: It waits when the main image could not be saved

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 938–956. Depends on: change 1. Its two callers are changes 5 and 6.

**FIND**

```csharp
    /// <summary>
    /// Orchestrates attribute creation and variant sync for a product.
    /// 
    /// Odoo structure:
    ///   product.template → has attribute_line_ids (ProductTemplateAttributeLine)
    ///     each line → links one attribute (e.g. "Color") with specific values for this product
    ///   product.template.attribute.value → the actual values (e.g. "Red", "Blue") per template
    ///   product.product (variants) → each has product_template_attribute_value_ids
    ///
    /// nopCommerce structure:
    ///   ProductAttribute → global attribute definition (e.g. "Color")
    ///   ProductAttributeMapping → links attribute to a specific product
    ///   ProductAttributeValue → values under a mapping (e.g. "Red", "Blue")
    ///   ProductAttributeCombination → a specific variant with AttributesXml
    /// </summary>
    /// <returns>False when the step failed as a whole, or for one of the variants (the error is logged); the product
    /// must then not be recorded as synced, or the next run would skip it as unchanged and what failed would never be
    /// created, or would keep a price from before the product's tax was known.</returns>
    private async Task<bool> SyncAttributesAndVariants(int logEventId, Product nopProduct, OdooProductResponse odooProduct, OdooProductTax tax)
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Orchestrates attribute creation, variant sync and the variants' pictures for a product.
    /// 
    /// Odoo structure:
    ///   product.template → has attribute_line_ids (ProductTemplateAttributeLine)
    ///     each line → links one attribute (e.g. "Color") with specific values for this product
    ///   product.template.attribute.value → the actual values (e.g. "Red", "Blue") per template
    ///   product.product (variants) → each has product_template_attribute_value_ids
    ///
    /// nopCommerce structure:
    ///   ProductAttribute → global attribute definition (e.g. "Color")
    ///   ProductAttributeMapping → links attribute to a specific product
    ///   ProductAttributeValue → values under a mapping (e.g. "Red", "Blue")
    ///   ProductAttributeCombination → a specific variant with AttributesXml
    /// </summary>
    /// <param name="mainImage">What is known of the product's main image; null when it could not be saved: the variants' pictures
    /// then wait for the next run, because the first picture in the gallery is the product's main one</param>
    /// <returns>False when the step failed as a whole, for one of the variants or for their pictures (the error is logged); the product
    /// must then not be recorded as synced, or the next run would skip it as unchanged and what failed would never be
    /// created, or would keep a price from before the product's tax was known.</returns>
    private async Task<bool> SyncAttributesAndVariants(int logEventId, Product nopProduct, OdooProductResponse odooProduct, OdooProductTax tax,
        MainImageRecord mainImage)
```

### Change 5: A new product: note its main picture, and pass it on

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 479–486. Depends on: changes 1 and 4.

**FIND**

```csharp
            // Sync main image
            var imageCreated = string.IsNullOrWhiteSpace(odooProduct.Image1920)
                || await SyncProductMainImageAsync(logEventId, product, odooProduct);
            await _genericAttributeService.SaveAttributeAsync(product, OdooImageFingerprintAttribute, GetImageFingerprint(odooProduct));
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants, then the print-name attribute
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax);
```

**REPLACE WITH**

```csharp
            // Sync main image
            var createdMainImage = new MainImageRecord { LastSeen = GetImageFingerprint(odooProduct.Image1920) };
            var imageCreated = await SyncProductMainImageAsync(logEventId, product, odooProduct, createdMainImage);
            await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, createdMainImage.ToString());
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants, then the print-name attribute
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax, imageCreated ? createdMainImage : null);
```

### Change 6: A changed product does the same

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 460–465. Depends on: changes 1 and 4.

**FIND**

```csharp
                var imageSynced = await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                var categorySynced = await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax,
                    urlSynced && imageSynced && attributesSynced && printNameSynced && categorySynced);
```

**REPLACE WITH**

```csharp
                var mainImage = await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax, mainImage);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                var categorySynced = await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax,
                    urlSynced && mainImage != null && attributesSynced && printNameSynced && categorySynced);
```

### Change 7: The attribute holds more than the fingerprint now

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 117–121. Depends on: changes 1, 5 and 6, which use the new name.

Only the C# name changes. The stored key stays, so what earlier versions stored is still read.

**FIND**

```csharp
    /// <summary>
    /// Generic-attribute key storing a fingerprint of the Odoo main image last seen for a product,
    /// see <see cref="GetImageFingerprint"/>.
    /// </summary>
    private const string OdooImageFingerprintAttribute = "Odoo.MainImageFingerprint";
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Generic-attribute key storing what the sync knows of a product's main image, see <see cref="MainImageRecord"/>.
    /// </summary>
    private const string OdooMainImageAttribute = "Odoo.MainImageFingerprint";
```

---

## 6. Tests

I update `Tests/CW.Tests/Integration.Odoo` when the changes are applied:

- **New `ProductSyncVariantPictureTests`** (41 cases): each rule of §2.1, with its exception; main images
  replaced, deleted or added later, in Odoo and in nop; an admin's own choices; the colour's picture, and when an option decides nothing; a
  product synced before; a link or a gallery picture that could not be saved, tried again, half way too; no main image; an image nop cannot read.
- **`ProductSyncRunTestsBase`**: its fake nop answers only pictures that are in the gallery, as nop does, and its product can have
  several options. The other sync tests stay as they are.

**Result on a copy of the repository with every change applied: 2,422 pass, 0 fail** (2,381 before, 41 new). I also broke the new code
in 28 places, one at a time. Each time at least one test failed.

### Test plan on the dev site

With the stand-in for Odoo again. nop still has the pictures the real staging sent, so the stand-in answers with those.
**Side effects:** the Odoo address on *Odoo › Settings* changes for the run and is put back. The three products with two colours keep
their new pictures, which is what this change is for. The sync publishes the two test products (1056 and 1057) again; I unpublish both
at the end. "Test Many Variants" is put in store 1 for T4, and taken out after. The cart lines are removed. For T5 a temporary database
trigger makes nop's save fail, and is removed right after. *Print name attribute* stays not set on the settings page, as it is now, so
the sync leaves the products' print name boxes alone. For T9 I impersonate the customer of order 5042, once, at the end. Acme Cap's
main picture is a new copy after T8, put back as its first. The photo uploaded for T7 is deleted. I change pictures on nop's
admin pages, never in the database, where nop's cache would hide the change from the sync. I open the product pages as the admin, who also sees products of other stores.

| # | Step | Expected |
|---|---|---|
| T0 | Product sync with nothing changed, twice | Eight skipped and the two test products published again; then ten skipped |
| T1 | Mark the eight products as saved in Odoo, sync | Three products get one new picture each. The 22 variants of those three have a picture, the other 25 none of their own. Navy, White and Black have theirs. Then a second sync skips all |
| T2 | Summit Staff Polo's page (it takes a print name, so it shows nop's own options): choose Navy, then a size, then White | The picture changes with each colour, before the size is chosen, and goes back to white. Two small pictures under it |
| T3 | Give three colours of "Test Many Variants" their own image, sync; add an 11th size to one of them, sync (marked as saved in Odoo each time) | Three new pictures, 230 variants linked, the other 20 colours to the main one; the new size shows its colour's picture and the gallery does not grow |
| T4 | Put two colours of that product in the cart; open order 5045 in the admin, which has a navy Staff Polo | Each line shows its own colour |
| T5 | Trigger on `ProductAttributeCombinationPicture`, for inserts and updates, that refuses one variant in the middle of a fourth colour; give that colour its image (until now it showed the main one), mark the product as saved in Odoo, sync twice. Remove the trigger, sync twice | Two warnings "tried again at the next sync", and the gallery does not grow; then one new picture, and that colour shows it; then skipped |
| T6 | In nop, give one size of the first colour of "Test Many Variants" the picture of the second; mark the product as saved in Odoo, sync | The variant keeps the picture the admin chose |
| T7 | Upload a photo in nop and give it, and only it, to every variant of Acme Club Polo; mark it as saved in Odoo, sync. Then put the links back and delete the photo | All keep the photo and the gallery does not grow |
| T8 | Delete the main picture of Acme Cap in nop; mark it as saved in Odoo, sync | Navy gets Odoo's main image again, not the black one |
| T9 | Impersonate the customer of order 5042 and open their returns in store 1, the order's store (a navy Staff Polo, whose main picture is the white one) | The navy picture |

After T1 and T8, one read-only query checks that no product has two rows of the main image attribute:

```sql
SELECT EntityId, COUNT(*) FROM GenericAttribute
WHERE KeyGroup = 'Product' AND [Key] = 'Odoo.MainImageFingerprint'
GROUP BY EntityId HAVING COUNT(*) > 1
```

**On the new staging:** one product sync, the same query, and a look at a product with two colours.

---

## 7. Documents, when it closes

Odoo reference: D14, §6 (tests), §7 (P37 closed), §13.2 (its last row) and a new section; the integration guide (`image_variant_1920`)
and the next-chat starter; the `CLAUDE.md` row. This spec then moves to `CWPlans/Deprecated/`.
