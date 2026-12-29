# A variant archived in Odoo is no longer sold — CW.Core and Odoo plugin spec

**Date:** 2026-12-28. **Tier 2.** **Status:** changes 1–12 approved and applied 2026-12-28; the dev-site run is done (§6). Change 13, found in that run, approved and applied the same day; the T5 approval passes with it (§6). **Closed 2026-12-28** (Odoo reference §15); the check on the new staging is still to do. **Versions:** CW.Core `2026_12_28_DATA_0.12` (it installs one
message). The Odoo plugin stays at `2026_12_23_DATA_2.6`: it has nothing to install.

**Asked by:** P36 of the Odoo reference (§7). Eduardo asked for this spec on 2026-12-28, with the recommended way: stop the sale and
keep the variant in nop, so past orders and returns still read correctly.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH** (replace exactly the FIND lines, whole lines, at the line
numbers given) or **ADD FILE**. The change numbers are the apply order. Inside a file the blocks go bottom to top, so none moves the
lines of the next. Build once, after change 12. Change 13 came later and is built on its own. Every file keeps the line endings it has.

---

## 1. What is wrong, and what changes

When a size is archived in Odoo, the shop keeps selling it. The customer orders and pays, and the order is then held because Odoo has
no such variant. If the product has only one variant left in Odoo, the order goes out with **that** one, which is the wrong item.

There are two causes:

1. **nop sells any choice of options.** Synced products do not track stock in nop, so nop does not look at the combination at all.
   Deleting the combination would not stop the sale.
2. **The sync does not notice.** Archiving a variant does not change the product's own date in Odoo, so the product is skipped as
   unchanged until something else on it changes.

| | Today | After the change |
|---|---|---|
| A size archived in Odoo | Still sold; the order is held, or sent as another variant | Refused by the cart: "This item is not available in the options you chose. Please choose others." |
| When the sync notices | When something else on the product changes | At the next product sync |
| The bulk-ordering grid | A box to order it | A dash. A size archived in every colour is not shown |
| An exchange for it | Accepted, and the approval sends it on | Refused on the exchange form |
| A line already in a cart | Goes to checkout | The line shows the message, and the order cannot be placed until the customer removes it |
| Past orders and returns | Read correctly | The same: nothing is deleted |
| Restored in Odoo | | On sale again at the next product sync |

---

## 2. How it works

### 2.1 The rule: nop sells only the choices Odoo sells

After each full sync of a product, the Odoo plugin gives CW.Core the list of its combinations that Odoo has. CW.Core keeps the list on
the product and refuses every other choice, wherever a product enters a cart: the product page, the bulk-ordering grid, the subsidy
catalogue, a re-order, an exchange, and once more when the order is placed.

- **A product without a list is sold as today.** That is every product that does not come from Odoo, and every Odoo product without
  options.
- The message comes only when the choice is complete. A customer who has not chosen a size is asked for the size, as now.
- The print name and its checkbox do not count: they are not part of a variant.
- An approved exchange that is already in the cart stays valid. The customer cannot remove that line, so refusing it later would block
  their whole cart. Extra units the customer adds to it are refused. If the replacement is archived *before* the approval, the
  approval fails and staff choose another one, as with an unpublished product.
- The rule has no switch. It does not depend on the packname, exchanges or bulk-ordering switches.

### 2.2 The sync notices

Odoo already sends the ids of a product's current variants with every product, on every run. They become part of the marker that
says "unchanged". So archiving, restoring or adding a variant syncs that product fully at the next run, with no extra call to Odoo.

**The first sync after the update syncs every product once**, because the old markers do not have the variants. That run writes the lists.

### 2.3 When a variant's options change in Odoo

nop finds the variant of a cart line, an order or a return by its options. So **the sync never changes the options of a combination nop
already has**. When a variant's options change in Odoo, it gets a new combination, and the one it had stays as history, with its link
to Odoo. An order that was placed before and is not sent yet still finds its variant.

| In Odoo | In nop |
|---|---|
| A size is deleted and created again | The new variant takes over the old combination, which has the same options |
| A "Fit" is added to a shirt nop already has | The page asks for Fit, and the new combinations have it. Today no combination would have it |
| Size "S" is renamed "Small" | "Small" is sold. "S" stays on the page and is refused, until somebody deletes it there |
| "Fit" is removed from the shirt | The page still asks for it, and the shirt is still sold with the Fit it had |

### 2.4 When nop has an option that Odoo does not

If the product page has an option that the product no longer has in Odoo, some choices can never be a variant. Examples are a product
whose options were all removed, an option renamed from "Size" to "Sizes" or hidden in Odoo after it was synced, and **an option an
administrator added in nop** to a product from Odoo.

The sync log then says how many variants are affected, names the option, and asks to delete it in nop with the combinations that use it.
I do not let the sync delete options by itself, because an administrator may have added them. Until it is solved, the product syncs fully
at every run and the warning comes back, so the first run after the option is deleted finishes the work.

### 2.5 Wider than you asked

1. **Choices that never existed in Odoo are refused too**, such as a colour made only in some sizes. Today they are held in the
   same way.
2. **The rules of §2.3** for options that change. Without them the new rule would refuse variants that Odoo still sells.
3. **A choice with an option of nop's own is refused** on a product from Odoo that has sizes or colours (a list, radio buttons or
   colours; not a text box, and not a checkbox such as "Add Name"). Today such an order is held when the product has several variants,
   but it goes out correctly when the product has only one. A product without options in Odoo is sold as today. No product on the dev
   site has such an option.
4. **An administrator who adds a product to an order in nop's admin** gets the same refusal, because nop uses the same check there.

---

## 3. Other ways I looked at

| Way | Why not |
|---|---|
| nop's own stock control, with 0 units for the archived variant | A cancelled order or a return puts units back, and the variant is on sale again. nop would also e-mail the store owner on each order and fill the low-stock report |
| Delete the combination | nop would still sell the choice (cause 1), and exchanges and pictures of past items would lose it |
| Delete the size from the product | Only possible when no other colour has it. Past orders would lose the option |
| **A list kept by CW.Core (chosen)** | One small service. Every cart path already goes through CW.Core's cart service, so the rule lives in one place |

---

## 4. Limits

- **nop's product page still lists the archived size** and refuses it on *Add to cart*. The bulk-ordering grid does not offer it.
  Hiding it on nop's page is more work, because a size can be archived in one colour only.
- The packname checkout page still opens with such a line in the cart. It shows the message, and refuses the order at *Confirm*.
- **An exact exchange of an item whose size was renamed in Odoo is refused**, because its old name is no longer sold. The customer
  chooses "same style" and the new name.
- **Two variants that differ only by an option hidden in Odoo look the same in nop**, and nop sells the first. If that one is archived,
  the other takes its place, and an order for the first that is not sent yet goes out as the other. The code cannot tell this from a
  variant deleted and created again.
- An old and a new combination of the same variant can both be in nop's admin list of combinations. Only the new one is sold.
- **A sale stops at the next product sync**, not the moment the variant is archived. An order placed in between is held, as today.
- *Generate all combinations* in nop's admin, on an Odoo product, replaces the combinations with new ones, and none can be ordered until
  the product next syncs fully. Nobody needs that button on an Odoo product.
