# One PO number for the whole order — CW.Core spec

**Date:** 2026-12-22. **Tier 2.** **Status:** approved and applied 2026-12-22 with question 1 as
recommended; run on the dev site the same day (23 of 24 steps pass, T24 skipped).
What it became: `Order_Approval_Analysis.md` §14.

**Asked by:** P30 of the Odoo reference (§7). Approved by Eduardo on 2026-12-22: approach A (one of nop's checkout
attributes, as 4.6 did) and option 1 (a required number may be left for the approver, who cannot accept without it).
Question 1 in §4 was answered as recommended when he approved the spec.

**How to read the changes (§5).** Every block has a label:

| Label | Meaning |
|---|---|
| **ADD FILE** | A new file; create it with exactly this content |
| **FIND → REPLACE WITH** | Replace exactly the FIND lines (whole lines, at the line numbers given) with the REPLACE lines |

Line numbers are counted in the file as it stands when that block is reached. When one file takes several blocks they
are listed bottom to top, so no block moves the lines of the next. Each change says what it depends on; the numbers are
the apply order. CW.Core files use CRLF line endings, except `Views/PackNameCheckout/_OrderSummary.cshtml` (LF).

The blocks were applied by a script to a copy of the plugin, which compiles with its Razor views, and the unit tests of
§6 pass against it. The repository was then changed by the same script and compared with that copy: identical.

---

## 1. What is asked

Today a PO number belongs to a packname and is recorded on the order's lines. A customer who buys under one purchase
order has nowhere to write its number for the order itself. After this work:

- A store chooses one of its checkout attributes as the order's PO number. The customer types it at checkout, and it is
  filled in when the order is for one packname that has a PO number.
- Whether it is required is set on the attribute.
- The store can let the approver of a held order enter or correct it. The customer can then leave a required number
  empty, and the approver cannot accept the order without it.
- The number shows on the customer's and the admin order pages, the approver's page, the invoice and the order e-mails.

Not part of this work: sending the number to Odoo. The order's line already carries each packname's own number
(`po_number`); the field for the order's number has to be named by the Odoo team. A store that chooses no attribute
sees no change.

---

## 2. Analysis

### 2.1 What 4.6 did (`NOP46/Nop.Plugin.Jim2.BE`)

- Setting `CustRefMethodId`: none, the store's checkout attribute, or the order's id. `CustRefCheckAttributeId` chose
  the attribute.
- The box was filled in from the packname's `POEntry` when the cart was for one packname.
- `CustRefOnApproval` left the number out of the checkout when the order needed approval, and the approver's page asked
  for it, required if the attribute was.
- A filter refused to delete the chosen attribute.

### 2.2 What 5.00 has

- nop's checkout attributes: asked for, checked and copied to the order (`CheckoutAttributesXml`,
  `CheckoutAttributeDescription`). CW's packname checkout already shows them.
- The number would already show on the customer's order page, the invoice, the order e-mails and the admin page of a
  plain order.
- **The admin page of a packname order shows no checkout attribute at all**: CW replaces nop's products card, which is
  where nop prints them. Change 18 closes that gap for every attribute.
- Order approvals: the approver's page, the admin Approval card, one decision path (`DecideAsync`).

### 2.3 What follows

- nop's parser does not replace a value, it adds a second one, and on a value XML cannot hold it answers an empty
  string, which would lose the order's other attributes. The number is cleaned first, and the old value removed.
- The order's description is written in the customer's language at placement. Writing it again would translate and
  re-price the other rows, so only the number's own row changes.
- The packname checkout reloads the attribute boxes after a change of quantity, address or shipping method, and typed
  text is lost, because text is saved only with the form. With a PO number box this would be noticed at once: change 11.

---

## 3. Design

### 3.1 Settings (per store, `MultiStoreSettings`)

An *Order PO number* card on Manage Store › Store Settings and on CW Admin › Default settings:

| Setting | Default | Meaning |
|---|---|---|
| `OrderPONumberAttributeId` | 0 | The checkout attribute; 0 = no order PO number |
| `OrderPONumberByApprover` | off | The approver can enter it. Shown only with an attribute chosen and Approvals on |

Only a one-line text box that shows on every order can be chosen (not limited to shippable products, no condition). An
attribute that is deleted, changed or limited to other stores afterwards counts as none. Stores with different rules use
one attribute each, limited to the store.

### 3.2 Checkout

| Situation | The box |
|---|---|
| Every line is for one packname, its PO number field is on and filled | Filled in with that number |
| The customer picks another packname before typing | Follows the new packname |
| Several packnames, a line of no packname, or a packname without a number | What was filled in is taken out |
| The customer typed a number | Left as it is |
| The customer emptied a box that was filled in | Stays empty until the packname's number changes |
| The customer signs in again, or the order is placed | Starts afresh |

The box shows as optional, with "(or leave it empty for your approver to enter)", when the attribute is required, the
approver may enter it, and an active approval rule with an active approver covers the customer's branch or department.
For everybody else nop asks for it as usual. A number that is typed is always checked for its length.

In the flyout cart, a customer who is not a manager has no *Checkout* button when the store has any checkout attribute,
and goes through the cart page. This is nop's behaviour and CW's flyout already follows it.

### 3.3 Approval

- The approver's page and the admin Approval card show a box with the order's number.
- Accept: the entry is checked before anything is decided. With no number on a required attribute the order keeps
  waiting and the page says why. An empty box never removes a number the order has.
- A new or changed number is saved on the order with an order note ("PO number 4500 entered by …").
- Decline never asks for it. If the release then fails, the number stays on the order for the next try.
- With the setting off, the page shows the number but cannot change it, and nothing is required.

### 3.4 Exchanges and re-orders

A replacement order the system places itself takes the number of the original order, never that of the customer's cart
of the day. A replacement the customer orders through the cart takes the number in the cart, like any other order. A
re-order, or an order declined and put back in the cart, brings its number along, as nop does for every checkout
attribute.

### 3.5 Limits

- Whether an order is held also depends on its amount, its payment method and what is in it. A customer with a rule who
  leaves the number empty and then places an order below the rule's amount, pays by card, or orders the replacement of a
  return, gets an order without a number. This is the option you approved; asking again at the moment of placing would
  mean checking the approval rule before the order exists, a larger change.
- A default value set on the attribute counts as typed: it is never replaced by the packname's number, and it satisfies
  "required". Leave the default empty.
- With the checkout open in two tabs, the older tab posts the number it was drawn with, and that then counts as typed.
- The messages nop writes for a missing or short number are recognised by their text, built from the same resources. If
  a nop upgrade writes them differently, a unit test that runs nop's own check fails.
- The order e-mails sent at placement do not have a number the approver enters later. The approver's own e-mail is
  unchanged.
- Nothing stops an admin deleting the chosen attribute (4.6 had a filter): the store then has no order PO number, and
  orders already placed keep the text on their pages.

---

## 4. Questions for Eduardo

Answered 2026-12-22: as recommended.

**1. Who may leave a required number for the approver? Recommended: only customers whose branch or department has an
approval rule.** You approved "optional at checkout when the approver may enter it", which read literally covers every
customer of the store. A customer with no rule never has an approver, so all of their orders would go through without a
number the store marked as required. The changes are written the recommended way. The alternative is to drop the rule
check, which is one line in `CanLeaveForApproverAsync`.

---

## 5. Changes

Numbered in the order they are applied. Paths are from the repository root.

### Change 1 — the two store settings

Depends on: nothing.

**FILE** `Plugins/Nop.Plugin.CW.Core/Domain/Settings/MultiStoreSettings.cs`

**FIND** (lines 172–175)

```csharp
    public int ApprovalExpiryDays { get; set; }

    #endregion

```

**REPLACE WITH**

```csharp
    public int ApprovalExpiryDays { get; set; }

    #endregion

    #region Order PO number

    /// <summary>
    /// The checkout attribute that holds the PO number of the whole order; 0 when the store does not use one. An
    /// attribute that no longer fits (deleted, not a one-line text box, not offered in the store) counts as 0.
    /// </summary>
    public int OrderPONumberAttributeId { get; set; }

    /// <summary>
    /// Whether the approver of a held order can enter its PO number. A customer whose orders may need approval can then
    /// leave a required number for the approver.
    /// </summary>
    public bool OrderPONumberByApprover { get; set; }

    #endregion

```

### Change 2 — the customer attribute that remembers what was pre-filled

Depends on: nothing.

**FILE** `Plugins/Nop.Plugin.CW.Core/Domain/Customers/ExtendedCustomerAttributeNames.cs`

**FIND** (line 12)

```csharp
    public static string PackNameAwaitsAccount = "CW_PackNameAwaitsAccount";
```

**REPLACE WITH**

```csharp
    public static string PackNameAwaitsAccount = "CW_PackNameAwaitsAccount";

    /// <summary>
    /// The PO number the checkout filled in last from the packname ordered for, by store: it tells a number the customer
    /// typed from one that follows the packname. Removed with the checkout attributes once the order is placed
    /// </summary>
    public static string OrderPONumberPrefill = "CW_OrderPONumberPrefill";
```

### Change 3 — the rules without a database

Depends on: nothing.

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Helpers/OrderPONumberHelper.cs`

```csharp
using Nop.Core.Domain.Attributes;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using System.Net;
using System.Xml;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// The rules of the order's PO number that need no database
/// </summary>
public static class OrderPONumberHelper
{
    #region Constants

    /// <summary>
    /// The longest number an approver can enter, as long as a packname's PO number
    /// </summary>
    public const int MaxLength = 255;

    /// <summary>
    /// What nop writes between the rows of an order's checkout attribute description
    /// </summary>
    private const string RowSeparator = "<br />";

    #endregion

    #region Methods

    /// <summary>
    /// Whether a checkout attribute can hold the PO number: a one-line text box shown on every order. One that only
    /// some orders show (shippable products only, or under a condition) would leave the others without a number.
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    public static bool IsUsable(CheckoutAttribute attribute)
        => attribute is { AttributeControlType: AttributeControlType.TextBox, ShippableProductRequired: false }
            && string.IsNullOrEmpty(attribute.ConditionAttributeXml);

    /// <summary>
    /// The longest number an approver can enter in an attribute
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    public static int GetMaxLength(CheckoutAttribute attribute)
        => Math.Min(attribute.ValidationMaxLength ?? MaxLength, MaxLength);

    /// <summary>
    /// Whether a number is as long as its attribute asks
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    /// <param name="poNumber">The number</param>
    public static bool HasValidLength(CheckoutAttribute attribute, string poNumber)
        => poNumber.Length >= (attribute.ValidationMinLength ?? 0) && poNumber.Length <= GetMaxLength(attribute);

