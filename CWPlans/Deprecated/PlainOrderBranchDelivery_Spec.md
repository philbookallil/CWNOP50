# An order without a packname goes to the customer's branch — CW.Core and Odoo spec

**Date:** 2026-12-22. **Tier 2.** **Status:** approved and applied 2026-12-22, with the two fixes of §8; the dev-site run and its retest pass. **Closed 2026-12-22**; what stays true is in `PackName_Order_Shipments.md` §9.0b.

**Asked by:** P18 of the Odoo reference (§7), as the manager answered on 14 December. **Replaces** the wider rule of
`Deprecated/OrderNeedsPackName_Spec.md` ("while PackName is on, every order must be for a packname"), which went further
than what was asked. Eduardo decided on 2026-12-22: only what the manager asked, and a customer without a branch is
refused in the cart.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH** (replace exactly the FIND lines, whole lines, at
the line numbers given) or **ADD FILE** (a new file, whole). Line numbers are counted in the file as it stands today, with
the wider rule in it, when that block is reached. When one file takes several blocks they are listed bottom to top, so no
block moves the lines of the next. The numbers are the apply order. CW.Core's files use CRLF line endings and a UTF-8
byte-order mark; the Odoo plugin's files use LF and no mark.

---

## 1. What is asked

Odoo takes an order without a packname at the address of the customer's own branch, and at no other. The manager wants
the eStore to stop any other order before it is placed. So, **in a store linked to Odoo**:

| Who | What they get |
|---|---|
| A customer without a packname, in a branch | nop's checkout. The delivery step shows their branch's address, with nothing to choose or type. They can still collect in store, and still choose any billing address |
| A customer without a packname and without a branch | The cart says "Your account isn't set up to order yet. Please contact the store." and cannot be checked out |
| A visitor who has not signed in | The cart says "Please sign in to place your order." |
| A customer with an exchange replacement waiting | Can always check it out |
| A customer with a packname | No change |

**In every other store nothing changes:** nop's normal checkout, any address, with or without a packname.

**What goes away:** the refusal of orders because they have no packname, in every store, and the sentence about it in the
hint of *Enable PackNames*.

**What stays from the wider change:** items waiting in the cart move into a new packname's cart (approved on its own).

**Not in this change:** the packname checkout and its address settings, new settings, new tables, orders already placed.

---

## 2. Analysis

### 2.1 Where nop takes the delivery address from

nop ships an order to `Customer.ShippingAddressId`, one of the customer's own addresses, and copies it when the order is
placed. Shipping rates and tax are read from the same address. Its checkout sets it in these places:

| Where | How |
|---|---|
| `OpcSaveBilling`, `NewBillingAddress`, `SelectBillingAddress` | "Ship to the same address": the billing address becomes the delivery address |
| `OpcSaveShipping` | The address picked in the list, or a new one typed in the form |
| `SelectShippingAddress`, `NewShippingAddress` | The same on the multi-page checkout |
| `SaveEditShippingAddress`, `DeleteEditShippingAddress` | An edited address, or none |
| Payment methods that place the order from their own pages (PayPal) | Whatever the customer had last |

A test compares this list with nop's controller, so a method added by a nop upgrade is noticed.

### 2.2 Which address Odoo accepts

The branch sync keeps one address per branch in step with its Odoo contact and records it on the branch
(`Odoo.BranchAddressId`). The order send compares the order's address with that one (street, second line, city, postcode,
country). The same → the order goes as "deliver to the branch" (kind A). Different → kind E, which is held and never sent.
A branch can have other addresses in nop; Odoo does not know them, so the checkout must offer exactly the recorded one.

On the dev site all 11 branches of the three linked stores have a recorded address. The three head offices have no street
in Odoo; an order can still go there, since Odoo uses its own contact's address.

### 2.3 Where a cart is refused

nop asks `GetShoppingCartWarningsAsync` for the cart's messages on the cart page, when the checkout starts, at placement
and before PayPal takes a payment. The wider rule already uses it; the narrow one takes its place there.

---

## 3. Design

**CW.Core does not know about Odoo.** It defines a small contract, `IBranchDeliveryProvider`: is this store limited, and
which address does this branch have. The Odoo plugin implements it. Once the Odoo plugin is uninstalled and the site has
restarted, there is no provider and no store is limited. The packname panels of the admin area already work this way.

1. **The address** (`BranchDeliveryService`). The branch's address is copied into the customer's address book, with the
   customer's name and e-mail, and becomes their shipping address. The next time the same copy is used. If the branch
   moves, or the customer edits the copy, a new copy is made.
2. **The cart** (`GetBranchDeliveryWarningAsync`). The two messages of §1, in linked stores only. A cart that still holds
   lines of a packname the customer no longer has is refused too, with the second message.
3. **The checkout pages** (`BranchDeliveryCheckoutFilter`). Before every action of nop's checkout the branch's address is
   set, and an action that would save another one is given the branch's instead. A page left open, a script or a
   changed form cannot get another address in.
4. **What the customer sees** (`CheckoutOverrideModelFactory` and three views). The delivery step reads "Your order will
   be delivered to your branch:", the branch's name and its address, with nop's *Pickup in store* choice above it when
   the store offers it. "Ship to the same address" is not shown on the billing step, and a branch address that lacks something nop asks for
   (a street, a phone) is not reported there as the customer's mistake. nop's own views are not copied:
   CW's views take their place only in a request whose order goes to the branch.
5. **The placement** (`PlaceOrderAsync`). The address is set once more before the order is priced, for PayPal, whose own
   pages can set another one. When that changes the total the customer approved there (a different tax), the order is
   refused before any payment is taken, with the message the packname checkout already uses for this.
6. **The Odoo hold stays** as a safety net, with a text that says Odoo does not take such an order.

**What changed from the wider rule, file by file.** `PackNameCheckoutRedirectFilter` goes back to the committed version:
change 9 undoes what was added to it today. The cart check keeps its place, its exchange exemption and the sign-in text;
its condition and second message change. The resource key `…Order.CustomerHasNoPackName` is replaced by
`…Order.AccountHasNoBranch`; it was only ever installed on this dev site, and the restore of §6.2 removes its row.

---

## 4. Limits to know about

- **A linked store needs its branches synced.** A branch without a recorded Odoo address cannot take orders without a
  packname: its customers read "Your account isn't set up to order yet".
- **The copy shows in the customer's address book** (*My account › Addresses*) and stays there when the branch moves.
  Old copies are never used again for a delivery, but they can be picked as a billing address.
- **A customer without a valid e-mail** gets the branch's e-mail on the copy. If the branch has none either, nop refuses
  the order, as it does today for any address without one.
- **The branch's country must allow shipping** in nop, as for any address today.
- **These orders can still have another address and are held by the Odoo send, as today:** orders placed before this
  change; an order whose address an admin edits; an order whose branch moves, or whose customer changes branch, before
  it is sent; the next payment of a recurring order; an exchange replacement for a customer who is in no branch, or sent
  by the system to where the original order went.
- **A cart with nothing to ship** (a downloadable product) follows the same rule in the cart: Odoo needs the branch too.
- **nop's setting *Disable billing address step*** (off by default): a customer with no address of their own used to get
  the billing form; now they have the copy of the branch's address, so the step is skipped and the branch is billed.
- **PayPal is not tested** on the dev site; the placement is covered by unit tests. An order whose tax is different at the
  customer's PayPal address is refused each time: that customer has to pay from the checkout instead of the cart page.
  The shipping price is the one chosen before PayPal.

---

## 5. The changes

### Change 1 — The contract another plugin fills in

**File:** `Plugins/Nop.Plugin.CW.Core/Infrastructure/IBranchDeliveryProvider.cs`
**Depends on:** nothing.

**ADD FILE** (whole file)

```csharp
using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;

namespace Nop.Plugin.CW.Core.Infrastructure;

/// <summary>
/// Lets another plugin limit a store's orders without a packname to the customer's branch: the system the orders go to
/// takes them at the address it keeps for the branch, and nowhere else. Without a provider no store is limited
/// </summary>
public interface IBranchDeliveryProvider
{
    /// <summary>
    /// Whether the store's orders without a packname go only to the customer's branch
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the store is limited
    /// </returns>
    Task<bool> AppliesToStoreAsync(int storeId);

    /// <summary>
    /// The address of the branch those orders go to
    /// </summary>
    /// <param name="branch">A branch of a limited store</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address, or null when the branch has none the orders can go to
    /// </returns>
    Task<Address> GetBranchAddressAsync(Branch branch);
}
```

