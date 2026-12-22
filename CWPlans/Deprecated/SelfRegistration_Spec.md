# Storefront self-registration with branch, department and subsidy — CW.Core spec

**Date:** 2026-12-14. **Tier 2.** **Status:** closed 2026-12-21 (applied, unit tests and dev-site run approved). What survives is in
`CWPlans/MultiStore_Management_Reference.md` §8i and `CLAUDE.md`; this record is kept in `Deprecated/`.

**Asked by:** the manager, 2026-12-14 (`CWPlans/Odoo_Open_Questions_For_Manager.md`, *Answers of 14 December*, Q13;
Odoo reference §7 P32). Stores will let people register themselves. The registration screen offers the store's branches
and departments, and, switched on per store, a choice among the subsidies a person may pick. Every registered customer
must end up in a branch (`CustomerBranch`), because the Odoo order send holds an order whose customer has no branch.

**How to read the changes (§5).** Every block has a label:

| Label | Meaning |
|---|---|
| **ADD FILE** | A new file; create it with exactly this content (UTF-8, no byte-order mark needed) |
| **FIND → REPLACE WITH** | Replace exactly the FIND lines (whole lines, at the line numbers given) with the REPLACE lines |
| **COMMAND** | A PowerShell command run from the repository root |

Line numbers are counted in the file as it stands when that change is reached. When one file takes several blocks they
are listed bottom to top, so no block moves the lines of the next. Each change says what it depends on; the numbers are
the apply order. CW.Core files use CRLF line endings; keep them.

---

## 1. What is asked, in one paragraph

A person opening `/register` on a store that has active branches sees nop's registration form with one more section:
**Branch** (required), and, when the store asks for them, **Department** and **Subsidy**. When nop registers the account,
CW.Core links the customer to the branch (`CORE_CustomerBranch`), and, when the store gives each branch customer a
packname, creates the packname in the branch's default list with the department, and assigns the chosen subsidy to it.
Nothing changes on a store that has no active branch.

---

## 2. Analysis

### 2.1 What 4.1 did (`NOP41/Nop.Plugin.TIG.Base`, read only)

- **Route and controller.** `Controllers/CustomerController.cs` overrode nop's `Register` (route `tig/register/`). The
  POST read the departments from the form field `select_department_id`, refused a store with departments when none was
  picked ("Department is Required"), checked an `EmployeeID` was unique, ran nop's registration, then called
  `RegisterLogic.DoRegister`.
- **`RegisterLogic.PrepareRegisterModel`** (`BusinessLogic/Customers/RegisterLogic.cs`): `BranchRequired = true`;
  `AvailableBranches` = "Select Branch" (value 0) + the store's branches; `AvailableDepartments` = the store's
  departments (in 4.1 a department was a customer role); `EmployeeEnabled` / `EmployeeIdFieldTitle`. **The subsidy
  dropdown is commented out** ("disabling subsidy from other pages outside subsidy section"): 4.1 had the code for a
  subsidy at registration (`SubsidiesLogic.AssignSubsidyToCustomer`, subsidies were per customer) and switched it off.
- **`DoRegister`**: nop's profile fields and attributes, sign-in, default address, store-owner notification, then
  `LinkStaffTBranch` → `BranchService.RegisterUserInBranch` (store and branch generic attributes, admin comment,
  company, branch address), the chosen department roles added as customer roles, the employee id saved, and
  `CustomerRegisteredEvent` published.
- **Model** `Models/Customers/TIGRegisterModel.cs` extends nop's `RegisterModel` (`BrancheId`, `SubsidyId`,
  `SelectedDepartmentsIds`, `EmployeeID`, `RegisterMode` frontend/backend). **Views** `Views/Customer/Register.cshtml`
  (the storefront form: employee id, branch select, department multi-select) and `Views/_Registration.cshtml` (the
  admin variant).
- `Services/Overrides/Customer/CustomerRegistrationServiceOverride.cs` limits sign-in to the store and allows sign-in by
  employee id. It is about sign-in, not registration.

### 2.2 4.6, 4.9 and why 5.00 deleted it

- 4.6 had `CompanyRegister` (a company sign-up). 4.9 kept a `StoreRegistration` entity and the store settings
  `RegistrationScreen` / `RegistrationScreenPageName`, which saved a slug with no page behind it (a 404:
  `CWPlans/LegacyVersions/Subsidy_PackName_Gap_Analysis_And_Known_Issues.md` X-02).
- **Decision 13** (`CWPlans/Deprecated/Subsidy_PackName_Fix_Strategy.md`): "Self-registration: no — store registration
  already exists and there is no Company". Phase 8 Part 1 (2026-10-11) deleted `StoreRegistration`, the slug settings
  and the validator rule. What was deleted was the broken 4.9 company/store sign-up, not nop's own registration page,
  which 5.00 has always had.
- **The manager's answer of 14 December reverses decision 13** for the branch/department/subsidy form. This spec is
  that work. Nothing deleted in phase 8 comes back: the 4.9 entity and slug settings stay gone.

### 2.3 What 5.00 has

**nop's registration** (`Presentation/Nop.Web/Controllers/CustomerController.cs`, never edited):

- GET `Register` (lines 995–1005) and POST `Register(RegisterModel model, string returnUrl, bool captchaValid,
  IFormCollection form)` (1011–1355). The POST refuses `UserRegistrationType.Disabled`, takes the **current guest
  customer** (line 1019) and registers it in place, saves the profile fields, and publishes
  `CustomerRegisteredEvent(customer)` (line 1294) **before** it signs in (Standard), sends the activation e-mail
  (EmailValidation) or stops for approval (AdminApproval). A refused form is drawn again with
  `PrepareRegisterModelAsync(model, true, …)` and `View(model)`.
- `UserRegistrationType` (Standard / EmailValidation / AdminApproval / Disabled) is nop's **per-store** customer setting
  (*Configuration › Settings › Customer settings*). It is already the switch for whether a store lets people register,
  and AdminApproval is already the administrator approval: the account is inactive until an admin activates it.
- `CustomerRegisteredEvent` is also published by CW.Core's `PackNameRegistrationService.RegisterCustomerAsync` (the
  manager's *Add packname* form and the Excel import). A consumer must act only for the storefront form.
- nop's event publisher catches and logs a consumer's exception (`Libraries/Nop.Services/Events/EventPublisher.cs`
  lines 30–51): a failure in CW's consumer cannot stop nop's registration.
- **The view** `Presentation/Nop.Web/Views/Customer/Register.cshtml` (466 lines) has two widget zones, `RegisterTop`
  (line 17) and `RegisterBottom` (line 465), and **both are outside the `<form>`** (lines 18–461). A field drawn in a
  zone is not posted. Fields inside the form need a copy of the view.

**CW.Core's model of branch, department and subsidy:**

- **Branch** — `CORE_CustomerBranch` (1:1 with the customer) is what the Odoo send reads. The admin customer page links a
  customer to a branch whatever the feature switches say. Each branch's `Active = false` means "no new assignments".
- **Department** — in 5.00 a department is `PackName.DepartmentId`, one per packname. Department customer roles (`DEP_`,
  `Department.CustomerRoleId`) are hidden from role lists and added only in the packname context
  (`CustomerOverrideService`); the order approval rule reads a customer's departments from their own packnames
  (`OrderApprovalRuleService` lines 86–100). **A customer without a packname has no department.**
- **Subsidy** — assigned to a packname (`CORE_SUB_SubsidyPackName`), never to a customer. **A customer without a
  packname cannot have a subsidy.**
- **The packname a branch customer gets** — `IPackNameProvisioningService.ProvisionCustomerBranchAsync`: when the
  PackName feature is on and the store's `UseStaffAsPackName` is ticked, a customer linked to a branch gets a packname in
  the branch's default active list (created when the branch has none), named after the customer; a name the list
  already has is refused with a reason. The admin customer page calls it on Create / Edit.

### 2.4 What follows

1. The **branch** can always be offered: it needs no packname and no feature switch.
2. The **department** and the **subsidy** can only be offered when registration creates a packname — that is, when the
   PackName feature is on and the store uses staff as packnames. Without one there is nothing to hold them (§4 Q1).
3. A packname is refused when the branch's list already has that name. The registration must find that out **before**
   nop creates the account, or the person ends up registered without the packname their department and subsidy
   belong to (§4 Q6).

---

## 3. Design

### 3.1 Where the fields go

| Option | Verdict |
|---|---|
| nop's `RegisterTop` / `RegisterBottom` widget zones | **No** — both are outside the form; nothing drawn there is posted |
| Override nop's `Register` route with a CW controller (as 4.1 did) | **No** — the POST is 340 lines of nop code (captcha, GDPR, attributes, addresses, e-mails, events) that would be copied and re-diffed on every upgrade, for three fields |
| **A CW.Core copy of nop's `Views/Customer/Register.cshtml` with one line added, plus a global action filter and an event consumer** | **Yes** — nop's action runs unchanged; the copy differs from nop's by one invoke line and a header comment, and a unit test fails when nop changes its view |

The copy is found first because CW.Core's `ViewLocationExpander` puts `~/Plugins/CW.Core/Views/{1}/{0}.cshtml` ahead of
nop's and the theme's (`CLAUDE.md` §10.4). `CW.Standard` ships no `Customer/Register.cshtml` (only `Login.cshtml`), so
nothing collides today. The copy joins §10.3's table and §10.4's collision set at closure (§9).

**The copy calls the view component directly, not through a CW widget zone.** The Promotions › Reminders copy uses a
zone, but a widget zone draws only while the CW.Core widget is active for the store, and here the filter requires the
branch whatever the page drew. A direct call makes the page and the check read the same answer
(`ISelfRegistrationService.GetOptionsAsync`) in every case.

### 3.2 The flow

```
GET /register
  nop CustomerController.Register  →  View("Register")  →  CW copy of the view
     └─ SelfRegistrationViewComponent → SelfRegistrationModelFactory → ISelfRegistrationService.GetOptionsAsync(store)
        draws nothing when the store has no active branch

POST /register
  SelfRegistrationFilter (global, before the action; nop's CustomerController + method Register + POST only)
     reads CWRegistration.BranchId / DepartmentId / SubsidyId from the form (0 when left out)
     ISelfRegistrationService.ValidateAsync(store, choice, the packname name nop's fields will give)
        errors → ModelState ("CWRegistration.<field>", or the model-level key for a name already in the branch)
        valid  → SelfRegistrationContext.Choice
  nop's action: ModelState invalid → form drawn again (the component shows what was posted, with the errors)
                valid → registers the current guest → publishes CustomerRegisteredEvent
  SelfRegistrationEventConsumer (only when the context holds a choice)
     ISelfRegistrationService.ApplyAsync(customer, choice), one transaction:
        CORE_CustomerBranch → ProvisionCustomerBranchAsync (packname) → packname DepartmentId → SubsidyPackName
```

What the filter requires is computed from the **store**, never from what was posted: a form posted without the branch
field is refused like one that left it empty.

### 3.3 Rules

| Field | Shown when | Required when | Gated by |
|---|---|---|---|
| Branch | the store has at least one **active** branch | always, when shown | nothing — the admin customer page's branch link is not feature-gated either (`Feature_Toggles_Reference.md`) |
| Department | registration creates a packname (PackName on **and** `UseStaffAsPackName`), nop's *Registration method* for the store is **AdminApproval** (§4 Q12), `RegistrationDepartmentMode` is Optional or Required, and the store has an active department | mode is Required | PackName |
| Subsidy | registration creates a packname, nop's *Registration method* is **AdminApproval**, the **Subsidy** feature is on, `RegistrationSubsidyMode` is Optional or Required, and at least one subsidy of `RegistrationSubsidyIds` is active | mode is Required | Subsidy (which implies PackName) |

- A mode the settings do not know (a value other than 0, 1, 2) is read as Hidden.
- A field not shown is never applied, even if a crafted post sends it.
- The branch list is every active branch of the store, shown under its parents' names (`Head Office > Sydney`), sorted
  by that text. The department list is the store's active departments by name. A subsidy shows its name and description.
- A department or subsidy of another store, an inactive one, or one not on the list is refused as "select a …".
- The packname name is checked against the branch's default active list before nop creates the account; a clash refuses
  the form with a message at the top (§4 Q6).