- The rule costs one small database read for each product in a cart or on a bulk-ordering page.
- If the Odoo plugin is ever uninstalled, the lists stay.

---

## 5. The changes

### Change 1: The list of combinations that can be ordered: its interface

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Catalog/IOrderableCombinationService.cs`
**Depends on:** nothing.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using Nop.Core.Domain.Catalog;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// The combinations of a product that can be ordered, for a product whose variants are kept by another system
/// </summary>
/// <remarks>
/// nop sells every choice of a product's options, also one that no combination has, unless its stock is tracked per
/// combination. Stock cannot say that a variant is no longer sold: a cancelled order or a return puts units back, and the
/// variant would be on sale again. A product without a list is sold as nop sells it.
/// </remarks>
public interface IOrderableCombinationService
{
    /// <summary>
    /// Gets the combinations of a product that can be ordered
    /// </summary>
    /// <param name="product">Product</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the combination identifiers; null when the product has no list
    /// </returns>
    Task<IReadOnlySet<int>> GetOrderableCombinationIdsAsync(Product product);

    /// <summary>
    /// Sets the combinations of a product that can be ordered; every other choice of its options no longer can
    /// </summary>
    /// <param name="product">Product</param>
    /// <param name="combinationIds">Combination identifiers, empty when no choice can be ordered; null to remove the list</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains whether the list changed
    /// </returns>
    Task<bool> SetOrderableCombinationsAsync(Product product, IEnumerable<int> combinationIds);

    /// <summary>
    /// Whether a complete choice of a product's options can be ordered
    /// </summary>
    /// <param name="product">Product</param>
    /// <param name="attributesXml">The options chosen, in XML format</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains whether it can be ordered
    /// </returns>
    Task<bool> CanBeOrderedAsync(Product product, string attributesXml);
}
```

### Change 2: Its service

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Catalog/OrderableCombinationService.cs`
**Depends on:** change 1.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using Nop.Core.Domain.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Common;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// The combinations of a product that can be ordered, kept in a generic attribute of the product
/// </summary>
public class OrderableCombinationService : IOrderableCombinationService
{
    #region Constants

    /// <summary>Generic attribute of a product: the identifiers of its combinations that can be ordered</summary>
    protected const string OrderableCombinationsAttribute = "CW.OrderableCombinations";

    /// <summary>The value of an empty list: without a row every choice can be ordered</summary>
    protected const string NoCombination = "none";

    #endregion

    #region Fields

    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IProductAttributeParser _productAttributeParser;
    protected readonly IProductAttributeService _productAttributeService;

    #endregion

    #region Ctor

    public OrderableCombinationService(IGenericAttributeService genericAttributeService,
        IProductAttributeParser productAttributeParser,
        IProductAttributeService productAttributeService)
    {
        _genericAttributeService = genericAttributeService;
        _productAttributeParser = productAttributeParser;
        _productAttributeService = productAttributeService;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<IReadOnlySet<int>> GetOrderableCombinationIdsAsync(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        var stored = await _genericAttributeService.GetAttributeAsync<string>(product, OrderableCombinationsAttribute);

        if (string.IsNullOrEmpty(stored))
            return null;

        return stored == NoCombination ? new HashSet<int>() : stored.Split(',').Select(int.Parse).ToHashSet();
    }

    /// <inheritdoc />
    public virtual async Task<bool> SetOrderableCombinationsAsync(Product product, IEnumerable<int> combinationIds)
    {
        var ids = combinationIds?.ToHashSet();
        var current = await GetOrderableCombinationIdsAsync(product);

        if (ids == null ? current == null : current != null && current.SetEquals(ids))
            return false;

        //nop deletes an attribute saved without a value
        var value = ids == null ? null : ids.Count == 0 ? NoCombination : string.Join(',', ids.Order());
        await _genericAttributeService.SaveAttributeAsync(product, OrderableCombinationsAttribute, value);

        return true;
    }

    /// <inheritdoc />
    public virtual async Task<bool> CanBeOrderedAsync(Product product, string attributesXml)
    {
        var orderableIds = await GetOrderableCombinationIdsAsync(product);
        if (orderableIds == null)
            return true;

        //a product without combinations has no variants to choose between
        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);
        if (combinations.Count == 0)
            return true;

        var chosen = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
        if (chosen != null)
            return orderableIds.Contains(chosen.Id);

        //a combination without options is the product itself, and nop finds it for no choice
        foreach (var combination in combinations.Where(combination => orderableIds.Contains(combination.Id)))
            if ((await _productAttributeParser.ParseProductAttributeMappingsAsync(combination.AttributesXml)).Count == 0)
                return true;

        return false;
    }

    #endregion
}
```

### Change 3: Register it

**File:** `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`
**Depends on:** change 2.

**FIND** (lines 112–113)

```csharp
        services.AddScoped<IProductAttributeParser, ProductAttributeParserOverride>();

```

**REPLACE WITH**

```csharp
        services.AddScoped<IProductAttributeParser, ProductAttributeParserOverride>();
        services.AddScoped<IOrderableCombinationService, OrderableCombinationService>();

```

### Change 4: The cart refuses a choice that cannot be ordered

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`
**Depends on:** change 1; the message is change 10.

One new method, which calls nop's own check first and copies none of it, and the service in the constructor.

**FIND** (lines 780–783)

```csharp
            customerEnteredPrice, effectiveQuantity, shoppingCartItemId, storeId);
    }

    /// <summary>
```

**REPLACE WITH**

```csharp
            customerEnteredPrice, effectiveQuantity, shoppingCartItemId, storeId);
    }

    /// <summary>
    /// The warnings about a line's options, one more when they are complete and that choice cannot be ordered
    /// </summary>
    /// <remarks>
    /// Checked here and not with the stock, because only here is it known that no option is missing: a customer who chose
    /// no size yet is asked for the size and nothing else. nop asks without the options that make no combination when an
    /// administrator creates a combination, which is no order. An approved replacement in the cart stays valid: its line
    /// cannot be removed, so refusing it later would leave the customer with a cart that cannot be ordered. Units added to that
    /// line are not the replacement, and one that is being approved now can still be refused.
    /// </remarks>
    /// <param name="customer">Customer</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="product">Product</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="attributesXml">Attributes in XML format</param>
    /// <param name="ignoreNonCombinableAttributes">Whether non-combinable attributes are ignored</param>
    /// <param name="ignoreConditionMet">Whether the attributes' conditions are ignored</param>
    /// <param name="ignoreBundledProducts">Whether bundled products are ignored</param>
    /// <param name="shoppingCartItemId">Shopping cart item identifier; 0 for a new line</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the warnings
    /// </returns>
    public override async Task<IList<string>> GetShoppingCartItemAttributeWarningsAsync(Customer customer,
        ShoppingCartType shoppingCartType,
        Product product,
        int quantity = 1,
        string attributesXml = "",
        bool ignoreNonCombinableAttributes = false,
        bool ignoreConditionMet = false,
        bool ignoreBundledProducts = false,
        int shoppingCartItemId = 0)
    {
        var warnings = await base.GetShoppingCartItemAttributeWarningsAsync(customer, shoppingCartType, product, quantity, attributesXml,
            ignoreNonCombinableAttributes, ignoreConditionMet, ignoreBundledProducts, shoppingCartItemId);

        if (warnings.Any() || ignoreNonCombinableAttributes || shoppingCartType != ShoppingCartType.ShoppingCart
            || await _orderableCombinationService.CanBeOrderedAsync(product, attributesXml))
            return warnings;

        if (!ExchangeReplacementScope.IsActive && await IsExchangeReplacementAsync(customer.Id, shoppingCartItemId)
            && await GetReturnedCartItemFloorAsync(shoppingCartItemId) is int returnedQuantity && quantity <= returnedQuantity)
            return warnings;

        warnings.Add(await _localizationService.GetResourceAsync("Plugins.CW.Core.ShoppingCart.OptionsNotAvailable"));

        return warnings;
    }

    /// <summary>