### Change 2 — Where such an order goes

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/BranchDelivery.cs`
**Depends on:** nothing.

**ADD FILE** (whole file)

```csharp
using Nop.Core.Domain.Common;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Where an order without a packname goes in a store that delivers those only to the customer's branch
/// </summary>
/// <param name="Address">The customer's own copy of the branch's address</param>
/// <param name="BranchName">The branch's name</param>
public record BranchDelivery(Address Address, string BranchName);
```

### Change 3 — Carrying it through one request

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/BranchDeliveryContext.cs`
**Depends on:** 2.

**ADD FILE** (whole file)

```csharp
namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Carries the branch delivery of nop's checkout through one request: BranchDeliveryCheckoutFilter sets it, the checkout
/// models and the view lookup read it. Scoped: one per request.
/// </summary>
public class BranchDeliveryContext
{
    /// <summary>Where the order goes; null when the customer chooses the address</summary>
    public BranchDelivery Delivery { get; set; }
}
```

### Change 4 — The delivery address: contract

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/IBranchDeliveryService.cs`
**Depends on:** 2.

**ADD FILE** (whole file)

```csharp
using Nop.Core.Domain.Customers;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The delivery address of orders without a packname in the stores that deliver them only to the customer's branch
/// </summary>
public interface IBranchDeliveryService
{
    /// <summary>
    /// Whether the store's orders without a packname go only to the customer's branch
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the store is limited
    /// </returns>
    Task<bool> IsLimitedAsync(int storeId);

    /// <summary>
    /// Whether the customer has a branch of the store that orders can go to. Asked of a limited store
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when there is one
    /// </returns>
    Task<bool> HasBranchAddressAsync(Customer customer, int storeId);

    /// <summary>
    /// Makes the branch's address the customer's shipping address, adding the customer's own copy of it when they have none
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the delivery, or null, with nothing changed, when the store is not limited or the customer
    /// has no branch of it that orders can go to
    /// </returns>
    Task<BranchDelivery> SetDeliveryAddressAsync(Customer customer, int storeId);
}
```

### Change 5 — The delivery address

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/BranchDeliveryService.cs`
**Depends on:** 1, 2 and 4.

**ADD FILE** (whole file)

```csharp
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Services.Common;
using Nop.Services.Customers;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The delivery address of orders without a packname in the stores that deliver them only to the customer's branch
/// </summary>
/// <remarks>
/// nop ships an order to one of the customer's own addresses, and reads shipping rates and tax from it, so the branch's
/// address reaches the order as a copy in the customer's address book. The copy is compared with the branch's address
/// each time: when the branch's address changes, or the customer edits the copy, a new one is made.
/// </remarks>
public class BranchDeliveryService : IBranchDeliveryService
{
    #region Fields

    protected readonly AddressSettings _addressSettings;
    protected readonly IAddressService _addressService;
    protected readonly IBranchService _branchService;
    protected readonly ICustomerService _customerService;
    protected readonly IEnumerable<IBranchDeliveryProvider> _providers;

    #endregion

    #region Ctor

    public BranchDeliveryService(AddressSettings addressSettings,
        IAddressService addressService,
        IBranchService branchService,
        ICustomerService customerService,
        IEnumerable<IBranchDeliveryProvider> providers)
    {
        _addressSettings = addressSettings;
        _addressService = addressService;
        _branchService = branchService;
        _customerService = customerService;
        _providers = providers;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The provider that limits the store, or null
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the provider
    /// </returns>
    protected virtual async Task<IBranchDeliveryProvider> GetProviderAsync(int storeId)
    {
        foreach (var provider in _providers)
        {
            if (await provider.AppliesToStoreAsync(storeId))
                return provider;
        }

        return null;
    }

    /// <summary>
    /// The customer's branch and its address, both null when the store is not limited, the customer has no branch of the
    /// store, or orders cannot go to that branch
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the branch and its address
    /// </returns>
    protected virtual async Task<(Branch branch, Address address)> GetBranchAddressAsync(Customer customer, int storeId)
    {
        if (await GetProviderAsync(storeId) is not { } provider)
            return (null, null);

        //a customer can order in another store than their branch's
        if (await _branchService.GetBranchByCustomerIdAsync(customer.Id) is not { } branch || branch.StoreId != storeId)
            return (null, null);

        return await provider.GetBranchAddressAsync(branch) is { } address ? (branch, address) : (null, null);
    }

    /// <summary>
    /// The branch's address with the customer's name and e-mail, not saved
    /// </summary>
    /// <param name="branchAddress">The branch's address</param>
    /// <param name="branch">The branch</param>
    /// <param name="customer">The customer</param>
    /// <returns>The copy</returns>
    protected virtual Address CopyForCustomer(Address branchAddress, Branch branch, Customer customer)
    {
        var copy = _addressService.CloneAddress(branchAddress);
        copy.FirstName = customer.FirstName;
        copy.LastName = customer.LastName;

        //a customer without an e-mail keeps the branch's: placement refuses an address without a valid one
        if (!string.IsNullOrWhiteSpace(customer.Email))
            copy.Email = customer.Email;

        copy.Company = _addressSettings.CompanyEnabled ? branch.Name : null;
        copy.CreatedOnUtc = DateTime.UtcNow;

        return copy;
    }

    #endregion

    #region Methods

    public virtual async Task<bool> IsLimitedAsync(int storeId) => await GetProviderAsync(storeId) != null;

    public virtual async Task<bool> HasBranchAddressAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        return (await GetBranchAddressAsync(customer, storeId)).address != null;
    }

    public virtual async Task<BranchDelivery> SetDeliveryAddressAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var (branch, branchAddress) = await GetBranchAddressAsync(customer, storeId);

        if (branchAddress == null)
            return null;

        var copy = CopyForCustomer(branchAddress, branch, customer);
        var ownAddresses = await _customerService.GetAddressesByCustomerIdAsync(customer.Id);

        var address = _addressService.FindAddress(ownAddresses.ToList(), copy.FirstName, copy.LastName, copy.PhoneNumber,
            copy.Email, copy.FaxNumber, copy.Company, copy.Address1, copy.Address2, copy.City, copy.County,
            copy.StateProvinceId, copy.ZipPostalCode, copy.CountryId, copy.CustomAttributes);

        if (address == null)
        {
            address = copy;
            await _addressService.InsertAddressAsync(address);
            await _customerService.InsertCustomerAddressAsync(customer, address);
        }

        if (customer.ShippingAddressId != address.Id)
        {
            customer.ShippingAddressId = address.Id;
            await _customerService.UpdateCustomerAsync(customer);
        }

        return new BranchDelivery(address, branch.Name);
    }

    #endregion
}
```

### Change 6 — The texts

**File:** `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`
**Depends on:** nothing. Installed by the update that change 19 triggers.

**6.1 — FIND** (lines 1797–1799)

```csharp
            ["Plugins.CW.Core.Order.SignInToOrder"] = "Please sign in to place your order.",
            ["Plugins.CW.Core.Order.CustomerHasNoPackName"] = "Your account isn't set up to order yet. Please contact the store.",
            ["Plugins.CW.Core.Order.PaymentAmountDiffers"] = "The amount approved for payment differs from the order total. No order was placed; please start the payment again.",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Order.SignInToOrder"] = "Please sign in to place your order.",
            ["Plugins.CW.Core.Order.AccountHasNoBranch"] = "Your account isn't set up to order yet. Please contact the store.",
            ["Plugins.CW.Core.Checkout.DeliveredToBranch"] = "Your order will be delivered to your branch:",
            ["Plugins.CW.Core.Order.PaymentAmountDiffers"] = "The amount approved for payment differs from the order total. No order was placed; please start the payment again.",
```

**6.2 — FIND** (lines 1467–1470)

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.UseStaffAsPackName.Generate"] = "Generate PackNames for all Customers",

            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable.Hint"] = "Enable the PackName (employee) functionality for this store. While it is on, every order must be for a packname: a customer without one, or a visitor who has not signed in, cannot place an order.",
            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable"] = "Enable PackNames",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.UseStaffAsPackName.Generate"] = "Generate PackNames for all Customers",

            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable.Hint"] = "Enable the PackName (employee) functionality for this store.",
            ["Plugins.CW.Core.Admin.MultiStores.Settings.PackNameEnable"] = "Enable PackNames",
```

### Change 7 — The cart check: contract

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/IShoppingCartOverrideService.cs`
**Depends on:** nothing.

**FIND** (lines 121–131)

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

```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Why a cart for no packname cannot be ordered in a store that delivers such orders only to the customer's branch:
    /// the customer has not signed in, or has no branch orders can go to. Exchange replacements are exempt.
    /// </summary>
    /// <param name="cart">The cart; its lines belong to one customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the message for the customer, or null when the cart can be ordered
    /// </returns>
    Task<string> GetBranchDeliveryWarningAsync(IList<ShoppingCartItem> cart);

```

