# nopCommerce 5.00.1 → 5.00.2 — upgrade record

Applied by Eduardo; checked by Claude on 2026-12-03. `CLAUDE.md` §10.6 gives the procedure this record follows.

## 1. Is the release fully applied?

**Not checked.** There is no unmodified 5.00.2 copy on this machine, so the working tree could not be compared file by
file with the release (the 5.00.1 check used a `NOP501/` copy). What was checked: the working tree against the last
commit (`3c3e31b`, nop 5.00.1), ignoring line endings. 130 files differ and 5 are new (listed in §4). No `.csproj`,
`Directory.Build.props`, `Tests/Nop.Tests` file, storefront view (`Presentation/Nop.Web/Views`) or `Themes/` file
changed.

## 2. What 5.00.2 changed

| Area | Change | Files |
|---|---|---|
| Version | `NopVersion.MINOR_VERSION` "1" → "2". `CURRENT_VERSION` stays "5.00", so `SupportedVersions: ["5.00"]` still loads | `NopVersion.cs` |
| Token comparison | New `CommonHelper.FixedTimeEquals` (constant time). Used for the password match, the password-recovery token, the phone OTP code, the account-activation and e-mail-revalidation tokens, the withdrawal token and the PunchOut secret. **The recovery, activation, revalidation and withdrawal tokens are now compared case-sensitively** (they were case-insensitive); the password and OTP comparisons were already case-sensitive, and PunchOut already compared in constant time. `FixedTimeEquals` throws on a null argument (§3.3) | `CommonHelper.cs`, `CustomerRegistrationService`, `CustomerService.IsPasswordRecoveryTokenValidAsync`, public `CustomerController`, `ReturnRequestController`, PunchOut |
| E-mail links | Password recovery, account activation and e-mail revalidation find the customer **by `guid` only**; the old `email` query parameter is ignored | public `CustomerController` |
| Admin popups | New `ValidateQueryParamsAttribute` (`Nop.Web.Framework.Mvc.Filters`). It throws when a named query parameter (default `btnId`, `formId`) is present and is empty or holds **other than exactly one run** of `[a-zA-Z0-9-_]` (`Regex.Count(value) != 1`). The other characters are not refused as such: `x\` and `$;alert();$` pass (one run each). Put on about 40 admin popup GET actions and on popups of the RFQ, Zettle, Pickup in store, Fixed by weight and Avalara plugins. It narrows a reflected XSS: the popups write `btnId` into script unquoted (`forms['…'].@btnId.click()`), and after the filter a link can still call a global function with no arguments | new file + 20 admin controllers |
| Admin customers | A non-administrator can no longer save an administrator's customer page (`Edit` POST) or remove an administrator's MFA provider (`RemoveBindMFA`) | admin `CustomerController` |
| Admin products | `ShortDescription` is sanitized with `FullDescription` (same condition: `RichEditorAllowJavaScript` off, or a vendor). Vendor checks on product videos and on "associated to product" attribute values; `ProductAttributeValueEditPopup` and the mapping save read ids from the model | admin `ProductController` |
| Discounts | A vendor reads and changes the categories and manufacturers of their own discounts only | admin `DiscountController` |
| Form parsing | `int.Parse` → `int.TryParse` in the attribute parsers: a tampered value is ignored instead of failing the request (product, customer, checkout, vendor, contact-form attributes; admin product, customer and vendor pages) | `ProductAttributeParser`, `CommonController`, public `CustomerController`, `ShoppingCartController`, `VendorController`, `CommonModelFactory`, admin `ProductController`, `CustomerController`, `VendorController` |
| Wishlists | `MoveItemToCustomWishlistAsync` moves only the current customer's wishlist line; `MoveToCustomWishlist` checks the list's owner | `ShoppingCartService`, `ShoppingCartController` |
| Downloads and uploads | An order note's file downloads only when the note is shown to the customer. Uploaded file names (favicon, app icons, plugin archive) lose any path | `DownloadController`, `UploadService`, `SettingController` |
| Import / export | A vendor's imported `ShortDescription` is sanitized; localized names keep their value across properties; product XML export writes `ValidationFileAllowedExtensions` when it has a value (the test was inverted) | `ImportManager`, `ExportManager` |
| Data | `NopMappingSchema` maps `datetime(…)` / `datetime2(…)` custom column types; MySQL uses MySqlConnector; two upgrade-only migrations fixed (4.70 data, 4.60 uploaded images) | `Nop.Data`, `Nop.Web.Framework/Migrations` |
| Admin views and assets | XSS fixes in the order list's customer column and in the cart/wishlist name of the customer page and *Current carts*; stray `;` after `_AdminTour` in nine tour partials; *Save* localized in the product editor settings; `RichEditor` no longer sets an elFinder toolbar; elFinder upgraded (three new help files) and `package.json` downloads it on `postinstall`; admin CSS for `.input-group-required`; elFinder dialogs above the summernote link modal | admin views, `wwwroot` |
| Resources | `Security.Permission.security.*` keys renamed `Security.Permission.Security.*` (and a typo fixed) — new installs only; resource lookups are case-insensitive | `defaultResources.nopres.xml`, `LocalizationMigration` |
| Other | Newsletter box view component name; RSS content type `atom+xml; charset=utf-8`; Google Authenticator returns to login without a session; News redisplays its own create view | |
| nop plugins | Versions moved: News 5.00.8, PunchOut 5.00.3, RFQ 5.00.19, Zettle 5.00.6, Google Authenticator 5.00.8, Pickup in store 5.00.8, Fixed by weight 5.00.9, Avalara 5.00.10 | `plugin.json` |

## 3. Effect on the CW plugins

Checked against `Plugins/Nop.Plugin.CW.*`, `ExternalAuth.SSO`, `Integration.Odoo`, `Payments.NABGateway`,
`CWLibraries/`, `Tests/CW.Tests` and `Themes/CW.Standard`. The solution builds on 5.00.2 and the CW suite passes
(1,708 cases) before any change.

### 3.1 Needs a change

**A. CW's copy of nop's admin customer controller misses the two administrator checks (security, changes 1–3).**
`ExtendedCustomerController` is a §10.3 copy of nop's admin `CustomerController`, and it is the page that runs: CW.Core
takes the `admin/customer/edit/{id}` route, and the MFA delete button on CW's `Edit.cshtml` posts to
`ExtendedCustomer/RemoveBindMFA`. So nop's fix never runs. Today a role with *Customers › Create, edit, delete* but not
Administrators (a store manager role, say) can open an administrator's page and change their e-mail, name, username,
active flag and non-admin roles, and remove their MFA. Changing an administrator's e-mail and then using password
recovery takes the account over. CW's copy already has every other administrator check nop's controller makes (adding the
Administrators role on create and edit, `ChangePassword`, `Delete`, `GdprDelete`, `Impersonate`). Change 3 brings the copy's attribute parser to nop's `int.TryParse`.

**B. CW.Core's own admin popups have the hole nop closed (security, changes 4–19).** Sixteen CW popup GET actions
render a query parameter into script the same way nop's do: `forms['@formId'].@btnId.click()` on the refresh after
save, `getElementById('@btnRefreshId')` and `$('#@customerIdInput')` elsewhere. A link to the popup with script in
`btnId` runs that script in the administrator's session when they save the popup. Each GET action gets nop's
`[ValidateQueryParams]`, with the parameters its view writes into script. Every value CW itself passes fits the rule
(checked: `btnRefresh…`, `…-form`, `customer-btnRefreshSubsidyTopupInfo`, `packname-customer-field` and so on); the
prefixes of the subsidy popups are `customer`, `branch` and `packname`. `CustomersWithNoPackNamePopup` writes no query
value and is left as it is. The POST actions are left as nop leaves its own: they need the antiforgery token, and the
query they carry comes from the GET that is now checked. All four controllers already have
`using Nop.Web.Framework.Mvc.Filters;`.

**What the filter leaves open (follow-up, not in this list).** The filter only requires one run of allowed characters
(§2), so after changes 4–19 two CW views can still be reached:

- `AssociateCustomerToPackNamePopup.cshtml` writes `getElementById('@customerNameInput').innerHTML = '@customerName'`.
  `customerNameInput=x\` passes, and Razor does not encode `\`, so the closing quote is swallowed and the selected
  customer's first and last name (`MultiStoreController.cs:1714`) run as script. A storefront registrant named
  `);alert(document.cookie)//` gets script with arguments into the session of an administrator who opens the crafted
  link, picks that customer and saves.
