# CW.Core — five open items (4.27, 4.25, 4.26, 4.21, 4.22)

**Date:** 2026-12-30. **State:** approved, applied and tested on the dev site (§12). **Version after it:** `2026_12_30_DATA_0.14` (three new texts; no table, setting, permission or template).

The items are in `Subsidy_PackName_Open_Items.md` §4. Each was reproduced with a failing test before its fix was written. The decisions on Q8 (when a return is allowed) and Q10 (finishing an exchange in another store) are not here: each gets its own spec.

## 1. What is wrong and what changes

| Item | Today | After |
|---|---|---|
| **4.27** GST too low | Subsidy pays first, so the order gives only the part of the subtotal discount that is left to pay. The GST is still reduced by the whole discount | The GST is worked out with the discount given |
| **4.25** Payment and attribute steps | Three refreshes of the packname checkout read the whole cart, lines of no packname included, which are not ordered | They read the packname lines, as the page load and the order do |
| **4.26** Permanent (GDPR) delete | The branch's staff count keeps counting the customer until the cache expires (60 minutes by default) | Cleared at once, as with the ordinary delete |
| **4.21** Admin top-ups | A subsidy or assignment that is switched off can be topped up | Refused with its reason, and not offered |
| **4.22** Saving a deleted group; long texts | A product group or subsidy deleted while its form was open is still saved. A text longer than its column is a server error | Refused with a message |

**4.27 in numbers.** Goods 100 + GST 10 = 110, a 50% discount (55), subsidy 80. What is left is 30, so the order gives 30 of the 55. The order charges 80 in all, and 80 holds **7.27** of GST. Today the order stores 5.00. The amount to pay is 0 before and after: **only the GST figure changes**.

## 2. Found while writing it

1. **Item 4.21 can be reached from the screen.** The open item says it takes a hand-made post. The panel lists every live assignment, also of a subsidy that is switched off, and offers *Change* there. So the panel and its product-group grid change too: both show "closed", with the reason as a tooltip.
2. **The subsidy save has the same gap as the product-group save** (4.22). Both are fixed.
3. ***Description* has the same problem as *Name*.** Its column takes 255 characters on both forms and nothing checked it. Added.
4. **The *Colour* field had no place for its error message**, so a refusal would have been silent. Added.
5. **For the customer's own branch, 4.26 clears a cached copy but the link itself stays**, as with the ordinary delete: `CORE_CustomerBranch` keeps its row. The visible effect is the staff count.

## 3. How the GST fix works

nop's tax provider asks for the subtotal of the cart, whose tax is already reduced by the whole discount. Correcting the tax afterwards would mean repeating nop's split by tax rate and its rounding. Instead, the discount itself is limited while nop works out the tax, so nop does the split and the rounding.

- **Why a scope and not a field.** `NopStartup` registers the calculation service under two interfaces, so the checkout and the tax provider hold two different objects in one request. A limit kept in a field would never reach the provider. The scope is the pattern of `SubsidyWordingScope` and `PackNameCatalogScope`. The tests use two objects for the same reason.
- **Only a discount that really was limited sets a limit.** The discount is stored rounded, and nop reduces the tax by the unrounded one. Limiting always would move the GST by a cent on some ordinary orders (goods 10.61 with 10% off: 0.96 instead of 0.95). The independent review found this; it is corrected and tested.
- **Where the limit is lifted.** *Free shipping over an amount* is decided on the subtotal after the whole discount; with the limit on, the tax could count shipping that is not charged. The calculation of the discount itself also needs the whole one, or a cent can be lost with two tax rates.
- **What does not change:** the amount to pay, the subsidy and store credit used, the discount shown, an order without a packname, an exchange's return order, and orders already placed (their stored GST stays).
- **While shipping cannot be rated yet** nothing is settled, so the discount is not limited: as today.
- **Other tax providers.** nop's *Fixed or by country/state/zip* provider and Avalara both read the discount through this service, so both follow it in the checkout. Only the first is tested.

## 4. Decision to confirm

**A subsidy that is switched off can no longer be topped up in the admin area, also when it is being prepared for a coming season.** My recommendation is to accept it: it is the storefront's rule and what the open item asks for, and a coming season is prepared with the subsidy active and future dates, which already keeps it closed until it opens and does take top-ups.