### Change 8 — The cart check: today's wide rule becomes the narrow one

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`
**Depends on:** 4, 6 (the texts) and 7.

**8.1 — FIND** (lines 1296–1339)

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
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Why a cart for no packname cannot be ordered in a store that delivers such orders only to the customer's branch, or
    /// null when it can
    /// </summary>
    /// <remarks>
    /// nop asks for the cart's warnings on its cart page, when its checkout starts, when it places an order and before
    /// PayPal takes a payment, so the rule holds on all of them. A packname customer's cart with a packname line is left to
    /// the packname placement, which has its own delivery addresses. An exchange replacement is exempt: its customer has to
    /// be able to finish the exchange.
    /// </remarks>
    /// <param name="cart">The cart; its lines belong to one customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the message for the customer, or null when the cart can be ordered
    /// </returns>
    public virtual async Task<string> GetBranchDeliveryWarningAsync(IList<ShoppingCartItem> cart)
    {
        ArgumentNullException.ThrowIfNull(cart);

        var lines = cart.Where(item => item.ShoppingCartType == ShoppingCartType.ShoppingCart).ToList();

        if (lines.Count == 0 || !IsSavedCart(lines))
            return null;

        var store = await _storeContext.GetCurrentStoreAsync();

        if (!await _branchDeliveryService.IsLimitedAsync(store.Id))
            return null;

        if (await HasOnlyExchangeReplacementsAsync(lines))
            return null;

        var customer = await _customerService.GetCustomerByIdAsync(lines[0].CustomerId);

        if (await _customerService.IsGuestAsync(customer))
            return await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.SignInToOrder");

        var itemIds = lines.Select(item => item.Id).ToList();

        //lines of a packname the customer no longer has are not theirs to order, whatever their branch
        var canBeOrdered = await _cwFeatureService.IsEnabledAsync(CWFeature.PackName)
            && await _packNameCartItemRepository.Table.AnyAsync(pnci => itemIds.Contains(pnci.ShoppingCartItemId))
                ? await _packNameContext.GetCurrentPackNameAsync(customer) != null
                : await _branchDeliveryService.HasBranchAddressAsync(customer, store.Id);

        return canBeOrdered ? null : await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.AccountHasNoBranch");
    }
```

**8.2 — FIND** (lines 645–649)

```csharp
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);

        if (await GetPackNameRequiredWarningAsync(shoppingCart) is string packNameRequired)
            warnings.Add(packNameRequired);

```

**REPLACE WITH**

```csharp
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);

        if (await GetBranchDeliveryWarningAsync(shoppingCart) is string branchDeliveryWarning)
            warnings.Add(branchDeliveryWarning);

```

**8.3 — FIND** (lines 630–632)

```csharp
    /// nop's whole-cart checks, with the line limit counted per packname, without asking for an order PO number the
    /// customer may leave for the approver, and with the reason a cart for no packname cannot be ordered.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// nop's whole-cart checks, with the line limit counted per packname, without asking for an order PO number the
    /// customer may leave for the approver, and with the reason a cart cannot be delivered to the customer's branch.
    /// </summary>
```

**8.4 — FIND** (lines 160–161)

```csharp
        _orderPONumberService = orderPONumberService;
    }
```

**REPLACE WITH**

```csharp
        _orderPONumberService = orderPONumberService;
        _branchDeliveryService = branchDeliveryService;
    }
```

**8.5 — FIND** (lines 112–114)

```csharp
    Lazy<IExchangeService> exchangeService,
    IOrderPONumberService orderPONumberService) : base(catalogSettings,
        aclService,
```

**REPLACE WITH**

```csharp
    Lazy<IExchangeService> exchangeService,
    IOrderPONumberService orderPONumberService,
    IBranchDeliveryService branchDeliveryService) : base(catalogSettings,
        aclService,
```

**8.6 — FIND** (lines 61–62)

```csharp
    protected readonly IOrderPONumberService _orderPONumberService;

```

**REPLACE WITH**

```csharp
    protected readonly IOrderPONumberService _orderPONumberService;
    protected readonly IBranchDeliveryService _branchDeliveryService;

```

### Change 9 — The packname redirect goes back to the committed version

**File:** `Plugins/Nop.Plugin.CW.Core/Filters/PackNameCheckoutRedirectFilter.cs`
**Depends on:** 8 (the old check is gone).

**9.1 — FIND** (lines 178–203)

```csharp
            if (isCart || isCheckout)
            {
                var customer = await _workContext.GetCurrentCustomerAsync();
                var packName = await _packNameContext.GetCurrentPackNameAsync(customer);

                if (packName != null)
                {
                    //A redirect result posted back to an AJAX caller is rendered as markup and the
                    //customer sees nothing happen, so a POST is refused outright instead.
                    context.Result = IsGet(httpContext)
                        ? new RedirectToRouteResult("PackNameCheckout", null)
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
```

**REPLACE WITH**

```csharp
            if (isCart || isCheckout)
            {
                var packName = await _packNameContext.GetCurrentPackNameAsync(await _workContext.GetCurrentCustomerAsync());

                if (packName != null)
                {
                    //A redirect result posted back to an AJAX caller is rendered as markup and the
                    //customer sees nothing happen, so a POST is refused outright instead.
                    context.Result = IsGet(httpContext)
                        ? new RedirectToRouteResult("PackNameCheckout", null)
                        : new StatusCodeResult(StatusCodes.Status403Forbidden);

                    return;
                }
            }
```

**9.2 — FIND** (lines 127–141)

```csharp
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

    #endregion
```

**REPLACE WITH**

```csharp
            : null;
    }

    #endregion
```

**9.3 — FIND** (lines 51–90)

```csharp
/// </para>
/// <para>
/// <b>A customer without a packname keeps nop's cart, not its checkout.</b> A cart that is for no packname cannot
/// be ordered (<see cref="IShoppingCartOverrideService.GetPackNameRequiredWarningAsync"/>), so nop's checkout sends
/// it back to the cart page, which shows why, before the customer fills anything in. The placement refuses it as
/// well; this only says so earlier. An exchange replacement of an order without a packname is let through.
/// </para>
/// </remarks>
public class PackNameCheckoutRedirectFilter : CoreActionFilter, IAsyncActionFilter
{
    #region Fields

    protected readonly IWorkContext _workContext;
    protected readonly IPackNameContext _packNameContext;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly ICWOrderService _cwOrderService;
    protected readonly IStoreContext _storeContext;

    //lazy: this filter is built for every request, and only nop's checkout pages read the cart here
    protected readonly Lazy<IShoppingCartOverrideService> _shoppingCartService;

    #endregion

    #region Ctor

    public PackNameCheckoutRedirectFilter(
        IWorkContext workContext,
        IPackNameContext packNameContext,
        ICWFeatureService cwFeatureService,
        ICWOrderService cwOrderService,
        IStoreContext storeContext,
        Lazy<IShoppingCartOverrideService> shoppingCartService)
    {
        _workContext = workContext;
        _packNameContext = packNameContext;
        _cwFeatureService = cwFeatureService;
        _cwOrderService = cwOrderService;
        _storeContext = storeContext;
        _shoppingCartService = shoppingCartService;
    }
```

**REPLACE WITH**

```csharp
/// </para>
/// </remarks>
public class PackNameCheckoutRedirectFilter : CoreActionFilter, IAsyncActionFilter
{
    #region Fields

    protected readonly IWorkContext _workContext;
    protected readonly IPackNameContext _packNameContext;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly ICWOrderService _cwOrderService;

    #endregion

    #region Ctor

    public PackNameCheckoutRedirectFilter(
        IWorkContext workContext,
        IPackNameContext packNameContext,
        ICWFeatureService cwFeatureService,
        ICWOrderService cwOrderService)
    {
        _workContext = workContext;
        _packNameContext = packNameContext;
        _cwFeatureService = cwFeatureService;
        _cwOrderService = cwOrderService;
    }
```

**9.4 — FIND** (lines 1–20)

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Web.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Global action filter that keeps a packname customer out of nop's own cart and checkout, keeps a cart for no
/// packname out of nop's checkout, and sends a packname order's completed page to the packname one.
/// </summary>
```

**REPLACE WITH**

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Web.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Global action filter that keeps a packname customer out of nop's own cart and checkout, and sends a
/// packname order's completed page to the packname one.
/// </summary>
```

### Change 10 — nop's checkout pages keep the branch's address

**File:** `Plugins/Nop.Plugin.CW.Core/Filters/BranchDeliveryCheckoutFilter.cs`
**Depends on:** 3, 4 and 7.

