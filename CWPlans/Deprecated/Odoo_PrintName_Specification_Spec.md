# Odoo print name: stop the duplicate specification (D3)

> Written 2026-11-30, follow-up D3 of `CWPlans/Odoo_Delivery_Details_Spec.md`. Plugin `Plugins/Nop.Plugin.Integration.Odoo`
> only. Decided 2026-11-30: Odoo's print-name attribute is recognised through Odoo's company setting, and the price
> extra of an optional print name is a separate question (Q17 below).

## 1. What it fixes

The product sync turns every Odoo attribute that creates no variant into a read-only specification. Odoo's print-name
attribute ("Print Name", value "Add Name") is one, so since the print-name text box landed, Summit Staff Polo and Summit
Jacket show both a "Print Name: Add Name" specification and the text box (test run 2026-11-30, step 7).

Staging shows how Odoo names the attribute: `res.company.cp_print_name_attribute_id` = `[9, "Print Name"]` (company
"My Company"). Its other print-name settings: `cp_print_name_mode` (`optional` = "Optional (price extra)", `required` =
"Required (in the price)"), `cp_print_name_price`, `cp_print_name_case` (`upper`), `cp_print_name_sample`,
`cp_print_name_height`.

## 2. What changes

- `IOdooApiService.GetPrintNameAttributeIdsAsync`: the attribute ids every company names in
  `cp_print_name_attribute_id`. Empty when `res.company` has no such field (checked with `HasFieldAsync`, since Odoo
  refuses a request naming a field it lacks).
- At the start of a product sync run, **only while a print-name attribute is set on Odoo › Settings**, the sync loads
  those Odoo attribute ids and finds the nop specification attributes made from them, by **exact** name (nop's name
  search matches any name containing the text, and a delete must not take a neighbour such as "Print Name Position";
  nothing is created). A failure is logged as a warning and the run syncs as today.
- For a product whose `estore_print_name` is optional or required (so it has the text box), the attribute step skips
  Odoo's print-name attribute when it creates no variant, so no specification is made.
- For the same products, the print-name step (which runs on every path, the "unchanged, skipped" one included) also
  deletes the product's rows of those specification attributes, so products already synced lose the duplicate on the
  next run. A removal counts as a change (Updated).
- A product whose `estore_print_name` is none keeps the specification, even if it carries Odoo's print-name attribute:
  it has no text box, so the specification is then the only sign of the print name.
- Diagnostics checks the API user may read `res.company`.
- With the setting at None nothing changes.
- Reviewed 2026-11-30 (applied to a copy, built, 1502 tests passed); its fixes are folded in: the exact-name match, the
  `estore_print_name` condition, a blank line and two doc comments. Not taken: reading the attribute names from the
  many-to-one instead of all Odoo attributes (one call per run), and reusing the `Many2One` converter in `Many2OneIds`.
- The nop specification attribute "Print Name" itself is not deleted (other products may use it).

No resource, setting or table changes, so no version bump.

## 3. Decision for you (new)

| # | Question | Recommendation |
|---|---|---|
| Q17 | **An optional print name costs extra in Odoo, nothing in the eStore.** Summit Jacket's "Add Name" value has `price_extra` $7.50 ("Optional (price extra)"); Summit Staff Polo's is $0 ("Required (in the price)"). A nop text box carries no price, so the eStore does not charge the $7.50, and if the send gives Odoo nop's price (Q3) Odoo records the jacket without it | Ask the manager with Q3. If the eStore should charge it: model an optional print name as an "Add name (+$7.50)" checkbox with the text box shown when it is ticked (nop attribute conditions), the price from Odoo's `price_extra`. Its own change |

## 4. Labels

**FIND (lines X–Y) / REPLACE WITH**: the FIND text is in the file at those lines when the change is reached; replace it
whole. Blocks of one file are listed bottom to top. Every FIND starts and ends on a whole line.

---

## 5. Changes

### 1. `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`

Depends on: nothing.

**FIND (lines 36–36)**

```csharp
    Task<bool> HasFieldAsync(string model, string field);
```

**REPLACE WITH** (7 lines)

```csharp
    Task<bool> HasFieldAsync(string model, string field);

    /// <summary>
    /// The Odoo product attributes the companies name as their print-name attribute
    /// (<c>res.company.cp_print_name_attribute_id</c>); empty when Odoo has no such field. Read-only.
    /// </summary>
    Task<IList<int>> GetPrintNameAttributeIdsAsync();
```

### 2. `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

Depends on: 1. Two blocks, bottom to top.

**2a. FIND (lines 1025–1032)**

```csharp
    /// <inheritdoc/>
    public async Task<bool> HasFieldAsync(string model, string field)
    {
        var existing = await CallAsync<JsonElement>(model, "fields_get",
            new { allfields = new[] { field }, attributes = new[] { "type" } });

        return MissingFields(new[] { field }, existing).Count == 0;
    }
```

**REPLACE WITH** (39 lines)

