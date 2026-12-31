# CW.Core — finish an exchange for a customer of another store (Q10)

**Date:** 2026-12-31. **State:** approved by Eduardo and applied on 2026-12-31; dev-site run passed the same day, except T7, which was not run (§9). **Version:** `2026_12_31_DATA_0.15` (one table, five texts), so the plugin update must run.

Decision Q10 (`Manager_Questions_4.1_Gaps.md`; Open Items 2.1.2): build it. The *Impersonate* button of a return works today only when the return belongs to the store the administrator is on. For another store it sends the browser to an address that does not exist.

## 1. How it works

The replacement waits in the cart of the return's store. Each store has its own web address, and staff signed in on one are visitors on the other.

1. On the return, staff press **Impersonate**. For a return of the same store nothing changes: the customer's cart opens.
2. For another store, the browser follows a link to that store, `https://<other store>/impersonation/<token>`. It signs the member of staff in there, starts acting as the customer and opens the cart.
3. They finish the checkout and press nop's **Finish session**.
4. They are signed out of the other store and go back to the **return**, on the store they came from.

**The link** is random and works **once**, for **5 minutes**, only on its own store. Its table keeps only a hash of it. When it is used, everything is checked again: the member of staff can still sign in and still has nop's impersonation permission, the customer is active, the store is open to them, and only an administrator can act as an administrator.

## 2. Differences from 4.1

| | 4.1 | Here |
|---|---|---|
| Asking the other store | A web call to the other store's API | None: the stores share one database |
| Token | 30 minutes, reusable, stored as text | 5 minutes, one use, stored as a hash |
| Where the link leads | An address inside the link, which could send staff to any site | Always the cart |
| When finished | The customer's page | The return, where staff started |
| Old tokens | Daily clean-up task | No task: a new link deletes the person's earlier ones, and finishing deletes the last |

## 3. What else changes, and the limits

- **The impersonation permission now counts on returns.** Today anyone who may edit returns can use this button, even without nop's *Customers. Allow impersonation* permission. After the change the button is hidden for them and the action refuses. Give the permission to the staff who finish exchanges.
- **A refusal keeps staff on the return** and says why. Today it goes to the list.
- **A closed store is refused before anything starts**, on the same store too. The customer would see only the "Store closed" page, which has no *Finish session* link. A customer allowed to enter a closed store is not refused.
- **Staff who already act as somebody else are refused.** Today an administrator who acts as another administrator opens the wrong cart.
- **Finishing always signs staff out of the other store**, also when they were signed in there before. This way no administrator stays signed in there by accident.
- **The link uses the sign-in of the first store.** The other store's own sign-in rules (a second factor, SSO only) are not asked again.
- **Until they finish, staff are the customer on every store**, the first one included. nop keeps this on the customer record, not in the browser. It is the same today with nop's own button.
- **Finishing on the first store** instead of the other one works and opens the return, but leaves them signed in on the other store until the browser closes or the next session there is finished.
- **Both stores need a correct *Store URL* and *Host values*** (*Configuration › Stores*). A store whose URL opens a different store refuses the link.
- **The way back shows *Back to list***, also when staff had opened the return from its order.
- **Not in this change:** nop's *Impersonate* button on the customer page still opens the store the administrator is on.

## 4. Features switched off, and dead code

| Switch | Effect |
|---|---|
| Exchanges off | The button and the link still work. An exchange approved before the switch went off must be finished (`Feature_Toggles_Reference.md` §1.4) |
| PackName, Subsidy, Credit notes, Bulk ordering, Approvals | Not read. The cart that opens follows the switches of its own store, as for the customer |
| Store only for signed-in customers | The link still works: it signs the member of staff in |

**Removed with these changes:** the unfinished token request and its commented-out block, the class `ImpersonateTokenAPIModel`, two customer attribute names nothing else uses, and two unused services of `ReturnsController`. The table `CORE_EX_ImpersonationToken` is empty on every site, because nothing ever wrote to it. The update drops it and creates it with the new columns.

## 5. Changes

23 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. The link's record

`Plugins/Nop.Plugin.CW.Core/Domain/Exchanges/ImpersonationToken.cs`

**REPLACE THE WHOLE FILE**

```csharp
using Nop.Core;

namespace Nop.Plugin.CW.Core.Domain.Exchanges;

/// <summary>
/// The link that lets a member of staff act as a customer on that customer's own store, and the session it opened
/// </summary>
/// <remarks>
/// A member of staff has one at a time: creating a link deletes their earlier ones, and finishing the session deletes
/// the record, so the table needs no clean-up.
/// </remarks>
public class ImpersonationToken : BaseEntity
{
    /// <summary>
    /// Gets or sets the SHA-256 hash of the link's token; the token itself is never stored
    /// </summary>
    public string TokenHash { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the member of staff who asked for the link
    /// </summary>
    public int OwnerId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the customer they act as
    /// </summary>
    public int CustomerId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the store the link opens
    /// </summary>
    public int StoreId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the store the link was asked for on
    /// </summary>
    public int OriginStoreId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the return request the member of staff goes back to
    /// </summary>
    public int ReturnRequestId { get; set; }

    /// <summary>
    /// Gets or sets the date and time the link was created
    /// </summary>
    public DateTime CreatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time the link was used; null while it can still be used
    /// </summary>
    public DateTime? UsedOnUtc { get; set; }
}
```