**ADD FILE** (whole file)

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Primitives;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Web.Controllers;
using Nop.Web.Models.Checkout;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Keeps nop's checkout on the address of the customer's branch, in the stores that deliver orders without a packname only
/// there.
/// </summary>
/// <remarks>
/// <para>
/// nop's checkout lets the customer pick or type any delivery address, and reads shipping rates and tax from the one it
/// saved last. So the branch's address is made the customer's shipping address before <b>every</b> action of the checkout,
/// and an action that would save another one is given the branch's instead. The placement sets it once more
/// (<c>OrderProcessingOverrideService.PlaceOrderAsync</c>), for payment methods that place an order without these pages.
/// </para>
/// <para>
/// A cart that cannot be ordered (<see cref="IShoppingCartOverrideService.GetBranchDeliveryWarningAsync"/>) goes back to
/// the cart page, which says why. A post of nop's one-page checkout is refused with 403 instead: its script then goes to
/// the cart page itself, where a redirect would show nothing.
/// </para>
/// <para>
/// Collecting the order in a store stays the customer's choice. A customer with a packname never gets here:
/// <see cref="PackNameCheckoutRedirectFilter"/> runs first and sends them to the packname checkout.
/// </para>
/// </remarks>
public class BranchDeliveryCheckoutFilter : CoreActionFilter, IAsyncActionFilter
{
    #region Fields

    /// <summary>
    /// The form field that says the customer collects the order, as nop's _PickupPoints view posts it
    /// </summary>
    public const string PickupField = "PickupInStore";

    /// <summary>
    /// The form field nop's one-page checkout reads the chosen delivery address from
    /// </summary>
    public const string AddressField = "shipping_address_id";

    protected readonly BranchDeliveryContext _branchDeliveryContext;

    //lazy: this filter is built for every request, and only nop's checkout pages use them
    protected readonly Lazy<IBranchDeliveryService> _branchDeliveryService;
    protected readonly Lazy<IShoppingCartOverrideService> _shoppingCartService;
    protected readonly IStoreContext _storeContext;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public BranchDeliveryCheckoutFilter(BranchDeliveryContext branchDeliveryContext,
        Lazy<IBranchDeliveryService> branchDeliveryService,
        Lazy<IShoppingCartOverrideService> shoppingCartService,
        IStoreContext storeContext,
        IWorkContext workContext)
    {
        _branchDeliveryContext = branchDeliveryContext;
        _branchDeliveryService = branchDeliveryService;
        _shoppingCartService = shoppingCartService;
        _storeContext = storeContext;
        _workContext = workContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The posted form with the delivery address replaced
    /// </summary>
    /// <param name="form">The form as posted</param>
    /// <param name="addressId">The address to deliver to</param>
    /// <returns>The form nop's action reads</returns>
    private static FormCollection WithDeliveryAddress(IFormCollection form, int addressId)
    {
        var fields = form.ToDictionary(field => field.Key, field => field.Value, StringComparer.OrdinalIgnoreCase);
        fields[AddressField] = new StringValues(addressId.ToString());

        return new FormCollection(fields, form.Files);
    }

    /// <summary>
    /// Whether the posted form says the customer collects the order, read as nop reads it
    /// </summary>
    private static bool IsPickup(IFormCollection form) =>
        bool.TryParse(form[PickupField].FirstOrDefault(), out var pickup) && pickup;

    /// <summary>
    /// Gives nop's action the branch's address wherever it would save another delivery address
    /// </summary>
    /// <param name="context">The action context</param>
    /// <param name="method">The name of nop's method</param>
    /// <param name="addressId">The customer's copy of the branch's address</param>
    private static void SetDeliveryAddress(ActionExecutingContext context, string method, int addressId)
    {
        var arguments = context.ActionArguments;

        //"ship to the same address" makes the billing address the delivery address
        foreach (var model in arguments.Values.OfType<CheckoutBillingAddressModel>())
            model.ShipToSameAddress = false;

        switch (method)
        {
            case nameof(CheckoutController.SelectBillingAddress):
                arguments["shipToSameAddress"] = false;
                break;

            case nameof(CheckoutController.SelectShippingAddress):
                arguments["addressId"] = addressId;
                break;

            case nameof(CheckoutController.OpcSaveShipping):
                if (arguments.TryGetValue("form", out var opcForm) && opcForm is IFormCollection posted)
                    arguments["form"] = WithDeliveryAddress(posted, addressId);
                break;

            //the page posts no new address: the customer either collects the order or goes on with the branch's address
            case nameof(CheckoutController.NewShippingAddress):
                if (!(arguments.TryGetValue("form", out var pageForm) && pageForm is IFormCollection page && IsPickup(page)))
                    context.Result = new RedirectToRouteResult(NopRouteNames.Standard.CHECKOUT_SELECT_SHIPPING_ADDRESS, new { addressid = addressId });
                break;

            //the page does not offer them; the first would price the order's shipping for the edited address
            case nameof(CheckoutController.SaveEditShippingAddress):
            case nameof(CheckoutController.DeleteEditShippingAddress):
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                break;
        }
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!IsController<CheckoutController>(context.Controller)
            || context.ActionDescriptor is not ControllerActionDescriptor actionDescriptor
            || actionDescriptor.MethodInfo.Name == nameof(CheckoutController.Completed))
        {
            await next();
            return;
        }

        var store = await _storeContext.GetCurrentStoreAsync();

        if (!await _branchDeliveryService.Value.IsLimitedAsync(store.Id))
        {
            await next();
            return;
        }

        var customer = await _workContext.GetCurrentCustomerAsync();
        var cart = await _shoppingCartService.Value.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, store.Id);

        if (cart.Count > 0)
        {
            if (await _shoppingCartService.Value.GetBranchDeliveryWarningAsync(cart) != null)
            {
                context.Result = IsGet(context.HttpContext) || !IsAjaxRequest(context.HttpContext)
                    ? new RedirectToRouteResult(NopRouteNames.General.CART, null)
                    : new StatusCodeResult(StatusCodes.Status403Forbidden);

                return;
            }

            //null for an exchange replacement whose customer is in no branch: it keeps nop's own address step
            _branchDeliveryContext.Delivery = await _branchDeliveryService.Value.SetDeliveryAddressAsync(customer, store.Id);

            if (_branchDeliveryContext.Delivery is { } delivery)
                SetDeliveryAddress(context, actionDescriptor.MethodInfo.Name, delivery.Address.Id);

            if (context.Result != null)
                return;
        }

        await next();
    }

    #endregion
}
```

### Change 11 — The placement sets the address too

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`
**Depends on:** 4.

**11.1 — FIND** (lines 1746–1747)

```csharp
            var cart = await _shoppingCartService.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, processPaymentRequest.StoreId);
            settleableTotal = (await _orderTotalCalculationService.QuoteCartSettlementAsync(cart)).SettleableAmount;
```

**REPLACE WITH**

```csharp
            var cart = await _shoppingCartService.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, processPaymentRequest.StoreId);

            //before the quote: tax is read from this address
            if (!await SetBranchDeliveryAddressAsync(customer, cart, processPaymentRequest.StoreId))
                return new PlaceOrderResult { Errors = [await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.PaymentAmountDiffers")] };

            settleableTotal = (await _orderTotalCalculationService.QuoteCartSettlementAsync(cart)).SettleableAmount;
```

**11.2 — FIND** (lines 1727–1728)

```csharp
    /// </para>
    /// </remarks>
```

**REPLACE WITH**

```csharp
    /// </para>
    /// <para>
    /// <b>A plain order goes to the customer's branch</b> in a store that delivers only there. nop's checkout pages have
    /// set that address already; a payment method that places the order from its own pages has passed none of them, so the
    /// order is refused when the branch's address changes the total the customer has approved there.
    /// </para>
    /// </remarks>
```

**11.3 — FIND** (lines 1662–1665)

```csharp
        return await PlacePackNameOrderAsync(processPaymentRequest);
    }

    /// <summary>
```

**REPLACE WITH**

```csharp
        return await PlacePackNameOrderAsync(processPaymentRequest);
    }

    /// <summary>
    /// Makes the customer's branch the delivery address of a plain order, in a store that delivers only there
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="cart">The customer's cart</param>
    /// <param name="storeId">The store of the order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains false when the order had another address and its total is not the same with the branch's:
    /// a payment may have been approved for the other total
    /// </returns>
    protected virtual async Task<bool> SetBranchDeliveryAddressAsync(Customer customer, IList<ShoppingCartItem> cart, int storeId)
    {
        if (!await _branchDeliveryService.IsLimitedAsync(storeId))
            return true;

        async Task<decimal?> getTotalAsync() =>
            (await _orderTotalCalculationService.GetShoppingCartTotalAsync(cart, usePaymentMethodAdditionalFee: false)).shoppingCartTotal;

        var addressIdBefore = customer.ShippingAddressId;
        var totalBefore = await getTotalAsync();

        await _branchDeliveryService.SetDeliveryAddressAsync(customer, storeId);

        return customer.ShippingAddressId == addressIdBefore || await getTotalAsync() == totalBefore;
    }

    /// <summary>
```

