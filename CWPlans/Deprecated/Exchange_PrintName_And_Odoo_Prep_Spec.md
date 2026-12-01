# Exchange print name and Odoo send preparation — implementation spec

Written 2026-11-30. Three parts, applied in one batch (one build, one test run):

1. **CW.Core — an exchange replacement carries the returned line's text options.** A same-style or different-style
   replacement whose product has a required option that takes no values (a text box such as the print name the Odoo
   sync adds) is refused today: the exchange picker collects value ids only. The replacement now takes the text the
   **returned** order line had for an option of the **same product attribute** — the name already printed for that
   person. The picker, the server check, the replacement built for the summary / confirmation / placed order and the
   customer's "change exchange item" edit all use one rule.
2. **Odoo — the branch sync records which branch address it maintains.** A generic attribute on the CW.Core branch,
   `Odoo.BranchAddressId`, names the nop address the sync keeps in step with the branch's Odoo contact (kind A for the
   coming order send). Nothing reads it yet: the order send spec will.
3. **Dead-code cleanup** in both plugins (the D6 list of `CWPlans/Deprecated/Odoo_Delivery_Details_Spec.md`), each
   item checked again against `Plugins/`, `CWLibraries/` and `Tests/` before it was listed here.

No locale resource, setting, table or migration changes, so **neither `plugin.json` changes** (CLAUDE.md §6.8: a
version bump is needed only for what `UpdateAsync` or an update migration must apply). A generic attribute is a row in
nop's `GenericAttribute` table, which exists already.

---

## 1. Decisions taken

| # | Decision | Why |
|---|---|---|
| 1 | **The replacement takes the returned line's text for an option of the same product attribute** (matched on `ProductAttributeId`, so a different-style product with the same "Print" attribute gets it too). A required text option is satisfied when the returned line carries non-empty text for that attribute, and refused only when it does not. No new field in the picker | Decided (D2 b). The name printed for that person is the name the replacement should carry; an Exact exchange already reuses the returned line's options |
| 2 | **"Takes no values" is nop's own test**, `ProductAttributeMapping.IsNonCombinable()` (= `!ShouldHaveValues()`): text box, multiline text box, date picker and file upload. Both sides must be such an option: a returned dropdown's value id is never carried as text | Decided: nop's definition, not a hand-listed set of control types. A date or an uploaded file is carried the same way an Exact exchange carries it |
| 3 | **One rule, two layers.** The pure part, `ExchangesHelper.FindCarriedTextOptions`, decides; `IExchangeService.GetCarriedTextOptionsAsync` reads the returned product's mappings and the line's values and calls it. The four users (server check, replacement builder, picker, edit) call the service | One place to change, testable without nop's engine. `IExchangeService` is the exchange domain's service (CLAUDE.md §5) and all four users already hold it, so no consumer's constructor changes; `ExchangeService` itself takes `IProductAttributeService` and `IProductAttributeParser` (nop resolves by constructor; the registration in `NopStartup` is unchanged) |
| 4 | **The picker no longer reports a carried option as one it cannot collect.** `ProductsHelper.FindUncollectableRequiredAttributes` takes the carried mapping ids | Without it the picker disables *Choose* for Summit Staff Polo before the server is ever asked: its required print name is "uncollectable" today |
| 5 | **The customer's "change exchange item" edit keeps the carried text.** `ModifyExchangedItemDetailsAsync` rebuilt the options from value ids only, so an edit would have dropped the print name from a registered exchange | Same rule as the builder; an exchange registered before this change also gets the text on its next edit |
| 6 | **Odoo-owned marker on the branch**, `OdooConstants.BranchAddressIdAttribute` = `Odoo.BranchAddressId` (generic attribute, key group `Branch`). The sync updates the address the marker names while it is still one of the branch's addresses. With no marker yet (the first sync after this change) it takes today's rule, the oldest address or a new one; with the marked address removed it inserts a new one, so an address added in nop is never taken over. It records the result, written only when the value changes | Decided (P6): the order send must tell the branch's own Odoo address (kind A) from an extra branch address (kind B). No CW.Core change. The removed-address rule decided 2026-11-30 (review F2): the oldest remaining address is most likely one an admin added, which the send may treat as kind B; Odoo is the source of the kind A address, so a new one costs nothing |
| 7 | **`FetchProductsAsync` loses its `odooProductId` parameter** with the test variable that fed it. Its only caller was `SyncOdooProductsAsync`, which always passed 0, so the parameter, its branch of the Odoo domain and the two `productId` tests in the paging loop are dead together | The brief kept the parameter only if another caller used it; none does (code and `Tests/` checked) |
| 8 | **`ResolvePackNameAddressIdAsync` (packname checkout factory) loses `customer` and `storeId`** | They were passed only to `IsAddressValidForCheckoutAsync`; removing that method's unused parameters leaves them unused too (CLAUDE.md §0.8: dead code goes with the change that kills it) |

**Feature switch check (CLAUDE.md §0.4, `Feature_Toggles_Reference.md` §1).** Part 1 runs only where an exchange
replacement is built or checked: the wizard and picker actions (`[CheckCWFeature(CWFeature.Exchanges)]`), the
customer's edit (same attribute) and the approval of an exchange already registered. It reads no feature data and adds
no entry point; with **Exchanges off** nothing reaches it and nothing changes. Part 2 is the Odoo branch sync and reads
no CW feature. Part 3 changes no behaviour.

## 2. Decisions for Eduardo

| # | Question | Recommendation |
|---|---|---|
| E1 | **The carried print name is not shown on the gather step.** After the customer picks a size, the gather step shows the options from the picker's dropdowns (drawn by `exchanges-gather.js` from their `data-attribute-name`), so "Print: Jane Smith" appears first on the summary page, before *Confirm*, and on every page after it. Showing it earlier needs a read-only line in `_ReplacementProductAttrs.cshtml` (labelled with the attribute's own name, as the dropdowns are: no new resource) and a change to `exchanges-gather.js` so the gather step reads it | **Answered 2026-11-30: leave it.** The customer sees it on the summary before confirming, and nothing they choose changes it. Revisit if the test shows customers asking where the name went |

## 3. Files touched

| Part | File | Changes |
|---|---|---|
| 1 | `Plugins/Nop.Plugin.CW.Core/Helpers/ExchangesHelper.cs` | 1 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/IExchangeService.cs` | 2 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs` | 3 |
| 1 | `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ReturnSubmissionLogic.cs` | 4 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Helpers/ProductsHelper.cs` | 5 |
| 1 | `Plugins/Nop.Plugin.CW.Core/Factories/ExchangesModelFactory.cs` | 6 |
| 1 | `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ExchangesLogic.cs` | 7 |
| 2 | `Plugins/Nop.Plugin.Integration.Odoo/OdooConstants.cs` | 8 |
| 2 | `Plugins/Nop.Plugin.Integration.Odoo/Services/BranchSyncService.cs` | 9 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs` | 10 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs` | 11 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs` | 12 |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooPartnerResponse.cs` | 13 |
| 3 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs` | 14 |
| 3 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs` | 15 |
| 3 | `Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs` | 16 |
| 3 | `Plugins/Nop.Plugin.CW.Core/Factories/PackNameCheckoutModelFactory.cs` | 17 |
| 3 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderTotalCalculationOverrideService.cs` | 18 |

Not touched: `NopStartup` of either plugin (no new service; nop resolves the two constructors that gain a parameter),
`plugin.json` of either plugin, views, scripts, resources. The unit tests are Claude's (§8).

## 4. Labels used on every block

- **Find block** (its label gives the line range) — the exact whole lines to select, quoted from the file, with the line numbers they sit at when
  that change is reached. Every file is touched by one change only, and its blocks are listed **bottom to top**, so
  each block's numbers are the file's numbers as it stands now: apply the blocks in the order given and no block moves
  the lines of the next.
- **Replace block** (its label gives the line count) — what the selected lines become; the count is the lines after the edit, so an add that
  should have been a replace shows at once.
- A file whose whole member changes is given the whole member, doc comment included. No block starts or ends inside
  a line.