## 5. Features switched off

| Switch | Effect |
|---|---|
| PackName off | No packname is selected, so the tax is nop's and the packname checkout is closed |
| Subsidy off | Nothing is paid by subsidy. Store credit can still limit the discount, and the GST follows it. The admin subsidy pages are closed before the changed code |
| Credit notes off | Only subsidy can limit the discount |
| Bulk ordering, Exchanges, Approvals | Not read by any of this |

## 6. Changes

27 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. The limit a tax calculation carries to the tax provider

`Plugins/Nop.Plugin.CW.Core/Services/Orders/SubTotalDiscountLimitScope.cs`

**ADD A NEW FILE**

```csharp
namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Marks the window in which nop works out the tax of a packname cart, and carries the subtotal discount the order gives.
/// </summary>
/// <remarks>
/// <para>
/// Subsidy and store credit pay first, so the subtotal discount of a packname cart is limited to what is left to pay. The
/// tax provider knows nothing of that: it asks for the subtotal of the cart, whose tax is reduced by the whole discount.
/// Inside this window the subtotal is reduced by no more than the discount given.
/// </para>
/// <para>
/// <see cref="AsyncLocal{T}"/> rather than a field, because the calculation service is registered under two interfaces:
/// whoever asks for the tax and the tax provider hold two different objects in the same request.
/// </para>
/// <para>
/// <b>Begin it in the method whose callees must see it</b>, always with a <c>using</c>. An async method runs on a copy of
/// the caller's context, so a window opened inside an awaited helper is undone when that helper returns.
/// </para>
/// </remarks>
public static class SubTotalDiscountLimitScope
{
    private static readonly AsyncLocal<decimal?> _current = new();

    /// <summary>
    /// The most the subtotal discount may take off, excluding tax; null when it is not limited
    /// </summary>
    public static decimal? Current => _current.Value;

    /// <summary>
    /// Opens the window
    /// </summary>
    /// <param name="limitExclTax">The most the subtotal discount may take off, excluding tax; null for no limit</param>
    /// <returns>The window; dispose it to close it</returns>
    public static IDisposable Begin(decimal? limitExclTax)
    {
        var previous = _current.Value;
        _current.Value = limitExclTax;

        return new Scope(previous);
    }

    private sealed class Scope : IDisposable
    {
        private readonly decimal? _previous;

        public Scope(decimal? previous)
        {
            _previous = previous;
        }

        //restores rather than clears: a window without a limit is opened inside the one of the tax
        public void Dispose()
        {
            _current.Value = _previous;
        }
    }
}
```

### 2. The tax, the discount and free shipping (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderTotalCalculationOverrideService.cs`

**REPLACE**, lines 602â604

**FIND**

```csharp
        return await base.IsFreeShippingAsync(cart, subTotal);
    }

```

**WITH**

```csharp
        //free shipping over an amount is decided on the subtotal after the whole discount, also while the tax is worked
        //out: the shipping that is taxed is the shipping that is charged
        using var wholeDiscount = SubTotalDiscountLimitScope.Begin(null);

        return await base.IsFreeShippingAsync(cart, subTotal);
    }

    /// <summary>
    /// Gets tax
    /// </summary>
    /// <remarks>
    /// The tax of a packname cart is worked out with the subtotal discount the order gives. nop's subtotal takes the whole
    /// discount off, and where subsidy left less than that to pay, its tax is lower than the tax of what is charged.
    /// </remarks>
    /// <param name="cart">Shopping cart</param>
    /// <param name="usePaymentMethodAdditionalFee">A value indicating whether we should use payment method additional fee when calculating tax</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the tax total, Tax rates
    /// </returns>
    public override async Task<(decimal taxTotal, SortedDictionary<decimal, decimal> taxRates)> GetTaxTotalAsync(IList<ShoppingCartItem> cart, bool usePaymentMethodAdditionalFee = true)
    {
        ArgumentNullException.ThrowIfNull(cart);

        if (!await IsPackNameCartAsync(cart))
            return await base.GetTaxTotalAsync(cart, usePaymentMethodAdditionalFee);

        var (_, givenExclTax, _) = await GetAppliedSubTotalDiscountAsync(cart);
        var (wholeExclTax, _, _, _, _) = await GetShoppingCartSubTotalAsync(cart, false);

        //both figures are rounded, and nop reduces the tax by the unrounded discount: a limit is set only where the order
        //gives less, so that any other tax stays as nop works it out, to the cent
        using var discountGiven = SubTotalDiscountLimitScope.Begin(givenExclTax < wholeExclTax ? givenExclTax : null);

        return await base.GetTaxTotalAsync(cart, usePaymentMethodAdditionalFee);
    }

    /// <summary>
    /// Gets an order discount (applied to order subtotal)
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="orderSubTotal">Order subtotal</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the order discount, limited while the tax of a packname cart is worked out. Applied discounts
    /// </returns>
    protected override async Task<(decimal orderDiscount, List<Discount> appliedDiscounts)> GetOrderSubtotalDiscountAsync(Customer customer, decimal orderSubTotal)
    {
        var (orderDiscount, appliedDiscounts) = await base.GetOrderSubtotalDiscountAsync(customer, orderSubTotal);

        return (Math.Min(orderDiscount, SubTotalDiscountLimitScope.Current ?? orderDiscount), appliedDiscounts);
    }

```