- The views that write `forms['@formId'].@btnId.click()` accept `btnId=$;alert();$`: a link can call any global
  function with no arguments.

nop's own popups keep the same residue. CW owns its views, so the fix is to stop writing query values into script:
the config-div pattern of `CLAUDE.md` §9.14 (`data-` attributes read by the script,
`opener.document.forms[cfg.formId][cfg.btnId].click()`, `textContent` instead of `innerHTML`), keeping
`[ValidateQueryParams]` as a second layer. Done as a follow-up the same day: §3.4.

**D. Two CW admin grids write a customer's e-mail into the page unencoded (security, changes 22–23).** 5.00.2 passes
the customer column of nop's order list through `textRenderer` because nop's e-mail check accepts a quoted local part
with `< > / = ( )` (`CommonHelper.cs`, `EMAIL_EXPRESSION`): a storefront customer can register as
`"<svg/onload=alert(1)>"@x.com`. CW renders that e-mail raw in two places through `RenderCustom`, which nop never
encodes:

- the *Return requests* card of the admin order page (`OrderReturnRequests/Default.cshtml`, `renderOrderReturnCustomer`):
  its `data` is `CustomerInfo`, the customer's e-mail (`ReturnRequestOverrideModelFactory.cs:72-73`). The script runs
  when an administrator opens an order with a return. The product name beside it is rendered raw too (lower risk:
  only administrators enter product names). nop's own `ReturnRequest/List.cshtml` encodes both.
- *Customers with no packname* (`CustomersWithNoPackNamePopup.cshtml`, `renderColumnCustomer`).

Both get nop's `textRenderer`. The attribute line under the product name stays raw, as in nop's return list: it is
nop's formatted attribute description, already encoded, with `<br />`.

**C. Two more copies of nop's attribute parsing (robustness, changes 20–21).** `PackNameController.ParseCustomCustomerAttributesAsync`
(the storefront *add packname* form) and `PackNameCheckoutController.ParseAndSaveCheckoutAttributesAsync` (the packname
checkout) still use `int.Parse`: a tampered attribute value fails the request with an exception where nop now ignores
it. Neither copy is listed in `CLAUDE.md` §10.3; §7 below adds them.

### 3.2 No change needed