```

**FIND** (lines 163–164)

```csharp
        _branchDeliveryService = branchDeliveryService;
    }
```

**REPLACE WITH**

```csharp
        _branchDeliveryService = branchDeliveryService;
        _orderableCombinationService = orderableCombinationService;
    }
```

**FIND** (lines 114–116)

```csharp
    IOrderPONumberService orderPONumberService,
    IBranchDeliveryService branchDeliveryService) : base(catalogSettings,
        aclService,
```

**REPLACE WITH**

```csharp
    IOrderPONumberService orderPONumberService,
    IBranchDeliveryService branchDeliveryService,
    IOrderableCombinationService orderableCombinationService) : base(catalogSettings,
        aclService,
```

**FIND** (lines 62–63)

```csharp
    protected readonly IBranchDeliveryService _branchDeliveryService;

```

**REPLACE WITH**

```csharp
    protected readonly IBranchDeliveryService _branchDeliveryService;
    protected readonly IOrderableCombinationService _orderableCombinationService;

```

**FIND** (lines 19–20)

```csharp
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

### Change 5: The bulk-ordering grid shows no box for it

**File:** `Plugins/Nop.Plugin.CW.Core/Services/BulkOrder/BulkOrderGridBuilder.cs`
**Depends on:** change 1.

The options found in the combinations are now read from the ones that can be ordered, so the cached skeleton no longer needs its own copy (change 6 deletes it).

**FIND** (lines 324–329)

```csharp
                data.Index[key] = combination;
        }

        foreach (var mappingId in skeleton.MappingIdsInAnySignature)
            data.MappingIdsInAnySignature.Add(mappingId);

```

**REPLACE WITH**

```csharp
                data.Index[key] = combination;

            foreach (var part in entry.Parts)
                data.MappingIdsInAnySignature.Add(part.MappingId);
        }

```

**FIND** (lines 309–311)

```csharp
                continue;

            //FromNormalized, not Create: these parts came OUT of a CombinationKey when BuildSkeletonAsync
```

**REPLACE WITH**

```csharp
                continue;

            //the cart refuses it, so the grid has no cell for it
            if (orderableIds != null && !orderableIds.Contains(combination.Id))
                continue;

            //FromNormalized, not Create: these parts came OUT of a CombinationKey when BuildSkeletonAsync
```

**FIND** (lines 267–271)

```csharp
            //the store it is a front end for. Read from the PRODUCT, never from the skeleton.
            RestrictsToExistingCombinations =
                product.ManageInventoryMethod == ManageInventoryMethod.ManageStockByAttributes
                && product.AllowAddingOnlyExistingAttributeCombinations,

```

**REPLACE WITH**

```csharp
            //the store it is a front end for. Read from the PRODUCT, never from the skeleton.
            //A list of orderable combinations restricts too, when there are options to choose from.
            RestrictsToExistingCombinations =
                (product.ManageInventoryMethod == ManageInventoryMethod.ManageStockByAttributes
                    && product.AllowAddingOnlyExistingAttributeCombinations)
                || (orderableIds != null && skeleton.Combinations.Count > 0),

```

**FIND** (lines 258–259)

```csharp
    {
        var data = new GridData
```

**REPLACE WITH**

```csharp
    {
        //read on every request, as the product's own flags are: the skeleton does not know when the list changes
        var orderableIds = await _orderableCombinationService.GetOrderableCombinationIdsAsync(product);

        var data = new GridData
```

**FIND** (lines 236–244)

```csharp
            });

            foreach (var mappingId in parsed.MappingIds)
                signature.Add(mappingId);
        }

        skeleton.MappingIdsInAnySignature = [.. signature];

        return skeleton;
```

**REPLACE WITH**

```csharp
            });
        }

        return skeleton;
```

**FIND** (lines 218–221)

```csharp
        //record struct over ImmutableArray and cannot be a serialized dictionary key.
        var signature = new HashSet<int>();

        foreach (var combination in combinations)
```

**REPLACE WITH**

```csharp
        //record struct over ImmutableArray and cannot be a serialized dictionary key.
        foreach (var combination in combinations)
```

**FIND** (lines 70–72)

```csharp
        /// <summary>
        /// True when nop would reject a selection with no combination row (ShoppingCartService.cs:496-517).
        /// Read once here so BuildAsync's budget projection and Compose's cells cannot disagree about it.
```

**REPLACE WITH**

```csharp
        /// <summary>
        /// True when the cart would reject a selection with no combination in Index: nop's own rule
        /// (ShoppingCartService.cs:496-517), or a product with a list of the combinations that can be ordered.
        /// Read once here so BuildAsync's budget projection and Compose's cells cannot disagree about it.
```

**FIND** (lines 33–34)

```csharp
        _localizationService = localizationService;
        _productAttributeService = productAttributeService;
```

**REPLACE WITH**

```csharp
        _localizationService = localizationService;
        _orderableCombinationService = orderableCombinationService;
        _productAttributeService = productAttributeService;
```

**FIND** (lines 28–29)

```csharp
    public BulkOrderGridBuilder(ILocalizationService localizationService,
        IProductAttributeService productAttributeService,
```

**REPLACE WITH**

```csharp
    public BulkOrderGridBuilder(ILocalizationService localizationService,
        IOrderableCombinationService orderableCombinationService,
        IProductAttributeService productAttributeService,
```

**FIND** (lines 19–20)

```csharp
    protected readonly ILocalizationService _localizationService;
    protected readonly IProductAttributeService _productAttributeService;
```

**REPLACE WITH**

```csharp
    protected readonly ILocalizationService _localizationService;
    protected readonly IOrderableCombinationService _orderableCombinationService;
    protected readonly IProductAttributeService _productAttributeService;
```

**FIND** (lines 4–5)

```csharp
using Nop.Plugin.CW.Core.Domain.BulkOrder;
using Nop.Services.Catalog;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.BulkOrder;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Services.Catalog;
```

### Change 6: Delete the skeleton property nobody reads now

**File:** `Plugins/Nop.Plugin.CW.Core/Domain/BulkOrder/BulkOrderSkeleton.cs`
**Depends on:** change 5.

This is a removal: the REPLACE is shorter than the FIND.

**FIND** (lines 23–27)

```csharp
    public List<BulkOrderSkeletonCombination> Combinations { get; set; } = [];

    /// <summary>Every mapping id appearing in at least one signature.</summary>
    public List<int> MappingIdsInAnySignature { get; set; } = [];
}
```

**REPLACE WITH**

```csharp
    public List<BulkOrderSkeletonCombination> Combinations { get; set; } = [];
}
```

### Change 7: Delete another property nobody reads now

**File:** `Plugins/Nop.Plugin.CW.Core/Domain/BulkOrder/CombinationKey.cs`
**Depends on:** change 5.

A removal too: change 5 took out its only reader.

**FIND** (lines 77–82)

```csharp
    }

    /// <summary>The mapping ids this key covers - the signature.</summary>
    public IEnumerable<int> MappingIds => Parts.Select(part => part.MappingId);

    /// <summary>True when this key's signature is exactly the given set of mapping ids.</summary>
```

**REPLACE WITH**

```csharp
    }

    /// <summary>True when this key's signature is exactly the given set of mapping ids.</summary>
```

### Change 8: Two comments that say when the grid closes a cell

**File:** `Plugins/Nop.Plugin.CW.Core/Domain/BulkOrder/BulkOrderGrid.cs`
**Depends on:** nothing.

Comments only.

**FIND** (lines 62–64)

```csharp
    /// <summary>
    /// True when the product has at least one combination row. With RestrictsToExistingCombinations, this
    /// separates "your pins matched nothing, try others" from "nothing can ever match" - a restricted
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// True when the product has at least one combination row that can be ordered. With RestrictsToExistingCombinations, this
    /// separates "your pins matched nothing, try others" from "nothing can ever match" - a restricted
```

**FIND** (lines 22–26)

```csharp
    /// <summary>
    /// True when nop itself would refuse a selection that has no combination row - that is, when the
    /// product is ManageStockByAttributes AND AllowAddingOnlyExistingAttributeCombinations
    /// (ShoppingCartService.cs:496-517). False for every other product, including products that have
    /// combinations: there the combination is information, not a gate.
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// True when the cart would refuse a selection that has no combination row - that is, when the
    /// product is ManageStockByAttributes AND AllowAddingOnlyExistingAttributeCombinations
    /// (ShoppingCartService.cs:496-517), or has a list of the combinations that can be ordered
    /// (IOrderableCombinationService). False for every other product, including products that have
    /// combinations: there the combination is information, not a gate.
```

### Change 9: The exchange form refuses a replacement that cannot be ordered

**File:** `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ReturnSubmissionLogic.cs`
**Depends on:** change 1.

It gives the message the form already has for a replacement that is not available.

**FIND** (lines 180–182)

```csharp
        }

        //the returned product itself: the customer already has it
```

**REPLACE WITH**

```csharp
        }

        var attributesXml = string.Empty;
        foreach (var mapping in mappings)
            if (line.ReplacementAttributes.TryGetValue(mapping.Id, out var chosenValueId))
                attributesXml = _productAttributeParser.AddProductAttribute(attributesXml, mapping, chosenValueId.ToString());

        if (!await _orderableCombinationService.CanBeOrderedAsync(product, attributesXml))
            return false;

        //the returned product itself: the customer already has it
```

**FIND** (lines 153–155)

```csharp
        if (line.ExchangeType == ExchangeType.Exact)
            return !line.ReplacementProductId.HasValue;

```

**REPLACE WITH**

```csharp
        if (line.ExchangeType == ExchangeType.Exact)
        {
            if (line.ReplacementProductId.HasValue)
                return false;

            var returnedProduct = await _productService.GetProductByIdAsync(orderItem.ProductId);

            return returnedProduct == null || await _orderableCombinationService.CanBeOrderedAsync(returnedProduct, orderItem.AttributesXml);
        }

```

**FIND** (lines 144–146)

```csharp
    /// returned line has none. An option that only shows such a text option (an "add a name" checkbox) is not chosen
    /// either: it is set when the text is carried, and the text option it shows applies only then.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// returned line has none. An option that only shows such a text option (an "add a name" checkbox) is not chosen
    /// either: it is set when the text is carried, and the text option it shows applies only then. The options chosen, or
    /// the returned item's own for an exact exchange, must be a choice that can still be ordered.
    /// </summary>
```

**FIND** (lines 104–105)

```csharp
        _cwFeatureService = cwFeatureService;
    }
```

**REPLACE WITH**

```csharp
        _cwFeatureService = cwFeatureService;
        _orderableCombinationService = orderableCombinationService;
        _productAttributeParser = productAttributeParser;
    }
```

**FIND** (lines 80–82)

```csharp
        IPackNameService packNameService,
        ICWFeatureService cwFeatureService)
    {
```

**REPLACE WITH**

```csharp
        IPackNameService packNameService,
        ICWFeatureService cwFeatureService,
        IOrderableCombinationService orderableCombinationService,
        IProductAttributeParser productAttributeParser)
    {
```

**FIND** (lines 54–55)

```csharp
    protected readonly ICWFeatureService _cwFeatureService;

```

**REPLACE WITH**

```csharp
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IOrderableCombinationService _orderableCombinationService;
    protected readonly IProductAttributeParser _productAttributeParser;

```

**FIND** (lines 9–10)

```csharp
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.Exchanges;
```

### Change 10: The customer's message

**File:** `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`
**Depends on:** nothing.

One new language resource.

**FIND** (lines 1768–1769)

```csharp
            ["Plugins.CW.Core.ShoppingCart.ItemNotFound"] = "This item is no longer in your cart. Please refresh the page.",

```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.ShoppingCart.ItemNotFound"] = "This item is no longer in your cart. Please refresh the page.",
            ["Plugins.CW.Core.ShoppingCart.OptionsNotAvailable"] = "This item is not available in the options you chose. Please choose others.",

```

### Change 11: The new version, which installs the message

**File:** `Plugins/Nop.Plugin.CW.Core/plugin.json`
**Depends on:** change 10.

**FIND** (lines 4–6)

```json
  "SystemName": "CW.Core",
  "Version": "2026_12_22_DATA_0.11",
  "SupportedVersions": [ "5.00" ],
```

**REPLACE WITH**

```json
  "SystemName": "CW.Core",
  "Version": "2026_12_28_DATA_0.12",
  "SupportedVersions": [ "5.00" ],
```

### Change 12: The sync keeps the list

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`
**Depends on:** change 1. Build CW.Core first, as `NopCommerce.sln` does: this plugin compiles against its DLL.

**FIND** (lines 1837–1840)

```csharp
            {
                await _odooLog.WarningAsync($"_____No nopCommerce mapping for Odoo attribute {odooAttrId}",
                    logEventId, entityType: "Attribute", odooEntityId: odooAttrId);
                continue;
```

**REPLACE WITH**

```csharp
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____No nopCommerce mapping for Odoo attribute {odooAttrId}",
                        logEventId, entityType: "Attribute", odooEntityId: odooAttrId);
                continue;
```

**FIND** (lines 1829–1832)

```csharp
            {
                await _odooLog.WarningAsync($"_____PTAV {ptavId} not found in template attribute values",
                    logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
```

**REPLACE WITH**

```csharp
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____PTAV {ptavId} not found in template attribute values",
                        logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
```

**FIND** (lines 1820–1823)

```csharp
            {
                await _odooLog.WarningAsync($"_____No nopCommerce value mapping for Odoo PTAV {ptavId}",
                    logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
```

**REPLACE WITH**

```csharp
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____No nopCommerce value mapping for Odoo PTAV {ptavId}",
                        logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
```

**FIND** (lines 1805–1807)

```csharp
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup)
    {
```

**REPLACE WITH**

```csharp
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup,
        bool logUnknownOptions)
    {
```

**FIND** (lines 1799–1801)

```csharp
    /// Each PTAV has an Attribute (e.g. Color) and a value name (e.g. Red).
    /// We look up the corresponding nopCommerce mapping ID and value ID.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// Each PTAV has an Attribute (e.g. Color) and a value name (e.g. Red).
    /// We look up the corresponding nopCommerce mapping ID and value ID. An option nop does not have, such as one hidden in
    /// Odoo, is left out, and logged when the variant is new.
    /// </summary>
```

**FIND** (lines 1740–1763)

```csharp
            await _odooLog.InformationAsync(
                $"_____{missing.Count} variant(s) of {product.Name} are no longer in Odoo ({string.Join(", ", missing.Select(c => c.Sku))}): their own price was removed, and they cost the product's price plus the extras of their options.",
                logEventId, entityType: "Product", nopEntityId: product.Id);
    }

    /// <summary>
    /// Finds the combination for an Odoo variant (product.product) among the product's combinations:
    /// by its Odoo link <c>ODOO_{id}</c>; else by the link the original sync wrote
    /// (<c>{parentSku}_ODOOVAR_{id}_{code}</c>), so its combinations are adopted rather than duplicated;
    /// else by the variant's code, on a combination not linked to another variant.
    /// </summary>
    private static ProductAttributeCombination FindExistingCombination(
        IList<ProductAttributeCombination> combinations, ProductVariantResponse variant)
    {
        var link = OdooLink(variant.Id);
        var legacyLink = $"_ODOOVAR_{variant.Id}_";

        return combinations.FirstOrDefault(c => string.Equals(c.ManufacturerPartNumber, link, StringComparison.Ordinal))
            ?? combinations.FirstOrDefault(c => c.ManufacturerPartNumber?.Contains(legacyLink, StringComparison.Ordinal) == true)
            ?? (string.IsNullOrWhiteSpace(variant.DefaultCode)
                ? null
                : combinations.FirstOrDefault(c =>
                    string.Equals(c.Sku, variant.DefaultCode, StringComparison.Ordinal) && !IsLinkedToAnotherVariant(c, link)));
    }
```

**REPLACE WITH**

```csharp
            await _odooLog.InformationAsync(
                $"_____{missing.Count} earlier combination(s) of {product.Name} ({string.Join(", ", missing.Select(c => c.Sku))}): their own price was removed.",
                logEventId, entityType: "Product", nopEntityId: product.Id);
    }

    /// <summary>
    /// Finds the combination to sell an Odoo variant (product.product) with: one with the variant's options, or one of the
    /// variant's own that has them and more. Of several, the first that has every option the product page asks for.
    /// </summary>
    /// <remarks>
    /// nop finds a line's combination by its options and takes the first. So the options count before the Odoo link: a size
    /// deleted in Odoo and created again takes over the combination of the old one. The options of a combination never change,
    /// because the lines, orders and returns that have it are found by them. A variant with new options in Odoo (a fit added to a
    /// shirt, a size renamed) gets a new combination, and the one it had stays with its link: an order not sent yet finds the
    /// variant by it. An option that Odoo no longer has, and nop still asks for, is why one with more options serves too.
    /// </remarks>
    /// <param name="combinations">The product's combinations that no variant of this run has yet</param>
    /// <param name="variant">The Odoo variant</param>
    /// <param name="attributesXml">The variant's options in nop</param>
    /// <param name="options">The options the customer chooses a variant by</param>
    private async Task<ProductAttributeCombination> FindExistingCombinationAsync(IList<ProductAttributeCombination> combinations,
        ProductVariantResponse variant, string attributesXml, IList<ProductAttributeMapping> options)
    {
        var variantOptions = await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml);
        var candidates = new List<ProductAttributeCombination>();

        foreach (var combination in combinations)
        {
            var hasVariantOptions = variantOptions.All(option => _productAttributeParser.ParseValues(attributesXml, option.Id).ToHashSet()
                .SetEquals(_productAttributeParser.ParseValues(combination.AttributesXml, option.Id)));

            if (hasVariantOptions && (IsCombinationOf(combination, variant)
                || (variantOptions.Count > 0 && !options.Any(option => variantOptions.All(own => own.Id != option.Id) && HasOption(combination, option)))))
                candidates.Add(combination);
        }

        return candidates.FirstOrDefault(combination => options.Where(option => option.IsRequired).All(option => HasOption(combination, option)))
            ?? candidates.FirstOrDefault();
    }

    /// <summary>
    /// Whether a combination was made for an Odoo variant: by its Odoo link <c>ODOO_{id}</c>, or the link the original sync wrote
    /// (<c>{parentSku}_ODOOVAR_{id}_{code}</c>), so its combinations are adopted rather than duplicated; else by the variant's
    /// code, on a combination not linked to another variant.
    /// </summary>
    private static bool IsCombinationOf(ProductAttributeCombination combination, ProductVariantResponse variant)
    {
        var link = OdooLink(variant.Id);

        return string.Equals(combination.ManufacturerPartNumber, link, StringComparison.Ordinal)
            || combination.ManufacturerPartNumber?.Contains($"_ODOOVAR_{variant.Id}_", StringComparison.Ordinal) == true
            || (!string.IsNullOrWhiteSpace(variant.DefaultCode)
                && string.Equals(combination.Sku, variant.DefaultCode, StringComparison.Ordinal)
                && !IsLinkedToAnotherVariant(combination, link));
    }
```

**FIND** (lines 1707–1717)

```csharp
        }

        await ClearPricesOfMissingVariantsAsync(logEventId, parentProduct, returnedIds);

        await _odooLog.InformationAsync($"_____Variant sync for {parentProduct.Name}: {synced} synced, {failed} failed",
            logEventId, entityType: "Product", nopEntityId: parentProduct.Id);

        return allSaved;
    }

    /// <summary>
```

**REPLACE WITH**

```csharp
        }

        var allCanBeOrdered = await RetireMissingVariantsAsync(logEventId, parentProduct, returnedIds, attributeMappingLookup.Values);

        await _odooLog.InformationAsync($"_____Variant sync for {parentProduct.Name}: {synced} synced, {failed} failed",
            logEventId, entityType: "Product", nopEntityId: parentProduct.Id);

        return allSaved && allCanBeOrdered;
    }

    /// <summary>
    /// The options a customer chooses a variant by. A checkbox is not one: a line finds its combination without the ones no
    /// combination is made of.
    /// </summary>
    private async Task<List<ProductAttributeMapping>> GetOptionsToChooseAsync(int productId) =>
        (await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(productId))
            .Where(mapping => mapping.ShouldHaveValues() && !mapping.IsNonCombinable() && mapping.AttributeControlType != AttributeControlType.Checkboxes)
            .ToList();

    /// <summary>
    /// Stops the sale of the choices Odoo did not return, such as an archived size. Their combinations stay, so that the orders
    /// and returns that have them still read correctly, but they can no longer be ordered and have no price of their own.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="returnedIds">The combinations of the variants Odoo returned</param>
    /// <param name="odooOptionIds">The product's options in nop that it has in Odoo</param>
    /// <returns>False when a variant cannot be ordered because nop has an option that Odoo does not have, or hides (logged). The
    /// product must then not be recorded as synced: an administrator deletes the option in nop, which Odoo does not notice, and
    /// the next run finishes the work.</returns>
    private async Task<bool> RetireMissingVariantsAsync(int logEventId, Product product, HashSet<int> returnedIds, ICollection<int> odooOptionIds)
    {
        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);

        // A product with no combination from Odoo is sold as nop sells it: its options, if it has any, are nop's own
        var hasOdooVariants = combinations.Any(combination => IsLinkedToAnotherVariant(combination, link: null));
        var orderable = combinations.Where(combination => returnedIds.Contains(combination.Id)).ToList();

        if (await _orderableCombinationService.SetOrderableCombinationsAsync(product, hasOdooVariants ? returnedIds : null) && hasOdooVariants)
        {
            // A variant whose options changed has its earlier combination too: that one is not named, because the variant is still sold
            var retired = combinations
                .Where(combination => !returnedIds.Contains(combination.Id)
                    && orderable.All(sold => sold.ManufacturerPartNumber != combination.ManufacturerPartNumber))
                .Select(combination => combination.Sku)
                .ToList();
            await _odooLog.InformationAsync(
                $"_____{returnedIds.Count} variant(s) of {product.Name} can be ordered" + (retired.Count > 0 ? $"; not in Odoo, so no longer: {string.Join(", ", retired)}." : "."),
                logEventId, entityType: "Product", nopEntityId: product.Id);
        }

        await ClearPricesOfMissingVariantsAsync(logEventId, product, returnedIds);

        if (!hasOdooVariants)
            return true;

        // A choice with an option its variant does not have matches no combination. A variant without options is the product
        // itself, whatever is chosen, unless another combination has the option
        var options = await GetOptionsToChooseAsync(product.Id);
        var unknownOptions = options
            .Where(option => !odooOptionIds.Contains(option.Id) && (orderable.Count == 0 || orderable.Any(combination => !HasOption(combination, option)
                && (options.Any(other => HasOption(combination, other)) || combinations.Any(other => HasOption(other, option))))))
            .ToList();
        if (unknownOptions.Count == 0)
            return true;

        var names = new List<string>();
        foreach (var option in unknownOptions)
            names.Add((await _productAttributeService.GetProductAttributeByIdAsync(option.ProductAttributeId))?.Name);

        var affected = orderable.Count(combination => unknownOptions.Any(option => !HasOption(combination, option)));
        await _odooLog.WarningAsync(
            $"_____{product.Name}: {(orderable.Count == 0 ? "it" : $"{affected} of its {orderable.Count} variant(s)")} cannot be ordered with {string.Join(", ", names)}, which the product does not have, or hides, in Odoo. Delete that option, and the combinations that use it, on the product's page in nop. The next sync does the rest.",
            logEventId, entityType: "Product", nopEntityId: product.Id);

        return false;
    }

    /// <summary>
    /// Whether a combination is made of an option.
    /// </summary>
    private bool HasOption(ProductAttributeCombination combination, ProductAttributeMapping option) =>
        _productAttributeParser.ParseValues(combination.AttributesXml, option.Id).Any();

    /// <summary>
```

**FIND** (lines 1664–1670)

```csharp
                }

                // Build AttributesXml from variant's attribute value IDs
                var attributesXml = await BuildAttributesXmlAsync(logEventId,
                    variant, templateAttrValues, attributeMappingLookup, attrValueLookup);

                if (string.IsNullOrEmpty(attributesXml) && variant.ProductTemplateAttributeValueIds?.Any() == true)
```

**REPLACE WITH**

```csharp
                }
                if (string.IsNullOrEmpty(attributesXml) && variant.ProductTemplateAttributeValueIds?.Any() == true)
```

**FIND** (lines 1652–1656)

```csharp
                var variantSku = GenerateVariantSku(variant, parentProduct.Sku);

                // Check if the combination already exists (by its Odoo link, see FindExistingCombination)
                var existingCombination = FindExistingCombination(existingCombinations, variant);
                if (existingCombination != null)
```

**REPLACE WITH**

```csharp
                var variantSku = GenerateVariantSku(variant, parentProduct.Sku);

                // Build AttributesXml from variant's attribute value IDs
                var isNew = !existingCombinations.Any(combination => IsCombinationOf(combination, variant));
                var attributesXml = await BuildAttributesXmlAsync(logEventId,
                    variant, templateAttrValues, attributeMappingLookup, attrValueLookup, logUnknownOptions: isNew);

                // Check if the combination already exists
                var existingCombination = await FindExistingCombinationAsync(
                    existingCombinations.Where(combination => !returnedIds.Contains(combination.Id)).ToList(), variant, attributesXml, options);
                if (existingCombination != null)
```

**FIND** (lines 1639–1640)

```csharp
        var existingCombinations = (await _productAttributeService.GetAllProductAttributeCombinationsAsync(parentProduct.Id)).ToList();

```

**REPLACE WITH**

```csharp
        var existingCombinations = (await _productAttributeService.GetAllProductAttributeCombinationsAsync(parentProduct.Id)).ToList();
        var options = await GetOptionsToChooseAsync(parentProduct.Id);

```

**FIND** (lines 1620–1625)

```csharp
    /// <summary>
    /// Creates or updates a combination for each Odoo variant, and clears the price of the ones Odoo did not return.
    /// </summary>
    /// <returns>False when a variant could not be saved, so that the product is synced again on the next run. A variant
    /// whose attributes have no match in nop does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductVariantsAsync(int logEventId,
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Creates or updates a combination for each Odoo variant, and stops the sale of the ones Odoo did not return.
    /// </summary>
    /// <returns>False when a variant could not be saved or cannot be ordered, so that the product is synced again on the next run.
    /// A variant whose attributes have no match in nop does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductVariantsAsync(int logEventId,
```

**FIND** (lines 1081–1085)

```csharp
                    && variantsSynced;
            }

            return true;
        }
```

**REPLACE WITH**

```csharp
                    && variantsSynced;
            }

            return await RetireMissingVariantsAsync(logEventId, nopProduct, [], attributeMappingLookup.Values);
        }
```

**FIND** (lines 978–981)

```csharp
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);
                await ClearPricesOfMissingVariantsAsync(logEventId, nopProduct, []);
                return true;
            }
```

**REPLACE WITH**

```csharp
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);
                return await RetireMissingVariantsAsync(logEventId, nopProduct, [], odooOptionIds: []);
            }
```

**FIND** (lines 963–966)

```csharp
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            await ClearPricesOfMissingVariantsAsync(logEventId, nopProduct, []);
            return true;
        }
```

**REPLACE WITH**

```csharp
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            return await RetireMissingVariantsAsync(logEventId, nopProduct, [], odooOptionIds: []);
        }
```

**FIND** (lines 684–692)

```csharp
    /// <summary>
    /// The change marker for an Odoo template: <c>estore_sync_revision|write_date|tax</c>. What bumps the
    /// revision is configured in Odoo and not guaranteed to cover every edit; write_date is maintained
    /// by the ORM on every write, so the pair only matches when neither has moved. A tax's rate, whether prices
    /// include it, and nop's own tax settings change without touching the product, so the tax is part of the marker.
    /// </summary>
    internal static string GetSyncMarker(OdooProductResponse odooProduct, OdooProductTax tax) =>
        $"{odooProduct.SyncRevision}|{odooProduct.WriteDate}|{tax.Marker}";

```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The change marker for an Odoo template: <c>estore_sync_revision|write_date|tax|variants</c>. What bumps the
    /// revision is configured in Odoo and not guaranteed to cover every edit; write_date is maintained
    /// by the ORM on every write, so the pair only matches when neither has moved. A tax's rate, whether prices
    /// include it, and nop's own tax settings change without touching the product, so the tax is part of the marker.
    /// Archiving a variant, or restoring one, does not touch the template either: the variants it has now are part of it too.
    /// </summary>
    internal static string GetSyncMarker(OdooProductResponse odooProduct, OdooProductTax tax)
    {
        // Odoo lists only the variants that are not archived. Their number and a short hash: a product can have hundreds
        var variantIds = (odooProduct.ProductVariantIds ?? []).Order().ToList();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(',', variantIds))))[..12];

        return $"{odooProduct.SyncRevision}|{odooProduct.WriteDate}|{tax.Marker}|{variantIds.Count} variants {hash}";
    }