Every CW.Core file here and `OdooPartnerResponse.cs` start with a byte-order mark; the other Odoo files do not. The blocks
carry none (lesson #82). Two blocks select a first line: 1b (`ExchangesHelper.cs`, which has the mark: it is not part of the selected text and stays) and 12f (`ProductSyncService.cs`, no mark).

---

## 5. Changes

### Part 1 — CW.Core: the replacement carries the returned line's text options

### Change 1 — `Plugins/Nop.Plugin.CW.Core/Helpers/ExchangesHelper.cs`

Depends on: nothing. The pure rule: which of the replacement's no-value options get which text from the returned line.
Two blocks, bottom to top.

**1a** — the new method, after `IsReturnActionAllowed`, at the end of the class.

**FIND (lines 193–195)**

```csharp
        return offeredActionIds.Contains(actionId) || (reasonId == savedReasonId && actionId == savedActionId);
    }
}
```

**REPLACE WITH (42 lines)**

```csharp
        return offeredActionIds.Contains(actionId) || (reasonId == savedReasonId && actionId == savedActionId);
    }

    /// <summary>
    /// The text a returned order line carries over to its replacement: for each of the replacement's options that take no
    /// values (nop's non-combinable options: a text box, a date, a file), the text the returned line has for an option of
    /// the same product attribute, such as the name printed for the person
    /// </summary>
    /// <remarks>
    /// Both options must take no values: a returned dropdown's value id is never carried as text. Blank text is not
    /// carried, so a required option without it stays missing.
    /// </remarks>
    /// <param name="returnedMappings">The returned product's attribute mappings</param>
    /// <param name="returnedValues">The values the returned line has for one of those mappings, by mapping id</param>
    /// <param name="replacementMappings">The replacement product's attribute mappings</param>
    /// <returns>Replacement mapping id -> the text it carries; an option the returned line has no text for is left out</returns>
    public static IDictionary<int, string> FindCarriedTextOptions(IEnumerable<ProductAttributeMapping> returnedMappings,
        Func<int, IList<string>> returnedValues,
        IEnumerable<ProductAttributeMapping> replacementMappings)
    {
        ArgumentNullException.ThrowIfNull(returnedMappings);
        ArgumentNullException.ThrowIfNull(returnedValues);
        ArgumentNullException.ThrowIfNull(replacementMappings);

        var textByAttributeId = new Dictionary<int, string>();

        foreach (var mapping in returnedMappings.Where(mapping => mapping.IsNonCombinable()))
        {
            var enteredText = returnedValues(mapping.Id)?.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(enteredText))
                textByAttributeId.TryAdd(mapping.ProductAttributeId, enteredText);
        }

        var carried = new Dictionary<int, string>();

        foreach (var mapping in replacementMappings.Where(mapping => mapping.IsNonCombinable()))
            if (textByAttributeId.TryGetValue(mapping.ProductAttributeId, out var carriedText))
                carried[mapping.Id] = carriedText;

        return carried;
    }
}
```

**1b** — the two `using` lines it needs (`ProductAttributeMapping`; nop's `IsNonCombinable` extension). Line 1 starts
with the file's byte-order mark; select the text of lines 1–5 as usual, the mark is not part of it.

**FIND (lines 1–5)**

```csharp
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges.FeeRule;
using Nop.Web.Models.Catalog;
```

**REPLACE WITH (7 lines)**

```csharp
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges.FeeRule;
using Nop.Services.Catalog;
using Nop.Web.Models.Catalog;
```

### Change 2 — `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/IExchangeService.cs`

Depends on: nothing (implemented by change 3). The service method the four users call. One block.

**FIND (lines 124–126)**

```csharp
        Task<ReturnReplacementItem> GetReplacementItemAsync(int returnRequestItemId);

        Task UpdateReplacementItemAsync(ReturnReplacementItem replacementItem);
```

**REPLACE WITH (14 lines)**

```csharp
        Task<ReturnReplacementItem> GetReplacementItemAsync(int returnRequestItemId);

        Task UpdateReplacementItemAsync(ReturnReplacementItem replacementItem);

        /// <summary>
        /// Gets the text a returned order line carries over to its replacement: for each of the replacement's options
        /// that take no values (a text box, a date, a file), what the returned line has for an option of the same product
        /// attribute, such as the name printed for the person
        /// </summary>
        /// <param name="returnedOrderItem">The returned order line</param>
        /// <param name="replacementMappings">The replacement product's attribute mappings</param>
        /// <returns>A task that represents the asynchronous operation; the task result maps a replacement mapping id to the
        /// text it carries, and leaves out the options the returned line has no text for</returns>
        Task<IDictionary<int, string>> GetCarriedTextOptionsAsync(OrderItem returnedOrderItem, IList<ProductAttributeMapping> replacementMappings);
```

### Change 3 — `Plugins/Nop.Plugin.CW.Core/Services/Exchanges/ExchangeService.cs`

Depends on: changes 1 and 2. The implementation, and the two nop services it reads with. The file already has
`using Nop.Services.Catalog;` and `using Nop.Plugin.CW.Core.Helpers;`. Three blocks, bottom to top.

**3a** — the method, after `UpdateReplacementItemAsync`.

**FIND (lines 492–497)**

```csharp
    public virtual async Task UpdateReplacementItemAsync(ReturnReplacementItem replacementItem)
    {
        ArgumentNullException.ThrowIfNull(replacementItem);

        await _returnReplacementItemRepository.UpdateAsync(replacementItem);
    }
```

**REPLACE WITH (30 lines)**

```csharp
    public virtual async Task UpdateReplacementItemAsync(ReturnReplacementItem replacementItem)
    {
        ArgumentNullException.ThrowIfNull(replacementItem);

        await _returnReplacementItemRepository.UpdateAsync(replacementItem);
    }

    /// <summary>
    /// Gets the text a returned order line carries over to its replacement: for each of the replacement's options that
    /// take no values (a text box, a date, a file), what the returned line has for an option of the same product
    /// attribute, such as the name printed for the person
    /// </summary>
    /// <param name="returnedOrderItem">The returned order line</param>
    /// <param name="replacementMappings">The replacement product's attribute mappings</param>
    /// <returns>A task that represents the asynchronous operation; the task result maps a replacement mapping id to the
    /// text it carries, and leaves out the options the returned line has no text for</returns>
    public virtual async Task<IDictionary<int, string>> GetCarriedTextOptionsAsync(OrderItem returnedOrderItem, IList<ProductAttributeMapping> replacementMappings)
    {
        ArgumentNullException.ThrowIfNull(returnedOrderItem);
        ArgumentNullException.ThrowIfNull(replacementMappings);

        if (string.IsNullOrEmpty(returnedOrderItem.AttributesXml))
            return new Dictionary<int, string>();

        var returnedMappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(returnedOrderItem.ProductId);

        return ExchangesHelper.FindCarriedTextOptions(returnedMappings,
            mappingId => _productAttributeParser.ParseValues(returnedOrderItem.AttributesXml, mappingId),
            replacementMappings);
    }
```

**3b** — the constructor, whole: two parameters and two assignments added at the end.

**FIND (lines 49–90)**

```csharp
    public ExchangeService(IRepository<ReturnReasonRule> returnReasonRuleRepository,
        IRepository<ReturnActionRule> returnActionRuleRepository,
        IRepository<ReturnStatusRule> returnStatusRuleRepository,
        IRepository<FeeRule> feeRuleRepository,
        IRepository<ReturnRequestItem> returnRequestItemRepository,
        IReturnRequestService returnRequestService,
        IRepository<ReasonActionRelationship> reasonActionRelationshipRepository,
        IRepository<ReturnRequest> returnRequestRepository,
        IProductService productService,
        IOrderService orderService,
        IRepository<ReturnRequestAction> returnRequestActionRepository,
        IRepository<ReturnRequestReason> returnRequestReasonRepository,
        IRepository<ReturnReplacementItem> returnReplacementItemRepository,
        IReturnCaseService returnCaseService,
        IRepository<OrderItem> orderItemRepository,
        IRepository<ShoppingCartItem> shoppingCartItemRepository,
        IShortTermCacheManager shortTermCacheManager,
        IRepository<Shipment> shipmentRepository,
        IRepository<ShipmentItem> shipmentItemRepository,
        ICWFeatureService cwFeatureService)
    {
        _returnReasonRuleRepository = returnReasonRuleRepository;
        _returnActionRuleRepository = returnActionRuleRepository;
        _returnStatusRuleRepository = returnStatusRuleRepository;
        _feeRuleRepository = feeRuleRepository;
        _returnRequestItemRepository = returnRequestItemRepository;
        _returnRequestService = returnRequestService;
        _reasonActionRelationshipRepository = reasonActionRelationshipRepository;
        _returnRequestRepository = returnRequestRepository;
        _productService = productService;
        _orderService = orderService;
        _returnRequestActionRepository = returnRequestActionRepository;
        _returnRequestReasonRepository = returnRequestReasonRepository;
        _returnReplacementItemRepository = returnReplacementItemRepository;
        _returnCaseService = returnCaseService;
        _orderItemRepository = orderItemRepository;
        _shoppingCartItemRepository = shoppingCartItemRepository;
        _shortTermCacheManager = shortTermCacheManager;
        _shipmentRepository = shipmentRepository;
        _shipmentItemRepository = shipmentItemRepository;
        _cwFeatureService = cwFeatureService;
    }
```

**REPLACE WITH (46 lines)**

```csharp
    public ExchangeService(IRepository<ReturnReasonRule> returnReasonRuleRepository,
        IRepository<ReturnActionRule> returnActionRuleRepository,
        IRepository<ReturnStatusRule> returnStatusRuleRepository,
        IRepository<FeeRule> feeRuleRepository,
        IRepository<ReturnRequestItem> returnRequestItemRepository,
        IReturnRequestService returnRequestService,
        IRepository<ReasonActionRelationship> reasonActionRelationshipRepository,
        IRepository<ReturnRequest> returnRequestRepository,
        IProductService productService,
        IOrderService orderService,
        IRepository<ReturnRequestAction> returnRequestActionRepository,
        IRepository<ReturnRequestReason> returnRequestReasonRepository,
        IRepository<ReturnReplacementItem> returnReplacementItemRepository,
        IReturnCaseService returnCaseService,
        IRepository<OrderItem> orderItemRepository,
        IRepository<ShoppingCartItem> shoppingCartItemRepository,
        IShortTermCacheManager shortTermCacheManager,
        IRepository<Shipment> shipmentRepository,
        IRepository<ShipmentItem> shipmentItemRepository,
        ICWFeatureService cwFeatureService,
        IProductAttributeService productAttributeService,
        IProductAttributeParser productAttributeParser)
    {
        _returnReasonRuleRepository = returnReasonRuleRepository;
        _returnActionRuleRepository = returnActionRuleRepository;
        _returnStatusRuleRepository = returnStatusRuleRepository;
        _feeRuleRepository = feeRuleRepository;
        _returnRequestItemRepository = returnRequestItemRepository;
        _returnRequestService = returnRequestService;
        _reasonActionRelationshipRepository = reasonActionRelationshipRepository;
        _returnRequestRepository = returnRequestRepository;
        _productService = productService;
        _orderService = orderService;
        _returnRequestActionRepository = returnRequestActionRepository;
        _returnRequestReasonRepository = returnRequestReasonRepository;
        _returnReplacementItemRepository = returnReplacementItemRepository;
        _returnCaseService = returnCaseService;
        _orderItemRepository = orderItemRepository;
        _shoppingCartItemRepository = shoppingCartItemRepository;
        _shortTermCacheManager = shortTermCacheManager;
        _shipmentRepository = shipmentRepository;
        _shipmentItemRepository = shipmentItemRepository;
        _cwFeatureService = cwFeatureService;
        _productAttributeService = productAttributeService;
        _productAttributeParser = productAttributeParser;
    }
```

**3c** — the two fields.

**FIND (lines 43–43)**

```csharp
    protected readonly ICWFeatureService _cwFeatureService;
```

**REPLACE WITH (3 lines)**

```csharp
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IProductAttributeService _productAttributeService;
    protected readonly IProductAttributeParser _productAttributeParser;
```

### Change 4 — `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ReturnSubmissionLogic.cs`

Depends on: changes 2 and 3. The server check: a required option the returned line carries text for is satisfied.
Two places in one method (its doc comment and the required-option loop), so the whole method with its doc comment.
One block.

**FIND (lines 137–187)**

```csharp
    /// <summary>
    /// Whether a replacement fits its exchange type and could be ordered: a same-style exchange swaps the returned
    /// product's options; a different-style one is another product, on sale to the customer and in the catalogue of the
    /// packname the item was ordered for (as the picker offered it). Either needs every required option, and none the
    /// picker cannot take (rental dates, gift card details).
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

        //every required option chosen, each one of the product's values
        foreach (var mapping in (await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id)).Where(mapping => mapping.IsRequired))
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

**REPLACE WITH (56 lines)**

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

### Change 5 — `Plugins/Nop.Plugin.CW.Core/Helpers/ProductsHelper.cs`

Depends on: nothing (called by change 6). The picker's mirror: an option the returned line carries text for needs no
field. A new parameter, its doc and one test in the loop, so the whole method with its doc comment. One block.
(The tests that call this method take the new argument — §8.)

**FIND (lines 116–158)**

```csharp
        /// <summary>
        /// The options this product requires that the replacement picker has no way to collect.
        /// </summary>
        /// <remarks>
        /// This MUST mirror what _ReplacementProductAttrs.cshtml renders: the colour attribute chosen by
        /// <see cref="FindColourAttribute"/>, plus every other attribute that has values to pick from.
        /// Both now call that same method, so the colour half cannot drift; what still has to be kept in
        /// step by hand is the "everything else with values" half.
        ///
        /// Anything not rendered has no field on screen, so when it is required the replacement would be
        /// refused by cart validation after approval and the exchange could never be completed.
        ///
        /// Attributes with a condition are left out on purpose: nop only enforces one when its
        /// controlling attribute is set, and the picker does not evaluate conditions, so treating them as
        /// blocking would refuse products that are in fact orderable.
        /// </remarks>
        public static IList<string> FindUncollectableRequiredAttributes(ProductDetailsModel productDetails)
        {
            var uncollectable = new List<string>();

            var attributes = productDetails?.ProductAttributes;

            if (attributes == null)
                return uncollectable;

            var renderedColour = FindColourAttribute(attributes);

            foreach (var attribute in attributes)
            {
                //rendered as the colour dropdown
                if (ReferenceEquals(attribute, renderedColour))
                    continue;

                //rendered as one of the other dropdowns
                if (attribute.Values.Any())
                    continue;

                if (attribute.IsRequired && !attribute.HasCondition)
                    uncollectable.Add(attribute.Name);
            }

            return uncollectable;
        }
```

**REPLACE WITH (54 lines)**

```csharp
        /// <summary>
        /// The options this product requires that the replacement picker has no way to collect.
        /// </summary>
        /// <remarks>
        /// This MUST mirror what _ReplacementProductAttrs.cshtml renders: the colour attribute chosen by
        /// <see cref="FindColourAttribute"/>, plus every other attribute that has values to pick from.
        /// Both now call that same method, so the colour half cannot drift; what still has to be kept in
        /// step by hand is the "everything else with values" half.
        ///
        /// Anything not rendered has no field on screen, so when it is required the replacement would be
        /// refused by cart validation after approval and the exchange could never be completed. The
        /// exception is an option whose text the returned line carries over (a print name): the
        /// replacement takes that text, so it needs no field.
        ///
        /// Attributes with a condition are left out on purpose: nop only enforces one when its
        /// controlling attribute is set, and the picker does not evaluate conditions, so treating them as
        /// blocking would refuse products that are in fact orderable.
        /// </remarks>
        /// <param name="productDetails">The product as the picker shows it</param>
        /// <param name="carriedMappingIds">The mapping ids of the options the returned line carries text for</param>
        /// <returns>The names of the required options the picker cannot collect</returns>
        public static IList<string> FindUncollectableRequiredAttributes(ProductDetailsModel productDetails, ICollection<int> carriedMappingIds)
        {
            ArgumentNullException.ThrowIfNull(carriedMappingIds);

            var uncollectable = new List<string>();

            var attributes = productDetails?.ProductAttributes;

            if (attributes == null)
                return uncollectable;

            var renderedColour = FindColourAttribute(attributes);

            foreach (var attribute in attributes)
            {
                //rendered as the colour dropdown
                if (ReferenceEquals(attribute, renderedColour))
                    continue;

                //rendered as one of the other dropdowns
                if (attribute.Values.Any())
                    continue;

                //the returned line's text goes with the replacement
                if (carriedMappingIds.Contains(attribute.Id))
                    continue;

                if (attribute.IsRequired && !attribute.HasCondition)
                    uncollectable.Add(attribute.Name);
            }

            return uncollectable;
        }
```

### Change 6 — `Plugins/Nop.Plugin.CW.Core/Factories/ExchangesModelFactory.cs`

Depends on: changes 2, 3 and 5. The replacement built for the gather step, the summary and the confirmation (whose
`AttributesXml` / `AttributesInfo` become the `ReturnReplacementItem` and the return case line, and so the cart line
or the placed order), and the picker's stage 2. Three blocks, bottom to top.

**6a** — `PrepareReplacementProductOptionsModelAsync`, whole: the carried options are left out of the
"cannot collect" list. `orderItemId` is the customer's own order item (the controller checks it before calling).

**FIND (lines 441–475)**

```csharp
    public virtual async Task<ReplacementProductOptionsModel> PrepareReplacementProductOptionsModelAsync(Product product, int orderItemId)
    {
        ArgumentNullException.ThrowIfNull(product);

        var productModel = await _productModelFactory.PrepareProductDetailsModelAsync(product);

        var model = new ReplacementProductOptionsModel
        {
            OrderItemId = orderItemId,
            Product = productModel,
            DefaultPictureUrl = productModel.PictureModels.FirstOrDefault()?.ImageUrl
        };

        // PictureId already arrived with the attribute data - resolving the URLs costs no extra query
        foreach (var attribute in productModel.ProductAttributes)
            foreach (var value in attribute.Values.Where(v => v.PictureId > 0))
                model.AttributeValuePictures[value.Id] =
                    await _pictureService.GetPictureUrlAsync(value.PictureId, CWCoreDefaults.ReplacementPreviewSize);

        // What this product needs that the picker has no field for. Non-empty stops the customer
        // choosing it and tells them why. Deciding it here, once, keeps the view, the disabled
        // Choose button and the refusal message from drifting apart.
        model.UncollectableRequiredOptions = ProductsHelper.FindUncollectableRequiredAttributes(productModel);

        // Neither of these has a field in the picker, and nop requires both at add-to-cart
        if (productModel.IsRental)
            model.UncollectableRequiredOptions.Add(
                await _localizationService.GetResourceAsync("Plugins.CW.Core.Exchanges.Wizard.Picker.RentalDates"));

        if (productModel.GiftCard.IsGiftCard)
            model.UncollectableRequiredOptions.Add(
                await _localizationService.GetResourceAsync("Plugins.CW.Core.Exchanges.Wizard.Picker.GiftCardDetails"));

        return model;
    }
```

**REPLACE WITH (42 lines)**

```csharp
    public virtual async Task<ReplacementProductOptionsModel> PrepareReplacementProductOptionsModelAsync(Product product, int orderItemId)
    {
        ArgumentNullException.ThrowIfNull(product);

        var productModel = await _productModelFactory.PrepareProductDetailsModelAsync(product);

        var model = new ReplacementProductOptionsModel
        {
            OrderItemId = orderItemId,
            Product = productModel,
            DefaultPictureUrl = productModel.PictureModels.FirstOrDefault()?.ImageUrl
        };

        // PictureId already arrived with the attribute data - resolving the URLs costs no extra query
        foreach (var attribute in productModel.ProductAttributes)
            foreach (var value in attribute.Values.Where(v => v.PictureId > 0))
                model.AttributeValuePictures[value.Id] =
                    await _pictureService.GetPictureUrlAsync(value.PictureId, CWCoreDefaults.ReplacementPreviewSize);

        // An option the returned line carries text for (a print name) is not asked for: the replacement takes that text
        var returnedOrderItem = await _orderService.GetOrderItemByIdAsync(orderItemId);
        var carriedTexts = returnedOrderItem == null
            ? new Dictionary<int, string>()
            : await _exchangeService.GetCarriedTextOptionsAsync(returnedOrderItem,
                await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id));

        // What this product needs that the picker has no field for. Non-empty stops the customer
        // choosing it and tells them why. Deciding it here, once, keeps the view, the disabled
        // Choose button and the refusal message from drifting apart.
        model.UncollectableRequiredOptions = ProductsHelper.FindUncollectableRequiredAttributes(productModel, carriedTexts.Keys);

        // Neither of these has a field in the picker, and nop requires both at add-to-cart
        if (productModel.IsRental)
            model.UncollectableRequiredOptions.Add(
                await _localizationService.GetResourceAsync("Plugins.CW.Core.Exchanges.Wizard.Picker.RentalDates"));

        if (productModel.GiftCard.IsGiftCard)
            model.UncollectableRequiredOptions.Add(
                await _localizationService.GetResourceAsync("Plugins.CW.Core.Exchanges.Wizard.Picker.GiftCardDetails"));

        return model;
    }
```

**6b** — the one caller of the builder passes the returned order item (already in hand in the loop).

**FIND (lines 331–333)**

```csharp
            // Restores the chosen replacement when redisplaying after a validation failure; a credit note has none
            if (submission.Mode != ExchangeReturnMode.CreditNote && line.ReplacementProductId.HasValue)
                itemModel.ReplacementProduct = await PrepareReplacementProductModelAsync(line);
```

**REPLACE WITH (3 lines)**

```csharp
            // Restores the chosen replacement when redisplaying after a validation failure; a credit note has none
            if (submission.Mode != ExchangeReturnMode.CreditNote && line.ReplacementProductId.HasValue)
                itemModel.ReplacementProduct = await PrepareReplacementProductModelAsync(orderItem, line);
```

**6c** — `PrepareReplacementProductModelAsync`, whole with its doc comment: a new first parameter and the carried
text written into the replacement's options, so `AttributesInfo` reads "Print: …" and `AttributesXml` carries it.

**FIND (lines 172–231)**

```csharp
    /// <summary>
    /// Builds the replacement product a customer chose, from their submitted line
    /// </summary>
    /// <param name="line">The submitted line; must carry a replacement product id</param>
    /// <returns>The replacement product model; null when the product is gone (the server checks then refuse the line)</returns>
    protected virtual async Task<ReturnRequestGatherInfoModel.ReplacementProductModel> PrepareReplacementProductModelAsync(ReturnWizardLine line)
    {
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

        foreach (var mapping in await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id))
        {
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

**REPLACE WITH (75 lines)**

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

The carried text goes into `AttributesXml` only, not into `model.Attributes`: that list becomes the hidden
`attr_id_…` fields of the summary page, which carry value ids. The text is worked out again from the returned line on
every post, so the browser never carries it.

### Change 7 — `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ExchangesLogic.cs`

Depends on: changes 2 and 3. The customer's "change exchange item" edit (`ExchangesController.EditExchangedItem`)
rebuilt the replacement's options from value ids only, so a print name was lost on the first edit. The mappings are
read once and the carried text is added back. The class already holds `_orderService`, `_productAttributeService` and
`_productAttributeParser`. Whole method with its doc comment. One block.

**FIND (lines 963–999)**

```csharp
    /// <summary>
    /// Changes the options of an exchange's replacement; an option not posted keeps the value it has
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

        //the replacement's current options, with the posted ones in their place
        var selections = new Dictionary<int, int>();
        foreach (var mapping in await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(replacementProduct.Id))
            if (int.TryParse(_productAttributeParser.ParseValues(replacementItem.AttributesXml, mapping.Id).FirstOrDefault(), out var currentValueId))
                selections[mapping.Id] = currentValueId;

        foreach (var selected in selectedAttributes)
            selections[selected.AttributeId] = selected.AttributeValueId;

        var attributesXml = await GenerateProductAttributesXmlAsync(replacementProduct,
            selections.Select(selection => new SelectedProductAttribute { AttributeId = selection.Key, AttributeValueId = selection.Value }));
        if (string.IsNullOrEmpty(attributesXml))
            return false;

        replacementItem.AttributesXml = attributesXml;
        replacementItem.AttributesInfo = await _productAttributeFormatter.FormatAttributesAsync(replacementProduct, attributesXml);

        await _exchangeService.UpdateReplacementItemAsync(replacementItem);

        return true;
    }
```

**REPLACE WITH (50 lines)**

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

A print name made only of digits parses as an integer in the "current options" loop; `GenerateProductAttributesXmlAsync`
then finds no such value for a text box and skips it, and the carry adds the text back. No special case needed.

### Part 2 — Odoo: the branch sync records the address it maintains

### Change 8 — `Plugins/Nop.Plugin.Integration.Odoo/OdooConstants.cs`

Depends on: nothing. The key. One block.

**FIND (lines 35–40)**

```csharp
    /// <summary>
    /// Generic attribute on a product whose Odoo template has exactly one variant: that variant's
    /// <c>product.product</c> id, which an order line needs. A product with variants keeps the id on each
    /// combination instead.
    /// </summary>
    public const string ProductVariantIdAttribute = "Odoo.ProductVariantId";
```

**REPLACE WITH (12 lines)**

```csharp
    /// <summary>
    /// Generic attribute on a product whose Odoo template has exactly one variant: that variant's
    /// <c>product.product</c> id, which an order line needs. A product with variants keeps the id on each
    /// combination instead.
    /// </summary>
    public const string ProductVariantIdAttribute = "Odoo.ProductVariantId";

    /// <summary>
    /// Generic attribute on a CW.Core branch: the id of the nop address the branch sync keeps in step with the branch's
    /// Odoo contact. The branch can have other addresses, added in nop; this one is the contact's own.
    /// </summary>
    public const string BranchAddressIdAttribute = "Odoo.BranchAddressId";
```

### Change 9 — `Plugins/Nop.Plugin.Integration.Odoo/Services/BranchSyncService.cs`

Depends on: change 8. `IGenericAttributeService` is in `Nop.Services.Common`, which the file already uses. The service
gains a constructor parameter; nop resolves it, and `NopStartup`'s `AddScoped<IBranchSyncService, BranchSyncService>()`
is unchanged. Four blocks, bottom to top.

**9a** — `SyncAddressAsync`, whole with its doc comment: the address is chosen by the new helper and recorded.

**FIND (lines 127–209)**

```csharp
    /// <summary>
    /// Creates or updates the nopCommerce <see cref="Address"/> for a branch and ensures the
    /// branch-address link exists. The first address already linked to the branch is reused
    /// (updated in place); otherwise a new address is inserted and linked.
    /// </summary>
    private async Task SyncAddressAsync(int eventId, Branch branch, OdooPartnerResponse partner,
        IList<Country> allCountries, IDictionary<int, IList<StateProvince>> statesByCountryId)
    {
        // Resolve country and state from Odoo Many2One fields.
        int? countryId = null;
        int? stateProvinceId = null;

        if (partner.CountryId is not null)
        {
            var matchedCountry = allCountries.FirstOrDefault(c =>
                string.Equals(c.Name, partner.CountryId.Name, StringComparison.OrdinalIgnoreCase));
            countryId = matchedCountry?.Id;

            if (countryId.HasValue && partner.StateId is not null)
            {
                // Odoo state names look like "New South Wales (AU)" – strip the country suffix.
                var odooStateName = partner.StateId.Name;
                var parenthesisIndex = odooStateName.LastIndexOf('(');
                if (parenthesisIndex > 0)
                    odooStateName = odooStateName[..parenthesisIndex].TrimEnd();

                if (!statesByCountryId.TryGetValue(countryId.Value, out var states))
                {
                    states = await _stateProvinceService.GetStateProvincesByCountryIdAsync(countryId.Value, showHidden: true);
                    statesByCountryId[countryId.Value] = states;
                }

                var state = states.FirstOrDefault(s =>
                    string.Equals(s.Name, odooStateName, StringComparison.OrdinalIgnoreCase));
                stateProvinceId = state?.Id;
            }
        }

        var existingAddresses = await _branchService.GetAddressesByBranchIdAsync(branch.Id);
        var address = existingAddresses.FirstOrDefault();

        if (address is null)
        {
            address = new Address
            {
                FirstName = string.Empty,
                LastName = string.Empty,
                Company = partner.Name,
                Address1 = partner.Street,
                Address2 = partner.Street2,
                City = partner.City,
                ZipPostalCode = partner.Zip,
                CountryId = countryId,
                StateProvinceId = stateProvinceId,
                PhoneNumber = partner.Phone,
                Email = partner.Email,
                CreatedOnUtc = DateTime.UtcNow
            };

            await _addressService.InsertAddressAsync(address);
            await _branchService.InsertBranchAddressAsync(branch, address);

            await LogInfoAsync($"Created address for branch '{branch.Name}' (ID {branch.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }
        else
        {
            address.Company = partner.Name;
            address.Address1 = partner.Street;
            address.Address2 = partner.Street2;
            address.City = partner.City;
            address.ZipPostalCode = partner.Zip;
            address.CountryId = countryId;
            address.StateProvinceId = stateProvinceId;
            address.PhoneNumber = partner.Phone;
            address.Email = partner.Email;

            await _addressService.UpdateAddressAsync(address);

            await LogInfoAsync($"Updated address for branch '{branch.Name}' (ID {branch.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }
    }
```

**REPLACE WITH (89 lines)**

```csharp
    /// <summary>
    /// Creates or updates the nopCommerce <see cref="Address"/> the sync keeps in step with the branch's Odoo contact, and
    /// records which one it is on the branch (<see cref="OdooConstants.BranchAddressIdAttribute"/>, written only when it
    /// changes). That is the address recorded before, while it is still one of the branch's addresses; with nothing
    /// recorded yet, the oldest address linked to the branch (updated in place); otherwise a new address inserted and
    /// linked.
    /// </summary>
    private async Task SyncAddressAsync(int eventId, Branch branch, OdooPartnerResponse partner,
        IList<Country> allCountries, IDictionary<int, IList<StateProvince>> statesByCountryId)
    {
        // Resolve country and state from Odoo Many2One fields.
        int? countryId = null;
        int? stateProvinceId = null;

        if (partner.CountryId is not null)
        {
            var matchedCountry = allCountries.FirstOrDefault(c =>
                string.Equals(c.Name, partner.CountryId.Name, StringComparison.OrdinalIgnoreCase));
            countryId = matchedCountry?.Id;

            if (countryId.HasValue && partner.StateId is not null)
            {
                // Odoo state names look like "New South Wales (AU)" – strip the country suffix.
                var odooStateName = partner.StateId.Name;
                var parenthesisIndex = odooStateName.LastIndexOf('(');
                if (parenthesisIndex > 0)
                    odooStateName = odooStateName[..parenthesisIndex].TrimEnd();

                if (!statesByCountryId.TryGetValue(countryId.Value, out var states))
                {
                    states = await _stateProvinceService.GetStateProvincesByCountryIdAsync(countryId.Value, showHidden: true);
                    statesByCountryId[countryId.Value] = states;
                }

                var state = states.FirstOrDefault(s =>
                    string.Equals(s.Name, odooStateName, StringComparison.OrdinalIgnoreCase));
                stateProvinceId = state?.Id;
            }
        }

        var existingAddresses = await _branchService.GetAddressesByBranchIdAsync(branch.Id);
        var recordedAddressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);
        var address = SelectMaintainedAddress(existingAddresses, recordedAddressId);

        if (address is null)
        {
            address = new Address
            {
                FirstName = string.Empty,
                LastName = string.Empty,
                Company = partner.Name,
                Address1 = partner.Street,
                Address2 = partner.Street2,
                City = partner.City,
                ZipPostalCode = partner.Zip,
                CountryId = countryId,
                StateProvinceId = stateProvinceId,
                PhoneNumber = partner.Phone,
                Email = partner.Email,
                CreatedOnUtc = DateTime.UtcNow
            };

            await _addressService.InsertAddressAsync(address);
            await _branchService.InsertBranchAddressAsync(branch, address);

            await LogInfoAsync($"Created address for branch '{branch.Name}' (ID {branch.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }
        else
        {
            address.Company = partner.Name;
            address.Address1 = partner.Street;
            address.Address2 = partner.Street2;
            address.City = partner.City;
            address.ZipPostalCode = partner.Zip;
            address.CountryId = countryId;
            address.StateProvinceId = stateProvinceId;
            address.PhoneNumber = partner.Phone;
            address.Email = partner.Email;

            await _addressService.UpdateAddressAsync(address);

            await LogInfoAsync($"Updated address for branch '{branch.Name}' (ID {branch.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }

        if (address.Id != recordedAddressId)
            await _genericAttributeService.SaveAttributeAsync(branch, OdooConstants.BranchAddressIdAttribute, address.Id);
    }
```

**9b** — the helper, after `IsBranchContact` (internal, for the unit tests; the plugin already has
`InternalsVisibleTo CW.Tests`).

**FIND (lines 69–73)**

```csharp
    /// <summary>
    /// Whether an Odoo delivery contact is a branch: it is, unless the eStore marked it as one of its own delivery
    /// addresses (<see cref="OdooPartnerResponse.AddressType"/> set, whatever the value).
    /// </summary>
    internal static bool IsBranchContact(OdooPartnerResponse partner) => string.IsNullOrWhiteSpace(partner.AddressType);
```

**REPLACE WITH (17 lines)**

```csharp
    /// <summary>
    /// Whether an Odoo delivery contact is a branch: it is, unless the eStore marked it as one of its own delivery
    /// addresses (<see cref="OdooPartnerResponse.AddressType"/> set, whatever the value).
    /// </summary>
    internal static bool IsBranchContact(OdooPartnerResponse partner) => string.IsNullOrWhiteSpace(partner.AddressType);

    /// <summary>
    /// The branch address the sync keeps in step with the branch's Odoo contact: the one it recorded, while that is still
    /// one of the branch's addresses. With nothing recorded yet, the oldest of them; with the recorded one removed, none,
    /// so a new address is made and an address added in nop is never taken over. Null also when the branch has none.
    /// </summary>
    /// <param name="branchAddresses">The branch's addresses, oldest first</param>
    /// <param name="recordedAddressId">The address id recorded on the branch; 0 when none</param>
    internal static Address SelectMaintainedAddress(IList<Address> branchAddresses, int recordedAddressId) =>
        recordedAddressId > 0
            ? branchAddresses.FirstOrDefault(address => address.Id == recordedAddressId)
            : branchAddresses.FirstOrDefault();
```

**9c** — the constructor, whole.

**FIND (lines 45–63)**

```csharp
    public BranchSyncService(
        IOdooApiService odooApiService,
        IOdooLogService odooLogService,
        IOdooStoreMapService storeMapService,
        IAddressService addressService,
        ICountryService countryService,
        IStateProvinceService stateProvinceService,
        IBranchService branchService,
        IPackNameProvisioningService packNameProvisioningService)
    {
        _odooApiService = odooApiService;
        _odooLogService = odooLogService;
        _storeMapService = storeMapService;
        _addressService = addressService;
        _countryService = countryService;
        _stateProvinceService = stateProvinceService;
        _branchService = branchService;
        _packNameProvisioningService = packNameProvisioningService;
    }
```

**REPLACE WITH (21 lines)**

```csharp
    public BranchSyncService(
        IOdooApiService odooApiService,
        IOdooLogService odooLogService,
        IOdooStoreMapService storeMapService,
        IAddressService addressService,
        ICountryService countryService,
        IStateProvinceService stateProvinceService,
        IBranchService branchService,
        IPackNameProvisioningService packNameProvisioningService,
        IGenericAttributeService genericAttributeService)
    {
        _odooApiService = odooApiService;
        _odooLogService = odooLogService;
        _storeMapService = storeMapService;
        _addressService = addressService;
        _countryService = countryService;
        _stateProvinceService = stateProvinceService;
        _branchService = branchService;
        _packNameProvisioningService = packNameProvisioningService;
        _genericAttributeService = genericAttributeService;
    }
```

**9d** — the field.

**FIND (lines 39–39)**

```csharp
    private readonly IPackNameProvisioningService _packNameProvisioningService;
```

**REPLACE WITH (2 lines)**

```csharp
    private readonly IPackNameProvisioningService _packNameProvisioningService;
    private readonly IGenericAttributeService _genericAttributeService;
```

Nothing reads the marker yet: the order send spec will (kind A = the destination's address is the one the marker
names). The reference document records the key after this lands (§8).

### Part 3 — Dead-code cleanup

Each item below was searched in `Plugins/`, `CWLibraries/` and `Tests/` (code, views and scripts) before it was
listed; all are still dead.

### Change 10 — `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`

Depends on: nothing (changes 11 and 12 follow it). Two blocks, bottom to top.

**10a** — the section comment whose box-drawing characters were lost. The file has `??` (two question marks) in
their place; the new line uses the same two characters as the "Sale order endpoints" comment 37 lines below it: two
U+2500 "box drawings light horizontal" before the words and a run of them after, not hyphens or dashes. The whole line
is 80 characters, like that one; copying this block keeps them.

**FIND (lines 55–55)**

```csharp
    // ?? Partner / Branch endpoints ????????????????????????????????????????????
```

**REPLACE WITH (1 line)**

```csharp
    // ── Partner / Branch endpoints ───────────────────────────────────────────
```

**10b** — `FetchProductsAsync` without `odooProductId` (decision 7).

**FIND (lines 44–48)**

```csharp
    /// <summary>
    /// Fetches a page of active, sellable product templates, read product by product: a product Odoo
    /// returns in an unexpected shape is reported in the page's errors instead of failing the page.
    /// </summary>
    Task<OdooRecordPage<OdooProductResponse>> FetchProductsAsync(int limit = 100, int offset = 0, int odooProductId = 0);
```

**REPLACE WITH (5 lines)**

```csharp
    /// <summary>
    /// Fetches a page of active, sellable product templates, read product by product: a product Odoo
    /// returns in an unexpected shape is reported in the page's errors instead of failing the page.
    /// </summary>
    Task<OdooRecordPage<OdooProductResponse>> FetchProductsAsync(int limit = 100, int offset = 0);
```

### Change 11 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

Depends on: change 10 (the interface signature, for 11b). Three blocks, bottom to top.

**11a** — `TestConnectionAsync`'s doc comment had no opening `<summary>` and a blank line between it and the method.

**FIND (lines 837–847)**

```csharp
    #region Connection

    /// Tests the connection to an Odoo server and retrieves server version, user context, and product count.
    /// </summary>
    /// <param name="odooUrl">The base URL of the Odoo server.</param>
    /// <param name="databaseName">The name of the Odoo database to connect to.</param>
    /// <param name="apiKey">The API key used for authentication.</param>
    /// <returns>An OdooConnectionResult containing connection status, server version, user information, product count, and error
    /// details if any.</returns>

    public async Task<OdooConnectionResult> TestConnectionAsync(
```

**REPLACE WITH (11 lines)**

```csharp
    #region Connection

    /// <summary>
    /// Tests the connection to an Odoo server and retrieves server version, user context, and product count.
    /// </summary>
    /// <param name="odooUrl">The base URL of the Odoo server.</param>
    /// <param name="databaseName">The name of the Odoo database to connect to.</param>
    /// <param name="apiKey">The API key used for authentication.</param>
    /// <returns>An OdooConnectionResult containing connection status, server version, user information, product count, and error
    /// details if any.</returns>
    public async Task<OdooConnectionResult> TestConnectionAsync(
```

**11b** — `FetchProductsAsync`, whole: the commented-out body and the two commented-out calls go, `endpoint` is
assigned once, and the `odooProductId` parameter goes with its branch of the domain (decision 7).

**FIND (lines 272–335)**

```csharp
    /// <summary>
    /// Retrieves a list of products from the Odoo API asynchronously.
    /// </summary>
    /// <param name="limit">The maximum number of products to retrieve.</param>
    /// <param name="offset">The number of products to skip before starting to collect the result set.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the page, read product by
    /// product: a product Odoo returned in an unexpected shape is in its errors, not thrown.</returns>
    public async Task<OdooRecordPage<OdooProductResponse>> FetchProductsAsync(int limit = 100, int offset = 0, int odooProductId = 0)
    {
        var endpoint = $"{_settings.OdooUrl}/json/2/product.template/search_read";
        /*var limit = 100;
        var bodyObj = new
        {
            //fields = new[] { "id", "name", "display_name", "list_price", "default_code", "description_sale", "attribute_line_ids", "image_1920", "product_variant_ids" },

            //domain = new[] { new object[] { "sale_ok", "=", true } },
            domain = new object[] { new object[] { "active", "=", true } },
        //domain = Array.Empty<object>()   // empty = count all accessible products
        };*/
        endpoint = $"{_settings.OdooUrl}/json/2/product.template/search_read";
        var fields = CoreProductFields
            .Concat(new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_print_name" })
            .ToArray();

        var domain = new object[]
        {
            new object[] { "active", "=", true },
            new object[] { "sale_ok", "=", true },
            // Only a product tagged to a store, now or before, carries a revision
            new object[] { "estore_sync_revision", ">", 0 }
        };

        if (odooProductId > 0)
        {
            domain = new object[]
            {
                new object[] { "active", "=", true },
                new object[] { "sale_ok", "=", true },
                new object[] { "id", "=", odooProductId }
            };
        }

        var bodyObj = new
        {
            fields = fields,
            limit = limit,
            offset = offset,
            domain = domain,
            // A fixed order, so that no product is missed or read twice between pages
            order = "id"
        };

        var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);

        var response = await SendRequestAsync(endpoint, json);
        //var result = JsonConvert.DeserializeObject<OdooResult<T>>(responseString);
        //var response = await _httpClient.PostAsync(endpoint, body);
        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return ReadRecordPage<OdooProductResponse>(content);
    }
```

**REPLACE WITH (42 lines)**

```csharp
    /// <summary>
    /// Retrieves a list of products from the Odoo API asynchronously.
    /// </summary>
    /// <param name="limit">The maximum number of products to retrieve.</param>
    /// <param name="offset">The number of products to skip before starting to collect the result set.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the page, read product by
    /// product: a product Odoo returned in an unexpected shape is in its errors, not thrown.</returns>
    public async Task<OdooRecordPage<OdooProductResponse>> FetchProductsAsync(int limit = 100, int offset = 0)
    {
        var endpoint = $"{_settings.OdooUrl}/json/2/product.template/search_read";
        var fields = CoreProductFields
            .Concat(new[] { "estore_ids", "estore_department_ids", "estore_sync_revision", "estore_print_name" })
            .ToArray();

        var domain = new object[]
        {
            new object[] { "active", "=", true },
            new object[] { "sale_ok", "=", true },
            // Only a product tagged to a store, now or before, carries a revision
            new object[] { "estore_sync_revision", ">", 0 }
        };

        var bodyObj = new
        {
            fields = fields,
            limit = limit,
            offset = offset,
            domain = domain,
            // A fixed order, so that no product is missed or read twice between pages
            order = "id"
        };

        var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);

        var response = await SendRequestAsync(endpoint, json);
        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return ReadRecordPage<OdooProductResponse>(content);
    }
```

**11c** — `GetVersionAsync`'s doc comment had no opening `<summary>`.

**FIND (lines 61–63)**

```csharp
    #region Utilities

    /// Retrieves the Odoo server version from the specified URL asynchronously.
```

**REPLACE WITH (4 lines)**

```csharp
    #region Utilities

    /// <summary>
    /// Retrieves the Odoo server version from the specified URL asynchronously.
```

### Change 12 — `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`

Depends on: changes 10 and 11 (the two-argument `FetchProductsAsync`) for 12a. Removes the test variable `productId`, the
unused local `visibility` of the attribute loop, `GetMimeTypeFromFilePath` (no caller) and what only it used: the
`INopFileProvider` field and constructor parameter, `using Microsoft.AspNetCore.StaticFiles;` and
`using Nop.Core.Infrastructure;` (checked: nothing else in the file uses either namespace). `_pictureService` stays
(the picture import uses it). Five blocks, bottom to top.

**12a** — `SyncOdooProductsAsync`, whole: three places used `productId` (the fetch, the loop's break, the archived
products' guard), and it was always 0, so the fetch takes two arguments, the loop ends on a short page only, and the
archived products are always unpublished — what every run did.

**FIND (lines 1732–1792)**

```csharp
    /// <inheritdoc/>
    public async Task<ProductSyncResult> SyncOdooProductsAsync(int logEventId)
    {
        // Reset per-run caches and preload the lookups used for every product: Odoo departments
        // (for department ACL) and the Odoo→nop store mapping (for store visibility).
        _nopDeptIdCache.Clear();
        var odooDepartments = await _odooApiService.FetchDepartmentsAsync();
        _odooDeptById = odooDepartments.ToDictionary(d => d.Id);
        _nopStoreIdByOdooStoreId = await _storeMapService.GetNopStoreIdLookupAsync();
        _activeOdooStoreIds = (await _odooApiService.FetchStoresAsync())
            .Where(store => store.Active)
            .Select(store => store.Id)
            .ToHashSet();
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

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
        _printNameSpecificationAttributeIds.Clear();
        if (_printNameAttributeId > 0)
            await LoadOdooPrintNameAttributesAsync(logEventId);

        // Every Odoo template the run looks at is counted exactly once (see SyncTally).
        var tally = new SyncTally();

        const int pageSize = 25;
        var productId = 0; //245; // for testing purposes: sync this one Odoo template only

        // Page through the active, sellable templates until Odoo returns a short page.
        for (var offset = 0; ; offset += pageSize)
        {
            var page = await _odooApiService.FetchProductsAsync(pageSize, offset, productId);

            foreach (var odooProduct in page.Records)
                tally.Add(await SyncOdooProductAsync(logEventId, odooProduct));

            await LogUnreadableProductsAsync(logEventId, page, tally);

            // Count, not Records.Count: an unreadable product must not look like the end of the data.
            if (page.Count < pageSize || productId > 0)
                break;
        }

        if (tally.Created + tally.Updated + tally.Skipped == 0)
            await _odooLog.InformationAsync("No active, sellable products found in Odoo to sync.", logEventId, entityType: "ProductSync");

        // Archived templates are excluded from the fetch above, so unpublish them explicitly.
        if (productId == 0)
            await UnpublishArchivedProductsAsync(logEventId, tally);

        return new ProductSyncResult(tally.Created, tally.Updated, tally.Skipped);
    }
```

**REPLACE WITH (59 lines)**

```csharp
    /// <inheritdoc/>
    public async Task<ProductSyncResult> SyncOdooProductsAsync(int logEventId)
    {
        // Reset per-run caches and preload the lookups used for every product: Odoo departments
        // (for department ACL) and the Odoo→nop store mapping (for store visibility).
        _nopDeptIdCache.Clear();
        var odooDepartments = await _odooApiService.FetchDepartmentsAsync();
        _odooDeptById = odooDepartments.ToDictionary(d => d.Id);
        _nopStoreIdByOdooStoreId = await _storeMapService.GetNopStoreIdLookupAsync();
        _activeOdooStoreIds = (await _odooApiService.FetchStoresAsync())
            .Where(store => store.Active)
            .Select(store => store.Id)
            .ToHashSet();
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

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
        _printNameSpecificationAttributeIds.Clear();
        if (_printNameAttributeId > 0)
            await LoadOdooPrintNameAttributesAsync(logEventId);

        // Every Odoo template the run looks at is counted exactly once (see SyncTally).
        var tally = new SyncTally();

        const int pageSize = 25;

        // Page through the active, sellable templates until Odoo returns a short page.
        for (var offset = 0; ; offset += pageSize)
        {
            var page = await _odooApiService.FetchProductsAsync(pageSize, offset);

            foreach (var odooProduct in page.Records)
                tally.Add(await SyncOdooProductAsync(logEventId, odooProduct));

            await LogUnreadableProductsAsync(logEventId, page, tally);

            // Count, not Records.Count: an unreadable product must not look like the end of the data.
            if (page.Count < pageSize)
                break;
        }

        if (tally.Created + tally.Updated + tally.Skipped == 0)
            await _odooLog.InformationAsync("No active, sellable products found in Odoo to sync.", logEventId, entityType: "ProductSync");

        // Archived templates are excluded from the fetch above, so unpublish them explicitly.
        await UnpublishArchivedProductsAsync(logEventId, tally);

        return new ProductSyncResult(tally.Created, tally.Updated, tally.Skipped);
    }
```

**12b** — `GetMimeTypeFromFilePath` goes; the region ends after `ParseOdooDateTime`.

**FIND (lines 1718–1726)**

```csharp
    }

    protected virtual string GetMimeTypeFromFilePath(string filePath)
    {
        new FileExtensionContentTypeProvider().TryGetContentType(filePath, out var mimeType);
        return mimeType ?? _pictureService.GetPictureContentTypeByFileExtension(_fileProvider.GetFileExtension(filePath));
    }

    #endregion
```

**REPLACE WITH (3 lines)**

```csharp
    }

    #endregion
```

**12c** — the unused `visibility` local of the attribute loop (the loop never reads it; the same-named local in
`FindOrCreateProductAttributeAsync` is that method's own and stays).

**FIND (lines 905–909)**

```csharp
                    continue;

                var visibility = odooAttr.Visibility.Contains("visible", StringComparison.OrdinalIgnoreCase);

                // Find or create the global ProductAttribute in nopCommerce
```

**REPLACE WITH (3 lines)**

```csharp
                    continue;

                // Find or create the global ProductAttribute in nopCommerce
```

**12d** — the constructor, whole, without `INopFileProvider fileProvider`.

**FIND (lines 104–140)**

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
```

**REPLACE WITH (35 lines)**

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

**12e** — the field.

**FIND (lines 35–37)**

```csharp
    private readonly ISpecificationAttributeService _specificationAttributeService;
    private readonly INopFileProvider _fileProvider;
    private readonly IOdooApiService _odooApiService;
```

**REPLACE WITH (2 lines)**

```csharp
    private readonly ISpecificationAttributeService _specificationAttributeService;
    private readonly IOdooApiService _odooApiService;
```

**12f** — the two `using` lines.

**FIND (lines 1–5)**

```csharp
using Microsoft.AspNetCore.StaticFiles;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Media;
using Nop.Core.Infrastructure;
```

**REPLACE WITH (3 lines)**

```csharp
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Media;
```

### Change 13 — `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooPartnerResponse.cs`

Depends on: nothing. Odoo's `PartnerFields` (`OdooApiService`) never request `company_type`, `type`, `parent_id`,
`child_ids`, `ref`, `is_company` or `properties`, and nothing reads the properties; `AddressType`, `Active` and the
address fields stay. Three blocks, bottom to top. The file keeps 64 lines.

**13a** — the class `OdooPartnerProperty` goes; the file ends with the response class.

**FIND (lines 100–137)**

```csharp
}

/// <summary>
/// Represents a single entry in the Odoo partner "properties" list.
/// Each property is a dynamic field definition with its current value.
/// </summary>
public class OdooPartnerProperty
{
    [JsonPropertyName("ai")]
    public bool Ai { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("string")]
    public string Label { get; set; }

    [JsonPropertyName("default")]
    public object Default { get; set; }

    [JsonPropertyName("ai_domain")]
    public List<object> AiDomain { get; set; } = new();

    /// <summary>
    /// Selection options as a list of [key, label] pairs.
    /// </summary>
    [JsonPropertyName("selection")]
    public List<List<string>> Selection { get; set; } = new();

    [JsonPropertyName("view_in_cards")]
    public bool ViewInCards { get; set; }

    [JsonPropertyName("value")]
    public object Value { get; set; }
}
```

**REPLACE WITH (1 line)**

```csharp
}
```

**13b** — `Ref`, `IsCompany` and `Properties` go; `Active` stays.

**FIND (lines 79–91)**

```csharp
    [JsonPropertyName("ref")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Ref { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("is_company")]
    public bool IsCompany { get; set; }

    [JsonPropertyName("properties")]
    public List<OdooPartnerProperty> Properties { get; set; } = new();

```

**REPLACE WITH (3 lines)**

```csharp
    [JsonPropertyName("active")]
    public bool Active { get; set; }

```

**13c** — `CompanyType`, `Type`, `ParentId` and `ChildIds` go.

**FIND (lines 15–43)**

```csharp
    public string Name { get; set; }

    /// <summary>
    /// "company" = top-level company, "person" = individual contact.
    /// Delivery addresses have company_type = "person" but belong to a parent company.
    /// </summary>
    [JsonPropertyName("company_type")]
    public string CompanyType { get; set; }

    /// <summary>
    /// The type of address: "contact", "delivery", "invoice", "other", "private".
    /// Delivery branches will have type = "delivery".
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; }

    /// <summary>
    /// Parent company partner ID. Delivery addresses reference their parent company here.
    /// </summary>
    [JsonPropertyName("parent_id")]
    public Many2One ParentId { get; set; }

    /// <summary>
    /// IDs of child contacts/addresses belonging to this partner.
    /// </summary>
    [JsonPropertyName("child_ids")]
    public List<int> ChildIds { get; set; } = new();

    [JsonPropertyName("street")]
```

**REPLACE WITH (3 lines)**

```csharp
    public string Name { get; set; }

    [JsonPropertyName("street")]
```

### Change 14 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs`

Depends on: nothing (changes 15–18 follow it). `IsAddressValidForCheckoutAsync` without the unused `customer` and
`storeId`; its summary named a "cardCode" the method does not take. One block.

**FIND (lines 68–80)**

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

**REPLACE WITH (11 lines)**

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout for the packname of the given branch
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings);
```

`Customer` is still used elsewhere in the interface, so its `using` stays.

### Change 15 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`

Depends on: change 14. The implementation, whole with its doc comment. One block.

**FIND (lines 1038–1053)**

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
```

**REPLACE WITH (14 lines)**

```csharp
    /// <summary>
    /// Determines whether the specified address is valid for checkout for the packname of the given branch
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    public virtual async Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings)
    {
        return await GetCheckoutAddressSourceAsync(branchId, packNameId, addressId, storeSettings) != DeliveryAddressSource.None;
    }