| Check | Result |
|---|---|
| Copied nop method bodies (§10.3) | Of their sources only the admin `CustomerController` changed (A above). `ShoppingCartService` changed in `MoveItemToCustomWishlistAsync` only, not `AddToCartAsync`; `CustomerService` in `IsPasswordRecoveryTokenValidAsync` only, not `GetAllCustomersAsync`. `ShipmentService`, `PdfService`, `InvoiceDocument`, `ProductService`, `MessageTokenProvider`, `OrderProcessingService`, `CustomerModelFactory`, `OrderReportService`, `Reminder/Index`, `Order/Edit` and `_OrderDetails.*` did not change |
| CW.Core's storefront forks (§10.4) and the `CW.Standard` theme | No storefront view changed |
| CW.Core's admin forks (customer, order, product info, reminders) | None of their nop originals changed. CW's customer page renders nop's own `_CreateOrUpdate.CurrentShoppingCart`, so it gets nop's XSS fix |
| Overridden services | `CustomerOverrideService`, `CustomerRegistrationOverrideService`, `ProductAttributeParserOverride` and `ShoppingCartOverrideService` override none of the changed members and inherit the fixes. `ReturnsController` derives nop's admin `ReturnRequestController`, which did not change |
| Welcome e-mail and activation links | `%Customer.PasswordRecoveryURL%` / `AccountActivationURL` carry `token` and `guid` (nop's `MessageTokenProvider`), so the guid-only lookup finds the customer. The tokens are `Guid.NewGuid().ToString()` and travel unchanged, so the case-sensitive comparison holds |
| Withdrawal links | `ReturnRequestSubmitFilter` only reads the token; nop compares it |
| nop popups CW opens | `AssociatedProductAddPopup`, `RequiredProductAddPopup` and `PartiallyRefundOrderPopup` get `btnRefreshAssociatedProducts`, `product-form`, `btnRefreshRequiredProducts`, `RequiredProductIds`, `btnRefreshPage`, `order-form`: all pass the new check |
| Product descriptions | *Allow JavaScript in rich editor* is on (5.00.1 record §4), so administrators' saves are not sanitized and the new `ShortDescription` rule does not apply. If it is ever turned off, Odoo's `description_sale` is plain text and loses nothing |
| Package versions (lesson #11) | No `.csproj` changed |
| Mapping schema | No CW builder or migration uses a custom column type |
| Order note downloads | CW creates no order note with a file |
| Admin CSS | CW's forked customer and order info views use nop's `.input-group-required` markup and take the new layout with nop's |
| Rich editor | CW's views use nop's `RichEditor` template; nothing CW-side sets an elFinder toolbar |
| SSO | Compares its own tokens in constant time already; its e-mail lookup is for provisioning, unrelated to the removed fallback |
| nop plugin versions | Updated at the next start (`UpdatePluginsAsync`). None adds resources or settings. PunchOut still has no `UpdateAsync` (5.00.1 record §5) |
| Renamed resource keys | Lookups are case-insensitive; existing databases keep working |
| Other `int.Parse` in CW | Only changes 3, 20 and 21 copy nop's parsing; `EventConsumer.cs:303` and `ReturnRequestSubmitFilter.cs:99` already use `TryParse` |
| Newsletter box | nop's renamed view component now matches `CW.Standard`'s `Components/NewsletterBox/` folder |

### 3.3 Noted in nop code (no CW change)

`CommonHelper.FixedTimeEquals` calls `Encoding.UTF8.GetBytes` on both arguments and throws on null. nop's
`ReturnRequestController.IsValidWithdrawalTokenAsync` passes the order's stored token, which is null for an order that
never got a withdrawal link, so a guest withdrawal link with any `token` on such an order ends in a server error
instead of a refusal. `ReturnRequestSubmitFilter` lets such a request through to nop's action. `AccountActivation`
and `EmailRevalidation` fail the same way when the link has no `token`. A 500 instead of a refusal; nothing leaks.
It is nop's to fix (Cardinal Rule), worth reporting upstream.

### 3.4 Follow-up: CW popups refresh their opener through data, not script

Applied 2026-12-03 after changes 1–23, from a spec now in `CWPlans/Deprecated/Popup_Refresh_ConfigDiv_Spec.md` (its
change list). It closes what §3.1 B says the filter leaves open. Every change is in CW.Core; no nop file is touched.

**Design.** One model, one partial, one script. Each of the 16 CW.Core popups that hold
`@if (ViewBag.RefreshPage == true)` renders the partial there instead of its own script.

| Piece | What it does |
|---|---|
| `Areas/Admin/Models/Common/PopupRefreshModel.cs` | What the popup does to its opener: click a button found by form and name (`FormId`, `ButtonName`) or by id (`ButtonId`); show a name (`NameElementId`, `Name`); set a field and raise its change event (`ValueElementId`, `Value`) |
| `Areas/Admin/Views/Shared/_PopupRefresh.cshtml` | Renders the model as `data-` attributes on a hidden `.cw-popup-refresh` div and registers the script (`AddScriptParts`, footer) |
| `Content/Admin/Common/admin.popup.refresh.js` | Reads the div and acts. The values only look an element up (`forms.namedItem`, `elements.namedItem`, `getElementById`). Only a hidden `<button>` is clicked, only a hidden `<input>` is set (through the opener's jQuery, so its change handlers run), and a name is shown with `textContent`. An unknown id does nothing and nothing is run. Then `window.close()`, as before |

Razor encodes an attribute value and the browser decodes it, so the script gets the text exactly as the link carried
it, quotes and backslashes included, as a string it never evaluates. Eleven popups click a button by form and name,
four by id (`CustomerPackNameCreatePopup`, the two top-up popups, the variation popup), and *Associate customer* shows
the name and sets the field.

**Decisions and traps.**

- **Not `forms[formId][btnId]`, as §3.1 B first sketched.** Indexing a form with a string from the link reaches its
  properties as well as its controls (`btnId=submit` finds the form's `submit` method, `btnId=action` its URL).
  `elements.namedItem` returns controls only. Clicking only a *hidden* button keeps the new script from reaching more
  than the old one did: the old one could reach only a control whose name was a JavaScript identifier, while
  `namedItem` and `getElementById` take any string. Every refresh target CW opens a popup from is a
  `<button style="display: none">`.
- **A script file, not a script in the partial** (`CLAUDE.md` §9.8, §9.14). It uses `var` only (§9.11), and has its two
  `.csproj` entries; the partial has its own.
- **The popup renders in full before it closes.** The footer script runs after the page. *Associate customer* draws its
  grid on the save response too, so the grid's list request may go out first; it only reads.
- `[ValidateQueryParams]` stays on the GET actions as a second layer. Out of scope: `CustomersWithNoPackNamePopup` (no
  link value in its script; change 23 encodes its e-mail), nop's own popups (Cardinal Rule; the same residue, worth
  reporting upstream with §3.3), and the POST actions' `asp-route-btnId` / `asp-route-formId` (encoded tag-helper
  attributes).

**Tests.** `Tests/CW.Tests/Core/Views/PopupRefreshViewsTests.cs` (19 cases), reading the views and the `.csproj`:

- `NoCWViewWritesAQueryOrViewBagValueIntoAScript`: no `Request.Query`, `Request.Form`, `Request.RouteValues`, `ViewBag.`,
  `ViewData[` or `TempData[` inside any `<script>` of a CW-owned plugin or `CW.Standard`. It does not follow a local
  copy (`@{ var b = Context.Request.Query["x"]; }` then `@b` in a script) or an `on…=` attribute; those still need a
  reader.
- `TheCWCoreAdminAreaHasRefreshingPopups` and `APopupRefreshesItsOpenerThroughTheSharedPartial` (one per popup): each
  renders `_PopupRefresh.cshtml` and has no `window.opener` of its own.
- `EveryViewScriptAndStylesheetOfCWCoreIsCopiedToTheOutput`: every `.cshtml`, `.js` and `.css` under `Areas`, `Views`,
  `Content` and `lib` has a `.csproj` entry with `CopyToOutputDirectory` (a missing entry is a silent 404).

`AdminPopupQueryParamsTests` (§5) stays for the second layer; its wording now says the parameters are handed to the
opener.

**Dev-site run, 2026-12-04 (all pass).**

| # | Test | Result |
|---|---|---|
| T1 | Open and save each of the 16 popups from its panel | Each saved, and its panel or grid reloaded |
| T2 | *Associate customer* with a customer named `Liam O'Brien & Sons` | The name shows as typed; the hidden id is set; the customer fields switch on |
| T3 | The same with first name `);alert(1)//` | The name shows as typed; no alert |
| T4 | *Associate customer* opened with `customerNameInput=x%5C` | No alert; no name written; the hidden id is set; the customer fields switch on |
| T5 | `ManagerAddPopup` opened with `btnId=%24%3Balert()%3B%24` | The manager saved; no alert; nothing clicked |
| T6 | Console and save response | No error from `admin.popup.refresh.js` (200); the div carries the values, the unused ones as empty attributes |

The built-in browser gives a popup no `window.opener`, so T1–T6 wrote each save response into an iframe whose `opener`
was the real admin page, and recorded which element the real script clicked. What that cannot show, the window closing
and opening, Eduardo checked in his own browser: a cost-centre address saved unchanged closed the popup and reloaded the
grid.

## 4. Before running the site

- **Empty `Presentation\Nop.Web\wwwroot\bundles`** (`CLAUDE.md` §9.11): the admin stylesheet and elFinder changed, and
  the folder holds bundles built from the 5.00.1 files.
- Five new nop files are untracked and belong to the release commit:
  `Presentation/Nop.Web.Framework/Mvc/Filters/ValidateQueryParamsAttribute.cs`,
  `Presentation/Nop.Web/gulp/tasks/downloadElfinder.js` and three `lib_npm/elfinder/js/i18n/help/*.html.js` files.
- No CW `plugin.json` bump: the changes add no resource, setting or migration.

## 5. Unit tests

Two new files in `Tests/CW.Tests/Core/Controllers/` (22 cases):

- `CustomerAdminGuardsTests` — a non-administrator cannot save an administrator or remove their MFA provider; an
  administrator can, and a non-administrator still removes a registered customer's.
- `AdminPopupQueryParamsTests` — every CW.Core GET popup carries `[ValidateQueryParams]` with exactly the parameters
  its view writes into script; a new popup fails the count until it is added to the test.

Against the code as it stands, 18 of the 22 fail (the 16 popups and the two refusals). Changes 1–23 were applied to a
scratch copy of the repository: every FIND matched at its stated lines, BOM and CRLF kept, CW.Core builds, and all 22
pass with the existing 1,708 (1,730 of 1,730 once the copy has the `NopCommerce.sln` the font-catalogue test finds the
repository by).

The popup test checks a hand-written table: a view that starts writing a new query value into script keeps it green.
The follow-up (§3.4) adds a scan of every CW view that catches that. With it the suite is 1,749 of 1,749.
Changes 22–23 are view script and have no unit test; T7 covers them.

## 6. Dev-site test plan

Side effects: popups save real rows (addresses, managers, assignments) on dev data; T3 creates a customer role with three admin permissions and a customer in it, and impersonates that customer; T7 creates a customer and changes, then restores, the e-mail of an existing customer whose order has a return.

| # | Test | Expected |
|---|---|---|
| T1 | As administrator, open and save each CW popup from its panel: branch / packname / cost-centre addresses, list managers, department managers, *Associate customer*, *Create packname for customer*, subsidy packnames, subsidy product groups, product-group products, subsidy top-up, product-group top-up, variation, return reason, return action, linked actions | Each opens, saves and refreshes its grid as before |
| T2 | Open a CW popup URL by hand with `&btnId=x;alert(1)//` (e.g. `/Admin/MultiStore/ManagerAddPopup?packNameListId=1&btnId=x;alert(1)//&formId=pnlist-detail-form`) | nop's error page, *Invalid query parameter value*; no popup |
| T3 | As a non-administrator whose role has *Access admin area* and *Customers › View* / *Create, edit, delete*, open an administrator's customer page, change a field and Save; then post to `RemoveBindMFA` for that administrator. No sign-in is needed: the administrator impersonates that customer, and nop applies impersonation in the admin area too, so both checks run against the non-administrator. Change the admin comment rather than the e-mail: the check comes before anything is saved, and if it failed, a changed e-mail would end the administrator's own sign-in | Both refused with *You're not allowed to edit administrators*; nothing changes |
| T4 | Add a packname with an account on the storefront; open the welcome e-mail's set-password link and set a password | The link works (guid lookup, exact token) |
| T5 | Packname checkout with a checkout attribute selected; storefront *add packname* with a customer attribute | Both save their attributes as before |
| T6 | Any nop admin popup from a CW page: product *Associated products › Add*, order *Partial refund* | Opens and refreshes as before |
| T7 | Give a customer the e-mail `"<b>x</b>"@example.com`. The storefront form refuses it in the browser (`type="email"`), but nop’s server check accepts it, so it is posted directly (an attacker skips the form the same way): Claude creates the customer from admin with a direct POST, and sets the same e-mail for a while on the customer of an existing order with a return, then puts the old one back. Open that order in admin (*Return requests* card), then *Customers with no packname* | The e-mail shows as text, `<b>` visible, nothing bold; the links still open the customer |

**Run on 2026-12-04, with changes 1–23 and the follow-up (§3.4) applied and the bundles emptied.** T1–T4, T6 and T7 pass;
T5 passes its checkout half, and its customer-attribute half was not run.

| # | Result |
|---|---|
| T1 | Every CW popup opened, saved and refreshed its grid (the §3.4 run) |
| T2 | `btnId=x;alert(1)//`: nop's *Invalid query parameter value*, no popup |
| T3 | Run by impersonating customer 2044, in role 18 *T3 Customer editors* (access admin area, Customers › View, Customers › Create, edit, delete). On John Smith (customer 1, the only administrator), the Save and a direct post to `RemoveBindMFA` were both refused with *You're not allowed to edit administrators*. His e-mail and admin comment did not change. He has no MFA provider bound, so his page has no MFA button and the post was sent directly |
| T4 | Run by Eduardo in a private window: as Steve Gates he added the packname *Test T4* with an account, opened the welcome e-mail's set-password link from the message queue, set a password and was signed in as Test T4. The optional checks (a token with one letter in upper case, a link without `guid`) were not reported |
| T5 | `PackNameCheckout/CheckoutAttributeChange` with `checkout_attribute_1=2` saved *Gift wrapping: Yes*; with `abc` the value was ignored, no exception. The *add packname* customer-attribute half was not run: the store has no customer attributes, and adding one would stay on dev data for a path the checkout half already covers |
| T6 | *Associated products › Add* on product 13 saved and clicked `btnRefreshAssociatedProducts`. *Partial refund (Offline)* of $0.01 on order 3015 saved, clicked `btnRefreshPage`, and the page reloaded as *Partially refunded*, refunded $0.01 |
| T7 | Customer 2043 `"<b>x</b>"@example.com` in *Customers with no packname*, and customer 6 lent `"<b>y</b>"@example.com` in order 8's *Return requests* card: both shown as text, no bold element, the links open the customer, no alert. Customer 6's e-mail was put back |

Left on dev data: role 18 and customer 2044 (no password); customer 2043; packname *Test T4* and its account; the
$0.01 refund on order 3015; customers 2040 and 2041 and the rows the popups saved (§3.4 run).

## 7. After the changes land

**Done 2026-12-04.** Claude updated `CLAUDE.md`:

- §1: "Fix release **5.00.2** applied 2026-12-03 (§10.6)".
- §10.3 note: re-checked against 5.00.2; the admin `CustomerController` changed and `ExtendedCustomerController` was
  re-diffed (the two administrator checks, `int.TryParse`).
- §10.3 table: two new rows — `PackNameController.ParseCustomCustomerAttributesAsync` (copied from the public
  `CustomerController.ParseCustomCustomerAttributesAsync`) and `PackNameCheckoutController.ParseAndSaveCheckoutAttributesAsync`
  (copied from `ShoppingCartController.ParseAndSaveCheckoutAttributesAsync`).
- §10.6: a step 2b — for every nop action that gains a filter attribute, look for CW actions or copies of the same
  kind (here: popups that write query values into script).
- §9.14: a paragraph on how a CW admin popup refreshes its opener (§3.4).

## 8. Not done

- The completeness check of §1 (needs the unmodified 5.00.2 release, e.g. in a `NOP502/` folder).
- T5's customer-attribute half (§6).
- nop's own residue, to report upstream: its popups still accept `btnId=$;alert();$` (§3.1 B), and
  `FixedTimeEquals` throws on a null token (§3.3).

## 9. Changes

One list, in apply order. Each change names its file, gives the FIND block with the lines it sits at, and the REPLACE
WITH block with its line count. Changes in the same file are listed **bottom to top**, so applying them in order keeps
every later line number true. No change depends on another, except that the line numbers assume the earlier changes
of the same file are applied.

Labels: **INSERT** — the REPLACE block is the FIND block with lines added (the FIND lines are kept unchanged);
**REPLACE the whole method** / **the whole function** — given whole, from its signature to its closing brace;
**REPLACE the two render functions** — the line above them and both functions, given whole.

Changes 1–19 and 22–23 are needed (A, B and D above); 20–21 are recommended (C).

### ExtendedCustomerController.cs (three changes, bottom to top)

#### 1. `RemoveBindMFA` — INSERT nop's administrator check

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ExtendedCustomerController.cs` — FIND lines 970–977 (8 lines):

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Customers.CUSTOMERS_CREATE_EDIT_DELETE)]
    public virtual async Task<IActionResult> RemoveBindMFA(int id)
    {
        //try to get a customer with the specified id
        var customer = await _customerService.GetCustomerByIdAsync(id);
        if (customer == null)
            return RedirectToAction("List");
```

REPLACE WITH (15 lines — the FIND, then a blank line and the six lines of the check):

```csharp
    [HttpPost]
    [CheckPermission(StandardPermission.Customers.CUSTOMERS_CREATE_EDIT_DELETE)]
    public virtual async Task<IActionResult> RemoveBindMFA(int id)
    {
        //try to get a customer with the specified id
        var customer = await _customerService.GetCustomerByIdAsync(id);
        if (customer == null)
            return RedirectToAction("List");

        //ensure that the current customer cannot change data of "Administrators" if he's not an admin himself
        if (await _customerService.IsAdminAsync(customer) && !await _customerService.IsAdminAsync(await _workContext.GetCurrentCustomerAsync()))
        {
            _notificationService.ErrorNotification("You're not allowed to edit administrators. Only administrators can do it.");
            return RedirectToAction("Edit", new { id = customer.Id });
        }
```

#### 2. `Edit` (POST) — INSERT nop's administrator check

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ExtendedCustomerController.cs` — FIND lines 597–605 (9 lines):

```csharp
    [HttpPost, ParameterBasedOnFormName("save-continue", "continueEditing")]
    [FormValueRequired("save", "save-continue")]
    [CheckPermission(StandardPermission.Customers.CUSTOMERS_CREATE_EDIT_DELETE)]
    public virtual async Task<IActionResult> Edit(ExtendedCustomerModel model, bool continueEditing, IFormCollection form)
    {
        //try to get a customer with the specified id
        var customer = await _customerService.GetCustomerByIdAsync(model.Id);
        if (customer == null || customer.Deleted)
            return RedirectToAction("List");
```

REPLACE WITH (16 lines — the FIND, then a blank line and the six lines of the check):

```csharp
    [HttpPost, ParameterBasedOnFormName("save-continue", "continueEditing")]
    [FormValueRequired("save", "save-continue")]
    [CheckPermission(StandardPermission.Customers.CUSTOMERS_CREATE_EDIT_DELETE)]
    public virtual async Task<IActionResult> Edit(ExtendedCustomerModel model, bool continueEditing, IFormCollection form)
    {
        //try to get a customer with the specified id
        var customer = await _customerService.GetCustomerByIdAsync(model.Id);
        if (customer == null || customer.Deleted)
            return RedirectToAction("List");

        //ensure that the current customer cannot change data of "Administrators" if he's not an admin himself
        if (await _customerService.IsAdminAsync(customer) && !await _customerService.IsAdminAsync(await _workContext.GetCurrentCustomerAsync()))
        {
            _notificationService.ErrorNotification("You're not allowed to edit administrators. Only administrators can do it.");
            return RedirectToAction("Edit", new { id = customer.Id });
        }
```

#### 3. `ParseCustomCustomerAttributesAsync` — REPLACE the whole method

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ExtendedCustomerController.cs` — FIND lines 183–262 (80 lines):

```csharp
    protected virtual async Task<string> ParseCustomCustomerAttributesAsync(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var customerAttributes = await _customerAttributeService.GetAllAttributesAsync();
        foreach (var attribute in customerAttributes)
        {
            var controlId = $"{NopCustomerServicesDefaults.CustomerAttributePrefix}{attribute.Id}";
            StringValues ctrlAttributes;

            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var selectedAttributeId = int.Parse(ctrlAttributes);
                        if (selectedAttributeId > 0)
                        {
                            attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    var cblAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(cblAttributes))
                    {
                        foreach (var item in cblAttributes.ToString()
                                     .Split(_separator, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var selectedAttributeId = int.Parse(item);
                            if (selectedAttributeId > 0)
                            {
                                attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                            }
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    //load read-only (already server-side selected) values
                    var attributeValues = await _customerAttributeService.GetAttributeValuesAsync(attribute.Id);
                    foreach (var selectedAttributeId in attributeValues
                                 .Where(v => v.IsPreSelected)
                                 .Select(v => v.Id)
                                 .ToList())
                    {
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var enteredText = ctrlAttributes.ToString().Trim();
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, enteredText);
                    }

                    break;
                case AttributeControlType.Datepicker:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                case AttributeControlType.FileUpload:
                //not supported customer attributes
                default:
                    break;
            }
        }

        return attributesXml;
    }
```

REPLACE WITH (78 lines; two lines shorter — each `int.Parse` line and the `if` under it become one line):

```csharp
    protected virtual async Task<string> ParseCustomCustomerAttributesAsync(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var customerAttributes = await _customerAttributeService.GetAllAttributesAsync();
        foreach (var attribute in customerAttributes)
        {
            var controlId = $"{NopCustomerServicesDefaults.CustomerAttributePrefix}{attribute.Id}";
            StringValues ctrlAttributes;

            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        if (int.TryParse(ctrlAttributes, out var selectedAttributeId) && selectedAttributeId > 0)
                        {
                            attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    var cblAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(cblAttributes))
                    {
                        foreach (var item in cblAttributes.ToString()
                                     .Split(_separator, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (int.TryParse(item, out var selectedAttributeId) && selectedAttributeId > 0)
                            {
                                attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                            }
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    //load read-only (already server-side selected) values
                    var attributeValues = await _customerAttributeService.GetAttributeValuesAsync(attribute.Id);
                    foreach (var selectedAttributeId in attributeValues
                                 .Where(v => v.IsPreSelected)
                                 .Select(v => v.Id)
                                 .ToList())
                    {
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var enteredText = ctrlAttributes.ToString().Trim();
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, enteredText);
                    }

                    break;
                case AttributeControlType.Datepicker:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                case AttributeControlType.FileUpload:
                //not supported customer attributes
                default:
                    break;
            }
        }

        return attributesXml;
    }
```

### ExchangesConfigController.cs

#### 4. `AddLinkedActionsPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ExchangesConfigController.cs` — FIND lines 445–447 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_EXCHANGES)]
    [CheckCWFeature(CWFeature.Exchanges, StoreSource = CWFeatureStoreSource.Parameter)]
    public virtual async Task<IActionResult> AddLinkedActionsPopup(int id, int storeId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_EXCHANGES)]
    [CheckCWFeature(CWFeature.Exchanges, StoreSource = CWFeatureStoreSource.Parameter)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> AddLinkedActionsPopup(int id, int storeId)
```

### MultiStoreController.cs (seven changes, bottom to top)

#### 5. `DepartmentManagerAddPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 2796–2798 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.Department)]
    public virtual async Task<IActionResult> DepartmentManagerAddPopup(int departmentId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.Department)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> DepartmentManagerAddPopup(int departmentId)
```

#### 6. `CostCenterAddressPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 2482–2483 (2 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    public virtual async Task<IActionResult> CostCenterAddressPopup(int costCenterId, int? addressId)
```

REPLACE WITH (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> CostCenterAddressPopup(int costCenterId, int? addressId)
```

#### 7. `PackNameAddressPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 2120–2122 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.PackName)]
    public virtual async Task<IActionResult> PackNameAddressPopup(int packNameId, int? addressId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.PackName)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> PackNameAddressPopup(int packNameId, int? addressId)
```

#### 8. `CustomerPackNameCreatePopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 1854–1855 (2 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    public virtual async Task<IActionResult> CustomerPackNameCreatePopup(int customerId)
```

REPLACE WITH (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> CustomerPackNameCreatePopup(int customerId)
```

#### 9. `AssociateCustomerToPackNamePopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 1679–1681 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.Branch)]
    public virtual async Task<IActionResult> AssociateCustomerToPackNamePopup(int branchId, int currentCustomerId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.Branch)]
    [ValidateQueryParams("customerIdInput", "customerNameInput")]
    public virtual async Task<IActionResult> AssociateCustomerToPackNamePopup(int branchId, int currentCustomerId)
```

#### 10. `ManagerAddPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 1228–1230 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.PackNameList, ParameterName = "packNameListId")]
    public virtual async Task<IActionResult> ManagerAddPopup(int packNameListId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.PackName, StoreSource = CWFeatureStoreSource.PackNameList, ParameterName = "packNameListId")]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> ManagerAddPopup(int packNameListId)
