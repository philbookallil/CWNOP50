# An order must be for a packname — CW.Core spec

**Date:** 2026-12-22. **Tier 2.** **Status:** approved by Eduardo on 2026-12-22, §4 with yes. Applied the same day; dev-site run passed 16 of 17 steps (T9d in part). **Replaced the same day, before it was committed**, by `PlainOrderBranchDelivery_Spec.md`: this rule went further than what was asked. Only the move of waiting cart items stays (`PackName_Order_Shipments.md` §9.0b).

**Asked by:** P18 of the Odoo reference (§7). Approved by Eduardo on 2026-12-22: every store uses packnames, so instead
of fixing the delivery address of an order without a packname, a store with PackName on takes no such order.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH**: replace exactly the FIND lines (whole lines, at
the line numbers given) with the REPLACE lines. Line numbers are counted in the file as it stands when that block is
reached. When one file takes several blocks they are listed bottom to top, so no block moves the lines of the next. The
numbers are the apply order. Every file uses CRLF line endings and a UTF-8 byte-order mark.

---

## 1. What is asked

Odoo does not take an order without a packname that goes anywhere but its branch's own address, and the manager wants the
eStore to stop such an order before it is placed. Every store uses packnames, so the rule is simpler and stronger:
**while PackName is on for a store, an order must be for a packname.**

- A visitor who has not signed in reads "Please sign in to place your order."
- A signed-in customer without a packname reads "Your account isn't set up to order yet. Please contact the store."
- A customer with a packname sees no change. They can all still browse and add to the cart.
- A store with PackName off keeps nop's normal checkout.

**Not in this change:** the packname checkout and its address settings, the Odoo plugin (its hold stays as a safety net),
new settings, new tables.

---

## 2. Analysis

### 2.1 How an order without a packname is placed today

`PackNameCheckoutRedirectFilter` sends a customer with a selected packname to the packname checkout. Anyone else keeps
nop's cart page and nop's checkout, and can type any delivery address. The dev site has 18 such orders in store 1.

nop asks `IShoppingCartService.GetShoppingCartWarningsAsync` for the whole cart's messages in all of these places, and
refuses to go on when there is one:

| Where | nop code |
|---|---|
| The cart page, which shows them above the items | `ShoppingCartModelFactory.PrepareShoppingCartModelAsync` |
| The cart's *Checkout* button | `ShoppingCartController.StartCheckout` |
| The start of the checkout | `CheckoutController.Index` |
| Placement, whoever asks for it | `OrderProcessingService.PrepareAndValidateShoppingCartAndCheckoutAttributesAsync` |
| PayPal, before it creates a payment | `PayPalCommerceServiceManager` |

CW.Core already overrides that method (`ShoppingCartOverrideService`), so the rule goes there once.

### 2.2 What the check must leave alone

| Cart | Why it is left alone |
|---|---|
| A packname customer's cart with a packname line | `PlaceOrderAsync` hands it to the packname placement, which already refuses lines it cannot order |
| Exchange replacement lines only | When a customer still owes something for an exchange, the approved replacement goes into their cart (`ExchangesLogic.RegisterApprovedExchangedItemsAsync`). For an order placed without a packname, the replacement has none either. **Without this exemption the customer could never finish the exchange.** It covers the returned quantity only: a replacement line can be raised, and what is above that quantity is a purchase |
| A wishlist | nop runs the same check on it |
| The cart nop rebuilds from a placed order when an admin edits it (`UpdateOrderTotalsAsync`) | Its lines carry order line ids, so looking up their packnames would be meaningless. nop gives them no creation date, which is how they are recognised |

An exchange settled in full is placed directly from its own cart (`PlaceReturnOrderAsync`) and never reaches the check.

### 2.3 nop's other checkout pages

`CheckoutController.OnePageCheckout` and the multi-step pages do not run the check: a typed address opens them, and the
customer learns at the last step that the order is refused. The redirect filter already covers every action of that
controller, so it sends such a cart back to the cart page, where the message is. A POST is refused with 403, as for a
packname customer; nop's one-page checkout then goes to the cart page by itself (`Checkout.ajaxFailure`).

### 2.4 A gap the message opens

The message tells the customer to contact the store. The admin then gives them a packname, and there are two ways:

| How | What happens to the items already in the cart |
|---|---|
| Linking the customer to a branch, or *Generate PackNames* | They move into the new packname's cart (`InsertCustomerPackNameAsync`) |
| Creating the packname by hand (Manage Store, or the popup of the customer page), or linking the customer to an existing one | **Nothing.** The packname checkout shows only packname lines, so the customer has items that are counted but can be neither ordered nor removed |

Three such lines exist on the dev site now (cart lines 6046, 6070 and 6076, of two customers with a packname).

An exchange replacement waiting in the cart is worse off: today it is left out of the move in **both** cases, so a customer
who gets a packname before paying for it can no longer see or finish the exchange. Changes 4–8 close both: see §4.

---

## 3. Design

- **The rule** is one method, `GetPackNameRequiredWarningAsync(cart)`, on the cart service. It returns the message or
  null. The cart check adds the message to nop's; the filter asks the same method, so a page never turns a customer away
  without the cart page saying why.
- **Which message:** visitor → sign in; signed in without a packname → contact the store, also when the cart still holds
  lines of a packname that is no longer theirs; a customer who has a packname but whose cart holds only lines of none →
  the existing "Your cart holds items that cannot be ordered with your packname
  order. Remove them from the cart, then pay again."
- **The setting's hint** (*Enable PackNames*) says that every order must then be for a packname.
- **Approaches weighed:** the rule in the cart check (chosen: one place covers five); only blocking the checkout pages
  (misses PayPal); a setting per store (one more thing to forget, and every store uses packnames).

**Limits, all accepted:**

- An account without a packname, your admin account included, cannot place an order in a store with PackName on.
  Impersonate a customer, or give the account a packname.
- With a replacement **and** something new in the cart (another item, or a higher quantity of the replacement), a customer
  without a packname is refused until they take the new part out; the message does not say so.
- The flyout cart's *Checkout* button takes a visitor to nop's sign-in page, which still offers *Checkout as guest*. It
  leads back to the cart page and the message. Turning off nop's *Anonymous checkout allowed* removes the button.
- With *Anonymous checkout allowed* off, opening `/checkout` as a visitor goes to the sign-in page today; it will go to the
  cart page and its message instead. The message is plain text, without a link: nop encodes the cart's messages.
- **A packname created by hand gives the customer no address.** One created automatically copies the branch's. Without any
  address the packname checkout says "No billing address allocated" until the customer adds one under *My account ›
  Addresses*, or an admin adds it on the customer page. This is so today and is not changed here.
- The move of waiting items now runs from the packname's save event, and nop logs an error there instead of undoing the
  save. If a move fails, the packname exists and the next save of it repeats the move.
- A recurring payment of an order placed without a packname goes on being repeated: nop places it without a cart.

---

## 4. Question for Eduardo

**When a customer gets a packname, should everything waiting in their cart move into it, whoever creates the packname, and
exchange replacements included?**
*Recommended: yes (changes 4–8).* The new message sends customers down exactly this path, and without the move they end up
with items they can neither order nor remove. It runs whenever a packname with a customer is saved, so it also repairs the
three stuck dev-site lines the next time those packnames are saved. If you prefer no, leave out changes 4 to 8; the others
do not depend on them.

---

## 5. Changes

### Change 1 — The rule's contract

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs`
**Depends on:** nothing.

**FIND** (lines 121–124)

```csharp
    /// <summary>
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart. Exchange replacement
    /// lines are left alone.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Why a cart cannot be ordered because it is for no packname: while PackName is on for the store, every order is for
    /// a packname. Exchange replacements are exempt.
    /// </summary>
    /// <param name="cart">The cart; its lines belong to one customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the message for the customer, or null when the cart can be ordered
    /// </returns>
    Task<string> GetPackNameRequiredWarningAsync(IList<ShoppingCartItem> cart);

    /// <summary>
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart. Exchange replacement
    /// lines are left alone.
    /// </summary>
```

### Change 2 — The rule, in the cart check

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`
**Depends on:** 1, 9 (the texts).

**2.1 — FIND** (lines 1265–1267)