### 3. The tax, the discount and free shipping (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderTotalCalculationOverrideService.cs`

**REPLACE**, line 367

**FIND**

```csharp
        var (discountInclTax, discountExclTax, appliedDiscounts, _, _, _, _, _) = await GetShoppingCartSubTotalsAsync(packNameCart.Cast<ShoppingCartItem>().ToList());
```

**WITH**

```csharp
        //the whole discount, also when a payment method's fee asks for the total while the tax is worked out
        using var wholeDiscount = SubTotalDiscountLimitScope.Begin(null);

        var (discountInclTax, discountExclTax, appliedDiscounts, _, _, _, _, _) = await GetShoppingCartSubTotalsAsync(packNameCart.Cast<ShoppingCartItem>().ToList());
```

### 4. The packname lines in the payment and attribute steps (1 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs`

**REPLACE**, lines 1048â1051

**FIND**

```csharp
        var store = await _storeContext.GetCurrentStoreAsync();
        var cart = await _shoppingCartService.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

        //save selected attributes
```

**WITH**

```csharp
        var store = await _storeContext.GetCurrentStoreAsync();
        var packNameCart = await _shoppingCartService.GetPackNameShoppingCartItemsAsync(customer, 0, store.Id);
        var cart = packNameCart.Cast<ShoppingCartItem>().ToList();

        //save selected attributes
```

### 5. The packname lines in the payment and attribute steps (2 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs`

**REPLACE**, lines 952â960

**FIND**

```csharp
            var cart = await _shoppingCartService.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

            if (!cart.Any())
                throw new Exception("Your cart is empty");

            if (await _customerService.IsGuestAsync(customer) && !_orderSettings.AnonymousCheckoutAllowed)
                throw new Exception("Anonymous checkout is not allowed");

            //payment method 
```

**WITH**

```csharp
            var packNameCart = await _shoppingCartService.GetPackNameShoppingCartItemsAsync(customer, 0, store.Id);
            var cart = packNameCart.Cast<ShoppingCartItem>().ToList();

            if (!cart.Any())
                throw new Exception("Your cart is empty");

            if (await _customerService.IsGuestAsync(customer) && !_orderSettings.AnonymousCheckoutAllowed)
                throw new Exception("Anonymous checkout is not allowed");

            //payment method 
```

### 6. The packname lines in the payment and attribute steps (3 of 3)

`Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs`

**REPLACE**, lines 909â911

**FIND**

```csharp
        var cart = await _shoppingCartService.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

        //Check whether payment workflow is required
```

**WITH**

```csharp
        var packNameCart = await _shoppingCartService.GetPackNameShoppingCartItemsAsync(customer, 0, store.Id);
        var cart = packNameCart.Cast<ShoppingCartItem>().ToList();

        //Check whether payment workflow is required
```

### 7. Both deletes clear the branch caches

`Plugins/Nop.Plugin.CW.Core/Services/Customers/Caching/CustomerCacheEventConsumer.cs`