```

#### 11. `BranchAddressPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs` — FIND lines 818–819 (2 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    public virtual async Task<IActionResult> BranchAddressPopup(int branchId, int? addressId)
```

REPLACE WITH (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> BranchAddressPopup(int branchId, int? addressId)
```

### ReturnsController.cs (two changes, bottom to top)

#### 12. `ReturnRequestActionCreatePopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs` — FIND lines 888–889 (2 lines):

```csharp
    [CheckPermission(StandardPermission.Configuration.MANAGE_SETTINGS)]
    public virtual async Task<IActionResult> ReturnRequestActionCreatePopup()
```

REPLACE WITH (3 lines):

```csharp
    [CheckPermission(StandardPermission.Configuration.MANAGE_SETTINGS)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> ReturnRequestActionCreatePopup()
```

#### 13. `ReturnRequestReasonCreatePopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs` — FIND lines 853–854 (2 lines):

```csharp
    [CheckPermission(StandardPermission.Configuration.MANAGE_SETTINGS)]
    public virtual async Task<IActionResult> ReturnRequestReasonCreatePopup()
```

REPLACE WITH (3 lines):

```csharp
    [CheckPermission(StandardPermission.Configuration.MANAGE_SETTINGS)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> ReturnRequestReasonCreatePopup()
```

### SubsidyController.cs (six changes, bottom to top)

#### 14. `ProductGroupTopupEditPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 884–886 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    public virtual async Task<IActionResult> ProductGroupTopupEditPopup(int subsidyPackNameId, int productGroupId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    [ValidateQueryParams("btnRefreshId")]
    public virtual async Task<IActionResult> ProductGroupTopupEditPopup(int subsidyPackNameId, int productGroupId)
```

#### 15. `SubsidyTopupEditPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 831–833 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    public virtual async Task<IActionResult> SubsidyTopupEditPopup(int subsidyPackNameId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    [ValidateQueryParams("btnRefreshId")]
    public virtual async Task<IActionResult> SubsidyTopupEditPopup(int subsidyPackNameId)
```

#### 16. `SubsidyProductGroupPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 735–737 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.Subsidy)]
    public virtual async Task<IActionResult> SubsidyProductGroupPopup(int subsidyId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.Subsidy)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> SubsidyProductGroupPopup(int subsidyId)
```

#### 17. `SubsidyVariationEditPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 551–553 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    public virtual async Task<IActionResult> SubsidyVariationEditPopup(int subsidyPackNameId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.SubsidyPackName)]
    [ValidateQueryParams("btnRefreshId")]
    public virtual async Task<IActionResult> SubsidyVariationEditPopup(int subsidyPackNameId)
```

#### 18. `SubsidyPackNamePopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 439–441 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.Subsidy)]
    public virtual async Task<IActionResult> SubsidyPackNamePopup(int subsidyId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.Subsidy)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> SubsidyPackNamePopup(int subsidyId)