    /// <summary>
    /// A number as kept: trimmed, without line breaks and characters XML cannot hold; null when nothing is left.
    /// nop's parser answers an empty string for a value it cannot write, which would drop the order's other attributes.
    /// </summary>
    /// <param name="poNumber">The number as typed</param>
    public static string Normalize(string poNumber)
    {
        if (string.IsNullOrWhiteSpace(poNumber))
            return null;

        var kept = new string(poNumber.Where(character => !char.IsControl(character) && XmlConvert.IsXmlChar(character)).ToArray()).Trim();

        return kept.Length == 0 ? null : kept;
    }

    /// <summary>
    /// Decides what the checkout does with the box when the cart is shown
    /// </summary>
    /// <param name="saved">The number the customer's cart has; null or empty when none</param>
    /// <param name="lastPrefill">The number filled in last; null or empty when none</param>
    /// <param name="packNamePONumber">The PO number of the one packname ordered for; null or empty when there is none, or the cart is for several</param>
    /// <returns>Whether the box changes, and the number it then has (empty for none)</returns>
    public static (bool Change, string PONumber) DecidePrefill(string saved, string lastPrefill, string packNamePONumber)
    {
        saved ??= string.Empty;
        lastPrefill ??= string.Empty;
        packNamePONumber ??= string.Empty;

        //typed by the customer
        if (saved.Length > 0 && saved != lastPrefill)
            return (false, saved);

        //already filled in; an empty box here is one the customer emptied
        if (packNamePONumber == lastPrefill)
            return (false, saved);

        //nothing to fill in, and nothing to take back
        if (saved.Length == 0 && packNamePONumber.Length == 0)
            return (false, saved);

        return (true, packNamePONumber);
    }

    /// <summary>
    /// Writes the number in the text an order shows for its checkout attributes. Only its own row is touched: writing the
    /// whole text again would use today's language and prices for the others.
    /// </summary>
    /// <param name="description">The order's checkout attribute description</param>
    /// <param name="attributeName">The attribute's name, in the order's language</param>
    /// <param name="oldPONumber">The number the order had; null when none</param>
    /// <param name="newPONumber">The number it has now</param>
    /// <returns>The description</returns>
    public static string ReplaceDescriptionRow(string description, string attributeName, string oldPONumber, string newPONumber)
    {
        var newRow = WebUtility.HtmlEncode($"{attributeName}: {newPONumber}");

        if (string.IsNullOrEmpty(description))
            return newRow;

        if (!string.IsNullOrEmpty(oldPONumber))
        {
            var rows = description.Split(RowSeparator);
            var index = Array.IndexOf(rows, WebUtility.HtmlEncode($"{attributeName}: {oldPONumber}"));

            //written under another name (the attribute was renamed, or the order placed in another language): the row
            //with the old number, when only one has it
            if (index < 0)
            {
                var ending = WebUtility.HtmlEncode($": {oldPONumber}");

                if (rows.Count(row => row.EndsWith(ending, StringComparison.Ordinal)) == 1)
                    index = Array.FindIndex(rows, row => row.EndsWith(ending, StringComparison.Ordinal));
            }

            if (index >= 0)
            {
                rows[index] = newRow;
                return string.Join(RowSeparator, rows);
            }
        }

        return $"{description}{RowSeparator}{newRow}";
    }

    #endregion
}
```

### Change 4 — what the approval pages read, and what an entry answers

Depends on: nothing.

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderPONumberEntry.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of an order as its approver sees it
/// </summary>
/// <param name="Name">The checkout attribute's name, in the current language</param>
/// <param name="PONumber">The number the order has; null when none</param>
/// <param name="CanEnter">Whether the approver can enter or correct it</param>
/// <param name="Required">Whether the order must have a number</param>
/// <param name="MaxLength">The longest number that can be entered</param>
public record OrderPONumberEntry(string Name, string PONumber, bool CanEnter, bool Required, int MaxLength);
```

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderPONumberResult.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// What happened to a PO number entered by the approver
/// </summary>
public enum OrderPONumberResult
{
    /// <summary>
    /// The order keeps what it had: nothing new was entered, or the store does not let the approver enter it
    /// </summary>
    Unchanged = 0,

    /// <summary>
    /// The order has the new number; it is still to be saved
    /// </summary>
    Changed = 10,

    /// <summary>
    /// The order must have a number and has none
    /// </summary>
    Required = 20,

    /// <summary>
    /// The number is shorter or longer than the checkout attribute allows
    /// </summary>
    Invalid = 30
}
```

### Change 5 — the service's contract

Depends on: 4.

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/IOrderPONumberService.cs`

```csharp
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of a whole order, kept in one of nop's checkout attributes
/// </summary>
public interface IOrderPONumberService
{
    #region Attribute

    /// <summary>
    /// Gets the checkout attributes a store can use for the PO number
    /// </summary>
    /// <param name="storeId">Store identifier; 0 for the attributes of every store</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the attributes, in their display order
    /// </returns>
    Task<IList<CheckoutAttribute>> GetUsableAttributesAsync(int storeId);

    /// <summary>
    /// Gets the checkout attribute that holds the PO number of a store's orders
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the attribute; null when the store uses none
    /// </returns>
    Task<CheckoutAttribute> GetAttributeAsync(int storeId);

    #endregion

    #region Checkout

    /// <summary>
    /// Whether a customer can leave a required number for the approver: the store lets the approver enter it, and a branch
    /// or department approval rule covers the customer
    /// </summary>
    /// <param name="customerId">The customer placing the order</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when they can
    /// </returns>
    Task<bool> CanLeaveForApproverAsync(int customerId, int storeId);

    /// <summary>
    /// Fills in the number of a cart from the one packname it is for. What the customer typed is kept.
    /// </summary>
    /// <param name="customer">The customer placing the order</param>
    /// <param name="storeId">Store identifier</param>
    /// <param name="cart">The cart shown</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task PrefillAsync(Customer customer, int storeId, IList<ShoppingCartItem> cart);

    /// <summary>
    /// Forgets what was filled in, once the cart's checkout attributes are cleared
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task ForgetPrefillAsync(Customer customer, int storeId);

    #endregion

    #region Orders

    /// <summary>
    /// Gets the PO number of an order
    /// </summary>
    /// <param name="order">The order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the number; null when the order has none or its store uses none
    /// </returns>
    Task<string> GetOrderPONumberAsync(Order order);

    /// <summary>
    /// Puts the PO number of an order in the checkout attributes of the order that replaces its items; takes a number out
    /// when the original has none
    /// </summary>
    /// <param name="originalOrder">The order the items were returned from</param>
    /// <param name="checkoutAttributesXml">The replacement order's checkout attributes</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the checkout attributes; as given when the store uses no PO number
    /// </returns>
    Task<string> CopyOrderPONumberAsync(Order originalOrder, string checkoutAttributesXml);

    #endregion

    #region Approver

    /// <summary>
    /// Gets the PO number of an order as its approver sees it
    /// </summary>
    /// <param name="order">The order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the entry; null when the order's store uses no PO number
    /// </returns>
    Task<OrderPONumberEntry> GetApproverEntryAsync(Order order);

    /// <summary>
    /// Puts the number an approver entered on an order. The order is changed, not saved. An empty entry keeps the number
    /// the order has.
    /// </summary>
    /// <param name="order">The order</param>
    /// <param name="poNumber">The number entered</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderPONumberResult> SetByApproverAsync(Order order, string poNumber);

    #endregion
}
```

### Change 6 — ask whether an approval rule covers a customer

Depends on: nothing.

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Approvals/IOrderApprovalRuleService.cs`

**FIND** (line 20)

```csharp
    Task<OrderApprovalRequirement> EvaluateOrderAsync(Order order);
```

**REPLACE WITH**

```csharp
    Task<OrderApprovalRequirement> EvaluateOrderAsync(Order order);

    /// <summary>
    /// Whether an active rule with an active approver covers a customer, so that an order of theirs may need approval.
    /// Whether it does also depends on the order's total and payment method.
    /// </summary>
    /// <param name="customerId">The customer who places the orders</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when one does; false when Approvals is off for the store
    /// </returns>
    Task<bool> CustomerHasRuleAsync(int customerId, int storeId);
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Approvals/OrderApprovalRuleService.cs`

**FIND** (lines 178–180)

```csharp
        return requirement;
    }

```

**REPLACE WITH**

```csharp
        return requirement;
    }

    public virtual async Task<bool> CustomerHasRuleAsync(int customerId, int storeId)
    {
        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.Approvals, storeId))
            return false;

        var (_, _, rules) = await GetRulesAsync(customerId, storeId);

        if (rules.Count == 0)
            return false;

        var ruleIds = rules.Select(rule => rule.Id).ToArray();

        return await (from mapping in _approvalRuleApproverRepository.Table
                      join approver in _approverRepository.Table on mapping.ApproverId equals approver.Id
                      where ruleIds.Contains(mapping.ApprovalRuleId) && approver.Active && !approver.Deleted
                      select mapping.Id)
            .AnyAsync();
    }

```

**FIND** (lines 155–162)

```csharp
        var branchId = (await _branchService.GetBranchByCustomerIdAsync(order.CustomerId))?.Id ?? 0;
        var departmentIds = await GetDepartmentIdsAsync(order.CustomerId, order.StoreId);

        var rules = await _approvalRuleRepository.Table
            .Where(rule => rule.StoreId == order.StoreId && rule.Active
                && ((rule.ScopeTypeId == (int)ApprovalScopeType.Branch && rule.ScopeId == branchId)
                    || (rule.ScopeTypeId == (int)ApprovalScopeType.Department && departmentIds.Contains(rule.ScopeId))))
            .ToListAsync();
```

**REPLACE WITH**

```csharp
        var (branchId, departmentIds, rules) = await GetRulesAsync(order.CustomerId, order.StoreId);
```

**FIND** (lines 105–107)

```csharp
    /// <summary>
    /// Whether any item of an order replaces an item of an exchange
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The active rules that cover a customer, with the branch and departments they were found by
    /// </summary>
    /// <param name="customerId">The customer who places the orders</param>
    /// <param name="storeId">Store identifier</param>
    protected virtual async Task<(int BranchId, int[] DepartmentIds, IList<ApprovalRule> Rules)> GetRulesAsync(int customerId, int storeId)
    {
        var branchId = (await _branchService.GetBranchByCustomerIdAsync(customerId))?.Id ?? 0;
        var departmentIds = await GetDepartmentIdsAsync(customerId, storeId);

        var rules = await _approvalRuleRepository.Table
            .Where(rule => rule.StoreId == storeId && rule.Active
                && ((rule.ScopeTypeId == (int)ApprovalScopeType.Branch && rule.ScopeId == branchId)
                    || (rule.ScopeTypeId == (int)ApprovalScopeType.Department && departmentIds.Contains(rule.ScopeId))))
            .ToListAsync();

        return (branchId, departmentIds, rules);
    }

    /// <summary>
    /// Whether any item of an order replaces an item of an exchange
    /// </summary>