**11.4 — FIND** (lines 222–223)

```csharp
        _orderPONumberService = orderPONumberService;
    }
```

**REPLACE WITH**

```csharp
        _orderPONumberService = orderPONumberService;
        _branchDeliveryService = branchDeliveryService;
    }
```

**11.5 — FIND** (lines 152–154)

```csharp
        IRepository<OrderApproval> orderApprovalRepository,
        IOrderPONumberService orderPONumberService) : base(currencySettings,
            addressService,
```

**REPLACE WITH**

```csharp
        IRepository<OrderApproval> orderApprovalRepository,
        IOrderPONumberService orderPONumberService,
        IBranchDeliveryService branchDeliveryService) : base(currencySettings,
            addressService,
```

**11.6 — FIND** (lines 80–81)

```csharp
    protected readonly IOrderPONumberService _orderPONumberService;

```

**REPLACE WITH**

```csharp
    protected readonly IOrderPONumberService _orderPONumberService;
    protected readonly IBranchDeliveryService _branchDeliveryService;

```

### Change 12 — nop's checkout models offer only that address

**File:** `Plugins/Nop.Plugin.CW.Core/Factories/CheckoutOverrideModelFactory.cs`
**Depends on:** 3.

**ADD FILE** (whole file)

```csharp
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Security;
using Nop.Core.Domain.Shipping;
using Nop.Core.Domain.Tax;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Payments;
using Nop.Services.Shipping;
using Nop.Services.Shipping.Pickup;
using Nop.Services.Stores;
using Nop.Services.Tax;
using Nop.Web.Factories;
using Nop.Web.Models.Checkout;
using Nop.Web.Models.Common;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// nop's checkout models; where the order goes only to the customer's branch, without another address to choose
/// </summary>
public class CheckoutOverrideModelFactory : CheckoutModelFactory
{
    #region Fields

    /// <summary>
    /// The key of the branch's name in the custom properties of the delivery address model
    /// </summary>
    public const string BranchNameProperty = "CW.BranchName";

    protected readonly BranchDeliveryContext _branchDeliveryContext;

    #endregion

    #region Ctor

    public CheckoutOverrideModelFactory(AddressSettings addressSettings,
        CaptchaSettings captchaSettings,
        CommonSettings commonSettings,
        IAddressModelFactory addressModelFactory,
        IAddressService addressService,
        ICountryService countryService,
        ICurrencyService currencyService,
        ICustomerService customerService,
        IDateTimeHelper dateTimeHelper,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IOrderProcessingService orderProcessingService,
        IOrderTotalCalculationService orderTotalCalculationService,
        IPaymentPluginManager paymentPluginManager,
        IPaymentService paymentService,
        IPickupPluginManager pickupPluginManager,
        IPriceFormatter priceFormatter,
        IRewardPointService rewardPointService,
        IShippingPluginManager shippingPluginManager,
        IShippingService shippingService,
        IShoppingCartService shoppingCartService,
        IStateProvinceService stateProvinceService,
        IStoreContext storeContext,
        IStoreMappingService storeMappingService,
        ITaxService taxService,
        IWorkContext workContext,
        OrderSettings orderSettings,
        PaymentSettings paymentSettings,
        RewardPointsSettings rewardPointsSettings,
        ShippingSettings shippingSettings,
        TaxSettings taxSettings,
        BranchDeliveryContext branchDeliveryContext) : base(addressSettings,
            captchaSettings,
            commonSettings,
            addressModelFactory,
            addressService,
            countryService,
            currencyService,
            customerService,
            dateTimeHelper,
            genericAttributeService,
            localizationService,
            orderProcessingService,
            orderTotalCalculationService,
            paymentPluginManager,
            paymentService,
            pickupPluginManager,
            priceFormatter,
            rewardPointService,
            shippingPluginManager,
            shippingService,
            shoppingCartService,
            stateProvinceService,
            storeContext,
            storeMappingService,
            taxService,
            workContext,
            orderSettings,
            paymentSettings,
            rewardPointsSettings,
            shippingSettings,
            taxSettings)
    {
        _branchDeliveryContext = branchDeliveryContext;
    }

    #endregion

    #region Methods

    /// <summary>
    /// nop's billing address model, without "ship to the same address" when the order goes to the branch
    /// </summary>
    /// <param name="model">Billing address model</param>
    /// <param name="cart">Cart</param>
    /// <param name="selectedCountryId">Selected country identifier</param>
    /// <param name="prePopulateNewAddressWithCustomerFields">Pre populate new address with customer fields</param>
    /// <param name="overrideAttributesXml">Override attributes xml</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task PrepareBillingAddressModelAsync(CheckoutBillingAddressModel model, IList<ShoppingCartItem> cart,
        int? selectedCountryId = null,
        bool prePopulateNewAddressWithCustomerFields = false,
        string overrideAttributesXml = "")
    {
        await base.PrepareBillingAddressModelAsync(model, cart, selectedCountryId, prePopulateNewAddressWithCustomerFields, overrideAttributesXml);

        if (_branchDeliveryContext.Delivery is not { } delivery)
            return;

        model.ShipToSameAddressAllowed = false;
        model.ShipToSameAddress = false;

        //the customer did not type the branch's address, so what it lacks for billing is not theirs to correct
        foreach (var address in model.InvalidExistingAddresses.Where(address => address.Id == delivery.Address.Id).ToList())
            model.InvalidExistingAddresses.Remove(address);
    }

    /// <summary>
    /// nop's delivery address model; the branch's address is the only one when the order goes there
    /// </summary>
    /// <param name="model">Shipping address model</param>
    /// <param name="cart">Cart</param>
    /// <param name="selectedCountryId">Selected country identifier</param>
    /// <param name="prePopulateNewAddressWithCustomerFields">Pre populate new address with customer fields</param>
    /// <param name="overrideAttributesXml">Override attributes xml</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task PrepareShippingAddressModelAsync(CheckoutShippingAddressModel model, IList<ShoppingCartItem> cart,
        int? selectedCountryId = null, bool prePopulateNewAddressWithCustomerFields = false, string overrideAttributesXml = "")
    {
        await base.PrepareShippingAddressModelAsync(model, cart, selectedCountryId, prePopulateNewAddressWithCustomerFields, overrideAttributesXml);

        if (_branchDeliveryContext.Delivery is not { } delivery)
            return;

        var address = new AddressModel();
        await _addressModelFactory.PrepareAddressModelAsync(address,
            address: delivery.Address,
            excludeProperties: false,
            addressSettings: _addressSettings);

        model.ExistingAddresses = [address];
        model.InvalidExistingAddresses.Clear();
        model.CustomProperties[BranchNameProperty] = delivery.BranchName;
    }

    #endregion
}
```

### Change 13 — The delivery step: collecting, or the branch

**File:** `Plugins/Nop.Plugin.CW.Core/Views/BranchDelivery/_BranchDeliveryAddress.cshtml`
**Depends on:** 12.

**ADD FILE** (whole file)

```html
@model CheckoutShippingAddressModel
@using Nop.Plugin.CW.Core.Factories

@* The delivery step of a store that delivers only to the customer's branch: collecting the order, and the branch's address *@

@if (Model.DisplayPickupInStore && Model.PickupPointsModel?.AllowPickupInStore == true)
{
    @await Html.PartialAsync("_PickupPoints", Model.PickupPointsModel)
    <script asp-location="Footer">
        (function () {
            $(document)
                .off('checkout_toggle_pickup_in_store')
                .on('checkout_toggle_pickup_in_store', function (e) {
                    $('#shipping-addresses-form').toggle(!e.checked);
                });
        })();
    </script>
}
@if (Model.PickupPointsModel?.PickupInStoreOnly != true)
{
    var address = Model.ExistingAddresses.FirstOrDefault();
    <div class="shipping-addresses" id="shipping-addresses-form">
        <div class="section branch-delivery">
            <label>@T("Plugins.CW.Core.Checkout.DeliveredToBranch")</label>
            <ul class="address-box">
                <li class="name"><strong>@(Model.CustomProperties.TryGetValue(CheckoutOverrideModelFactory.BranchNameProperty, out var branchName) ? branchName : null)</strong></li>
                @if (!string.IsNullOrEmpty(address?.AddressLine))
                {
                    <li class="address1">@address.AddressLine</li>
                }
            </ul>
        </div>
    </div>
}
```

### Change 14 — The step on the one-page checkout

**File:** `Plugins/Nop.Plugin.CW.Core/Views/BranchDelivery/OpcShippingAddress.cshtml`
**Depends on:** 13.

**ADD FILE** (whole file)