### 2. The table's columns

`Plugins/Nop.Plugin.CW.Core/Data/Mapping/Exchanges/ImpersonationTokenBuilder.cs`

**REPLACE THE WHOLE FILE**

```csharp
using FluentMigrator.Builders.Create.Table;
using Nop.Data.Mapping.Builders;
using Nop.Plugin.CW.Core.Domain.Exchanges;

namespace Nop.Plugin.CW.Core.Data.Mapping.Exchanges;

public class ImpersonationTokenBuilder : NopEntityBuilder<ImpersonationToken>
{
    public override void MapEntity(CreateTableExpressionBuilder table)
    {
        table.WithColumn(nameof(ImpersonationToken.Id)).AsInt32().PrimaryKey().Identity()
            .WithColumn(nameof(ImpersonationToken.TokenHash)).AsString(64).NotNullable()
            .WithColumn(nameof(ImpersonationToken.OwnerId)).AsInt32().NotNullable()
            .WithColumn(nameof(ImpersonationToken.CustomerId)).AsInt32().NotNullable()
            .WithColumn(nameof(ImpersonationToken.StoreId)).AsInt32().NotNullable()
            .WithColumn(nameof(ImpersonationToken.OriginStoreId)).AsInt32().NotNullable()
            .WithColumn(nameof(ImpersonationToken.ReturnRequestId)).AsInt32().NotNullable()
            .WithColumn(nameof(ImpersonationToken.CreatedOnUtc)).AsDateTime2().NotNullable()
            .WithColumn(nameof(ImpersonationToken.UsedOnUtc)).AsDateTime2().Nullable();
    }
}
```

### 3. The migration's version

`Plugins/Nop.Plugin.CW.Core/Data/MigrationVersions.cs`

**REPLACE**, line 42

**FIND**

```csharp
    public const string PackNameOrderDeliveryDetails = "2026/12/01 12:00:00";
```

**WITH**

```csharp
    public const string PackNameOrderDeliveryDetails = "2026/12/01 12:00:00";

    /// <summary>
    /// CORE_EX_ImpersonationToken with the columns of the link to another store, on a database installed before them
    /// </summary>
    public const string ImpersonationTokenLink = "2026/12/31 12:00:00";
```

### 4. The table on an installed site

`Plugins/Nop.Plugin.CW.Core/Data/Migrations/Exchanges/ImpersonationTokenLinkMigration.cs`

**ADD A NEW FILE**

```csharp
using FluentMigrator;
using FluentMigrator.Builders.Create.Table;
using Nop.Data.Extensions;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Exchanges;

namespace Nop.Plugin.CW.Core.Data.Migrations;

/// <summary>
/// Creates CORE_EX_ImpersonationToken again on a database installed when it had other columns
/// </summary>
/// <remarks>
/// Nothing wrote to the table before these columns, so it is empty and is dropped rather than changed column by column.
/// An installation creates it from <see cref="SchemaMigration"/> and nop marks this migration as applied without running
/// it; a table that already has the new columns is left alone.
/// </remarks>
[NopMigration(MigrationVersions.ImpersonationTokenLink, "CW.Core CORE_EX_ImpersonationToken link columns", MigrationProcessType.Update)]
public class ImpersonationTokenLinkMigration : Migration
{
    public override void Up()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(ImpersonationToken));

        if (Schema.Table(table).Exists())
        {
            if (Schema.Table(table).Column(nameof(ImpersonationToken.TokenHash)).Exists())
                return;

            Delete.Table(table);
        }

        //not nop's CreateTableIfNotExists: it asks the database, where the table is still there until this migration has run
        ((CreateTableExpressionBuilder)Create.Table(table)).RetrieveTableExpressions(typeof(ImpersonationToken));
    }

    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(ImpersonationToken));

        if (Schema.Table(table).Exists())
            Delete.Table(table);
    }
}
```

### 5. Two attribute names nothing uses any more

`Plugins/Nop.Plugin.CW.Core/Domain/Customers/ExtendedCustomerAttributeNames.cs`

**REPLACE**, lines 5–8

**FIND**

```csharp
    public static string ImpersonationOriginStore = "ImpersonationOriginStore";
    public static string ImpersonationToken = "CW_ImpersonationToken";

    /// <summary>
```

**WITH**

```csharp
    /// <summary>
```

### 6. The helper serves both kinds of link

`Plugins/Nop.Plugin.CW.Core/Helpers/OrderApprovalTokenHelper.cs`

**REPLACE**, line 8

**FIND**

```csharp
/// The tokens of the approval links: random, URL-safe, stored only as a hash
```

**WITH**

```csharp
/// The tokens of the approval links and of the links to another store: random, URL-safe, stored only as a hash
```

### 7. The contract

`Plugins/Nop.Plugin.CW.Core/BusinessLogic/ICustomersLogic.cs`

