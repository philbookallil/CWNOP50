# CW.Core — self-registration like 4.1: department, registration method per store, branch address

**Date:** 2026-12-31. **State:** approved, applied and run on the dev site 2026-12-31; every step passed (results in §7). **Version:** `2026_12_31_DATA_0.18` (new texts), so the plugin update must run.

These are the three changes Eduardo chose from `LegacyVersions/SelfRegistration_41_vs_500_Analysis.md`: **D1**, **D2** and **D5**. The four questions left for the manager were answered the same day:

| Question | Answer |
|---|---|
| May anyone choose their own department, without an administrator checking? | Yes, as 4.1 does |
| Employee ID on the form | Not now |
| Let people change their own branch | No |
| Limit sign-in to the person's own store | Later, if needed |

## 1. Department (D1)

**Today** the form asks for a department only when the registration method is administrator approval **and** the store switched the field on. A new store never asks.

**After the change:**

- The department is asked with **every** registration method.
- It is **required unless the store says otherwise**. The choices *Not shown* and *Optional* stay on the *Registration* card.
- A store without an active department asks nothing, as now.
- The **subsidy does not change**: only with administrator approval, and off until the store switches it on.

**The limit from the analysis stays.** The department is kept on the packname. A store that creates no packnames (*Use staff as packnames* off) cannot ask for one.

**Every store with departments starts asking on the day of the update**, unless it saved its own choice. On the dev site those are stores 1, 3 and 5: none has a saved choice. A store that does not want it chooses *Not shown*.

## 2. Registration method per store (D2)

A new first row on *Manage Store › Store Settings › Registration*: **Registration method**, with nop's four choices and the usual *override for this store* tick.

- **Ticked:** the store has its own method. It writes nop's own setting, for that store and for nothing else. nop already reads the setting per store, so no nop code changes.
- **Not ticked:** the store follows nop's *Customer settings* page, as today.
- *CW Admin › Default settings* does not get the row, because nop's page already sets the value for all stores.

**The customer page needs a fix with it.** Its buttons *Send welcome message* and *Re-send activation message* depend on the method, and today they read the method of the store **the admin area is open on**. With one method per store they would be missing, or wrongly shown, for customers of another store. They now read the method of the store the customer registered in. The analysis did not mention this. **The e-mail itself is still sent in the name of the store the admin area is open on**, and the activation link points there, as nop does today: open the admin area at the customer's store before pressing the button.

**Who can change it.** nop's page needs the permission to manage settings. The new row needs only CW's *store settings* permission, for any store. Both belong to administrators only by default, so nothing changes today. A role given only the CW permission could open a store's registration. I recommend accepting this: that permission already controls who may order and what needs approval.

**Limits, all in nop's own code:**

- **nop's *Customer settings* page with a store selected** shows that store's method and saves it for **all** stores. Stores with their own tick keep their method; the others change. Use that page with *All stores* selected.
- **The reminder "complete your registration"** (*Promotions › Reminders*, switched on on the dev site) is sent by one task for all stores. The task first checks the method of the store it runs on. If that store does not use e-mail validation, no store sends the reminder. I recommend leaving it until a store needs it.
- **Sign-in with an external account (SSO)** follows the same setting. A store set to administrator approval also creates its new SSO customers inactive, and a store set to *Registration is disabled* creates none.

- **On a store with e-mail validation**, a customer who changes their e-mail in *My account* must confirm the new one.

## 3. The branch's address (D5)

**Today** a person who registers on a store that creates no packnames gets the branch but not its address. Their first checkout asks them to type one.

**After the change** they get their own copy of the branch's address:

| They typed an address on the form | Shipping address | Billing address |
|---|---|---|
| No (the address fields are off, the usual case) | the branch's | the branch's |
| Yes, or they already had one from a guest checkout | the branch's | their own, as in 4.1 |

