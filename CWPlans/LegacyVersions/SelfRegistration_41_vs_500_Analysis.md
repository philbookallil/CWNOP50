# Self-registration: 4.1 compared with 5.00

**Date:** 2026-12-31. **Analysis only, no code changed.** Asked by Eduardo: the manager wants self-registration to work
like 4.1. This document says what is the same, what differs, why, and what to change.

**How it was checked.** By reading the code of both versions, plus a read of the dev site's settings. Neither form was
submitted for this analysis (the 5.00 form was tested on the dev site on 2026-12-21). An independent reviewer checked every
claim against both codebases; its corrections are in. Not checked: 4.1's own nop core and its themes, which are not in
`NOP41/`.

Paths: `41/` = `NOP41/Nop.Plugin.TIG.Base/Nop.Plugin.TIG.Base/`; `50/` = `Plugins/Nop.Plugin.CW.Core/`;
`nop/` = `Presentation/Nop.Web/`.

## 1. Answer

**The core works the same.** A person opens the store's registration page, must pick one of the store's branches, gets an
account linked to that branch, and is signed in, sent an activation e-mail or left waiting for approval, depending on
nop's *Registration method*.

**It does not fully work like 4.1.** Five differences change what a store or a person can do:

| # | Difference | Kind |
|---|---|---|
| D1 | The department is asked only on stores with administrator approval, and is off by default. 4.1 always asked for it, and required it, when the store had departments | Our decision |
| D2 | The registration method is one for all stores on nop's settings page. 4.1 had one per store | Missing |
| D3 | A second person with the same name in the same branch cannot register when the store creates packnames. 4.1 accepted them | Our decision |
| D4 | No employee ID on the form | Our decision |
| D5 | On a store that creates no packnames, the person does not get the branch's address as shipping address | Missing |

D1 and D2 together are the largest: a store whose *Registration method* is Standard cannot ask for the department, and
switching to administrator approval on nop's page switches every store. The dev site is in that state today
(Standard, no department setting saved), so its form asks only for the branch.

## 2. What works the same

| Step | 4.1 | 5.00 |
|---|---|---|
| Registration method: Standard, e-mail validation, administrator approval, disabled | `41/Controllers/CustomerController.cs:936-1100`, `1382-1458` | nop's own action, `nop/Controllers/CustomerController.cs:995-1355` |
| Open on a private or closed store | `[CheckAccessPublicStore(true)]` | the same |
| Branch required, from the store's branches | `41/Validators/Customer/RegisterValidator.cs:25` | `50/Services/Registration/SelfRegistrationService.cs:219` |
| Customer linked to the branch | `41/Services/Branches/BranchService.cs:778-817` | `CORE_CustomerBranch`, `SelfRegistrationService.cs:115-121` |
| Department controls what the person sees in the catalogue | a customer role given to the customer, so it also counted for prices and permissions | the department's customer role, read through the packname: for what the person sees, while the packname is selected |
| Captcha, honeypot, customer attributes, newsletter, VAT | nop's | nop's |
| Privacy consents | required ones checked only in the browser | also checked on the server |
| Address created from the profile fields, when they make a valid address | `41/BusinessLogic/Customers/RegisterLogic.cs:600` | `nop/Controllers/CustomerController.cs:1244-1284` |
| E-mails: store owner (if switched on), welcome (Standard), activation link (e-mail validation) | nop's templates | nop's templates |
| After approval, the welcome e-mail is sent by hand from the customer page | button | button |
| **No subsidy asked by default** | the subsidy list is commented out (`RegisterLogic.cs:315-330`, `396-398`) | off until a store switches it on |

## 3. Differences that matter

### D1. Department

| | 4.1 | 5.00 |
|---|---|---|
| Shown | whenever the store has departments | only with PackName on, *Use staff as packnames* ticked, method AdminApproval, the store's department setting on, and an active department (`SelfRegistrationService.cs:170-189`) |
| Required | always when shown | store setting: hidden (default), optional, required |
| How many | several | one |

**Why.** In 5.00 a department belongs to the packname, and a packname has one (`PackName.DepartmentId`), so without a
packname there is nowhere to keep it, and several cannot be kept. The administrator-approval condition is a safety
decision of 2026-12-14 (Q12 of `Deprecated/SelfRegistration_Spec.md`): the page is open to anyone, and the department
decides the catalogue and the order approval rule. 4.1 had that same exposure and accepted it.

**Recommendation: change it.** Offer the department with every registration method, and make *required* the default
(a store without departments still shows nothing). Keep one department. Keep the subsidy behind administrator approval,
because it is credit to spend and 4.1 did not offer it.

**Decided 2026-12-31 (Eduardo): yes, like 4.1.** Anyone may choose their own department without an approval.

**What this does not restore:** a store that creates no packnames still cannot ask for the department, because nothing
there can hold it. In 4.1 it could. Such a store would have to switch on *Use staff as packnames*.

### D2. Registration method per store

4.1 saved nop's customer settings for the selected store (`NOP41/Nop.Plugin.TIG.CustomCustomer/Controllers/CustomerSettingController.cs:124-189`).
nop 5.00's page saves them for all stores, even with a store selected (`nop/Areas/Admin/Controllers/SettingController.cs:1288`). The same is true of the other registration fields on that page (company, phone, address and so on).

**Why.** nop's own behaviour; we have not added anything. nop still *reads* the setting per store, so a row added for one
store in *All settings* works, but it is easy to lose: saving the customer settings page with that store selected copies
the store's values to all stores.

**Recommendation: add it.** A *Registration method* choice for the store on the *Registration* card of Store Settings,
which writes nop's setting for that store.

### D3. Same name in the same branch

