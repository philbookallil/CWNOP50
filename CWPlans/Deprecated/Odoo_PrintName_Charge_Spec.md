# Optional print name charge — implementation spec

Written 2026-12-01. Decided the same day (Option A): on a product whose print name is **optional** in Odoo, the eStore
shows an **"Add Name" checkbox priced at Odoo's extra** (Summit Jacket: +$7.50), and the name box shows, and must be
filled in, only when it is ticked. A **required** print name stays a plain required name box at no charge. This is the
manager's Q17 (`CWPlans/Odoo_Open_Questions_For_Manager.md`, settled 2026-12-01) and item P7 of
`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §7. The coming order send sends the line's
price (Q3), so that price must include the extra, or Odoo records the jacket without it.

Three parts, applied in one batch (one build, one test run):

1. **CW.Core — the catalogue.** Two rules that the checkbox needs, written for any product:
   - finding a line's combination leaves out the **checkboxes no combination is made of** (`ProductAttributeParserOverride`,
     a new override of nop's `IProductAttributeParser`);
   - such a checkbox **adds its price to the combination's own price** (`ShoppingCartOverrideService.GetUnitPriceAsync`).
2. **CW.Core — exchanges.** A replacement whose print name is shown by the checkbox gets the checkbox ticked when it
   carries the returned line's name, and left unticked when it carries none. The picker and the customer's edit never
   offer the checkbox.
3. **Odoo — the product sync and its settings.** A second attribute setting, *"Add a name" attribute*; the sync gives an
   optional print name the checkbox (priced from Odoo's `price_extra`) and makes the name box conditional on it.

**Why the two catalogue rules are needed.** nop treats a checkbox as part of a product's variant (it has values, so it
is "combinable"): once "Add Name" is ticked, `FindProductAttributeCombinationAsync` matches **no** combination, and the
line loses the variant's price, SKU, stock and picture, and the Odoo variant the order send must name. And the synced
combinations carry their own price (Odoo's variant price, `OverriddenPrice`); when a combination has one, nop's
`ShoppingCartService.GetUnitPriceAsync` (`Libraries/Nop.Services/Orders/ShoppingCartService.cs:1458–1470`) takes it and
**adds no option's price adjustment**, so even with the combination found the $7.50 would never be charged. Both are
seen in nop's code; the parser test runs nop's own XML to show the first (`ProductAttributeParserOverrideTests`).

**What changed between the answer to the manager and this spec.** The manager was told "the eStore shows an *Add name
(+$7.50)* choice, and the name box appears when it is ticked". That is what this does. What the earlier answer did not
say is that the checkbox needs the two catalogue rules above; Option B (charge whenever a name is typed, no checkbox)
was set aside because the eStore pre-fills the name box with the packname's print name, so every optional print name
would have been charged unless the customer cleared it.

**Version.** `Integration.Odoo` goes to **`2026_12_01_DATA_1.9`**: it adds four locale resources, which `UpdateAsync`
installs only for a `DATA` version (CLAUDE.md §6.8). CW.Core goes to **`2026_12_01_DATA_0.7`** for one reworded
resource, the hint of the product card's *Grid on this product's page* (Change 20, with Change 19); it adds no
setting, table or migration. The new setting has no row until the Configure page is saved; until then it reads 0
(None), so a site keeps today's plain text box until an admin chooses the attribute.

**Tax.** Checked on the staging instance, read-only, 2026-12-01: the company prices before tax
(`res.company.account_price_include = tax_excluded`), the jacket's tax (15%) has `price_include = false`, and the
"Add Name" value of the jacket has `price_extra = 7.5`. The sync already copies Odoo's `list_price` into the nop price
unchanged, so `price_extra` goes into the checkbox's price adjustment unchanged as well: both are on the same basis.
**Open (2026-12-01, second batch):** the manager's relay says the extra includes GST, which staging does not show; the
live basis is asked (`Odoo_Open_Questions_For_Manager.md`, last section). Whatever the answer, the extra and the list
price stay on one basis, because Odoo keeps both by the same tax setting; converting them to nop's basis
(*Prices include tax*) is a separate change to the product sync, for when the live basis is known.

---

## 1. Decisions taken

| # | Decision | Why |
|---|---|---|
| 1 | **The checkbox is a nop `Checkboxes` mapping with one value**, named and priced as the value of Odoo's print-name attribute on the template (`res.company.cp_print_name_attribute_id`; on staging "Add Name", `price_extra` 7.50 on the jacket, 0 on the polo). The name box is the existing text box mapping, **required, with a condition on that value** (`ConditionAttributeXml`) | nop's own conditional attributes: the product page hides the box until the checkbox is ticked (nop's script), `ParseProductAttributesAsync` drops the text when it is not, and the cart's required check skips it then (`ShoppingCartService.cs:855–861`). Odoo models the same thing as a no-variant attribute value with a price extra |
| 2 | **A second attribute setting**, `OdooSettings.PrintNameChoiceProductAttributeId` (*"Add a name" attribute*), on the Configure page next to the print name attribute; **0 (None) keeps today's plain optional text box** with no charge. The page refuses the same attribute for both | nop allows one mapping per attribute per product, and CW.Core matches the print name by attribute (`PrintNamePrefillEventConsumer`, the exchanges carry), so the checkbox needs an attribute of its own. A setting, like the print name attribute, rather than an attribute the sync creates by name |
| 3 | **The sync owns the checkbox**: it creates it where the text box is (the text box moves after it) and keeps exactly one value with the name and price of Odoo's **active** print-name value (`ptav_active`; Odoo keeps a removed value, deactivated, with its old price), the price rounded to nop's four decimals. It removes the checkbox when the print name is no longer optional, and when the *"Add a name" attribute* is set to None or to another attribute: the old checkbox is found through the text box's condition, since the setting no longer names it. When Odoo gives the template **no active value of its print-name attribute**, the product's print name is left as it is, the warning is logged and the product is **not** recorded as synced, so the next run tries again | A checkbox priced at 0 because Odoo's value could not be read would charge nothing silently; a checkbox left behind by a changed setting would go on charging for a name it no longer shows |
| 4 | **Odoo's value is read on every run** for a product with an optional print name, including the unchanged-product path, which already runs the print-name step every time | `price_extra` lives on `product.template.attribute.value`; changing it may not move the template's revision or `write_date`, so the unchanged path is the only one that would see a new price. One read per optional product per run |
| 5 | **Catalogue rule 1** (`ProductAttributeParserOverride.FindProductAttributeCombinationAsync`): when non-combinable options are ignored (nop's default), the **checkboxes** of the line that **no combination of the product has** are removed from the XML before nop's match. A line that ticks no checkbox, a product without combinations, and a caller comparing every option (`ignoreNonCombinableAttributes: false`) get nop's answer unchanged | **Only checkboxes:** a dropdown, radio list or colour that no combination has yet is a new variant dimension, and nop's admin relies on it matching nothing (*Generate all combinations* and *Add combination* check for duplicates through this method, `ProductController.cs:746`, `:3911`). Every reader of a ticked line's combination gets the variant back: the unit price, SKU, stock and inventory (`ProductService`), the picture (`PictureService`), the product page and the Odoo send's `ResolveVariantIdAsync`. A line without a checkbox costs nothing extra: the override returns to nop before reading the combinations |
| 6 | **Catalogue rule 2** (`ShoppingCartOverrideService.GetUnitPriceAsync`): nop's price first; when the line's combination has its own price, the price adjustment of each selected value whose mapping the combination is **not** made of is added (a percentage adjustment is a percentage of the combination's price), then rounded as nop rounds. The amount added takes **no discount** | Calls nop's method and adds to it, so it copies no nop body (CLAUDE.md §10.3 is unchanged). The cart, checkout, order placement, the product page's price update (`ShoppingCartController.cs:932`) and the exchange's price difference all go through this method. nop works out a combination price's discounts on that price alone; the extra follows the same rule |
| 7 | **Exchanges: a checkbox that shows a text option is set by the carry, never chosen.** `IExchangeService.GetTextOptionChoicesAsync` reads each text option's condition as nop does and keeps it only when the option it depends on is a **checkbox** of the product (a text option shown by a size or colour leaves that size or colour the customer's to pick); `ExchangesHelper.FindCarriedChoices` ticks the choice of every text option the returned line carries text for; `ExchangesHelper.GetChoiceMappingIds` names the choices. The wizard's builder, the server check and the customer's edit ignore a posted value for a choice; the picker does not show it | A same-style jacket replacement for a jacket bought with a name keeps the name **and** the $7.50 (no price difference); a polo (required name) exchanged for the jacket gets the name and pays the $7.50 in the difference; a jacket bought without a name is replaced without one. The picker has nowhere to type a name, so offering the checkbox there would make an exchange that can never complete |
| 8 | **The server check no longer requires a text option shown by a choice** when no text is carried: the choice is then unset, and nop requires the text only with it | Without it a jacket bought without a name could not be exchanged for another jacket: the name box is `IsRequired` (decision 1) |

**Feature switch check (CLAUDE.md §0.4, `Feature_Toggles_Reference.md` §1).** Part 1 reads no CW feature: the two rules
apply to every product, and change nothing for a line that ticks no checkbox outside its combination (every line
today), nor for a product without combinations. Part 2 runs only where an exchange replacement is built or checked (the wizard
and picker, the customer's edit, the approval of a registered exchange), all behind `CWFeature.Exchanges`; with
**Exchanges off** nothing reaches it. Part 3 is the Odoo product sync and reads no CW feature.

**Bulk ordering.** The grid never puts a checkbox on an axis (`BulkOrderGridBuilder.IsPinOnly`, rule 2): "Add Name"
shows as a pin above the grid. Unticked, the grid orders the product as today. Ticked, the name box applies and the grid
has no field for it, so the card says the product needs a print name and must be ordered from its page
(`BulkOrderUnsupportedReason.RequiredTextAttribute`, `BulkOrderGridBuilder.cs:1270–1287`) — the same answer it gives for
a required print name today. No change to bulk ordering for "Add Name".

**Added after the dev-site run (Change 19): the product page.** With *Bulk ordering on the product page* on (store 1
of the dev site), the page chose the grid on load, with nothing ticked, so the jacket kept the grid; ticking "Add Name"
then sent the customer to "the product page" — the same grid. The polo, whose name is required on load, already fell
back to nop's form. The grid's list card was right to send the customer to the product page; the page was wrong not to
be the place. **Decided 2026-12-01:** a product with an option that takes text (nop's non-combinable options: text
box, multi-line text, date, file), required or not, gets nop's own form on its product page
(`BulkOrderProductPageService.HasTextOptionAsync`, checked before the grid is built). The list is unchanged. This was
already true of an optional free name box before this change; the checkbox made it visible.

**Known gap, not changed here: a priced checkbox of a store's own in the bulk-order grid.** The grid prices a cell
itself (`BulkOrderPricingService.cs:222–236`, `BulkOrderPricingContext.cs:147–172`) and follows nop's old rule: a cell
whose combination has its own price takes no option's adjustment. With rule 2 the cart adds a ticked checkbox's price
on top, so for a **priced checkbox pin that shows no required text** the grid's price would be lower than the cart's.
Before this change the two disagreed the other way (the cart found no combination and charged the product's base price
plus the checkbox). The only priced checkbox the sync creates, "Add Name", blocks the card when ticked, so the gap is
not reachable today. Its comments ("MUTUALLY EXCLUSIVE") stay true of nop, and are left as they are.

**Existing data (pre-production, a note only).** A jacket line ordered before this change with a typed name has no
"Add Name"; exchanging it now ticks the checkbox for the replacement, so the price difference includes $7.50. A
replacement registered before this change keeps its saved options (the name, no checkbox) until it is edited.

## 2. Decisions for Eduardo

None blocks the change; the design was decided as Option A on 2026-12-01. Two consequences of "the line's price
includes the extra" (Q3, Q17), the first to confirm with the manager when convenient:

| # | Consequence | Recommendation |
|---|---|---|
| E1 | **Subsidy pays the name charge.** The $7.50 is part of the line's price, so a packname's subsidy (and store credit) settles it like the rest of the line | **Accept** (recommended): it is what the line costs, and the accountant's Q5 decides how Odoo invoices subsidy. Separating it would need the settlement to know which part of a price is the name |
| E2 | **The order send sends the extra once.** Odoo's answer to Q17 already says `unit_price` is the line's price and must include the extra, so the send puts the price with the extra in `unit_price` and no separate charge | **Nothing to ask**: settled by that answer. The order-send spec checks on staging that Odoo does not add `price_extra` on top when a line has a print name |

**Bulk-order gap above:** recommendation **leave it** until a store adds a priced checkbox of its own; the fix then is
to add, in both grid pricing files, the adjustments of checked values outside the cell's combination.

## 3. Files touched

| Part | File | Change |
|---|---|---|
| 2 | `Plugins/Nop.Plugin.CW.Core/Domain/Exchanges/TextOptionChoice.cs` | 1 (new) |
| 2 | `Plugins/Nop.Plugin.CW.Core/Helpers/ExchangesHelper.cs` | 2 |
| 2 | `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/IExchangeService.cs` | 3 |
| 2 | `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs` | 4 |
| 2 | `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ReturnSubmissionLogic.cs` | 5 |
| 2 | `Plugins/Nop.Plugin.CW.Core/Factories/ExchangesModelFactory.cs` | 6 |
| 2 | `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ExchangesLogic.cs` | 7 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/Catalog/ProductAttributeParserOverride.cs` | 8 (new) |
| 1 | `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs` | 9 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs` | 10 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs` | 11 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs` | 12 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs` | 13 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs` | 14 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml` | 15 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs` | 16 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` | 17 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/plugin.json` | 18 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/BulkOrder/BulkOrderProductPageService.cs` (added after the dev-site run) | 19 |
| 1 | `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs` (the product card's hint, with Change 19) | 20 |
| 1 | `Plugins/Nop.Plugin.CW.Core/plugin.json` (with Change 20) | 21 |
| — | `Tests/CW.Tests/…` (section 5) | Claude's, applied directly |

Each change touches one file, and no change depends on another to be pasted; the two plugins build together
(`Integration.Odoo` compiles against the built CW.Core DLL, CLAUDE.md §10.2 Pattern C), so build CW.Core first.

## 4. The changes

**Labels.** **ADD FILE** — a new file, given whole. **REPLACE `name`** — the FIND is a whole member (or the named
block) and the REPLACE WITH is its new text. **REPLACE** — a FIND / REPLACE WITH pair of whole lines. Every FIND gives
the lines it sits at; the blocks of one file are listed bottom to top, so applying them in order never moves the lines
of the next. Every FIND that anchors a member starts at its doc comment.

### Change 1 — `Plugins/Nop.Plugin.CW.Core/Domain/Exchanges/TextOptionChoice.cs`

**1a. ADD FILE** (9 lines; UTF-8 with BOM, CRLF, like the folder's other files)

```csharp
namespace Nop.Plugin.CW.Core.Domain.Exchanges;

/// <summary>
/// The choice a text option of a product applies under: the option it depends on (such as an "add a name" checkbox)
/// and the values that option must hold for the text option to show
/// </summary>
/// <param name="ChoiceMappingId">The mapping of the option the text option depends on</param>
/// <param name="ValueIds">The values it must hold, as the text option's condition names them</param>
public record TextOptionChoice(int ChoiceMappingId, IList<int> ValueIds);
```

### Change 2 — `Plugins/Nop.Plugin.CW.Core/Helpers/ExchangesHelper.cs`

**2a. REPLACE**

**FIND (lines 234–236)**

```csharp
        return carried;
    }
}
```

**REPLACE WITH (41 lines)**

```csharp
        return carried;
    }

    /// <summary>
    /// The values a replacement's choices take: the choice of each text option the returned line carries text for, so
    /// that the text shows (an "add a name" checkbox ticked for the name it carries). A choice whose text option carries
    /// nothing is left unset.
    /// </summary>
    /// <param name="carriedTexts">Replacement mapping id -> the text it carries (<see cref="FindCarriedTextOptions"/>)</param>
    /// <param name="choices">Text option mapping id -> the choice it applies under</param>
    /// <returns>Choice mapping id -> the values it takes</returns>
    public static IDictionary<int, IList<int>> FindCarriedChoices(IDictionary<int, string> carriedTexts, IDictionary<int, TextOptionChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(carriedTexts);
        ArgumentNullException.ThrowIfNull(choices);

        var carried = new Dictionary<int, IList<int>>();

        foreach (var (textMappingId, choice) in choices)
            if (carriedTexts.ContainsKey(textMappingId))
                carried[choice.ChoiceMappingId] = carried.TryGetValue(choice.ChoiceMappingId, out var valueIds)
                    ? valueIds.Union(choice.ValueIds).ToList()
                    : choice.ValueIds.ToList();

        return carried;
    }

    /// <summary>
    /// The replacement's options that only show a text option (an "add a name" checkbox). The exchange sets them from
    /// the text the returned line carries (<see cref="FindCarriedChoices"/>), so the customer never chooses them: the
    /// picker has nowhere to type the text they would ask for.
    /// </summary>
    /// <param name="choices">Text option mapping id -> the choice it applies under</param>
    /// <returns>The mapping ids of those options</returns>
    public static ISet<int> GetChoiceMappingIds(IDictionary<int, TextOptionChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);

        return choices.Values.Select(choice => choice.ChoiceMappingId).ToHashSet();
    }
}
```

### Change 3 — `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/IExchangeService.cs`

**3a. REPLACE**

**FIND (lines 137–140)**

```csharp
        Task<IDictionary<int, string>> GetCarriedTextOptionsAsync(OrderItem returnedOrderItem, IList<ProductAttributeMapping> replacementMappings);

        Task<ReturnRequestItem> GetReturnRequestItemAsync(int returnRequestId);

```

**REPLACE WITH (15 lines)**

```csharp
        Task<IDictionary<int, string>> GetCarriedTextOptionsAsync(OrderItem returnedOrderItem, IList<ProductAttributeMapping> replacementMappings);

        /// <summary>
        /// Gets the choices the replacement's text options apply under: for each option that takes no values and shows
        /// only when a checkbox of the product is ticked (a print name shown by an "add a name" checkbox), that checkbox
        /// and the values it must hold, as nop reads the condition
        /// </summary>
        /// <param name="replacementMappings">The replacement product's attribute mappings</param>
        /// <returns>A task that represents the asynchronous operation; the task result maps a text option's mapping id to
        /// its choice, and leaves out the options with no condition, or whose condition names no checkbox of the product
        /// or no value</returns>
        Task<IDictionary<int, TextOptionChoice>> GetTextOptionChoicesAsync(IList<ProductAttributeMapping> replacementMappings);

        Task<ReturnRequestItem> GetReturnRequestItemAsync(int returnRequestId);

```

### Change 4 — `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs`

**4a. REPLACE**

**FIND (lines 527–530)**

```csharp
    }

    public async Task<ReturnRequestItem> GetReturnRequestItemAsync(int returnRequestId)
    {
```

**REPLACE WITH (47 lines)**

```csharp
    }

    /// <summary>
    /// Gets the choices the replacement's text options apply under: for each option that takes no values and shows
    /// only when a checkbox of the product is ticked (a print name shown by an "add a name" checkbox), that checkbox
    /// and the values it must hold
    /// </summary>
    /// <remarks>
    /// Read as nop reads a condition (IsConditionMetAsync): the first option of the condition that loads, here one of
    /// the product's own, and the values it names. Only a checkbox is a choice: a text option shown by a size or a
    /// colour depends on what the customer picks, and that stays the customer's. A condition naming no value ("nothing
    /// selected") gives no choice to set, so it is left out.
    /// </remarks>
    /// <param name="replacementMappings">The replacement product's attribute mappings</param>
    /// <returns>A task that represents the asynchronous operation; the task result maps a text option's mapping id to
    /// its choice</returns>
    public virtual async Task<IDictionary<int, TextOptionChoice>> GetTextOptionChoicesAsync(IList<ProductAttributeMapping> replacementMappings)
    {
        ArgumentNullException.ThrowIfNull(replacementMappings);

        var productMappings = replacementMappings.ToDictionary(mapping => mapping.Id);
        var choices = new Dictionary<int, TextOptionChoice>();

        foreach (var mapping in replacementMappings.Where(mapping => mapping.IsNonCombinable() && !string.IsNullOrEmpty(mapping.ConditionAttributeXml)))
        {
            var choiceMapping = (await _productAttributeParser.ParseProductAttributeMappingsAsync(mapping.ConditionAttributeXml))
                .Where(conditionMapping => productMappings.ContainsKey(conditionMapping.Id))
                .Select(conditionMapping => productMappings[conditionMapping.Id])
                .FirstOrDefault();
            if (choiceMapping?.AttributeControlType != AttributeControlType.Checkboxes)
                continue;

            var valueIds = _productAttributeParser.ParseValues(mapping.ConditionAttributeXml, choiceMapping.Id)
                .Select(value => int.TryParse(value, out var valueId) ? valueId : 0)
                .Where(valueId => valueId > 0)
                .ToList();
            if (valueIds.Count == 0)
                continue;

            choices[mapping.Id] = new TextOptionChoice(choiceMapping.Id, valueIds);
        }

        return choices;
    }

    public async Task<ReturnRequestItem> GetReturnRequestItemAsync(int returnRequestId)
    {
```

### Change 5 — `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ReturnSubmissionLogic.cs`

**5a. REPLACE `IsReplacementValidAsync, whole method`**

**FIND (lines 137–192)**

```csharp
    /// <summary>
    /// Whether a replacement fits its exchange type and could be ordered: a same-style exchange swaps the returned
    /// product's options; a different-style one is another product, on sale to the customer and in the catalogue of the
    /// packname the item was ordered for (as the picker offered it). Either needs every required option, and none the
    /// picker cannot take (rental dates, gift card details). An option that takes no values (a print name) is not
    /// chosen in the picker: it takes the returned line's text for the same product attribute, and is missing when the
    /// returned line has none.
    /// </summary>
    /// <param name="order">The returned item's order</param>
    /// <param name="orderItem">The returned order item</param>
    /// <param name="line">The submitted line</param>
    /// <returns>A task that represents the asynchronous operation; the task result is true when it fits</returns>
    protected virtual async Task<bool> IsReplacementValidAsync(Order order, OrderItem orderItem, ReturnWizardLine line)
    {
        if (line.ExchangeType == ExchangeType.Exact)
            return !line.ReplacementProductId.HasValue;

        if (!line.ReplacementProductId.HasValue)
            return true;

        var sameProduct = line.ReplacementProductId.Value == orderItem.ProductId;
        if (line.ExchangeType == ExchangeType.SameStyle ? !sameProduct : sameProduct)
            return false;

        var product = await _productService.GetProductByIdAsync(line.ReplacementProductId.Value);
        if (product == null || product.Deleted || product.IsGiftCard || product.IsRental || product.ProductType == ProductType.GroupedProduct)
            return false;

        //every required option carried from the returned line, or chosen and one of the product's values
        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
        var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(orderItem, mappings);

        foreach (var mapping in mappings.Where(mapping => mapping.IsRequired && !carriedTexts.ContainsKey(mapping.Id)))
        {
            if (!line.ReplacementAttributes.TryGetValue(mapping.Id, out var valueId)
                || (await _productAttributeService.GetProductAttributeValuesAsync(mapping.Id)).All(attributeValue => attributeValue.Id != valueId))
                return false;
        }

        //the returned product itself: the customer already has it
        if (sameProduct)
            return true;

        if (!product.Published || !product.VisibleIndividually)
            return false;

        //Opened here, not in an awaited helper: what an async method sets on an AsyncLocal is undone when it returns.
        //The catalogue is that of the packname the item was ordered for, as the picker's.
        var packNameOrderItem = await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, order.StoreId)
            ? await _cwOrderService.GetPackNameOrderItemAsync(orderItem.Id)
            : null;
        var packName = packNameOrderItem == null ? null : await _packNameService.GetPackNameByIdAsync(packNameOrderItem.PackNameId);
        using var catalogScope = packName == null ? null : PackNameCatalogScope.Begin(packName, ExchangeType.DifferentStyle);

        return await _aclService.AuthorizeAsync(product) && await _storeMappingService.AuthorizeAsync(product);
    }
```

**REPLACE WITH (61 lines)**

```csharp
    /// <summary>
    /// Whether a replacement fits its exchange type and could be ordered: a same-style exchange swaps the returned
    /// product's options; a different-style one is another product, on sale to the customer and in the catalogue of the
    /// packname the item was ordered for (as the picker offered it). Either needs every required option, and none the
    /// picker cannot take (rental dates, gift card details). An option that takes no values (a print name) is not
    /// chosen in the picker: it takes the returned line's text for the same product attribute, and is missing when the
    /// returned line has none. An option that only shows such a text option (an "add a name" checkbox) is not chosen
    /// either: it is set when the text is carried, and the text option it shows applies only then.
    /// </summary>
    /// <param name="order">The returned item's order</param>
    /// <param name="orderItem">The returned order item</param>
    /// <param name="line">The submitted line</param>
    /// <returns>A task that represents the asynchronous operation; the task result is true when it fits</returns>
    protected virtual async Task<bool> IsReplacementValidAsync(Order order, OrderItem orderItem, ReturnWizardLine line)
    {
        if (line.ExchangeType == ExchangeType.Exact)
            return !line.ReplacementProductId.HasValue;

        if (!line.ReplacementProductId.HasValue)
            return true;

        var sameProduct = line.ReplacementProductId.Value == orderItem.ProductId;
        if (line.ExchangeType == ExchangeType.SameStyle ? !sameProduct : sameProduct)
            return false;

        var product = await _productService.GetProductByIdAsync(line.ReplacementProductId.Value);
        if (product == null || product.Deleted || product.IsGiftCard || product.IsRental || product.ProductType == ProductType.GroupedProduct)
            return false;

        //every required option carried from the returned line, or chosen and one of the product's values; a text option
        //shown by a choice is required only with the choice, which is set only when its text is carried
        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
        var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(orderItem, mappings);
        var choices = await _exchangeService.GetTextOptionChoicesAsync(mappings);
        var choiceMappingIds = ExchangesHelper.GetChoiceMappingIds(choices);

        foreach (var mapping in mappings.Where(mapping => mapping.IsRequired && !carriedTexts.ContainsKey(mapping.Id)
                     && !choices.ContainsKey(mapping.Id) && !choiceMappingIds.Contains(mapping.Id)))
        {
            if (!line.ReplacementAttributes.TryGetValue(mapping.Id, out var valueId)
                || (await _productAttributeService.GetProductAttributeValuesAsync(mapping.Id)).All(attributeValue => attributeValue.Id != valueId))
                return false;
        }

        //the returned product itself: the customer already has it
        if (sameProduct)
            return true;

        if (!product.Published || !product.VisibleIndividually)
            return false;

        //Opened here, not in an awaited helper: what an async method sets on an AsyncLocal is undone when it returns.
        //The catalogue is that of the packname the item was ordered for, as the picker's.
        var packNameOrderItem = await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, order.StoreId)
            ? await _cwOrderService.GetPackNameOrderItemAsync(orderItem.Id)
            : null;
        var packName = packNameOrderItem == null ? null : await _packNameService.GetPackNameByIdAsync(packNameOrderItem.PackNameId);
        using var catalogScope = packName == null ? null : PackNameCatalogScope.Begin(packName, ExchangeType.DifferentStyle);

        return await _aclService.AuthorizeAsync(product) && await _storeMappingService.AuthorizeAsync(product);
    }
```

**5b. REPLACE**

**FIND (lines 6–9)**

```csharp
using Nop.Plugin.CW.Core.Domain.Returns;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

**REPLACE WITH (5 lines)**

```csharp
using Nop.Plugin.CW.Core.Domain.Returns;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

### Change 6 — `Plugins/Nop.Plugin.CW.Core/Factories/ExchangesModelFactory.cs`

**6a. REPLACE**

**FIND (lines 474–482)**

```csharp

        // An option the returned line carries text for (a print name) is not asked for: the replacement takes that text
        var returnedOrderItem = await _orderService.GetOrderItemByIdAsync(orderItemId);
        var carriedTexts = returnedOrderItem == null
            ? new Dictionary<int, string>()
            : await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem,
                await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id));

        // What this product needs that the picker has no field for. Non-empty stops the customer
```

**REPLACE WITH (17 lines)**

```csharp

        // An option the returned line carries text for (a print name) is not asked for: the replacement takes that text
        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
        var returnedOrderItem = await _orderService.GetOrderItemByIdAsync(orderItemId);
        var carriedTexts = returnedOrderItem == null
            ? new Dictionary<int, string>()
            : await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem, mappings);

        // Nor is an option that only shows a text option (an "add a name" checkbox): the replacement sets it with the
        // carried text, and there is nowhere here to type the text it would ask for
        var choiceMappingIds = ExchangesHelper.GetChoiceMappingIds(await _exchangeService.GetTextOptionChoicesAsync(mappings));
        if (choiceMappingIds.Count > 0)
            productModel.ProductAttributes = productModel.ProductAttributes
                .Where(attribute => !choiceMappingIds.Contains(attribute.Id))
                .ToList();

        // What this product needs that the picker has no field for. Non-empty stops the customer
```

**6b. REPLACE `PrepareReplacementProductModelAsync, whole method`**

**FIND (lines 172–246)**

```csharp
    /// <summary>
    /// Builds the replacement product a customer chose, from their submitted line
    /// </summary>
    /// <remarks>
    /// An option that takes no values (a print name) is not chosen in the picker: it takes the returned line's text for
    /// the same product attribute.
    /// </remarks>
    /// <param name="returnedOrderItem">The returned order item</param>
    /// <param name="line">The submitted line; must carry a replacement product id</param>
    /// <returns>The replacement product model; null when the product is gone (the server checks then refuse the line)</returns>
    protected virtual async Task<ReturnRequestGatherInfoModel.ReplacementProductModel> PrepareReplacementProductModelAsync(OrderItem returnedOrderItem, ReturnWizardLine line)
    {
        ArgumentNullException.ThrowIfNull(returnedOrderItem);
        ArgumentNullException.ThrowIfNull(line);

        var product = await _productService.GetProductByIdAsync(line.ReplacementProductId.Value);
        if (product == null || product.Deleted)
            return null;

        var model = new ReturnRequestGatherInfoModel.ReplacementProductModel
        {
            ProductId = product.Id,
            ProductName = product.Name,
            ProductSeName = await _urlRecordService.GetSeNameAsync(product)
        };

        var attributesXml = string.Empty;

        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
        var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem, mappings);

        foreach (var mapping in mappings)
        {
            if (carriedTexts.TryGetValue(mapping.Id, out var carriedText))
            {
                attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, carriedText);
                continue;
            }

            if (!line.ReplacementAttributes.TryGetValue(mapping.Id, out var attributeValueId))
                continue;

            var values = await _productAttributeService.GetProductAttributeValuesAsync(mapping.Id);
            var attributeValue = values.FirstOrDefault(v => v.Id == attributeValueId);

            if (attributeValue == null)
                continue;

            model.Attributes.Add(new ReturnRequestGatherInfoModel.ReplacementProductAttrModel
            {
                AttributeId = mapping.Id,
                AttributeValueId = attributeValue.Id
            });

            attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, attributeValue.Id.ToString());
        }

        model.PictureUrl = await _exchangesDisplayService.GetProductThumbUrlAsync(product.Id, attributesXml, CWCoreDefaults.ReturnItemThumbSize);

        var store = await _storeContext.GetCurrentStoreAsync();
        var customer = await _workContext.GetCurrentCustomerAsync();
        var replacementCart = _exchangesLogic.BuildSingleProductItemCart(store, product.Id, customer, attributesXml);
        var replacementPrice = await _exchangesLogic.CalculateCartItemsTotalAmountAsync(replacementCart);

        model.UnitPrice = replacementPrice ?? decimal.Zero;
        model.UnitPriceDisplay = await _exchangesDisplayService.FormatPriceAsync(model.UnitPrice);

        if (!string.IsNullOrEmpty(attributesXml))
        {
            model.AttributesInfo = await _productAttributeFormatter.FormatAttributesAsync(product, attributesXml);
            model.AttributesXml = attributesXml;
        }

        return model;
    }
```

**REPLACE WITH (87 lines)**

```csharp
    /// <summary>
    /// Builds the replacement product a customer chose, from their submitted line
    /// </summary>
    /// <remarks>
    /// An option that takes no values (a print name) is not chosen in the picker: it takes the returned line's text for
    /// the same product attribute. An option that only shows such a text option (an "add a name" checkbox) is not chosen
    /// either: it takes the values that show the carried text, and stays unset when no text is carried.
    /// </remarks>
    /// <param name="returnedOrderItem">The returned order item</param>
    /// <param name="line">The submitted line; must carry a replacement product id</param>
    /// <returns>The replacement product model; null when the product is gone (the server checks then refuse the line)</returns>
    protected virtual async Task<ReturnRequestGatherInfoModel.ReplacementProductModel> PrepareReplacementProductModelAsync(OrderItem returnedOrderItem, ReturnWizardLine line)
    {
        ArgumentNullException.ThrowIfNull(returnedOrderItem);
        ArgumentNullException.ThrowIfNull(line);

        var product = await _productService.GetProductByIdAsync(line.ReplacementProductId.Value);
        if (product == null || product.Deleted)
            return null;

        var model = new ReturnRequestGatherInfoModel.ReplacementProductModel
        {
            ProductId = product.Id,
            ProductName = product.Name,
            ProductSeName = await _urlRecordService.GetSeNameAsync(product)
        };

        var attributesXml = string.Empty;

        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
        var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem, mappings);
        var choices = await _exchangeService.GetTextOptionChoicesAsync(mappings);
        var choiceMappingIds = ExchangesHelper.GetChoiceMappingIds(choices);
        var carriedChoices = ExchangesHelper.FindCarriedChoices(carriedTexts, choices);

        foreach (var mapping in mappings)
        {
            if (carriedTexts.TryGetValue(mapping.Id, out var carriedText))
            {
                attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, carriedText);
                continue;
            }

            if (choiceMappingIds.Contains(mapping.Id))
            {
                if (carriedChoices.TryGetValue(mapping.Id, out var choiceValueIds))
                    foreach (var choiceValueId in choiceValueIds)
                        attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, choiceValueId.ToString());
                continue;
            }

            if (!line.ReplacementAttributes.TryGetValue(mapping.Id, out var attributeValueId))
                continue;

            var values = await _productAttributeService.GetProductAttributeValuesAsync(mapping.Id);
            var attributeValue = values.FirstOrDefault(v => v.Id == attributeValueId);

            if (attributeValue == null)
                continue;

            model.Attributes.Add(new ReturnRequestGatherInfoModel.ReplacementProductAttrModel
            {
                AttributeId = mapping.Id,
                AttributeValueId = attributeValue.Id
            });

            attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, attributeValue.Id.ToString());
        }

        model.PictureUrl = await _exchangesDisplayService.GetProductThumbUrlAsync(product.Id, attributesXml, CWCoreDefaults.ReturnItemThumbSize);

        var store = await _storeContext.GetCurrentStoreAsync();
        var customer = await _workContext.GetCurrentCustomerAsync();
        var replacementCart = _exchangesLogic.BuildSingleProductItemCart(store, product.Id, customer, attributesXml);
        var replacementPrice = await _exchangesLogic.CalculateCartItemsTotalAmountAsync(replacementCart);

        model.UnitPrice = replacementPrice ?? decimal.Zero;
        model.UnitPriceDisplay = await _exchangesDisplayService.FormatPriceAsync(model.UnitPrice);

        if (!string.IsNullOrEmpty(attributesXml))
        {
            model.AttributesInfo = await _productAttributeFormatter.FormatAttributesAsync(product, attributesXml);
            model.AttributesXml = attributesXml;
        }

        return model;
    }
```

### Change 7 — `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ExchangesLogic.cs`

**7a. REPLACE `ModifyExchangedItemDetailsAsync, whole method`**

**FIND (lines 962–1012)**

```csharp

    /// <summary>
    /// Changes the options of an exchange's replacement; an option not posted keeps the value it has, and an option that
    /// takes no values (a print name) takes the returned line's text for the same product attribute
    /// </summary>
    /// <param name="returnRequestItem">The exchange</param>
    /// <param name="selectedAttributes">The options chosen</param>
    /// <returns>A task that represents the asynchronous operation; the task result is false when the exchange has no replacement to change</returns>
    public virtual async Task<bool> ModifyExchangedItemDetailsAsync(ReturnRequestItem returnRequestItem, IEnumerable<SelectedProductAttribute> selectedAttributes)
    {
        var replacementItem = await _exchangeService.GetReplacementItemAsync(returnRequestItem.Id);
        if (replacementItem == null)
            return false;

        var replacementProduct = await _productService.GetProductByIdAsync(replacementItem.ProductId);
        if (replacementProduct == null)
            return false;

        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(replacementProduct.Id);

        //the replacement's current options, with the posted ones in their place
        var selections = new Dictionary<int, int>();
        foreach (var mapping in mappings)
            if (int.TryParse(_productAttributeParser.ParseValues(replacementItem.AttributesXml, mapping.Id).FirstOrDefault(), out var currentValueId))
                selections[mapping.Id] = currentValueId;

        foreach (var selected in selectedAttributes)
            selections[selected.AttributeId] = selected.AttributeValueId;

        var attributesXml = await GenerateProductAttributesXmlAsync(replacementProduct,
            selections.Select(selection => new SelectedProductAttribute { AttributeId = selection.Key, AttributeValueId = selection.Value }));

        //an option that takes no values is never posted: it takes the returned line's text again
        var returnedOrderItem = await _orderService.GetOrderItemByIdAsync(returnRequestItem.ReturnedOrderItemId);
        if (returnedOrderItem != null)
        {
            var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem, mappings);
            foreach (var mapping in mappings.Where(mapping => carriedTexts.ContainsKey(mapping.Id)))
                attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, carriedTexts[mapping.Id]);
        }

        if (string.IsNullOrEmpty(attributesXml))
            return false;

        replacementItem.AttributesXml = attributesXml;
        replacementItem.AttributesInfo = await _productAttributeFormatter.FormatAttributesAsync(replacementProduct, attributesXml);

        await _exchangeService.UpdateReplacementItemAsync(replacementItem);

        return true;
    }
```

**REPLACE WITH (64 lines)**

```csharp

    /// <summary>
    /// Changes the options of an exchange's replacement; an option not posted keeps the value it has, an option that
    /// takes no values (a print name) takes the returned line's text for the same product attribute, and an option that
    /// only shows such a text option (an "add a name" checkbox) is set when that text is carried and unset otherwise
    /// </summary>
    /// <param name="returnRequestItem">The exchange</param>
    /// <param name="selectedAttributes">The options chosen</param>
    /// <returns>A task that represents the asynchronous operation; the task result is false when the exchange has no replacement to change</returns>
    public virtual async Task<bool> ModifyExchangedItemDetailsAsync(ReturnRequestItem returnRequestItem, IEnumerable<SelectedProductAttribute> selectedAttributes)
    {
        var replacementItem = await _exchangeService.GetReplacementItemAsync(returnRequestItem.Id);
        if (replacementItem == null)
            return false;

        var replacementProduct = await _productService.GetProductByIdAsync(replacementItem.ProductId);
        if (replacementProduct == null)
            return false;

        var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(replacementProduct.Id);

        //an option that only shows a text option (an "add a name" checkbox) is never chosen: it follows the carried text
        var choices = await _exchangeService.GetTextOptionChoicesAsync(mappings);
        var choiceMappingIds = ExchangesHelper.GetChoiceMappingIds(choices);

        //the replacement's current options, with the posted ones in their place
        var selections = new Dictionary<int, int>();
        foreach (var mapping in mappings.Where(mapping => !choiceMappingIds.Contains(mapping.Id)))
            if (int.TryParse(_productAttributeParser.ParseValues(replacementItem.AttributesXml, mapping.Id).FirstOrDefault(), out var currentValueId))
                selections[mapping.Id] = currentValueId;

        foreach (var selected in selectedAttributes.Where(selected => !choiceMappingIds.Contains(selected.AttributeId)))
            selections[selected.AttributeId] = selected.AttributeValueId;

        var attributesXml = await GenerateProductAttributesXmlAsync(replacementProduct,
            selections.Select(selection => new SelectedProductAttribute { AttributeId = selection.Key, AttributeValueId = selection.Value }));

        //an option that takes no values is never posted: it takes the returned line's text again, with the choice that
        //shows it
        var returnedOrderItem = await _orderService.GetOrderItemByIdAsync(returnRequestItem.ReturnedOrderItemId);
        if (returnedOrderItem != null)
        {
            var carriedTexts = await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem, mappings);
            foreach (var mapping in mappings.Where(mapping => carriedTexts.ContainsKey(mapping.Id)))
                attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, carriedTexts[mapping.Id]);

            foreach (var (choiceMappingId, choiceValueIds) in ExchangesHelper.FindCarriedChoices(carriedTexts, choices))
            {
                var choiceMapping = mappings.First(mapping => mapping.Id == choiceMappingId);
                foreach (var choiceValueId in choiceValueIds)
                    attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, choiceMapping, choiceValueId.ToString());
            }
        }

        if (string.IsNullOrEmpty(attributesXml))
            return false;

        replacementItem.AttributesXml = attributesXml;
        replacementItem.AttributesInfo = await _productAttributeFormatter.FormatAttributesAsync(replacementProduct, attributesXml);

        await _exchangeService.UpdateReplacementItemAsync(replacementItem);

        return true;
    }
```

### Change 8 — `Plugins/Nop.Plugin.CW.Core/Services/Catalog/ProductAttributeParserOverride.cs`

**8a. ADD FILE** (103 lines; UTF-8 with BOM, CRLF)

```csharp
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Data;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Media;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// nop's product attribute parser, finding a line's combination without the checkboxes no combination is made of
/// </summary>
public class ProductAttributeParserOverride : ProductAttributeParser
{
    #region Ctor

    public ProductAttributeParserOverride(ICurrencyService currencyService,
        IDownloadService downloadService,
        ILocalizationService localizationService,
        IProductAttributeService productAttributeService,
        IRepository<ProductAttributeValue> productAttributeValueRepository,
        IWorkContext workContext) : base(currencyService,
            downloadService,
            localizationService,
            productAttributeService,
            productAttributeValueRepository,
            workContext)
    {
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The options of a line that are in none of the product's combinations
    /// </summary>
    /// <param name="selectedMappingIds">The mapping ids of the line's options</param>
    /// <param name="combinationMappingIds">The mapping ids of each of the product's combinations</param>
    /// <returns>The line's mapping ids that no combination has</returns>
    internal static ISet<int> FindOptionsOutsideCombinations(IEnumerable<int> selectedMappingIds, IEnumerable<IEnumerable<int>> combinationMappingIds)
    {
        ArgumentNullException.ThrowIfNull(selectedMappingIds);
        ArgumentNullException.ThrowIfNull(combinationMappingIds);

        var inCombinations = combinationMappingIds.SelectMany(mappingIds => mappingIds).ToHashSet();

        return selectedMappingIds.Where(mappingId => !inCombinations.Contains(mappingId)).ToHashSet();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Finds a line's combination as nop does, leaving out the checkboxes that are in none of the product's combinations
    /// </summary>
    /// <remarks>
    /// nop matches a combination only when the line has exactly the combination's options, so a checkbox that no
    /// combination is made of (an "add a name" checkbox beside the size and colour of a variant) makes every line that
    /// ticks it match no combination: the line would lose the combination's price, SKU, stock and picture, and the Odoo
    /// variant it is for. Leaving such checkboxes out finds the combination the rest of the line selects. Only
    /// checkboxes: a dropdown, radio list or colour that no combination has yet is a new variant dimension, and nop's
    /// admin (generate combinations, add a combination) relies on it matching nothing. A product without combinations
    /// finds none, as in nop. Applied only when non-combinable options are ignored (nop's default); a caller comparing
    /// every option gets nop's answer. The price of a checkbox left out is added to the combination's price by the cart
    /// (ShoppingCartOverrideService.GetUnitPriceAsync).
    /// </remarks>
    /// <param name="product">Product</param>
    /// <param name="attributesXml">The line's attributes in XML format</param>
    /// <param name="ignoreNonCombinableAttributes">Whether non-combinable attributes are ignored</param>
    /// <returns>A task that represents the asynchronous operation; the task result is the combination, or null</returns>
    public override async Task<ProductAttributeCombination> FindProductAttributeCombinationAsync(Product product,
        string attributesXml, bool ignoreNonCombinableAttributes = true)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (!ignoreNonCombinableAttributes || string.IsNullOrEmpty(attributesXml))
            return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);

        // A line that ticks no checkbox is nop's question as it is
        var checkboxes = (await ParseProductAttributeMappingsAsync(attributesXml))
            .Where(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes)
            .ToList();
        if (checkboxes.Count == 0)
            return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);

        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);
        if (combinations.Count == 0)
            return null;

        var outside = FindOptionsOutsideCombinations(checkboxes.Select(mapping => mapping.Id),
            combinations.Select(combination => ParseAttributeIds(combination.AttributesXml)));

        foreach (var mapping in checkboxes.Where(mapping => outside.Contains(mapping.Id)))
            attributesXml = RemoveProductAttribute(attributesXml, mapping);

        return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);
    }

    #endregion
}
```

### Change 9 — `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`

**9a. REPLACE**

**FIND (lines 102–105)**

```csharp

        services.AddScoped<IProductService, ProductOverrideService>();

        services.AddScoped<IPluginService, PluginOverrideService>();
```

**REPLACE WITH (5 lines)**

```csharp

        services.AddScoped<IProductService, ProductOverrideService>();
        services.AddScoped<IProductAttributeParser, ProductAttributeParserOverride>();

        services.AddScoped<IPluginService, PluginOverrideService>();
```

### Change 10 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`

**10a. REPLACE**

**FIND (lines 418–421)**

```csharp
    #region Overrides

    /// <summary>
    /// The customer's cart as every screen should see it: nop's cart without the lines of packnames that
```

**REPLACE WITH (72 lines)**

```csharp
    #region Overrides

    /// <summary>
    /// nop's unit price, plus the price of the options the line's combination is not made of
    /// </summary>
    /// <remarks>
    /// When the line's combination has its own price (a variant priced from Odoo), nop takes that price and ignores
    /// every option's price adjustment. That is right for the options the combination is made of, whose price it is,
    /// but a checkbox that no combination is made of (an "add a name" checkbox, which the combination is found without:
    /// ProductAttributeParserOverride) would then cost nothing. Its price adjustment is added to the combination's
    /// price; a percentage adjustment is a percentage of the combination's price. The amount added takes no discount:
    /// nop works out a combination price's discounts on that price alone.
    /// </remarks>
    /// <param name="product">Product</param>
    /// <param name="customer">Customer</param>
    /// <param name="store">Store</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="attributesXml">Product attributes (XML format)</param>
    /// <param name="customerEnteredPrice">Customer entered price (if specified)</param>
    /// <param name="rentalStartDate">Rental start date (null for not rental products)</param>
    /// <param name="rentalEndDate">Rental end date (null for not rental products)</param>
    /// <param name="includeDiscounts">A value indicating whether include discounts or not for price computation</param>
    /// <returns>A task that represents the asynchronous operation; the task result is the unit price (one item), the
    /// applied discount amount and the applied discounts</returns>
    public override async Task<(decimal unitPrice, decimal discountAmount, List<Discount> appliedDiscounts)> GetUnitPriceAsync(Product product,
        Customer customer,
        Store store,
        ShoppingCartType shoppingCartType,
        int quantity,
        string attributesXml,
        decimal customerEnteredPrice,
        DateTime? rentalStartDate, DateTime? rentalEndDate,
        bool includeDiscounts)
    {
        var (unitPrice, discountAmount, appliedDiscounts) = await base.GetUnitPriceAsync(product, customer, store, shoppingCartType,
            quantity, attributesXml, customerEnteredPrice, rentalStartDate, rentalEndDate, includeDiscounts);

        if (string.IsNullOrEmpty(attributesXml))
            return (unitPrice, discountAmount, appliedDiscounts);

        // Only a ticked checkbox can be outside the line's combination (ProductAttributeParserOverride)
        if (!(await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml))
                .Any(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes))
            return (unitPrice, discountAmount, appliedDiscounts);

        var combination = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
        if (combination?.OverriddenPrice is not decimal combinationPrice)
            return (unitPrice, discountAmount, appliedDiscounts);

        var combinationMappingIds = (await _productAttributeParser.ParseProductAttributeMappingsAsync(combination.AttributesXml))
            .Select(mapping => mapping.Id)
            .ToHashSet();

        var adjustment = decimal.Zero;
        foreach (var value in await _productAttributeParser.ParseProductAttributeValuesAsync(attributesXml))
            if (!combinationMappingIds.Contains(value.ProductAttributeMappingId))
                adjustment += await _priceCalculationService.GetProductAttributeValuePriceAdjustmentAsync(product, value, customer, store,
                    combinationPrice, quantity);

        if (adjustment == decimal.Zero)
            return (unitPrice, discountAmount, appliedDiscounts);

        unitPrice += adjustment;
        if (_shoppingCartSettings.RoundPricesDuringCalculation)
            unitPrice = await _priceCalculationService.RoundPriceAsync(unitPrice);

        return (unitPrice, discountAmount, appliedDiscounts);
    }

    /// <summary>
    /// The customer's cart as every screen should see it: nop's cart without the lines of packnames that
```

**10b. REPLACE**

**FIND (lines 6–10)**

```csharp
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Events;
using Nop.Data;
```

**REPLACE WITH (7 lines)**

```csharp
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Data;
```

### Change 11 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs`

**11a. REPLACE**

**FIND (lines 52–54)**

```csharp
    /// </summary>
    public int PrintNameProductAttributeId { get; set; }
}
```

**REPLACE WITH (10 lines)**

```csharp
    /// </summary>
    public int PrintNameProductAttributeId { get; set; }

    /// <summary>
    /// The nop product attribute of the "add a name" checkbox a product with an optional print name gets, priced at
    /// the extra Odoo charges for the name; the name's text box shows, and is required, only when it is ticked.
    /// 0 = an optional print name is a plain text box with no charge.
    /// </summary>
    public int PrintNameChoiceProductAttributeId { get; set; }
}
```

### Change 12 — `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs`

**12a. REPLACE**

**FIND (lines 71–76)**

```csharp

    /// <summary>
    /// The product attributes to choose from, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableProductAttributes { get; set; } = new List<SelectListItem>();
}
```

**REPLACE WITH (18 lines)**

```csharp

    /// <summary>
    /// The nop product attribute of the "add a name" checkbox of an optional print name; 0 when an optional print name
    /// is a plain text box.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.PrintNameChoiceProductAttributeId")]
    public int PrintNameChoiceProductAttributeId { get; init; }

    /// <summary>
    /// The product attributes to choose from for the print name, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableProductAttributes { get; set; } = new List<SelectListItem>();

    /// <summary>
    /// The product attributes to choose from for the "add a name" checkbox, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableChoiceProductAttributes { get; set; } = new List<SelectListItem>();
}
```

### Change 13 — `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs`

**13a. REPLACE**

**FIND (lines 44–47)**

```csharp
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.None"] = "None (print names not synced)",

        // Orders page
```

**REPLACE WITH (8 lines)**

```csharp
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.None"] = "None (print names not synced)",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId"] = "\"Add a name\" attribute",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.Hint"] = "The product attribute of the checkbox a product with an optional print name gets, priced at the extra Odoo charges for the name (the value of Odoo's print name attribute, such as \"Add Name\"). The name box shows, and must be filled in, only when the checkbox is ticked. Choose None to give an optional print name a plain text box, with no charge. Use an attribute of its own, not the print name attribute.",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.None"] = "None (an optional print name is free)",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.SameAsPrintName"] = "Choose an attribute other than the print name attribute.",

        // Orders page
```

### Change 14 — `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs`

**14a. REPLACE `Configure (POST), whole method`**

**FIND (lines 233–266)**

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

**REPLACE WITH (41 lines)**

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        // The checkbox and the text box are two mappings of one product, so they need two attributes
        if (model.PrintNameChoiceProductAttributeId > 0 && model.PrintNameChoiceProductAttributeId == model.PrintNameProductAttributeId)
            ModelState.AddModelError(nameof(ConfigurationModel.PrintNameChoiceProductAttributeId),
                await _localizationService.GetResourceAsync("Integration.Odoo.Fields.PrintNameChoiceProductAttributeId.SameAsPrintName"));

        if (!ModelState.IsValid)
        {
            // The attribute lists are not posted back; without them the dropdowns would come back empty
            model.AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource);
            model.AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource);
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
        settings.PrintNameChoiceProductAttributeId = Math.Max(model.PrintNameChoiceProductAttributeId, 0);

        // StoreId = 0 → global setting (not store-scoped)
        await _settingService.SaveSettingAsync(settings, storeId: 0);
        await _settingService.ClearCacheAsync();

        _notificationService.SuccessNotification(
            await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }
```

**14b. REPLACE**

**FIND (lines 133–137)**

```csharp
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
        AvailableProductAttributes = await PrepareAvailableProductAttributesAsync()
    };