- **The rule is "registered in a branch, but got no packname".** It therefore also covers the rare case where another registration takes the name between the check and the save.
- **Branch without an address:** the nearest parent branch's is used, as for packnames. If there is none, nothing changes.
- **A copy, not the branch's own row as in 4.1**, where a customer who edited it changed it for the whole branch. A later change of the branch's address does not reach the copies.
- **At the checkout** the branch's address is ready when it is the only one. If the person also typed one, nop's checkout starts with *Ship to the same address* ticked: they untick it and pick the branch's from the list. Changing that means changing nop's checkout, and I do not recommend it.
- **A store linked to Odoo** makes the same copy at the checkout. It looks for an equal address first, so there is normally no second copy.

**Not included:** an administrator who links an existing customer to a branch on a store without packnames. The customer may already have a shipping address in use, and this would replace it. 4.1 did replace it in some screens. I recommend leaving it out.

## 4. Features switched off

| Switch | Effect |
|---|---|
| PackName off, or *Use staff as packnames* not ticked | No department and no subsidy on the form; the person gets the branch's address |
| Subsidy off | No subsidy on the form; the department stays |
| Exchanges, Credit notes, Bulk ordering, Approvals | Not read. The registration method has no CW switch |

## 5. Changes

22 changes, to apply in this order. Blocks of one file are listed bottom to top, and each line number is the one the block has when it is reached. The project builds only when all are in.

### 1. The department is required unless the store says otherwise

`Plugins/Nop.Plugin.CW.Core/Domain/Settings/MultiStoreSettings.cs`

**REPLACE**, lines 200–209

**FIND**

```csharp
    /// <summary>
    /// Whether the storefront registration form asks for a department (a RegistrationFieldMode value). Read only while
    /// the store gives each branch customer a packname, since the department is the packname's
    /// </summary>
    public int RegistrationDepartmentMode { get; set; }

    /// <summary>
    /// Whether the storefront registration form offers a subsidy (a RegistrationFieldMode value). Read only while
    /// subsidies are on and the store gives each branch customer a packname, since a subsidy is assigned to the packname
    /// </summary>
```

**WITH**

```csharp
    /// <summary>
    /// Whether the storefront registration form asks for a department (a RegistrationFieldMode value); required unless
    /// the store says otherwise. Read only while the store gives each branch customer a packname, since the department is
    /// the packname's
    /// </summary>
    public int RegistrationDepartmentMode { get; set; } = (int)RegistrationFieldMode.Required;

    /// <summary>
    /// Whether the storefront registration form offers a subsidy (a RegistrationFieldMode value). Read only while
    /// subsidies are on, the store gives each branch customer a packname, since a subsidy is assigned to the packname, and
    /// an administrator approves each registration
    /// </summary>
```

### 2. The branch's address for a customer without a packname

`Plugins/Nop.Plugin.CW.Core/Services/PackNames/IPackNameProvisioningService.cs`

**REPLACE**, lines 54–55

**FIND**

```csharp
    Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId);

```

**WITH**

```csharp
    Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId);

    /// <summary>
    /// Gives a customer a copy of their branch's address as their shipping address. It becomes the billing address too
    /// when they have none; a billing address they have stays. Nothing changes when neither the branch nor a parent of it
    /// has an address
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branchId">The customer's branch</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task SetShippingAddressFromBranchAsync(Customer customer, int branchId);

```

### 3. One way to copy the branch's address, used by both rules (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Services/PackNames/PackNameProvisioningService.cs`

**REPLACE**, lines 356–360

**FIND**

```csharp
        await InsertCustomerPackNameAsync(packName, customer, branch);

        return null;
    }

```

**WITH**

```csharp
        await InsertCustomerPackNameAsync(packName, customer, branch);

        return null;
    }

    /// <inheritdoc />
    public virtual async Task SetShippingAddressFromBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return;

        var address = await InsertBranchAddressCopyAsync(customer, branch);

        if (address == null)
            return;

        customer.BillingAddressId ??= address.Id;
        customer.ShippingAddressId = address.Id;
        await _customerService.UpdateCustomerAsync(customer);
    }

```