### 3.4 Settings (per store, `MultiStoreSettings`)

| Setting | Type | Default | Meaning |
|---|---|---|---|
| `RegistrationDepartmentMode` | int (`RegistrationFieldMode`) | 0 Hidden | Department on the registration form: 0 Hidden, 1 Optional, 2 Required |
| `RegistrationSubsidyMode` | int (`RegistrationFieldMode`) | 0 Hidden | Subsidy on the registration form, same values |
| `RegistrationSubsidyIds` | `List<int>` | empty | The subsidies the form offers; one no longer active drops off the form (and off the admin picker, so the next save forgets it) |

They are edited on **Manage Store › Store Settings › Registration** (the existing card, per store with *override for
this store*), not on *CW Admin › Default settings*: like `DefaultPackNameCustomerRoleIds` beside them, subsidies belong
to one store. The department rows show while PackName and *Use staff as packnames* are ticked; the subsidy rows while
Subsidy and *Use staff as packnames* are ticked. No validator rule: the modes are picked from a list, and a crafted value
is read as Hidden.

**No CW master switch** (§4 Q5): nop's per-store *Registration method* says whether people may register; CW only adds the
fields. On a store with active branches the branch is required as soon as nop lets people register.

### 3.5 Account activation and approval

- **Standard** — registered and signed in; the branch link and the packname (when the store creates one) are written
  before the sign-in. **No department and no subsidy are offered** (§4 Q12): the person would be using them at once.
- **EmailValidation** — the account waits for the e-mail link; branch and packname are written at registration, the
  packname **switched off** until the link is followed; no department and no subsidy (Q12).
- **AdminApproval** — the account is inactive until an admin activates it on the customer page; CW's records are
  written at registration, the department and the subsidy included, and the packname is **switched off** until the admin
  activates the account (§4 Q7, decided 2026-12-21), so no manager can order for it before the approval. To refuse a
  registration, the admin deletes the customer; the packname loses its customer (`PackNameCustomerDeletedEventConsumer`)
  and stays switched off, to be deleted or kept by hand.
- **The rule is the provisioning's, not the form's.** Every packname `PackNameProvisioningService` creates for a
  customer (registration, the admin customer page, *Generate packnames*) is switched off while the customer's account is
  not active, and the customer's generic attribute `CW_PackNameAwaitsAccount` names it.
  `PackNameAccountActivationEventConsumer` (on every update of a customer, because nop publishes no event when an admin
  ticks Active) switches it on the first time the account is seen active, and only then removes the attribute, so a save
  that fails is tried again at the next update. The wait also ends when anyone switches the packname on while the
  account waits; a packname switched off after the wait ended stays off.

### 3.6 Failure handling

- The account (nop) and CW's records are not one transaction: nop has committed the customer before the event.
  CW's records are written in one transaction (`PackNameTransaction`), all or nothing.
- If CW's part throws, nop's publisher logs the error and the registration completes **without a branch**. The Odoo send
  then holds that customer's orders, which is visible on the order page, and the admin links the branch on the customer
  page (which also provisions the packname).
- If another registration took the packname name between the check and the save, the customer keeps the branch, gets no
  packname (so no department or subsidy), and a warning is logged naming the customer.

### 3.7 Out of scope (follow-ups, §4)

Employee number on the form (Q9); a branch for customers created by an external sign-in (SSO auto-registration, Q10);
claiming an existing packname that has no account, and freeing a name held by an account that never activated (Q6);
restricting the branches by e-mail domain (`Branch.DomainRegistrationFilter`, unused since 4.9; Q12).

---

## 4. Questions for Eduardo

Each with my recommendation first. **Answered 2026-12-14: Eduardo accepted every recommendation (Q1–Q12).** The changes in
§5 follow them.

**Q1. When is a packname created for a registrant?**
- **(Recommended) Follow the store's `UseStaffAsPackName`**, as the admin customer page does. One rule for every customer
  linked to a branch, and the department and subsidy fields appear only when it is ticked (nothing else can hold them).
- Always create one on a store with PackName on, whatever `UseStaffAsPackName` says. Changes `GetOptionsAsync` and
  `ApplyAsync` (they would create the packname themselves instead of calling `ProvisionCustomerBranchAsync`), and the
  store would get packnames for registrants but not for customers an admin links.

**Q2. Where is it recorded which subsidies a person may pick?**
- **(Recommended) A store setting, `RegistrationSubsidyIds`**, edited on the Registration card. No migration, and the
  whole registration form is configured in one card.
- A new `Subsidy.SelectableAtRegistration` column with a migration and a checkbox on the subsidy form. Clearer on the
  subsidy, but the registration set-up is then in two places.

**Q3. One subsidy or several?**
- **(Recommended) One** (a radio list), as 4.1's commented-out dropdown. A packname can hold several, so this can widen
  later without a data change.
- Several (checkboxes); `SubsidyId` becomes a list and Required means "at least one".

**Q4. How is each field switched?**
- **(Recommended) Hidden / Optional / Required per store** for the department and the subsidy.
- Two booleans each (shown, required).

**Q5. Is there a CW switch for self-registration?**
- **(Recommended) No.** nop's per-store *Registration method* already decides whether people register; the branch is
  required whenever the store has an active branch. A store that does not want it keeps nop's method on Disabled.
- A `SelfRegistrationEnable` setting; without it the CW section is not drawn and registrants get no branch (their orders
  are then held by the Odoo send).

**Q6. The branch already has a packname of the registrant's name.**
- **(Recommended) Refuse the form** with a message that does not repeat the name ("This branch already has someone
  set up under your name. Contact the store to be given access."), so the form cannot be used to read the names of a
  branch. The person is not registered, so no account without a packname is left behind.
- Register them without a packname (branch only; no department or subsidy), and log it.
- Follow-up either way: claiming an existing packname that has no account (by employee number, for instance) is its
  own design and not in this spec. So is a name held by a registration that never activated (EmailValidation, or an
  AdminApproval account never approved): the admin deletes that customer **and** its packname, which frees the name.
  Creating the packname only on `CustomerActivatedEvent` would avoid it, at the cost of a second consumer and of
  checking the name twice.

**Q7. On an AdminApproval store, is the packname active before the account is approved?**
- **(Recommended) Yes.** The inactive account cannot sign in, so the packname cannot order; an admin who refuses the
  registration deletes the customer. **The premise was wrong** (code review, §11 finding 4): the account cannot order, but
  a manager of the list can order for the packname. Asked again on 2026-12-21.
- Create the packname inactive and activate it when nop activates the customer (an extra consumer of the activation).
- **Decided 2026-12-21: inactive until the account is activated** (§3.5).

**Q8. Which branches does the form list?**
- **(Recommended) Every active branch of the store, under its parents' names.** For an Odoo store that is the head
  offices and their delivery addresses. Whether Odoo accepts an order from a customer linked to a delivery-address branch
  is checked in the test plan (T12); if it does not, the answer is to list head offices only, not to teach CW.Core the
  Odoo card-code rule.
- Head offices only (branches without a parent).

**Q9. Employee number on the form (4.1 had one)?**
- **(Recommended) Not now.** It would go on the packname (`EmployeeNumber`, shown when `EmployeeNumberEnabled`), and
  4.1's sign-in by employee number is not in 5.00. A follow-up if a store asks.

**Q10. External sign-in (SSO) creates customers without the form.**
- **(Recommended) Out of scope.** Those customers get no branch, as today; the admin links it. A follow-up if an SSO store
  needs automatic branches (for example a branch per identity-provider group).

**Q11. Do registrants get the store's `DefaultPackNameCustomerRoleIds`?**
- **(Recommended) No.** Those roles are for accounts a manager creates on the storefront *Add packname* form; a registrant
  gets nop's own roles (Registered). Department roles come with the packname's department, as for every packname.
- Yes, add them in `ApplyAsync`.

**Q12. Who may give themselves a department and a subsidy?** The registration page is open to anyone, even on a closed
store, and on a Standard store the person is signed in at once. A department brings its catalogue and decides the
order approval rule (a department without a rule skips approval); a subsidy is credit to spend.
- **(Recommended) Offer the department and the subsidy only when nop's *Registration method* for the store is
  AdminApproval**, so an administrator checks them before the account can be used. With Standard or EmailValidation the
  form offers the branch only. The branch is offered everywhere: it is what the manager asked for, so orders reach Odoo.
- Offer them on every store and accept the risk (the store chooses by its registration method).
- Restrict the branches a person may pick by e-mail domain (`Branch.DomainRegistrationFilter`, a column 4.9 left
  unused). Useful on any store; a follow-up.

**Design change after the review.** The first draft offered the department and the subsidy whatever nop's registration
method was. The independent review pointed out that on a Standard store a stranger would be signed in at once with a
department and subsidy credit they chose themselves; Q12's recommendation (AdminApproval only) is now in `GetOptionsAsync`
(change 7b). The draft also echoed the clashing name in the refusal (Q6); the message no longer repeats it.

---

## 5. Changes

Twenty-three changes. 1–9 are the domain, services and text, 10–16 the storefront form, 17–18 wiring, 19–22 the admin
card, 23 the plugin version. Every path is under `Plugins/Nop.Plugin.CW.Core/` unless it says otherwise.

### Change 1 — the field mode enum

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Domain/Settings/RegistrationFieldMode.cs` — depends on: nothing.

```csharp
namespace Nop.Plugin.CW.Core.Domain.Settings;

/// <summary>
/// How the storefront registration form shows one of CW's optional fields
/// </summary>
public enum RegistrationFieldMode
{
    /// <summary>Not on the form</summary>
    Hidden = 0,

    /// <summary>On the form; may be left empty</summary>
    Optional = 1,

    /// <summary>On the form; must be filled in</summary>
    Required = 2
}
```

### Change 2 — the three settings

`Plugins/Nop.Plugin.CW.Core/Domain/Settings/MultiStoreSettings.cs` — depends on: nothing.

**FIND** (lines 172–175, the end of the file):

```csharp
    public int ApprovalExpiryDays { get; set; }

    #endregion
}
```

**REPLACE WITH:**

```csharp
    public int ApprovalExpiryDays { get; set; }

    #endregion

    #region Self-registration

    /// <summary>
    /// Whether the storefront registration form asks for a department (a RegistrationFieldMode value). Read only while
    /// the store gives each branch customer a packname, since the department is the packname's
    /// </summary>
    public int RegistrationDepartmentMode { get; set; }

    /// <summary>
    /// Whether the storefront registration form offers a subsidy (a RegistrationFieldMode value). Read only while
    /// subsidies are on and the store gives each branch customer a packname, since a subsidy is assigned to the packname
    /// </summary>
    public int RegistrationSubsidyMode { get; set; }

    /// <summary>
    /// The subsidies the registration form offers; one that is no longer active is left off the form
    /// </summary>
    public List<int> RegistrationSubsidyIds { get; set; } = new();

    #endregion
}
```

### Change 3 — the name a customer's packname gets

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Helpers/PackNameCustomerNameHelper.cs` — depends on: nothing.

```csharp
namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// The name of the packname created for a customer. The registration form checks it before the customer exists, and
/// provisioning gives it once they do, so both read it here. Pure: no database.
/// </summary>
public static class PackNameCustomerNameHelper
{
    /// <summary>
    /// The customer's first and last name; their e-mail when they have neither, their username when they have no e-mail
    /// </summary>
    /// <param name="firstName">First name</param>
    /// <param name="lastName">Last name</param>
    /// <param name="email">E-mail</param>
    /// <param name="username">Username</param>
    /// <returns>The packname's name; empty when the customer has none of the four</returns>
    public static string GetName(string firstName, string lastName, string email, string username)
    {
        var name = $"{firstName} {lastName}".Trim();

        if (string.IsNullOrEmpty(name))
            name = !string.IsNullOrEmpty(email) ? email : username ?? string.Empty;

        return name;
    }
}
```

### Change 4 — two provisioning questions on the interface

`Plugins/Nop.Plugin.CW.Core/Services/PackNames/IPackNameProvisioningService.cs` — depends on: nothing.

**FIND** (line 54):

```csharp
    Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId);
```