```

### Change 7 — the service

Depends on: 1–6. The approval rules reach the order and exchange services, so they come as `Lazy`, as the cart service
does with its own late dependencies.

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderPONumberService.cs`

```csharp
using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Attributes;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of a whole order
/// </summary>
/// <remarks>
/// The number is an ordinary checkout attribute, chosen in the store's settings: nop asks for it, checks it and shows it
/// on the order, the e-mails and the invoice. This service adds what nop does not have: the pre-fill from the packname,
/// leaving it for the approver, and writing it on an order already placed.
/// </remarks>
public class OrderPONumberService : IOrderPONumberService
{
    #region Fields

    protected readonly IAttributeParser<CheckoutAttribute, CheckoutAttributeValue> _checkoutAttributeParser;
    protected readonly IAttributeService<CheckoutAttribute, CheckoutAttributeValue> _checkoutAttributeService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPackNameService _packNameService;
    protected readonly IRepository<PackNameCartItem> _packNameCartItemRepository;
    protected readonly ISettingService _settingService;
    protected readonly IStaticCacheManager _staticCacheManager;
    protected readonly IStoreMappingService _storeMappingService;
    protected readonly Lazy<IOrderApprovalRuleService> _orderApprovalRuleService;

    #endregion

    #region Ctor

    public OrderPONumberService(IAttributeParser<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeParser,
        IAttributeService<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeService,
        ICWFeatureService cwFeatureService,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IPackNameService packNameService,
        IRepository<PackNameCartItem> packNameCartItemRepository,
        ISettingService settingService,
        IStaticCacheManager staticCacheManager,
        IStoreMappingService storeMappingService,
        Lazy<IOrderApprovalRuleService> orderApprovalRuleService)
    {
        _checkoutAttributeParser = checkoutAttributeParser;
        _checkoutAttributeService = checkoutAttributeService;
        _cwFeatureService = cwFeatureService;
        _genericAttributeService = genericAttributeService;
        _localizationService = localizationService;
        _packNameService = packNameService;
        _packNameCartItemRepository = packNameCartItemRepository;
        _settingService = settingService;
        _staticCacheManager = staticCacheManager;
        _storeMappingService = storeMappingService;
        _orderApprovalRuleService = orderApprovalRuleService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The number checkout attributes hold; null when none
    /// </summary>
    /// <param name="checkoutAttributesXml">The checkout attributes</param>
    /// <param name="attribute">The PO number's attribute</param>
    protected virtual string ReadPONumber(string checkoutAttributesXml, CheckoutAttribute attribute)
        => _checkoutAttributeParser.ParseValues(checkoutAttributesXml, attribute.Id)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    /// <summary>
    /// Checkout attributes with another number, or without one. The old value is taken out first: nop's parser adds a
    /// second value to an attribute that already has one.
    /// </summary>
    /// <param name="checkoutAttributesXml">The checkout attributes</param>
    /// <param name="attribute">The PO number's attribute</param>
    /// <param name="poNumber">The number; null or empty for none</param>
    protected virtual string WritePONumber(string checkoutAttributesXml, CheckoutAttribute attribute, string poNumber)
    {
        checkoutAttributesXml = _checkoutAttributeParser.RemoveAttribute(checkoutAttributesXml, attribute.Id);

        return string.IsNullOrEmpty(poNumber)
            ? checkoutAttributesXml
            : _checkoutAttributeParser.AddAttribute(checkoutAttributesXml, attribute, poNumber);
    }

    /// <summary>
    /// The PO number of the one packname a cart is for; null when the cart is for several or for none, or the store does
    /// not show the packname's PO number
    /// </summary>
    /// <param name="cart">The cart shown</param>
    /// <param name="storeId">Store identifier</param>
    protected virtual async Task<string> GetPackNamePONumberAsync(IList<ShoppingCartItem> cart, int storeId)
    {
        if (cart.Count == 0 || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId))
            return null;

        if (!(await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).POEntryEnabled)
            return null;

        var itemIds = cart.Select(item => item.Id).ToArray();
        var mappings = await _packNameCartItemRepository.Table
            .Where(mapping => itemIds.Contains(mapping.ShoppingCartItemId))
            .Select(mapping => new { mapping.ShoppingCartItemId, mapping.PackNameId })
            .ToListAsync();

        var packNameIds = mappings.Select(mapping => mapping.PackNameId).Distinct().ToList();

        //a line that is for no packname counts as somebody else
        if (packNameIds.Count != 1 || mappings.Select(mapping => mapping.ShoppingCartItemId).Distinct().Count() != itemIds.Distinct().Count())
            return null;

        return OrderPONumberHelper.Normalize((await _packNameService.GetPackNameByIdAsync(packNameIds[0]))?.POEntry);
    }

    #endregion

    #region Methods

    #region Attribute

    public virtual async Task<IList<CheckoutAttribute>> GetUsableAttributesAsync(int storeId)
        => (await _checkoutAttributeService.GetAllAttributesAsync(_staticCacheManager, _storeMappingService, storeId, false))
            .Where(OrderPONumberHelper.IsUsable)
            .ToList();

    public virtual async Task<CheckoutAttribute> GetAttributeAsync(int storeId)
    {
        var attributeId = (await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).OrderPONumberAttributeId;

        return attributeId <= 0
            ? null
            : (await GetUsableAttributesAsync(storeId)).FirstOrDefault(attribute => attribute.Id == attributeId);
    }

    #endregion

    #region Checkout

    public virtual async Task<bool> CanLeaveForApproverAsync(int customerId, int storeId)
        => (await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).OrderPONumberByApprover
            && await _orderApprovalRuleService.Value.CustomerHasRuleAsync(customerId, storeId);

    public virtual async Task PrefillAsync(Customer customer, int storeId, IList<ShoppingCartItem> cart)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(cart);

        var attribute = await GetAttributeAsync(storeId);

        if (attribute == null)
            return;

        var checkoutAttributesXml = await _genericAttributeService.GetAttributeAsync<string>(customer, NopCustomerDefaults.CheckoutAttributes, storeId);
        var lastPrefill = await _genericAttributeService.GetAttributeAsync<string>(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, storeId);

        var (change, poNumber) = OrderPONumberHelper.DecidePrefill(ReadPONumber(checkoutAttributesXml, attribute),
            lastPrefill, await GetPackNamePONumberAsync(cart, storeId));

        if (!change)
            return;

        await _genericAttributeService.SaveAttributeAsync(customer, NopCustomerDefaults.CheckoutAttributes,
            WritePONumber(checkoutAttributesXml, attribute, poNumber), storeId);
        await _genericAttributeService.SaveAttributeAsync(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, poNumber, storeId);
    }

    public virtual async Task ForgetPrefillAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        await _genericAttributeService.SaveAttributeAsync<string>(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, null, storeId);
    }

    #endregion

    #region Orders

    public virtual async Task<string> GetOrderPONumberAsync(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        return attribute == null ? null : ReadPONumber(order.CheckoutAttributesXml, attribute);
    }

    public virtual async Task<string> CopyOrderPONumberAsync(Order originalOrder, string checkoutAttributesXml)
    {
        ArgumentNullException.ThrowIfNull(originalOrder);

        var attribute = await GetAttributeAsync(originalOrder.StoreId);

        return attribute == null
            ? checkoutAttributesXml
            : WritePONumber(checkoutAttributesXml, attribute, ReadPONumber(originalOrder.CheckoutAttributesXml, attribute));
    }

    #endregion

    #region Approver

    public virtual async Task<OrderPONumberEntry> GetApproverEntryAsync(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        if (attribute == null)
            return null;

        return new OrderPONumberEntry(await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name),
            ReadPONumber(order.CheckoutAttributesXml, attribute),
            (await _settingService.LoadSettingAsync<MultiStoreSettings>(order.StoreId)).OrderPONumberByApprover,
            attribute.IsRequired,
            OrderPONumberHelper.GetMaxLength(attribute));
    }

    public virtual async Task<OrderPONumberResult> SetByApproverAsync(Order order, string poNumber)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        if (attribute == null || !(await _settingService.LoadSettingAsync<MultiStoreSettings>(order.StoreId)).OrderPONumberByApprover)
            return OrderPONumberResult.Unchanged;

        var current = ReadPONumber(order.CheckoutAttributesXml, attribute);
        var entered = OrderPONumberHelper.Normalize(poNumber);

        if (entered == null)
            return attribute.IsRequired && current == null ? OrderPONumberResult.Required : OrderPONumberResult.Unchanged;

        if (entered == current)
            return OrderPONumberResult.Unchanged;

        if (!OrderPONumberHelper.HasValidLength(attribute, entered))
            return OrderPONumberResult.Invalid;

        var attributeName = await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name, order.CustomerLanguageId);

        order.CheckoutAttributesXml = WritePONumber(order.CheckoutAttributesXml, attribute, entered);
        order.CheckoutAttributeDescription = OrderPONumberHelper.ReplaceDescriptionRow(order.CheckoutAttributeDescription, attributeName, current, entered);

        return OrderPONumberResult.Changed;
    }

    #endregion

    #endregion
}
```

### Change 8 — register the service

Depends on: 7.

**FILE** `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`

**FIND** (line 95)

```csharp
        services.AddScoped<ICWOrderService, CWOrderService>();
```

**REPLACE WITH**

```csharp
        services.AddScoped<ICWOrderService, CWOrderService>();
        services.AddScoped<IOrderPONumberService, OrderPONumberService>();
```

### Change 9 — the cart: a required number can wait for the approver