### 4. One way to copy the branch's address, used by both rules (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Services/PackNames/PackNameProvisioningService.cs`

**REPLACE**, lines 149–187

**FIND**

```csharp
    /// <summary>
    /// Gives a customer who has no address of their own a copy of their branch's address as their billing and shipping
    /// address. The packname checkout bills the ordering customer's own addresses, so an account without one cannot
    /// place an order. The copy is the account's own row (nop's address pages delete an account's address outright) and
    /// carries the customer's name and e-mail, with the branch's name as the company when the store shows one
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The customer's branch</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task SetCustomerAddressFromBranchAsync(Customer customer, Branch branch)
    {
        //an address typed on the registration form, or added by an admin, is the customer's own and stays theirs
        if ((await _customerService.GetAddressesByCustomerIdAsync(customer.Id)).Any())
            return;

        var branchAddress = await _branchService.GetNearestDefaultShipAddressAsync(branch);

        if (branchAddress == null)
            return;

        var address = _addressService.CloneAddress(branchAddress);
        address.FirstName = customer.FirstName;
        address.LastName = customer.LastName;

        //a customer without an e-mail keeps the branch's: placement refuses a billing address without a valid one
        if (!string.IsNullOrWhiteSpace(customer.Email))
            address.Email = customer.Email;

        address.Company = _addressSettings.CompanyEnabled ? branch.Name : null;
        address.CreatedOnUtc = DateTime.UtcNow;

        await _addressService.InsertAddressAsync(address);
        await _customerService.InsertCustomerAddressAsync(customer, address);

        customer.BillingAddressId = address.Id;
        customer.ShippingAddressId = address.Id;
        await _customerService.UpdateCustomerAsync(customer);
    }

```

**WITH**

```csharp
    /// <summary>
    /// Adds a copy of the branch's address to the customer's addresses. The copy is the account's own row (nop's address
    /// pages delete an account's address outright) and carries the customer's name and e-mail, with the branch's name as
    /// the company when the store shows one
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The customer's branch</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the copy, or null when neither the branch nor a parent of it has an address
    /// </returns>
    protected virtual async Task<Address> InsertBranchAddressCopyAsync(Customer customer, Branch branch)
    {
        var branchAddress = await _branchService.GetNearestDefaultShipAddressAsync(branch);

        if (branchAddress == null)
            return null;

        var address = _addressService.CloneAddress(branchAddress);
        address.FirstName = customer.FirstName;
        address.LastName = customer.LastName;

        //a customer without an e-mail keeps the branch's: placement refuses a billing address without a valid one
        if (!string.IsNullOrWhiteSpace(customer.Email))
            address.Email = customer.Email;

        address.Company = _addressSettings.CompanyEnabled ? branch.Name : null;
        address.CreatedOnUtc = DateTime.UtcNow;

        await _addressService.InsertAddressAsync(address);
        await _customerService.InsertCustomerAddressAsync(customer, address);

        return address;
    }

    /// <summary>
    /// Gives a customer who has no address of their own a copy of their branch's address as their billing and shipping
    /// address. The packname checkout bills the ordering customer's own addresses, so an account without one cannot
    /// place an order
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branch">The customer's branch</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task SetCustomerAddressFromBranchAsync(Customer customer, Branch branch)
    {
        //an address typed on the registration form, or added by an admin, is the customer's own and stays theirs
        if ((await _customerService.GetAddressesByCustomerIdAsync(customer.Id)).Any())
            return;

        var address = await InsertBranchAddressCopyAsync(customer, branch);

        if (address == null)
            return;

        customer.BillingAddressId = address.Id;
        customer.ShippingAddressId = address.Id;
        await _customerService.UpdateCustomerAsync(customer);
    }

```

### 5. The department with every registration method; the address when there is no packname (1 of 4)

`Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationService.cs`

**REPLACE**, lines 177–193

**FIND**