**REPLACE THE WHOLE FILE**

```csharp
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.BusinessLogic;

/// <summary>
/// Lets a member of staff act as the customer of a return to finish its exchange, on this store or on the customer's own
/// </summary>
public interface ICustomersLogic
{
    /// <summary>
    /// Starts acting as the customer of a return: at once when the return belongs to the current store, else through a
    /// link to the return's store
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the link to follow; null when the session has started on the current store
    /// </returns>
    /// <exception cref="Nop.Core.NopException">The session is refused; the message is for the member of staff</exception>
    Task<string> ImpersonateForReturnAsync(ReturnRequest returnRequest);

    /// <summary>
    /// Starts the session a link stands for: signs its owner in on the current store and makes them act as the customer
    /// </summary>
    /// <param name="token">The token from the link</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    /// <exception cref="Nop.Core.NopException">The link is refused; the message is for the member of staff</exception>
    Task ImpersonateByTokenAsync(string token);

    /// <summary>
    /// Ends what a link left behind once nop has finished the session: the sign-in on the store it opened, and its record
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they acted as</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address of the return they came from; null when no link opened the session
    /// </returns>
    Task<string> FinishImpersonationAsync(Customer owner, Customer customer);
}
```

### 8. The three steps: ask, use, finish

`Plugins/Nop.Plugin.CW.Core/BusinessLogic/CustomersLogic.cs`

**REPLACE THE WHOLE FILE**