Depends on: 7. `ResetCheckoutDataAsync` runs on every add, change and removal too; only a call that clears the checkout
attributes (the order was placed) forgets the pre-fill. So does a sign-in: nop then replaces the customer's checkout
attributes with the visitor's, and an empty box would read as one the customer emptied.

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/ShoppingCartOverrideService.cs`

**FIND** (lines 544–548)

```csharp
    public override async Task<IList<string>> GetShoppingCartWarningsAsync(IList<ShoppingCartItem> shoppingCart,
        string checkoutAttributesXml, bool validateCheckoutAttributes)
    {
        var warnings = await base.GetShoppingCartWarningsAsync(shoppingCart, checkoutAttributesXml, validateCheckoutAttributes);

```

**REPLACE WITH**

```csharp
    public override async Task<IList<string>> GetShoppingCartWarningsAsync(IList<ShoppingCartItem> shoppingCart,
        string checkoutAttributesXml, bool validateCheckoutAttributes)
    {
        var warnings = await base.GetShoppingCartWarningsAsync(shoppingCart, checkoutAttributesXml, validateCheckoutAttributes);

        if (validateCheckoutAttributes && warnings.Count > 0 && shoppingCart.Count > 0)
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);

```

**FIND** (lines 535–537)

```csharp
    /// <summary>
    /// nop's whole-cart checks, with the line limit counted per packname.
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// nop's reset; when it clears the checkout attributes, what was filled in for the order's PO number is forgotten
    /// with them, so the next cart is filled in again
    /// </summary>
    public override async Task ResetCheckoutDataAsync(Customer customer, int storeId,
        bool clearCouponCodes = false, bool clearCheckoutAttributes = false,
        bool clearRewardPoints = true, bool clearShippingMethod = true,
        bool clearPaymentMethod = true)
    {
        await base.ResetCheckoutDataAsync(customer, storeId, clearCouponCodes, clearCheckoutAttributes,
            clearRewardPoints, clearShippingMethod, clearPaymentMethod);

        if (clearCheckoutAttributes)
            await _orderPONumberService.ForgetPrefillAsync(customer, storeId);
    }

    /// <summary>
    /// nop's move of a visitor's cart at sign-in. It replaces the customer's checkout attributes with the visitor's, so
    /// what was filled in for the order's PO number is forgotten with them
    /// </summary>
    public override async Task MigrateShoppingCartAsync(Customer fromCustomer, Customer toCustomer, bool includeCouponCodes)
    {
        await base.MigrateShoppingCartAsync(fromCustomer, toCustomer, includeCouponCodes);

        if (fromCustomer.Id != toCustomer.Id)
            await _orderPONumberService.ForgetPrefillAsync(toCustomer, (await _storeContext.GetCurrentStoreAsync()).Id);
    }

    /// <summary>
    /// nop's whole-cart checks, with the line limit counted per packname, and without asking for an order PO number the
    /// customer may leave for the approver.
    /// </summary>
```

**FIND** (lines 418–420)

```csharp
    #endregion

    #region Overrides
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Takes out nop's messages about an empty order PO number when the customer may leave it for the approver: that it
    /// is required, and that it is too short. A number that was typed is checked as nop checks it.
    /// </summary>
    /// <param name="warnings">The cart's warnings</param>
    /// <param name="customerId">The customer the cart belongs to</param>
    /// <param name="checkoutAttributesXml">The checkout attributes checked</param>
    protected virtual async Task RemoveOrderPONumberWarningsAsync(IList<string> warnings, int customerId, string checkoutAttributesXml)
    {
        var storeId = (await _storeContext.GetCurrentStoreAsync()).Id;
        var attribute = await _orderPONumberService.GetAttributeAsync(storeId);

        if (attribute == null
            || _checkoutAttributeParser.ParseValues(checkoutAttributesXml, attribute.Id).Any(value => !string.IsNullOrWhiteSpace(value))
            || !await _orderPONumberService.CanLeaveForApproverAsync(customerId, storeId))
        {
            return;
        }

        var name = await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name);

        //the messages are written as nop writes them; one copy is taken out, so the same message of another attribute stays
        if (attribute.IsRequired)
        {
            var textPrompt = await _localizationService.GetLocalizedAsync(attribute, entity => entity.TextPrompt);

            warnings.Remove(!string.IsNullOrEmpty(textPrompt)
                ? textPrompt
                : string.Format(await _localizationService.GetResourceAsync("ShoppingCart.SelectAttribute"), name));
        }

        if (attribute.ValidationMinLength > 0)
            warnings.Remove(string.Format(await _localizationService.GetResourceAsync("ShoppingCart.TextboxMinimumLength"), name, attribute.ValidationMinLength.Value));
    }

    #endregion

    #region Overrides
```

**FIND** (lines 157–158)

```csharp
        _exchangeService = exchangeService;
    }
```

**REPLACE WITH**

```csharp
        _exchangeService = exchangeService;
        _orderPONumberService = orderPONumberService;
    }
```

**FIND** (line 111)

```csharp
    Lazy<IExchangeService> exchangeService) : base(catalogSettings,
```

**REPLACE WITH**

```csharp
    Lazy<IExchangeService> exchangeService,
    IOrderPONumberService orderPONumberService) : base(catalogSettings,
```

**FIND** (line 60)

```csharp
    protected readonly Lazy<IExchangeService> _exchangeService;
```

**REPLACE WITH**

```csharp
    protected readonly Lazy<IExchangeService> _exchangeService;
    protected readonly IOrderPONumberService _orderPONumberService;
```

### Change 10 — the box: filled in, and optional when it can wait

Depends on: 7. nop's cart page and the packname checkout both build their boxes here. The number is filled in only by the
requests that draw the boxes: the packname checkout asks for its cart lines at the same time as for the boxes, and two
requests writing the same attribute at once could save it twice.

**FILE** `Plugins/Nop.Plugin.CW.Core/Factories/ShoppingCartOverrideModelFactory.cs`

**FIND** (line 758)

```csharp
        return await PrepareCheckoutAttributeModelsAsync(cart);
```

**REPLACE WITH**

```csharp
        await PrefillOrderPONumberAsync(cart);

        return await PrepareCheckoutAttributeModelsAsync(cart);
```

**FIND** (lines 724–725)

```csharp
        await base.PrepareShoppingCartModelAsync(model, cart, isEditable, validateCheckoutAttributes, prepareAndDisplayOrderReviewData);
        model.HasItems = cart.Count != 0;
```

**REPLACE WITH**

```csharp
        //the cart lines are asked for beside the attribute boxes, so that request does not fill anything in: both would
        //save the number at once
        if (!loadItems)
            await PrefillOrderPONumberAsync(cart);

        await base.PrepareShoppingCartModelAsync(model, cart, isEditable, validateCheckoutAttributes, prepareAndDisplayOrderReviewData);
        model.HasItems = cart.Count != 0;
```

**FIND** (line 667)

```csharp
        var modelResult = await base.PrepareShoppingCartModelAsync(model, cart, isEditable, validateCheckoutAttributes, prepareAndDisplayOrderReviewData);
```

**REPLACE WITH**

```csharp
        //the cart page; the order summary of the checkout pages has no boxes
        if (isEditable)
            await PrefillOrderPONumberAsync(cart);

        var modelResult = await base.PrepareShoppingCartModelAsync(model, cart, isEditable, validateCheckoutAttributes, prepareAndDisplayOrderReviewData);
```

**FIND** (lines 172–178)

```csharp
        _orderTotalCalculationService = orderTotalCalculationService;
    }

    #endregion

    #region Utilities

```

**REPLACE WITH**

```csharp
        _orderTotalCalculationService = orderTotalCalculationService;
        _orderPONumberService = orderPONumberService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Fills in the order's PO number from the packname, before nop reads the checkout attributes the cart has
    /// </summary>
    /// <param name="cart">The cart shown</param>
    protected virtual async Task PrefillOrderPONumberAsync(IList<ShoppingCartItem> cart)
        => await _orderPONumberService.PrefillAsync(await _workContext.GetCurrentCustomerAsync(),
            (await _storeContext.GetCurrentStoreAsync()).Id, cart);

    /// <summary>
    /// nop's checkout attribute boxes, with the order's PO number shown as optional to a customer who may leave it for
    /// the approver
    /// </summary>
    /// <param name="cart">The cart shown</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the boxes
    /// </returns>
    protected override async Task<IList<ShoppingCartModel.CheckoutAttributeModel>> PrepareCheckoutAttributeModelsAsync(IList<ShoppingCartItem> cart)
    {
        var models = await base.PrepareCheckoutAttributeModelsAsync(cart);

        var storeId = (await _storeContext.GetCurrentStoreAsync()).Id;
        var attributeId = (await _orderPONumberService.GetAttributeAsync(storeId))?.Id;
        var model = attributeId == null ? null : models.FirstOrDefault(attribute => attribute.Id == attributeId);

        if (model is { IsRequired: true }
            && await _orderPONumberService.CanLeaveForApproverAsync((await _workContext.GetCurrentCustomerAsync()).Id, storeId))
        {
            model.IsRequired = false;
            model.TextPrompt = string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.OrderPONumber.LeaveForApprover"),
                !string.IsNullOrEmpty(model.TextPrompt) ? model.TextPrompt : model.Name);
        }

        return models;
    }