```csharp
    /// <summary>
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Why a cart cannot be ordered because it is for no packname, or null when it can
    /// </summary>
    /// <remarks>
    /// While PackName is on for the store, every order is for a packname. nop asks for the cart's warnings on its cart
    /// page, when its checkout starts, when it places an order and before PayPal takes a payment, so the rule holds on
    /// all of them. For a customer with a packname, a cart that holds a packname line is left to the packname placement,
    /// which refuses the lines it cannot order. An exchange replacement is exempt: the replacement for an order placed
    /// without a packname has none either, and its customer has to be able to check it out.
    /// </remarks>
    /// <param name="cart">The cart; its lines belong to one customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the message for the customer, or null when the cart can be ordered
    /// </returns>
    public virtual async Task<string> GetPackNameRequiredWarningAsync(IList<ShoppingCartItem> cart)
    {
        ArgumentNullException.ThrowIfNull(cart);

        var lines = cart.Where(item => item.ShoppingCartType == ShoppingCartType.ShoppingCart).ToList();

        if (lines.Count == 0 || !IsSavedCart(lines) || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName))
            return null;

        if (await HasOnlyExchangeReplacementsAsync(lines))
            return null;

        var customer = await _customerService.GetCustomerByIdAsync(lines[0].CustomerId);

        if (await _customerService.IsGuestAsync(customer))
            return await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.SignInToOrder");

        //asked before the lines: lines of a packname the customer no longer has are not theirs to order
        if (await _packNameContext.GetCurrentPackNameAsync(customer) == null)
            return await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.CustomerHasNoPackName");

        var itemIds = lines.Select(item => item.Id).ToList();

        if (await _packNameCartItemRepository.Table.AnyAsync(pnci => itemIds.Contains(pnci.ShoppingCartItemId)))
            return null;

        //every line was added before the customer had a packname, or while PackName was off
        return await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.PackNameCartHasOtherItems");
    }

    /// <summary>
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart
    /// </summary>
```

**2.2 — FIND** (line 617)

```csharp
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);
```

**REPLACE WITH**

```csharp
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);

        if (await GetPackNameRequiredWarningAsync(shoppingCart) is string packNameRequired)
            warnings.Add(packNameRequired);
```

**2.3 — FIND** (lines 601–604)

```csharp
    /// <summary>
    /// nop's whole-cart checks, with the line limit counted per packname, and without asking for an order PO number the
    /// customer may leave for the approver.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// nop's whole-cart checks, with the line limit counted per packname, without asking for an order PO number the
    /// customer may leave for the approver, and with the reason a cart for no packname cannot be ordered.
    /// </summary>
```

**2.4 — FIND** (lines 453–456)

```csharp
            warnings.Remove(string.Format(await _localizationService.GetResourceAsync("ShoppingCart.TextboxMinimumLength"), name, attribute.ValidationMinLength.Value));
    }

    #endregion
```

**REPLACE WITH**

```csharp
            warnings.Remove(string.Format(await _localizationService.GetResourceAsync("ShoppingCart.TextboxMinimumLength"), name, attribute.ValidationMinLength.Value));
    }

    /// <summary>
    /// Whether a cart is made of saved cart lines. nop checks one other cart: the one it rebuilds in memory from a placed
    /// order's lines when an admin edits the order. Its lines carry the ids of order lines and no creation date
    /// </summary>
    /// <param name="cart">The cart's lines</param>
    /// <returns>True when every line was read from a cart</returns>
    protected static bool IsSavedCart(IList<ShoppingCartItem> cart) => cart.All(item => item.CreatedOnUtc != default);

    /// <summary>
    /// Whether a cart holds approved exchange replacements and nothing else. A replacement line can be raised above what
    /// was returned, or share its row with the same product bought; what is above the returned quantity is a purchase
    /// </summary>
    /// <param name="cart">The cart's lines</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when every line is a replacement within the returned quantity
    /// </returns>
    protected virtual async Task<bool> HasOnlyExchangeReplacementsAsync(IList<ShoppingCartItem> cart)
    {
        foreach (var item in cart)
        {
            if (await GetReturnedCartItemFloorAsync(item.Id) is not int returnedQuantity || item.Quantity > returnedQuantity)
                return false;
        }

        return true;
    }

    #endregion
```

### Change 3 — nop's checkout pages send such a cart back to the cart page