```csharp
using Nop.Core;
using Nop.Core.Domain;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Authentication;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Security;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.BusinessLogic;

/// <summary>
/// Lets a member of staff act as the customer of a return to finish its exchange, on this store or on the customer's own
/// </summary>
/// <remarks>
/// <para>
/// The replacement waits in the cart of the return's store, and each store has its own web address, where a member of
/// staff signed in here is a visitor. So for another store they follow a link: it signs them in there and starts the
/// session. The link works once, for a few minutes, only on the store it was made for, and only while they may still
/// act as the customer.
/// </para>
/// <para>
/// nop keeps who somebody is acting as on the customer record, not in the browser: until they finish, the member of
/// staff is the customer on every store, the one they came from included.
/// </para>
/// </remarks>
public class CustomersLogic : ICustomersLogic
{
    #region Fields

    /// <summary>
    /// How long a link can be used: the browser follows it at once
    /// </summary>
    protected const int LINK_LIFETIME_MINUTES = 5;

    /// <summary>
    /// How long after its use a link can still bring its owner back: a session can end without being finished, and its
    /// record must not catch a later one
    /// </summary>
    protected const int WAY_BACK_HOURS = 24;

    protected readonly IAuthenticationService _authenticationService;
    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ICustomerService _customerService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPermissionService _permissionService;
    protected readonly IRepository<ImpersonationToken> _impersonationTokenRepository;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;
    protected readonly IStoreService _storeService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public CustomersLogic(IAuthenticationService authenticationService,
        ICustomerActivityService customerActivityService,
        ICustomerService customerService,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IPermissionService permissionService,
        IRepository<ImpersonationToken> impersonationTokenRepository,
        ISettingService settingService,
        IStoreContext storeContext,
        IStoreService storeService,
        IWorkContext workContext)
    {
        _authenticationService = authenticationService;
        _customerActivityService = customerActivityService;
        _customerService = customerService;
        _genericAttributeService = genericAttributeService;
        _localizationService = localizationService;
        _permissionService = permissionService;
        _impersonationTokenRepository = impersonationTokenRepository;
        _settingService = settingService;
        _storeContext = storeContext;
        _storeService = storeService;
        _workContext = workContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The exception that refuses a session, with a message for the member of staff
    /// </summary>
    /// <param name="resourceKey">Locale resource key of the message</param>
    protected virtual async Task<NopException> RefusalAsync(string resourceKey)
    {
        return new NopException(await _localizationService.GetResourceAsync(resourceKey));
    }

    /// <summary>
    /// Refuses a session nop would refuse (no permission, no such customer, an account that is not active, or somebody
    /// who is not an administrator acting as one) and one on a store that is closed to the customer
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they want to act as</param>
    /// <param name="storeId">Identifier of the store the session is for</param>
    protected virtual async Task EnsureCanImpersonateAsync(Customer owner, Customer customer, int storeId)
    {
        if (!await _permissionService.AuthorizeAsync(StandardPermission.Customers.CUSTOMERS_IMPERSONATION, owner))
            throw await RefusalAsync("Admin.AccessDenied.Description");

        if (customer == null || customer.Deleted)
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.CustomerNotFound");

        if (!customer.Active)
            throw await RefusalAsync("Admin.Customers.Customers.Impersonate.Inactive");

        if (!await _customerService.IsAdminAsync(owner) && await _customerService.IsAdminAsync(customer))
            throw await RefusalAsync("Admin.Customers.Customers.NonAdminNotImpersonateAsAdminError");

        //a closed store shows the customer one page only, without the link that finishes the session
        if ((await _settingService.LoadSettingAsync<StoreInformationSettings>(storeId)).StoreClosed
            && !await _permissionService.AuthorizeAsync(StandardPermission.PublicStore.ACCESS_CLOSED_STORE, customer))
        {
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.StoreClosed");
        }
    }

    /// <summary>
    /// Starts the session, as nop's own Impersonate button does. It takes effect on the next request
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they act as</param>
    protected virtual async Task StartImpersonationAsync(Customer owner, Customer customer)
    {
        //the owner is named on the log: when a link starts the session, the current customer is still a visitor
        await _customerActivityService.InsertActivityAsync(owner, "Impersonation.Started",
            string.Format(await _localizationService.GetResourceAsync("ActivityLog.Impersonation.Started.StoreOwner"), customer.Email, customer.Id), customer);
        await _customerActivityService.InsertActivityAsync(customer, "Impersonation.Started",
            string.Format(await _localizationService.GetResourceAsync("ActivityLog.Impersonation.Started.Customer"), owner.Email, owner.Id), owner);

        //ensure login is not required
        customer.RequireReLogin = false;
        await _customerService.UpdateCustomerAsync(customer);

        await _genericAttributeService.SaveAttributeAsync<int?>(owner, NopCustomerDefaults.ImpersonatedCustomerIdAttribute, customer.Id);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Starts acting as the customer of a return: at once when the return belongs to the current store, else through a
    /// link to the return's store
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the link to follow; null when the session has started on the current store
    /// </returns>
    /// <exception cref="NopException">The session is refused; the message is for the member of staff</exception>
    public virtual async Task<string> ImpersonateForReturnAsync(ReturnRequest returnRequest)
    {
        //somebody who already acts as an administrator would hand that administrator's sign-in to the link
        if (_workContext.OriginalCustomerIfImpersonated != null)
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.SessionOpen");

        var owner = await _workContext.GetCurrentCustomerAsync();
        var customer = await _customerService.GetCustomerByIdAsync(returnRequest.CustomerId);

        await EnsureCanImpersonateAsync(owner, customer, returnRequest.StoreId);

        //whatever an earlier link left behind belongs to a session that is over
        await _impersonationTokenRepository.DeleteAsync(record => record.OwnerId == owner.Id);

        var currentStore = await _storeContext.GetCurrentStoreAsync();

        if (currentStore.Id == returnRequest.StoreId)
        {
            await StartImpersonationAsync(owner, customer);

            return null;
        }

        var store = await _storeService.GetStoreByIdAsync(returnRequest.StoreId);

        if (string.IsNullOrWhiteSpace(store?.Url))
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.StoreNotFound");

        var token = OrderApprovalTokenHelper.CreateToken();

        await _impersonationTokenRepository.InsertAsync(new ImpersonationToken
        {
            TokenHash = OrderApprovalTokenHelper.HashToken(token),
            OwnerId = owner.Id,
            CustomerId = customer.Id,
            StoreId = store.Id,
            OriginStoreId = currentStore.Id,
            ReturnRequestId = returnRequest.Id,
            CreatedOnUtc = DateTime.UtcNow
        });

        return $"{store.GetUrl()}{CWCoreDefaults.ImpersonationPath}/{token}";
    }

    /// <summary>
    /// Starts the session a link stands for: signs its owner in on the current store and makes them act as the customer
    /// </summary>
    /// <param name="token">The token from the link</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    /// <exception cref="NopException">The link is refused; the message is for the member of staff</exception>
    public virtual async Task ImpersonateByTokenAsync(string token)
    {
        var hash = OrderApprovalTokenHelper.HashToken(token);
        var store = await _storeContext.GetCurrentStoreAsync();

        var record = string.IsNullOrEmpty(hash)
            ? null
            : (await _impersonationTokenRepository.GetAllAsync(query => query.Where(item => item.TokenHash == hash))).FirstOrDefault();

        if (record == null
            || record.UsedOnUtc.HasValue
            || record.StoreId != store.Id
            || record.CreatedOnUtc.AddMinutes(LINK_LIFETIME_MINUTES) < DateTime.UtcNow)
        {
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");
        }

        //spent before anything else: a link that is refused below cannot be tried again, and of two requests at once only
        //one deletes the record
        if (await _impersonationTokenRepository.DeleteAsync(item => item.Id == record.Id) == 0)
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");

        var owner = await _customerService.GetCustomerByIdAsync(record.OwnerId);

        if (owner == null || owner.Deleted || !owner.Active || owner.RequireReLogin)
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");

        var customer = await _customerService.GetCustomerByIdAsync(record.CustomerId);

        await EnsureCanImpersonateAsync(owner, customer, store.Id);

        //for this browser session only, whoever was signed in on this store before
        await _authenticationService.SignInAsync(owner, false);

        //kept again, as used, for the way back
        await _impersonationTokenRepository.InsertAsync(new ImpersonationToken
        {
            TokenHash = record.TokenHash,
            OwnerId = owner.Id,
            CustomerId = customer.Id,
            StoreId = record.StoreId,
            OriginStoreId = record.OriginStoreId,
            ReturnRequestId = record.ReturnRequestId,
            CreatedOnUtc = record.CreatedOnUtc,
            UsedOnUtc = DateTime.UtcNow
        });

        await StartImpersonationAsync(owner, customer);
    }

    /// <summary>
    /// Ends what a link left behind once nop has finished the session: the sign-in on the store it opened, and its record
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they acted as</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address of the return they came from; null when no link opened the session
    /// </returns>
    public virtual async Task<string> FinishImpersonationAsync(Customer owner, Customer customer)
    {
        var usedSinceUtc = DateTime.UtcNow.AddHours(-WAY_BACK_HOURS);

        var record = (await _impersonationTokenRepository.GetAllAsync(query => query
            .Where(item => item.OwnerId == owner.Id && item.CustomerId == customer.Id && item.UsedOnUtc >= usedSinceUtc)
            .OrderByDescending(item => item.Id))).FirstOrDefault();

        if (record == null)
            return null;

        await _impersonationTokenRepository.DeleteAsync(record);

        //the session can be finished on any store; only the one the link opened has a sign-in to end. It ends even when
        //the member of staff was signed in there before, so that no link leaves an administrator signed in behind it
        var store = await _storeContext.GetCurrentStoreAsync();

        if (record.StoreId == store.Id)
            await _authenticationService.SignOutAsync();

        var originStore = await _storeService.GetStoreByIdAsync(record.OriginStoreId);

        return string.IsNullOrWhiteSpace(originStore?.Url)
            ? null
            : $"{originStore.GetUrl()}Admin/ReturnRequest/Edit/{record.ReturnRequestId}";
    }

    #endregion
}
```