```

**REPLACE WITH (7 lines)**

```csharp
        ExchangeFeeProductCode = settings.ExchangeFeeProductCode,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
        PrintNameChoiceProductAttributeId = settings.PrintNameChoiceProductAttributeId,
        AvailableProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameNoneResource),
        AvailableChoiceProductAttributes = await PrepareAvailableProductAttributesAsync(PrintNameChoiceNoneResource)
    };

```

**14c. REPLACE `PrepareAvailableProductAttributesAsync, whole method`**

**FIND (lines 97–116)**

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
```

**REPLACE WITH (21 lines)**

```csharp

    /// <summary>
    /// The product attributes a print-name setting can name, "None" (0) first.
    /// </summary>
    /// <param name="noneResourceKey">The resource of the "None" entry, which says what None means for that setting</param>
    protected async Task<IList<SelectListItem>> PrepareAvailableProductAttributesAsync(string noneResourceKey)
    {
        var items = new List<SelectListItem>
        {
            new()
            {
                Text = await _localizationService.GetResourceAsync(noneResourceKey),
                Value = "0"
            }
        };

        foreach (var productAttribute in await _productAttributeService.GetAllProductAttributesAsync())
            items.Add(new SelectListItem { Text = productAttribute.Name, Value = productAttribute.Id.ToString() });

        return items;
    }
```