```

**FIND** (line 116)

```csharp
        ISettingService settingService) : base(addressSettings,
```

**REPLACE WITH**

```csharp
        ISettingService settingService,
        IOrderPONumberService orderPONumberService) : base(addressSettings,
```

**FIND** (line 57)

```csharp
    protected new readonly IOrderTotalCalculationOverrideService _orderTotalCalculationService;
```

**REPLACE WITH**

```csharp
    protected new readonly IOrderTotalCalculationOverrideService _orderTotalCalculationService;
    protected readonly IOrderPONumberService _orderPONumberService;
```

### Change 11 — typed text survives a reload of the boxes

Depends on: nothing. Four callbacks reload the boxes with the same lines; they now share one function. Two of the blocks
read the same (the address and the shipping method): the line numbers tell them apart.

**FILE** `Plugins/Nop.Plugin.CW.Core/Views/PackNameCheckout/_OrderSummary.cshtml`

**FIND** (lines 317–321)

```cshtml
                    PackNameCheckout.startRequest();
                    $(".packname-checkout-attributes").load('@Url.Action("CheckoutAttributes", "PackNameCheckout")',
                        function () {
                            PackNameCheckout.endRequest();
                        });
```

**REPLACE WITH**

```cshtml
                    reloadCheckoutAttributes();
```

**FIND** (lines 277–281)

```cshtml
                    PackNameCheckout.startRequest();
                    $(".packname-checkout-attributes").load('@Url.Action("CheckoutAttributes", "PackNameCheckout")',
                        function () {
                            PackNameCheckout.endRequest();
                        });
```

**REPLACE WITH**

```cshtml
                    reloadCheckoutAttributes();
```

**FIND** (lines 233–237)

```cshtml
                PackNameCheckout.startRequest();
                $(".packname-checkout-attributes").load('@Url.Action("CheckoutAttributes", "PackNameCheckout")',
                    function () {
                        PackNameCheckout.endRequest();
                    });
```

**REPLACE WITH**

```cshtml
                reloadCheckoutAttributes();
```

**FIND** (line 194)

```cshtml
    function updateShoppingCart(itemId) {
```

**REPLACE WITH**

```cshtml
    //Text boxes are saved with the form, not while they are typed in, so what was typed since the page was drawn is
    //carried over to the new boxes. The new boxes then post the form themselves, which saves it.
    function reloadCheckoutAttributes() {
        var $attributes = $('.packname-checkout-attributes');
        var typed = [];

        $attributes.find('input[type=text], textarea').each(function () {
            if (this.id && this.value !== this.defaultValue)
                typed.push({ id: this.id, value: this.value });
        });

        PackNameCheckout.startRequest();
        $attributes.load('@Url.Action("CheckoutAttributes", "PackNameCheckout")', function (response, status) {
            if (status !== 'error') {
                $.each(typed, function (i, box) {
                    $(document.getElementById(box.id)).val(box.value);
                });
            }

            PackNameCheckout.endRequest();
        });
    }

    function updateShoppingCart(itemId) {
```

**FIND** (lines 173–177)

```cshtml
                    PackNameCheckout.startRequest();
                    $(".packname-checkout-attributes").load('@Url.Action("CheckoutAttributes", "PackNameCheckout")',
                        function () {
                            PackNameCheckout.endRequest();
                        });
```

**REPLACE WITH**

```cshtml
                    reloadCheckoutAttributes();
```

### Change 12 — an exchange replacement takes the original order's number, and a re-order brings its own

Depends on: 7.

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`

**FIND** (line 1897)

```csharp
        await _genericAttributeService.SaveAttributeAsync(customer, NopCustomerDefaults.CheckoutAttributes, order.CheckoutAttributesXml, order.StoreId);
```

**REPLACE WITH**

```csharp
        await _genericAttributeService.SaveAttributeAsync(customer, NopCustomerDefaults.CheckoutAttributes, order.CheckoutAttributesXml, order.StoreId);

        //the PO number is now the order's, not one filled in for the cart that was open
        await _orderPONumberService.ForgetPrefillAsync(customer, order.StoreId);
```

**FIND** (line 288)

```csharp
        details.CheckoutAttributesXml = await _genericAttributeService.GetAttributeAsync<string>(details.Customer, NopCustomerDefaults.CheckoutAttributes, storeId);
```

**REPLACE WITH**

```csharp
        details.CheckoutAttributesXml = await _genericAttributeService.GetAttributeAsync<string>(details.Customer, NopCustomerDefaults.CheckoutAttributes, storeId);

        //these are the attributes of the customer's cart of today; the PO number is the original order's, never that cart's
        details.CheckoutAttributesXml = await _orderPONumberService.CopyOrderPONumberAsync(originalOrder, details.CheckoutAttributesXml);
```

**FIND** (lines 219–220)

```csharp
        _orderApprovalRepository = orderApprovalRepository;
    }
```

**REPLACE WITH**

```csharp
        _orderApprovalRepository = orderApprovalRepository;
        _orderPONumberService = orderPONumberService;
    }
```

**FIND** (line 151)

```csharp
        IRepository<OrderApproval> orderApprovalRepository) : base(currencySettings,
```

**REPLACE WITH**

```csharp
        IRepository<OrderApproval> orderApprovalRepository,
        IOrderPONumberService orderPONumberService) : base(currencySettings,
```

**FIND** (line 79)

```csharp
    protected readonly IRepository<OrderApproval> _orderApprovalRepository;
```

**REPLACE WITH**

```csharp
    protected readonly IRepository<OrderApproval> _orderApprovalRepository;
    protected readonly IOrderPONumberService _orderPONumberService;
```

### Change 13 — two more answers to a decision

Depends on: nothing.

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Approvals/OrderApprovalResult.cs`

**FIND** (line 56)

```csharp
    ChangedMeanwhile = 90
```

**REPLACE WITH**

```csharp
    ChangedMeanwhile = 90,

    /// <summary>
    /// The order must have a PO number before it is accepted, and has none
    /// </summary>
    PONumberRequired = 100,

    /// <summary>
    /// The PO number entered is shorter or longer than the store allows
    /// </summary>
    PONumberInvalid = 110
```

### Change 14 — accepting an order with its number

Depends on: 7, 13.

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Approvals/IOrderApprovalService.cs`

**FIND** (lines 147–152)

```csharp
    /// <param name="admin">The admin deciding</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderApprovalResult> AcceptByAdminAsync(int orderId, Customer admin);
```

**REPLACE WITH**

```csharp
    /// <param name="admin">The admin deciding</param>
    /// <param name="poNumber">The order's PO number as entered; empty keeps the one the order has</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderApprovalResult> AcceptByAdminAsync(int orderId, Customer admin, string poNumber);
```

**FIND** (lines 124–129)

```csharp
    /// <param name="token">The token from the link</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderApprovalResult> AcceptByTokenAsync(string token);
```

**REPLACE WITH**

```csharp
    /// <param name="token">The token from the link</param>
    /// <param name="poNumber">The order's PO number as entered; empty keeps the one the order has</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderApprovalResult> AcceptByTokenAsync(string token, string poNumber);
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Services/Approvals/OrderApprovalService.cs`

**FIND** (lines 689–694)

```csharp
    public virtual async Task<OrderApprovalResult> AcceptByAdminAsync(int orderId, Customer admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        return await DecideAsync(orderId, OrderApprovalStatus.Approved, await AdminNameAsync(admin), null, admin.Id, null, null);
    }
```

**REPLACE WITH**

```csharp
    public virtual async Task<OrderApprovalResult> AcceptByAdminAsync(int orderId, Customer admin, string poNumber)
    {
        ArgumentNullException.ThrowIfNull(admin);

        return await DecideAsync(orderId, OrderApprovalStatus.Approved, await AdminNameAsync(admin), null, admin.Id, null, null, poNumber);
    }
```

**FIND** (lines 670–671)

```csharp
            await DecidedByAsync(request), request.ApproverId, null, null, request.Id);
    }
```

**REPLACE WITH**

```csharp
            await DecidedByAsync(request), request.ApproverId, null, null, request.Id, poNumber);
    }
```

**FIND** (line 662)

```csharp
    public virtual async Task<OrderApprovalResult> AcceptByTokenAsync(string token)
```

**REPLACE WITH**

```csharp
    public virtual async Task<OrderApprovalResult> AcceptByTokenAsync(string token, string poNumber)
```

**FIND** (line 357)

```csharp
            //the approval is decided before the order moves, so the status-change guard sees an order no longer held
```

**REPLACE WITH**

```csharp
            //the number is checked before anything is decided, so a refusal leaves the order waiting as it was
            if (outcome == OrderApprovalStatus.Approved && await SetPONumberAsync(order, poNumber, decidedBy) is OrderApprovalResult refusal)
                return refusal;

            //the approval is decided before the order moves, so the status-change guard sees an order no longer held
```

**FIND** (lines 332–335)

```csharp
    /// <param name="requestId">The link used, which must still be live</param>
    protected virtual Task<OrderApprovalResult> DecideAsync(int orderId, OrderApprovalStatus outcome, string decidedBy,
        int? approverId, int? adminCustomerId, string comment, int? requestId)
    {
```

**REPLACE WITH**

```csharp
    /// <param name="requestId">The link used, which must still be live</param>
    /// <param name="poNumber">The PO number entered by who accepts</param>
    protected virtual Task<OrderApprovalResult> DecideAsync(int orderId, OrderApprovalStatus outcome, string decidedBy,
        int? approverId, int? adminCustomerId, string comment, int? requestId, string poNumber = null)
    {
```

**FIND** (lines 323–325)

```csharp
    /// <summary>
    /// Decides a pending approval: accepted, declined or expired
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Puts the PO number entered by who accepts on the order, with a note saying who entered it. The number stays if
    /// the order then cannot be released: it is still the order's number at the next try.
    /// </summary>
    /// <param name="order">The order</param>
    /// <param name="poNumber">The number entered</param>
    /// <param name="decidedBy">Who accepts</param>
    /// <returns>Why the order cannot be accepted; null when it can</returns>
    protected virtual async Task<OrderApprovalResult?> SetPONumberAsync(Order order, string poNumber, string decidedBy)
    {
        var previous = await _orderPONumberService.GetOrderPONumberAsync(order);

        switch (await _orderPONumberService.SetByApproverAsync(order, poNumber))
        {
            case OrderPONumberResult.Required:
                return OrderApprovalResult.PONumberRequired;

            case OrderPONumberResult.Invalid:
                return OrderApprovalResult.PONumberInvalid;

            case OrderPONumberResult.Changed:
                await _orderService.UpdateOrderAsync(order);

                var current = await _orderPONumberService.GetOrderPONumberAsync(order);
                await AddOrderNoteAsync(order, previous == null
                    ? string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.OrderPONumber.Note.Entered"), current, decidedBy)
                    : string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.OrderPONumber.Note.Changed"), previous, current, decidedBy));

                return null;

            default:
                return null;
        }
    }

    /// <summary>
    /// Decides a pending approval: accepted, declined or expired
    /// </summary>
```

**FIND** (line 77)

```csharp
        _orderProcessingService = orderProcessingService;
```

**REPLACE WITH**

```csharp
        _orderPONumberService = orderPONumberService;
        _orderProcessingService = orderProcessingService;
```

**FIND** (line 63)

```csharp
        IOrderProcessingOverrideService orderProcessingService,
```

**REPLACE WITH**

```csharp
        IOrderPONumberService orderPONumberService,
        IOrderProcessingOverrideService orderProcessingService,
```

**FIND** (line 45)

```csharp
    protected readonly IOrderProcessingOverrideService _orderProcessingService;
```

**REPLACE WITH**

```csharp
    protected readonly IOrderPONumberService _orderPONumberService;
    protected readonly IOrderProcessingOverrideService _orderProcessingService;
```

### Change 15 — the approver's page: model and factory

Depends on: 7, 13.

**FILE** `Plugins/Nop.Plugin.CW.Core/Models/Approvals/OrderApprovalReviewModel.cs`

**FIND** (lines 93–95)

```csharp
    /// <summary>
    /// Gets or sets the reason the approver gives when declining
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Gets or sets the name of the order's PO number; null when the store uses none
    /// </summary>
    public string PONumberName { get; set; }

    /// <summary>
    /// Gets or sets the order's PO number, or what the approver typed when the order could not be accepted
    /// </summary>
    public string PONumber { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the approver can enter or correct the PO number
    /// </summary>
    public bool CanEnterPONumber { get; set; }

    public bool PONumberRequired { get; set; }

    public int PONumberMaxLength { get; set; }

    /// <summary>
    /// Gets or sets the reason the approver gives when declining
    /// </summary>
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Factories/OrderApprovalModelFactory.cs`

**FIND** (line 296)

```csharp
            OrderApprovalResult.ReasonRequired => "Plugins.CW.Core.OrderApproval.Result.ReasonRequired",
```

**REPLACE WITH**

```csharp
            OrderApprovalResult.ReasonRequired => "Plugins.CW.Core.OrderApproval.Result.ReasonRequired",
            OrderApprovalResult.PONumberRequired => "Plugins.CW.Core.OrderApproval.Result.PONumberRequired",
            OrderApprovalResult.PONumberInvalid => "Plugins.CW.Core.OrderApproval.Result.PONumberInvalid",
```

**FIND** (lines 286–287)

```csharp
            await PrepareTotalsAsync(model, order, items, languageId);
        }
```

**REPLACE WITH**

```csharp
            await PrepareTotalsAsync(model, order, items, languageId);

            if (await _orderPONumberService.GetApproverEntryAsync(order) is OrderPONumberEntry entry)
            {
                model.PONumberName = entry.Name;
                model.PONumber = entry.PONumber;
                model.CanEnterPONumber = entry.CanEnter;
                model.PONumberRequired = entry.Required;
                model.PONumberMaxLength = entry.MaxLength;
            }
        }
```

**FIND** (line 89)

```csharp
        _orderApprovalService = orderApprovalService;
```

**REPLACE WITH**

```csharp
        _orderApprovalService = orderApprovalService;
        _orderPONumberService = orderPONumberService;
```

**FIND** (line 76)

```csharp
        IOrderApprovalService orderApprovalService,
```

**REPLACE WITH**

```csharp
        IOrderApprovalService orderApprovalService,
        IOrderPONumberService orderPONumberService,
```

**FIND** (line 59)

```csharp
    protected readonly IOrderApprovalService _orderApprovalService;
```

**REPLACE WITH**

```csharp
    protected readonly IOrderApprovalService _orderApprovalService;
    protected readonly IOrderPONumberService _orderPONumberService;
```

### Change 16 — the approver's page: action, view and styles

Depends on: 14, 15.

**FILE** `Plugins/Nop.Plugin.CW.Core/Controllers/OrderApprovalController.cs`

**FIND** (lines 75–80)

```csharp
    public virtual async Task<IActionResult> Accept(string token)
    {
        var result = await _orderApprovalService.AcceptByTokenAsync(token);
        var model = await _orderApprovalModelFactory.PrepareReviewModelAsync(token, result);

        return ReviewView(model);
```

**REPLACE WITH**

```csharp
    public virtual async Task<IActionResult> Accept(string token, string poNumber)
    {
        var result = await _orderApprovalService.AcceptByTokenAsync(token, poNumber);
        var model = await _orderApprovalModelFactory.PrepareReviewModelAsync(token, result);

        //an order not accepted keeps what was typed in the box
        if (model.CanEnterPONumber && !string.IsNullOrWhiteSpace(poNumber))
            model.PONumber = poNumber;

        return ReviewView(model);
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Views/OrderApproval/Review.cshtml`

**FIND** (line 157)

```cshtml
                    <form asp-route="@OrderApprovalDefaults.AcceptRouteName" asp-route-token="@Model.Token" method="post">
```

**REPLACE WITH**

```cshtml
                    <form asp-route="@OrderApprovalDefaults.AcceptRouteName" asp-route-token="@Model.Token" method="post">
                        @if (Model.CanEnterPONumber)
                        {
                            <div class="order-approval-po">
                                <label for="poNumber">
                                    @Model.PONumberName
                                    @if (Model.PONumberRequired)
                                    {
                                        <span class="required">*</span>
                                    }
                                </label>
                                <input type="text" id="poNumber" name="poNumber" value="@Model.PONumber" maxlength="@Model.PONumberMaxLength" required="@Model.PONumberRequired" autocomplete="off" />
                            </div>
                        }
```

**FIND** (line 53)

```cshtml
                <span>@T("Plugins.CW.Core.OrderApproval.Totals.Payable") <strong>@Model.Payable</strong></span>
```

**REPLACE WITH**

```cshtml
                <span>@T("Plugins.CW.Core.OrderApproval.Totals.Payable") <strong>@Model.Payable</strong></span>
                @if (!Model.CanEnterPONumber && !string.IsNullOrEmpty(Model.PONumber))
                {
                    <span>@Model.PONumberName <strong>@Model.PONumber</strong></span>
                }
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Content/Approvals/order-approval.css`

**FIND** (line 357)

```css
.order-approval-page textarea:focus-visible {
```

**REPLACE WITH**

```css
.order-approval-page input:focus-visible,
.order-approval-page textarea:focus-visible {
```

**FIND** (lines 311–313)

```css
.order-approval-page .order-approval-decline {
    margin-top: 10px;
}
```

**REPLACE WITH**

```css
.order-approval-page .order-approval-po {
    margin-bottom: 12px;
    text-align: left;
}

    .order-approval-page .order-approval-po label {
        display: block;
        margin: 0 0 5px;
    }

    .order-approval-page .order-approval-po input {
        display: block;
        width: 100%;
        height: auto;
        padding: 10px;
        border: 1px solid #ccd2d8;
        border-radius: 4px;
        font-size: 14px;
    }

.order-approval-page .order-approval-decline {
    margin-top: 10px;
}
```

### Change 17 — the Approval card of the admin order page

Depends on: 14. The box has no `name`, like the card's other inputs: it sits inside nop's order form. For the same
reason Enter in it does nothing, since it would press the first button of nop's form.

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Approvals/OrderApprovalAdminModel.cs`

**FIND** (lines 36–38)

```csharp
    /// <summary>
    /// The addresses the order waits for, as the box that changes them shows them
    /// </summary>
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Gets or sets a value indicating whether the admin can enter the order's PO number when approving it
    /// </summary>
    public bool CanEnterPONumber { get; set; }

    public string PONumberName { get; set; }

    public string PONumber { get; set; }

    public bool PONumberRequired { get; set; }

    public int PONumberMaxLength { get; set; }

    /// <summary>
    /// The addresses the order waits for, as the box that changes them shows them
    /// </summary>
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/OrderApprovalAdminModelFactory.cs`

**FIND** (lines 96–100)

```csharp
            var storeId = (await _orderService.GetOrderByIdAsync(orderId))?.StoreId ?? 0;

            if (storeId > 0)
                model.Suggestions = ApproverSuggestionModel.From(await _approverService.SearchApproversAsync(storeId));
        }
```

**REPLACE WITH**

```csharp
            var order = await _orderService.GetOrderByIdAsync(orderId);

            if (order?.StoreId > 0)
                model.Suggestions = ApproverSuggestionModel.From(await _approverService.SearchApproversAsync(order.StoreId));

            if (order != null && await _orderPONumberService.GetApproverEntryAsync(order) is { CanEnter: true } entry)
            {
                model.CanEnterPONumber = true;
                model.PONumberName = entry.Name;
                model.PONumber = entry.PONumber;
                model.PONumberRequired = entry.Required;
                model.PONumberMaxLength = entry.MaxLength;
            }
        }
```

**FIND** (line 52)

```csharp
        _orderApprovalService = orderApprovalService;
```

**REPLACE WITH**

```csharp
        _orderApprovalService = orderApprovalService;
        _orderPONumberService = orderPONumberService;
```

**FIND** (line 42)

```csharp
        IOrderApprovalService orderApprovalService,
```

**REPLACE WITH**

```csharp
        IOrderApprovalService orderApprovalService,
        IOrderPONumberService orderPONumberService,
```

**FIND** (line 28)

```csharp
    protected readonly IOrderApprovalService _orderApprovalService;
```

**REPLACE WITH**

```csharp
    protected readonly IOrderApprovalService _orderApprovalService;
    protected readonly IOrderPONumberService _orderPONumberService;
```

**FIND** (line 5)

```csharp
using Nop.Plugin.CW.Core.Services.Approvals;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Orders;
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/OrderApprovalAdminController.cs`

**FIND** (lines 96–100)

```csharp
    public virtual async Task<IActionResult> Approve(int orderId)
    {
        var admin = await _workContext.GetCurrentCustomerAsync();

        return await AnswerAsync(await _orderApprovalService.AcceptByAdminAsync(orderId, admin));
```

**REPLACE WITH**

```csharp
    public virtual async Task<IActionResult> Approve(int orderId, string poNumber)
    {
        var admin = await _workContext.GetCurrentCustomerAsync();

        return await AnswerAsync(await _orderApprovalService.AcceptByAdminAsync(orderId, admin, poNumber));
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/OrderApprovalAdmin/Default.cshtml`

**FIND** (line 75)

```cshtml
            @*No name attributes: these inputs sit inside nop's order form, and must not be posted with it*@
```

**REPLACE WITH**

```cshtml
            @*No name attributes: these inputs sit inside nop's order form, and must not be posted with it*@
            @if (Model.CanEnterPONumber)
            {
                <div class="form-group row">
                    <div class="col-md-3">
                        <label class="col-form-label" for="cw-approval-po-number">
                            @Model.PONumberName
                            @if (Model.PONumberRequired)
                            {
                                <span class="required">*</span>
                            }
                        </label>
                    </div>
                    <div class="col-md-9"><input type="text" id="cw-approval-po-number" class="form-control" autocomplete="off" maxlength="@Model.PONumberMaxLength" value="@Model.PONumber" /></div>
                </div>
            }
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Content/Admin/Approvals/admin.order.approval.js`

**FIND** (lines 49–50)

```javascript
            post($cfg.data('approveUrl'), {}, $cfg.data('confirmApprove'));
        });
```

**REPLACE WITH**

```javascript
            post($cfg.data('approveUrl'), { poNumber: $('#cw-approval-po-number').val() || '' }, $cfg.data('confirmApprove'));
        });

        //Enter would press the first button of nop's order form
        $card.on('keydown.cwapproval', '#cw-approval-po-number', function (e) {
            if (e.key === 'Enter')
                e.preventDefault();
        });