### 9. The route name and the path of the link

`Plugins/Nop.Plugin.CW.Core/CWCoreDefaults.cs`

**REPLACE**, line 195

**FIND**

```csharp
    public static string PackNameCheckoutCompletedRouteName => "PackNameCheckoutCompleted";
```

**WITH**

```csharp
    public static string PackNameCheckoutCompletedRouteName => "PackNameCheckoutCompleted";

    /// <summary>
    /// Gets the route name of the link that lets staff act as a customer of another store
    /// </summary>
    public static string ImpersonationRouteName => "Plugin.CW.Core.Impersonation";

    /// <summary>
    /// Gets the path of that link, before its token
    /// </summary>
    public static string ImpersonationPath => "impersonation";
```

### 10. The route of the link

`Plugins/Nop.Plugin.CW.Core/RouteProvider.cs`

**REPLACE**, lines 104–105

**FIND**

```csharp
        endpointRouteBuilder.MapControllerRoute(
            name: CWCoreDefaults.BULKORDER_INDEX,
```

**WITH**

```csharp
        // The link that lets staff act as a customer of another store
        endpointRouteBuilder.MapControllerRoute(
            name: CWCoreDefaults.ImpersonationRouteName,
            pattern: $"{CWCoreDefaults.ImpersonationPath}/{{token}}",
            defaults: new { controller = "Impersonation", action = "Start" });

        endpointRouteBuilder.MapControllerRoute(
            name: CWCoreDefaults.BULKORDER_INDEX,
```

### 11. The page the link opens

`Plugins/Nop.Plugin.CW.Core/Controllers/ImpersonationController.cs`

**ADD A NEW FILE**

```csharp
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Services.Messages;
using Nop.Web.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.CW.Core.Controllers;

/// <summary>
/// Opens the session of a member of staff who acts as a customer of this store, asked for on another store
/// </summary>
/// <remarks>
/// They are usually a visitor here until the link signs them in, so it works even when the store asks for a sign-in or
/// is closed to visitors. The token is the only credential.
/// </remarks>
public class ImpersonationController : BasePublicController
{
    #region Fields

    protected readonly ICustomersLogic _customersLogic;
    protected readonly INotificationService _notificationService;

    #endregion

    #region Ctor

    public ImpersonationController(ICustomersLogic customersLogic,
        INotificationService notificationService)
    {
        _customersLogic = customersLogic;
        _notificationService = notificationService;
    }

    #endregion

    #region Methods

    [HttpGet]
    //available even when navigation is not allowed
    [CheckAccessPublicStore(ignore: true)]
    //available even when a store is closed
    [CheckAccessClosedStore(ignore: true)]
    //the address carries no language code
    [CheckLanguageSeoCode(ignore: true)]
    public virtual async Task<IActionResult> Start(string token)
    {
        try
        {
            await _customersLogic.ImpersonateByTokenAsync(token);
        }
        catch (NopException exception)
        {
            _notificationService.ErrorNotification(exception.Message);

            return RedirectToRoute(NopRouteNames.General.HOMEPAGE);
        }

        //the replacement waits in the customer's cart
        return RedirectToRoute(NopRouteNames.General.CART);
    }

    #endregion
}
```

### 12. Finishing brings staff back to the return

`Plugins/Nop.Plugin.CW.Core/Filters/ImpersonationFinishedFilter.cs`