**REPLACE WITH** (the line, then two new members; 24 lines):

```csharp
    Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId);

    /// <summary>
    /// Whether a customer linked to a branch of the store gets a packname: the PackName feature is on and the store uses
    /// staff as packnames
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when ProvisionCustomerBranchAsync creates packnames in the store
    /// </returns>
    Task<bool> CreatesPackNameForBranchCustomersAsync(int storeId);

    /// <summary>
    /// Whether the packname a new customer of the branch would get is refused because the branch's default active list
    /// already has one of that name. False when the store creates no packname for branch customers
    /// </summary>
    /// <param name="branchId">The branch the customer is joining</param>
    /// <param name="packNameName">The name the packname would get</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the name is taken
    /// </returns>
    Task<bool> NewCustomerPackNameNameExistsAsync(int branchId, string packNameName);
```

### Change 5 — provisioning answers them, and names packnames through the helper

`Plugins/Nop.Plugin.CW.Core/Services/PackNames/PackNameProvisioningService.cs` — depends on: 3, 4. Three blocks, bottom to
top.

**5a. FIND** (lines 232–275, `ProvisionCustomerBranchAsync` with its doc comment):

```csharp
    /// <summary>
    /// Applies the store's automation to a customer who has just been linked to a branch: when the store uses staff as
    /// packnames and the customer has none, one is created in the branch's default list, which is created when the
    /// branch has none
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branchId">The branch the customer was linked to</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains why no packname was created when the store asks for one but the list already has a
    /// packname of the customer's name; otherwise null
    /// </returns>
    public virtual async Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return null;

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, branch.StoreId))
            return null;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(branch.StoreId);

        if (!storeSettings.UseStaffAsPackName)
            return null;

        if (await _packNameService.GetPackNameByCustomerIdAsync(customer.Id) != null)
            return null;

        var packNameList = await EnsureDefaultPackNameListAsync(branch, (PackNameListNameFrom)storeSettings.PackNameListNameFrom);
        var packName = BuildPackName(packNameList, customer);

        //every other insert path refuses a name the list already has; provisioning skips the customer and says why
        if (await _packNameService.PackNameNameExistsAsync(packNameList.Id, packName.Name))
            return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNotCreated"),
                packName.Name, packNameList.Name);

        await _packNameService.InsertPackNameAsync(packName);

        return null;
    }
```

**REPLACE WITH** (the same method reading the rule from `CreatesPackNameForBranchCustomersAsync`, then the two new
methods; behaviour of `ProvisionCustomerBranchAsync` unchanged):

```csharp
    /// <summary>
    /// Applies the store's automation to a customer who has just been linked to a branch: when the store uses staff as
    /// packnames and the customer has none, one is created in the branch's default list, which is created when the
    /// branch has none
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="branchId">The branch the customer was linked to</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains why no packname was created when the store asks for one but the list already has a
    /// packname of the customer's name; otherwise null
    /// </returns>
    public virtual async Task<string> ProvisionCustomerBranchAsync(Customer customer, int branchId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted)
            return null;

        if (!await CreatesPackNameForBranchCustomersAsync(branch.StoreId))
            return null;

        if (await _packNameService.GetPackNameByCustomerIdAsync(customer.Id) != null)
            return null;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(branch.StoreId);
        var packNameList = await EnsureDefaultPackNameListAsync(branch, (PackNameListNameFrom)storeSettings.PackNameListNameFrom);
        var packName = BuildPackName(packNameList, customer);

        //every other insert path refuses a name the list already has; provisioning skips the customer and says why
        if (await _packNameService.PackNameNameExistsAsync(packNameList.Id, packName.Name))
            return string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Customers.Customer.Fields.BranchId.PackNameNotCreated"),
                packName.Name, packNameList.Name);

        await _packNameService.InsertPackNameAsync(packName);

        return null;
    }

    /// <summary>
    /// Whether a customer linked to a branch of the store gets a packname: the PackName feature is on and the store uses
    /// staff as packnames
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when ProvisionCustomerBranchAsync creates packnames in the store
    /// </returns>
    public virtual async Task<bool> CreatesPackNameForBranchCustomersAsync(int storeId)
    {
        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId))
            return false;

        var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId);

        return storeSettings.UseStaffAsPackName;
    }

    /// <summary>
    /// Whether the packname a new customer of the branch would get is refused because the branch's default active list
    /// already has one of that name. False when the store creates no packname for branch customers
    /// </summary>
    /// <param name="branchId">The branch the customer is joining</param>
    /// <param name="packNameName">The name the packname would get</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when the name is taken
    /// </returns>
    public virtual async Task<bool> NewCustomerPackNameNameExistsAsync(int branchId, string packNameName)
    {
        var branch = await _branchService.GetBranchByIdAsync(branchId);

        if (branch == null || branch.Deleted || !await CreatesPackNameForBranchCustomersAsync(branch.StoreId))
            return false;

        //the list ProvisionCustomerBranchAsync puts the packname in; a branch without an active list gets a new, empty one
        var packNameList = await GetDefaultActivePackNameListAsync(branch);

        return packNameList != null && await _packNameService.PackNameNameExistsAsync(packNameList.Id, packNameName);
    }
```

**5b. FIND** (lines 114–117, in `BuildPackName`):

```csharp
        var name = $"{customer.FirstName} {customer.LastName}".Trim();

        if (string.IsNullOrEmpty(name))
            name = !string.IsNullOrEmpty(customer.Email) ? customer.Email : customer.Username ?? string.Empty;
```

**REPLACE WITH** (one line):

```csharp
        var name = PackNameCustomerNameHelper.GetName(customer.FirstName, customer.LastName, customer.Email, customer.Username);
```

**5c. FIND** (line 5):

```csharp
using Nop.Plugin.CW.Core.Domain.Settings;
```

**REPLACE WITH:**

```csharp
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
```

### Change 6 — the choice, its check and the options (input records of the service)

Four **ADD FILE**s in the new folder `Plugins/Nop.Plugin.CW.Core/Services/Registration/` — depend on: nothing.

**6a. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationChoice.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// What a person registering on the storefront picked in CW's fields
/// </summary>
/// <param name="BranchId">The branch; 0 when none was picked</param>
/// <param name="DepartmentId">The department; 0 when none was picked</param>
/// <param name="SubsidyId">The subsidy; 0 when none was picked</param>
public record SelfRegistrationChoice(int BranchId, int DepartmentId, int SubsidyId);
```

**6b. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationValidation.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The check of a registration form's CW fields
/// </summary>
/// <param name="Errors">
/// The messages by field: the SelfRegistrationChoice property name, or an empty key for a message about the whole form
/// </param>
/// <param name="Choice">
/// The choice to apply, with the fields the store does not offer cleared; null when the store offers no field
/// </param>
public record SelfRegistrationValidation(IDictionary<string, string> Errors, SelfRegistrationChoice Choice);
```

**6c. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationOptions.cs`

```csharp
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// What the registration form of a store offers. The form and the check of a posted form both read it, so what is
/// required is always what was shown.
/// </summary>
public class SelfRegistrationOptions
{
    /// <summary>The store's active branches; none means the store offers no CW field</summary>
    public IList<Branch> Branches { get; init; } = [];

    /// <summary>How the department is asked for; Hidden when the store has no active department to offer</summary>
    public RegistrationFieldMode Department { get; init; }

    /// <summary>The store's active departments, when the department is asked for</summary>
    public IList<Department> Departments { get; init; } = [];

    /// <summary>How the subsidy is offered; Hidden when none of the listed subsidies is active</summary>
    public RegistrationFieldMode Subsidy { get; init; }

    /// <summary>The listed subsidies that are active, when the subsidy is offered</summary>
    public IList<Subsidy> Subsidies { get; init; } = [];

    /// <summary>Whether the form shows CW's section at all</summary>
    public bool IsOffered => Branches.Count > 0;
}
```

**6d. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationContext.cs`

```csharp
namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// Carries the registration form's CW fields through one request: the filter reads and checks them before nop's
/// Register action runs, the form drawn again after a refusal shows what was posted, and the event consumer applies the
/// checked choice once nop has registered the customer. Scoped: one per request.
/// </summary>
public class SelfRegistrationContext
{
    /// <summary>What the form posted, checked or not; null outside a post of the registration form</summary>
    public SelfRegistrationChoice Posted { get; set; }

    /// <summary>The checked choice to apply; null when there is nothing to apply</summary>
    public SelfRegistrationChoice Choice { get; set; }
}
```

### Change 7 — the self-registration service

Two **ADD FILE**s — depend on: 1, 2, 4, 6.

**7a. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/ISelfRegistrationService.cs`

```csharp
using Nop.Core.Domain.Customers;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The branch, department and subsidy a person picks when registering on the storefront
/// </summary>
public interface ISelfRegistrationService
{
    /// <summary>
    /// Gets what the store's registration form offers
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the options; IsOffered is false when the store has no active branch
    /// </returns>
    Task<SelfRegistrationOptions> GetOptionsAsync(int storeId);

    /// <summary>
    /// Checks a posted choice against what the store's form offers, and the name of the packname it would create against
    /// the branch's list
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <param name="choice">What was posted; fields left out are 0</param>
    /// <param name="packNameName">The name the customer's packname would get</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the errors, and the choice to apply
    /// </returns>
    Task<SelfRegistrationValidation> ValidateAsync(int storeId, SelfRegistrationChoice choice, string packNameName);

    /// <summary>
    /// Applies a checked choice to a customer nop has just registered, in one transaction: the branch link, the packname
    /// the store gives branch customers, its department, and the subsidy
    /// </summary>
    /// <param name="customer">The registered customer</param>
    /// <param name="choice">The checked choice (SelfRegistrationValidation.Choice)</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task ApplyAsync(Customer customer, SelfRegistrationChoice choice);
}
```

**7b. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationService.cs`