```

#### 19. `ProductGroupProductPopup` (GET) — INSERT one attribute

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/SubsidyController.cs` — FIND lines 203–205 (3 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.ProductGroup)]
    public virtual async Task<IActionResult> ProductGroupProductPopup(int productGroupId)
```

REPLACE WITH (4 lines):

```csharp
    [CheckPermission(CWPermissionConfigManager.ADMIN_ACCESS_MULTISTORE)]
    [CheckCWFeature(CWFeature.Subsidy, StoreSource = CWFeatureStoreSource.ProductGroup)]
    [ValidateQueryParams]
    public virtual async Task<IActionResult> ProductGroupProductPopup(int productGroupId)
```

### PackNameController.cs

#### 20. `ParseCustomCustomerAttributesAsync` — REPLACE the whole method

File: `Plugins/Nop.Plugin.CW.Core/Controllers/PackNameController.cs` — FIND lines 132–207 (76 lines):

```csharp
    protected virtual async Task<string> ParseCustomCustomerAttributesAsync(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var customerAttributes = await _customerAttributeService.GetAllAttributesAsync();
        foreach (var attribute in customerAttributes)
        {
            var controlId = $"{NopCustomerServicesDefaults.CustomerAttributePrefix}{attribute.Id}";
            StringValues ctrlAttributes;

            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var selectedAttributeId = int.Parse(ctrlAttributes);
                        if (selectedAttributeId > 0)
                            attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    var cblAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(cblAttributes))
                    {
                        foreach (var item in cblAttributes.ToString()
                                     .Split(_separator, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var selectedAttributeId = int.Parse(item);
                            if (selectedAttributeId > 0)
                                attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    //load read-only (already server-side selected) values
                    var attributeValues = await _customerAttributeService.GetAttributeValuesAsync(attribute.Id);
                    foreach (var selectedAttributeId in attributeValues
                                 .Where(v => v.IsPreSelected)
                                 .Select(v => v.Id)
                                 .ToList())
                    {
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var enteredText = ctrlAttributes.ToString().Trim();
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, enteredText);
                    }

                    break;
                case AttributeControlType.Datepicker:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                case AttributeControlType.FileUpload:
                //not supported customer attributes
                default:
                    break;
            }
        }

        return attributesXml;
    }