**ADD A NEW FILE**

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Web.Controllers;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Sends a member of staff back to the return they came from when they finish acting as a customer of another store.
/// </summary>
/// <remarks>
/// nop ends the session in its log-out action and opens the customer's page in the admin area of the store the browser
/// is on. A session a link opened goes back to the store and the return it was asked for on instead, and the sign-in the
/// link made here ends with it. A session started any other way, and a real log-out, are left to nop.
/// </remarks>
public class ImpersonationFinishedFilter : IAsyncActionFilter
{
    #region Fields

    protected readonly ICustomersLogic _customersLogic;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public ImpersonationFinishedFilter(ICustomersLogic customersLogic,
        IWorkContext workContext)
    {
        _customersLogic = customersLogic;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller is not CustomerController
            || context.ActionDescriptor is not ControllerActionDescriptor { MethodInfo.Name: nameof(CustomerController.Logout) })
        {
            await next();
            return;
        }

        var customer = await _workContext.GetCurrentCustomerAsync();
        var owner = _workContext.OriginalCustomerIfImpersonated;

        var executed = await next();

        if (owner == null || executed.Exception != null)
            return;

        var returnUrl = await _customersLogic.FinishImpersonationAsync(owner, customer);

        if (returnUrl != null)
            executed.Result = new RedirectResult(returnUrl);
    }

    #endregion
}
```

### 13. The filter's registration

`Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`

**REPLACE**, line 264

**FIND**

```csharp
            options.Filters.Add<SelfRegistrationFilter>(1);
```

**WITH**

```csharp
            options.Filters.Add<SelfRegistrationFilter>(1);
            options.Filters.Add<ImpersonationFinishedFilter>(1);
```

### 14. The button's action (1 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 677–740

**FIND**

```csharp
        try
        {
            var returnRequest = await _returnRequestService.GetReturnRequestByIdAsync(model.Id);
            if (returnRequest == null)
            {
                _notificationService.ErrorNotification("Cannot find Return Request with ID: " + model.Id);
                //No return request found with the specified id
                return RedirectAfterLeavingReturn();
            }

            var currentStore = await _storeContext.GetCurrentStoreAsync();
            if (currentStore != null)
            {
                // If the Return Request belongs to a different Store we need to Impersonate using the Token approach
                if (currentStore.Id != returnRequest.StoreId)
                {
                    var otherStore = await _storeService.GetStoreByIdAsync(returnRequest.StoreId);
                    if (otherStore != null)
                    {
                        var currentUser = await _workContext.GetCurrentCustomerAsync();
                        try
                        {
                            // We need to ask the other Store for an impersonation session to be able to login there
                            var redirectUrl = await _customersLogic.RequestImpersonation(otherStore, currentUser, returnRequest.CustomerId, "/cart");
                            return Redirect(redirectUrl);
                        }
                        catch (Exception ex)
                        {
                            await _notificationService.ErrorNotificationAsync(ex);
                            _notificationService.ErrorNotification("Impersonation failed due to internal error");

                            // Log the error
                            await _logger.ErrorAsync("Impersonation failed for Return Request", ex);
                            //Go back to the Returns Requests List as the Impersonation failed
                            return RedirectAfterLeavingReturn();
                        }
                    }
                    else
                    {
                        _notificationService.ErrorNotification("The store assigned to the Return Request does not exist. Cannot complete impersonation");
                        //No return request found with the specified id
                        return RedirectAfterLeavingReturn();
                    }
                }
                else // Impersonate with the default method given we are on the same Store
                {
                    // Perform customer impersonation
                    await _customersLogic.ImpersonateCustomer(returnRequest.CustomerId);
                    // Redirect to shopping cart to allow finishing the checkout in customer's behalf
                    return RedirectToAction("Cart", "ShoppingCart", new { area = "" });
                }
            }
            else
            {
                _notificationService.ErrorNotification("Cannot determine current Store");
                return RedirectAfterLeavingReturn();
            }

        }
        catch (NopException ex)
        {
            await _notificationService.ErrorNotificationAsync(ex);
            return RedirectAfterLeavingReturn();
        }
```

**WITH**

```csharp
        var returnRequest = await _returnRequestService.GetReturnRequestByIdAsync(model.Id);
        if (returnRequest == null)
            return RedirectAfterLeavingReturn();

        try
        {
            //a return of another store is finished there: the link signs the administrator in on it
            var otherStoreUrl = await _customersLogic.ImpersonateForReturnAsync(returnRequest);

            return otherStoreUrl != null
                ? Redirect(otherStoreUrl)
                : RedirectToAction("Cart", "ShoppingCart", new { area = "" });
        }
        catch (NopException ex)
        {
            _notificationService.ErrorNotification(ex.Message);

            return RedirectToReturn(returnRequest.Id);
        }
```

### 15. The button's action (2 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 81–82

**FIND**

```csharp
        _storeService = storeService;
        _storeContext = storeContext;
```

**WITH**

```csharp
```

### 16. The button's action (3 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 61–62

**FIND**

```csharp
        IStoreService storeService,
        IStoreContext storeContext,
```

**WITH**

```csharp
```

### 17. The button's action (4 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, lines 36–37

**FIND**

```csharp
    protected readonly IStoreService _storeService;
    protected readonly IStoreContext _storeContext;