**14d. REPLACE**

**FIND (lines 39–42)**

```csharp
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
```

**REPLACE WITH (10 lines)**

```csharp
    #region Fields

    /// <summary>The "None" entry of the print name attribute's list</summary>
    protected const string PrintNameNoneResource = "Integration.Odoo.Fields.PrintNameProductAttributeId.None";

    /// <summary>The "None" entry of the "add a name" checkbox attribute's list</summary>
    protected const string PrintNameChoiceNoneResource = "Integration.Odoo.Fields.PrintNameChoiceProductAttributeId.None";

    protected readonly ISettingService _settingService;
    protected readonly ILocalizationService _localizationService;
```

### Change 15 — `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml`

**15a. REPLACE `the body of the Products from Odoo card`**

**FIND (lines 127–142)**

```cshtml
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
```

**REPLACE WITH (26 lines)**

```cshtml
                        <div class="card-body">
                            <p>
                                The product sync gives each product the print name option Odoo sets on it: a text box for the name to print, optional or required, or none. An optional print name can also cost extra in Odoo: with an "add a name" attribute chosen, the product gets a checkbox priced at that extra, and the name box shows when it is ticked.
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

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="PrintNameChoiceProductAttributeId" />
                                </div>
                                <div class="col-md-9">
                                    <nop-select asp-for="PrintNameChoiceProductAttributeId" asp-items="Model.AvailableChoiceProductAttributes" />
                                    <span asp-validation-for="PrintNameChoiceProductAttributeId"></span>
                                </div>
                            </div>
                        </div>
                    </nop-card>
```