```csharp
using System.Transactions;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The branch, department and subsidy a person picks when registering on the storefront. The branch is always offered
/// when the store has an active one; the department and the subsidy belong to the packname, so they are offered only
/// when registration creates one (IPackNameProvisioningService.CreatesPackNameForBranchCustomersAsync)
/// </summary>
public class SelfRegistrationService : ISelfRegistrationService
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ICustomerOverrideService _customerService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly ILocalizationService _localizationService;
    protected readonly ILogger _logger;
    protected readonly IMultiStoreService _multiStoreService;
    protected readonly IPackNameProvisioningService _packNameProvisioningService;
    protected readonly IPackNameService _packNameService;
    protected readonly ISettingService _settingService;
    protected readonly ISubsidyService _subsidyService;

    #endregion

    #region Ctor

    public SelfRegistrationService(IBranchService branchService,
        ICustomerActivityService customerActivityService,
        ICustomerOverrideService customerService,
        ICWFeatureService cwFeatureService,
        ILocalizationService localizationService,
        ILogger logger,
        IMultiStoreService multiStoreService,
        IPackNameProvisioningService packNameProvisioningService,
        IPackNameService packNameService,
        ISettingService settingService,
        ISubsidyService subsidyService)
    {
        _branchService = branchService;
        _customerActivityService = customerActivityService;
        _customerService = customerService;
        _cwFeatureService = cwFeatureService;
        _localizationService = localizationService;
        _logger = logger;
        _multiStoreService = multiStoreService;
        _packNameProvisioningService = packNameProvisioningService;
        _packNameService = packNameService;
        _settingService = settingService;
        _subsidyService = subsidyService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// A stored field mode; a value the enum does not know is read as Hidden
    /// </summary>
    /// <param name="value">The stored value</param>
    protected static RegistrationFieldMode AsFieldMode(int value)
    {
        var mode = (RegistrationFieldMode)value;

        return Enum.IsDefined(mode) ? mode : RegistrationFieldMode.Hidden;
    }

    /// <summary>
    /// Checks one optional field: an id that is not offered is refused, and so is none when the field is required
    /// </summary>
    /// <param name="mode">How the store asks for the field</param>
    /// <param name="postedId">The posted id; 0 when none</param>
    /// <param name="offeredIds">The ids the form offered</param>
    /// <returns>The id to apply (0 when the field is hidden or left empty), and whether the posted value is refused</returns>
    protected static (int id, bool refused) CheckField(RegistrationFieldMode mode, int postedId, IEnumerable<int> offeredIds)
    {
        if (mode == RegistrationFieldMode.Hidden)
            return (0, false);

        if (postedId == 0)
            return (0, mode == RegistrationFieldMode.Required);

        return offeredIds.Contains(postedId) ? (postedId, false) : (0, true);
    }

    #endregion

    #region Methods

    public virtual async Task<SelfRegistrationOptions> GetOptionsAsync(int storeId)
    {
        var branches = (await _branchService.GetAllBranchesByStoreIdAsync(storeId)).Where(branch => branch.Active).ToList();

        if (branches.Count == 0)
            return new SelfRegistrationOptions();

        //a department and a subsidy are the packname's; without one there is nothing to hold them
        if (!await _packNameProvisioningService.CreatesPackNameForBranchCustomersAsync(storeId))
            return new SelfRegistrationOptions { Branches = branches };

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
        var listedSubsidyIds = storeSettings.RegistrationSubsidyIds ?? [];
        var subsidies = subsidyMode == RegistrationFieldMode.Hidden
            ? []
            : (await _subsidyService.GetActiveSubsidiesByStoreIdAsync(storeId)).Where(subsidy => listedSubsidyIds.Contains(subsidy.Id)).ToList();

        return new SelfRegistrationOptions
        {
            Branches = branches,
            Department = departments.Count > 0 ? departmentMode : RegistrationFieldMode.Hidden,
            Departments = departments,
            Subsidy = subsidies.Count > 0 ? subsidyMode : RegistrationFieldMode.Hidden,
            Subsidies = subsidies
        };
    }

    public virtual async Task<SelfRegistrationValidation> ValidateAsync(int storeId, SelfRegistrationChoice choice, string packNameName)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var errors = new Dictionary<string, string>();
        var options = await GetOptionsAsync(storeId);

        if (!options.IsOffered)
            return new SelfRegistrationValidation(errors, null);

        if (options.Branches.All(branch => branch.Id != choice.BranchId))
            errors[nameof(SelfRegistrationChoice.BranchId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Branch.Required");

        var (departmentId, departmentRefused) = CheckField(options.Department, choice.DepartmentId, options.Departments.Select(department => department.Id));

        if (departmentRefused)
            errors[nameof(SelfRegistrationChoice.DepartmentId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Department.Required");

        var (subsidyId, subsidyRefused) = CheckField(options.Subsidy, choice.SubsidyId, options.Subsidies.Select(subsidy => subsidy.Id));

        if (subsidyRefused)
            errors[nameof(SelfRegistrationChoice.SubsidyId)] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Subsidy.Required");

        //checked before nop creates the account: a refused packname would leave a customer without the department and
        //subsidy it holds
        if (errors.Count == 0 && await _packNameProvisioningService.NewCustomerPackNameNameExistsAsync(choice.BranchId, packNameName))
            errors[string.Empty] = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameExists");

        return new SelfRegistrationValidation(errors, new SelfRegistrationChoice(choice.BranchId, departmentId, subsidyId));
    }

    public virtual async Task ApplyAsync(Customer customer, SelfRegistrationChoice choice)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(choice);

        using var scope = PackNameTransaction.Begin(TransactionManager.DefaultTimeout);

        //the link the Odoo order send reads; a customer who already has one was not made by this form, and keeps it
        if (await _customerService.GetCustomerBranchByIdAsync(customer.Id) == null)
            await _customerService.InsertCustomerBranchAsync(new CustomerBranch
            {
                Id = customer.Id,
                BranchId = choice.BranchId,
                LastModifiedDateUtc = DateTime.UtcNow
            });

        var notCreated = await _packNameProvisioningService.ProvisionCustomerBranchAsync(customer, choice.BranchId);

        if (notCreated != null)
        {
            //the name was free when the form was checked and has been taken since: the customer keeps the branch
            await _logger.WarningAsync(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.PackNameNotCreated"),
                customer.Email, notCreated), customer: customer);

            scope.Complete();

            return;
        }

        var packName = await _packNameService.GetPackNameByCustomerIdAsync(customer.Id);

        if (packName != null && choice.DepartmentId > 0)
        {
            packName.DepartmentId = choice.DepartmentId;
            await _packNameService.UpdatePackNameAsync(packName);
        }

        if (packName != null && choice.SubsidyId > 0)
        {
            await _subsidyService.InsertSubsidyPackNameAsync(new SubsidyPackName
            {
                PackNameId = packName.Id,
                SubsidyId = choice.SubsidyId,
                CreatorId = customer.Id,
                CreatedOnUtc = DateTime.UtcNow,
                Active = true
            });

            await _customerActivityService.InsertActivityAsync("AddSubsidyPackName",
                string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.AddSubsidyPackName"), choice.SubsidyId, 1));
        }

        scope.Complete();
    }

    #endregion
}
```

> `ICustomerActivityService` is `Nop.Services.Logging` (same `using` as `ILogger`). `PackNameTransaction` is in
> `Services.PackNames`. The packname lookup after provisioning sees the new packname: inserting a packname clears
> `CW.packname.bycustomer.*` (`PackNameCacheEvenConsumer`).

### Change 8 — the event consumer

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationEventConsumer.cs` — depends on: 6, 7.

```csharp
using Nop.Core.Domain.Customers;
using Nop.Services.Events;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// Applies the registration form's branch, department and subsidy once nop has registered the customer. The manager's
/// Add packname form and the packname import publish the same event; only the storefront form leaves a choice in the
/// context, so only it is acted on. nop's publisher logs an exception here and lets the registration finish: the
/// customer is then registered without a branch.
/// </summary>
public class SelfRegistrationEventConsumer : IConsumer<CustomerRegisteredEvent>
{
    #region Fields

    protected readonly ISelfRegistrationService _selfRegistrationService;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationEventConsumer(ISelfRegistrationService selfRegistrationService,
        SelfRegistrationContext selfRegistrationContext)
    {
        _selfRegistrationService = selfRegistrationService;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Methods

    public async Task HandleEventAsync(CustomerRegisteredEvent eventMessage)
    {
        var choice = _selfRegistrationContext.Choice;

        if (choice == null)
            return;

        //applied once, to the customer this request registers
        _selfRegistrationContext.Choice = null;

        await _selfRegistrationService.ApplyAsync(eventMessage.Customer, choice);
    }

    #endregion
}
```

### Change 9 — the text

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Services/Registration/SelfRegistrationLocaleResources.cs` — depends on: nothing.

```csharp
namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The text of the storefront self-registration, installed with the plugin's other resources
/// </summary>
public static class SelfRegistrationLocaleResources
{
    /// <summary>
    /// Every resource of the self-registration, by key
    /// </summary>
    public static Dictionary<string, string> Resources => new()
    {
        //store settings, Registration card
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode"] = "Department on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode.Hint"] = "Whether people registering on the storefront pick their department. Offered only while the store creates a packname for each branch customer (Use staff as packnames), because the department is the packname's, only when the store has an active department, and only when the store's registration method (Customer settings) is Admin approval: the department decides the catalogue and the order approval rule, so an administrator checks it before the account can be used.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode"] = "Subsidy on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode.Hint"] = "Whether people registering on the storefront pick one of the subsidies listed below. Offered only while subsidies are on and the store creates a packname for each branch customer, because the subsidy is assigned to the packname, and only when the store's registration method (Customer settings) is Admin approval, so an administrator checks the subsidy before the credit can be spent.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyIds"] = "Subsidies offered at registration",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyIds.Hint"] = "The active subsidies a person may pick when registering. A subsidy that is switched off or deleted drops off the form.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Hidden"] = "Not shown",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Optional"] = "Optional",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Required"] = "Required",

        //the storefront form
        ["Plugins.CW.Core.Registration.Title"] = "Your organisation",
        ["Plugins.CW.Core.Registration.Branch"] = "Branch",
        ["Plugins.CW.Core.Registration.Branch.Select"] = "Select your branch",
        ["Plugins.CW.Core.Registration.Branch.Required"] = "Select your branch.",
        ["Plugins.CW.Core.Registration.Department"] = "Department",
        ["Plugins.CW.Core.Registration.Department.Select"] = "Select your department",
        ["Plugins.CW.Core.Registration.Department.None"] = "No department",
        ["Plugins.CW.Core.Registration.Department.Required"] = "Select your department.",
        ["Plugins.CW.Core.Registration.Subsidy"] = "Subsidy",
        ["Plugins.CW.Core.Registration.Subsidy.None"] = "No subsidy",
        ["Plugins.CW.Core.Registration.Subsidy.Required"] = "Select a subsidy.",
        ["Plugins.CW.Core.Registration.PackNameExists"] = "This branch already has someone set up under your name. Contact the store to be given access.",

        //log
        ["Plugins.CW.Core.Registration.PackNameNotCreated"] = "Registration of {0}: the customer was linked to the branch but got no packname. {1}"
    };
}
```

### Change 10 — the storefront models

Three **ADD FILE**s in the new folder `Plugins/Nop.Plugin.CW.Core/Models/Registration/` — depend on: 1.

**10a. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Models/Registration/SelfRegistrationSubsidyModel.cs`

```csharp
using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// A subsidy the registration form offers
/// </summary>
public record SelfRegistrationSubsidyModel : BaseNopEntityModel
{
    public string Name { get; set; }

    public string Description { get; set; }
}
```

**10b. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Models/Registration/SelfRegistrationModel.cs`

```csharp
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// CW's fields of the storefront registration form
/// </summary>
public record SelfRegistrationModel : BaseNopModel
{
    [NopResourceDisplayName("Plugins.CW.Core.Registration.Branch")]
    public int BranchId { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Registration.Department")]
    public int DepartmentId { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Registration.Subsidy")]
    public int SubsidyId { get; set; }

    public RegistrationFieldMode DepartmentMode { get; set; }

    public RegistrationFieldMode SubsidyMode { get; set; }

    public IList<SelectListItem> AvailableBranches { get; set; } = [];

    public IList<SelectListItem> AvailableDepartments { get; set; } = [];

    public IList<SelfRegistrationSubsidyModel> AvailableSubsidies { get; set; } = [];
}
```

**10c. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Models/Registration/SelfRegistrationFormModel.cs`

```csharp
using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// Holds CW's fields under one name, so the form posts them as CWRegistration.* beside nop's own fields and a field
/// error is shown under the right field
/// </summary>
public record SelfRegistrationFormModel : BaseNopModel
{
    public SelfRegistrationModel CWRegistration { get; set; } = new();
}
```

### Change 11 — the storefront model factory

Two **ADD FILE**s — depend on: 6, 7, 10.

**11a. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Factories/ISelfRegistrationModelFactory.cs`

```csharp
using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Registration;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// Prepares CW's fields of the storefront registration form
/// </summary>
public interface ISelfRegistrationModelFactory
{
    /// <summary>
    /// Prepares CW's fields of the store's registration form
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <param name="posted">What the form posted, to show again after a refusal; null on a first visit</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the model, or null when the store has no active branch
    /// </returns>
    Task<SelfRegistrationFormModel> PrepareSelfRegistrationFormModelAsync(int storeId, SelfRegistrationChoice posted);
}
```

**11b. ADD FILE** `Plugins/Nop.Plugin.CW.Core/Factories/SelfRegistrationModelFactory.cs`

```csharp
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// Prepares CW's fields of the storefront registration form from what the store offers
/// (ISelfRegistrationService.GetOptionsAsync)
/// </summary>
public class SelfRegistrationModelFactory : ISelfRegistrationModelFactory
{
    #region Fields

    protected readonly IBranchService _branchService;
    protected readonly ILocalizationService _localizationService;
    protected readonly ISelfRegistrationService _selfRegistrationService;

    #endregion

    #region Ctor

    public SelfRegistrationModelFactory(IBranchService branchService,
        ILocalizationService localizationService,
        ISelfRegistrationService selfRegistrationService)
    {
        _branchService = branchService;
        _localizationService = localizationService;
        _selfRegistrationService = selfRegistrationService;
    }

    #endregion

    #region Methods

    public virtual async Task<SelfRegistrationFormModel> PrepareSelfRegistrationFormModelAsync(int storeId, SelfRegistrationChoice posted)
    {
        var options = await _selfRegistrationService.GetOptionsAsync(storeId);

        if (!options.IsOffered)
            return null;

        var model = new SelfRegistrationModel
        {
            BranchId = posted?.BranchId ?? 0,
            DepartmentId = posted?.DepartmentId ?? 0,
            SubsidyId = posted?.SubsidyId ?? 0,
            DepartmentMode = options.Department,
            SubsidyMode = options.Subsidy
        };

        //each branch under its parents' names, so two branches of one name under different head offices can be told apart
        var allBranches = await _branchService.GetAllBranchesByStoreIdAsync(storeId);
        var branchItems = new List<SelectListItem>();

        foreach (var branch in options.Branches)
            branchItems.Add(new SelectListItem
            {
                Value = branch.Id.ToString(),
                Text = await _branchService.GetFormattedBreadCrumbAsync(storeId, branch, allBranches, ">")
            });

        model.AvailableBranches.Add(new SelectListItem { Value = "0", Text = await _localizationService.GetResourceAsync("Plugins.CW.Core.Registration.Branch.Select") });

        foreach (var item in branchItems.OrderBy(item => item.Text, StringComparer.CurrentCultureIgnoreCase))
            model.AvailableBranches.Add(item);

        if (options.Department != RegistrationFieldMode.Hidden)
        {
            model.AvailableDepartments.Add(new SelectListItem
            {
                Value = "0",
                Text = await _localizationService.GetResourceAsync(options.Department == RegistrationFieldMode.Required
                    ? "Plugins.CW.Core.Registration.Department.Select"
                    : "Plugins.CW.Core.Registration.Department.None")
            });

            foreach (var department in options.Departments.OrderBy(department => department.Name, StringComparer.CurrentCultureIgnoreCase))
                model.AvailableDepartments.Add(new SelectListItem { Value = department.Id.ToString(), Text = department.Name });
        }

        foreach (var subsidy in options.Subsidies)
            model.AvailableSubsidies.Add(new SelfRegistrationSubsidyModel { Id = subsidy.Id, Name = subsidy.Name, Description = subsidy.Description });

        return new SelfRegistrationFormModel { CWRegistration = model };
    }

    #endregion
}
```

### Change 12 — the view component

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Components/SelfRegistrationViewComponent.cs` — depends on: 6, 11.

```csharp
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.CW.Core.Components;

/// <summary>
/// The branch, department and subsidy fields of the storefront registration form, called by CW.Core's copy of nop's
/// Customer/Register view inside nop's form. Nothing on a store without an active branch.
/// </summary>
[ViewComponent(Name = "SelfRegistration")]
public class SelfRegistrationViewComponent : NopViewComponent
{
    #region Fields