```html
@model CheckoutShippingAddressModel

@* Takes the place of nop's view of this name while the order goes only to the customer's branch (ViewLocationExpander) *@

<div class="checkout-data">
    @await Component.InvokeAsync(typeof(WidgetViewComponent), new { widgetZone = PublicWidgetZones.OpCheckoutShippingAddressTop, additionalData = Model })
    @await Html.PartialAsync("_BranchDeliveryAddress", Model)
    @await Component.InvokeAsync(typeof(WidgetViewComponent), new { widgetZone = PublicWidgetZones.OpCheckoutShippingAddressBottom, additionalData = Model })
</div>
```

### Change 15 — The step on the multi-page checkout

**File:** `Plugins/Nop.Plugin.CW.Core/Views/BranchDelivery/ShippingAddress.cshtml`
**Depends on:** 13.

**ADD FILE** (whole file)

```html
@model CheckoutShippingAddressModel

@* Takes the place of nop's view of this name while the order goes only to the customer's branch (ViewLocationExpander) *@

@{
    Layout = "_ColumnsOne";

    //title
    NopHtml.AddTitleParts(T("PageTitle.Checkout").Text);
    //page class
    NopHtml.AppendPageCssClassParts("html-checkout-page");
    NopHtml.AppendPageCssClassParts("html-shipping-address-page");
}

<div class="page checkout-page shipping-address-page">
    @await Component.InvokeAsync(typeof(CheckoutProgressViewComponent), new { step = CheckoutProgressStep.Address })
    <div class="page-title">
        <h1>@T("Checkout.ShippingAddress")</h1>
    </div>
    <div class="page-body checkout-data">
        <form id="shipping-form" asp-route="@NopRouteNames.Standard.CHECKOUT_SHIPPING_ADDRESS" method="post">
            @await Component.InvokeAsync(typeof(WidgetViewComponent), new { widgetZone = PublicWidgetZones.CheckoutShippingAddressTop, additionalData = Model })
            @await Html.PartialAsync("_BranchDeliveryAddress", Model)
            @await Component.InvokeAsync(typeof(WidgetViewComponent), new { widgetZone = PublicWidgetZones.CheckoutShippingAddressBottom, additionalData = Model })
            <div class="buttons">
                <button type="submit" name="nextstep" class="button-1 new-address-next-step-button">@T("Checkout.NextButton")</button>
            </div>
        </form>
        <div class="section order-summary">
            <h2 class="title">@T("Checkout.OrderSummary")</h2>
            @await Component.InvokeAsync(typeof(OrderSummaryViewComponent))
        </div>
    </div>
</div>
```

### Change 16 — The three views are copied to the site

**File:** `Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj`
**Depends on:** 13 to 15.

**FIND** (lines 609–610)

```xml
    </None>
    <None Update="Views\Order\Details.cshtml">
```

**REPLACE WITH**

```xml
    </None>
    <None Update="Views\BranchDelivery\OpcShippingAddress.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Views\BranchDelivery\ShippingAddress.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Views\BranchDelivery\_BranchDeliveryAddress.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Views\Order\Details.cshtml">
```

### Change 17 — When those views replace nop's

**File:** `Plugins/Nop.Plugin.CW.Core/Infrastructure/ViewLocationExpander.cs`
**Depends on:** 3.

**FIND** (lines 1–32)

```csharp
using Microsoft.AspNetCore.Mvc.Razor;

namespace Nop.Plugin.CW.Core.Infrastructure;

/// <summary>
/// Puts CW.Core's view locations (<see cref="ViewsPathsRegistry"/>) ahead of every other location, the theme's and nop's
/// included, on the storefront and in the admin area alike
/// </summary>
/// <remarks>
/// nop asks for its views by name, so a CW view with the same name at one of these locations is the one that renders,
/// and a theme cannot replace it: the theme's locations come after CW's.
/// </remarks>
public class ViewLocationExpander : IViewLocationExpander
{
    /// <summary>
    /// The locations do not depend on the request, so nothing is added to the lookup's cache key
    /// </summary>
    /// <param name="context">View location expander context</param>
    public void PopulateValues(ViewLocationExpanderContext context)
    {
    }

    /// <summary>
    /// CW.Core's locations first, then every location already registered that is not one of them
    /// </summary>
    /// <param name="context">View location expander context</param>
    /// <param name="viewLocations">The locations registered before this expander runs</param>
    /// <returns>The locations in the order they are searched</returns>
    public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        return ViewsPathsRegistry.ViewsPaths.Concat(viewLocations.Where(location => !ViewsPathsRegistry.ViewsPaths.Contains(location)));
    }
```

**REPLACE WITH**

```csharp
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.DependencyInjection;
using Nop.Plugin.CW.Core.Services.Orders;

namespace Nop.Plugin.CW.Core.Infrastructure;

/// <summary>
/// Puts CW.Core's view locations (<see cref="ViewsPathsRegistry"/>) ahead of every other location, the theme's and nop's
/// included, on the storefront and in the admin area alike
/// </summary>
/// <remarks>
/// nop asks for its views by name, so a CW view with the same name at one of these locations is the one that renders,
/// and a theme cannot replace it: the theme's locations come after CW's. The views of <see cref="BranchDeliveryLocation"/>
/// replace nop's only in a checkout whose order goes to the customer's branch.
/// </remarks>
public class ViewLocationExpander : IViewLocationExpander
{
    private const string BranchDeliveryKey = "cw.branchdelivery";

    /// <summary>
    /// The delivery step of a checkout whose order goes only to the customer's branch
    /// </summary>
    public const string BranchDeliveryLocation = "~/Plugins/CW.Core/Views/BranchDelivery/{0}.cshtml";

    /// <summary>
    /// Adds the one thing the locations depend on to the lookup's cache key: whether this request is a checkout whose
    /// order goes only to the customer's branch
    /// </summary>
    /// <param name="context">View location expander context</param>
    public void PopulateValues(ViewLocationExpanderContext context)
    {
        if (context.ActionContext.HttpContext.RequestServices?.GetService<BranchDeliveryContext>()?.Delivery != null)
            context.Values[BranchDeliveryKey] = bool.TrueString;
    }

    /// <summary>
    /// CW.Core's locations first, then every location already registered that is not one of them
    /// </summary>
    /// <param name="context">View location expander context</param>
    /// <param name="viewLocations">The locations registered before this expander runs</param>
    /// <returns>The locations in the order they are searched</returns>
    public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        var locations = ViewsPathsRegistry.ViewsPaths.Concat(viewLocations.Where(location => !ViewsPathsRegistry.ViewsPaths.Contains(location)));

        return context.Values?.ContainsKey(BranchDeliveryKey) == true ? locations.Prepend(BranchDeliveryLocation) : locations;
    }
```

### Change 18 — Registrations

**File:** `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`
**Depends on:** 3, 5, 10 and 12.

**18.1 — FIND** (lines 243–244)

```csharp
            options.Filters.Add<SelfRegistrationFilter>(1);
        });
```

**REPLACE WITH**

```csharp
            options.Filters.Add<SelfRegistrationFilter>(1);

            //after PackNameCheckoutRedirectFilter, which takes the packname customers out of nop's checkout
            options.Filters.Add<BranchDeliveryCheckoutFilter>(2);
        });
```

**18.2 — FIND** (lines 204–205)

```csharp
        services.AddScoped<Web.Factories.IOrderModelFactory, Factories.OrderOverrideModelFactory>();
        services.AddScoped<Factories.ISubsidyCatalogModelFactory, Factories.SubsidyCatalogModelFactory>();
```

**REPLACE WITH**

```csharp
        services.AddScoped<Web.Factories.IOrderModelFactory, Factories.OrderOverrideModelFactory>();
        services.AddScoped<Web.Factories.ICheckoutModelFactory, Factories.CheckoutOverrideModelFactory>();
        services.AddScoped<Factories.ISubsidyCatalogModelFactory, Factories.SubsidyCatalogModelFactory>();
```

**18.3 — FIND** (lines 96–97)

```csharp
        services.AddScoped<IOrderPONumberService, OrderPONumberService>();
        services.AddScoped<ICWAddressService, CWAddressService>();
```

**REPLACE WITH**

```csharp
        services.AddScoped<IOrderPONumberService, OrderPONumberService>();

        //orders without a packname delivered only to the customer's branch; the context carries the delivery from the
        //filter to nop's checkout models and views
        services.AddScoped<IBranchDeliveryService, BranchDeliveryService>();
        services.AddScoped<BranchDeliveryContext>();

        services.AddScoped<ICWAddressService, CWAddressService>();
```

### Change 19 — The CW.Core version

**File:** `Plugins/Nop.Plugin.CW.Core/plugin.json`
**Depends on:** nothing.

**FIND** (lines 1–6)