```

**FIND** (lines 401–403)

```csharp
            {
                // Incremental: skip only when the revision, the write_date and the tax all match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
```

**REPLACE WITH**

```csharp
            {
                // Incremental: skip only when the revision, the write_date, the tax and the variants all match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
```

**FIND** (lines 161–162)

```csharp
        _productTaxService = productTaxService;
        _settings = settings;
```

**REPLACE WITH**

```csharp
        _productTaxService = productTaxService;
        _orderableCombinationService = orderableCombinationService;
        _settings = settings;
```

**FIND** (lines 142–143)

```csharp
        IOdooProductTaxService productTaxService,
        OdooSettings settings)
```

**REPLACE WITH**

```csharp
        IOdooProductTaxService productTaxService,
        IOrderableCombinationService orderableCombinationService,
        OdooSettings settings)
```

**FIND** (lines 107–109)

```csharp
    /// Generic-attribute key storing the product's last synced Odoo change marker
    /// (<c>estore_sync_revision|write_date|tax</c>, see <see cref="GetSyncMarker"/>).
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// Generic-attribute key storing the product's last synced Odoo change marker
    /// (<c>estore_sync_revision|write_date|tax|variants</c>, see <see cref="GetSyncMarker"/>).
    /// </summary>
```

**FIND** (lines 42–43)

```csharp
    private readonly IOdooProductTaxService _productTaxService;
    private readonly OdooSettings _settings;