```

### Change 16 — `Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs`

Depends on: change 14. Two callers; both methods still use `customer` and `store` / `storeId` for the shipping
assignments, so nothing else becomes unused. Two blocks, bottom to top.

**16a** — `UpdateShippingAddress`.

**FIND (lines 874–875)**

```csharp
            if (packNameItem == null
                || !await _shoppingCartService.IsAddressValidForCheckoutAsync(packNameItem.BranchId, packNameId, addressId, customer, store.Id, storeSettings))
```

**REPLACE WITH (2 lines)**

```csharp
            if (packNameItem == null
                || !await _shoppingCartService.IsAddressValidForCheckoutAsync(packNameItem.BranchId, packNameId, addressId, storeSettings))
```

**16b** — `ValidateShippingData`.

**FIND (lines 319–321)**

```csharp
            var addressValid = addressId is > 0
                && await _shoppingCartService.IsAddressValidForCheckoutAsync(
                    branchId, packNameId, addressId.Value, customer, storeId, storeSettings);
```

**REPLACE WITH (2 lines)**

```csharp
            var addressValid = addressId is > 0
                && await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, addressId.Value, storeSettings);
```

### Change 17 — `Plugins/Nop.Plugin.CW.Core/Factories/PackNameCheckoutModelFactory.cs`

Depends on: change 14. `ResolvePackNameAddressIdAsync` passed `customer` and `storeId` only to
`IsAddressValidForCheckoutAsync`, so they go from it too (decision 8). Its two callers still use both for other
calls. Three blocks, bottom to top.

**17a** — the caller in the shipping-information loop.

**FIND (lines 945–945)**

```csharp
                var (packNameAddressId, _) = await ResolvePackNameAddressIdAsync(customer, packNameId, branchId, storeId, storeSettings, assignments);