    protected readonly ISelfRegistrationModelFactory _selfRegistrationModelFactory;
    protected readonly IStoreContext _storeContext;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationViewComponent(ISelfRegistrationModelFactory selfRegistrationModelFactory,
        IStoreContext storeContext,
        SelfRegistrationContext selfRegistrationContext)
    {
        _selfRegistrationModelFactory = selfRegistrationModelFactory;
        _storeContext = storeContext;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Methods

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var store = await _storeContext.GetCurrentStoreAsync();

        var model = await _selfRegistrationModelFactory.PrepareSelfRegistrationFormModelAsync(store.Id, _selfRegistrationContext.Posted);

        return model == null ? Content(string.Empty) : await ViewAsync(model);
    }

    #endregion
}
```

### Change 13 — the component's view

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Views/Shared/Components/SelfRegistration/Default.cshtml` — depends on: 10.

```cshtml
@model Nop.Plugin.CW.Core.Models.Registration.SelfRegistrationFormModel

@{
    var registration = Model.CWRegistration;
}

<section class="fieldset">
    <h2 class="title">
        @T("Plugins.CW.Core.Registration.Title")
    </h2>
    <div class="form-fields">
        <div class="inputs">
            <label asp-for="CWRegistration.BranchId" asp-postfix=":"></label>
            <select asp-for="CWRegistration.BranchId" asp-items="registration.AvailableBranches"></select>
            <nop-required />
            <span asp-validation-for="CWRegistration.BranchId"></span>
        </div>
        @if (registration.DepartmentMode != RegistrationFieldMode.Hidden)
        {
            <div class="inputs">
                <label asp-for="CWRegistration.DepartmentId" asp-postfix=":"></label>
                <select asp-for="CWRegistration.DepartmentId" asp-items="registration.AvailableDepartments"></select>
                @if (registration.DepartmentMode == RegistrationFieldMode.Required)
                {
                    <nop-required />
                }
                <span asp-validation-for="CWRegistration.DepartmentId"></span>
            </div>
        }
        @if (registration.SubsidyMode != RegistrationFieldMode.Hidden)
        {
            <div class="inputs">
                <label for="cw-registration-subsidies">@T("Plugins.CW.Core.Registration.Subsidy"):</label>
                @if (registration.SubsidyMode == RegistrationFieldMode.Required)
                {
                    <nop-required />
                }
                <ul id="cw-registration-subsidies" class="option-list">
                    @if (registration.SubsidyMode == RegistrationFieldMode.Optional)
                    {
                        <li>
                            <input type="radio" asp-for="CWRegistration.SubsidyId" value="0" checked="@(registration.SubsidyId == 0)" id="cw-registration-subsidy-0" />
                            <label for="cw-registration-subsidy-0">@T("Plugins.CW.Core.Registration.Subsidy.None")</label>
                        </li>
                    }
                    @foreach (var subsidy in registration.AvailableSubsidies)
                    {
                        <li>
                            <input type="radio" asp-for="CWRegistration.SubsidyId" value="@subsidy.Id" checked="@(registration.SubsidyId == subsidy.Id)" id="cw-registration-subsidy-@subsidy.Id" data-val-required="@T("Plugins.CW.Core.Registration.Subsidy.Required")" />
                            <label for="cw-registration-subsidy-@subsidy.Id">@subsidy.Name</label>
                            @if (!string.IsNullOrEmpty(subsidy.Description))
                            {
                                <div>@subsidy.Description</div>
                            }
                        </li>
                    }
                </ul>
                <span asp-validation-for="CWRegistration.SubsidyId"></span>
            </div>
        }
    </div>
</section>
```

> `RegistrationFieldMode` resolves through `@using Nop.Plugin.CW.Core.Domain.Settings` in CW.Core's `Views/_ViewImports.cshtml`.
> The radios follow nop's gender radios on the same page (explicit `checked`). `data-val-required` on the subsidy radios
> replaces the browser check's default text ("The Subsidy field is required.", which the tag helper emits for an `int`)
> with the form's own; the server check is the same. No stylesheet: the section uses nop's
> classes (`fieldset`, `form-fields`, `inputs`, `option-list`), so the theme styles it like the rest of the form. No script.

### Change 14 — the filter

**ADD FILE** `Plugins/Nop.Plugin.CW.Core/Filters/SelfRegistrationFilter.cs` — depends on: 3, 6, 7, 10.

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Web.Controllers;
using Nop.Web.Models.Customer;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Checks the branch, department and subsidy of nop's storefront registration form before nop's Register action runs.
/// </summary>
/// <remarks>
/// <para>
/// The fields are drawn inside nop's form by CW.Core's copy of the view (SelfRegistrationViewComponent) and posted as
/// <c>CWRegistration.*</c> to nop's <c>CustomerController.Register</c>, whose model knows nothing of them. They are read
/// from the form and checked here; an error goes into ModelState, so nop registers nobody and draws the form again with the error under
/// the field. A valid choice is left in <see cref="SelfRegistrationContext"/> for SelfRegistrationEventConsumer, which
/// applies it once nop has registered the customer.
/// </para>
/// <para>
/// What is required comes from the store, never from what was posted: a post without the fields is refused like a form
/// left empty.
/// </para>
/// <para>
/// <b>Matched on nop's controller type and method name.</b> Both are pinned to nop by <c>SelfRegistrationFilterTests</c>.
/// </para>
/// </remarks>
public class SelfRegistrationFilter : IAsyncActionFilter
{
    #region Fields

    /// <summary>
    /// The prefix of the fields
    /// </summary>
    public const string FormPrefix = nameof(SelfRegistrationFormModel.CWRegistration);

    /// <summary>
    /// The name of nop's action argument that holds the posted form
    /// </summary>
    public const string ModelArgument = "model";

    private const string RegisterMethod = nameof(CustomerController.Register);

    protected readonly CustomerSettings _customerSettings;
    protected readonly ISelfRegistrationService _selfRegistrationService;
    protected readonly IStoreContext _storeContext;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationFilter(CustomerSettings customerSettings,
        ISelfRegistrationService selfRegistrationService,
        IStoreContext storeContext,
        SelfRegistrationContext selfRegistrationContext)
    {
        _customerSettings = customerSettings;
        _selfRegistrationService = selfRegistrationService;
        _storeContext = storeContext;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Whether the request is a post of nop's storefront registration form
    /// </summary>
    /// <param name="context">The action context</param>
    protected virtual bool IsRegistrationPost(ActionExecutingContext context)
    {
        return context.Controller is CustomerController
            && context.ActionDescriptor is ControllerActionDescriptor actionDescriptor
            && actionDescriptor.MethodInfo.Name == RegisterMethod
            && HttpMethods.IsPost(context.HttpContext.Request.Method);
    }

    /// <summary>
    /// The CW fields as posted; a field left out, or not a number, is 0
    /// </summary>
    /// <param name="request">The request</param>
    protected virtual SelfRegistrationChoice ReadPostedChoice(HttpRequest request)
    {
        int Read(string field) => request.HasFormContentType && int.TryParse(request.Form[$"{FormPrefix}.{field}"], out var id) ? id : 0;

        return new SelfRegistrationChoice(Read(nameof(SelfRegistrationChoice.BranchId)),
            Read(nameof(SelfRegistrationChoice.DepartmentId)),
            Read(nameof(SelfRegistrationChoice.SubsidyId)));
    }

    /// <summary>
    /// The name nop's registration will give the customer, read the way nop saves it, so the packname name checked here
    /// is the one provisioning gives
    /// </summary>
    /// <param name="model">The posted form</param>
    protected virtual string GetPackNameName(RegisterModel model)
    {
        return PackNameCustomerNameHelper.GetName(
            _customerSettings.FirstNameEnabled ? model.FirstName : null,
            _customerSettings.LastNameEnabled ? model.LastName : null,
            model.Email,
            _customerSettings.UsernamesEnabled ? model.Username : model.Email);
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!IsRegistrationPost(context)
            || _customerSettings.UserRegistrationType == UserRegistrationType.Disabled
            || !context.ActionArguments.TryGetValue(ModelArgument, out var argument)
            || argument is not RegisterModel registerModel)
        {
            await next();
            return;
        }

        var choice = ReadPostedChoice(context.HttpContext.Request);
        _selfRegistrationContext.Posted = choice;

        var store = await _storeContext.GetCurrentStoreAsync();
        var validation = await _selfRegistrationService.ValidateAsync(store.Id, choice, GetPackNameName(registerModel));

        foreach (var (field, message) in validation.Errors)
            context.ModelState.AddModelError(string.IsNullOrEmpty(field) ? string.Empty : $"{FormPrefix}.{field}", message);

        //null when the store offers no field; a form nop refuses for its own reasons registers nobody, so it is never applied
        if (validation.Errors.Count == 0)
            _selfRegistrationContext.Choice = validation.Choice;

        await next();
    }

    #endregion
}
```

> `CustomerSettings` is injectable like every nop `ISettings` (loaded for the current store). `CustomerController` here is
> the storefront one (`Nop.Web.Controllers`); the admin one is `Nop.Web.Areas.Admin.Controllers`.

### Change 15 — CW.Core's copy of nop's registration view

`Plugins/Nop.Plugin.CW.Core/Views/Customer/Register.cshtml` — depends on: 12, 13.

**15a. COMMAND** (creates the folder and copies nop's view unchanged):

```powershell
New-Item -ItemType Directory -Force "Plugins\Nop.Plugin.CW.Core\Views\Customer"
```

```powershell
Copy-Item "Presentation\Nop.Web\Views\Customer\Register.cshtml" "Plugins\Nop.Plugin.CW.Core\Views\Customer\Register.cshtml"
```

Then two blocks in the copy, bottom to top.

**15b. FIND** (lines 120–123 of the copy):

```cshtml
                    }
                </div>
            </section>
            @if (Model.CompanyEnabled || Model.DisplayVatNumber)