```

**REPLACE WITH**

```csharp
    private readonly IOdooProductTaxService _productTaxService;
    private readonly IOrderableCombinationService _orderableCombinationService;
    private readonly OdooSettings _settings;
```

**FIND** (lines 7–8)

```csharp
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

### Change 13: The administrator sees why an approval was refused

**File:** `Plugins/Nop.Plugin.CW.Core/BusinessLogic/ExchangesLogic.cs`. **Seven blocks, bottom to top.** Depends on nothing. Found in the
dev-site run (T5); approved and applied 2026-12-28.

When the cart refuses the replacement of an exchange, the page of the return only said "Could not add approved exchanged items to the
customer's cart". The reason was only in nop's log. `RegisterApprovedExchangedItemsAsync` now returns the reasons instead of true or false,
and the page shows them under that message. This is wider than archived variants: it is the same for every reason the cart has. What
happens to the return, the cart and the credit note does not change.

**13a. FIND** (lines 642–644):

```csharp
        return true;

        async Task RollBackAsync()
```

**REPLACE WITH:**

```csharp
        return [];

        async Task RollBackAsync()
```

**13b. FIND** (lines 631–633):

```csharp
                await _logger.ErrorAsync($"Exchange approval: product {product.Id} was not found in the cart after adding it for return request {returnRequest.Id}");
                await RollBackAsync();
                return false;
```

