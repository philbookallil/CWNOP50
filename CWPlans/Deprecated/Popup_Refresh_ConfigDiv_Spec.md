# CW admin popups — refresh the opener through data, not script

Written by Claude on 2026-12-03, for Eduardo to apply. Follows the nopCommerce 5.00.2 upgrade
(`CWPlans/Nop_5.00.2_Upgrade_Record.md` §3.1 B, "What the filter leaves open").

**Where:** every change is in CW's own plugin, `Plugins/Nop.Plugin.CW.Core` (its folder follows nop's plugin naming).
No nop file is touched (Cardinal Rule). Three new files, three entries in the plugin's `.csproj`, and 16 of the
plugin's own admin popup views under `Areas/Admin/Views/`. nop's own popups are left as they are.

**Is it needed for the upgrade?** No: the upgrade is the record's changes 1–23. This is the follow-up the record
recommends, closing what nop's new filter still lets through on CW's popups. Recommended; it does not overlap the
record's changes and applies before or after them.

## 1. Why

Sixteen CW.Core admin popups close themselves after a save and refresh the page that opened them with an inline script
built from the popup's own link:

```
try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
```

A value from the link written into a script runs as code in the administrator's session. nop 5.00.2's
`[ValidateQueryParams]` (the upgrade record's changes 4–19) only requires one run of `[a-zA-Z0-9-_]` in the value, so
two attacks still pass it:

- `btnId=$;alert();$` on any of the eleven `forms[…].@btnId` popups calls a global function of the page.
- `customerNameInput=x\` on *Associate customer* (`AssociateCustomerToPackNamePopup`) swallows the closing quote, and
  the selected customer's first and last name, which any storefront registrant chooses, runs as script.

CW owns these views, so the values stop going into script at all.

## 2. Design

One partial, one model, one script; every popup renders the partial instead of its own script.

| Piece | What it does |
|---|---|
| `Areas/Admin/Models/Common/PopupRefreshModel.cs` | What the popup does to its opener: click a button found by form and name (`FormId`, `ButtonName`) or by id (`ButtonId`); show a name (`NameElementId`, `Name`); set a field and raise its change event (`ValueElementId`, `Value`) |
| `Areas/Admin/Views/Shared/_PopupRefresh.cshtml` | Renders the model as `data-` attributes on a hidden `.cw-popup-refresh` div and registers the script (`AddScriptParts`, footer) |
| `Content/Admin/Common/admin.popup.refresh.js` | Reads the div and acts. The values are only ever used to look an element up (`forms.namedItem`, `elements.namedItem`, `getElementById`), and only what a popup refreshes is touched: a hidden `<button>` is clicked, a hidden `<input>` is set (through the opener's jQuery, so its change handlers run), an element shows the name with `textContent`. An unknown id does nothing and nothing is run. Then `window.close()`, as before |

Each popup view keeps its `@if (ViewBag.RefreshPage == true)` and replaces the `<script>` inside it with a model and
the partial:

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

Razor encodes an attribute value and the browser decodes it, so the script gets the text exactly as the link carried
it, quotes and backslashes included, as a string it never evaluates.

**Behaviour is unchanged for every link CW builds.** `forms['f'].btnId` found a form control by id or name;
`forms.namedItem(f).elements.namedItem(btnId)` finds the same one, and every refresh target CW opens a popup from is a
`<button style="display: none">` (checked on all fifteen). `getElementById` is what the id popups called.
*Associate customer* set `innerHTML` to the Razor-encoded name, which showed the name as text; `textContent` with the
decoded name shows the same. It set the field with `opener.$('#id').val(…).trigger('change')`; the script does the
same through `opener.jQuery(element)`, without building a selector from the link.

**Changed from the upgrade record's sketch:** the record proposed `opener.document.forms[cfg.formId][cfg.btnId].click()`.
Indexing a form with a string from the link reaches its properties as well as its controls (`btnId=submit` would find
the form's `submit` method, `btnId=action` its URL). `elements.namedItem` returns controls only, and the script clicks only an element
that is a hidden button. A visible control (a delete button, say) is left alone: the old script could only reach a
control whose name was a JavaScript identifier, while `namedItem` and `getElementById` take any string, so the
narrowing keeps the new script from reaching more than the old one did.

**Why a script file and not a script in the partial.** `CLAUDE.md` §9.8 rules out an inline `<script>` in a partial,
and §9.14 says values reach a script through a config div. The file is CW's own admin script, so it goes in
`Content/Admin/Common/` with its two `.csproj` entries (changes 5–6); the partial needs its entry too (change 4). The
script uses `var` only (§9.11).

`[ValidateQueryParams]` stays on the popup actions as a second layer.

**The popup now renders in full before it closes.** The old script closed the window from the top of the body; the
footer script runs after the page and its own scripts. *Associate customer* draws its customer grid on the save
response too, so the grid's list request may go out before the window closes. It only reads.

## 3. Scope

| In | Out |
|---|---|
| The 16 CW.Core views that hold `@if (ViewBag.RefreshPage == true)`: eleven that click a button by form and name, four by id (`CustomerPackNameCreatePopup`, the two subsidy top-up popups, the variation popup), and *Associate customer* | `CustomersWithNoPackNamePopup`: its script writes `Url.Content(...)` and the row's id, no link value; it got `textRenderer` in the upgrade record (change 23) |
| | nop's own popups (Cardinal Rule). They keep the residue the filter leaves; worth reporting upstream with the null-token note of the upgrade record §3.3 |
| | The popups' POST actions and `asp-route-btnId` / `asp-route-formId` on their forms: tag-helper attributes, encoded, and needed to carry the values through the save |

No other CW view writes a query or ViewBag value into a script (checked in every CW-owned plugin and `CW.Standard`;
the new test keeps it so). No dead code is left behind: each old script is replaced whole.

The 5.00.2 record's changes and this spec touch different lines and apply in either order.

## 4. Before running the site

- **Empty `Presentation\Nop.Web\wwwroot\bundles`** (`CLAUDE.md` §9.11): a new admin script is bundled into the
  popups' footer bundle.
- Build the solution: the two new `.csproj` entries copy the script and the partial to `Plugins/CW.Core/`.
- No `plugin.json` bump: no resource, setting or migration.

## 5. Unit tests

New `Tests/CW.Tests/Core/Views/PopupRefreshViewsTests.cs` (19 cases). They read the views and the `.csproj` from the
repository, as `CwFontCatalogueTests` reads the theme's files:

- `NoCWViewWritesAQueryOrViewBagValueIntoAScript`: no `Request.Query` and no `ViewBag.` inside any `<script>` of a
  CW-owned plugin or of `CW.Standard`. This replaces the hand-written table the 5.00.2 review criticised: a new view
  that writes a link value into script fails it whatever its parameters are called.
- `TheCWCoreAdminAreaHasRefreshingPopups` (16) and `APopupRefreshesItsOpenerThroughTheSharedPartial` (one per popup):
  each renders `_PopupRefresh.cshtml` and has no `window.opener` of its own.
- `EveryViewScriptAndStylesheetOfCWCoreIsCopiedToTheOutput`: every `.cshtml`, `.js` and `.css` under `Areas`,
  `Views`, `Content` and `lib` has a `.csproj` entry with `CopyToOutputDirectory` (§9.8: a missing entry is a silent
  404). It passes today and catches a missing entry for the two new files.

Against the code as it stands, 17 fail (the scan and the 16 popups).

The scan checks `Request.Query`, `Request.Form`, `Request.RouteValues`, `ViewBag.`, `ViewData[` and `TempData[` in
every `<script>` body. It does not follow a local copy (`@{ var b = Context.Request.Query["x"]; }` then `@b` in a
script) or an `on…=` attribute; those still need a reader.

`AdminPopupQueryParamsTests` from the upgrade record stays: it checks the second layer. Its summary, test name and
messages now say the parameters are handed to the opener, not written into script (done in the test project).

## 6. Verification done

- **Applied** on a scratch copy of the repository (with the 5.00.2 record's changes 1–23 already on it), by script,
  in the order below: every FIND matched at its stated lines, BOM and CRLF kept.
- **Build:** CW.Core builds with 0 errors; `admin.popup.refresh.js` and `_PopupRefresh.cshtml` reach
  `Presentation/Nop.Web/Plugins/CW.Core/`.
- **Razor views:** the 16 changed views, the partial and the admin `_ViewImports.cshtml` compiled with the Razor SDK
  against the built Nop.Web and CW.Core: 0 errors. A deliberate error in one view (an unknown model property) was
  reported, so the check compiles for real.
- **Unit tests:** 1,749 of 1,749 pass on the copy (1,708 + the record's 22 + these 19).
- **Independent review** (a sub-agent that had not seen the spec written): no blocking defect. Folded in: the script
  clicks only a hidden button and sets only a hidden input; T4's expected result; the partial's comment on null values
  (Razor writes `data-` attributes as text, so a null renders as `data-form-id=""`, confirmed in the generated code);
  the wider scan and clearer test output; the popup filter test's wording; the note that the popup renders before it
  closes.
- **Registration and cycle checks:** nothing is registered; no service, constructor or route changes.

## 7. Dev-site test plan

Side effects: each popup saves a real row on dev data (an address, a manager, an assignment, a top-up, a variation,
a reason or action, a linked action). Run after the 5.00.2 record's changes, with the bundles emptied.

| # | Test | Expected |
|---|---|---|
| T1 | From its panel, open and save each popup: branch address (Manage Store › branch › Addresses); packname address (branch packname, and Packnames tab); cost-centre address (branch and cost-centre tabs); list managers (packname list › Managers); department managers; *Create packname for customer* (customer page › PackName); subsidy packnames and subsidy product groups (subsidy › tabs); product-group products; subsidy top-up, product-group top-up and variation (customer page › Subsidies, and subsidy › packnames); return reason and return action create (Exchanges config); linked actions (return reason rules) | Each saves, closes and the panel or grid behind it reloads, as before |
| T2 | *Associate customer* from a packname (branch page and Packnames tab): pick a customer whose name has an apostrophe or `&` | The name shows as typed beside the field; the hidden id is set and the customer-dependent fields switch on (change event) |
| T3 | As T2 with a customer whose first name is `);alert(1)//` (Eduardo registers it) | The name shows as typed; no alert |
| T4 | Open `/Admin/MultiStore/AssociateCustomerToPackNamePopup?branchId=<id>&customerIdInput=packname-customer-field&customerNameInput=x%5C` from the packname page's own window (`window.open` from the console), pick the T3 customer | No alert; the popup closes; no name is shown (no element `x\`), the hidden id is set and the customer fields switch on |
| T5 | Open `/Admin/MultiStore/ManagerAddPopup?packNameListId=<id>&formId=pnlist-detail-form&btnId=%24%3Balert()%3B%24` the same way and save a manager | The manager is saved, no alert, the popup closes; the grid does not refresh (no button of that name) |
| T6 | Browser console on a popup after its save; view the save response's source | No error from `admin.popup.refresh.js`; the script loads (Network: 200); the div carries the values, the unused ones as empty attributes |

## 8. After the changes land

On Eduardo's word, Claude adds to `CLAUDE.md` §9.14 a paragraph: "A CW admin popup refreshes the page that opened it
through `Areas/Admin/Views/Shared/_PopupRefresh.cshtml` (`PopupRefreshModel`); no popup writes a query or ViewBag value
into a script (`PopupRefreshViewsTests`)." The upgrade record's §8 item is closed then, and this spec is retired to
`CWPlans/Deprecated/` with what survives folded into the record.

## 9. Changes

One list, in apply order. No change depends on another except that the views (7–22) need the model (1) to compile and
the partial (2) to render, and the partial needs the script (3) and its entries (4–6) to be served. Changes in the
`.csproj` are listed **bottom to top**, so each line number holds when it is reached.

Labels: **ADD a new file** — create the file with the text given (UTF-8; Visual Studio's default BOM is fine);
**INSERT** — the REPLACE block is the FIND block with lines added; **REPLACE the refresh script** — the `<script>`
block inside `@if (ViewBag.RefreshPage == true) { … }` is replaced, the `@if` and its braces stay.

### New files

#### 1. `PopupRefreshModel` — ADD a new file (50 lines)

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Common/PopupRefreshModel.cs`

```csharp
using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Areas.Admin.Models.Common;

/// <summary>
/// What a CW admin popup does to the page that opened it once its save has succeeded
/// (<c>Areas/Admin/Views/Shared/_PopupRefresh.cshtml</c>). The ids and names come from the link that opened the popup,
/// so the page hands them to its script as data and never writes them into it
/// </summary>
public partial record PopupRefreshModel : BaseNopModel
{
    #region Properties

    /// <summary>
    /// The id or name of the opener's form that holds the button to click (<see cref="ButtonName"/>)
    /// </summary>
    public string FormId { get; set; }

    /// <summary>
    /// The id or name, inside <see cref="FormId"/>, of the button that refreshes the opener
    /// </summary>
    public string ButtonName { get; set; }

    /// <summary>
    /// The id of the opener's button that refreshes it, when the popup is not given a form
    /// </summary>
    public string ButtonId { get; set; }

    /// <summary>
    /// The id of the opener's element that shows <see cref="Name"/>
    /// </summary>
    public string NameElementId { get; set; }

    /// <summary>
    /// The text the opener shows in <see cref="NameElementId"/>
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The id of the opener's field that takes <see cref="Value"/>; its change event is raised
    /// </summary>
    public string ValueElementId { get; set; }

    /// <summary>
    /// The value put in <see cref="ValueElementId"/>
    /// </summary>
    public string Value { get; set; }

    #endregion
}
```

#### 2. `_PopupRefresh.cshtml` — ADD a new file (18 lines)

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml`

```cshtml
@model PopupRefreshModel

@*Closes a CW admin popup once its save has succeeded and refreshes the page that opened it. The ids and names come
  from the link that opened the popup: they reach admin.popup.refresh.js as data attributes and are never written into
  a script. A null value renders as an empty attribute, which the script treats as absent*@
@{
    NopHtml.AddScriptParts(ResourceLocation.Footer, "~/Plugins/CW.Core/Content/Admin/Common/admin.popup.refresh.js");
}

<div class="cw-popup-refresh"
     data-form-id="@Model.FormId"
     data-button-name="@Model.ButtonName"
     data-button-id="@Model.ButtonId"
     data-name-element-id="@Model.NameElementId"
     data-name="@Model.Name"
     data-value-element-id="@Model.ValueElementId"
     data-value="@Model.Value"
     style="display: none;"></div>
```

#### 3. `admin.popup.refresh.js` — ADD a new file (51 lines)

File: `Plugins/Nop.Plugin.CW.Core/Content/Admin/Common/admin.popup.refresh.js`

```javascript
//Closes a CW admin popup once its save has succeeded and refreshes the page that opened it, as the popup's
//.cw-popup-refresh div says (Areas/Admin/Views/Shared/_PopupRefresh.cshtml). The ids and names on the div come from
//the link that opened the popup, so they are only ever used to look an element up, and only the kind of element a
//popup refreshes is touched: a hidden button is clicked, a hidden field is set, an element shows a name as text.
//Nothing on the div is run as script.
(function () {
    var config = document.querySelector('.cw-popup-refresh');
    if (!config)
        return;

    var settings = config.dataset;
    var opener = window.opener;

    try {
        if (opener && !opener.closed) {
            var openerDocument = opener.document;

            //the name is text: textContent, never innerHTML, as the attribute arrives decoded
            if (settings.nameElementId) {
                var nameElement = openerDocument.getElementById(settings.nameElementId);
                if (nameElement)
                    nameElement.textContent = settings.name || '';
            }

            //through the opener's jQuery, so the handlers it bound to the field's change event run
            if (settings.valueElementId) {
                var valueElement = openerDocument.getElementById(settings.valueElementId);
                if (valueElement && valueElement.tagName === 'INPUT' && valueElement.type === 'hidden')
                    opener.jQuery(valueElement).val(settings.value || '').trigger('change');
            }

            var button = null;
            if (settings.formId) {
                var form = openerDocument.forms.namedItem(settings.formId);
                if (form && settings.buttonName)
                    button = form.elements.namedItem(settings.buttonName);
            }
            else if (settings.buttonId)
                button = openerDocument.getElementById(settings.buttonId);

            //every page that opens a popup refreshes through a hidden button; a list (several controls of one name)
            //or a visible control is left alone
            if (button && button.tagName === 'BUTTON' && opener.getComputedStyle(button).display === 'none')
                button.click();
        }
    }
    catch (e) {
    }

    window.close();
})();
```

### Nop.Plugin.CW.Core.csproj (three changes, bottom to top)

#### 4. The partial is copied to the output — INSERT an entry after `_ApprovalRule.cshtml`

File: `Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj` — FIND lines 309–311 (3 lines):

```xml
    <None Update="Areas\Admin\Views\Shared\_ApprovalRule.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

REPLACE WITH (6 lines; the FIND, then the three lines of the new entry):

```xml
    <None Update="Areas\Admin\Views\Shared\_ApprovalRule.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
    <None Update="Areas\Admin\Views\Shared\_PopupRefresh.cshtml">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
```

#### 5. The script is copied to the output — INSERT an entry after `admin.order.approval.js`

File: `Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj` — FIND lines 47–49 (3 lines):

```xml
    <Content Include="Content\Admin\Approvals\admin.order.approval.js">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </Content>
```

REPLACE WITH (6 lines; the FIND, then the three lines of the new entry):

```xml
    <Content Include="Content\Admin\Approvals\admin.order.approval.js">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </Content>
    <Content Include="Content\Admin\Common\admin.popup.refresh.js">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </Content>
```

#### 6. The script is not also a None item — INSERT a line after `admin.order.approval.js`

File: `Plugins/Nop.Plugin.CW.Core/Nop.Plugin.CW.Core.csproj` — FIND line 27 (1 line):

```xml
    <None Remove="Content\Admin\Approvals\admin.order.approval.js" />
```

REPLACE WITH (2 lines; the FIND, then the new line):

```xml
    <None Remove="Content\Admin\Approvals\admin.order.approval.js" />
    <None Remove="Content\Admin\Common\admin.popup.refresh.js" />
```

### The popup views

#### 7. `Exchanges/AddLinkedActionsPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Exchanges/AddLinkedActionsPopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener. document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 8. `MultiStore/AssociateCustomerToPackNamePopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/AssociateCustomerToPackNamePopup.cshtml` — FIND lines 12–19 (8 lines):

```cshtml
    <script>
        try {
            window.opener.document.getElementById('@(Context.Request.Query["customerNameInput"])').innerHTML = '@(ViewBag.customerName)';
            window.opener.$('#@(Context.Request.Query["customerIdInput"])').val('@(ViewBag.customerId)').trigger('change');
        }
        catch (e) { }
        window.close();
    </script>
```

REPLACE WITH (8 lines; the customer's name and id go to the partial as data):

```cshtml
    var refresh = new PopupRefreshModel
    {
        NameElementId = Context.Request.Query["customerNameInput"],
        Name = (string)ViewBag.customerName,
        ValueElementId = Context.Request.Query["customerIdInput"],
        Value = ViewBag.customerId.ToString()
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 9. `MultiStore/BranchAddressPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/BranchAddressPopup.cshtml` — FIND lines 14–18 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 10. `MultiStore/CostCenterAddressPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/CostCenterAddressPopup.cshtml` — FIND lines 14–18 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 11. `MultiStore/CustomerPackNameCreatePopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/CustomerPackNameCreatePopup.cshtml` — FIND lines 15–19 (5 lines):

```cshtml
    <script>
        try { window.opener.document.getElementById('@(Context.Request.Query["btnId"])').click(); }
        catch (e) { }
        window.close();
    </script>
```

REPLACE WITH (2 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel { ButtonId = Context.Request.Query["btnId"] };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 12. `MultiStore/DepartmentManagerAddPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/DepartmentManagerAddPopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 13. `MultiStore/ManagerAddPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/ManagerAddPopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 14. `MultiStore/PackNameAddressPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/PackNameAddressPopup.cshtml` — FIND lines 14–18 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 15. `ReturnRequest/_CreateOrUpdateReturnRequestAction.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/_CreateOrUpdateReturnRequestAction.cshtml` — FIND lines 8–12 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 16. `ReturnRequest/_CreateOrUpdateReturnRequestReason.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/_CreateOrUpdateReturnRequestReason.cshtml` — FIND lines 8–12 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 17. `Subsidy/ProductGroupProductPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/ProductGroupProductPopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 18. `Subsidy/ProductGroupTopupEditPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/ProductGroupTopupEditPopup.cshtml` — FIND lines 30–34 (5 lines):

```cshtml
            <script>
                try { window.opener.document.getElementById('@(Context.Request.Query["btnRefreshId"])').click(); }
                catch (e) { }
                window.close();
            </script>
```

REPLACE WITH (2 lines; the script becomes the shared refresh partial):

```cshtml
            var refresh = new PopupRefreshModel { ButtonId = Context.Request.Query["btnRefreshId"] };
            @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 19. `Subsidy/SubsidyPackNamePopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/SubsidyPackNamePopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 20. `Subsidy/SubsidyProductGroupPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/SubsidyProductGroupPopup.cshtml` — FIND lines 12–16 (5 lines):

```cshtml
    <script>
        try {window.opener.document.forms['@(Context.Request.Query["formId"])'].@(Context.Request.Query["btnId"]).click();}
        catch (e){}
        window.close();
    </script>
```

REPLACE WITH (6 lines; the script becomes the shared refresh partial):

```cshtml
    var refresh = new PopupRefreshModel
    {
        FormId = Context.Request.Query["formId"],
        ButtonName = Context.Request.Query["btnId"]
    };
    @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 21. `Subsidy/SubsidyTopupEditPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/SubsidyTopupEditPopup.cshtml` — FIND lines 29–33 (5 lines):

```cshtml
            <script>
                try { window.opener.document.getElementById('@(Context.Request.Query["btnRefreshId"])').click(); }
                catch (e) { }
                window.close();
            </script>
```

REPLACE WITH (2 lines; the script becomes the shared refresh partial):

```cshtml
            var refresh = new PopupRefreshModel { ButtonId = Context.Request.Query["btnRefreshId"] };
            @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

#### 22. `Subsidy/SubsidyVariationEditPopup.cshtml` — REPLACE the refresh script

File: `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/Subsidy/SubsidyVariationEditPopup.cshtml` — FIND lines 30–34 (5 lines):

```cshtml
            <script>
                try { window.opener.document.getElementById('@(Context.Request.Query["btnRefreshId"])').click(); }
                catch (e) { }
                window.close();
            </script>
```

REPLACE WITH (2 lines; the script becomes the shared refresh partial):

```cshtml
            var refresh = new PopupRefreshModel { ButtonId = Context.Request.Query["btnRefreshId"] };
            @await Html.PartialAsync("~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml", refresh)
```