```

**REPLACE WITH** (6 lines):

```cshtml
                    }
                </div>
            </section>
            @* CW.Core: the branch, department and subsidy fields (SelfRegistrationViewComponent), inside nop's form so they are posted *@
            @await Component.InvokeAsync(typeof(SelfRegistrationViewComponent))
            @if (Model.CompanyEnabled || Model.DisplayVatNumber)
```

**15c. FIND** (line 1; the file starts with a byte-order mark before `@`, which stays):

```cshtml
@model RegisterModel
```

**REPLACE WITH** (2 lines):

```cshtml
@* nop's Views/Customer/Register.cshtml (5.00.2) with the CW fields added after "Your Personal Details". Re-diff on every nopCommerce upgrade. *@
@model RegisterModel
```

After applying, the copy is three lines longer than nop's and begins with exactly one byte-order mark:
`head -c 6 file | od -An -tx1` shows `ef bb bf 40 2a 20`. Keep the line endings the copy came with.

### Change 16 — the two views in the project file

`Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj` — depends on: 13, 15. Two blocks, bottom to top.

**16a. FIND** (lines 724–726):

```xml
    <None Update="Views\Shared\Components\ReturnRequestsConfirmations\Default.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

**REPLACE WITH:**

```xml
    <None Update="Views\Shared\Components\ReturnRequestsConfirmations\Default.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Views\Shared\Components\SelfRegistration\Default.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

**16b. FIND** (lines 571–573):

```xml
    <None Update="Views\CustomerSubsidies\Index.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

**REPLACE WITH:**

```xml
    <None Update="Views\CustomerSubsidies\Index.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Views\Customer\Register.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

### Change 17 — registrations

`Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs` — depends on: 7, 6d, 11, 14. Four blocks, bottom to top.

**17a. FIND** (line 235):

```csharp
            options.Filters.Add<OrderApprovalAdminGuardFilter>(1);
```

**REPLACE WITH:**

```csharp
            options.Filters.Add<OrderApprovalAdminGuardFilter>(1);
            options.Filters.Add<SelfRegistrationFilter>(1);
```

**17b. FIND** (line 206):

```csharp
        services.AddScoped<Factories.IOrderApprovalModelFactory, Factories.OrderApprovalModelFactory>();
```

**REPLACE WITH:**

```csharp
        services.AddScoped<Factories.IOrderApprovalModelFactory, Factories.OrderApprovalModelFactory>();
        services.AddScoped<Factories.ISelfRegistrationModelFactory, Factories.SelfRegistrationModelFactory>();
```

**17c. FIND** (line 153):

```csharp
        services.AddScoped<ICustomerRegistrationService, CustomerRegistrationOverrideService>();
```

**REPLACE WITH** (5 lines):

```csharp
        services.AddScoped<ICustomerRegistrationService, CustomerRegistrationOverrideService>();

        //storefront self-registration; the context carries the form's fields from the filter to the event consumer
        services.AddScoped<ISelfRegistrationService, SelfRegistrationService>();
        services.AddScoped<SelfRegistrationContext>();
```

**17d. FIND** (line 26):

```csharp
using Nop.Plugin.CW.Core.Services.Plugins;
```

**REPLACE WITH:**

```csharp
using Nop.Plugin.CW.Core.Services.Plugins;
using Nop.Plugin.CW.Core.Services.Registration;
```

> The event consumer needs no registration: nop finds every `IConsumer<>`.

### Change 18 — install the text

`Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs` — depends on: 9. Two blocks, bottom to top.

**18a. FIND** (line 2330):

```csharp
        await _localizationService.AddOrUpdateLocaleResourceAsync(OrderApprovalLocaleResources.Resources);
```

**REPLACE WITH:**

```csharp
        await _localizationService.AddOrUpdateLocaleResourceAsync(OrderApprovalLocaleResources.Resources);
        await _localizationService.AddOrUpdateLocaleResourceAsync(SelfRegistrationLocaleResources.Resources);
```

**18b. FIND** (line 12):

```csharp
using Nop.Plugin.CW.Core.Services.DataBase;
```

**REPLACE WITH:**

```csharp
using Nop.Plugin.CW.Core.Services.DataBase;
using Nop.Plugin.CW.Core.Services.Registration;
```

### Change 19 — the settings model

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Settings/MultiStoreSettingsModel.cs` — depends on: nothing. Two blocks,
bottom to top.

**19a. FIND** (lines 275–277):

```csharp
    #endregion

    #region Store
```

**REPLACE WITH:**

```csharp
    #endregion

    #region Self-registration

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode")]
    public int RegistrationDepartmentMode { get; set; }
    public bool RegistrationDepartmentMode_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode")]
    public int RegistrationSubsidyMode { get; set; }
    public bool RegistrationSubsidyMode_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyIds")]
    public IList<int> RegistrationSubsidyIds { get; set; }
    public bool RegistrationSubsidyIds_OverrideForStore { get; set; }

    public IList<SelectListItem> AvailableRegistrationFieldModes { get; set; }
    public IList<SelectListItem> AvailableRegistrationSubsidies { get; set; }

    #endregion

    #region Store
```

**19b. FIND** (lines 18–19, in the constructor):

```csharp
        ApprovalPaymentMethods = new List<string>();
        AvailableApprovalPaymentMethods = new List<SelectListItem>();
```

**REPLACE WITH:**

```csharp
        ApprovalPaymentMethods = new List<string>();
        AvailableApprovalPaymentMethods = new List<SelectListItem>();
        RegistrationSubsidyIds = new List<int>();
        AvailableRegistrationFieldModes = new List<SelectListItem>();
        AvailableRegistrationSubsidies = new List<SelectListItem>();
```

### Change 20 — the settings model factory

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CWSettingModelFactory.cs` — depends on: 1, 2, 19. Four blocks, bottom
to top.

**20a. FIND** (lines 211–218):

```csharp
        foreach (var paymentMethod in await _paymentPluginManager.LoadAllPluginsAsync(storeId: storeId))
            model.AvailableApprovalPaymentMethods.Add(new SelectListItem
            {
                Value = paymentMethod.PluginDescriptor.SystemName,
                Text = paymentMethod.PluginDescriptor.FriendlyName
            });

        return model;
```

**REPLACE WITH:**

```csharp
        foreach (var paymentMethod in await _paymentPluginManager.LoadAllPluginsAsync(storeId: storeId))
            model.AvailableApprovalPaymentMethods.Add(new SelectListItem
            {
                Value = paymentMethod.PluginDescriptor.SystemName,
                Text = paymentMethod.PluginDescriptor.FriendlyName
            });

        //how the registration form shows the department and the subsidy
        foreach (var mode in Enum.GetValues<RegistrationFieldMode>())
            model.AvailableRegistrationFieldModes.Add(new SelectListItem
            {
                Value = ((int)mode).ToString(),
                Text = await _localizationService.GetResourceAsync($"Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.{mode}")
            });

        //the store's active subsidies; one switched off drops off the picker, so the next save forgets it
        foreach (var subsidy in await _subsidyService.GetActiveSubsidiesByStoreIdAsync(storeId))
            model.AvailableRegistrationSubsidies.Add(new SelectListItem { Value = subsidy.Id.ToString(), Text = subsidy.Name });

        return model;
```

**20b. FIND** (lines 199–200):

```csharp
            model.ApprovalExpiryDays_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.ApprovalExpiryDays, storeId);
        }
```

**REPLACE WITH:**

```csharp
            model.ApprovalExpiryDays_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.ApprovalExpiryDays, storeId);

            model.RegistrationSubsidyIds = storeSettings.RegistrationSubsidyIds;
            model.RegistrationDepartmentMode_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.RegistrationDepartmentMode, storeId);
            model.RegistrationSubsidyMode_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.RegistrationSubsidyMode, storeId);
            model.RegistrationSubsidyIds_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.RegistrationSubsidyIds, storeId);
        }
```

**20c. FIND** (lines 17–45, the Fields and Ctor regions):

```csharp
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly IProductAttributeService _productAttributeService;
    protected readonly ICustomerService _customerService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPackNameShippingMethodService _packNameShippingMethodService;
    protected readonly IPaymentPluginManager _paymentPluginManager;

    #endregion

    #region Ctor

    public CWSettingModelFactory(ISettingService settingService,
        IProductAttributeService productAttributeService,
        ICustomerService customerService,
        ILocalizationService localizationService,
        IPackNameShippingMethodService packNameShippingMethodService,
        IPaymentPluginManager paymentPluginManager)
    {
        _settingService = settingService;
        _productAttributeService = productAttributeService;
        _customerService = customerService;
        _localizationService = localizationService;
        _packNameShippingMethodService = packNameShippingMethodService;
        _paymentPluginManager = paymentPluginManager;
    }

    #endregion
```

**REPLACE WITH:**

```csharp
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly IProductAttributeService _productAttributeService;
    protected readonly ICustomerService _customerService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPackNameShippingMethodService _packNameShippingMethodService;
    protected readonly IPaymentPluginManager _paymentPluginManager;
    protected readonly ISubsidyService _subsidyService;

    #endregion

    #region Ctor

    public CWSettingModelFactory(ISettingService settingService,
        IProductAttributeService productAttributeService,
        ICustomerService customerService,
        ILocalizationService localizationService,
        IPackNameShippingMethodService packNameShippingMethodService,
        IPaymentPluginManager paymentPluginManager,
        ISubsidyService subsidyService)
    {
        _settingService = settingService;
        _productAttributeService = productAttributeService;
        _customerService = customerService;
        _localizationService = localizationService;
        _packNameShippingMethodService = packNameShippingMethodService;
        _paymentPluginManager = paymentPluginManager;
        _subsidyService = subsidyService;
    }

    #endregion
```

**20d. FIND** (line 5):

```csharp
using Nop.Plugin.CW.Core.Services.Shipping;
```

**REPLACE WITH:**

```csharp
using Nop.Plugin.CW.Core.Services.Shipping;
using Nop.Plugin.CW.Core.Services.Subsidies;
```

> `RegistrationFieldMode` comes through the existing `using Nop.Plugin.CW.Core.Domain.Settings;` (line 4).

### Change 21 — the store-settings save

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — depends on: 2, 19.

**FIND** (lines 2992–2995, in `StoreSettings(MultiStoreSettingsModel model, IFormCollection form)`):

```csharp
            model.DefaultPackNameCustomerRoleIds ??= [];

            storeSettings.DefaultPackNameCustomerRoleIds = model.DefaultPackNameCustomerRoleIds.ToList();
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.DefaultPackNameCustomerRoleIds, model.DefaultPackNameCustomerRoleIds_OverrideForStore, storeId, false);
```

**REPLACE WITH:**

```csharp
            model.DefaultPackNameCustomerRoleIds ??= [];

            storeSettings.DefaultPackNameCustomerRoleIds = model.DefaultPackNameCustomerRoleIds.ToList();
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.DefaultPackNameCustomerRoleIds, model.DefaultPackNameCustomerRoleIds_OverrideForStore, storeId, false);

            //only the store's active subsidies, as the picker offers them; a crafted id of another store is dropped
            var activeSubsidyIds = (await _subsidyService.GetActiveSubsidiesByStoreIdAsync(storeId)).Select(subsidy => subsidy.Id).ToHashSet();
            storeSettings.RegistrationSubsidyIds = (model.RegistrationSubsidyIds ?? []).Where(activeSubsidyIds.Contains).Distinct().ToList();
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.RegistrationDepartmentMode, model.RegistrationDepartmentMode_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.RegistrationSubsidyMode, model.RegistrationSubsidyMode_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.RegistrationSubsidyIds, model.RegistrationSubsidyIds_OverrideForStore, storeId, false);
```

> `_subsidyService` is already a field of the controller (line 79). The default-settings save (`Settings`, store 0) is not changed: these settings are per store, like
> `DefaultPackNameCustomerRoleIds`.

### Change 22 — the Registration card

`Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/_StoreSettings.cshtml` — depends on: 19, 20. Two blocks, bottom
to top.

**22a. FIND** (lines 727–728, in `applySettingVisibility`):

```javascript
        //Registration card
        toggleRow('.pnlPackNameOnly', packName);