**File:** `Plugins/Nop.Plugin.CW.Core/Filters/PackNameCheckoutRedirectFilter.cs`
**Depends on:** 1.

**3.1 — FIND** (lines 160–165)

```csharp
                        : new StatusCodeResult(StatusCodes.Status403Forbidden);

                    return;
                }
            }
        }
```

**REPLACE WITH**

```csharp
                        : new StatusCodeResult(StatusCodes.Status403Forbidden);

                    return;
                }

                //The cart page says why. nop's one-page checkout goes there itself when one of its posts is refused.
                if (isCheckout && await IsCartForNoPackNameAsync(customer))
                {
                    context.Result = IsGet(httpContext)
                        ? new RedirectToRouteResult(NopRouteNames.General.CART, null)
                        : new StatusCodeResult(StatusCodes.Status403Forbidden);

                    return;
                }
            }
        }
```

**3.2 — FIND** (line 152)

```csharp
                var packName = await _packNameContext.GetCurrentPackNameAsync(await _workContext.GetCurrentCustomerAsync());
```

**REPLACE WITH**

```csharp
                var customer = await _workContext.GetCurrentCustomerAsync();
                var packName = await _packNameContext.GetCurrentPackNameAsync(customer);
```

**3.3 — FIND** (lines 109–111)

```csharp
            ? orderId
            : null;
    }
```

**REPLACE WITH**

```csharp
            ? orderId
            : null;
    }

    /// <summary>
    /// Whether the customer's cart in the current store cannot be ordered because it is for no packname.
    /// </summary>
    private async Task<bool> IsCartForNoPackNameAsync(Customer customer)
    {
        var store = await _storeContext.GetCurrentStoreAsync();
        var cart = await _shoppingCartService.Value.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

        return await _shoppingCartService.Value.GetPackNameRequiredWarningAsync(cart) != null;
    }
```

**3.4 — FIND** (lines 72–73)

```csharp
        _cwOrderService = cwOrderService;
    }
```

**REPLACE WITH**

```csharp
        _cwOrderService = cwOrderService;
        _storeContext = storeContext;
        _shoppingCartService = shoppingCartService;
    }
```

**3.5 — FIND** (lines 66–68)

```csharp
        ICWFeatureService cwFeatureService,
        ICWOrderService cwOrderService)
    {
```

**REPLACE WITH**

```csharp
        ICWFeatureService cwFeatureService,
        ICWOrderService cwOrderService,
        IStoreContext storeContext,
        Lazy<IShoppingCartOverrideService> shoppingCartService)
    {
```

**3.6 — FIND** (line 57)

```csharp
    protected readonly ICWOrderService _cwOrderService;
```

**REPLACE WITH**

```csharp
    protected readonly ICWOrderService _cwOrderService;
    protected readonly IStoreContext _storeContext;

    //lazy: this filter is built for every request, and only nop's checkout pages read the cart here
    protected readonly Lazy<IShoppingCartOverrideService> _shoppingCartService;
```

**3.7 — FIND** (lines 46–48)

```csharp
/// This closes the REACHABILITY of nop's checkout. Making a mixed cart place correctly is separate
/// work; this filter makes it place nothing.
/// </para>
```

**REPLACE WITH**

```csharp
/// This closes the REACHABILITY of nop's checkout. Making a mixed cart place correctly is separate
/// work; this filter makes it place nothing.
/// </para>
/// <para>
/// <b>A customer without a packname keeps nop's cart, not its checkout.</b> A cart that is for no packname cannot
/// be ordered (<see cref="IShoppingCartOverrideService.GetPackNameRequiredWarningAsync"/>), so nop's checkout sends
/// it back to the cart page, which shows why, before the customer fills anything in. The placement refuses it as
/// well; this only says so earlier. An exchange replacement of an order without a packname is let through.
/// </para>
```

**3.8 — FIND** (lines 15–17)

```csharp
/// Global action filter that keeps a packname customer out of nop's own cart and checkout, and sends a
/// packname order's completed page to the packname one.
/// </summary>
```

**REPLACE WITH**

```csharp
/// Global action filter that keeps a packname customer out of nop's own cart and checkout, keeps a cart for no
/// packname out of nop's checkout, and sends a packname order's completed page to the packname one.
/// </summary>
```