```

REPLACE WITH (74 lines; two lines shorter — each `int.Parse` line and the `if` under it become one line):

```csharp
    protected virtual async Task<string> ParseCustomCustomerAttributesAsync(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var customerAttributes = await _customerAttributeService.GetAllAttributesAsync();
        foreach (var attribute in customerAttributes)
        {
            var controlId = $"{NopCustomerServicesDefaults.CustomerAttributePrefix}{attribute.Id}";
            StringValues ctrlAttributes;

            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        if (int.TryParse(ctrlAttributes, out var selectedAttributeId) && selectedAttributeId > 0)
                            attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    var cblAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(cblAttributes))
                    {
                        foreach (var item in cblAttributes.ToString()
                                     .Split(_separator, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (int.TryParse(item, out var selectedAttributeId) && selectedAttributeId > 0)
                                attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    //load read-only (already server-side selected) values
                    var attributeValues = await _customerAttributeService.GetAttributeValuesAsync(attribute.Id);
                    foreach (var selectedAttributeId in attributeValues
                                 .Where(v => v.IsPreSelected)
                                 .Select(v => v.Id)
                                 .ToList())
                    {
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, selectedAttributeId.ToString());
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    ctrlAttributes = form[controlId];
                    if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                    {
                        var enteredText = ctrlAttributes.ToString().Trim();
                        attributesXml = _customerAttributeParser.AddAttribute(attributesXml,
                            attribute, enteredText);
                    }

                    break;
                case AttributeControlType.Datepicker:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                case AttributeControlType.FileUpload:
                //not supported customer attributes
                default:
                    break;
            }
        }

        return attributesXml;
    }
```

### PackNameCheckoutController.cs

#### 21. `ParseAndSaveCheckoutAttributesAsync` — REPLACE the whole method

File: `Plugins/Nop.Plugin.CW.Core/Controllers/PackNameCheckoutController.cs` — FIND lines 183–306 (124 lines):

```csharp
    protected async Task ParseAndSaveCheckoutAttributesAsync(IList<ShoppingCartItem> cart, IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(cart);

        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var excludeShippableAttributes = !await _shoppingCartService.ShoppingCartRequiresShippingAsync(cart);
        var store = await _storeContext.GetCurrentStoreAsync();
        var checkoutAttributes = await _checkoutAttributeService.GetAllAttributesAsync(_staticCacheManager, _storeMappingService, store.Id, excludeShippableAttributes);
        foreach (var attribute in checkoutAttributes)
        {
            var controlId = $"checkout_attribute_{attribute.Id}";
            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                    {
                        var ctrlAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                        {
                            var selectedAttributeId = int.Parse(ctrlAttributes);
                            if (selectedAttributeId > 0)
                                attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    {
                        var cblAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(cblAttributes))
                        {
                            foreach (var item in cblAttributes.ToString().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                var selectedAttributeId = int.Parse(item);
                                if (selectedAttributeId > 0)
                                    attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                        attribute, selectedAttributeId.ToString());
                            }
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    {
                        //load read-only (already server-side selected) values
                        var attributeValues = await _checkoutAttributeService.GetAttributeValuesAsync(attribute.Id);
                        foreach (var selectedAttributeId in attributeValues
                            .Where(v => v.IsPreSelected)
                            .Select(v => v.Id)
                            .ToList())
                        {
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                        attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    {
                        var ctrlAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                        {
                            var enteredText = ctrlAttributes.ToString().Trim();
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                attribute, enteredText);
                        }
                    }

                    break;
                case AttributeControlType.Datepicker:
                    {
                        var date = form[controlId + "_day"];
                        var month = form[controlId + "_month"];
                        var year = form[controlId + "_year"];
                        DateTime? selectedDate = null;
                        try
                        {
                            selectedDate = new DateTime(int.Parse(year), int.Parse(month), int.Parse(date));
                        }
                        catch
                        {
                            // ignored
                        }

                        if (selectedDate.HasValue)
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedDate.Value.ToString("D"));
                    }

                    break;
                case AttributeControlType.FileUpload:
                    {
                        _ = Guid.TryParse(form[controlId], out var downloadGuid);
                        var download = await _downloadService.GetDownloadByGuidAsync(downloadGuid);
                        if (download != null)
                        {
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                       attribute, download.DownloadGuid.ToString());
                        }
                    }

                    break;
                default:
                    break;
            }
        }

        //validate conditional attributes (if specified)
        foreach (var attribute in checkoutAttributes)
        {
            var conditionMet = await _checkoutAttributeParser.IsConditionMetAsync(attribute.ConditionAttributeXml, attributesXml);
            if (conditionMet.HasValue && !conditionMet.Value)
                attributesXml = _checkoutAttributeParser.RemoveAttribute(attributesXml, attribute.Id);
        }

        //save checkout attributes
        await _genericAttributeService.SaveAttributeAsync(await _workContext.GetCurrentCustomerAsync(), NopCustomerDefaults.CheckoutAttributes, attributesXml, store.Id);
    }
```

REPLACE WITH (122 lines; two lines shorter — each `int.Parse` line and the `if` under it become one line):

```csharp
    protected async Task ParseAndSaveCheckoutAttributesAsync(IList<ShoppingCartItem> cart, IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(cart);

        ArgumentNullException.ThrowIfNull(form);

        var attributesXml = string.Empty;
        var excludeShippableAttributes = !await _shoppingCartService.ShoppingCartRequiresShippingAsync(cart);
        var store = await _storeContext.GetCurrentStoreAsync();
        var checkoutAttributes = await _checkoutAttributeService.GetAllAttributesAsync(_staticCacheManager, _storeMappingService, store.Id, excludeShippableAttributes);
        foreach (var attribute in checkoutAttributes)
        {
            var controlId = $"checkout_attribute_{attribute.Id}";
            switch (attribute.AttributeControlType)
            {
                case AttributeControlType.DropdownList:
                case AttributeControlType.RadioList:
                case AttributeControlType.ColorSquares:
                case AttributeControlType.ImageSquares:
                    {
                        var ctrlAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                        {
                            if (int.TryParse(ctrlAttributes, out var selectedAttributeId) && selectedAttributeId > 0)
                                attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                    attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.Checkboxes:
                    {
                        var cblAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(cblAttributes))
                        {
                            foreach (var item in cblAttributes.ToString().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                if (int.TryParse(item, out var selectedAttributeId) && selectedAttributeId > 0)
                                    attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                        attribute, selectedAttributeId.ToString());
                            }
                        }
                    }

                    break;
                case AttributeControlType.ReadonlyCheckboxes:
                    {
                        //load read-only (already server-side selected) values
                        var attributeValues = await _checkoutAttributeService.GetAttributeValuesAsync(attribute.Id);
                        foreach (var selectedAttributeId in attributeValues
                            .Where(v => v.IsPreSelected)
                            .Select(v => v.Id)
                            .ToList())
                        {
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                        attribute, selectedAttributeId.ToString());
                        }
                    }

                    break;
                case AttributeControlType.TextBox:
                case AttributeControlType.MultilineTextbox:
                    {
                        var ctrlAttributes = form[controlId];
                        if (!StringValues.IsNullOrEmpty(ctrlAttributes))
                        {
                            var enteredText = ctrlAttributes.ToString().Trim();
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                attribute, enteredText);
                        }
                    }

                    break;
                case AttributeControlType.Datepicker:
                    {
                        var date = form[controlId + "_day"];
                        var month = form[controlId + "_month"];
                        var year = form[controlId + "_year"];
                        DateTime? selectedDate = null;
                        try
                        {
                            selectedDate = new DateTime(int.Parse(year), int.Parse(month), int.Parse(date));
                        }
                        catch
                        {
                            // ignored
                        }

                        if (selectedDate.HasValue)
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                attribute, selectedDate.Value.ToString("D"));
                    }

                    break;
                case AttributeControlType.FileUpload:
                    {
                        _ = Guid.TryParse(form[controlId], out var downloadGuid);
                        var download = await _downloadService.GetDownloadByGuidAsync(downloadGuid);
                        if (download != null)
                        {
                            attributesXml = _checkoutAttributeParser.AddAttribute(attributesXml,
                                       attribute, download.DownloadGuid.ToString());
                        }
                    }

                    break;
                default:
                    break;
            }
        }

        //validate conditional attributes (if specified)
        foreach (var attribute in checkoutAttributes)
        {
            var conditionMet = await _checkoutAttributeParser.IsConditionMetAsync(attribute.ConditionAttributeXml, attributesXml);
            if (conditionMet.HasValue && !conditionMet.Value)
                attributesXml = _checkoutAttributeParser.RemoveAttribute(attributesXml, attribute.Id);
        }

        //save checkout attributes
        await _genericAttributeService.SaveAttributeAsync(await _workContext.GetCurrentCustomerAsync(), NopCustomerDefaults.CheckoutAttributes, attributesXml, store.Id);
    }