**REPLACE WITH:**

```csharp
                await _logger.ErrorAsync($"Exchange approval: product {product.Id} was not found in the cart after adding it for return request {returnRequest.Id}");
                await RollBackAsync();
                return [$"Product {product.Id} was not found in the cart after adding it"];
```

**13c. FIND** (lines 610–612):

```csharp
                await _logger.ErrorAsync($"Exchange approval: could not add product {product.Id} to the cart for return request {returnRequest.Id}: {string.Join("; ", warnings)}");
                await RollBackAsync();
                return false;
```

**REPLACE WITH:**

```csharp
                await _logger.ErrorAsync($"Exchange approval: could not add product {product.Id} to the cart for return request {returnRequest.Id}: {string.Join("; ", warnings)}");
                await RollBackAsync();
                return warnings;
```

**13d. FIND** (lines 595–597):

```csharp
                await _logger.ErrorAsync($"Exchange approval: product {template.ProductId} for return request {returnRequest.Id} no longer exists");
                await RollBackAsync();
                return false;
```

**REPLACE WITH:**

```csharp
                await _logger.ErrorAsync($"Exchange approval: product {template.ProductId} for return request {returnRequest.Id} no longer exists");
                await RollBackAsync();
                return [$"Product {template.ProductId} no longer exists"];
```

