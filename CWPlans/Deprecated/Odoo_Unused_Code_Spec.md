# Unused code in the Odoo plugin (P39) — spec

**Date:** 2026-12-29. **Tier 2.** **Status:** approved and applied 2026-12-29. In the repository the whole suite passes (2,624). The dev-site run (§6) passed, T0 to T7, on 2026-12-30. Closed 2026-12-30. **Open item:** P39 of the plugin reference (§7).
**Version:** the plugin stays at `2026_12_23_DATA_2.6`. There is nothing to install: build and restart are enough.

**How to read the changes (§4).** There are 16, one per file, and the numbers are the apply order. A file with several blocks lists them from the bottom of the
file to the top, so no block moves the lines of the next. Three labels are used: **WHOLE FILE** (replaces everything in the file), **REPLACE** (FIND → REPLACE WITH,
whole lines) and **DELETE** (whole lines, nothing in their place). Build once, after change 16.

---

## 1. What is there today

The plugin reads Odoo's answers into C# classes. Five of them were written with every field Odoo has, and the sync looks at few:

| Class | Properties | Used |
|---|---|---|
| `ProductVariantResponse` | 250 | 9 |
| `OdooProductResponse` | 194 | 27 |
| `ProductTemplateAttributeValueResponse` | 21 | 7 |
| `ProductAttributeResponse` | 20 | 8 |
| `ProductTemplateAttributeLineResponse` | 13 | 1 |

Odoo only sends the fields a request asks for, so almost all the others are always empty. A developer who meets `variant.StandardPrice` has no way to know that it is
never filled.

I counted them with the compiler, not by searching for names: each property was marked as obsolete in a copy of the repository, and the build listed every
place that uses one.

## 2. What changes

**For customers, nothing.** The same data arrives and the syncs do the same with it. An admin can see two small differences, both on *Odoo › Settings*:
*Run Diagnostics* checks fewer fields, and *Test connection* no longer reads the API user's language and time zone, which it never used. If Odoo sends `false` for a user without
a time zone, as it does for other empty fields, the connection test fails today and will pass after the change.

- The five classes keep only the properties the plugin uses.
- The requests stop asking for eight fields nobody reads: the product's `is_published` and `website_published`; the option line's `id`, `display_name` and
  `sequence`; the store's `department_ids`; the department's `sequence` and `estore_sync_revision`. (Odoo sends the `id` anyway.)
- A new test keeps it so: each class must hold exactly the fields its read asks for. It fails if someone adds a property and forgets to ask for it, or the reverse. It cannot tell whether
  the code uses the property.

About 1,600 lines go.

### 2.1 Where this goes further than P39

**1. P39 named one class, `ProductVariantResponse`.** The other four have the same problem, so I did them together.

**2. Changes 10 to 16 remove other unused code of the plugin**, found with the same method:

- three methods of the log service that nobody calls (`GetAllLogsAsync`, `DeleteLogAsync`, `DeleteLogsAsync`), and lines there that had been commented out;
- a service the product sync received and never used (`IStoreService`);
- five `using` lines.

They do not depend on the rest. If you prefer to keep this to the classes, apply only 1 to 9.

### 2.2 What stays, and why

- **The order status classes** (`OdooOrderStatus…`). Six of their properties are not used, but nobody asks Odoo for those fields one by one: the addon sends one fixed answer,
  and the classes describe it.
- **Six fields *Run Diagnostics* checks and the sync does not read:** the store's `logo`, `pricelist_id`, `warehouse_ids` and `partner_ids`, the product's `estore_style_code` and the variant's
  `free_qty`. They belong to parts of the changeover to the new addon that are not built, such as prices and stock per store. It does stop checking the fields the sync stops asking for.
- **The apps Odoo needs.** The Website / eCommerce app is still needed, for the web descriptions and the compare price.

## 3. Checked