**3.9 — FIND** (lines 4–5)

```csharp
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
```

**REPLACE WITH**

```csharp
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Http;
```

### Change 4 — Waiting cart lines: replacements move too, the contract

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs`
**Depends on:** 1 (line numbers). Only with a yes to §4.

**FIND** (lines 133–134)

```csharp
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart. Exchange replacement
    /// lines are left alone.
```

**REPLACE WITH**

```csharp
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart, exchange replacement
    /// lines included.
```

### Change 5 — Waiting cart lines: replacements move too

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`
**Depends on:** 2 (line numbers). Only with a yes to §4.

**5.1 — FIND** (lines 1362–1368)

```csharp
                          && !_packNameCartItemRepository.Table.Any(pnci => pnci.ShoppingCartItemId == sci.Id)
                          && !_returnRequestItemRepository.Table.Any(item => item.ShoppingCartItemId == sci.Id)
                    select sci.Id;

        var cartItemIds = await query.ToListAsync();

        if (cartItemIds.Count == 0)
```

**REPLACE WITH**

```csharp
                          && !_packNameCartItemRepository.Table.Any(pnci => pnci.ShoppingCartItemId == sci.Id)
                    select sci.Id;

        var cartItemIds = await query.ToListAsync();

        if (cartItemIds.Count == 0)
```

**5.2 — FIND** (lines 1345–1348)

```csharp
    /// Called when a customer gets their packname. From then on the packname checkout replaces nop's cart, and it shows
    /// only lines that belong to a packname: a line added before, by the guest who has just registered for instance,
    /// would be counted in the header with no page left to order it or remove it. Exchange replacement lines are left
    /// alone, the exchange owns them.
```

**REPLACE WITH**

```csharp
    /// Called whenever a customer's packname is saved. The packname checkout replaces nop's cart for its customer, and it
    /// shows only lines that belong to a packname: a line added before, by the guest who has just registered for instance,
    /// would be counted in the header with no page left to order it or remove it. A replacement waiting to be checked out
    /// goes with them, or its exchange could never be finished; the exchange finds the line by its id, not by its packname.
```

### Change 6 — Waiting cart lines: the provisioning contract

**File:** `Plugins/Nop.Plugin.CW.Core/Services/PackNames/IPackNameProvisioningService.cs`
**Depends on:** nothing. Only with a yes to §4.

**FIND** (line 121)

```csharp
    Task SetCustomerBranchesFromPackNameListAsync(PackNameList packNameList);
```

**REPLACE WITH**

```csharp
    Task SetCustomerBranchesFromPackNameListAsync(PackNameList packNameList);

    /// <summary>
    /// Puts what waits in a customer's cart, lines added before they had a packname, into their packname's cart: the
    /// packname checkout shows only lines that belong to a packname. Nothing changes for a deleted packname, one without a
    /// customer, or while the PackName feature is off for its store
    /// </summary>
    /// <param name="packName">The packname, as saved</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task AssignWaitingCartItemsAsync(PackName packName);
```

### Change 7 — Waiting cart lines: the move

**File:** `Plugins/Nop.Plugin.CW.Core/Services/PackNames/PackNameProvisioningService.cs`
**Depends on:** 6 and 8. Only with a yes to §4.

The direct call in `InsertCustomerPackNameAsync` goes: change 8 now does it for every packname, the ones created there included.

**7.1 — FIND** (lines 514–516)

```csharp
        foreach (var packName in await _packNameService.GetPackNamesByListIdAsync(packNameList.Id))
            await SetCustomerBranchFromPackNameAsync(packName);
    }
```

**REPLACE WITH**

```csharp
        foreach (var packName in await _packNameService.GetPackNamesByListIdAsync(packNameList.Id))
            await SetCustomerBranchFromPackNameAsync(packName);
    }

    public virtual async Task AssignWaitingCartItemsAsync(PackName packName)
    {
        ArgumentNullException.ThrowIfNull(packName);

        if (!packName.IsCustomer || packName.Deleted)
            return;

        var packNameList = await _packNameService.GetPackNameListByIdAsync(packName.PackNameListId);

        if (packNameList == null || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, packNameList.StoreId))
            return;

        var customer = await _customerService.GetCustomerByIdAsync(packName.CustomerId.Value);

        if (customer != null)
            await _shoppingCartService.AssignUnmappedCartItemsAsync(customer, packName.Id, packNameList.StoreId);
    }
```