```json
{
  "Group": "CW",
  "FriendlyName": "CW Core Plugin",
  "SystemName": "CW.Core",
  "Version": "2026_12_22_DATA_0.10",
  "SupportedVersions": [ "5.00" ],
```

**REPLACE WITH**

```json
{
  "Group": "CW",
  "FriendlyName": "CW Core Plugin",
  "SystemName": "CW.Core",
  "Version": "2026_12_22_DATA_0.11",
  "SupportedVersions": [ "5.00" ],
```

### Change 20 — Is a store linked to Odoo: contract

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooStoreMapService.cs`
**Depends on:** nothing.

**FIND** (lines 21–23)

```csharp
    Task<Dictionary<int, int>> GetNopStoreIdLookupAsync();

    /// <summary>Inserts or updates the mapping for an Odoo store id, recording the synced revision and write_date.</summary>
```

**REPLACE WITH**

```csharp
    Task<Dictionary<int, int>> GetNopStoreIdLookupAsync();

    /// <summary>Whether a nopCommerce store is mapped to an Odoo store.</summary>
    Task<bool> IsNopStoreMappedAsync(int nopStoreId);

    /// <summary>Inserts or updates the mapping for an Odoo store id, recording the synced revision and write_date.</summary>
```

### Change 21 — Is a store linked to Odoo

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooStoreMapService.cs`
**Depends on:** 20.

**FIND** (lines 29–32)

```csharp
        return mappings.ToDictionary(m => m.OdooStoreId, m => m.NopStoreId);
    }

    public async Task UpsertAsync(int odooStoreId, int nopStoreId, int revision, string writeDate)
```

**REPLACE WITH**

```csharp
        return mappings.ToDictionary(m => m.OdooStoreId, m => m.NopStoreId);
    }

    public async Task<bool> IsNopStoreMappedAsync(int nopStoreId)
    {
        return await _repository.Table.AnyAsync(m => m.NopStoreId == nopStoreId);
    }

    public async Task UpsertAsync(int odooStoreId, int nopStoreId, int revision, string writeDate)
```

### Change 22 — Odoo's answer: which stores, which address

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooBranchDeliveryProvider.cs`
**Depends on:** 1 and 20.

**ADD FILE** (whole file)

```csharp
using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Services.Common;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Limits the orders without a packname of every store linked to Odoo to the customer's branch: Odoo takes such an order
/// only at the address of the branch's own contact, the one the branch sync keeps in step.
/// </summary>
public class OdooBranchDeliveryProvider : IBranchDeliveryProvider
{
    private readonly IAddressService _addressService;
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IOdooStoreMapService _storeMapService;

    public OdooBranchDeliveryProvider(IAddressService addressService,
        IGenericAttributeService genericAttributeService,
        IOdooStoreMapService storeMapService)
    {
        _addressService = addressService;
        _genericAttributeService = genericAttributeService;
        _storeMapService = storeMapService;
    }

    /// <inheritdoc/>
    public async Task<bool> AppliesToStoreAsync(int storeId) =>
        await _storeMapService.IsNopStoreMappedAsync(storeId);

    /// <inheritdoc/>
    public async Task<Address> GetBranchAddressAsync(Branch branch)
    {
        ArgumentNullException.ThrowIfNull(branch);

        //a branch that is not linked to an Odoo contact cannot be named on an order
        if (!int.TryParse(branch.CardCode, out var contactId) || contactId <= 0)
            return null;

        var addressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);

        return addressId > 0 ? await _addressService.GetAddressByIdAsync(addressId) : null;
    }
}
```

### Change 23 — Registration

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/NopStartup.cs`
**Depends on:** 22.

**23.1 — FIND** (lines 35–37)

```csharp
        services.AddScoped<IStoreSyncService, StoreSyncService>();

        // Register department sync (reuses CW.Core department/role provisioning)
```

**REPLACE WITH**

```csharp
        services.AddScoped<IStoreSyncService, StoreSyncService>();

        // Orders without a packname of a store linked to Odoo go only to the customer's branch
        services.AddScoped<IBranchDeliveryProvider, OdooBranchDeliveryProvider>();

        // Register department sync (reuses CW.Core department/role provisioning)
```

**23.2 — FIND** (lines 4–5)

```csharp
using Nop.Core.Infrastructure;
using Nop.Plugin.Integration.Odoo.Factories;
```

**REPLACE WITH**

```csharp
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Plugin.Integration.Odoo.Factories;
```

### Change 24 — The hold says what is now known

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`
**Depends on:** 22 (named in the comment).

**24.1 — FIND** (lines 433–435)

```csharp
        if (kind == OdooOrderPayloadRules.KindCustomer)
            built.HoldReasons.Add("The order goes to the customer's own address (kind E), which Odoo has not confirmed it takes yet.");

```

**REPLACE WITH**

```csharp
        if (kind == OdooOrderPayloadRules.KindCustomer)
            built.HoldReasons.Add("The order goes to an address that is not its branch's (kind E), and Odoo takes an order without a packname only at the branch's address.");

```

**24.2 — FIND** (lines 405–408)

```csharp
    /// <summary>
    /// The one destination of a plain order: collected (P), its branch's own address (A), or the customer's own
    /// address (E), which waits until Odoo confirms it takes it.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The one destination of a plain order: collected (P), its branch's own address (A), or another address (E), which
    /// Odoo does not take. The checkout offers only the first two (<see cref="OdooBranchDeliveryProvider"/>); an order
    /// placed before the store was linked, or whose address or branch has changed since, can still have another.
    /// </summary>
```

### Change 25 — The Odoo plugin version

**File:** `Plugins/Nop.Plugin.Integration.Odoo/plugin.json`
**Depends on:** nothing.

**FIND** (lines 4–6)

```json
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_14_DATA_2.4",
  "SupportedVersions": [ "5.00" ],
```

**REPLACE WITH**

```json
  "SystemName": "Integration.Odoo",
  "Version": "2026_12_22_DATA_2.5",
  "SupportedVersions": [ "5.00" ],