```

**REPLACE WITH:**

```javascript
        //Registration card; a department and a subsidy are the packname registration creates, so they need staff as packnames
        toggleRow('.pnlPackNameOnly', packName);
        toggleRow('.pnlRegistrationDepartment', packName && isChecked('useStaffAsPackName'));
        toggleRow('.pnlRegistrationSubsidy', subsidy && isChecked('useStaffAsPackName'));
```

**22b. FIND** (lines 631–636):

```cshtml
                        <nop-select asp-for="DefaultPackNameCustomerRoleIds" asp-items="Model.AvailableDefaultCustomerRoles" asp-multiple="true" />
                        <span asp-validation-for="DefaultPackNameCustomerRoleIds"></span>
                    </div>
                </div>
            </div>
        </nop-card>
```

**REPLACE WITH:**

```cshtml
                        <nop-select asp-for="DefaultPackNameCustomerRoleIds" asp-items="Model.AvailableDefaultCustomerRoles" asp-multiple="true" />
                        <span asp-validation-for="DefaultPackNameCustomerRoleIds"></span>
                    </div>
                </div>
                <div class="form-group row pnlRegistrationDepartment">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="RegistrationDepartmentMode_OverrideForStore" asp-input="RegistrationDepartmentMode" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="RegistrationDepartmentMode" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="RegistrationDepartmentMode" asp-items="Model.AvailableRegistrationFieldModes" />
                        <span asp-validation-for="RegistrationDepartmentMode"></span>
                    </div>
                </div>
                <div class="form-group row pnlRegistrationSubsidy">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="RegistrationSubsidyMode_OverrideForStore" asp-input="RegistrationSubsidyMode" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="RegistrationSubsidyMode" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="RegistrationSubsidyMode" asp-items="Model.AvailableRegistrationFieldModes" />
                        <span asp-validation-for="RegistrationSubsidyMode"></span>
                    </div>
                </div>
                <div class="form-group row pnlRegistrationSubsidy">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="RegistrationSubsidyIds_OverrideForStore" asp-input="RegistrationSubsidyIds" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="RegistrationSubsidyIds" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="RegistrationSubsidyIds" asp-items="Model.AvailableRegistrationSubsidies" asp-multiple="true" />
                        <span asp-validation-for="RegistrationSubsidyIds"></span>
                    </div>
                </div>
            </div>
        </nop-card>
```

> `settingIds` (lines 644–659) already holds `packNameEnable`, `subsidyEnable` and `useStaffAsPackName`; no change there.
> The script stays in this view's one IIFE (§9.15), and nothing new is interpolated into it (§9.14).

### Change 23 — plugin version (installs the new text)

`Plugins/Nop.Plugin.CW.Core/plugin.json` — depends on: 9, 18.

**FIND** (line 5):

```json
  "Version": "2026_12_01_DATA_0.7",
```

**REPLACE WITH:**

```json
  "Version": "2026_12_14_DATA_0.8",
```

No migration: the three settings are rows of nop's `Setting` table, written on the first save.

---

## 6. Unit tests (Claude writes them once the changes are applied)

In `Tests/CW.Tests/Core/`, with the CW.Core suite's stack. Written after the code, because they compile against it.

| File | Cases |
|---|---|
| `Helpers/PackNameCustomerNameHelperTests.cs` | first + last; first only; last only (trimmed); no name → e-mail; no name, no e-mail → username; nothing → empty |
| `Services/PackNames/PackNameProvisioningServiceTests.cs` (added cases) | `CreatesPackNameForBranchCustomersAsync`: PackName off → false (settings not read); `UseStaffAsPackName` off → false; both → true. `NewCustomerPackNameNameExistsAsync`: unknown / deleted branch → false; store creates none → false; branch with no active list → false; name in the default active list → true; name only in an inactive list → false. `ProvisionCustomerBranchAsync` existing cases still pass |
| `Services/Registration/SelfRegistrationServiceTests.cs` | **Options:** no active branch → not offered; inactive branches left out; store creates no packname → branch only, department and subsidy Hidden; registration method Standard or EmailValidation → branch only (customer settings read for the store); AdminApproval → department and subsidy by their modes; department mode Required with no active department → Hidden; unknown mode (7) → Hidden; Subsidy feature off → subsidy Hidden; subsidies = listed ∩ active; listed none active → Hidden. **Validate:** not offered → no error, null choice; branch 0 / of another store / inactive → BranchId error; department Required and 0 → error; Optional and 0 → no error; department not offered (inactive, other store, negative) → error; Hidden department posted → cleared, no error; the same four for the subsidy; name taken → model-level error that does not contain the name, and not checked while a field error stands. **Apply:** inserts `CustomerBranch` when none, keeps an existing one; calls provisioning with the branch; sets the department and updates the packname; inserts `SubsidyPackName` (packname, subsidy, `CreatorId` = customer, Active) and the activity; provisioning reason → warning logged, no department, no subsidy; no packname (store creates none) → branch only |
| `Services/Registration/SelfRegistrationEventConsumerTests.cs` | no choice in the context → nothing; a choice → `ApplyAsync` once with the event's customer, and the context's choice cleared |
| `Filters/SelfRegistrationFilterTests.cs` | **pinned to nop:** `CustomerController` (storefront) has a public `Register` POST overload whose parameter `model` is a `RegisterModel`; a GET of `Register`, another action of `CustomerController`, and the admin `CustomerController` go through untouched; registration Disabled → untouched; the fields are read from the form (missing, empty or not a number → 0; a request without form content → all 0); errors land under `CWRegistration.<field>` and the model-level key; a valid choice is put in the context and the action runs; a refused one is not; `Posted` is set on every registration post |
| `Factories/SelfRegistrationModelFactoryTests.cs` | not offered → null; branches sorted by breadcrumb with the "Select" item first; department item 0 reads Select (Required) or None (Optional); posted values carried into the model |
| `Views/RegisterViewCopyTests.cs` | CW.Core's `Views/Customer/Register.cshtml` equals nop's `Views/Customer/Register.cshtml` line for line (line endings ignored) except its first line (the header comment) and the two CW lines; fails when nop's view changes, which is the re-diff signal of `CLAUDE.md` §10.3 |
| `Infrastructure/NopStartupTests.cs` (added) | `SelfRegistrationFilter` among the global filters; `ISelfRegistrationService`, `SelfRegistrationContext` and `ISelfRegistrationModelFactory` registered; no missing dependency |
| `Infrastructure/CWMapperGlobalRulesTests.cs` | unchanged; must still pass (the three new settings are copied both ways by the existing `MultiStoreSettings` maps) |
| `Views/PopupRefreshViewsTests.cs` | unchanged; its project-file check covers the two new views |

---

## 7. Checks before the dev-site run

1. **Build with the Razor views**: `dotnet build NopCommerce.sln` — CW.Core views compile at runtime, so also open
   `/register` and Manage Store › Store Settings once (T1, T2) before the rest.
2. **Registration and cycle checks**: `NopStartupTests` (filters, services, missing dependencies). No new cycle:
   `SelfRegistrationService` → `IPackNameProvisioningService`, and nothing depends back on it.
3. **Unit tests**: `dotnet test Tests/CW.Tests -p:SolutionDir=<repo root> --filter "FullyQualifiedName~CW.Tests.Core"`,
   then the whole suite.
4. **BOM check** of the copy (change 15): one `ef bb bf` at the start.
5. **Plugin update**: restart, and confirm the plugin updated to `2026_12_14_DATA_0.8` (the new resources render as text,
   not as keys).

---

## 8. Test plan (dev site)

**Side effects.** Settings of one test store are changed (restored at the end); four to seven test customers are
registered, with their packnames, branch links and subsidy assignments. Nothing is deleted except one registrant in T17, the way an admin refuses a
registration (nop's customer delete, which only marks the customer deleted); test customers are
deactivated at the end. Every registration form is **Eduardo's** step (`CLAUDE.local.md`: sign-up forms are handed over),
in a private window, so the admin session in the built-in browser is never touched. Claude prepares the settings and
checks the results in the admin area and by SQL.

**Set-up (Claude).** A store with PackName and Subsidy on, two active branches under one head office and one inactive
branch, two active departments and one inactive, two active subsidies (A, B) and one inactive (C). nop's *Registration
method* for the store: **AdminApproval** (where the department and the subsidy are offered, §4 Q12).

| # | Case | Steps | Expected |
|---|---|---|---|
| T1 | Admin card | Manage Store › Store Settings › Registration, with *Use staff as packnames* on, then off; Subsidy off | Department rows shown only with staff as packnames; subsidy rows only with Subsidy on as well; the subsidy picker lists A and B, not C. Save with Department Required, Subsidy Optional, subsidies A and B → both saved; a post with C added by hand (dev tools) → C not saved |
| T2 | Form on GET | `/register` (signed out); then the store's method set to Standard and the page reloaded | "Your organisation" section after the personal details; branch list = the two active branches as `Head Office > …`, sorted, "Select your branch" first; department with "Select your department"; subsidy radios: No subsidy (checked), A, B. With Standard: the branch only |
| T3 | Required branch | Eduardo submits with no branch | Form drawn again, "Select your branch." under the branch, the other values kept; no customer created |
| T4 | Required department | Branch chosen, no department | "Select your department." |
| T5 | Field missing from the post | Eduardo removes the branch select in the browser's dev tools, then submits | Refused like T3 (also covered by the filter's unit tests; optional here) |
| T6 | Happy path, AdminApproval | Branch, department, subsidy A; then Claude activates the account in admin | Registered, told it awaits approval; cannot sign in until activated, then can sign in and order with the packname. Admin customer page: branch set; packname in the branch's default list, named after the customer, department set; the packname **switched off** until the account is activated, then on (`CW_PackNameAwaitsAccount` gone from `GenericAttribute`); subsidy A assigned (customer page, Subsidies card); activity "AddSubsidyPackName" |
| T7 | Name already in the branch | Register again with the same first and last name in the same branch (another e-mail) | Refused with "This branch already has someone set up under your name…" at the top (the name not repeated); no account created. Same name in the other branch → registered |
| T8 | EmailValidation | Store's method EmailValidation; register | Branch only on the form; branch and packname written at registration, the packname switched off until the e-mail link, then on; no department, no subsidy; account inactive until the e-mail link |
| T9 | Standard | Store's method Standard; register | Branch only on the form; registered and signed in at once; branch and packname written, no department, no subsidy |
| T10 | Feature switches off | (a) *Use staff as packnames* off; (b) PackName off; (c) Subsidy off | (a) and (b): branch only; registrant gets `CustomerBranch`, no packname. (c): branch and department, no subsidy field; a subsidy id posted by hand is ignored |
| T11 | Store without active branches | Deactivate both branches (restore after) | No CW section; registration works as nop's; no `CustomerBranch` |
| T12 | Odoo send | Place an order as the T6 customer (Check/Money order), then *Send to Odoo* on the admin order | The order is not held for a missing branch. Repeat with a customer of a delivery-address (child) branch to answer Q8 |
| T13 | Manager and admin paths unchanged | A manager adds a packname with an account on the storefront; an admin creates a customer with a branch | Both behave as before; no CW registration record is written twice (one `CustomerBranch` each) |
| T14 | A guest with a cart registers | Store's method Standard; Eduardo, signed out, adds two products and registers | Signed in; the header count and the packname checkout both show the two lines, under the new packname, and they can be ordered |
| T15 | A customer with a cart is linked by an admin | A test customer with a line in the cart, no branch and no packname; Claude links them to a branch on the customer page | The packname is created and the line is in its cart (`CORE_PN_PackNameCartItem`) |
| T16 | A very long name | Eduardo registers with a 300-character first name | Registered with the branch and a packname whose name is cut to 255 characters |
| T17 | A waiting packname cannot be ordered for | Before T6's activation: a manager of the branch's list (impersonated) opens the packname selector; then Claude deletes a second AdminApproval registrant instead of activating them | The waiting packname is not offered and cannot be selected; the deleted registrant's packname has no customer and stays switched off |
| T18 | Switched off later stays off | After T6, Claude switches the packname off on Manage Store, then Eduardo signs in as the T6 customer | The packname stays off (nothing switches it on again) |
| T19 | Settings restored, test customers deactivated | — | Store settings as before the run |

---

## 9. At closure (documents, after Eduardo approves)

- `CLAUDE.md` §10.3: a row for `Views/Customer/Register.cshtml` (a view copied whole; one component call added); §10.4:
  the view joins the collision set (`CW.Standard` ships none); §13.3/§13.4: the registration services, context, factory,
  filter and consumer, and among the event consumers `PackNameAccountActivationEventConsumer`; §13.4's
  `IPackNameProvisioningService` row: a packname switched off while the account is not active, and the cart lines it
  takes; §14.2 `PackName`: a provisioned packname waits for its account; §15.1: `CW_PackNameAwaitsAccount`; §15.3: the
  three settings; §3.2 CW.Core row: the feature and version.
- `CWPlans/Feature_Toggles_Reference.md` §1: the department and subsidy fields close with PackName / Subsidy, the
  branch field with neither.
- `CWPlans/MultiStore_Management_Reference.md`: the Registration card.
- `CWPlans/subsidy-system.md`: a subsidy can be assigned at registration.
- `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §7 P32 and
  `CWPlans/Odoo_Open_Questions_For_Manager.md` Q13: answered by this feature.