**7.2 — FIND** (lines 202–204)

```csharp
            await _genericAttributeService.SaveAttributeAsync(customer, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, packName.Id);

        await _shoppingCartService.AssignUnmappedCartItemsAsync(customer, packName.Id, branch.StoreId);
```

**REPLACE WITH**

```csharp
            await _genericAttributeService.SaveAttributeAsync(customer, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, packName.Id);
```

**7.3 — FIND** (lines 188–192)

```csharp
    /// <summary>
    /// Inserts a packname built for the customer, gives it what was already in the customer's cart, records a packname
    /// created switched off as waiting for the customer's account (PackNameAccountActivationEventConsumer switches it on),
    /// and gives a customer without an address of their own a copy of the branch's
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Inserts a packname built for the customer, records a packname created switched off as waiting for the customer's
    /// account (PackNameAccountActivationEventConsumer switches it on), and gives a customer without an address of their
    /// own a copy of the branch's. What was already in the customer's cart goes to the packname as it is inserted
    /// (PackNameCustomerBranchEventConsumer)
    /// </summary>
```

### Change 8 — Waiting cart lines: on every save of a packname

**File:** `Plugins/Nop.Plugin.CW.Core/Services/PackNames/PackNameCustomerBranchEventConsumer.cs`
**Depends on:** 6 and 7. Only with a yes to §4.

**8.1 — FIND** (lines 53–55)

```csharp
    public async Task HandleEventAsync(EntityUpdatedEvent<PackName> eventMessage)
    {
        await _packNameProvisioningService.SetCustomerBranchFromPackNameAsync(eventMessage.Entity);
```

**REPLACE WITH**

```csharp
    public async Task HandleEventAsync(EntityUpdatedEvent<PackName> eventMessage)
    {
        await _packNameProvisioningService.SetCustomerBranchFromPackNameAsync(eventMessage.Entity);
        await _packNameProvisioningService.AssignWaitingCartItemsAsync(eventMessage.Entity);
```

**8.2 — FIND** (lines 43–45)

```csharp
    public async Task HandleEventAsync(EntityInsertedEvent<PackName> eventMessage)
    {
        await _packNameProvisioningService.SetCustomerBranchFromPackNameAsync(eventMessage.Entity);
```

**REPLACE WITH**

```csharp
    public async Task HandleEventAsync(EntityInsertedEvent<PackName> eventMessage)
    {
        await _packNameProvisioningService.SetCustomerBranchFromPackNameAsync(eventMessage.Entity);
        await _packNameProvisioningService.AssignWaitingCartItemsAsync(eventMessage.Entity);
```

**8.3 — FIND** (lines 10–11)

```csharp
/// of the packname's list
/// </summary>
```

**REPLACE WITH**

```csharp
/// of the packname's list. What the customer had in the cart before they had a packname goes to the packname's cart
/// </summary>
```

### Change 9 — The texts

**File:** `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`
**Depends on:** nothing. Installed by the update that change 10 triggers.

**9.1 — FIND** (line 1797)

```csharp
            ["Plugins.CW.Core.Order.PaymentAmountDiffers"] = "The amount approved for payment differs from the order total. No order was placed; please start the payment again.",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Order.SignInToOrder"] = "Please sign in to place your order.",
            ["Plugins.CW.Core.Order.CustomerHasNoPackName"] = "Your account isn't set up to order yet. Please contact the store.",
            ["Plugins.CW.Core.Order.PaymentAmountDiffers"] = "The amount approved for payment differs from the order total. No order was placed; please start the payment again.",
```

**9.2 — FIND** (line 1469)

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable.Hint"] = "Enable the PackName (employee) functionality for this store.",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable.Hint"] = "Enable the PackName (employee) functionality for this store. While it is on, every order must be for a packname: a customer without one, or a visitor who has not signed in, cannot place an order.",
```

### Change 10 — The plugin version

**File:** `Plugins/Nop.Plugin.CW.Core/plugin.json`
**Depends on:** nothing.

**FIND** (line 5)

```json
  "Version": "2026_12_22_DATA_0.9",