```

**WITH**

```csharp
```

### 18. The button's action (5 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`

**REPLACE**, line 17

**FIND**

```csharp
using Nop.Services.Stores;
```

**WITH**

```csharp
```

### 19. The button only for staff who may use it (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/Edit.cshtml`

**REPLACE**, lines 48–51

**FIND**

```cshtml
                <button type="submit" name="impersonate" class="btn bg-yellow">
                    <i class="fa fa-user"></i>
                    Impersonate
                </button>
```

**WITH**

```cshtml
                @if (canImpersonate)
                {
                    <button type="submit" name="impersonate" class="btn bg-yellow">
                        <i class="fa fa-user"></i>
                        Impersonate
                    </button>
                }
```

### 20. The button only for staff who may use it (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/Edit.cshtml`

**REPLACE**, line 15

**FIND**

```cshtml
    var showCompletionActions = isExchangeModelData ? exchangeRequestModel.NeedsCompletion : false;
```

**WITH**

```cshtml
    var showCompletionActions = isExchangeModelData ? exchangeRequestModel.NeedsCompletion : false;
    var canImpersonate = await permissionService.AuthorizeAsync(StandardPermission.Customers.CUSTOMERS_IMPERSONATION);
```

### 21. The advice only for staff who may follow it

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/_CreateOrUpdateExchange.cshtml`

**REPLACE**, lines 60–62

**FIND**

```cshtml
                                            This Return Request need further actions to be performed in order to be completed. You can either
                                            use the <em>Impersonate</em> option to complete it in behalf of the customer or use the
                                            <em>Checkout Notification</em> to notify the customer
```

**WITH**

```cshtml
                                            The customer still has to check out the replacement. Use <em>Checkout Notification</em> to tell them.
                                            @if (await permissionService.AuthorizeAsync(StandardPermission.Customers.CUSTOMERS_IMPERSONATION))
                                            {
                                                <text>You can also use <em>Impersonate</em> to do it for them.</text>
                                            }
```

### 22. The messages

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`

**REPLACE**, line 1939

**FIND**

```csharp
            ["Plugins.CW.Core.Admin.Returns.Reason.InUse"] = "This return reason cannot be deleted: returns use it. You can rename it instead.",
```

**WITH**

```csharp
            ["Plugins.CW.Core.Admin.Returns.Impersonate.CustomerNotFound"] = "The customer of this return no longer exists.",
            ["Plugins.CW.Core.Admin.Returns.Impersonate.SessionOpen"] = "You are already acting as somebody else. Finish that session first.",
            ["Plugins.CW.Core.Admin.Returns.Impersonate.StoreClosed"] = "The store of this return is closed, so its customer cannot order there. Open the store first.",
            ["Plugins.CW.Core.Admin.Returns.Impersonate.StoreNotFound"] = "The store of this return no longer exists, or it has no web address.",
            ["Plugins.CW.Core.Impersonation.LinkNotValid"] = "This link is no longer valid. Go back to the return and press Impersonate again.",
            ["Plugins.CW.Core.Admin.Returns.Reason.InUse"] = "This return reason cannot be deleted: returns use it. You can rename it instead.",
```

### 23. The version, so the update runs

`Plugins/Nop.Plugin.CW.Core/plugin.json`

**REPLACE**, line 5

**FIND**

```json
  "Version": "2026_12_30_DATA_0.14",
```

**WITH**

```json
  "Version": "2026_12_31_DATA_0.15",
```

## 6. Tests

48 new tests in four files, and one line changed in `NopStartupTests`. I add them to the repository with the changes.

| File (`Tests/CW.Tests/Core/…`) | Tests |
|---|---|
| `BusinessLogic/ImpersonateForReturnTests.cs` | 33: same store, link, one use, five minutes, own store only, two requests at once, refusals, closed store, sign-in, sign-out, way back |
| `Controllers/ImpersonationControllersTests.cs` | 7: where the button and the link lead, refusals, private and closed stores |
| `Filters/ImpersonationFinishedFilterTests.cs` | 5: back to the return; any other log-out stays nop's |
| `Data/ImpersonationTokenLinkMigrationTests.cs` | 3: old table replaced, missing table created, new table left alone |

**Checked on a scratch copy with these changes:** it builds, the admin views compile, and the whole suite passes (**2,782**, 0 failed), with the registration and service-cycle tests in it. I also broke five checks on purpose, one at a time, and a test failed each time.

**Independent review:** the reviewer checked every block and the flow against nop's code. They found that a closed store would trap staff on the "Store closed" page, that a sign-in could stay on the other store, that an administrator acting as another one passed on the wrong sign-in, and that an old record could redirect a later session. All four are fixed here with tests. The smaller remarks are in §3 and §7. The fixes came after the review and have not been reviewed again.

Not checked yet: the real pages, the browser's sign-in on two addresses, and the table update on a real database (§7).

## 7. Test plan (dev site)

**The setup below was changed for the run: see §9.**