```csharp
        //a department brings its catalogue and decides the approval rule, a subsidy brings credit: a person may pick them
        //only where an administrator approves each registration before the account can be used
        var customerSettings = await _settingService.LoadSettingAsync<CustomerSettings>(storeId);

        if (customerSettings.UserRegistrationType != UserRegistrationType.AdminApproval)
            return new SelfRegistrationOptions { Branches = branches };

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId);

        var departmentMode = AsFieldMode(storeSettings.RegistrationDepartmentMode);
        var departments = departmentMode == RegistrationFieldMode.Hidden
            ? []
            : (await _multiStoreService.GetDepartmentsByStoreIdAsync(storeId)).Where(department => department.Active).ToList();

        var subsidyMode = await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy, storeId)
            ? AsFieldMode(storeSettings.RegistrationSubsidyMode)
            : RegistrationFieldMode.Hidden;
```

**WITH**

```csharp
        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId);

        var departmentMode = AsFieldMode(storeSettings.RegistrationDepartmentMode);
        var departments = departmentMode == RegistrationFieldMode.Hidden
            ? []
            : (await _multiStoreService.GetDepartmentsByStoreIdAsync(storeId)).Where(department => department.Active).ToList();

        //a subsidy is credit to spend: a person may pick one only where an administrator approves each registration before
        //the account can be used
        var customerSettings = await _settingService.LoadSettingAsync<CustomerSettings>(storeId);
        var subsidyMode = customerSettings.UserRegistrationType == UserRegistrationType.AdminApproval
            && await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy, storeId)
                ? AsFieldMode(storeSettings.RegistrationSubsidyMode)
                : RegistrationFieldMode.Hidden;
```

### 6. The department with every registration method; the address when there is no packname (2 of 4)

`Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationService.cs`

**REPLACE**, lines 125–137

**FIND**

```csharp
        if (notCreated != null)
        {
            //the name was free when the form was checked and has been taken since: the customer keeps the branch
            await _logger.WarningAsync(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameNotCreated"),
                customer.Email, notCreated), customer: customer);

            scope.Complete();

            return;
        }

        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);

```

**WITH**

```csharp
        //the name was free when the form was checked and has been taken since: the customer keeps the branch
        if (notCreated != null)
            await _logger.WarningAsync(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameNotCreated"),
                customer.Email, notCreated), customer: customer);

        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);

        //the packname checkout offers the branch's address by itself; nop's checkout offers only the customer's own
        if (packName == null)
            await _packNameProvisioningService.SetShippingAddressFromBranchAsync(customer, choice.BranchId);

```

### 7. The department with every registration method; the address when there is no packname (3 of 4)

`Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationService.cs`

**REPLACE**, lines 105–107

**FIND**

```csharp
    /// <summary>
    /// Writes the branch link, the packname and what the packname holds, all or none of it
    /// </summary>
```

**WITH**

```csharp
    /// <summary>
    /// Writes the branch link, the packname and what the packname holds, or the branch's address for a customer who gets
    /// no packname; all or none of it
    /// </summary>
```

### 8. The department with every registration method; the address when there is no packname (4 of 4)

`Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationService.cs`

**REPLACE**, lines 21–23

**FIND**

```csharp
/// when the store has an active one; the department and the subsidy belong to the packname, so they are offered only
/// when registration creates one (IPackNameProvisioningService.CreatesPackNameForBranchCustomersAsync)
/// </summary>
```

**WITH**

```csharp
/// when the store has an active one; the department and the subsidy belong to the packname, so they are offered only
/// when registration creates one (IPackNameProvisioningService.CreatesPackNameForBranchCustomersAsync), and the subsidy
/// only where an administrator approves each registration
/// </summary>
```

### 9. The registration method on the settings model (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Settings/MultiStoreSettingsModel.cs`

**REPLACE**, lines 300–301

**FIND**

```csharp
    #region Self-registration

```

**WITH**

```csharp
    #region Self-registration

    /// <summary>
    /// nop's registration method (a UserRegistrationType value); a customer setting, not one of the store's CW settings
    /// </summary>
    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationMethodId")]
    public int RegistrationMethodId { get; set; }
    public bool RegistrationMethodId_OverrideForStore { get; set; }

    public IList<SelectListItem> AvailableRegistrationMethods { get; set; }

```