**13e. FIND** (line 571):

```csharp
    protected virtual async Task<bool> RegisterApprovedExchangedItemsAsync(ReturnRequest returnRequest, ReturnRequestItem returnRequestItem)
```

**REPLACE WITH:**

```csharp
    /// <summary>
    /// Puts the replacement of an approved exchange in the customer's cart, all of it or nothing
    /// </summary>
    /// <param name="returnRequest">The approved return request</param>
    /// <param name="returnRequestItem">The approved line</param>
    /// <returns>Why the replacement could not be added; empty when it is in the cart</returns>
    protected virtual async Task<IList<string>> RegisterApprovedExchangedItemsAsync(ReturnRequest returnRequest, ReturnRequestItem returnRequestItem)
```

**13f. FIND** (line 475):

```csharp
                    result.AddError("Could not add approved exchanged items to the customer's cart");
```

**REPLACE WITH:**

```csharp
                    result.AddError("Could not add approved exchanged items to the customer's cart");
                    foreach (var reason in notAddedReasons)
                        result.AddError(reason);
```

**13g. FIND** (line 451):

```csharp
                if (await RegisterApprovedExchangedItemsAsync(returnRequest, returnRequestItem))
```

**REPLACE WITH:**

```csharp
                var notAddedReasons = await RegisterApprovedExchangedItemsAsync(returnRequest, returnRequestItem);

                if (notAddedReasons.Count == 0)
```