**Needs two stores with different addresses.** The site answers on `localhost` on ports 59579 (https) and 59580 (http). I give a second test store the URL `http://127.0.0.1:59580/`, the host value `127.0.0.1:59580` and SSL off. The browser treats it as another site.

**Settings touched and put back:** the URL, host values and SSL of two stores, and the store of the permission check. **Left behind:** one test order, its return and the replacement order (cancelled at the end), the activity log and the queued e-mails.

**One hand-over to you:** T7 needs an account that may edit returns but has no impersonation permission. If the site has none, I only check the button with the permission taken from a role you choose, and put it back.

| # | Step | Expected |
|---|---|---|
| T0 | Note the stores' settings. Check the plugin version and *System › Log* after the restart. Set the second store's address | `2026_12_31_DATA_0.15`; no error from the table update. T2 proves the new columns |
| T1 | On a return of the **same** store with *Checkout needed*, press *Impersonate*, then *Finish session* | The customer's cart; then nop's customer page, as today |
| T2 | Prepare an approved exchange on the **second** store that the customer must finish. Open it on the first store and press *Impersonate* | The second store's address, "Impersonated as" the customer, and the replacement in the cart |
| T3 | Open the link of T2 again (from the browser's network list) | "This link is no longer valid", on the home page |
| T4 | Finish the checkout | Order placed on the second store; the return says it is completed |
| T5 | Press *Finish session* | The same return, on the first store, still signed in as the administrator |
| T6 | Open the second store's home page | Signed out |
| T7 | Without the impersonation permission: open the return, and post the button by hand | No button; "You do not have permission", and nobody is impersonated |
| T8 | Deactivate the customer and press *Impersonate* | Refused on the return, with the reason. Activate the customer again |
| T9 | Close the second store (*Store closed*), press *Impersonate* | Refused on the return: the store is closed. Open it again |
| T10 | Press *Impersonate*, then finish on the **first** store | The return opens. The second store still shows the administrator signed in, as §3 says |
| T11 | Exchanges off for the second store: press *Impersonate* on an exchange approved before | It works, and *Finish session* now signs out of the second store. Switch on again |
| T12 | Cancel the test orders, restore the settings, read *System › Log* and the activity log | No error of the run; "Impersonation.Started" and ".Finished" name the member of staff |

## 8. Documents to update when it lands

- `Exchanges_Returns_CreditNotes_Reference.md` §5.2, §8.1, §10.6 and §13; `Exchanges_Returns_CreditNotes_DevNotes.md`; `CWDocs/Exchanges_Returns_Credit_Notes_Functional_Guide.md` (finishing for the customer).
- `Subsidy_PackName_Open_Items.md`: 2.1.2 removed; the impersonation permission and the stores' addresses added to the go-live checklist (§6). `Manager_Questions_4.1_Gaps.md` Q10 and `NOP41_To_500_Gap_Analysis.md`: done. `NOP41_Gap_Rounds_Plan.md`.
- `CLAUDE.md` §3.2, §13.1, §13.3 to §13.5, §14.6 and §15.1.
- This spec moves to `CWPlans/Deprecated/` with the run's results.

## 9. Test run (2026-12-31, dev site, orders 6090 and 6091, return 4018, customer 2044)

**Setup used.** Not the one of §7: nop redirects a store without SSL to http, so the second address was `https://127.0.0.1:59579/`, which the dev certificate also covers. The return belongs to store 1. For the cross-store steps store 3 took `localhost:59579` and store 1 took `127.0.0.1:59579`, so the return was opened from store 3. One return served every step, and the checkout (T4) came last.

| # | Result |
|---|---|
| T0 | Pass. Version `2026_12_31_DATA_0.15`; no error after the restart |
| T1 | Pass. The customer's cart, then nop's customer page |
| T2 | Pass. Store 1's address, "Impersonated as", the replacement in the cart, 8.00 to pay (the two fees) |
| T3 | Pass. "This link is no longer valid" on the home page; the session already running was not touched |
| T4 | Pass. Order 6091 placed on store 1; the return says it is completed |
| T5 | Pass, three times. The same return, on the first store, still signed in as the administrator |
| T6 | Pass. Signed out of the second store |
| T7 | **Not run.** It needs an account without the permission, or a role to take it from. Unit tests only |
| T8 | Pass. "This customer is inactive" on the return |
| T9 | Pass. "The store of this return is closed…" on the return. The setting was closed for all stores, not only the second |
| T10 | Pass. The return opened; the second store still showed the administrator signed in. The next session there (T11) ended that sign-in |
| T11 | Pass. The session opened with *Exchanges* off for store 1, and finishing signed out of it |
| T12 | Pass. Both orders cancelled, stores and settings as before, no error of the run in the log. "Impersonation.Started" and ".Finished" name the administrator |

**Found, not part of this change:** with *Exchanges* off, the cart leaves out the two fee rows but still charges them (Open Items 5.8).

**Left behind:** orders 6090 and 6091 (cancelled), the parcel of 6090, return 4018 (completed), credit note 4020 with 25.00 to spend (the cancel of 6091 gave it back), the queued e-mails and the activity log.