### 10. The registration method on the settings model (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Settings/MultiStoreSettingsModel.cs`

**REPLACE**, line 22

**FIND**

```csharp
        AvailableRegistrationFieldModes = new List<SelectListItem>();
```

**WITH**

```csharp
        AvailableRegistrationMethods = new List<SelectListItem>();
        AvailableRegistrationFieldModes = new List<SelectListItem>();
```

### 11. Show the store's registration method (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CWSettingModelFactory.cs`

**REPLACE**, line 248

**FIND**

```csharp
        //how the registration form shows the department and the subsidy
```

**WITH**

```csharp
        //the picker is disabled, and posts nothing, while the store follows all stores: a refused save would show the first method
        if (!model.RegistrationMethodId_OverrideForStore)
            model.RegistrationMethodId = (int)(await _settingService.LoadSettingAsync<CustomerSettings>(storeId)).UserRegistrationType;

        //nop's own names for the methods, as its customer settings page shows them
        foreach (var method in Enum.GetValues<UserRegistrationType>())
            model.AvailableRegistrationMethods.Add(new SelectListItem
            {
                Value = ((int)method).ToString(),
                Text = await _localizationService.GetLocalizedEnumAsync(method)
            });

        //how the registration form shows the department and the subsidy
```

### 12. Show the store's registration method (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CWSettingModelFactory.cs`

**REPLACE**, line 213

**FIND**

```csharp
            model.RegistrationSubsidyIds = storeSettings.RegistrationSubsidyIds;
```

**WITH**

```csharp
            var customerSettings = await _settingService.LoadSettingAsync<CustomerSettings>(storeId);
            model.RegistrationMethodId = (int)customerSettings.UserRegistrationType;
            model.RegistrationMethodId_OverrideForStore = await _settingService.SettingExistsAsync(customerSettings, x => x.UserRegistrationType, storeId);

            model.RegistrationSubsidyIds = storeSettings.RegistrationSubsidyIds;
```

### 13. Save the store's registration method (1 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs`

**REPLACE**, lines 3008–3019

**FIND**

```csharp
            if (clearPreSelectedShippingAddress)
            {
                ClearSelectedShippingAddresses(storeId);
            }

            //publish event
            await _eventPublisher.PublishAsync(new MultiStoreSettingsChangedEvent());
            _cwFeatureService.ResetRequestCache();

            _notificationService.SuccessNotification(await _localizationService.GetResourceAsync("Admin.Configuration.Updated"));

            await _customerActivityService.InsertActivityAsync("EditStoreSettings", string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.EditStoreSettings"), storeId));
```

**WITH**

```csharp
            //nop's customer setting, for this store only: nop's own page saves it for every store. The picker is disabled,
            //and posts nothing, while the store follows all stores; a value that is no method changes nothing
            var registrationMethod = (UserRegistrationType)model.RegistrationMethodId;
            if (!model.RegistrationMethodId_OverrideForStore || Enum.IsDefined(registrationMethod))
            {
                var customerSettings = await _settingService.LoadSettingAsync<CustomerSettings>(storeId);
                customerSettings.UserRegistrationType = registrationMethod;
                await _settingService.SaveSettingOverridablePerStoreAsync(customerSettings, x => x.UserRegistrationType, model.RegistrationMethodId_OverrideForStore, storeId, false);
            }

            if (clearPreSelectedShippingAddress)
            {
                ClearSelectedShippingAddresses(storeId);
            }

            //publish event
            await _eventPublisher.PublishAsync(new MultiStoreSettingsChangedEvent());
            _cwFeatureService.ResetRequestCache();

            _notificationService.SuccessNotification(await _localizationService.GetResourceAsync("Admin.Configuration.Updated"));

            await _customerActivityService.InsertActivityAsync("EditStoreSettings", string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.EditStoreSettings"), storeId));
```