```csharp
    /// <inheritdoc/>
    public async Task<bool> HasFieldAsync(string model, string field)
    {
        var existing = await CallAsync<JsonElement>(model, "fields_get",
            new { allfields = new[] { field }, attributes = new[] { "type" } });

        return MissingFields(new[] { field }, existing).Count == 0;
    }

    /// <summary>
    /// The <c>res.company</c> field naming the company's print-name product attribute.
    /// </summary>
    private const string PrintNameAttributeField = "cp_print_name_attribute_id";

    /// <inheritdoc/>
    public async Task<IList<int>> GetPrintNameAttributeIdsAsync()
    {
        if (!await HasFieldAsync("res.company", PrintNameAttributeField))
            return new List<int>();

        var companies = await CallAsync<List<JsonElement>>("res.company", "search_read",
            new { domain = Array.Empty<object>(), fields = new[] { PrintNameAttributeField } });

        return Many2OneIds(companies, PrintNameAttributeField);
    }

    /// <summary>
    /// The ids a many-to-one field holds across records, each once. Odoo sends <c>[id, name]</c>, or <c>false</c> when
    /// the field is empty.
    /// </summary>
    internal static IList<int> Many2OneIds(IEnumerable<JsonElement> records, string field) =>
        records
            .Select(record => record.TryGetProperty(field, out var value)
                && value.ValueKind == JsonValueKind.Array
                && value.GetArrayLength() > 0
                && value[0].TryGetInt32(out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();
```

**2b. FIND (lines 946–946)**

```csharp
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>())
```

**REPLACE WITH** (2 lines)

```csharp
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>()),
        ("res.company", "res.company", new[] { "read" }, Array.Empty<string>())
```

### 3. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

Depends on: 1, 2. Four blocks, bottom to top.

**3a. The run loads the attribute — FIND (lines 1658–1659)**

```csharp
            _printNameAttributeId = 0;
        }
```

**REPLACE WITH** (8 lines)

```csharp
            _printNameAttributeId = 0;
        }

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
        _printNameSpecificationAttributeIds.Clear();
        if (_printNameAttributeId > 0)
            await LoadOdooPrintNameAttributesAsync(logEventId);
```

**3b. The print-name step also removes the specification — FIND (lines 1141–1224)**, the whole method with its doc
comment. The replacement puts the two helpers in front of it (used only by it and by 3a) and changes five places in
the method: the doc comment, the removal after the print name is read (only where Odoo asks for one), and the three
`return (true, false);` inside `try`, which now report the removal. The `return (true, false);` before `try` stays.

```csharp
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
```

**REPLACE WITH** (161 lines: the two helpers, a blank line, then the method)

```csharp
    /// <summary>
    /// Reads which Odoo attributes the companies name as their print-name attribute, and finds the specification
    /// attributes made from them (by exact name, as the attribute step names them). A failure is logged and leaves both
    /// sets empty, so the run syncs attributes as before.
    /// </summary>
    private async Task LoadOdooPrintNameAttributesAsync(int logEventId)
    {
        try
        {
            var odooAttributeIds = await _odooApiService.GetPrintNameAttributeIdsAsync();
            if (odooAttributeIds.Count == 0)
                return;

            var odooAttributes = (await _odooApiService.GetProductAttributesAsync())
                .Where(attribute => odooAttributeIds.Contains(attribute.Id))
                .ToList();

            foreach (var odooAttribute in odooAttributes)
            {
                _odooPrintNameAttributeIds.Add(odooAttribute.Id);

                var name = odooAttribute.Name ?? odooAttribute.DisplayName ?? "Unknown";
                // The name search matches any name containing it; only the attribute of exactly this name is the print name's
                var specificationAttribute = (await _specificationAttributeService.GetSpecificationAttributesByNameAsync(name: name))
                    .FirstOrDefault(attribute => string.Equals(attribute.Name, name, StringComparison.OrdinalIgnoreCase));
                if (specificationAttribute != null)
                    _printNameSpecificationAttributeIds.Add(specificationAttribute.Id);

                await _odooLog.InformationAsync(
                    $"Odoo's print name attribute '{name}' (ID {odooAttribute.Id}) is synced as the print name text box, not as a specification.",
                    logEventId, entityType: "ProductSync", odooEntityId: odooAttribute.Id);
            }
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync(
                $"Could not read Odoo's print name attribute ({ex.Message}). Its values are synced as a specification in this run.",
                logEventId, entityType: "ProductSync");
            _odooPrintNameAttributeIds.Clear();
            _printNameSpecificationAttributeIds.Clear();
        }
    }

    /// <summary>
    /// Removes the product's rows of the specification attributes made from Odoo's print-name attribute, which the
    /// print name text box replaces.
    /// </summary>
    /// <returns>Whether a row was removed.</returns>
    private async Task<bool> RemovePrintNameSpecificationsAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        if (_printNameSpecificationAttributeIds.Count == 0)
            return false;

        var removed = false;
        foreach (var productSpecification in await _specificationAttributeService.GetProductSpecificationAttributesAsync(product.Id))
        {
            var option = await _specificationAttributeService.GetSpecificationAttributeOptionByIdAsync(productSpecification.SpecificationAttributeOptionId);
            if (option == null || !_printNameSpecificationAttributeIds.Contains(option.SpecificationAttributeId))
                continue;

            await _specificationAttributeService.DeleteProductSpecificationAttributeAsync(productSpecification);
            removed = true;
        }

        if (removed)
            await _odooLog.InformationAsync(
                $"_____Removed the print name specification from product '{product.Name}' (ID: {product.Id}): the print name text box replaces it.",
                logEventId, entityType: "ProductSpecification", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

        return removed;
    }

    /// <summary>
    /// Makes the product's mapping of the print-name attribute match Odoo's <c>estore_print_name</c>: none removes it;
    /// optional and required keep a text box the customer may, or must, fill in. nop treats a text box as
    /// non-combinable, so the combinations an order line is matched against are not affected. Mappings of other
    /// attributes are not touched, nor is a mapping of the print-name attribute that is not a text box. Where Odoo asks
    /// for a print name, also removes the product's specification made from Odoo's own print-name attribute, which
    /// the text box replaces. Does nothing while no print-name attribute is set.
    /// </summary>
    /// <returns>Whether the step completed (false: the error is logged, and the product must not be recorded as
    /// synced), and whether it changed the product's mappings or specifications.</returns>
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

            // The text box replaces the specification only where Odoo asks for a print name
            var specificationRemoved = requirement is PrintNameRequirement.Optional or PrintNameRequirement.Required
                && await RemovePrintNameSpecificationsAsync(logEventId, product, odooProduct);

            var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
            var mapping = mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameAttributeId);

            if (mapping != null && mapping.AttributeControlType != AttributeControlType.TextBox)
            {
                await _odooLog.WarningAsync(
                    $"_____The print name attribute of product '{product.Name}' (ID: {product.Id}) is a {mapping.AttributeControlType}, not a text box. Left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, specificationRemoved);
            }

            if (requirement is null or PrintNameRequirement.None)
            {
                if (mapping == null)
                    return (true, specificationRemoved);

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
                return (true, specificationRemoved);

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
```