**REPLACE THE WHOLE FILE**

```csharp
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Gdpr;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Services.Caching;
using Nop.Services.Events;

namespace Nop.Plugin.CW.Core.Services.Customers.Caching;

/// <summary>
/// Clears what the branches keep about a customer when the customer is deleted, by the ordinary delete or by the permanent
/// one (GDPR)
/// </summary>
/// <remarks>
/// The permanent delete saves the customer as deleted, so it publishes an updated event and
/// <see cref="CustomerPermanentlyDeleted"/>, never the deleted event the ordinary delete publishes.
/// </remarks>
public partial class CustomerCacheEventConsumer : CacheEventConsumer<Customer>, IConsumer<CustomerPermanentlyDeleted>
{
    #region Utilities

    /// <summary>
    /// Clears the staff counts of the branches and the customer's branch
    /// </summary>
    /// <param name="customerId">The deleted customer's identifier</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task ClearBranchCacheAsync(int customerId)
    {
        await RemoveByPrefixAsync(BranchServicesDefaults.BranchStaffCountPrefix);
        await RemoveAsync(BranchServicesDefaults.BranchByCustomerIdCacheKey, customerId);
    }

    /// <summary>
    /// Clear cache by entity event type
    /// </summary>
    /// <param name="entity">Entity</param>
    /// <param name="entityEventType">Entity event type</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected override async Task ClearCacheAsync(Customer entity, EntityEventType entityEventType)
    {
        if (entityEventType == EntityEventType.Delete)
            await ClearBranchCacheAsync(entity.Id);

        await base.ClearCacheAsync(entity, entityEventType);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Handles a customer being permanently deleted (GDPR)
    /// </summary>
    /// <param name="eventMessage">The event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task HandleEventAsync(CustomerPermanentlyDeleted eventMessage)
    {
        await ClearBranchCacheAsync(eventMessage.CustomerId);
    }

    #endregion
}
```

### 8. The refusals of the saves (1 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs`

**REPLACE**, lines 929â931

**FIND**

```csharp
        //Same window rule as the subsidy top-up above.
        if (!await _subsidyService.IsTopupPeriodOpenAsync(model.SubsidyPackNameId, subsidy))
            ModelState.AddModelError(string.Empty, await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"));
```

**WITH**

```csharp
        await CheckTopupAllowedAsync(model.SubsidyPackNameId, subsidy);
```

### 9. The refusals of the saves (2 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs`

**REPLACE**, lines 860â863

**FIND**

```csharp
        //A top-up outside the assignment's window would be stored and never counted: the credit
        //views only sum top-ups dated inside the period they report on.
        if (!await _subsidyService.IsTopupPeriodOpenAsync(model.SubsidyPackNameId, subsidy))
            ModelState.AddModelError(string.Empty, await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"));
```

**WITH**

```csharp
        await CheckTopupAllowedAsync(model.SubsidyPackNameId, subsidy);
```

### 10. The refusals of the saves (3 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs`

**REPLACE**, lines 380â383

**FIND**

```csharp
                if (subsidy.StoreId != model.StoreId)
                    return new ForbidResult();

                subsidy = model.ToEntity(subsidy);
```

**WITH**

```csharp
                if (subsidy.StoreId != model.StoreId)
                    return new ForbidResult();

                //deleted while the form was open, in another tab or by another administrator
                if (subsidy.Deleted)
                    return Json(new { success = false, message = await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Deleted") });

                subsidy = model.ToEntity(subsidy);
```

### 11. The refusals of the saves (4 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs`

**REPLACE**, lines 140â143

**FIND**

```csharp
                if (productGroup.StoreId != model.StoreId)
                    return new ForbidResult();

                productGroup = model.ToEntity(productGroup);
```

**WITH**

```csharp
                if (productGroup.StoreId != model.StoreId)
                    return new ForbidResult();

                //deleted while the form was open, in another tab or by another administrator
                if (productGroup.Deleted)
                    return Json(new { success = false, message = await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Deleted") });

                productGroup = model.ToEntity(productGroup);
```

### 12. The refusals of the saves (5 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs`

**REPLACE**, lines 63â68

**FIND**

```csharp
        _cwFeatureGuard = cwFeatureGuard;
        _storeMappingService = storeMappingService;
    }

    #endregion

```