### 14. Save the store's registration method (2 of 2)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs`

**REPLACE**, line 5

**FIND**

```csharp
using Nop.Core.Domain.Common;
```

**WITH**

```csharp
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
```

### 15. The registration method on the Registration card

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/_StoreSettings.cshtml`

**REPLACE**, lines 660–661

**FIND**

```cshtml
        <nop-card asp-name="register-defaults" asp-icon="fas fa-user" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.Registration")" asp-hide-block-attribute-name="@hideRegisterBlockAttributeName" asp-hide="@hideRegisterBlock" asp-advanced="false">
            <div class="card-body">
```

**WITH**

```cshtml
        <nop-card asp-name="register-defaults" asp-icon="fas fa-user" asp-title="@T("Plugins.CW.Core.Admin.MultiStores.Settings.Registration")" asp-hide-block-attribute-name="@hideRegisterBlockAttributeName" asp-hide="@hideRegisterBlock" asp-advanced="false">
            <div class="card-body">
                <div class="form-group row">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="RegistrationMethodId_OverrideForStore" asp-input="RegistrationMethodId" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="RegistrationMethodId" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="RegistrationMethodId" asp-items="Model.AvailableRegistrationMethods" />
                        <span asp-validation-for="RegistrationMethodId"></span>
                    </div>
                </div>
```

### 16. The customer page follows the method of the customer's store (1 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`

**REPLACE**, lines 432–435

**FIND**

```csharp
            model.AllowSendingOfWelcomeMessage = await _customerService.IsRegisteredAsync(customer) &&
                                                 _customerSettings.UserRegistrationType == UserRegistrationType.AdminApproval;
            model.AllowReSendingOfActivationMessage = await _customerService.IsRegisteredAsync(customer) && !customer.Active &&
                                                      _customerSettings.UserRegistrationType == UserRegistrationType.EmailValidation;
```

**WITH**

```csharp

            //the method of the store the customer registered in, which can differ from the one this page is open on
            var registrationType = (await _settingService.LoadSettingAsync<CustomerSettings>(storeId)).UserRegistrationType;
            model.AllowSendingOfWelcomeMessage = await _customerService.IsRegisteredAsync(customer) &&
                                                 registrationType == UserRegistrationType.AdminApproval;
            model.AllowReSendingOfActivationMessage = await _customerService.IsRegisteredAsync(customer) && !customer.Active &&
                                                      registrationType == UserRegistrationType.EmailValidation;
```

### 17. The customer page follows the method of the customer's store (2 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`

**REPLACE**, lines 153–154

**FIND**

```csharp
        _creditNotesService = creditNotesService;
        _subsidyWordingService = subsidyWordingService;
```

**WITH**

```csharp
        _creditNotesService = creditNotesService;
        _subsidyWordingService = subsidyWordingService;
        _settingService = settingService;
```

### 18. The customer page follows the method of the customer's store (3 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`

**REPLACE**, line 105

**FIND**

```csharp
        ISubsidyWordingService subsidyWordingService) : base(addressSettings,
```

**WITH**

```csharp
        ISubsidyWordingService subsidyWordingService,
        ISettingService settingService) : base(addressSettings,
```

### 19. The customer page follows the method of the customer's store (4 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`

**REPLACE**, line 52

**FIND**

```csharp
    protected readonly ISubsidyWordingService _subsidyWordingService;
```

**WITH**

```csharp
    protected readonly ISubsidyWordingService _subsidyWordingService;
    protected readonly ISettingService _settingService;
```