```

### Change 18 — a packname order's admin page shows its checkout attributes

Depends on: nothing. nop shows them under its products card, which CW replaces for a packname order, so today that page
shows none: not only the PO number is missing.

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Orders/AdminPackNameOrderDetailsModel.cs`

**FIND** (line 16)

```csharp
    public AdminPackNameOrderSettlementModel SettlementTotals { get; set; }
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Gets or sets the order's checkout attributes as nop wrote them (HTML, already encoded); null for a vendor, who
    /// does not see them on nop's page either
    /// </summary>
    public string CheckoutAttributeInfo { get; set; }

    public AdminPackNameOrderSettlementModel SettlementTotals { get; set; }
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Components/PackNameOrderAdminDetailsViewComponent.cs`

**FIND** (lines 24–26)

```csharp
            return Content(string.Empty);

        return View(model);
```

**REPLACE WITH**

```csharp
            return Content(string.Empty);

        model.CheckoutAttributeInfo = orderModel.IsLoggedInAsVendor ? null : orderModel.CheckoutAttributeInfo;

        return View(model);
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/PackNameOrderAdminDetails/Default.cshtml`

**FIND** (line 18)

```cshtml
@foreach (var group in Model.Groups)
```

**REPLACE WITH**

```cshtml
@if (!string.IsNullOrEmpty(Model.CheckoutAttributeInfo))
{
    <nop-card asp-name="packname-order-checkout-attributes" asp-icon="fas fa-list-ul" asp-title="@T("Plugins.CW.Core.PackNameCheckout.CheckoutAttributes")" asp-hide-block-attribute-name="@hidePackNameBlockAttributeName" asp-hide="@hidePackNameBlock" asp-advanced="false">
        <div class="card-body">
            @Html.Raw(Model.CheckoutAttributeInfo)
        </div>
    </nop-card>
}

@foreach (var group in Model.Groups)
```