- **The changes to the classes and to the requests go together.** With the classes alone, the site would still work, because a field without a property is ignored. With the
  requests alone, too, because nobody reads those fields. So the site works with either half, but the new test needs both. While you apply them, the plugin
  does not compile between some changes; it does after change 16.
- **Two converters become unused** and go with change 8: `IntOrFalseJsonConverter` and `DoubleOrFalseJsonConverter`.
- **No other plugin uses these classes.** The database, the settings, the language resources and the views do not change.
- **The product sync's constructor loses a parameter.** nop fills constructors from the registered services, so the registration does not change. Only a test builds it by
  hand, and I change it.
- **A second search on the result,** with the compiler's own check for unused private members and `using` lines: nothing left.

## 4. Changes

### 1. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/ProductVariantResponse.cs`

**WHOLE FILE** (replaces everything in it). 250 properties become 9. The file keeps its byte-order mark. Depends on: nothing.

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// A variant of a product (<c>product.product</c>), read by <see cref="Services.OdooApiService.GetProductVariantsAsync"/>.
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductVariantResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("lst_price")]
    public double LstPrice { get; set; }

    [JsonPropertyName("default_code")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DefaultCode { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("barcode")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Barcode { get; set; }

    [JsonPropertyName("product_template_attribute_value_ids")]
    public List<int> ProductTemplateAttributeValueIds { get; set; }

    [JsonPropertyName("image_variant_1920")]
    [JsonConverter(typeof(OdooBinaryJsonConverter))]
    public string ImageVariant1920 { get; set; }

    [JsonPropertyName("qty_available")]
    public double QuantityAvailable { get; set; }
}
```

### 2. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooProductResponse.cs`

**WHOLE FILE** (replaces everything in it). 194 properties become 27. The file keeps its byte-order mark. Depends on: nothing.

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// A product (<c>product.template</c>), read by <see cref="Services.OdooApiService.FetchProductsAsync"/>. An archived product is
/// read with its id and internal reference only.
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class OdooProductResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("image_1920")]
    [JsonConverter(typeof(OdooBinaryJsonConverter))]
    public string Image1920 { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("description")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Description { get; set; }

    [JsonPropertyName("description_sale")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DescriptionSale { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("categ_id")]
    public Many2One CategId { get; set; }

    [JsonPropertyName("list_price")]
    public double ListPrice { get; set; }

    [JsonPropertyName("weight")]
    public double Weight { get; set; }

    [JsonPropertyName("sale_ok")]
    public bool SaleOk { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("attribute_line_ids")]
    public List<int> AttributeLineIds { get; set; }

    [JsonPropertyName("product_variant_ids")]
    public List<int> ProductVariantIds { get; set; }

    [JsonPropertyName("product_variant_count")]
    public int ProductVariantCount { get; set; }

    [JsonPropertyName("barcode")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Barcode { get; set; }

    [JsonPropertyName("default_code")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DefaultCode { get; set; }

    [JsonPropertyName("create_date")]
    public string CreateDate { get; set; }

    [JsonPropertyName("write_date")]
    public string WriteDate { get; set; }

    [JsonPropertyName("taxes_id")]
    public List<int> TaxesId { get; set; }

    [JsonPropertyName("website_description")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string WebsiteDescription { get; set; }

    [JsonPropertyName("description_ecommerce")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DescriptionEcommerce { get; set; }

    [JsonPropertyName("compare_list_price")]
    public double CompareListPrice { get; set; }

    // ── eStore addon fields ──────────────────────────────────────────────

    /// <summary>Many-to-many ids of the stores this product is limited to (→ estore.store).</summary>
    [JsonPropertyName("estore_ids")]
    public List<int> StoreIds { get; set; } = new();

    /// <summary>Many-to-many ids of the departments this product belongs to (→ estore.department).</summary>
    [JsonPropertyName("estore_department_ids")]
    public List<int> DepartmentIds { get; set; } = new();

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

### 3. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/ProductAttributeResponse.cs`

**WHOLE FILE** (replaces everything in it). 20 properties become 8. Depends on: nothing.

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// An option products can have, such as a size or a colour (<c>product.attribute</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductAttributeResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("create_variant")]
    public string CreateVariant { get; set; }

    [JsonPropertyName("display_type")]
    public string DisplayType { get; set; }

    [JsonPropertyName("sequence")]
    public int Sequence { get; set; }

    [JsonPropertyName("attribute_line_ids")]
    public List<int> AttributeLineIds { get; set; }

    [JsonPropertyName("visibility")]
    public string Visibility { get; set; }
}
```

### 4. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/ProductTemplateAttributeLineResponse.cs`

**WHOLE FILE** (replaces everything in it). 13 properties become 1. Depends on: nothing.

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// One option of one product (<c>product.template.attribute.line</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductTemplateAttributeLineResponse
{
    [JsonPropertyName("attribute_id")]
    public Many2One Attribute { get; set; }
}
```

### 5. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/ProductTemplateAttributeValueResponse.cs`

**WHOLE FILE** (replaces everything in it). 21 properties become 7. Depends on: nothing.

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// One value an option has on one product, such as a size with its extra price
/// (<c>product.template.attribute.value</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductTemplateAttributeValueResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("ptav_active")]
    public bool PtavActive { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("price_extra")]
    public double PriceExtra { get; set; }

    [JsonPropertyName("attribute_id")]
    public Many2One Attribute { get; set; }

    [JsonPropertyName("html_color")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string HtmlColor { get; set; }
}
```

### 6. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooStoreResponse.cs`

The departments are read from their own list, so this one was never looked at. Depends on: nothing.

**DELETE, lines 47–52.**

```csharp
    /// <summary>
    /// Many-to-many ids of this store's departments (estore.department).
    /// </summary>
    [JsonPropertyName("department_ids")]
    public List<int> DepartmentIds { get; set; } = new();

```

### 7. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooDepartmentResponse.cs`

The order and the revision were never looked at. Depends on: nothing.

**7a. DELETE, lines 32–34.**

```csharp

    [JsonPropertyName("estore_sync_revision")]
    public int SyncRevision { get; set; }
```

**7b. DELETE, lines 23–25.**

```csharp
    [JsonPropertyName("sequence")]
    public int Sequence { get; set; }

```

### 8. `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/StringOrFalseJsonConverter.cs`

`IntOrFalseJsonConverter` and `DoubleOrFalseJsonConverter` served only properties that changes 1 and 2 remove. The file keeps its byte-order mark. Depends on: changes 1 and 2.

**8a. DELETE, lines 85–170.**

```csharp

public class IntOrFalseJsonConverter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // If the value is a string, return it
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetInt32();
        }

        // If the value is false, return null
        if (reader.TokenType == JsonTokenType.False)
        {
            return null;
        }

        // Unexpected token type — no message, so the exception carries the JSON path (see above).
        throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        // Write the string value or false if null
        if (value == null)
        {
            writer.WriteBooleanValue(false);
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}

public class DoubleOrFalseJsonConverter : JsonConverter<double?>
{
    public override double? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // If the value is a string, return it
        if (reader.TokenType == JsonTokenType.Number)
        {

            if (reader.TryGetDouble(out double doubleValue))
            {
                return doubleValue;
            }

            if (reader.TryGetInt32(out int intValue))
            {
                return intValue;
            }
            if (reader.TryGetDecimal(out decimal decimalValue))
            {
                return (double)decimalValue;
            }

            // Handle cases where Odoo returns a float like 0.0 instead of 0
            return (double)0;

        }


        // If the value is false, return null
        if (reader.TokenType == JsonTokenType.False)
        {
            return null;
        }

        // Unexpected token type — no message, so the exception carries the JSON path (see above).
        throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, double? value, JsonSerializerOptions options)
    {
        // Write the string value or false if null
        if (value == null)
        {
            writer.WriteBooleanValue(false);
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}
```

**8b. DELETE, line 1.**

```csharp
using System;
```

### 9. `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

The requests stop naming what nobody reads, and so does the list *Run Diagnostics* checks. The connection test stops reading the language and the time zone. Four comments are corrected. Depends on: nothing, but goes with changes 2, 4, 6 and 7 (§3).

**9a. DELETE, lines 1006–1011.**

```csharp
        [JsonPropertyName("lang")]
        public string Lang { get; set; }

        [JsonPropertyName("tz")]
        public string Timezone { get; set; }

```

**9b. REPLACE, line 837.** FIND:

```csharp
            new[] { "name", "active", "sequence", "store_id", "estore_sync_revision" }),
```

REPLACE WITH:

```csharp
            new[] { "name", "active", "store_id" }),
```

**9c. REPLACE, line 835.** FIND:

```csharp
            "warehouse_ids", "department_ids", "partner_ids", "partner_link_ids", "estore_sync_revision", "write_date" }),
```

REPLACE WITH:

```csharp
            "warehouse_ids", "partner_ids", "partner_link_ids", "estore_sync_revision", "write_date" }),
```

**9d. REPLACE, line 818.** FIND:

```csharp
        "description_sale", "description", "description_ecommerce", "website_description", "website_published",
```

REPLACE WITH:

```csharp
        "description_sale", "description", "description_ecommerce", "website_description",
```

**9e. REPLACE, line 816.** FIND:

```csharp
        "id", "name", "display_name", "default_code", "is_published", "active", "sale_ok", "type",
```

REPLACE WITH:

```csharp
        "id", "name", "display_name", "default_code", "active", "sale_ok", "type",
```

**9f. REPLACE, line 770.** FIND:

```csharp
            // ── Step 3: Count published products ─────────────────────────────
```

REPLACE WITH:

```csharp
            // ── Step 3: Count the products ───────────────────────────────────
```

**9g. REPLACE, lines 571–572.** FIND:

```csharp
            "id", "display_name", "name", "active", "sequence",
            "estore_sync_revision", "store_id"
```

REPLACE WITH:

```csharp
            "id", "display_name", "name", "active", "store_id"
```

**9h. REPLACE, line 540.** FIND:

```csharp
            "department_ids", "partner_link_ids", "write_date"
```

REPLACE WITH:

```csharp
            "partner_link_ids", "write_date"
```

**9i. REPLACE, line 530.** FIND:

```csharp
    /// Fetches all Odoo stores (estore.store), including their linked companies and departments.
```

REPLACE WITH:

```csharp
    /// Fetches all Odoo stores (estore.store), including the companies linked to them.
```

**9j. REPLACE, line 405.** FIND:

```csharp
                fields = new[] { "id", "display_name", "sequence", "attribute_id" },
```

REPLACE WITH:

```csharp
                fields = new[] { "attribute_id" },
```

**9k. REPLACE, lines 370–372.** FIND:

```csharp
                // field (~175 KB per product, the image at five sizes), and each one must then match the
                // response class exactly — one Odoo-side type change (e.g. "tracking" = false) failed the
                // whole product's variants.
```

REPLACE WITH:

```csharp
                // field: about 175 KB per product, the image at five sizes.
```

**9l. REPLACE, line 133.** FIND:

```csharp
            domain = Array.Empty<object>()   // empty = count all accessible products
```

REPLACE WITH:

```csharp
            domain = Array.Empty<object>()
```

**9m. REPLACE, lines 125–128.** FIND:

```csharp
        // Use search_count on product.template to return the total number of products.
        // Domain [["website_published", "=", true]] restricts to website-visible products.
        // We intentionally use an empty domain to return all products so the test is more
        // informative; a future sync will apply website filters.
```

REPLACE WITH:

```csharp
        // An empty domain: every product the API user may read, whether or not a sync takes it
```

### 10. `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooLogService.cs`

Three methods nobody calls, and two comments that described an "active event" the class does not have. Depends on: nothing.

**10a. REPLACE, lines 44–45.** FIND:

```csharp
    /// Marks the log event as finished, stores summary statistics,
    /// and clears the active event for the current scope.
```

REPLACE WITH:

```csharp
    /// Marks the log event as finished and stores its summary statistics.
```

**10b. REPLACE, lines 38–39.** FIND:

```csharp
    /// Creates a new log event and sets it as the active event for all subsequent log calls
    /// within the current scope.
```

REPLACE WITH:

```csharp
    /// Creates a new log event; each log call then names it by its id.
```

**10c. DELETE, lines 19–22.**

```csharp
    Task DeleteLogAsync(OdooLog log);

    Task DeleteLogsAsync(IList<OdooLog> logs);

```

**10d. DELETE, lines 12–16.**

```csharp
    Task<IPagedList<OdooLog>> GetAllLogsAsync(
        DateTime? fromUtc = null, DateTime? toUtc = null,
        string message = null, LogLevel? logLevel = null,
        int pageIndex = 0, int pageSize = int.MaxValue);

```

### 11. `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooLogService.cs`

The same three methods, and lines of code that had been commented out. Depends on: change 10.

**11a. DELETE, lines 153–154.**

```csharp

        //_currentLogEventId = null;
```

**11b. DELETE, lines 133–135.**

```csharp
        // Set as active event for all subsequent InsertLogAsync calls in this scope
        //_currentLogEventId = logEvent.Id;

```

**11c. DELETE, lines 80–89.**

```csharp
    public async Task DeleteLogAsync(OdooLog log)
    {
        await _odooLogRepository.DeleteAsync(log, false);
    }

    public async Task DeleteLogsAsync(IList<OdooLog> logs)
    {
        await _odooLogRepository.DeleteAsync(logs, false);
    }

```

**11d. DELETE, lines 49–74.**

```csharp
    public async Task<IPagedList<OdooLog>> GetAllLogsAsync(
        DateTime? fromUtc = null, DateTime? toUtc = null,
        string message = null, LogLevel? logLevel = null,
        int pageIndex = 0, int pageSize = int.MaxValue)
    {
        return await _odooLogRepository.GetAllPagedAsync(query =>
        {
            if (fromUtc.HasValue)
                query = query.Where(l => l.CreatedOnUtc >= fromUtc.Value);

            if (toUtc.HasValue)
                query = query.Where(l => l.CreatedOnUtc <= toUtc.Value);

            if (logLevel.HasValue)
                query = query.Where(l => l.LogLevelId == (int)logLevel.Value);

            if (!string.IsNullOrEmpty(message))
                query = query.Where(l => l.ShortMessage.Contains(message) ||
                                         (l.FullMessage != null && l.FullMessage.Contains(message)));

            query = query.OrderByDescending(l => l.CreatedOnUtc);

            return query;
        }, pageIndex, pageSize);
    }

```

### 12. `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

`_storeService` was filled in and never read, and one `using` was not needed. Depends on: nothing. I change the test that makes this class (§5).

**12a. DELETE, line 154.**

```csharp
        _storeService = storeService;
```

**12b. DELETE, line 134.**

```csharp
        IStoreService storeService,
```

**12c. DELETE, line 32.**

```csharp
    private readonly IStoreService _storeService;
```

**12d. DELETE, line 6.**

```csharp
using Nop.Plugin.Integration.Odoo.Models;
```

### 13. `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`

A `using` that is not needed. Depends on: nothing.

**DELETE, line 1.**

```csharp
using Nop.Plugin.Integration.Odoo.Models;
```

### 14. `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooShipmentService.cs`

A `using` that is not needed. Depends on: nothing.

**DELETE, line 1.**

```csharp
using Nop.Core;
```

### 15. `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`

A `using` that is not needed. Depends on: nothing.

**DELETE, line 11.**

```csharp
using Nop.Plugin.CW.Core.Domain.Exchanges;
```

### 16. `Plugins/Nop.Plugin.Integration.Odoo/Services/StoreSyncService.cs`

A `using` that is not needed. Depends on: nothing.

**DELETE, line 2.**

```csharp
using Nop.Plugin.Integration.Odoo.Models.Responses;
```

## 5. Unit tests

I make these in `Tests/CW.Tests/Integration.Odoo` when the change is applied; there is nothing for you to do.

- **`OdooRequestedFieldsTests.cs`, new, 12 cases:** the nine reads (products, variants, option lines, option values, options, taxes, stores, departments, delivery addresses)
  ask for exactly the fields their class holds. Three more read only part of a class (archived products, companies, delivery addresses without the address type) and ask only for fields it has.
- **Broken on purpose:** with a field added to one request and one taken out of another, the two cases fail.
- **`OdooJsonConverterTests.cs`:** the two converters that go lose their one test and their part in two others.
- **`ProductSyncRunTestsBase.cs`:** the constructor's parameter and the option line's `Id` go.
- **The whole suite in a copy of the repository, in one run:** 2,624 pass (2,613 before: twelve new, one removed).
- No view changes, so there is no Razor to compile.
- **The independent review** applied the changes to the real files with its own script and got the tested result. It found no fault in the code; it corrected the test plan and several
  sentences here. Two small points came from it: *Run Diagnostics* stops checking three fields nobody asks for any more, and a comment about a filter that does not exist is gone.

## 6. Test plan on the dev site

With the stand-in for Odoo, because the new staging is not here yet. You build, restart and sign in as the administrator at store 1. I do the rest.

Before the run I change the stand-in to **send only the fields asked for (and always the id), and to refuse a field it does not know**, as a real Odoo does. Until now it sent everything.

**Side effects.** Put back at the end, unless it says otherwise.

- The Odoo address on *Odoo › Settings* points to the stand-in during the run.
- The scheduled task *Odoo: send orders and read their status* is switched off during the run. Otherwise it would ask the stand-in about ten real test orders and log a warning for each.
- "Test Many Variants" (1056) and "Test Svg Image" (1057) are synced in full and published, and one of them is unpublished again by T5. At the end both are unpublished, as now, and in the categories
  they have now.
- In T4, 1057 changes name and price, and one variant of 1056 gets a barcode. The sync never clears a barcode, so I clear that one in the database.
- **What stays:** the sync log, the date of the last sync, and the two products' sync records and update dates.

| # | Step | Expected |
|---|---|---|
| T0 | *Test connection* and *Run Diagnostics* | Connected. Every line is green but *Exchange fee product*, which is not set on this site |
| T1 | Sync products, then sync again | First: two updated (1056 and 1057, which the last run left in another state) and eight skipped. Then all ten skipped |
| T2 | Change the date of 1056 and 1057 in the stand-in; sync | Two updated, eight skipped. Name, texts, price, weight, SKU, categories, options, pictures, and each combination's SKU, price and stock are the same as after T1, compared in the database |
| T3 | Sync stores, then departments, with the stand-in's stores at the revision nop last saw | Three stores and six departments read, all skipped |
| T4 | In the stand-in, change the name and price of 1057 and give one variant of 1056 a barcode; sync. Change them back; sync | The new values are in nop. Then the old name and price are back |
| T5 | Archive 1057 in the stand-in; sync | It is unpublished |
| T6 | Open the Odoo log and the detail of one sync | Both show as today |
| T7 | The Odoo log and nop's error log | No new error |

**Not covered:** a real Odoo. The next syncs on the new staging cover it.

## 7. Documents, when it closes

- **Plugin reference:** §7 P39 closed; the text about the Website / eCommerce app and "every requested field is read"; §6, the tests.
- **`CWPlans/Odoo_Integration_Guide.md`** and **`CWPlans/Odoo_Next_Chat_Starter.md`:** P39 out of the open items.
- **`CLAUDE.md` §3.2:** nothing to change; its Odoo row does not name P39.
- This file moves to `CWPlans/Deprecated/`.