### 20. The customer page follows the method of the customer's store (5 of 5)

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`

**REPLACE**, line 22

**FIND**

```csharp
using Nop.Services.Common;
```

**WITH**

```csharp
using Nop.Services.Common;
using Nop.Services.Configuration;
```

### 21. The texts of the card

`Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationLocaleResources.cs`

**REPLACE**, lines 14–17

**FIND**

```csharp
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode"] = "Department on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode.Hint"] = "Whether people registering on the storefront pick their department. Offered only while the store creates a packname for each branch customer (Use staff as packnames), because the department is the packname's, only when the store has an active department, and only when the store's registration method (Customer settings) is Admin approval: the department decides the catalogue and the order approval rule, so an administrator checks it before the account can be used.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode"] = "Subsidy on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode.Hint"] = "Whether people registering on the storefront pick one of the subsidies listed below. Offered only while subsidies are on and the store creates a packname for each branch customer, because the subsidy is assigned to the packname, and only when the store's registration method (Customer settings) is Admin approval, so an administrator checks the subsidy before the credit can be spent.",
```

**WITH**

```csharp
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationMethodId"] = "Registration method",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationMethodId.Hint"] = "When the account of a person who registers on this store can be used: at once, after they follow the link in an e-mail, after an administrator approves it, or never, because nobody can register. Tick the box to choose for this store only. Without the tick the store follows Configuration > Settings > Customer settings, which nop saves for all stores.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode"] = "Department on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode.Hint"] = "Whether people registering on the storefront pick their department. Offered only while the store creates a packname for each branch customer (Use staff as packnames), because the department is the packname's, and only when the store has an active department. The department decides the catalogue and the order approval rule, and only the registration method that needs an administrator's approval has somebody check the choice before the account can be used.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode"] = "Subsidy on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode.Hint"] = "Whether people registering on the storefront pick one of the subsidies listed below. Offered only while subsidies are on and the store creates a packname for each branch customer, because the subsidy is assigned to the packname, and only when the registration method above needs an administrator's approval, so somebody checks the subsidy before the credit can be spent.",
```

### 22. The version that installs the texts

`Plugins/Nop.Plugin.CW.Core/plugin.json`

**REPLACE**, line 5

**FIND**

```json
  "Version": "2026_12_31_DATA_0.17",
```

**WITH**

```json
  "Version": "2026_12_31_DATA_0.18",