### Change 19 — settings: model, factory and saves

Depends on: 1, 7.

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Settings/MultiStoreSettingsModel.cs`

**FIND** (lines 280–281)

```csharp
    #region Self-registration

```

**REPLACE WITH**

```csharp
    #region Order PO number

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId")]
    public int OrderPONumberAttributeId { get; set; }
    public bool OrderPONumberAttributeId_OverrideForStore { get; set; }
    public IList<SelectListItem> AvailableOrderPONumberAttributes { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberByApprover")]
    public bool OrderPONumberByApprover { get; set; }
    public bool OrderPONumberByApprover_OverrideForStore { get; set; }

    #endregion

    #region Self-registration

```

**FIND** (line 20)

```csharp
        RegistrationSubsidyIds = new List<int>();
```

**REPLACE WITH**

```csharp
        AvailableOrderPONumberAttributes = new List<SelectListItem>();
        RegistrationSubsidyIds = new List<int>();
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CWSettingModelFactory.cs`

**FIND** (line 227)

```csharp
        //how the registration form shows the department and the subsidy
```

**REPLACE WITH**

```csharp
        //the attributes that can hold the PO number; one that no longer can drops off the picker, so the next save forgets it
        model.AvailableOrderPONumberAttributes.Add(new SelectListItem
        {
            Value = "0",
            Text = await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId.None")
        });
        foreach (var attribute in await _orderPONumberService.GetUsableAttributesAsync(storeId))
            model.AvailableOrderPONumberAttributes.Add(new SelectListItem { Value = attribute.Id.ToString(), Text = attribute.Name });

        //how the registration form shows the department and the subsidy
```

**FIND** (line 205)

```csharp
            model.RegistrationSubsidyIds = storeSettings.RegistrationSubsidyIds;
```

**REPLACE WITH**

```csharp
            model.OrderPONumberAttributeId_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.OrderPONumberAttributeId, storeId);
            model.OrderPONumberByApprover_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.OrderPONumberByApprover, storeId);

            model.RegistrationSubsidyIds = storeSettings.RegistrationSubsidyIds;
```

**FIND** (line 43)

```csharp
        _localizationService = localizationService;
```

**REPLACE WITH**

```csharp
        _localizationService = localizationService;
        _orderPONumberService = orderPONumberService;
```

**FIND** (line 35)

```csharp
        ILocalizationService localizationService,
```

**REPLACE WITH**

```csharp
        ILocalizationService localizationService,
        IOrderPONumberService orderPONumberService,
```

**FIND** (line 23)

```csharp
    protected readonly ILocalizationService _localizationService;
```

**REPLACE WITH**

```csharp
    protected readonly ILocalizationService _localizationService;
    protected readonly IOrderPONumberService _orderPONumberService;
```

**FIND** (line 5)

```csharp
using Nop.Plugin.CW.Core.Services.Shipping;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Shipping;
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs`

The first block is the *Default settings* save, the second the store's own.

**FIND** (line 3276)

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.ApprovalExpiryDays, model.ApprovalExpiryDays_OverrideForStore, storeId, false);
```

**REPLACE WITH**

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.ApprovalExpiryDays, model.ApprovalExpiryDays_OverrideForStore, storeId, false);

            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.OrderPONumberAttributeId, model.OrderPONumberAttributeId_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.OrderPONumberByApprover, model.OrderPONumberByApprover_OverrideForStore, storeId, false);
```

**FIND** (line 2990)

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.ApprovalExpiryDays, model.ApprovalExpiryDays_OverrideForStore, storeId, false);
```

**REPLACE WITH**

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.ApprovalExpiryDays, model.ApprovalExpiryDays_OverrideForStore, storeId, false);

            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.OrderPONumberAttributeId, model.OrderPONumberAttributeId_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.OrderPONumberByApprover, model.OrderPONumberByApprover_OverrideForStore, storeId, false);
```

### Change 20 — settings: the *Order PO number* card

Depends on: 19. The row about the approver shows only while an attribute is chosen and order approvals are on.

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/_StoreSettings.cshtml`

**FIND** (line 854)

```cshtml
    $panel.on('change.stset', FORM + ' input[type=checkbox]', applySettingVisibility);
```

**REPLACE WITH**

```cshtml
    $panel.on('change.stset', FORM + ' input[type=checkbox]', applySettingVisibility);
    $panel.on('change.stset', '#' + ids.orderPONumberAttribute, applySettingVisibility);
```

**FIND** (line 769)

```cshtml
        toggleRow('#pnlApprovalSettings', isChecked('approvalsEnable'));
```

**REPLACE WITH**

```cshtml
        toggleRow('#pnlApprovalSettings', isChecked('approvalsEnable'));

        //Order PO number card
        toggleRow('#pnlOrderPONumberByApprover', isChecked('approvalsEnable') && Number($('#' + ids.orderPONumberAttribute).val()) > 0);
```

**FIND** (line 688)

```cshtml
        ["approvalsEnable"]              = Html.IdFor(model => model.ApprovalsEnable).ToString()
```

**REPLACE WITH**

```cshtml
        ["approvalsEnable"]              = Html.IdFor(model => model.ApprovalsEnable).ToString(),
        ["orderPONumberAttribute"]       = Html.IdFor(model => model.OrderPONumberAttributeId).ToString()
```

**FIND** (line 623)

```cshtml
        <nop-card asp-name="register-defaults" asp-icon="fas fa-user" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.Registration")" asp-hide-block-attribute-name="@hideRegisterBlockAttributeName" asp-hide="@hideRegisterBlock" asp-advanced="false">
```

**REPLACE WITH**

```cshtml
        <nop-card asp-name="order-po-number-defaults" asp-icon="fas fa-file-invoice" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberSection")" asp-hide-block-attribute-name="@hideOrderPONumberBlockAttributeName" asp-hide="@hideOrderPONumberBlock" asp-advanced="false">
            <div class="card-body">
                <div class="form-group row">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="OrderPONumberAttributeId_OverrideForStore" asp-input="OrderPONumberAttributeId" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="OrderPONumberAttributeId" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="OrderPONumberAttributeId" asp-items="Model.AvailableOrderPONumberAttributes" />
                        <span asp-validation-for="OrderPONumberAttributeId"></span>
                    </div>
                </div>
                <div class="form-group row" id="pnlOrderPONumberByApprover">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="OrderPONumberByApprover_OverrideForStore" asp-input="OrderPONumberByApprover" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="OrderPONumberByApprover" />
                    </div>
                    <div class="col-md-9">
                        <nop-editor asp-for="OrderPONumberByApprover" />
                        <span asp-validation-for="OrderPONumberByApprover"></span>
                    </div>
                </div>
            </div>
        </nop-card>
        <nop-card asp-name="register-defaults" asp-icon="fas fa-user" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.Registration")" asp-hide-block-attribute-name="@hideRegisterBlockAttributeName" asp-hide="@hideRegisterBlock" asp-advanced="false">
```

**FIND** (line 25)

```cshtml
    var hideApprovalsBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideApprovalsBlockAttributeName);
```

**REPLACE WITH**

```cshtml
    var hideApprovalsBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideApprovalsBlockAttributeName);

    const string hideOrderPONumberBlockAttributeName = "MultiStoreSettings.HideOrderPONumberBlock";
    var hideOrderPONumberBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideOrderPONumberBlockAttributeName);
```

**FILE** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/Settings.cshtml`

**FIND** (line 540)

```cshtml
        toggleRow('#pnlApprovalSettings', isChecked('@Html.IdFor(model => model.ApprovalsEnable)'));
```

**REPLACE WITH**

```cshtml
        toggleRow('#pnlApprovalSettings', isChecked('@Html.IdFor(model => model.ApprovalsEnable)'));
        toggleRow('#pnlOrderPONumberByApprover', isChecked('@Html.IdFor(model => model.ApprovalsEnable)') && Number($('#@Html.IdFor(model => model.OrderPONumberAttributeId)').val()) > 0);
```

**FIND** (line 493)

```cshtml
        $('#cw-default-settings-form').on('change', 'input[type=checkbox]', applySettingVisibility);
```

**REPLACE WITH**

```cshtml
        $('#cw-default-settings-form').on('change', 'input[type=checkbox]', applySettingVisibility);
        $('#@Html.IdFor(model => model.OrderPONumberAttributeId)').on('change', applySettingVisibility);
```

**FIND** (lines 482–483)

```cshtml
                    </nop-card>
                </nop-cards>
```

**REPLACE WITH**

```cshtml
                    </nop-card>
                    <nop-card asp-name="order-po-number-defaults" asp-icon="fas fa-file-invoice" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberSection")" asp-hide-block-attribute-name="@hideOrderPONumberBlockAttributeName" asp-hide="@hideOrderPONumberBlock" asp-advanced="false">
                        <div class="card-body">
                            <div class="form-group row">
                                <div class="col-md-3"><nop-label asp-for="OrderPONumberAttributeId" /></div>
                                <div class="col-md-9">
                                    <nop-select asp-for="OrderPONumberAttributeId" asp-items="Model.AvailableOrderPONumberAttributes" />
                                    <span asp-validation-for="OrderPONumberAttributeId"></span>
                                </div>
                            </div>
                            <div class="form-group row" id="pnlOrderPONumberByApprover">
                                <div class="col-md-3"><nop-label asp-for="OrderPONumberByApprover" /></div>
                                <div class="col-md-9">
                                    <nop-editor asp-for="OrderPONumberByApprover" />
                                    <span asp-validation-for="OrderPONumberByApprover"></span>
                                </div>
                            </div>
                        </div>
                    </nop-card>
                </nop-cards>