**WITH**

```csharp
        _cwFeatureGuard = cwFeatureGuard;
        _storeMappingService = storeMappingService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Adds the reason to the model state when an assignment cannot be topped up now
    /// </summary>
    /// <param name="subsidyPackNameId">Subsidy - packname mapping identifier</param>
    /// <param name="subsidy">The assignment's subsidy</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task CheckTopupAllowedAsync(int subsidyPackNameId, Subsidy subsidy)
    {
        var subsidyPackName = await _subsidyService.GetSubsidyPackNameByIdAsync(subsidyPackNameId);

        if (!subsidy.Active || subsidyPackName?.Active != true)
        {
            ModelState.AddModelError(string.Empty, await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.Inactive"));
            return;
        }

        //A top-up outside the assignment's window would be stored and never counted: the credit
        //views only sum top-ups dated inside the period they report on.
        if (!await _subsidyService.IsTopupPeriodOpenAsync(subsidyPackNameId, subsidy))
            ModelState.AddModelError(string.Empty, await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"));
    }

    #endregion

```

### 13. The panel and its grid use the same test (1 of 4)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/SubsidyModelFactory.cs`

**REPLACE**, line 1112

**FIND**

```csharp
                    TopupOpen = topupOpen,
```

**WITH**

```csharp
                    TopupOpen = topupOpen,
                    TopupInactive = topupInactive,
```

### 14. The panel and its grid use the same test (2 of 4)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/SubsidyModelFactory.cs`

**REPLACE**, line 1088

**FIND**

```csharp
        var topupOpen = subsidy != null && await _subsidyService.IsTopupPeriodOpenAsync(subsidyPackName.Id, subsidy);
```

**WITH**

```csharp
        var topupInactive = subsidy?.Active != true || !subsidyPackName.Active;
        var topupOpen = !topupInactive && await _subsidyService.IsTopupPeriodOpenAsync(subsidyPackName.Id, subsidy);
```

### 15. The panel and its grid use the same test (3 of 4)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/SubsidyModelFactory.cs`

**REPLACE**, line 276

**FIND**

```csharp
                TopupOpen = packNameSubsidy.TopupOpen,
```

**WITH**

```csharp
                //the same test the topup save applies, so the panel never offers a topup the popup refuses
                TopupInactive = !packNameSubsidy.Active || !packNameSubsidy.AssignmentActive,
                TopupOpen = packNameSubsidy.TopupOpen && packNameSubsidy.Active && packNameSubsidy.AssignmentActive,
```

### 16. The panel and its grid use the same test (4 of 4)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/SubsidyModelFactory.cs`

**REPLACE**, lines 217â218

**FIND**

```csharp
    /// for the coming period, and the view offers the topup buttons while a topup can still be made (only a
    /// non-annual period that has ended closes them).
```

**WITH**

```csharp
    /// for the coming period, and the view offers the topup buttons while a topup can still be made (a non-annual
    /// period that has ended closes them, and so does a subsidy or an assignment that is switched off).
```

### 17. Why the top-up is closed

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Subsidies/PackNameSubsidyModel.cs`

**REPLACE**, lines 56â59

**FIND**

```csharp
    /// <summary>
    /// Whether a topup can be made now: in the period, before it opens and between two periods of an annual subsidy
    /// </summary>
    public bool TopupOpen { get; set; }
```

**WITH**

```csharp
    /// <summary>
    /// Whether a topup can be made now: the subsidy and the assignment are active, and the moment is in the period, before
    /// it opens or between two periods of an annual subsidy
    /// </summary>
    public bool TopupOpen { get; set; }

    /// <summary>
    /// Whether no topup can be made because the subsidy or the assignment is switched off
    /// </summary>
    public bool TopupInactive { get; set; }
```

### 18. Why the top-up is closed

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Subsidies/PackNameSubsidyProductGroupModel.cs`

**REPLACE**, lines 49â52

**FIND**

```csharp
    /// <summary>
    /// Whether a topup can be made now: in the period, before it opens and between two periods of an annual subsidy
    /// </summary>
    public bool TopupOpen { get; set; }
```

**WITH**