**3c. The attribute step skips it — FIND (lines 888–888)**

```csharp
                var visibility = odooAttr.Visibility.Contains("visible", StringComparison.OrdinalIgnoreCase);
```

**REPLACE WITH** (8 lines)

```csharp

                // Where the product has the print name text box (estore_print_name), Odoo's print-name attribute is that box
                if (_odooPrintNameAttributeIds.Contains(odooAttr.Id)
                    && !odooAttr.CreateVariant.Contains("always", StringComparison.OrdinalIgnoreCase)
                    && ParsePrintNameRequirement(odooProduct.PrintName) is PrintNameRequirement.Optional or PrintNameRequirement.Required)
                    continue;

                var visibility = odooAttr.Visibility.Contains("visible", StringComparison.OrdinalIgnoreCase);
```

**3d. The run's two sets — FIND (lines 68–72)**

```csharp
    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
    /// checked at the start of each run; 0 when print names are not synced.
    /// </summary>
    private int _printNameAttributeId;
```

**REPLACE WITH** (17 lines)

```csharp
    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
    /// checked at the start of each run; 0 when print names are not synced.
    /// </summary>
    private int _printNameAttributeId;

    /// <summary>
    /// The Odoo attributes the companies name as their print-name attribute, loaded at the start of each run while a
    /// print-name attribute is set: the attribute step makes no specification from them for a product with a print name.
    /// </summary>
    private readonly HashSet<int> _odooPrintNameAttributeIds = new();

    /// <summary>
    /// The nop specification attributes made from those Odoo attributes: the print-name step removes a product's rows
    /// of them where the product has a print name.
    /// </summary>
    private readonly HashSet<int> _printNameSpecificationAttributeIds = new();
```

### 4. Tests (Claude)

`Tests/CW.Tests/Integration.Odoo/Many2OneIdsTests.cs`: `[9, "Print Name"]` → 9; `false` → none; a missing field → none;
two companies with the same attribute → one id; two different → both.

---

## 6. Checks

1. Build CW.Core and the Odoo plugin; the unit tests (`dotnet test Tests/CW.Tests -p:SolutionDir=<repo root>`).
2. Registration: no constructor changes; `IOdooApiService` has one implementation and is only mocked in the tests.
3. Independent review of this spec.
4. Dev site (Odoo › Settings › Print name attribute = "Print"; this changes products 1051 and 1052 only):
   - *Sync Products*: the log has "Odoo's print name attribute 'Print Name' (ID 9) is synced as the print name text
     box…" and "Removed the print name specification from product …" for Summit Staff Polo and Summit Jacket; both keep
     their text box and lose the "Print Name: Add Name" specification. Those two count Updated, the other six Skipped.
   - A second run: all Skipped, no removal lines.
   - *Run Diagnostics*: the new `res.company` line is OK.
   - Set the attribute back to None and sync: nothing changes (the specifications come back only when Odoo changes
     those products, since their marker has not moved).

After the test: fold into `References/Odoo_Plugin_Reference.md` and the guide (§6.3), add Q17 to the manager's list,
and move this spec to `CWPlans/Deprecated/`.