### Change 16 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**16a. REPLACE**

**FIND (lines 405–409)**

```csharp
            {
                // Only the fields the sync reads (see GetProductVariantsAsync for why).
                fields = new[] { "id", "name", "display_name", "attribute_id", "price_extra", "html_color" },
                domain = new object[] { new object[] { "product_tmpl_id", "=", productId } }
            };
```

**REPLACE WITH (5 lines)**

```csharp
            {
                // Only the fields the sync reads (see GetProductVariantsAsync for why).
                fields = new[] { "id", "name", "display_name", "attribute_id", "price_extra", "html_color", "ptav_active" },
                domain = new object[] { new object[] { "product_tmpl_id", "=", productId } }
            };
```

### Change 17 — `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

**17a. REPLACE**

**FIND (lines 1742–1745)**

```csharp
        }

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
```

**REPLACE WITH (16 lines)**

```csharp
        }

        // The "add a name" checkbox attribute, checked the same way; it is used only with a print-name attribute
        _printNameChoiceAttributeId = _printNameAttributeId > 0 ? _settings.PrintNameChoiceProductAttributeId : 0;
        if (_printNameChoiceAttributeId == _printNameAttributeId)
            _printNameChoiceAttributeId = 0;
        else if (_printNameChoiceAttributeId > 0 && await _productAttributeService.GetProductAttributeByIdAsync(_printNameChoiceAttributeId) == null)
        {
            await _odooLog.WarningAsync(
                $"The \"add a name\" attribute set on the Odoo Settings page (ID {_printNameChoiceAttributeId}) no longer exists in nop. Optional print names are synced as plain text boxes in this run.",
                logEventId, entityType: "ProductSync");
            _printNameChoiceAttributeId = 0;
        }

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
```