---

## 6. Tests

I add these to `Tests/CW.Tests` when the changes are applied:

- **New `OrderableCombinationServiceTests`** (9 cases): the rule itself, on nop's own option format.
- **New `OrderableOptionsCartTests`** (9 cases): the cart, the wishlist, an incomplete choice, an approved replacement and one being
  approved, an administrator who creates a combination.
- **New `BulkOrderGridOrderableTests`** (5): the dash, the size that disappears, the grid's cache, nothing left to order.
- **New `ProductSyncArchivedVariantTests`** (23): archived, restored and created again; options added, renamed and removed in Odoo; two
  variants that look the same in nop; nop's own options; a sync that fails half way; a product synced by the current version.
- **`ReturnSubmissionCheckTests`** gets 2 cases for the exchange form, **`OdooProductTaxTests`** 1 for the marker. The other sync
  tests expect the longer marker, and their test combinations now have options, as real ones do.

**Result on a copy of the repository with every change applied: 2,473 pass, 0 fail** (2,424 before, 49 new). While building it I also
broke the new code on purpose 32 times, one place at a time; 12 of those were on the final form of the sync and the cart. Each time at
least one test failed.

**Change 13:** a new `ExchangeApprovalReasonTests` (4 cases); the three for the reasons were seen failing before the change. With
it the whole suite passes on a copy of the repository, 2,477. A separate review of the change found no defect and asked for the fourth case, the
approval that works.

**Independent review of changes 1–12:** two, by the same reviewer. The first found that the sync could refuse or hold variants that Odoo still sells
when their options change. §2.3 and §2.4 are the answer, and the second review found it right. It also found a wrong warning, two log
lines that said the wrong thing, and wrong test totals. All are corrected, with a test for each of the first three. While correcting them
I found that a product whose options are all hidden in Odoo would have been refused; that is corrected and tested too. The reviewer
has not seen these last corrections.

### Test plan on the dev site

With the stand-in for Odoo, because the new staging is not here yet. You build, restart and sign in as the administrator; I do the rest.

**What the first sync will do there** (read from the database): the ten synced products have 278 combinations, and all of them stay on
sale. "Test Many Variants" has 23 colours and 11 sizes but only 231 of the 253 pairs, so 22 pairs stop being offered.

**Side effects:** the Odoo address on *Odoo › Settings* changes for the run and is put back. "Test Many Variants" (1056) and "Test Svg
Image" (1057) are put in store 1 and published for the run, then taken out and unpublished. "Test Many Variants" keeps a new option, "Fit",
and a second set of combinations, from T8. The cart and wishlist lines I add are removed. T5 leaves one rejected return on order 5057, whose
units can be returned again. T10 leaves one tier price on "Test Svg Image". No order is placed, and none is sent to Odoo.

| # | Step | Expected |
|---|---|---|
| T0 | After the restart: the version and the message. Product sync with nothing changed, twice | CW.Core 0.12. Ten products updated, nine lists written with 278 combinations in all, none for "Test Svg Image"; then ten skipped |
| T1 | Put Colour 1 in M and in L in the cart. Archive "Colour 1, L" in the stand-in **without** touching the product's date; sync | One product updated, nine skipped. The log names the variant. Its combination is still in nop, without its own price |
| T2 | Open the cart with both lines and try to check out: in nop's checkout as a customer without a packname, and in the packname checkout, up to *Confirm*, as one with a packname. Then remove the L line | The L line shows the message in both. nop's checkout does not open; the packname checkout refuses the order. Without the L line nop's checkout opens and the packname checkout shows no message (I stop there) |
| T3 | On the product page add: no size; Colour 1 in L; Colour 1 in M; Colour 1 in L to the wishlist | Asked for the size only; refused with the message; added; added |
| T4 | The bulk-ordering grid of the product, and "Colour 1, L" from the subsidy catalogue if a subsidy of the customer has a synced product (else I say it was not tested); then archive one size in every colour and sync | A dash for Colour 1 in L, and the catalogue refuses it; then that size has no column |
| T5 | As the customer of order 5057 (a navy M of Summit Jacket) ask for an exact exchange. Archive that variant; sync. Open the order in the admin and as the customer, press *Re-order*, and approve the exchange in the admin. Reject it, then ask for an exact exchange again and stop at the refusal | Both order pages read as before. The re-order does not add the item. The approval is refused, the page shows the message as the reason, and the form refuses the new exchange |
| T6 | Restore everything in Odoo; sync | All on sale again, with their own prices |
| T7 | Replace "Colour 1, L" by a new variant with the same options; sync | The same combination, now linked to the new variant, and it can be added to the cart |
| T8 | Add an option "Fit: Regular" to "Test Many Variants" in Odoo; sync. Then remove it; sync | The page asks for Fit, and a complete choice can be added. The old combinations are still there, with the same options and linked to the same variants, only without their own price, so an unsent order would find its variant. After Fit is removed in Odoo the same choice can still be added |
| T9 | Add "Test Svg Image" (no options) and a Summit Jacket with a print name to the cart; add an archived choice to an order in nop's admin | The first two are added; the third is refused with the message, and the order does not change |
| T10 | **For the manager's tier price request:** on "Test Svg Image" use *Add new tier price*, with store 1 chosen | It saves, and store 1 shows that price. This also settles item 4.16 of the open-items list, a popup that did not save on 4.9 |

**Result, 2026-12-28:** ten steps pass, one in part (T4).

- **T4:** the subsidy catalogue was not tested, because no subsidy has a synced product.
- **T5:** the approval was refused and nothing was changed, but the page did not show the reason. Change 13 is the answer.
  Run again with it the same day (return 4014): the page shows "This item is not available in the options you chose. Please choose others."
  under the general message. The return stays Pending, with no credit note, cart line or order. It was then rejected, and the variant restored.
- The plan first named order 5045 for T5. It has no shipment, so nothing on it can be returned. Order 5057 was used, and Summit Jacket for the print
  name in T9, because Summit Staff Polo is limited to its own department. Summit Jacket was in store 1 during the run.

**On the new staging:** archive one variant, sync, check that it is refused, restore it, sync.

---

## 7. Documents, when it closes

Odoo reference: O4, D5, §7 (P36 closed), §12.2 and a new section; the integration guide and the next-chat starter. `CLAUDE.md`: §13.4 (the
service, the cart and the parser rows), §13.1 (version) and the §3.2 row; `BulkOrdering_Design.md` (when the grid shows a dash);
`Exchanges_Returns_CreditNotes_Reference.md` (the replacement check). Items 2.3.1 and 4.16 of `Subsidy_PackName_Open_Items.md`
after T10. This spec then moves to `CWPlans/Deprecated/`.