- `CWPlans/LegacyVersions/Subsidy_PackName_Gap_Analysis_And_Known_Issues.md` X-02: decision 13 reversed by the
  manager's answer of 2026-12-14 for the branch/department/subsidy form.
- This spec moves to `CWPlans/Deprecated/` once what survives is folded into those documents.

---

## 10. Independent review

A sub-agent that had not seen the spec being written reviewed it against the files on disk (2026-12-14). It found
**no blocker**: every FIND matched at its lines and was unique; every call matched its signature; the copy of nop's view
is found ahead of nop's and the theme's; ModelState errors keyed `CWRegistration.X` show under the component's fields;
nop's `InputTagHelper` replaces the default one CW's `_ViewImports` removes, so the radios render as nop's gender radios;
the consumer sees the same scoped context (nop resolves consumers from the request's services) and its exception is
logged, not thrown; `CustomerSettings` is injectable into the filter; no test constructs `CWSettingModelFactory` or
fakes `IPackNameProvisioningService`; `CWMapperGlobalRulesTests` needs no change.

| # | Finding | Done |
|---|---|---|
| 1 | Should-fix. Anyone can register; on a Standard store they are signed in at once with a self-chosen department (catalogue, approval rule) and subsidy (credit) | Q12 added; the recommendation is in change 7b (`GetOptionsAsync` offers the department and the subsidy only when the store's registration method is AdminApproval); §3.3, §3.5, the hints of change 9, the unit tests and T2, T6, T8, T9 follow |
| 2 | Should-fix. The store-settings save kept any posted subsidy id, so T1's "C not saved" would fail | Change 21 keeps only the store's active subsidies |
| 3 | Should-fix. The refusal echoed the clashing name (a way to read a branch's names), and a never-activated registration holds a name | The message no longer repeats the name (changes 7b, 9; Q6, T7); Q6 names the never-activated case and the admin's way out |
| 4 | Should-fix. `TryUpdateModelAsync` on nop's controller makes the filter hard to unit test and adds nothing | Change 14 reads the three fields from the form (`ReadPostedChoice`, `int.TryParse` as `ReturnRequestSubmitFilter` does); the unused `using Microsoft.AspNetCore.Mvc;` is gone |
| 5 | Nit. Change 17c said 4 lines; it is 5 | Corrected |
| 6 | Nit. A required subsidy left empty showed ASP.NET's default browser message | `data-val-required` with the form's text on the subsidy radios (change 13) |
| 7 | Nit. A global filter builds its dependencies on every action | Kept: every CW global filter does the same, and the filter returns at once on any other action. Noted for the performance pass |
| 8 | Nit. `ApplyAsync` coordinates four services (§6.13 business logic) | Kept in the service: it is one write path behind one transaction and has one caller; moving it to `BusinessLogic/` is Eduardo's call if preferred |
| 9 | Nit. ADD FILE headings gave paths relative to the plugin | Every heading now names the full path |

---

## 11. Code review after the changes were applied (2026-12-21)

A second sub-agent reviewed the applied code. The fixes below are in the code and go beyond changes 1–23; where they
differ from §5, the code is right.

| # | Finding | Done |
|---|---|---|
| 1 | Must-fix. nop registers the current guest in place, so the lines already in their cart belong to no packname, while the packname checkout replaces nop's cart and shows only packname lines: counted in the header, on no page. The admin customer page had the same defect | `IShoppingCartOverrideService.AssignUnmappedCartItemsAsync`, called by `PackNameProvisioningService` after each packname it creates (registration, the admin branch link, *Generate packnames*). Exchange replacement lines are left alone. T14, T15 |
| 2 | Should-fix. nop accepts names of 1000 characters and any text as the gender; a packname holds 255 and 1. The insert failed and the transaction took the branch link back too, so the person was registered without the required branch | `PackNameCustomerNameHelper.MaximumLength` cuts the name (the check and the insert read the same one) and the print name; a gender that is not one character is "I". T16 |
| 3 | Should-fix. The name check answered posts without a solved captcha, so a script could ask who is in a branch | The name is checked only when nop's own rules accept the form and the page's captcha, if any, is solved |
| 4 | Decision. A pending AdminApproval registrant's packname can be ordered for by a manager of the list, with the subsidy they chose (Q7) | Decided 2026-12-21: the packname is switched off until the account is active (§3.5). `PackNameProvisioningService.BuildPackName` takes the account's Active and `InsertCustomerPackNameAsync` records a switched-off packname in `CW_PackNameAwaitsAccount`; `PackNameAccountActivationEventConsumer` switches it on. It covers every packname provisioning creates, so an admin's inactive customer and *Generate packnames* follow the same rule. T6, T8, T17, T18 |
| 5 | Nit. A write that failed after the packname was read left it in the static cache | `ApplyAsync` clears the packname-by-customer cache when the write fails |

A third sub-agent reviewed the switched-off packname (finding 4). Its two should-fix findings are in the code: the
attribute was removed before the packname was saved, so one failed save left it off for good (now removed after the
save); and a waiting packname a manager switched on and off again was switched on at the approval (now the wait ends
when anyone switches it on). The activity row is logged against the activated customer, not the visitor. Seen and
left as it was: *Generate packnames* runs in the background with the request's services (it was so before this
feature; the two services it now also uses read only repositories and the request cache).

Unit tests: 2,120 pass (1,262 of them CW.Core).

**Found in the dev-site run (2026-12-21).** A subsidy's description never showed and the choices with one sat higher
than "No subsidy": nop's `.inputs` sets the font size to 0 and gives it back only to labels and fields, so the
description `<div>` had no size and its empty line moved the baseline. Fixed with a stylesheet,
`Content/Registration/self-registration.css` (its own `.csproj` entry), registered by the component's view only when
the subsidy field shows: the choices are listed one under the other, as wide as the branch and department fields, with the description under the name
(`cw-registration-subsidy-description`). Also found: nop's admin saves *Registration method* for every store (no
override per store), so where this spec says "per store" for it, the store reads the all-stores value; the code reads
it per store and works either way.

**Found in the dev-site run: a registered customer could not order (2026-12-21).** The packname checkout bills the
ordering customer's own address book, and a customer given a packname by provisioning had none: nop's address fields
are off on the registration form, and neither the self-registration, the admin customer page nor *Generate packnames*
wrote one. The order was refused with "Billing address is not provided". Eduardo chose the branch address copy (as 4.1
gave a registrant the branch's address): `PackNameProvisioningService.InsertCustomerPackNameAsync` now calls
`SetCustomerAddressFromBranchAsync`, which gives a customer **with no address of their own** a copy of the branch's
default address (`IBranchService.GetDefaultShipAddressByBranchIdAsync`: the default, else the first), or of the nearest
parent branch's when the branch has none. The copy is the account's own row, carries the customer's name and e-mail
with the branch's name as company (a customer without an e-mail keeps the branch's: placement refuses a billing
address without a valid one), and becomes the billing and shipping address. *Generate packnames* saves each customer's
packname and address in one transaction, so a failure never leaves a packname the next run would skip. A customer who already has an address
(typed on the form or added by an admin) keeps it; a branch with no address up its tree leaves the customer without
one, and the fix there is to give the branch an address. The service takes `IAddressService` as its last constructor
parameter. Unit tests: nine cases in `PackNameProvisioningServiceTests` (region *The account's address*). Customers
provisioned before this change keep no address (only test accounts: the system has no users yet); the run re-tests
T6 / T12 with a new registration. Independent review: no blocking defect; its e-mail and Generate findings are fixed.

**Found next: the checkout pre-selected no delivery address for a branch without one (2026-12-21).** The packname
checkout pre-selected only an address of the packname's own branch. Test Branch 1.2 has none, so Reg Alpha5's box
showed "No address allocated", and a box with an error stays shut (the stylesheet hides its arrow and body, the click
handler will not open it): the customer's own address, offered because the store delivers to homes, could never be
chosen. This was so before this work for any packname whose branch has no address. Eduardo chose to pre-select the
packname's own address: `PackNameCheckoutModelFactory.ResolvePackNameAddressIdAsync`, when the branch has no address
and `AllowHomeDelivery` is on, takes `GetHomeDeliveryDefaultAddressIdAsync`: the packname's first address, else its
customer's shipping address (when it is still one of the customer's), else the customer's first. Only addresses the
checkout already offers and accepts (`GetCheckoutAddressSourceAsync`). Without home delivery, a branch without an
address still pre-selects nothing, and the box shows the error: there is nowhere to deliver. Delivering to the parent
branch's address (as the billing copy does) is not part of this; it would widen what the checkout, placement and the
Odoo send accept. Unit tests: `PackNameCheckoutAddressDefaultTests` (eight cases).

**Found in T13: a manager's new account could still have no address (2026-12-21).** The manager's storefront add and
the Excel import (manager and administrator) register the account through `PackNameRegistrationService`, not through
provisioning. `SetCustomerAddressAsync` gave the account a copy of the packname's delivery address when the form or the
file had one, else an address built from the profile fields when they make a valid one, else nothing: Reg Manager
(customer 5071), added by Steve without *Add Ship Address*, had no address and would meet the same "Billing address is
not provided". Eduardo chose the same fallback as provisioning. The nearest-branch search moved out of
`PackNameProvisioningService` into `IBranchService.GetNearestDefaultShipAddressAsync(Branch)` (the branch's main
shipping address, else the nearest parent's; a deleted branch on the way is passed over and a parent loop ends the
search), and both services call it. When the profile is not a valid address, `SetCustomerAddressAsync` (now taking the
registration's branch) copies that address with the account's name and e-mail, and the company the
service already uses (the branch's name when Company is enabled). The packname's own delivery address and a valid
profile still come first; a packname without an account gets no address. `PackNameRegistrationService` takes
`IBranchService` as its last constructor parameter. Unit tests: `BranchServiceTests` (eight cases, the search, over a
partial mock of the two one-branch lookups); three new cases in `PackNameRegistrationServiceTests`, and two existing
ones now check the branch is not asked when an earlier source gives the address; the provisioning tests mock the new
call, and their three search cases moved to `BranchServiceTests`. Reg Manager keeps no address (a test account).
Independent review: nothing blocking. Acted on: the registration copy takes the account's e-mail as it is (nop's registration
refuses an empty one, so a guard for none could not be reached), and provisioning now gives its copy the branch's name
as company only when `AddressSettings.CompanyEnabled` is on, as registration does (it takes `AddressSettings` as its
last constructor parameter; one new test). A profile that falls short of a valid address is not kept: the account takes
the branch's. Left: a store that hides first or last name gives the copy an empty one, as the profile path already
does; placement does not check names.