```

**FIND** (line 30)

```cshtml
    var hideApprovalsBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideApprovalsBlockAttributeName);
```

**REPLACE WITH**

```cshtml
    var hideApprovalsBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideApprovalsBlockAttributeName);

    const string hideOrderPONumberBlockAttributeName = "MultiStoreSettings.HideOrderPONumberBlock";
    var hideOrderPONumberBlock = await genericAttributeService.GetAttributeAsync<bool>(customer, hideOrderPONumberBlockAttributeName);
```

### Change 21 — the text, and its installation

Depends on: nothing.

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderPONumberLocaleResources.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The text of the order's PO number, installed with the plugin's other resources
/// </summary>
public static class OrderPONumberLocaleResources
{
    /// <summary>
    /// Every resource of the order's PO number, by key
    /// </summary>
    public static Dictionary<string, string> Resources => new()
    {
        //store settings, Order PO number card
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberSection"] = "Order PO number",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId"] = "Checkout attribute for the PO number",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId.Hint"] = "The checkout attribute (Catalog, Attributes, Checkout attributes) the customer types the order's PO number in. Only one-line text boxes shown on every order can be chosen: not limited to shippable products, and without a condition. Whether the number is required, and its length, are set on the attribute. Stores with different rules need an attribute each, limited to the store. The box is filled in with the packname's PO number when the order is for one packname.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId.None"] = "None (orders have no PO number of their own)",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberByApprover"] = "The approver can enter it",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberByApprover.Hint"] = "The approver of an order can enter its PO number, or correct it, when accepting the order. If the number is required, a customer whose branch or department has an approval rule can leave it empty at checkout, and the order cannot be accepted without it. An order that turns out to need no approval (under the rule's amount, paid another way, or with the replacement of a return) can then be placed without a number.",

        //checkout
        ["Plugins.CW.Core.OrderPONumber.LeaveForApprover"] = "{0} (or leave it empty for your approver to enter)",

        //order notes
        ["Plugins.CW.Core.OrderPONumber.Note.Entered"] = "PO number {0} entered by {1}.",
        ["Plugins.CW.Core.OrderPONumber.Note.Changed"] = "PO number changed from {0} to {1} by {2}.",

        //approver's page and admin order page
        ["Plugins.CW.Core.OrderApproval.Result.PONumberRequired"] = "Please enter the PO number before you accept the order.",
        ["Plugins.CW.Core.OrderApproval.Result.PONumberInvalid"] = "This PO number is too short or too long. Please check it.",
        ["Plugins.CW.Core.Admin.OrderApproval.Result.PONumberRequired"] = "Please enter the PO number before you approve the order.",
        ["Plugins.CW.Core.Admin.OrderApproval.Result.PONumberInvalid"] = "This PO number is shorter or longer than its checkout attribute allows."
    };
}
```

**FILE** `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**FIND** (line 2332)

```csharp
        await _localizationService.AddOrUpdateLocaleResourceAsync(SelfRegistrationLocaleResources.Resources);
```

**REPLACE WITH**

```csharp
        await _localizationService.AddOrUpdateLocaleResourceAsync(SelfRegistrationLocaleResources.Resources);
        await _localizationService.AddOrUpdateLocaleResourceAsync(OrderPONumberLocaleResources.Resources);
```

**FIND** (line 13)

```csharp
using Nop.Plugin.CW.Core.Services.Registration;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Registration;
```

### Change 22 — the plugin version

Depends on: 21. The update installs the text. No migration.

**FILE** `Plugins/Nop.Plugin.CW.Core/plugin.json`

**FIND** (line 5)

```json
  "Version": "2026_12_14_DATA_0.8",
```

**REPLACE WITH**

```json
  "Version": "2026_12_22_DATA_0.9",
```

---

## 6. Unit tests

Written, and passing in the repository (1,374 in CW.Core, 86 of them new). With a review fix
taken out again, its test fails. They go into `Tests/CW.Tests/Core/` with the changes.

| File | Cases |
|---|---|
| `Helpers/OrderPONumberHelperTests.cs` (new) | when the box follows the packname and when it is left alone; which attributes fit; cleaning a number; its length; only its own row of the description changes, encoded as nop encodes it |
| `Services/Orders/OrderPONumberServiceTests.cs` (new, with nop's own attribute parser) | the store's attribute while it fits; the picker; filled in, following and cleared; typed or emptied is kept; nothing filled in for several packnames, no number, or a switch off; who can leave it; the replacement order's number; the approver's entry, correction, empty box, wrong length, and setting off |
| `Services/Orders/OrderPONumberCartTests.cs` (new) | nop's messages taken out only for this attribute and only when it can wait; the pre-fill forgotten only with the checkout attributes; the box shown as optional; the same through nop's own cart check; forgotten at sign-in; only the requests that draw the boxes fill them in |
| `Services/Orders/OrderPONumberOrderTests.cs` (new) | a replacement order takes the original's number; a re-order brings its own |
| `Services/Approvals/OrderApprovalPONumberTests.cs` (new) | refused before anything is decided; saved before the release, with its note; kept when the release fails; never asked on decline; entered from the e-mail link; every result has an admin text |
| `Controllers/OrderApprovalControllerPONumberTests.cs` (new) | what was typed stays in the box |
| `Infrastructure/ServiceCycleTests.cs` (new) | no service needs itself, through CW's and nop's services. The suite had no such check |
| `Services/Approvals/OrderApprovalRuleServiceTests.cs`, `Factories/OrderApprovalReviewModelTests.cs`, `Factories/OrderApprovalStatusModelTests.cs` (changed) | whether a customer has a rule; the page's PO number and messages; the new constructor parameter |

---

## 7. Checks before the dev-site run

1. Build with the Razor views; the whole unit suite, CW.Core and the other plugins.
2. Empty `Presentation/Nop.Web/wwwroot/bundles` (a `.js` and a `.css` file change).
3. Restart, and confirm the plugin updated to `2026_12_22_DATA_0.9`: the card's text shows as text, not as keys.

---

## 8. Test plan (dev site)

**Side effects.** One checkout attribute "PO number" is created; it stays, limited to the test store and no longer required.
Settings of one test store are changed and restored; the PO number of two test packnames is set;
about twelve test orders are placed, with their e-mails queued. Nothing is deleted.

| # | Step | Expected |
|---|---|---|
| T1 | Open both settings pages | The card shows; only fitting text boxes are offered ("Gift wrapping", a dropdown, is not); the approver row shows only with an attribute chosen and Approvals on |
| T2 | **Feature off:** attribute *None*, place a packname order | Checkout, order and approval pages as before |
| T3 | Attribute chosen and required, cart for one packname with a PO number | Box filled in on the packname checkout |
| T4 | Switch to another packname; then a cart for two packnames | The box follows; then it is empty |
| T5 | Type a number, then change a quantity, an address and the shipping method | The typed number stays each time, and is on the placed order |
| T6 | Customer without a rule, box empty, *Checkout* | Refused, as nop does |
| T7 | Customer with a rule, approver may enter it, box empty | The box says it can be left; the order is placed and held |
| T8 | Approver's page: accept with the box empty (the browser's own check bypassed) | Refused with the message; the order still waits |
| T9 | Approver's page: enter a number, accept | Released; the number on the order pages and the invoice; the order note |
| T10 | Another held order from the admin Approval card: approve empty, then with a number; press Enter in the box | Message; released; Enter does nothing |
| T11 | A held order with a number: the approver corrects it | Note "changed from … to …"; one row on the order page |
| T12 | "The approver can enter it" off, held order | The number shows as text; accept asks for nothing |
| T13 | Decline a held order without a number | Declined without asking for it |
| T14 | Admin page of a packname order | The checkout attributes card shows, "Gift wrapping" included |
| T15 | Exchange: replacement of an order with a number | The replacement order has the same number |
| T16 | **Feature off:** PackName off, and the packname PO number field off | The box is there, on nop's cart page when PackName is off, and is not filled in |
| T17 | **Feature off:** Approvals off with a required attribute | The number is asked for at checkout |
| T18 | Box filled in, not ordered; sign out and in, open the checkout (Eduardo signs in, private window) | Filled in again |
| T19 | Cart for two packnames: remove the lines of one | The box is filled in with the other's number; one saved row (SQL) |
| T20 | Decline a held order that has a number; its lines go back to the cart | The number is in the box |
| T21 | A replacement ordered through the cart | It takes the number in the cart |
| T22 | Override both settings for one store, then clear the override | The store follows its own values, then the default ones |
| T23 | T7 while impersonating the customer | The same |
| T24 | PayPal chosen, required number left empty by a customer without a rule | Stopped on the payment page before any payment. No PayPal sign-in; skipped if PayPal is not set up on the test store |

---

## 9. At closure (documents, after Eduardo approves)

- `CWPlans/Order_Approval_Analysis.md`: the approver's entry. `CWPlans/PackName_Order_Shipments.md`: the order's number
  beside the line's.
- `CWPlans/Feature_Toggles_Reference.md`: the readers of T2, T16 and T17.
- `CLAUDE.md` §10.3 (the cart messages recognised by their text), §13.1, §13.4, §15.1, §15.3 and the CW.Core row of §3.2.
- Odoo reference §7 P30, the integration guide, the manager's questions and the next-chat starter: the number exists on
  the order; the Odoo field is still to be named.
- This spec moves to `CWPlans/Deprecated/`.

---

## 10. Independent review

By a reviewer who had not seen it written, 2026-12-22. Nothing high. All findings are in the text above.

| # | Finding | What was done |
|---|---|---|
| F1 | A sign-in replaces the customer's checkout attributes, so a filled-in box came back empty and stayed empty | Change 9: forgotten at sign-in |
| F2 | The packname checkout asks for lines and boxes at once, and both requests could save the number, leaving two rows | Change 10: only the request that draws the boxes fills them in. The reviewer proposed a flag; this needs none |
| F3 | A re-order kept the memory of an earlier cart | Change 12 |
| F4 | §3.4 was wrong for a replacement ordered through the cart | §3.4, §3.5 and the setting's hint |
| F5 | The gap in §3.5 is a choice, not a necessity | §3.5 says so. It is part of option 1 as approved, so it is not asked again |
| F6–F8 | T3 could not be run on nop's cart page; the emptied box; default value and two tabs | §3.2, §3.5, §8 |
| Tests | The call that removes the messages, nop's own text, the replacement, the e-mail link | §6 |
| PayPal | Not confirmed whether it checks the cart before payment | It does: its script runs nop's cart check before it creates the payment |