**17b. REPLACE `SyncPrintNameAttributeAsync, whole method, replaced by four members`**

**FIND (lines 1224–1313)**

```csharp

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

**REPLACE WITH (271 lines)**

```csharp

    /// <summary>
    /// How a nop product shows a print name for what Odoo asks of it
    /// </summary>
    /// <param name="requirement">What Odoo's <c>estore_print_name</c> asks; null (a value this code does not know) is none</param>
    /// <param name="hasChoiceAttribute">Whether an "add a name" attribute is set (<see cref="OdooSettings.PrintNameChoiceProductAttributeId"/>)</param>
    /// <returns>Whether the product has the print name text box; whether the text box is required (with the checkbox:
    /// once the checkbox is ticked); and whether the product has the "add a name" checkbox</returns>
    internal static (bool TextBox, bool TextRequired, bool Choice) GetPrintNameShape(PrintNameRequirement? requirement, bool hasChoiceAttribute) =>
        requirement switch
        {
            PrintNameRequirement.Required => (true, true, false),
            PrintNameRequirement.Optional when hasChoiceAttribute => (true, true, true),
            PrintNameRequirement.Optional => (true, false, false),
            _ => (false, false, false)
        };

    /// <summary>
    /// The value of Odoo's print-name attribute on a product template (such as "Add Name"), which carries the extra Odoo
    /// charges for the name in its <c>price_extra</c>. Only an active one: Odoo keeps the values of a removed line or
    /// value, deactivated (<c>ptav_active</c> false), with their old price.
    /// </summary>
    /// <param name="templateValues">The template's attribute values</param>
    /// <param name="printNameAttributeIds">The Odoo attributes the companies name as their print-name attribute</param>
    /// <returns>The active value with the lowest id when there are several; null when the template has none</returns>
    internal static ProductTemplateAttributeValueResponse FindPrintNameValue(IEnumerable<ProductTemplateAttributeValueResponse> templateValues,
        ICollection<int> printNameAttributeIds) =>
        templateValues?
            .Where(value => value.PtavActive && value.Attribute != null && printNameAttributeIds.Contains(value.Attribute.Id))
            .OrderBy(value => value.Id)
            .FirstOrDefault();

    /// <summary>
    /// Makes the product's "add a name" checkbox match Odoo: one value, named and priced as the value of Odoo's
    /// print-name attribute on the template. Creates the checkbox when the product has none, where the text box is.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="odooProduct">The Odoo template</param>
    /// <param name="choice">The product's checkbox mapping; null when it has none</param>
    /// <param name="text">The product's print name text box; null when it has none</param>
    /// <param name="mappings">The product's mappings, as read before this step</param>
    /// <returns>The checkbox, its value, and whether anything changed. A null checkbox when the template has no value
    /// of Odoo's print-name attribute (logged; nothing is changed and the product is retried)</returns>
    private async Task<(ProductAttributeMapping Choice, ProductAttributeValue Value, bool Changed)> SyncPrintNameChoiceAsync(int logEventId,
        Product product, OdooProductResponse odooProduct, ProductAttributeMapping choice, ProductAttributeMapping text,
        IList<ProductAttributeMapping> mappings)
    {
        var odooValue = FindPrintNameValue(await _odooApiService.GetProductTemplateAttributeValuesAsync(odooProduct.Id), _odooPrintNameAttributeIds);
        if (odooValue == null)
        {
            await _odooLog.WarningAsync(
                $"_____Product '{product.Name}' (ID: {product.Id}) has an optional print name in Odoo, but no value of Odoo's print name attribute to price it. Its print name is left as it is.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (null, null, false);
        }

        var changed = false;

        if (choice == null)
        {
            choice = new ProductAttributeMapping
            {
                ProductId = product.Id,
                ProductAttributeId = _printNameChoiceAttributeId,
                AttributeControlType = AttributeControlType.Checkboxes,
                IsRequired = false,
                // Where the text box is (the text box moves after it), else after the attributes the product already has
                DisplayOrder = text?.DisplayOrder ?? (mappings.Count == 0 ? 0 : mappings.Max(m => m.DisplayOrder) + 1)
            };
            await _productAttributeService.InsertProductAttributeMappingAsync(choice);
            await _odooLog.InformationAsync(
                $"_____Added the \"add a name\" checkbox to product '{product.Name}' (ID: {product.Id}).",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            changed = true;
        }

        var name = odooValue.Name ?? odooValue.DisplayName ?? "Add Name";
        // nop keeps a price adjustment to four decimals; more would read as a change on every run
        var price = Math.Round((decimal)odooValue.PriceExtra, 4);

        // The checkbox has exactly one value: the one the customer ticks to add a name
        var values = (await _productAttributeService.GetProductAttributeValuesAsync(choice.Id)).ToList();
        var value = values.FirstOrDefault();
        foreach (var extraValue in values.Skip(1))
        {
            await _productAttributeService.DeleteProductAttributeValueAsync(extraValue);
            changed = true;
        }

        if (value == null)
        {
            value = new ProductAttributeValue
            {
                ProductAttributeMappingId = choice.Id,
                Name = name,
                PriceAdjustment = price,
                AttributeValueType = AttributeValueType.Simple,
                IsPreSelected = false,
                DisplayOrder = 0
            };
            await _productAttributeService.InsertProductAttributeValueAsync(value);
            changed = true;
        }
        else if (value.Name != name || value.PriceAdjustment != price || value.PriceAdjustmentUsePercentage || value.IsPreSelected)
        {
            value.Name = name;
            value.PriceAdjustment = price;
            value.PriceAdjustmentUsePercentage = false;
            value.IsPreSelected = false;
            await _productAttributeService.UpdateProductAttributeValueAsync(value);
            await _odooLog.InformationAsync(
                $"_____The \"add a name\" checkbox of product '{product.Name}' (ID: {product.Id}) is now '{name}', {price:0.00} extra.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            changed = true;
        }

        return (choice, value, changed);
    }

    /// <summary>
    /// Makes the product's print name match Odoo's <c>estore_print_name</c> (<see cref="GetPrintNameShape"/>): none
    /// removes the text box and the "add a name" checkbox; required keeps a required text box; optional keeps a text box
    /// the customer may fill in or, while an "add a name" attribute is set, a checkbox priced at the extra Odoo charges
    /// for the name and a text box that shows, and must be filled in, only when the checkbox is ticked. A text box takes
    /// no values, so it is in no combination; the checkbox takes a value but is in no combination either, and CW.Core's
    /// catalogue finds a line's combination without it and adds its price to the combination's. Mappings of other
    /// attributes are not touched, nor a print name mapping that is not a text box, nor a checkbox mapping that is not
    /// a checkbox. Where Odoo asks for a print name, also removes the product's specification made from Odoo's own
    /// print-name attribute, which the text box replaces. Does nothing while no print-name attribute is set.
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
            var text = mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameAttributeId);
            var choice = _printNameChoiceAttributeId > 0
                ? mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameChoiceAttributeId)
                : null;

            if (text != null && text.AttributeControlType != AttributeControlType.TextBox)
            {
                await _odooLog.WarningAsync(
                    $"_____The print name attribute of product '{product.Name}' (ID: {product.Id}) is a {text.AttributeControlType}, not a text box. Left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, specificationRemoved);
            }

            if (choice != null && choice.AttributeControlType != AttributeControlType.Checkboxes)
            {
                await _odooLog.WarningAsync(
                    $"_____The \"add a name\" attribute of product '{product.Name}' (ID: {product.Id}) is a {choice.AttributeControlType}, not checkboxes. Its print name is left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, specificationRemoved);
            }

            var shape = GetPrintNameShape(requirement, _printNameChoiceAttributeId > 0);
            var changed = specificationRemoved;

            // A checkbox goes where there is no optional print name to price, and where the "add a name" attribute is
            // now another one or None. The one that showed the text box is found through the text box's condition,
            // because the setting may no longer name its attribute.
            var checkboxIds = text == null || string.IsNullOrEmpty(text.ConditionAttributeXml)
                ? new HashSet<int>()
                : (await _productAttributeParser.ParseProductAttributeMappingsAsync(text.ConditionAttributeXml))
                    .Select(mapping => mapping.Id)
                    .ToHashSet();
            if (choice != null)
                checkboxIds.Add(choice.Id);

            foreach (var stale in mappings.Where(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes
                         && checkboxIds.Contains(mapping.Id) && (!shape.Choice || mapping.Id != choice?.Id)).ToList())
            {
                await _productAttributeService.DeleteProductAttributeMappingAsync(stale);
                await _odooLog.InformationAsync(shape.Choice
                        ? $"_____Removed the \"add a name\" checkbox of another attribute from product '{product.Name}' (ID: {product.Id}): the \"add a name\" attribute has changed."
                        : $"_____Removed the \"add a name\" checkbox from product '{product.Name}' (ID: {product.Id}): its print name is not optional in Odoo, or no \"add a name\" attribute is set.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                if (stale.Id == choice?.Id)
                    choice = null;
                changed = true;
            }

            if (!shape.TextBox)
            {
                if (text == null)
                    return (true, changed);

                await _productAttributeService.DeleteProductAttributeMappingAsync(text);
                await _odooLog.InformationAsync(
                    $"_____Removed the print name attribute from product '{product.Name}' (ID: {product.Id}): it has no print name in Odoo.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            // With the checkbox, the text box applies only while the checkbox's value is ticked
            string conditionXml = null;
            if (shape.Choice)
            {
                var (syncedChoice, choiceValue, choiceChanged) = await SyncPrintNameChoiceAsync(logEventId, product, odooProduct, choice, text, mappings);
                if (syncedChoice == null)
                    return (false, changed);

                choice = syncedChoice;
                changed |= choiceChanged;
                conditionXml = _productAttributeParser.AddProductAttribute(string.Empty, choice, choiceValue.Id.ToString());
            }

            var requiredText = shape.Choice ? "shown by the \"add a name\" checkbox" : shape.TextRequired ? "required" : "optional";

            if (text == null)
            {
                var lastOrder = mappings.Count == 0 ? -1 : mappings.Max(m => m.DisplayOrder);
                text = new ProductAttributeMapping
                {
                    ProductId = product.Id,
                    ProductAttributeId = _printNameAttributeId,
                    AttributeControlType = AttributeControlType.TextBox,
                    IsRequired = shape.TextRequired,
                    ConditionAttributeXml = conditionXml,
                    // After the attributes the product already has, the checkbox included
                    DisplayOrder = Math.Max(lastOrder, choice?.DisplayOrder ?? lastOrder) + 1
                };
                await _productAttributeService.InsertProductAttributeMappingAsync(text);
                await _odooLog.InformationAsync(
                    $"_____Added the print name attribute to product '{product.Name}' (ID: {product.Id}), {requiredText}.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            // The text box follows the checkbox that shows it
            var displayOrder = choice != null && text.DisplayOrder <= choice.DisplayOrder ? choice.DisplayOrder + 1 : text.DisplayOrder;

            if (text.IsRequired == shape.TextRequired
                && string.Equals(text.ConditionAttributeXml ?? string.Empty, conditionXml ?? string.Empty, StringComparison.Ordinal)
                && text.DisplayOrder == displayOrder)
                return (true, changed);

            text.IsRequired = shape.TextRequired;
            text.ConditionAttributeXml = conditionXml;
            text.DisplayOrder = displayOrder;
            await _productAttributeService.UpdateProductAttributeMappingAsync(text);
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

**17c. REPLACE `the constructor, whole`**

**FIND (lines 101–135)**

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
        _odooApiService = odooApiService;
        _storeMapService = storeMapService;
        _multiStoreService = multiStoreService;
        _aclService = aclService;
        _genericAttributeService = genericAttributeService;
        _productRepository = productRepository;
        _settings = settings;
    }
```

**REPLACE WITH (37 lines)**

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
        IOdooApiService odooApiService,
        IOdooStoreMapService storeMapService,
        IMultiStoreService multiStoreService,
        IAclOverrideService aclService,
        IGenericAttributeService genericAttributeService,
        IRepository<Product> productRepository,
        IProductAttributeParser productAttributeParser,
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
        _odooApiService = odooApiService;
        _storeMapService = storeMapService;
        _multiStoreService = multiStoreService;
        _aclService = aclService;
        _genericAttributeService = genericAttributeService;
        _productRepository = productRepository;
        _productAttributeParser = productAttributeParser;
        _settings = settings;
    }
```

**17d. REPLACE**

**FIND (lines 69–72)**

```csharp
    private int _printNameAttributeId;

    /// <summary>
    /// The Odoo attributes the companies name as their print-name attribute, loaded at the start of each run while a
```

**REPLACE WITH (11 lines)**

```csharp
    private int _printNameAttributeId;

    /// <summary>
    /// The product attribute of the "add a name" checkbox of an optional print name
    /// (<see cref="OdooSettings.PrintNameChoiceProductAttributeId"/>), checked at the start of each run; 0 when an
    /// optional print name is a plain text box.
    /// </summary>
    private int _printNameChoiceAttributeId;

    /// <summary>
    /// The Odoo attributes the companies name as their print-name attribute, loaded at the start of each run while a
```

**17e. REPLACE**

**FIND (lines 38–41)**

```csharp
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IRepository<Product> _productRepository;
    private readonly OdooSettings _settings;

```

**REPLACE WITH (5 lines)**

```csharp
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IRepository<Product> _productRepository;
    private readonly IProductAttributeParser _productAttributeParser;
    private readonly OdooSettings _settings;

```

### Change 18 — `Plugins/Nop.Plugin.Integration.Odoo/plugin.json`

**18a. REPLACE**

**FIND (lines 3–7)**

```json
  "FriendlyName": "Odoo Integration",
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_01_DATA_1.8",
  "SupportedVersions": [ "5.00" ],
  "Author": "Total Image Group",
```

**REPLACE WITH (5 lines)**

```json
  "FriendlyName": "Odoo Integration",
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_01_DATA_1.9",
  "SupportedVersions": [ "5.00" ],
  "Author": "Total Image Group",
```
### Change 19 — `Plugins/Nop.Plugin.CW.Core/Services/BulkOrder/BulkOrderProductPageService.cs`

**19a. REPLACE `TryPrepareAsync, whole method`**

**FIND (lines 111–163)**

```csharp
    /// <summary>
    /// The conditions are ordered by cost, cheapest first, because this runs on every product page in the
    /// store and most of them will not qualify. The feature flag and the permission are cached; the
    /// override is one query; the build is the expensive one and comes last.
    /// </summary>
    /// <remarks>
    /// There is deliberately no product-type check here. It would be the second one: the build's very first
    /// act is <c>UnsupportedReasonFor</c>, whose opening line returns <c>Grouped</c> for anything that is
    /// not a simple product (BulkOrderGridBuilder :551). That gate is enforced there,
    /// where the list enforces it too, rather than in two places that can drift.
    /// </remarks>
    public virtual async Task<BulkOrderGridModel> TryPrepareAsync(int productId)
    {
        if (productId <= 0)
            return null;

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.BulkOrder))
            return null;

        //the same permission the /bulkordering route carries as an attribute (BulkOrderController :47).
        //The grid must not appear on a product page for a customer who could not reach the list.
        if (!await _permissionService.AuthorizeAsync(CWPermissionConfigManager.PUBLIC_ACCESS_BULKORDERING))
            return null;

        var store = await _storeContext.GetCurrentStoreAsync();
        var settings = await _settingService.LoadSettingAsync<MultiStoreSettings>(store.Id);

        if (!await IsEnabledForProductAsync(productId, store.Id, settings))
            return null;

        //No pins: the page has just loaded and nothing has been chosen. Every later selection goes through
        //the existing Grid endpoint, exactly as the list card does.
        var model = await _bulkOrderModelFactory.PrepareGridModelAsync(productId, pins: null);

        //null means the product is not visible in this store; a reason means the grid cannot express it.
        //Both leave the page alone, and the second is the interesting one: on the LIST this renders an
        //unsupported card, because the alternative is the product silently vanishing from a page that
        //counted it. Here there is something to fall back TO - nop's own controls, which work - so replacing
        //them with a card explaining why the customer cannot buy would be a downgrade we delivered.
        //The rule differs from the list because the situation does.
        if (model == null || model.UnsupportedReason != null)
            return null;

        //A grid that can only ever hold ONE quantity box is not a grid, and on a page that already has a
        //perfectly good quantity box it is a worse version of what nop ships. 53 of the 100 products in the
        //test catalogue are this shape. THE LIST IS UNAFFECTED: there the single cell is how a product with
        //no attributes takes part in a page of matrices, and removing it would drop the product from a page
        //that counted it. Here the product has a page of its own.
        if (RendersAtMostOneCell(model))
            return null;

        return model;
    }
```

**REPLACE WITH (58 lines)**

```csharp
    /// <summary>
    /// The conditions are ordered by cost, cheapest first, because this runs on every product page in the
    /// store and most of them will not qualify. The feature flag and the permission are cached; the
    /// override is one query; the product's options come from nop's cache; the build is the expensive one and
    /// comes last.
    /// </summary>
    /// <remarks>
    /// There is deliberately no product-type check here. It would be the second one: the build's very first
    /// act is <c>UnsupportedReasonFor</c>, whose opening line returns <c>Grouped</c> for anything that is
    /// not a simple product (BulkOrderGridBuilder :551). That gate is enforced there,
    /// where the list enforces it too, rather than in two places that can drift.
    /// </remarks>
    public virtual async Task<BulkOrderGridModel> TryPrepareAsync(int productId)
    {
        if (productId <= 0)
            return null;

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.BulkOrder))
            return null;

        //the same permission the /bulkordering route carries as an attribute (BulkOrderController :47).
        //The grid must not appear on a product page for a customer who could not reach the list.
        if (!await _permissionService.AuthorizeAsync(CWPermissionConfigManager.PUBLIC_ACCESS_BULKORDERING))
            return null;

        var store = await _storeContext.GetCurrentStoreAsync();
        var settings = await _settingService.LoadSettingAsync<MultiStoreSettings>(store.Id);

        if (!await IsEnabledForProductAsync(productId, store.Id, settings))
            return null;

        //A product that takes text (a print name, a message) is ordered with nop's own form, which has the field
        if (await HasTextOptionAsync(productId))
            return null;

        //No pins: the page has just loaded and nothing has been chosen. Every later selection goes through
        //the existing Grid endpoint, exactly as the list card does.
        var model = await _bulkOrderModelFactory.PrepareGridModelAsync(productId, pins: null);

        //null means the product is not visible in this store; a reason means the grid cannot express it.
        //Both leave the page alone, and the second is the interesting one: on the LIST this renders an
        //unsupported card, because the alternative is the product silently vanishing from a page that
        //counted it. Here there is something to fall back TO - nop's own controls, which work - so replacing
        //them with a card explaining why the customer cannot buy would be a downgrade we delivered.
        //The rule differs from the list because the situation does.
        if (model == null || model.UnsupportedReason != null)
            return null;

        //A grid that can only ever hold ONE quantity box is not a grid, and on a page that already has a
        //perfectly good quantity box it is a worse version of what nop ships. 53 of the 100 products in the
        //test catalogue are this shape. THE LIST IS UNAFFECTED: there the single cell is how a product with
        //no attributes takes part in a page of matrices, and removing it would drop the product from a page
        //that counted it. Here the product has a page of its own.
        if (RendersAtMostOneCell(model))
            return null;

        return model;
    }
```

**19b. REPLACE**

**FIND (lines 105–108)**

```csharp
    }

    #endregion

```

**REPLACE WITH (24 lines)**

```csharp
    }

    /// <summary>
    /// Whether the product has an option that takes text rather than a value (nop's non-combinable options: a text
    /// box, a multi-line text box, a date, a file), required or not.
    /// </summary>
    /// <remarks>
    /// The grid has no field for text, and the product page is where the customer types it: the list sends a product
    /// that needs text here. The build refuses a product only when every cell needs its text on load; a text option
    /// that is optional, or required only once a choice is made (a print name shown by an "add a name" checkbox),
    /// would leave a grid whose cells send the customer to the product page, that is, to this page. On the list such
    /// a product orders without its text, which is right there; here nop's own form can take it. The mappings are
    /// read from nop's cache.
    /// </remarks>
    /// <param name="productId">Product identifier</param>
    /// <returns>A task that represents the asynchronous operation; the task result is true when it has one</returns>
    protected virtual async Task<bool> HasTextOptionAsync(int productId)
    {
        return (await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(productId))
            .Any(mapping => mapping.IsNonCombinable());
    }

    #endregion

```

**19c** turns on one character: the existing comment has the Chinese character "直" (U+76F4) between "going" and " direct" ("going直 direct"); the replacement removes that character only, leaving "going direct". It was in the file before this change.

**19c. REPLACE**

**FIND (lines 54–58)**

```csharp
    /// store-scoped read. Store-specific first, then store 0, then the setting.
    /// Read straight from <c>GetAttributesForEntityAsync</c> rather than through two
    /// <c>GetAttributeAsync</c> calls — that is what those calls do internally, and going直 direct means the
    /// gate never needs a Product instance. It is one query either way: the list is held in the SHORT-TERM
    /// (per-request) cache keyed by entity id and key group.
```

**REPLACE WITH (5 lines)**

```csharp
    /// store-scoped read. Store-specific first, then store 0, then the setting.
    /// Read straight from <c>GetAttributesForEntityAsync</c> rather than through two
    /// <c>GetAttributeAsync</c> calls — that is what those calls do internally, and going direct means the
    /// gate never needs a Product instance. It is one query either way: the list is held in the SHORT-TERM
    /// (per-request) cache keyed by entity id and key group.
```

**19d. REPLACE `the Fields region and the constructor`**

**FIND (lines 16–42)**

```csharp
    #region Fields

    protected readonly IBulkOrderModelFactory _bulkOrderModelFactory;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IPermissionService _permissionService;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;

    #endregion

    #region Ctor

    public BulkOrderProductPageService(IBulkOrderModelFactory bulkOrderModelFactory,
        ICWFeatureService cwFeatureService,
        IGenericAttributeService genericAttributeService,
        IPermissionService permissionService,
        ISettingService settingService,
        IStoreContext storeContext)
    {
        _bulkOrderModelFactory = bulkOrderModelFactory;
        _cwFeatureService = cwFeatureService;
        _genericAttributeService = genericAttributeService;
        _permissionService = permissionService;
        _settingService = settingService;
        _storeContext = storeContext;
    }
```

**REPLACE WITH (30 lines)**

```csharp
    #region Fields

    protected readonly IBulkOrderModelFactory _bulkOrderModelFactory;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IPermissionService _permissionService;
    protected readonly IProductAttributeService _productAttributeService;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;

    #endregion

    #region Ctor

    public BulkOrderProductPageService(IBulkOrderModelFactory bulkOrderModelFactory,
        ICWFeatureService cwFeatureService,
        IGenericAttributeService genericAttributeService,
        IPermissionService permissionService,
        IProductAttributeService productAttributeService,
        ISettingService settingService,
        IStoreContext storeContext)
    {
        _bulkOrderModelFactory = bulkOrderModelFactory;
        _cwFeatureService = cwFeatureService;
        _genericAttributeService = genericAttributeService;
        _permissionService = permissionService;
        _productAttributeService = productAttributeService;
        _settingService = settingService;
        _storeContext = storeContext;
    }
```

**19e. REPLACE**

**FIND (lines 6–9)**

```csharp
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Common;
using Nop.Services.Configuration;
```

**REPLACE WITH (5 lines)**

```csharp
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
```

### Change 20 — `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**20a. REPLACE**

**FIND (lines 1590–1594)**

```csharp
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.On"] = "Always show it",
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.Off"] = "Never show it",
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.Hint"] = "Replaces the attribute controls and Add to cart on this product's page with the bulk grid. Products the grid cannot express - grouped, gift card, rental, or with an attribute the customer must type - keep the standard controls whatever this says.",

            ["Plugins.CW.Core.Admin.Orders.Products.ShippingCost"] = "Shipping Cost",
```

**REPLACE WITH (5 lines)**

```csharp
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.On"] = "Always show it",
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.Off"] = "Never show it",
            ["Plugins.CW.Core.Admin.BulkOrder.ShowOnProductPage.Hint"] = "Replaces the attribute controls and Add to cart on this product's page with the bulk grid. Products the grid cannot express - grouped, gift card, rental, or with an attribute the customer types (a name, a date, a file) - keep the standard controls whatever this says.",

            ["Plugins.CW.Core.Admin.Orders.Products.ShippingCost"] = "Shipping Cost",
```

### Change 21 — `Plugins/Nop.Plugin.CW.Core/plugin.json`

**21a. REPLACE**

**FIND (lines 3–7)**

```json
  "FriendlyName": "CW Core Plugin",
  "SystemName": "CW.Core",
  "Version": "2026_12_01_DATA_0.6",
  "SupportedVersions": [ "5.00" ],
  "Author": "CW Team",
```

**REPLACE WITH (5 lines)**

```json
  "FriendlyName": "CW Core Plugin",
  "SystemName": "CW.Core",
  "Version": "2026_12_01_DATA_0.7",
  "SupportedVersions": [ "5.00" ],
  "Author": "CW Team",
```

---

## 5. Unit tests (Claude's, applied directly)

`dotnet test Tests/CW.Tests -p:SolutionDir=<repo root>`: **1,649 passed, 0 failed** on a copy of the repository with
the changes above (2026-12-01).

| File | What it pins |
|---|---|
| `Core/Services/Catalog/ProductAttributeParserOverrideTests.cs` (new, 7) | On nop's own attribute XML: a line with "Add Name" ticked finds its size/colour combination (nop's own parser finds none, asserted beside it); a line without the checkbox finds its combination as before; a variant that does not exist is still not found; a dropdown no combination has yet is **not** left out (nop's admin relies on it); `ignoreNonCombinableAttributes: false` is nop's answer; no combinations, no match; `FindOptionsOutsideCombinations` |
| `Core/Helpers/ExchangesHelperCarriedChoiceTests.cs` (new, 6) | `FindCarriedChoices`: a carried name ticks its checkbox; no name, nothing; text carried for another option does not tick it; two text options on one choice; `GetChoiceMappingIds`; null arguments |
| `Core/Services/Exchanges/CarriedTextOptionsTests.cs` (+4, one test extended) | `GetTextOptionChoicesAsync`: a text box shown by a checkbox of the product gets that checkbox and value; a text box shown by a **size** gives no choice; a condition on another product's option, or naming no value, gives none; a dropdown or an unconditional text box is not read; null argument |
| `Core/BusinessLogic/ReturnSubmissionCheckTests.cs` (+2) | An optional print name with no carried name goes on without it; it does not excuse a missing size |
| `Core/BusinessLogic/ExchangeItemEditTests.cs` (+2) | The edit ticks the checkbox with a carried name; without one it clears it and ignores a posted value |
| `Core/Factories/ExchangesModelFactoryTests.cs` (+2 cases, one test given the new mock) | The wizard's replacement ticks the checkbox only with a carried name, never from the post, and never lists it among the picker's choices |
| `Integration.Odoo/PrintNameChoiceTests.cs` (new, 9) | `GetPrintNameShape` for required, optional with and without the checkbox attribute, none and an unknown value; `FindPrintNameValue` picks the print-name attribute's active value, the lowest id of several, skips a deactivated one, and finds none when the template has none |
| `Core/Services/BulkOrder/BulkOrderProductPageTextOptionTests.cs` (new, 6; Change 19) | A size-by-colour product gets the product-page grid; a print name shown by an "add a name" checkbox keeps nop's form and the grid is not built; an optional text box, multi-line text, date or file keeps nop's form |

Not unit-tested, and covered by the dev-site run (section 7): `GetUnitPriceAsync` (it calls nop's full price pipeline)
and the sync's database writes (`SyncPrintNameAttributeAsync`, `SyncPrintNameChoiceAsync`).

## 6. Checks before the dev-site run

1. **Build** the solution, Razor views included (`Configure.cshtml` compiles at run time, CLAUDE.md §10.5 #5). Done on
   the copy: CW.Core and `Integration.Odoo` build with 0 errors and no new warnings.
2. **Registration.** `IProductAttributeParser` → `ProductAttributeParserOverride` is registered by CW.Core after nop's
   registrar (`NopStartup.Order`), like its other overrides. Its constructor takes exactly nop's six services; nothing
   it takes depends on `IProductAttributeParser`, so there is no cycle. `ShoppingCartOverrideService` already receives
   `IProductAttributeParser` through nop's constructor and now gets the override. `ProductSyncService` gains
   `IProductAttributeParser` (resolved by DI to CW.Core's override, whose `AddProductAttribute` and
   `ParseProductAttributeMappingsAsync` are nop's; no registration change).
3. **No other override of the parser** exists in `Plugins/` (checked), so CW.Core's registration is the one that wins.
4. **Unit tests**: 1,649 (section 5).
5. **Independent review** of this spec and the code (section 8).

## 7. Dev-site test plan

On the dev site against the staging instance, read-only on the Odoo side. Side effects: the Configure page is saved
with the new setting; the product sync changes Summit Jacket's mappings in nop; test orders are placed; an exchange is
registered and approved. Nothing is sent to Odoo.

| # | Step | Expected |
|---|---|---|
| T1 | Update the plugin (version `2026_12_01_DATA_1.9`); open *Odoo › Settings* | The new *"Add a name" attribute* list shows, "None (an optional print name is free)" first. Saving the print name attribute in both lists is refused with "Choose an attribute other than the print name attribute." |
| T2 | Create a nop product attribute "Add a name"; choose it; save; run the product sync | Log: "Added the "add a name" checkbox to product 'Summit Jacket'", then "The print name of product … is now shown by the "add a name" checkbox". Admin product page of the jacket: a checkbox mapping with one value "Add Name", price adjustment 7.50, before the print name mapping, which is required with a condition on "Add Name". The polo is unchanged (required text box, no checkbox); the other six products have neither |
| T3 | Run the sync again | Nothing changed for the jacket ("unchanged … Skipped"); one read of its template values in the log is fine |
| T4 | Storefront, the jacket's page (store 5, a packname selected) | "Add Name [+$7.50]" shows; the name box is hidden. Ticking it shows the box, pre-filled with the packname's print name, and the price shown moves from $91.52 to $99.02 (or tax-inclusive equivalents per the store's display) |
| T5 | Add to cart: ticked with a name; then another line unticked | Ticked line: unit price + $7.50, "Add Name" and "Print Name: …" in the line's description, SKU is the variant's. Unticked: the variant's price, no name. Ticked with the name cleared: refused ("Print Name is required") |
| T6 | Check out with the packname checkout; open the placed order (customer and admin) | The ticked line's unit price includes $7.50; subsidy and totals settle on that price |
| T7 | `SELECT AttributesXml FROM OrderItem` for the ticked line; then on the admin page, find its combination | The XML has the size, the colour, "Add Name" and the text. (The variant is found: the admin order line shows the combination's SKU) |
| T8 | Bulk ordering, the jacket's card | "Add Name" as a pin above the grid; unticked the grid orders as before; ticked, the card says the product needs a print name |
| T9 | Exchange the ticked jacket line: Same style, size L | The picker shows Size and Color, **no** "Add Name"; the summary reads Size L, Navy, Add Name, Print: …; price difference $0.00 |
| T10 | Different style: return a polo line with a name, pick the jacket | The jacket replacement carries the name and "Add Name"; the price difference includes $7.50 |
| T11 | Exchange an unticked jacket line for another jacket | No name, no "Add Name", and the exchange is accepted (decision 8) |
| T12 | My Returns › *Edit exchange item* on the T9 exchange, change the size | The name and "Add Name" stay |
| T13 | Approve the T9 exchange in admin | The replacement's cart line carries the size, "Add Name" and the name, at the variant price + $7.50 |
| T14 | Set *"Add a name" attribute* to None; run the sync | The jacket's checkbox is removed; its print name is an optional text box again, with no condition |
| T14b | Create a second attribute "Add a name 2"; choose "Add a name"; sync; then choose "Add a name 2"; sync | After the second run the jacket has **one** checkbox, of "Add a name 2", and the text box's condition names it; the log says the checkbox of another attribute was removed |
| T14c | Admin, the jacket: *Product attributes › Attribute combinations › Generate all combinations* | No new combination for "Add Name" (a checkbox is not a variant dimension); existing combinations unchanged |
| T15 | Exchanges off for store 5 | The wizard is closed as before; the catalogue rules still apply to the product page and cart (no feature switch) |
| T16 | Change 19: *Bulk ordering on the product page* on for store 1; open the jacket (optional name, "Add Name" set), the polo (required name) and a product with sizes and colours only | The jacket and the polo show nop's form (size, colour, "Add Name", the name box); the sizes-and-colours product shows the grid as before; the bulk-ordering list is unchanged |

**Run of 1 December 2026** (tracker artifact *Print Name Charge Run*). T1–T15 passed. T4's pre-fill was run
afterwards, with the CW store setting for the print name attribute set to Print for the test, and passed:
- the page arrives with the packname's print name in the hidden box;
- ticking "Add Name" shows the box with that name;
- a line added unticked carries no name.

The run found that the product-page grid kept the jacket from taking a name, which Changes 19–21 fix. T16 passed after
them, on store 1:
- the jacket shows nop's form: size, colour, "Add Name [+$7.50]", and a name box shown only when it is ticked;
- ticking it moves the price from $91.52 to $99.02, and a ticked line with a name is $99.02 in the cart;
- the polo shows nop's form with its required name box;
- a product with sizes and colours only (adidas Consortium Campus 80s) still shows the grid;
- the bulk-ordering list is as before.

## 8. Independent review

Reviewed 2026-12-01 by a sub-agent that did not write it, against the repository and a copy with the spec applied. Its
findings and what became of each (the spec above is the corrected one):

| # | Finding | Outcome |
|---|---|---|
| 1 | **High.** The sync found the checkbox only through the current setting, so setting *"Add a name" attribute* to None, or to another attribute, left the old checkbox on every product, still charging; T14 would have failed | **Fixed** (decision 3): the old checkbox is found through the text box's condition and removed. T14b added |
| 2 | **Medium.** Any option a text option depends on was treated as a "choice", so a text option shown by a size would have hidden the size from the picker and skipped its required check | **Fixed** (decision 7): only a checkbox is a choice. Test added |
| 3 | **Medium.** Leaving out every option no combination has would change nop's admin: *Generate all combinations* and *Add combination* would treat a new variant dimension as a duplicate | **Fixed** (decision 5): only checkboxes are left out. Test and T14c added |
| 4 | **Medium.** The bulk-order grid prices a cell with nop's old rule, so a priced checkbox of a store's own would show a lower price in the grid than in the cart | **Known gap**, not reachable with "Add Name" (section 1, section 2) |
| 5 | **Low.** Odoo keeps deactivated template values; "lowest id" could price from an old one | **Fixed** (decision 3): `ptav_active` is read and only an active value counts. Test added |
| 6 | **Low.** A `price_extra` with more than four decimals would read as a change on every run | **Fixed**: rounded to four decimals before comparing |
| 7 | **Low.** Performance: the parser override and the unit price read every combination again on every call | **Fixed**: both return to nop at once for a line that ticks no checkbox |
| 8 | **Low.** Prose: decision 5 named the bulk-order pricing service as a reader of the combination; section 6 said the sync gets nop's parser | **Fixed** |
| 9 | Existing data (a jacket ordered with a typed name; a replacement registered earlier) | Noted (section 1) |
| 10 | Subsidy pays the name charge; the order send must not add the extra twice | Section 2, E1 and E2 |

**Changes 19–21** were reviewed separately, the same day, by another sub-agent: no defect. Its three low points were
taken: the comment of `HasTextOptionAsync` reworded (the build refuses only when *every* cell needs text on load); the
product card's hint now says any attribute the customer types keeps the standard controls (Changes 20, 21); and a
stray character removed from an existing comment (19c). It confirmed that `TryPrepareAsync` is the only path that
decides the product-page grid, so a null leaves both nop's controls and the page's assets as they are.

Checked and found fine by the review: all FIND blocks against the repository; locale resources and the `DATA` version;
no registration cycle and no other parser override; nop's conditional attributes (the page hides the box, unmet
attributes are dropped, the required check skips them, the condition XML matches what nop's admin writes); no double
count in the unit price, and every line price goes through it (cart, checkout, both placement paths, subsidy
allocation, re-order, wishlist, the exchange price); the sync's idempotence and transitions; the exchanges paths agree
and no other path builds a replacement's XML.

## 9. Documents to update when this lands

- `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`: §4.1 (the print name step: the
  checkbox, the setting, Odoo's value read on every run), §5 settings, §6 tests, §7 P7 closed.
- `CWPlans/Odoo_Integration_Guide.md` §6.3 (print name), "Done so far".
- `CWPlans/Exchanges_Returns_CreditNotes_Reference.md` §7.2 (the choice carried with the text), §10.7.
- `CLAUDE.md` §13.4 (`IProductAttributeParser` → `ProductAttributeParserOverride`; `ShoppingCartOverrideService`'s
  unit price).
- `CWPlans/Exchanges_Returns_CreditNotes_DevNotes.md` changelog.