```csharp
    /// <summary>
    /// Whether a topup can be made now: the subsidy and the assignment are active, and the moment is in the period, before
    /// it opens or between two periods of an annual subsidy
    /// </summary>
    public bool TopupOpen { get; set; }

    /// <summary>
    /// Whether no topup can be made because the subsidy or the assignment is switched off
    /// </summary>
    public bool TopupInactive { get; set; }
```

### 19. The reason shown on the panel

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/_PackNameSubsidies.cshtml`

**REPLACE**, line 62

**FIND**

```cshtml
                                    <span class="text-muted" title="@T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed")">@T("Plugins.CW.Core.Admin.PackName.Subsidies.Subsidy.Topup.Closed")</span>
```

**WITH**

```cshtml
                                    <span class="text-muted" title="@(subsidy.TopupInactive ? T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.Inactive") : T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"))">@T("Plugins.CW.Core.Admin.PackName.Subsidies.Subsidy.Topup.Closed")</span>
```

### 20. The reason shown on the grid (1 of 3)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/PackNameSubsidies/Default.cshtml`

**REPLACE**, lines 44â48

**FIND**

```cshtml
            //No button once no topup can be made (a non-annual period that has ended), as on the money row.
            productGroupTopupEdit: function (data, type, row) {
                if (!row.TopupOpen) {
                    return $('<span class="text-muted"></span>').attr('title', closedHint).text(closedLabel).prop('outerHTML');
                }
```

**WITH**

```cshtml
            //No button once no topup can be made (a non-annual period that has ended, or a subsidy or assignment
            //that is switched off), as on the money row.
            productGroupTopupEdit: function (data, type, row) {
                if (!row.TopupOpen) {
                    return $('<span class="text-muted"></span>').attr('title', row.TopupInactive ? inactiveHint : closedHint).text(closedLabel).prop('outerHTML');
                }
```

### 21. The reason shown on the grid (2 of 3)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/PackNameSubsidies/Default.cshtml`

**REPLACE**, line 32

**FIND**

```cshtml
        var closedHint = $config.data('closedHint');
```

**WITH**

```cshtml
        var closedHint = $config.data('closedHint');
        var inactiveHint = $config.data('inactiveHint');
```

### 22. The reason shown on the grid (3 of 3)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/PackNameSubsidies/Default.cshtml`

**REPLACE**, line 17

**FIND**

```cshtml
     data-closed-hint="@T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed")"
```

**WITH**

```cshtml
     data-closed-hint="@T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed")"
     data-inactive-hint="@T("Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.Inactive")"
```

### 23. A refused colour says why

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/_ProductGroups.ProductGroupDetail.cshtml`

**REPLACE**, line 127

**FIND**

```cshtml
                                <nop-editor asp-for="Colour" html-attributes="@(new { id = "pg-colour-field" })" />
```

**WITH**

```cshtml
                                <nop-editor asp-for="Colour" html-attributes="@(new { id = "pg-colour-field" })" />
                                <span asp-validation-for="Colour"></span>
```

### 24. The lengths of the columns

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Validators/Subsidies/ProductGroupValidator.cs`

**REPLACE**, lines 8â12

**FIND**

```csharp
public partial class ProductGroupValidator : BaseNopValidator<ProductGroupModel>
{
    public ProductGroupValidator(ILocalizationService localizationService)
    {
        RuleFor(x => x.Name).NotEmpty().WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Field.Name.Required"));
```

**WITH**

```csharp
public partial class ProductGroupValidator : BaseNopValidator<ProductGroupModel>
{
    /// <summary>
    /// The longest colour a product group stores, the length of a hash and six digits. The form does not check the digits
    /// </summary>
    public const int MaximumColourLength = 7;

    public ProductGroupValidator(ILocalizationService localizationService)
    {
        RuleFor(x => x.Name).NotEmpty().WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Field.Name.Required"));
        RuleFor(x => x.Name).MaximumLength(SubsidyValidator.MaximumNameLength);
        RuleFor(x => x.Description).MaximumLength(SubsidyValidator.MaximumDescriptionLength);
        RuleFor(x => x.Colour).MaximumLength(MaximumColourLength);
```