```

---

## 6. Tests

### 6.1 Unit tests (written and passing on a trial copy, 2,306 in all)

| File | What it covers |
|---|---|
| `Core/Services/Orders/BranchDeliveryServiceTests.cs` (new) | The copy, its reuse, a moved branch, an edited copy, no e-mail; no provider, another store, no branch, a branch of another store, no address: nothing changes |
| `Core/Services/Orders/BranchDeliveryCartTests.cs` (takes the place of `PackNameRequiredCartTests.cs`) | The two messages; a customer with a branch; any other store; packname lines, with and without a packname of one's own; PackName off; replacements; wishlist, empty and rebuilt carts; nop's own cart check |
| `Core/Services/Orders/BranchDeliveryPlacementTests.cs` (new) | The address is set before the order is priced; a total that changes with it is refused; any other store |
| `Core/Filters/BranchDeliveryCheckoutFilterTests.cs` (new) | Every way another address could get in; refused carts; other stores; collecting; the completed and cart pages; nop's list of methods |
| `Core/Factories/CheckoutOverrideModelFactoryTests.cs` (new) | One delivery address, every billing address, an incomplete branch address, nop's models otherwise |
| `Integration.Odoo/OdooBranchDeliveryProviderTests.cs` (new) | Which stores, which address |
| `Core/Infrastructure/ViewLocationExpanderTests.cs`, `NopStartupTests.cs` | When CW's views are used; the registrations and the order of the two filters |
| `Core/Filters/PackNameCheckoutRedirectFilterTests.cs` | Back to the committed version |

Also run: the build with the three views compiled, and the check that no service needs itself (`ServiceCycleTests`).

### 6.2 Dev-site run

The linked stores have no address this computer can open, so **store 1 is linked for the test** with one row that names an
Odoo store that does not exist (999001). Removing the row turns the rule off again without a restart. Automatic sending is
off, no order is sent to Odoo, and **no Odoo sync is run while the row is there**.

**Set up**, before T1: in *CW Admin › Branches*, card code of branch 3 (*Test Branch 1.1*, 200 Collins Street, empty today)
→ `999026`; check that 2040 and 2044 have no hidden packname lines in the cart; and:

```sql
INSERT INTO GenericAttribute (EntityId, KeyGroup, [Key], Value, StoreId, CreatedOrUpdatedDateUTC)
VALUES (3, 'Branch', 'Odoo.BranchAddressId', '22', 0, GETUTCDATE());
```

**Link store 1**, at T3:

```sql
INSERT INTO Odoo_StoreMapping (OdooStoreId, NopStoreId, LastSyncedRevision, LastSyncedWriteDate, CreatedOnUtc, UpdatedOnUtc)
VALUES (999001, 1, 0, NULL, GETUTCDATE(), GETUTCDATE());
```

**Unlink store 1**, at T14:

```sql
DELETE FROM Odoo_StoreMapping WHERE OdooStoreId = 999001 AND NopStoreId = 1;
```

People, each by impersonation: **2040** (branch 3, packname switched off), **2044** (no branch, no packname), a packname
customer of store 1, and a visitor in a separate session.

| # | Step | Expected |
|---|---|---|
| T0 | After the restart: plugin versions | CW.Core `2026_12_22_DATA_0.11`, Odoo `2026_12_22_DATA_2.5`; no error in the log |
| T1 | **Store 1 not linked yet.** 2044 orders an item to an address of their own | nop's checkout as always; the order is placed there |
| T2 | Not linked: the visitor opens the checkout with an item | nop's checkout, no message |
| T3 | **Link store 1.** The visitor opens the cart | "Please sign in to place your order."; `/checkout` comes back to the cart |
| T4 | 2044 opens the cart with an item | "Your account isn't set up to order yet…"; `/checkout` comes back to the cart; a post of the one-page checkout, sent with the page's own token, is refused (403) |
| T5 | 2040, one-page checkout: the billing step | No "Ship to the same address"; every address of theirs can be picked |
| T6 | 2040: the delivery step | *Test Branch 1.1*, 200 Collins Street, no list and no form; *Pickup in store* works both ways and hides the address |
| T7 | 2040 places the order | The order ships to 200 Collins Street with 2040's name; the same place as address 22 (SQL) |
| T8 | 2040 orders again | The same address, no second copy in the address book |
| T9 | 2040: a changed form, with the page's own token, posts another address id, then a new typed address | The order still goes to the branch |
| T10 | 2040 chooses *Pickup in store* | The order is a pickup order |
| T11 | One-page checkout switched off: 2040 goes through the pages, then with pickup | The delivery page shows the branch; *Next* goes on; both orders are right |
| T12 | A packname customer orders | The packname checkout as before |
| T13 | 2040 has only an exchange replacement in the cart, then 2044 has one | 2040's goes to the branch; 2044's is not refused and has nop's address step |
| T14 | **Unlink store 1**: 2044 opens the cart and the checkout | No message, nop's checkout with every address |

T13 needs an approved exchange of an order without a packname for each; T7's and T1's orders are used.

**Restore:** T14's `DELETE` if it has not run, card code of branch 3 back to empty, one-page checkout on again, and:

```sql
DELETE FROM GenericAttribute WHERE KeyGroup = 'Branch' AND EntityId = 3 AND [Key] = 'Odoo.BranchAddressId' AND Value = '22';
DELETE FROM LocaleStringResource WHERE ResourceName = 'plugins.cw.core.order.customerhasnopackname';
```

**What the run leaves behind:** about ten test orders (T12's may use some of that packname's subsidy), two exchanges, one new
address in the address book of 2040, and the address typed for 2044.

---

## 7. After the run

Correct the documents written today for the wider rule: `PackName_Order_Shipments.md` §9.0a and §9.0b,
`Feature_Toggles_Reference.md` §1.5 and §4.5, `MultiStore_Management_Reference.md` §8i (its pointer), the functional guide
§2.9 and §11.2, `CLAUDE.md` (§3.2, §11, §13; §10.3: the two step views and the form fields `PickupInStore` and
`shipping_address_id` follow nop's and are compared at every upgrade; §10.4: the views used only for a branch delivery), the Odoo reference (P18, §4.7), the integration guide, the manager
questions and the next-chat starter; mark `OrderNeedsPackName_Spec.md` as replaced; record the lesson in
`tasks/lessons.md`. Then one set of git commands for the whole of it.

---

## 8. Two fixes found by the run

**Status:** approved and applied 2026-12-22; all 2,307 unit tests pass; an independent review found nothing blocking and its three
small points are included; the retest below passed the same day (orders 6082 and 6083).

**A. The payment page of the multi-page checkout (changes 26 to 29).** With nop's one-page checkout off, `/checkout/paymentinfo`
fails for every customer and every payment method. The NAB Gateway plugin puts its view folder ahead of nop's, so nop's
page `Checkout/PaymentInfo` opens the plugin's card form, which has the same name. The bug came with the plugin
(`c290e66`), not with this change. The plugin opens its own pages by full path already, except one shared partial: give
that one its path and the folder rule can go. No plugin version change: nothing is installed.

**B. The branch text of the multi-page delivery step is not centred (changes 30 to 32).** The rest of the page is; the
one-page checkout already centres it.

### Change 26 — The transaction pages name their partial by its path

**File:** `Plugins/Nop.Plugin.Payments.NABGateway/Views/NABXMLTransaction/Failed.cshtml` — **FIND** (line 131)

```html
<partial name="NABXMLTransaction/_DetailsModal" />
```

**REPLACE WITH**

```html
<partial name="~/Plugins/Payments.NABGateway/Views/NABXMLTransaction/_DetailsModal.cshtml" />
```

**File:** `Plugins/Nop.Plugin.Payments.NABGateway/Views/NABXMLTransaction/Payments.cshtml` — **FIND** (line 142)

```html
<partial name="NABXMLTransaction/_DetailsModal" />
```

**REPLACE WITH**

```html
<partial name="~/Plugins/Payments.NABGateway/Views/NABXMLTransaction/_DetailsModal.cshtml" />
```

### Change 27 — The plugin's folder no longer goes ahead of nop's

**File:** `Plugins/Nop.Plugin.Payments.NABGateway/Infrastructure/NopStartup.cs`

**27.1 — FIND** (line 58)

```csharp
    /// Run after the framework registers its defaults so the named HttpClient and view expander wire in correctly.
```

**REPLACE WITH**

```csharp
    /// Run after the framework registers its defaults so the named HttpClient wires in correctly.
```

**27.2 — FIND** (lines 45–50)

```csharp

        //plugin view locations
        services.Configure<RazorViewEngineOptions>(options =>
        {
            options.ViewLocationExpanders.Add(new ViewLocationExpander());
        });
```

**REPLACE WITH** nothing: these six lines go, the blank one included.

**27.3 — FIND** (line 12)

```csharp
/// Plugin DI registration: gateway transport, named HttpClient and view location expander.
```

**REPLACE WITH**

```csharp
/// Plugin DI registration: gateway transport and named HttpClient.
```

**27.4 — FIND** (line 2)

```csharp
using Microsoft.AspNetCore.Mvc.Razor;
```

**REPLACE WITH** nothing: the line goes.

### Change 28 — DELETE FILE, and the constant it used

**File:** `Plugins/Nop.Plugin.Payments.NABGateway/Infrastructure/ViewLocationExpander.cs` — nothing uses it after change 27.

**File:** `Plugins/Nop.Plugin.Payments.NABGateway/NABXMLPaymentDefaults.cs` — only the deleted class used this constant.
**FIND** (lines 13–17)

```csharp
    /// <summary>
    /// Folder name under ~/Plugins where the build output is published
    /// </summary>
    public const string PluginFolder = "Payments.NABGateway";

```

**REPLACE WITH** nothing: these five lines go, the blank one included.

### Change 29 — ADD FILE: a unit test for all CW plugins

**File:** `Tests/CW.Tests/PluginViewsTests.cs`. It lists the nop storefront views each CW plugin replaces and fails on any that is not
meant to be; a shared nop view is tried under every controller that could draw it. It failed with this bug (`Payments.NABGateway: Checkout/PaymentInfo`) and passes with changes 26 to 28.

### Change 30 — ADD FILE

**File:** `Plugins/Nop.Plugin.CW.Core/Content/BranchDelivery/branch-delivery.css`

```css
.branch-delivery {
  text-align: center;
}

.branch-delivery > label {
  display: block;
  margin: 0 0 10px;
}
```

### Change 31 — It is copied to the site

**File:** `Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj` — **FIND** (line 451)

```xml
    <None Update="Content\BulkOrder\bulk-order.css">
```

**REPLACE WITH**

```xml
    <None Update="Content\BranchDelivery\branch-delivery.css">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Content\BulkOrder\bulk-order.css">
```

### Change 32 — The page loads it

**File:** `Plugins/Nop.Plugin.CW.Core/Views/BranchDelivery/ShippingAddress.cshtml` — **FIND** (line 12)

```csharp
    NopHtml.AppendPageCssClassParts("html-shipping-address-page");
```

**REPLACE WITH**

```csharp
    NopHtml.AppendPageCssClassParts("html-shipping-address-page");
    NopHtml.AppendCssFileParts("~/Plugins/CW.Core/Content/BranchDelivery/branch-delivery.css");
```

### Retest

T11 again, with the set-up of §6.2 and customer 2044 in branch 3: the whole multi-page checkout including the payment page,
one order to the branch and one pickup, the delivery page looked at on screen. Then the NAB *Payments* and *Failed*
pages of the admin area with their details window, and the card form in the one-page and the packname checkout.