4.1 created no packname at registration. It was made later: by an administrator's button
(`41/BusinessLogic/BulkOrdering/PacknamesLogic.cs:170`), by the Excel import, or by itself the first time a manager ordered
for that person in bulk ordering (`NOP41/Nop.Plugin.TIG.BulkOrdering/Controllers/BulkOrderController.cs:1248-1261`). Two
people could share a name. 5.00 creates the packname at once, and a list cannot hold a name twice, so the form is refused with "contact the store"
(`SelfRegistrationService.cs:234`). It also stops a person whose packname a manager already added without an account.

**Why.** Our decision (Q6): it avoids an account without a packname, and a duplicate of a person already set up.

**Recommendation: keep it, but tell the manager.** It protects subsidies from being given twice. If stores have many people
per branch, the next step is letting a person claim their existing packname with their employee number.

### D4. Employee ID

4.1 had an optional field per store, with its own label, refused when another customer of the store had it, and usable to
sign in (`RegisterLogic.cs:571`; `CustomerRegistrationServiceOverride.cs`). 5.00 keeps an employee
number on the packname, but the form does not ask for it and nobody can sign in with it.

**Why.** Our decision (Q9): not until a store asks.

**Decided 2026-12-31: not now.** The form stays without it. If a store needs it later, add the field (saved on the packname, unique in the
store). Leave sign-in by employee ID out unless a store relied on it.

### D5. The branch's address

When the branch had an address, 4.1 made it the person's shipping address (`BranchService.cs:741-757`); billing stayed the
typed one. In 5.00:

- **Store that creates packnames:** the checkout preselects the branch's address (unless the store switched preselection off), and a person without an
  address gets a copy of the branch's for billing. Same result as 4.1, or better.
- **Store linked to Odoo, order without a packname:** the order goes to the branch. Same result.
- **Any other store:** the branch is saved but its address is not used, because the copy is made only together with the
  packname (`50/Services/PackNames/PackNameProvisioningService.cs`, `ProvisionCustomerBranchAsync`).

**Recommendation: fix it.** Give the person a copy of the branch's address as shipping address on those stores too. Use a
copy, not 4.1's shared address: there, a customer who edited it changed it for the whole branch.

## 4. Smaller differences

| # | Difference | Why | Recommendation |
|---|---|---|---|
| D6 | 4.1 filled *Company* with the store's company, and then overwrote what the person typed in their profile with it (`RegisterLogic.cs:336`, `BranchService.cs:806-810`). 5.00 leaves it empty | Not carried over | Fill it in only if the manager wants it; small |
| D7 | 4.1 always required first and last name. 5.00 follows nop's settings (both are required on the dev site) | nop now has the settings | Keep; check the two settings on each new site |
| D8 | 4.1 required 8 to 14 digits in the phone. 5.00 uses nop's phone rule, which is off on the dev site | nop now has the setting | Keep; switch nop's rule on if wanted |
| D9 | 4.1 saved Australia (`157`) on the address when the person gave no country (`RegisterLogic.cs:626-630`); the form preselected none. 5.00 preselects nop's default country when the country field is on (`237` on the dev site) | nop now has the setting | Set the default country on the live site |
| D10 | 4.1 let a person change branch in *My account*, and at the checkout, each by store setting (`41/Controllers/CustomerController.cs:203-214`, `1501`; `CheckoutController.cs:894`). 5.00 does not | Known gap (`NOP41_To_500_Gap_Analysis.md`, B1) | Decided 2026-12-31: not wanted |
| D11 | 4.1 let a customer without the impersonation permission sign in only on their own store (that of their branch), with exceptions fixed in code. 5.00 lets any account sign in on every store | Known gap (B5) | Decided 2026-12-31: later, if needed. It is about sign-in, not the form |
| D12 | 4.1 had two staff versions of the form: an admin page, and a storefront page for a customer administrator that could request the "PO" role by e-mail | Replaced by the admin customer page, the manager's *Add packname* and the Excel import. The "PO" role does not exist in 5.00 | Keep |
| D13 | 4.1 wrote "Added as staff for Branch: ..." in the customer's admin comment. 5.00 does not | The customer page shows the branch itself | Keep |
| D14 | After a Standard registration 5.00 can send the person to the subsidy catalogue or bulk ordering, when the store has that setting | New in 5.00 | Keep |

## 5. Where 5.00 is better, and should stay

| 4.1 | 5.00 |
|---|---|
| Listed inactive branches, and deleted ones still marked active (`BranchService.cs:144`: *active **or** not deleted*) | Active branches only, under their parents' names |
| Showed the form on a store without branches, where nobody could complete it because the branch is always required | No branch field on such a store; registration works |
| Trusted the posted form: a changed post could skip the department or name a branch of another store | Everything is checked against the store |
| An empty employee ID was accepted although marked with a star | No such field |
| Saved the branch and the departments one after another, so a failure could leave half | One transaction. If it fails, the person is registered without a branch and the error is logged |
| No packname until one was made later (D3) | Packname created at once, switched off until the account is active; items already in the cart are kept |

## 6. What to do to work like 4.1

| Order | Change | Size | State |
|---|---|---|---|
| 1 | D1: department with every registration method, required by default | Small | Applied 2026-12-31 |
| 2 | D2: registration method per store on the *Registration* card | Small | Applied 2026-12-31 |
| 3 | D5: branch address on stores without packnames | Small | Applied 2026-12-31 |
| 4 | D4: employee ID on the form | Medium | Not now |
| 5 | D10: change branch in *My account* | Medium | Not wanted |
| 6 | D11: sign-in limited to the own store | Medium | Later, if needed |

The first three are described in `CWPlans/MultiStore_Management_Reference.md` §8i.

Not recommended: several departments per person (it changes the packname, its screens, the catalogue and the approval
rules).