```

**REPLACE WITH**

```json
  "Version": "2026_12_22_DATA_0.10",
```

---

## 6. Unit tests (Claude applies them with the changes)

| File (`Tests/CW.Tests/Core/`) | Cases |
|---|---|
| `Services/Orders/PackNameRequiredCartTests.cs` (new) | The three messages; a packname line, with and without a packname of one's own; a wishlist, an empty cart, PackName off, the cart nop rebuilds from an order; a replacement alone, with another item, and raised above the returned quantity; the message in nop's own cart check |
| `Filters/PackNameCheckoutRedirectFilterTests.cs` | A GET goes back to the cart page and a POST gets 403; the cart page stays open; an orderable cart gets through; PackName off reads no cart |
| `Services/Orders/AssignUnmappedCartItemsTests.cs` | A waiting replacement moves too (it was pinned as left out) |
| `Services/PackNames/PackNameProvisioningServiceTests.cs`, `PackNameCustomerBranchEventConsumerTests.cs` | Waiting lines move for a created and a saved packname; not without a customer, for a deleted packname, or with PackName off |

**Tried on 2026-12-22** on copies outside the repository: CW.Core and the tests build with no errors, and all 2,254 unit tests pass (2,232 before, 22 new).

---

## 7. Test plan (dev site, store 1)

Eduardo builds, restarts and runs the plugin update (the version changes). **Side effects:** a few orders, two returns, a
packname for up to four test customers (switched off afterwards), *PackName* switched off and on for store 1. Existing cart lines
are not touched.

| # | Step | Expected |
|---|---|---|
| T1 | Visitor: add a product, open the cart | "Please sign in to place your order." above the items |
| T2 | Visitor: *Checkout* on the cart; then open `/checkout` and `/onepagecheckout` directly | The cart page with the message each time |
| T3 | A customer in a branch but without a packname: add a product, open the cart | "Your account isn't set up to order yet. Please contact the store." |
| T4 | T3's customer: post to `checkout/OpcSaveBilling` and `checkout/OpcConfirmOrder` | 403; no order |
| T5 | T3's customer has an address (add one first if not). Admin gives them a packname by hand; the customer opens the cart | The packname checkout with the item in it; the order can be placed |
| T6 | A packname customer orders at the packname checkout | As before, home and branch addresses included |
| T7 | A manager orders for two packnames | As before |
| T8 | An order placed without a packname: approve an exchange that leaves something to pay; its customer opens the cart | The replacement is there with no message, nop's checkout opens and the order is placed |
| T9 | Before T8's customer pays: add a new item, then remove it; raise the replacement's quantity, then put it back | The message each time something new is in the cart; gone when it is out |
| T9b | A second waiting replacement: give its customer a packname before they pay | The replacement is in the packname checkout and the order can be placed |
| T9c | A visitor with an item in the cart signs in as a packname customer | The item is in the packname checkout |
| T9d | A customer with an item in the cart is linked to a branch (packname created automatically); another by *Generate PackNames* | The items are in the new packnames' carts, as before this change |
| T10 | Admin edits a line of an order placed without a packname | No message about packnames |
| T11 | The admin's wishlist with a product in it | No message |
| T12 | PackName off for store 1, no restart: a customer without a packname orders | nop's checkout works, no message |
| T13 | PackName on again, no restart | T3's message is back for a cart without a packname |
| T14 | *Enable PackNames* hint on Manage Store › Store Settings | The new text |

PayPal is not set up on the dev site, so it is covered by nop's call to the same check, not by a run.

---

## 8. At closure (after Eduardo approves)

- `PackName_Order_Shipments.md` §9: the rule, and its row in the "what is checked" table.
- `Feature_Toggles_Reference.md` §1.5: the restriction PackName puts on the rest of the store, and its off case.
- `MultiStore_Management_Reference.md` §8i: the waiting cart also moves for a packname created by hand.
- `CLAUDE.md` §13.1, §13.4 and §3.2 (version and test count); `CWDocs/PackNames_Functional_Guide.md`: one paragraph.
- Odoo reference: P18 closed, §8.2; integration guide; manager questions item 7; `Odoo_Next_Chat_Starter.md`.
- This file moves to `CWPlans/Deprecated/`.