```

**REPLACE WITH (1 line)**

```csharp
                var (packNameAddressId, _) = await ResolvePackNameAddressIdAsync(packNameId, branchId, storeSettings, assignments);
```

**17b** — the caller in the shipping model.

**FIND (lines 428–428)**

```csharp
        var (addressId, addressWasDefaulted) = await ResolvePackNameAddressIdAsync(customer, packNameId, branchId, storeId, storeSettings, assignments);
```

**REPLACE WITH (1 line)**

```csharp
        var (addressId, addressWasDefaulted) = await ResolvePackNameAddressIdAsync(packNameId, branchId, storeSettings, assignments);
```

**17c** — the method, whole (its signature and its one call).

**FIND (lines 126–152)**

```csharp
    protected async Task<(int?, bool)> ResolvePackNameAddressIdAsync(Customer customer, int packNameId, int branchId, int storeId, MultiStoreSettings storeSettings, PackNameShippingAssignments assignments)
    {
        var addressWasDefaulted = false;
        var originalAddressId = assignments.GetAddressId(packNameId);
        var addressId = originalAddressId;

        var isValid = addressId is > 0 && await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, addressId.Value, customer, storeId, storeSettings);

        if (!isValid)
        {
            addressId = null;

            if (!storeSettings.DoNotPreSelectShippingAddress)
            {
                var defaultAddress = await _branchService.GetDefaultShipAddressByBranchIdAsync(branchId);
                addressId = defaultAddress?.Id;
            }

            if (addressId != originalAddressId)
            {
                assignments.SetAddressId(packNameId, addressId);
                addressWasDefaulted = true;
            }
        }

        return (addressId, addressWasDefaulted);
    }