### 25. The lengths of the columns

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Validators/Subsidies/SubsidyValidator.cs`

**REPLACE**, lines 8â12

**FIND**

```csharp
public partial class SubsidyValidator : BaseNopValidator<SubsidyModel>
{
    public SubsidyValidator(ILocalizationService localizationService)
    {
        RuleFor(x => x.Name).NotEmpty().WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Field.Name.Required"));
```

**WITH**

```csharp
public partial class SubsidyValidator : BaseNopValidator<SubsidyModel>
{
    /// <summary>
    /// The longest name a subsidy or a product group stores
    /// </summary>
    public const int MaximumNameLength = 100;

    /// <summary>
    /// The longest description a subsidy or a product group stores
    /// </summary>
    public const int MaximumDescriptionLength = 255;

    public SubsidyValidator(ILocalizationService localizationService)
    {
        RuleFor(x => x.Name).NotEmpty().WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Subsidies.Subsidy.Field.Name.Required"));
        RuleFor(x => x.Name).MaximumLength(MaximumNameLength);
        RuleFor(x => x.Description).MaximumLength(MaximumDescriptionLength);
```

### 26. Three texts

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1383

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"] = "This assignment's ordering period is closed, so it cannot be topped up.",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.PeriodClosed"] = "This assignment's ordering period is closed, so it cannot be topped up.",
            ["Plugins.CW.Core.Admin.Subsidies.Subsidy.Topup.Inactive"] = "This subsidy, or its assignment to the packname, is switched off, so it cannot be topped up.",
            ["Plugins.CW.Core.Admin.Subsidies.Subsidy.Deleted"] = "This subsidy has been deleted, so it cannot be saved. Reload the page.",
            ["Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Deleted"] = "This product group has been deleted, so it cannot be saved. Reload the page.",
```

### 27. The update installs the texts

`Plugins/Nop.Plugin.CW.Core/plugin.json`

**REPLACE**, line 5

**FIND**

```json
  "Version": "2026_12_28_DATA_0.13",
```

**WITH**

```json
  "Version": "2026_12_30_DATA_0.14",
```

## 7. What becomes dead

Nothing. The two period checks of changes 8 and 9 move into one helper (change 12).

## 8. Checked

- **Reproduced:** on the code as it is, 22 of the first 40 tests fail, each on the defect it describes.
- **With the changes:** the whole suite passes in one run in a copy of the repository, **2,711 tests** (2,661 before, 50 new). It includes the service registration and constructor cycle checks.
- **The safeguards are tested:** with the limit kept in a field, eight tests fail; without lifting it for free shipping, one; without lifting it for the discount, one.
- **Razor:** all CW.Core views compile in a throwaway project, the changed ones included.
- **The blocks of §6** were applied by a script to the copy that was tested: each FIND is in its file once, on whole lines, and bottom to top.
- **Independent review:** one real defect, the cent described in §3, corrected with two tests. Its other points are in this version: T3 and T4 made concrete, the Avalara sentence, the rounding used by the tests, the functional guide in §11. It applied the blocks itself and got the tested files; the correction and one comment were made after it.
- The local database did not start from my shell, so the 255 characters of *Description* come from how the column is declared, the same as the top-up *Reason* that is already limited to 255.

## 9. Tests (Claude adds them when the changes are applied)

| File in `Tests/CW.Tests/Core/` | Cases | What |
|---|---|---|
| `Services/Orders/PackNameTaxDiscountTests.cs` | 16 | The GST with no, partial and full subsidy, a discount that is not limited (to the cent), two tax rates, free shipping, a payment fee, a plain order, a return order |
| `Controllers/PackNameCheckoutCartTests.cs` | 4 | The three refreshes, and a cart with no packname line |
| `Services/Customers/CustomerCacheEventConsumerTests.cs` | 3 | Both deletes clear; an update does not |
| `Controllers/SubsidyControllerSaveTests.cs` | 11 | The refusals of both top-ups and both saves |
| `Factories/SubsidyTopupOpenTests.cs` | 8 | What the panel and the grid offer |
| `Validators/SubsidyNameLengthValidatorTests.cs` | 8 | The lengths |

## 10. Test plan on the dev site

Run by Claude after the build and restart, with one question for the whole run. **Side effects:** test orders are placed and stay; one tax rate, one discount, one checkout attribute, a store credit, the Check / Money Order setting, the Subsidy and PackName switches, one subsidy and one product group are created or changed for the run, then put back or switched off; one test customer is permanently deleted (T5, created for it).

| # | Step | Expected |
|---|---|---|
| T0 | The version on *Local plugins*; the three new texts | `2026_12_30_DATA_0.14`; the texts are there |
| T1 | GST 10% on a product, a 50% subtotal discount, a packname with subsidy for part of the goods. Open the packname checkout | GST equals one eleventh of the goods less the discount shown (no shipping GST in the setup) |
| T2 | Place that order. Customer order page, admin order page, invoice PDF | The same GST on all; the amount to pay equals the checkout's |
| T3 | The same cart with subsidy off for the store; with subsidy off and store credit for part of the goods; with no packname selected; with PackName off for the store | Whole discount, nop's GST; discount limited by the credit, and the GST follows; nop's GST; nop's checkout and GST |
| T4 | *Shippable product required* on Check / Money Order and on one checkout attribute. Packname lines that do not ship, and a line of no packname that does. Refresh the payment methods and change a checkout attribute | Neither the method nor the attribute is offered, as on the page load. Before the fix the refresh offers them |
| T5 | Note a branch's staff count, permanently delete a test customer of it, reload the branches grid | The count is one less at once |
| T6 | Switch a subsidy off, open the packname's subsidies panel | *Change* and the grid's *Edit* read "closed", with the new reason; a popup opened before refuses the save |
| T7 | Switch it on again and top up | Saved |
| T8 | Open a product group and a subsidy in two tabs, delete in one, save in the other | The message; nothing saved |
| T9 | Name of 101, description of 256, colour of 8 characters | A message at the field; nothing in the log |

## 11. Documents to update when it lands

- `Subsidy_PackName_Open_Items.md`: remove 4.21, 4.22, 4.25, 4.26, 4.27.
- `subsidy-system.md`: §7, the known limit *Tax when the subtotal discount is limited* goes and the rule is described; the paragraph on which top-ups the screens offer; "Names and colours have no length rule".
- `PackName_Order_Shipments.md` §9.0a: the refreshes no longer read the whole cart.
- `PackName_Deleted_Customer_Link.md` §1: the branch caches.
- `CWDocs/Subsidy_Functional_Guide.md` §2.5: a subsidy that is switched off takes no top-up.
- `CLAUDE.md`: §3.2 (CW.Core row), §13.1 (version), §13.4 (the tax).
- This file: to `Deprecated/` once the dev-site run passes.

## 12. Test run (2026-12-30, dev site, store 1, Brenda Lindgren impersonated)

| # | Result |
|---|---|
| T0 | Pass |
| T1 | Pass. Item 110.00 with GST 10%, 50% discount, subsidy 80: GST 7.27, discount given 30.00, to pay 0.00 |
| T2 | Pass. Order 6087: 7.27 at the checkout, on the customer page, the admin page and the invoice PDF |
| T3 | Pass. Subsidy off: discount 55, GST 5.00. Subsidy off with 80 of store credit: GST 7.27 (order 6088). A customer with no packname and PackName off: nop's cart, GST 5.00 |
| T4 | Pass. *Gift wrapping* already asks for a shippable product, so no attribute was created. Neither it nor Check / Money Order was offered |
| T5 | Pass. The staff count was cached at 1 and read 0 right after the delete |
| T6 | Pass. Panel and grid read "closed" with the new reason; both popups refuse the save |
| T7 | Pass |
| T8 | Pass, both |
| T9 | Pass; 100 and 255 characters are saved. Nothing in the log |

The log holds one 404 (an address the run typed wrongly) and one warning that existed before: the settlement of a plain cart whose shipping is not rated yet.

**Not planned:** GDPR was switched on for the delete and off again (its inactive-customers task is disabled). One product was created for the run. Customer 2043's cart line (1 × Lenovo IdeaCentre) was removed by mistake and added again.

**Left behind:** orders 6087 and 6088. Switched off: subsidy 1011, discount 1003, product 1058, packname 2051. Deleted: product group 1003, subsidy 1010, customer 6065. Every setting is as it was.