```

## 6. Tests

23 new cases, and 4 existing ones rewritten for the new rule. On a scratch copy the project builds, all 386 CW.Core views compile, and all 2,859 tests pass (1,779 of them CW.Core), the registration and dependency-cycle checks included. I also broke seven of the rules one at a time; the tests failed each time.

| File | What it checks |
|---|---|
| `Tests/CW.Tests/Core/Services/Registration/SelfRegistrationServiceTests.cs` | The department with each method; required when the store has not chosen; no department field without departments or packnames; the subsidy only with approval; the address given only without a packname |
| `Tests/CW.Tests/Core/Services/PackNames/PackNameProvisioningServiceTests.cs` | Shipping and billing with and without a typed address; no branch, a deleted branch, a branch without an address |
| `Tests/CW.Tests/Core/Services/Registration/RegistrationMethodPerStoreTests.cs` (new) | The save for one store, without the tick, and with a value that is no method; what the page shows, also after a refused save; the two buttons on the customer page |

## 7. Test plan (dev site)

I change the settings and check the pages and the database. **Eduardo fills in the registration forms** (T4, T5, T6 and T6a), because they create a sign-in.

| # | Step | Expected |
|---|---|---|
| T0 | Note the settings of stores 1, 3, 4 and 5 | — |
| T1 | Store 3, *Registration* card | *Registration method* first, not ticked, showing *Standard account creation*. Department: *Required* |
| T2 | Store 3: tick, choose administrator approval, save | One new setting row, for store 3. No other customer setting changes. Store 1 keeps *Standard* |
| T3 | Registration page of stores 1, 3 and 4 | 1 and 3 ask for the department with a star. 4 has no department and asks for the branch only |
| T4 | Store 3: Eduardo sends the form without a department, then with one | Refused under the field; then registered and waiting. The packname is switched off and has the department. The customer page, opened from store 1, shows *Send welcome message*. The button is not pressed there: the e-mail would come from store 1 |
| T5 | Store 3: remove the tick, save. Eduardo registers a second person | The setting row is gone. Signed in at once, with the department |
| T6 | Store 1 (not linked to Odoo): *Use staff as packnames* off. Eduardo registers a third person in a branch that has an address | No department on the form. No packname. One address, the branch's, with the person's name, for billing and shipping. The checkout offers it |
| T6a | Store 4 (linked to Odoo): the same, with a fourth person; I open the checkout for them without placing the order | It offers the branch's address, and the person still has one address, not two |
| T6b | Store 3, no tick on the method: *Approvals* on, first reminder ticked with -1 day, save | Refused; the method still shows *Standard account creation*, the one in force |
| T7 | Store 3: *Registration is disabled* | Its registration page says so; store 1 still registers people |
| T8 | nop's *Customer settings*, *All stores* selected, saved without a change | Store 3 keeps its own method. Then the same with store 3 selected: every store without a tick takes store 3's method (restored in T11) |
| T9 | Store 3: subsidy *Optional* with one subsidy listed, once with approval and once with *Standard* | The subsidy shows only with approval; the department shows both times |
| T10 | Store 5: PackName off | Branch only |
| T11 | Restore every setting. Delete the four test customers on their customer pages and switch off their packnames | As noted in T0 |

Covered by the unit tests only: the typed address (§3, second row), because the address fields are off on the dev site, and a name taken between the check and the save.

### Results (2026-12-31)

Stores 3, 4 and 5 had no address that opens on the development machine, so their *Hosts* were changed for the run and put back.

| # | Result |
|---|---|
| T0 | Pass. All 1,086 setting rows copied before the run. The update had run (the new texts were installed) |
| T1 | Pass. As expected |
| T2 | Pass. One new row, `AdminApproval` for store 3. Nothing else changed |
| T3 | Pass. As expected. Store 5 asks for both, as store 3 |
| T4 | Pass. Eduardo saw the refusal and then the message that an administrator approves the account; the exact words of the refusal were not noted (the text is "Select your department."). Packname switched off, department Members. *Send welcome message* shows from store 1, and not for a person of store 1 |
| T5 | Pass. The row was removed. Signed in at once, packname active, department Staff |
| T6 | Pass. No packname. One address for billing and shipping, offered by the checkout |
| T6a | Pass. No packname, one address. **The delivery step offers the branch; the billing step showed an empty form**, because the branch address in the test data has no country, postcode or phone and nop offers only complete addresses. An invented billing address was typed to go on. The branch address was not copied a second time, and no order was placed |
| T6b | Pass. Refused with "Enter 0 or a number of days."; nothing saved; the method still shows *Standard account creation* |
| T7 | Pass. Store 3 shows that registration is closed; store 1 still shows the form |
| T8 | Pass. All stores: no row changed. Store 3 selected: the all-stores value became `Disabled` and store 1 closed too, as §2 says |
| T9 | Pass. Run on **store 1**, since store 3 has no subsidies. The subsidy showed with approval only, the department both times |
| T10 | Pass. As expected |
| T11 | Pass. Settings equal to T0 (only nop's own licence check date differs). Four customers deleted, both packnames switched off |

**For a store linked to Odoo:** a branch address needs its country, state, postcode and phone in Odoo (the sync copies them), or the
person types a billing address at the checkout. A store also needs its *Store URL*: the sync creates stores without one,
and nop then cannot build the links of the welcome e-mail (three warnings in the log).

## 8. Documents to update when it lands

- `MultiStore_Management_Reference.md` §8i: the table of fields, the method per store, the address
- `CLAUDE.md`: §3.2 and §13.1 (version, test count), §13.4 (`IPackNameProvisioningService`, `ISelfRegistrationService`), §15.3 (`RegistrationDepartmentMode`), §10.3 (the customer page's buttons differ from nop's)
- `LegacyVersions/SelfRegistration_41_vs_500_Analysis.md`: D1, D2 and D5 done
- `LegacyVersions/NOP41_To_500_Gap_Analysis.md`: B1 (change branch) not wanted; B5 (sign-in by store) later if needed
- This spec moves to `CWPlans/Deprecated/`