```

### OrderReturnRequests/Default.cshtml

#### 22. `renderOrderReturnProduct` and `renderOrderReturnCustomer` — REPLACE the two render functions (with the line above them)

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/Components/OrderReturnRequests/Default.cshtml` — FIND lines 97–110 (14 lines):

```cshtml
            var editLabel = $('<span>').text($cfg.data('editLabel')).html();

            window.renderOrderReturnProduct = function (data, type, row) {
                if (!row.ProductId || row.ProductId <= 0)
                    return '<em class="text-muted">' + deletedLabel + '</em>';
                var html = '<a href="' + productEditBase + row.ProductId + '">' + data + '</a>';
                if (row.AttributeInfo)
                    html += '<div class="text-muted small mt-1">' + row.AttributeInfo + '</div>';
                return html;
            };

            window.renderOrderReturnCustomer = function (data, type, row) {
                return '<a href="' + customerEditBase + row.CustomerId + '">' + data + '</a>';
            };
```

REPLACE WITH (15 lines; one line longer — the `textRenderer` line after `editLabel`, and `data` becomes `textRenderer(data)` in both links):

```cshtml
            var editLabel = $('<span>').text($cfg.data('editLabel')).html();
            var textRenderer = $.fn.dataTable.render.text().display;

            window.renderOrderReturnProduct = function (data, type, row) {
                if (!row.ProductId || row.ProductId <= 0)
                    return '<em class="text-muted">' + deletedLabel + '</em>';
                var html = '<a href="' + productEditBase + row.ProductId + '">' + textRenderer(data) + '</a>';
                if (row.AttributeInfo)
                    html += '<div class="text-muted small mt-1">' + row.AttributeInfo + '</div>';
                return html;
            };

            window.renderOrderReturnCustomer = function (data, type, row) {
                return '<a href="' + customerEditBase + row.CustomerId + '">' + textRenderer(data) + '</a>';
            };
```

### MultiStore/CustomersWithNoPackNamePopup.cshtml

#### 23. `renderColumnCustomer` — REPLACE the whole function

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/CustomersWithNoPackNamePopup.cshtml` — FIND lines 98–101 (4 lines):

```cshtml
                                function renderColumnCustomer(data, type, row, meta) {
                                    var link = '@Url.Content("~/Admin/ExtendedCustomer/Edit/")' + row.Id;
                                    return `<a href="#" onclick="redirectAndClose('${link}'); return false;">${data}</a>`;
                                }
```

REPLACE WITH (5 lines; one line longer — the `textRenderer` line, and `${data}` becomes `${textRenderer(data)}`):

```cshtml
                                function renderColumnCustomer(data, type, row, meta) {
                                    var link = '@Url.Content("~/Admin/ExtendedCustomer/Edit/")' + row.Id;
                                    var textRenderer = $.fn.dataTable.render.text().display;
                                    return `<a href="#" onclick="redirectAndClose('${link}'); return false;">${textRenderer(data)}</a>`;
                                }
```