```

**REPLACE WITH (27 lines)**

```csharp
    protected async Task<(int?, bool)> ResolvePackNameAddressIdAsync(int packNameId, int branchId, MultiStoreSettings storeSettings, PackNameShippingAssignments assignments)
    {
        var addressWasDefaulted = false;
        var originalAddressId = assignments.GetAddressId(packNameId);
        var addressId = originalAddressId;

        var isValid = addressId is > 0 && await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, addressId.Value, storeSettings);

        if (!isValid)
        {
            addressId = null;

            if (!storeSettings.DoNotPreSelectShippingAddress)
            {
                var defaultAddress = await _branchService.GetDefaultShipAddressByBranchIdAsync(branchId);
                addressId = defaultAddress?.Id;
            }

            if (addressId != originalAddressId)
            {
                assignments.SetAddressId(packNameId, addressId);
                addressWasDefaulted = true;
            }
        }

        return (addressId, addressWasDefaulted);
    }
```

### Change 18 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderTotalCalculationOverrideService.cs`

Depends on: change 14. `GetShippingTotalsByPackNames` still uses `customer` and `store` for the shipping assignments.
One block.

**FIND (lines 192–192)**

```csharp
            if (!packNameAddressId.HasValue || packNameAddressId.Value == 0 || !await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, packNameAddressId.Value, customer, store.Id, storeSettings))
```

**REPLACE WITH (1 line)**

```csharp
            if (!packNameAddressId.HasValue || packNameAddressId.Value == 0 || !await _shoppingCartService.IsAddressValidForCheckoutAsync(branchId, packNameId, packNameAddressId.Value, storeSettings))
```

---

## 6. Checks

1. **Build with the Razor views**: `dotnet build NopCommerce.sln` (CW.Core builds before the Odoo plugin, which
   references its DLL). No view changes, but `_ReplacementProductOptions.cshtml` reads the model this spec fills.
   Already done once on a scratch copy of the repository (a git worktree of `b94004d`) with every block above
   applied in order by script: CW.Core and Integration.Odoo build with no error. On that copy, with only the two
   mechanical test edits of §8 (`ProductsHelperTests`, `CheckoutAddressSourceTests`), 1,498 of 1,502 tests pass; the
   four that fail are the two fixtures §8 says need a setup for the new call.
2. **Registration and cycle check**: no registration changes. Two constructors gain parameters:
   `ExchangeService` (`IProductAttributeService`, `IProductAttributeParser`: nop services that depend on nothing of
   CW's) and `BranchSyncService` (`IGenericAttributeService`). Neither creates a cycle. `ProductSyncService` loses
   `INopFileProvider`.
3. **Unit tests**: `dotnet test Tests/CW.Tests` (all), then `--filter FullyQualifiedName~CW.Tests.Core` and
   `~CW.Tests.Integration.Odoo`. The test edits and new tests are listed in §8; they land with this change.
4. **Independent review** of this spec by a sub-agent that did not write it, before it reaches Eduardo.
5. After applying, compare the first bytes of `ExchangesHelper.cs`:
   `head -c 6 <file> | od -An -tx1` shows one `ef bb bf`, not two.

## 7. Dev-site test plan

Batch the whole run after one restart (no restart between steps). Side effects: return requests, a return case, a
replacement cart line or order for the test customer, an Odoo sync log and generic-attribute rows on the branches.
Nothing is deleted.

| # | Step | Expected |
|---|---|---|
| T1 | Pick (or place) a delivered order of **Summit Staff Polo** whose line shows a print name ("Print: …"), on a store with Exchanges on. Open *Return items*, choose a reason and action that allow an exchange, one unit | The gather step opens |
| T2 | Exchange type **Same style**, open the picker, choose another size | The options panel shows no "not available" warning; *Choose this product* is enabled |
| T3 | Continue to the summary | The replacement reads "Size: …" **and** "Print: <the returned line's name>" |
| T3b | Back on the gather step, change the exchange type to **Different style** and choose another product that has the same print name attribute (a product synced from Odoo with a print name), then continue to the summary | The replacement reads its options **and** "Print: <the returned line's name>"; the picker showed no "not available" warning for the print name |
| T4 | Confirm. In admin, open the return request | The replacement shows the print name; `CORE_EX_ReturnReplacementItem.AttributesXml` carries the text box value |
| T5 | On the storefront return list, *Change* the replacement's size once (customer edit) | Saved; the replacement still reads "Print: …" |
| T6 | Approve the return in admin | Either the order is placed (its line shows "Print: …") or the replacement goes to the customer's cart with "Print: …" and no warning in the log |
| T7 | Only if one exists: repeat T1–T3 on an order line of Summit Staff Polo placed **without** a print name (possible only while the print name was optional) | The gather step is redisplayed with "replacement not available": the required print name has no text to carry |
| T8 | Exchanges **off** for the store (Manage Store › feature switches), open the order's return page | No exchange wizard, as before; switch Exchanges back on |
| T9 | Odoo › Sync › **Branches** against the staging instance | The sync log is as before. `SELECT EntityId, [Value] FROM GenericAttribute WHERE KeyGroup = 'Branch' AND [Key] = 'Odoo.BranchAddressId'` lists one row per synced branch (head offices included: the 10 staging branches and their companies), each naming an address linked to that branch (`CORE_BranchAddresses`) |
| T10 | Run the branch sync again | Same rows, no new ones; the `GenericAttribute` rows' `CreatedOrUpdatedDateUTC` does not move (nothing written) |
| T11 | On one synced branch, change the street of the marked address in nop and add a second address to the branch (*CW Admin › Branches*); sync | The marked address gets Odoo's street back; the added address is untouched; the marker row is unchanged |
| T11b | On the same branch, remove the marked address from the branch (*CW Admin › Branches*, delete the address) and sync | A new address is created and linked, and the marker names it; the address added in T11 is untouched |
| T12 | Cleanup: Odoo › Run Diagnostics, product sync, packname checkout (choose an address, change it, place an order) | Same results as before this change: the cleanup changes nothing observable |

## 8. Notes for Claude

**Unit tests (Claude's, written with the change):**

- **New, `Tests/CW.Tests/Core/Helpers/ExchangesHelperCarriedTextTests.cs`** for `ExchangesHelper.FindCarriedTextOptions`
  (pure): a text box of the same product attribute is carried (same-style: same mapping id; different-style: another
  mapping id, same `ProductAttributeId`); another attribute's text is not; blank or whitespace text is not; a returned
  dropdown's value is never carried into a replacement text box; a replacement dropdown never receives text; a
  multiline text box, date picker and file upload count as no-value options (nop's `IsNonCombinable`).
- **New, `Tests/CW.Tests/Integration.Odoo/BranchAddressMarkerTests.cs`** for `BranchSyncService.SelectMaintainedAddress`:
  recorded and still present → that one (not the oldest); recorded but removed → null (a new address is made, the
  oldest left is not taken over); 0 → the oldest; no addresses → null.
- `ReturnSubmissionCheckTests`: `_exchangeService` is a loose mock and Moq returns **null** for
  `Task<IDictionary<int, string>>`, so set `GetCarriedTextOptionsAsync` to return an empty dictionary in `SetUp`
  (without it `A_replacement_with_its_required_option_goes_on` and `A_replacement_without_a_required_option_is_refused`
  fail). New cases: a required text mapping (`AttributeControlType.TextBox`, no values) refused when nothing is
  carried, accepted when the mock carries text for it.
- `ExchangeItemEditTests`: set `_orderService` (unset today; `ModifyExchangedItemDetailsAsync` now reads the returned
  order item) and `GetCarriedTextOptionsAsync` (without them `A_changed_colour_keeps_the_size` and
  `Both_options_changed_are_both_saved` fail). New case: a carried text is written back after an edit.
- `ProductsHelperTests`: every call of `FindUncollectableRequiredAttributes` takes a second argument (`[]`). New case: a
  required free-text option whose mapping id is carried is not reported.
- `ExchangesModelFactoryTests` (lines 91, 105) reach `PrepareReplacementProductModelAsync` only for a deleted product,
  which returns before the new call; check they still pass, and add a case where the replacement's `AttributesXml`
  carries the text.
- `CheckoutAddressSourceTests` line 70: `IsAddressValidForCheckoutAsync(BranchId, PackNameId, addressId, Settings(homeDelivery))`.

**After it lands (documents, Claude may edit):** `Odoo_Plugin_Reference.md` §4.2 records `Odoo.BranchAddressId`, P6
says the marker exists and the send still has to read it, P8 is closed (b fixed; a accepted), P11 is closed; the
exchanges reference (`Exchanges_Returns_CreditNotes_Reference.md`) records the carry rule; move
`CWPlans/Deprecated/Odoo_Delivery_Details_Spec.md`'s D2 b / D6 follow-ups to done and this spec to `Deprecated/`.

**Looked wrong, out of scope (for Eduardo, not fixed here):**

- `ReturnCaseLine.ReplacementAttributesXml` / `ReplacementAttributesInfo` are written at registration and **read by
  nothing** in `Plugins/`; the customer's edit (change 7) updates the replacement item but not the case line, so the
  two drift. Either the columns are dead or a reader is missing.
- The server check (`IsReplacementValidAsync`) demands every **required** mapping, conditional ones included, while the
  picker's mirror (`FindUncollectableRequiredAttributes`) skips conditional ones on purpose. A product with a required
  conditional option is offered by the picker and then refused by the server.
- `EditExchangedItem` (customer edit) does not check required options at all; the server check runs only on the
  wizard's posts.
- A different-style replacement whose text box has stricter validation (`ValidationMaxLength`) than the returned
  line's can pass the server check and then fail nop's cart warnings at approval; the auto-place path then falls to the
  cart, which fails loudly and leaves the case open. Rare while the print name is one nop attribute set up by the Odoo
  sync the same way on every product.
- `Branch.DefaultAddressId` (CW.Core) is the admin's default branch address, which the packname checkout pre-selects.
  The Odoo marker is separate by decision; the send spec should say which wins if they differ.
- The carry reads the returned product's **current** mappings. The Odoo product sync deletes the print-name mapping
  when `estore_print_name` becomes *none* and creates a new one (a new id) when it becomes optional or required again.
  A line ordered before such a flip names a mapping that no longer exists, so nothing is carried, and a required
  print name on the replacement is refused ("replacement not available", as T7). The mapping row is gone, so the line
  alone cannot recover the attribute. Rare; accepted.
