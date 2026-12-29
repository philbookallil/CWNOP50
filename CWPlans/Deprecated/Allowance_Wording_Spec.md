# "Allowance" instead of "Subsidy", per store — CW.Core spec

**Date:** 2026-12-28. **Tier 2.** **Status:** approved and applied 2026-12-28; the dev-site run passed 2026-12-29 (§6), the Dashboard not opened. **Version:** CW.Core
`2026_12_28_DATA_0.13` (it installs eight texts). The Odoo plugin stays at `2026_12_23_DATA_2.6`: one change, nothing to install.

**Asked by:** the manager, 2026-12-28. Evolution Safety knows it as the *allowance* and should see that word everywhere, the admin area
included. TIG should see *subsidy* everywhere. In the admin area the store is the one of the address it is opened on. Eduardo chose
the way in §2 the same day: change the word when a text is shown, and leave the page addresses as they are.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH** (replace exactly the FIND lines, whole lines, at the line
numbers given) or **ADD FILE**. The change numbers are the apply order. Inside a file the blocks go bottom to top, so none moves the
lines of the next. Build once, after change 33: the changes before it do not all build on their own. Every file keeps the line endings
it has.

---

## 1. What changes

A new setting, **Word for subsidies**, in the *Subsidy* card of *Manage Store › Store Settings* and of *CW Admin › Default settings*. It
has two values, *Subsidy* and *Allowance*. A store that does not choose reads *Subsidy*, so **nothing changes for TIG**.

| | Today | A store set to *Allowance* |
|---|---|---|
| Shop: menus, pages, the bar, cart, checkout, messages | Subsidy | Allowance |
| Admin area opened at that store's address: menus, labels, hints, messages | Subsidy | Allowance |
| Admin area opened at another store's address | Subsidy | That other store's word |
| E-mails about an order or a return, and the invoice PDF | Subsidy | Allowance, **wherever they are sent from**: they follow the store of the order |
| The welcome and expiry e-mails | Subsidy | Allowance: they follow the store of the customer |
| The note on the Odoo sales order | "Subsidy paid 120.00 of the goods" | "Allowance paid …": it follows the store of the order |
| The packname Excel template | "Subsidy 1", … | "Allowance 1", … A file with either word is read |
| "a subsidy", "subsidies", "SUBSIDY" | | "an allowance", "allowances", "ALLOWANCE" |

---

## 2. How it works

### 2.1 The word changes when a text is read

The texts stay in the database once, with the word *subsidy*. nop reads every text it shows through one method of its localization
service. CW.Core replaces that service and changes the word there, for the store the text is read for. A text without the word is
passed on at once.

- **A page** uses the store of its address. nop already finds it from the host, in the admin area too.
- **An e-mail or an invoice** says which store it is for (`SubsidyWordingScope`), because an administrator may send it from another
  store's address, and a scheduled task has no address at all.
- **An e-mail template** changes only while an e-mail is prepared. The page that edits templates shows and saves the stored text.
- The change skips what is not a text for people: codes such as `%Subsidy.DaysLeft%`, HTML tags, web addresses, and names the word is
  only a part of.

The setting works at once, with no restart. It does not depend on the *Subsidy* switch: with subsidies off, the admin area still has
the word on its settings pages.

### 2.2 Wider than you asked

These had the word outside the language resources, so the method above did not reach them:

1. **The payment method of an order that subsidy paid for in full.** nop shows the system name kept on the order, "Subsidy". The order
   pages, the e-mails and the invoice now show a text for it (changes 11–15). The order itself still keeps "Subsidy".
2. **Four fixed English texts of the admin return page** become language resources with the same words (changes 25, 26 and 29).
3. **The names of the activity types** ("Edit a subsidy") on the activity log pages and on the customer page (changes 8 and 10).
4. **The packname import reads both words** (changes 20 and 21), so a template downloaded before the setting changed still works. A file
   with both "Subsidy 1" and "Allowance 1" is refused as a column given twice.
5. **Two fixed error messages** a person can see when two operations use the same credit at once, and one about a damaged return order,
   are reworded without the word (changes 31 and 32).
6. **The note the Odoo plugin writes on a sales order** (change 33). It is outside nop, but the manager asked for "everywhere" and staff
   read it. Notes already in Odoo keep their word.

---

## 3. Other ways considered

| Way | Why not |
|---|---|
| A second language, "English (Evolution)" | nop keeps texts per language, so it would work with no code. But every one of nop's several thousand texts would exist twice and be kept in step for ever, and an administrator's language belongs to the person, not to the address |
| A second text beside each of the 127 | Exact control of each sentence. But a text added later, or changed by you on the *Languages* page, would show the wrong word until somebody writes its pair |

---

## 4. What keeps the word "subsidy", and limits

**Stays as it is, in every store:**

- **What staff typed:** the name and description of a subsidy, a product group or a page. "Winter Subsidy 2026" keeps its name.
- **nop's own e-mail templates**, if somebody typed the word into one. The codes inside them do change.
- **The pages that edit texts:** *Languages*, and the subject and body on *Message templates*, show the stored text. nop's *Send test
  e-mail* button sends it as stored too.
- **Page addresses** (`/SubsidyCatalog`, `/customer/subsidies`), as decided.
- **What is already written:** the comment of an activity log entry, an e-mail already in the queue.
- Codes and technical names: system names, the scheduled task, the system log, nop's raw order export, the file name of a Dashboard
  report, and the Dashboard's description on the *Local plugins* page.
- The code and our documents. The "subsidy, never allowance" rule of `CLAUDE.md` §7 stays, with this setting as its one exception.
  When the changes are applied I update `CLAUDE.md` with it (§3.2, §7, §13.1, §13.4 and §15.3), and the note's wording in the Odoo
  reference.

**Limits:**

- Only the English word changes. A text in another language is not touched.
- **An administrator reads the word of the address, not of the record.** At TIG's address, an order of Evolution Safety shows
  "Subsidy". That is what the manager described.
- **The activity log is shared.** An entry is written in the word of the address it was made at, so TIG's administrators can read "Edited
  an allowance" on an entry made at Evolution's address, and the other way round.
- **Each store needs its own address in** *Configuration › Stores › Hosts*, **written exactly as people open it**, with and without
  `www`. nop gives an address it does not find there to the first store, which would then show the first store's word.

---

## 5. The changes

### Change 1: The two words

**File:** `Plugins/Nop.Plugin.CW.Core/Domain/Settings/SubsidyWording.cs`
**Depends on:** nothing.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
namespace Nop.Plugin.CW.Core.Domain.Settings;

/// <summary>
/// The word a store reads for what its employees are given to spend. The code, the settings and the stored texts always
/// say subsidy; the word is changed when a text is shown.
/// </summary>
public enum SubsidyWording
{
    /// <summary>Subsidy, as the texts are written</summary>
    Subsidy = 0,

    /// <summary>Allowance</summary>
    Allowance = 1
}
```

### Change 2: The setting, per store

**File:** `Plugins/Nop.Plugin.CW.Core/Domain/Settings/MultiStoreSettings.cs`
**Depends on:** change 1.

**FIND** (lines 135–137)

```csharp
    public bool SubsidyEnable { get; set; }

    #endregion
```

**REPLACE WITH**

```csharp
    public bool SubsidyEnable { get; set; }

    /// <summary>
    /// The word the store reads for its subsidies (a SubsidyWording value). In the admin area it is the store of the
    /// address staff use, whether that store has subsidies on or not
    /// </summary>
    public int SubsidyWordingId { get; set; }

    #endregion
```

### Change 3: Change the word in a text

**File:** `Plugins/Nop.Plugin.CW.Core/Helpers/SubsidyWordingHelper.cs`
**Depends on:** change 1.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using System.Text.RegularExpressions;
using Nop.Plugin.CW.Core.Domain.Settings;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// Changes the word subsidy in a text into the word a store uses
/// </summary>
public static class SubsidyWordingHelper
{
    /// <summary>
    /// What is looked at in a text: message codes (%Subsidy.DaysLeft%), HTML tags and web addresses, which are left as
    /// they are, and the word itself with the "a" or "an" before it. A name the word is only a part of (SubsidyCatalog,
    /// subsidy@example.com, /customer/subsidies) is not the word.
    /// </summary>
    private static readonly Regex _pattern = new(
        @"%[a-z][\w.()]*%|</?[a-z][^>]*>|https?://\S+|(?:\b(?<article>an?)(?<space>\s+))?(?<![\w/@.])(?<word>subsid(?:y|ies))(?![\w@]|\.\w)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// The text with the store's word: singular and plural, with the case it was written in, and "a subsidy" as
    /// "an allowance"
    /// </summary>
    /// <param name="text">The text, as it is stored</param>
    /// <param name="wording">The store's word</param>
    /// <returns>The text; the same one when nothing in it changes</returns>
    public static string Apply(string text, SubsidyWording wording)
    {
        if (wording != SubsidyWording.Allowance || !Mentions(text))
            return text;

        return _pattern.Replace(text, match =>
        {
            var word = match.Groups["word"];
            if (!word.Success)
                return match.Value;

            var allowance = word.Value.EndsWith("ies", StringComparison.OrdinalIgnoreCase) ? "allowances" : "allowance";

            if (word.Value.All(char.IsUpper))
                allowance = allowance.ToUpperInvariant();
            else if (char.IsUpper(word.Value[0]))
                allowance = char.ToUpperInvariant(allowance[0]) + allowance[1..];

            var article = match.Groups["article"];
            if (!article.Success)
                return allowance;

            return $"{(char.IsUpper(article.Value[0]) ? "An" : "an")}{match.Groups["space"].Value}{allowance}";
        });
    }

    /// <summary>
    /// Whether the text may hold the word. A quick look, so that the many texts without it cost nothing more.
    /// </summary>
    /// <param name="text">The text</param>
    public static bool Mentions(string text)
    {
        return text?.Contains("subsid", StringComparison.OrdinalIgnoreCase) == true;
    }
}
```

### Change 4: Which store a text is for

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Localization/SubsidyWordingScope.cs`
**Depends on:** nothing.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Marks the window in which a text is prepared for a customer of a store, whichever address the site is open on.
/// </summary>
/// <remarks>
/// <para>
/// A page uses the word of the store it is opened on. An e-mail or an invoice cannot: staff may print or send it from
/// another store's address, and a scheduled task runs on the first store's. Inside this window the word is the one of the
/// store the text is for.
/// </para>
/// <para>
/// <b>Begin it in the method whose callees must see it</b>, always with a <c>using</c>. An async method runs on a copy of
/// the caller's context, so a window opened inside an awaited helper is undone when that helper returns.
/// </para>
/// </remarks>
public static class SubsidyWordingScope
{
    private static readonly AsyncLocal<int?> _currentStoreId = new();

    /// <summary>
    /// The store the text is prepared for, or null outside the window
    /// </summary>
    public static int? CurrentStoreId => _currentStoreId.Value;

    /// <summary>
    /// Opens the window for one store
    /// </summary>
    /// <param name="storeId">The store the text is prepared for</param>
    /// <returns>The window; dispose it to close it</returns>
    public static IDisposable Begin(int storeId)
    {
        var previous = _currentStoreId.Value;
        _currentStoreId.Value = storeId;

        return new Scope(previous);
    }

    private sealed class Scope : IDisposable
    {
        private readonly int? _previous;

        public Scope(int? previous)
        {
            _previous = previous;
        }

        //restores rather than clears: the order codes of an e-mail open their own window inside the e-mail's
        public void Dispose()
        {
            _currentStoreId.Value = _previous;
        }
    }
}
```

### Change 5: The service: its interface

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Localization/ISubsidyWordingService.cs`
**Depends on:** change 4 (named in a comment).

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Shows texts with the word a store uses for its subsidies
/// </summary>
/// <remarks>
/// Language resources need no call: <see cref="LocalizationOverrideService"/> does it for every one of them. This is for
/// the texts that are not resources, such as the headings of the import template.
/// </remarks>
public interface ISubsidyWordingService
{
    /// <summary>
    /// The text with the store's word: the store of the open <see cref="SubsidyWordingScope"/>, otherwise the store of the
    /// address the site is open on, in the admin area too
    /// </summary>
    /// <param name="text">The text, as it is stored</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the text to show</returns>
    Task<string> ApplyAsync(string text);
}
```

### Change 6: The service

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Localization/SubsidyWordingService.cs`
**Depends on:** changes 2, 3, 4 and 5.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using Nop.Core;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Configuration;

namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Shows texts with the word a store uses for its subsidies
/// </summary>
/// <remarks>
/// nop's localization service depends on this one, so it must not ask for a service that reads language resources.
/// </remarks>
public class SubsidyWordingService : ISubsidyWordingService
{
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;

    #endregion

    #region Ctor

    public SubsidyWordingService(ISettingService settingService,
        IStoreContext storeContext)
    {
        _settingService = settingService;
        _storeContext = storeContext;
    }

    #endregion

    #region Methods

    public virtual async Task<string> ApplyAsync(string text)
    {
        if (!SubsidyWordingHelper.Mentions(text))
            return text;

        var storeId = SubsidyWordingScope.CurrentStoreId ?? (await _storeContext.GetCurrentStoreAsync()).Id;

        //the one value, not the whole settings class: a page asks for it once for every text that has the word
        var wordingId = await _settingService.GetSettingByKeyAsync(
            $"{nameof(MultiStoreSettings)}.{nameof(MultiStoreSettings.SubsidyWordingId)}",
            (int)SubsidyWording.Subsidy, storeId, loadSharedValueIfNotFound: true);

        return SubsidyWordingHelper.Apply(text, (SubsidyWording)wordingId);
    }

    #endregion
}
```

### Change 7: Every text nop reads

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Localization/LocalizationOverrideService.cs`
**Depends on:** changes 4 and 5.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using System.Linq.Expressions;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Messages;
using Nop.Data;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// nop's texts, with the word each store uses for its subsidies
/// </summary>
/// <remarks>
/// The word is changed when a text is read, never in the database: the pages that edit language resources and message
/// templates show and save the text as it is stored.
/// </remarks>
public class LocalizationOverrideService : LocalizationService
{
    #region Fields

    protected readonly ISubsidyWordingService _subsidyWordingService;

    #endregion

    #region Ctor

    public LocalizationOverrideService(ILanguageService languageService,
        ILocalizedEntityService localizedEntityService,
        ILogger logger,
        IRepository<LocaleStringResource> lsrRepository,
        ISettingService settingService,
        IStaticCacheManager staticCacheManager,
        IWorkContext workContext,
        LocalizationSettings localizationSettings,
        ISubsidyWordingService subsidyWordingService) : base(languageService,
            localizedEntityService,
            logger,
            lsrRepository,
            settingService,
            staticCacheManager,
            workContext,
            localizationSettings)
    {
        _subsidyWordingService = subsidyWordingService;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets a language resource with the store's word. Every other way nop reads a resource to show it ends here.
    /// </summary>
    /// <param name="resourceKey">Resource key</param>
    /// <param name="languageId">Language identifier</param>
    /// <param name="logIfNotFound">Whether to log a warning when the resource is not found</param>
    /// <param name="defaultValue">Default value</param>
    /// <param name="returnEmptyIfNotFound">Whether to return an empty text when the resource is not found and there is no default value</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the text to show</returns>
    public override async Task<string> GetResourceAsync(string resourceKey, int languageId,
        bool logIfNotFound = true, string defaultValue = "", bool returnEmptyIfNotFound = false)
    {
        return await _subsidyWordingService.ApplyAsync(
            await base.GetResourceAsync(resourceKey, languageId, logIfNotFound, defaultValue, returnEmptyIfNotFound));
    }

    /// <summary>
    /// Gets a property in a language. The subject and the body of a message template take the store's word while an e-mail
    /// is prepared, before its codes are filled in, so a subsidy's own name in the e-mail stays as staff typed it.
    /// </summary>
    /// <typeparam name="TEntity">Entity type</typeparam>
    /// <typeparam name="TPropType">Property type</typeparam>
    /// <param name="entity">Entity</param>
    /// <param name="keySelector">Key selector</param>
    /// <param name="languageId">Language identifier; null for the working language, 0 for the standard value</param>
    /// <param name="returnDefaultValue">Whether to return the standard value when there is none in the language</param>
    /// <param name="ensureTwoPublishedLanguages">Whether to read the language's value only when two languages are published</param>
    /// <returns>A task that represents the asynchronous operation; the task result contains the value</returns>
    public override async Task<TPropType> GetLocalizedAsync<TEntity, TPropType>(TEntity entity, Expression<Func<TEntity, TPropType>> keySelector,
        int? languageId = null, bool returnDefaultValue = true, bool ensureTwoPublishedLanguages = true)
    {
        var value = await base.GetLocalizedAsync(entity, keySelector, languageId, returnDefaultValue, ensureTwoPublishedLanguages);

        //outside the window it is the page that edits the template, which must show and save it as it is stored
        if (SubsidyWordingScope.CurrentStoreId.HasValue
            && entity is MessageTemplate
            && keySelector.Body is MemberExpression { Member.Name: nameof(MessageTemplate.Subject) or nameof(MessageTemplate.Body) }
            && value is string text)
            return (TPropType)(object)await _subsidyWordingService.ApplyAsync(text);

        return value;
    }

    #endregion
}
```

### Change 8: The activity log pages

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/ActivityLogOverrideModelFactory.cs`
**Depends on:** change 5.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Customers;
using Nop.Services.Helpers;
using Nop.Services.Logging;
using Nop.Web.Areas.Admin.Factories;
using Nop.Web.Areas.Admin.Models.Logging;

namespace Nop.Plugin.CW.Core.Areas.Admin.Factories;

/// <summary>
/// The activity log pages, with the names of the activity types in the store's word. The names are kept in the database,
/// not in language resources. What each entry says stays as it was written.
/// </summary>
public class ActivityLogOverrideModelFactory : ActivityLogModelFactory
{
    #region Fields

    protected readonly ISubsidyWordingService _subsidyWordingService;

    #endregion

    #region Ctor

    public ActivityLogOverrideModelFactory(IBaseAdminModelFactory baseAdminModelFactory,
        ICustomerActivityService customerActivityService,
        ICustomerService customerService,
        IDateTimeHelper dateTimeHelper,
        ISubsidyWordingService subsidyWordingService) : base(baseAdminModelFactory,
            customerActivityService,
            customerService,
            dateTimeHelper)
    {
        _subsidyWordingService = subsidyWordingService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The activity types page
    /// </summary>
    protected override async Task<IList<ActivityLogTypeModel>> PrepareActivityLogTypeModelsAsync()
    {
        var models = await base.PrepareActivityLogTypeModelsAsync();

        foreach (var model in models)
            model.Name = await _subsidyWordingService.ApplyAsync(model.Name);

        return models;
    }

    #endregion

    #region Methods

    /// <summary>
    /// The activity type filter of the activity log page
    /// </summary>
    public override async Task<ActivityLogSearchModel> PrepareActivityLogSearchModelAsync(ActivityLogSearchModel searchModel)
    {
        var model = await base.PrepareActivityLogSearchModelAsync(searchModel);

        foreach (var item in model.ActivityLogType)
            item.Text = await _subsidyWordingService.ApplyAsync(item.Text);

        return model;
    }

    /// <summary>
    /// The entries of the activity log page
    /// </summary>
    public override async Task<ActivityLogListModel> PrepareActivityLogListModelAsync(ActivityLogSearchModel searchModel)
    {
        var model = await base.PrepareActivityLogListModelAsync(searchModel);

        foreach (var entry in model.Data ?? [])
            entry.ActivityLogTypeName = await _subsidyWordingService.ApplyAsync(entry.ActivityLogTypeName);

        return model;
    }

    #endregion
}
```

### Change 9: Register them

**File:** `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs`
**Depends on:** changes 6, 7 and 8.

**FIND** (lines 184–185)

```csharp
        services.AddScoped<ICustomerOverrideModelFactory, CustomerOverrideModelFactory>();

```

**REPLACE WITH**

```csharp
        services.AddScoped<ICustomerOverrideModelFactory, CustomerOverrideModelFactory>();
        services.AddScoped<IActivityLogModelFactory, ActivityLogOverrideModelFactory>();

```

**FIND** (lines 61–62)

```csharp
    {
        services.AddScoped<IBranchService, BranchService>();
```

**REPLACE WITH**

```csharp
    {
        //every text with the word the store uses for its subsidies
        services.AddScoped<ILocalizationService, LocalizationOverrideService>();
        services.AddScoped<ISubsidyWordingService, SubsidyWordingService>();

        services.AddScoped<IBranchService, BranchService>();
```

**FIND** (lines 36–37)

```csharp
using Nop.Services.Customers;
using Nop.Services.Messages;
```

**REPLACE WITH**

```csharp
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Messages;
```

**FIND** (lines 19–20)

```csharp
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Messages;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Messages;
```

### Change 10: The customer page's activity tab

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.cs`
**Depends on:** change 5.

**FIND** (lines 590–593)

```csharp
        return model;
    }

    #endregion
```

**REPLACE WITH**

```csharp
        return model;
    }

    /// <summary>
    /// nop's activity log of a customer, with the names of the activity types in the store's word
    /// </summary>
    public override async Task<CustomerActivityLogListModel> PrepareCustomerActivityLogListModelAsync(CustomerActivityLogSearchModel searchModel, Customer customer)
    {
        var model = await base.PrepareCustomerActivityLogListModelAsync(searchModel, customer);

        foreach (var entry in model.Data ?? [])
            entry.ActivityLogTypeName = await _subsidyWordingService.ApplyAsync(entry.ActivityLogTypeName);

        return model;
    }

    #endregion
```

**FIND** (lines 150–151)

```csharp
        _creditNotesService = creditNotesService;
    }
```

**REPLACE WITH**

```csharp
        _creditNotesService = creditNotesService;
        _subsidyWordingService = subsidyWordingService;
    }
```

**FIND** (lines 101–103)

```csharp
        ICWFeatureService cwFeatureService,
        ICreditNotesService creditNotesService) : base(addressSettings,
                                        customerSettings,
```

**REPLACE WITH**

```csharp
        ICWFeatureService cwFeatureService,
        ICreditNotesService creditNotesService,
        ISubsidyWordingService subsidyWordingService) : base(addressSettings,
                                        customerSettings,
```

**FIND** (lines 50–51)

```csharp
    protected readonly ICreditNotesService _creditNotesService;

```

**REPLACE WITH**

```csharp
    protected readonly ICreditNotesService _creditNotesService;
    protected readonly ISubsidyWordingService _subsidyWordingService;

```

**FIND** (lines 13–14)

```csharp
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

### Change 11: The payment method of an order that subsidy paid for in full

**File:** `Plugins/Nop.Plugin.CW.Core/Extensions/LocalizationServiceExtensions.cs`
**Depends on:** nothing; the texts are change 26.

**ADD FILE** (whole file, UTF-8 with BOM like its neighbours)

```csharp
using Nop.Plugin.CW.Core.Constants;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Extensions;

/// <summary>
/// Extensions of nop's localization service
/// </summary>
public static class LocalizationServiceExtensions
{
    /// <summary>
    /// The payment method of an order as it is shown. An order subsidy paid for in full has no payment plugin, so nop
    /// shows the system name kept on the order; this gives that name's text.
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="paymentMethod">The payment method as nop shows it</param>
    /// <param name="languageId">Language identifier; null for the working language</param>
    /// <returns>
    /// A task that represents the asynchronous operation; the task result contains the text, or the value it was given for
    /// any other payment method
    /// </returns>
    public static async Task<string> GetOrderPaymentMethodTextAsync(this ILocalizationService localizationService,
        string paymentMethod, int? languageId = null)
    {
        var resourceKey = paymentMethod switch
        {
            CWPaymentMethodSystemNames.SUBSIDY => "Plugins.CW.Core.Order.PaymentMethod.Subsidy",
            CWPaymentMethodSystemNames.SUBSIDY_AND_CREDIT_NOTE => "Plugins.CW.Core.Order.PaymentMethod.SubsidyAndCreditNote",
            _ => null
        };

        if (resourceKey == null)
            return paymentMethod;

        return languageId.HasValue
            ? await localizationService.GetResourceAsync(resourceKey, languageId.Value)
            : await localizationService.GetResourceAsync(resourceKey);
    }
}
```

### Change 12: The codes of an order's e-mails

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Messages/MessageTokenProviderOverride.cs`
**Depends on:** changes 4 and 11.

**FIND** (lines 498–501)

```csharp
    {
        await base.AddOrderTokensAsync(tokens, order, languageId, vendorId);

        //neverHtmlEncoded, because the value is markup — which is why every field inside it is encoded by
```

**REPLACE WITH**

```csharp
    {
        //an e-mail about an order speaks the word of the order's store, wherever it is sent from
        using var subsidyWording = SubsidyWordingScope.Begin(order.StoreId);

        await base.AddOrderTokensAsync(tokens, order, languageId, vendorId);

        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Key == "Order.PaymentMethod")
                tokens[i] = new Token(tokens[i].Key, await _localizationService.GetOrderPaymentMethodTextAsync(tokens[i].Value as string, languageId));
        }

        //neverHtmlEncoded, because the value is markup — which is why every field inside it is encoded by
```

**FIND** (lines 19–22)

```csharp
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Orders;
```

### Change 13: The invoice

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Common/PdfOverrideService.cs`
**Depends on:** changes 4 and 11.

**FIND** (lines 364–366)

```csharp
        ArgumentNullException.ThrowIfNull(order);

        var destinations = await _cwOrderService.GetOrderShippingDestinationsAsync(order.Id);
```

**REPLACE WITH**

```csharp
        ArgumentNullException.ThrowIfNull(order);

        //the invoice speaks the word of the order's store, wherever it is printed from
        using var subsidyWording = SubsidyWordingScope.Begin(order.StoreId);

        var destinations = await _cwOrderService.GetOrderShippingDestinationsAsync(order.Id);
```

**FIND** (lines 233–236)

```csharp
        return addresses;
    }

    #endregion
```

**REPLACE WITH**

```csharp
        return addresses;
    }

    /// <summary>
    /// nop's billing block, with a text for the payment method of an order that subsidy paid for in full
    /// </summary>
    protected override async Task<AddressItem> GetBillingAddressAsync(Vendor vendor, Language lang, Order order)
    {
        var address = await base.GetBillingAddressAsync(vendor, lang, order);
        address.PaymentMethod = await _localizationService.GetOrderPaymentMethodTextAsync(address.PaymentMethod, lang.Id);

        return address;
    }

    #endregion
```

**FIND** (lines 12–16)

```csharp
using Nop.Plugin.CW.Core.Domain.Orders.DTOs;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Common.Pdf;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.Orders.DTOs;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Common.Pdf;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Orders;
```

### Change 14: The customer's order page

**File:** `Plugins/Nop.Plugin.CW.Core/Factories/OrderOverrideModelFactory.cs`
**Depends on:** change 11.

**FIND** (lines 194–196)

```csharp
        };

        //a held order waits, and is not ordered again until it is decided: declined, its lines go back to the cart
```

**REPLACE WITH**

```csharp
        };

        model.PaymentMethod = await _localizationService.GetOrderPaymentMethodTextAsync(model.PaymentMethod);

        //a held order waits, and is not ordered again until it is decided: declined, its lines go back to the cart
```

**FIND** (lines 10–11)

```csharp
using Nop.Core.Domain.Vendors;
using Nop.Plugin.CW.Core.Models.Orders;
```

**REPLACE WITH**

```csharp
using Nop.Core.Domain.Vendors;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Models.Orders;
```

### Change 15: The admin order page

**File:** `Plugins/Nop.Plugin.CW.Core/Services/EventConsumer.cs`
**Depends on:** change 11.

**FIND** (lines 935–936)

```csharp
                break;
        }
```

**REPLACE WITH**

```csharp
                break;

            //the admin order page: two of its cards show the payment method
            case OrderModel orderModel:
                orderModel.PaymentMethod = await _localizationService.GetOrderPaymentMethodTextAsync(orderModel.PaymentMethod);
                break;
        }
```

**FIND** (lines 33–34)

```csharp
using Nop.Services.Shipping;
using Nop.Web.Framework;
```

**REPLACE WITH**

```csharp
using Nop.Services.Shipping;
using Nop.Web.Areas.Admin.Models.Orders;
using Nop.Web.Framework;
```

**FIND** (lines 15–16)

```csharp
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Services.Approvals;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.Subsidies;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Services.Approvals;
```

### Change 16: The registration and reminder e-mails

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Messages/PackNameWorkflowMessageService.cs`
**Depends on:** change 4.

**FIND** (lines 270–272)

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(customer.LanguageId ?? 0, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(messageTemplateName, store.Id);
```

**REPLACE WITH**

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(customer.LanguageId ?? 0, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(messageTemplateName, store.Id);
```

**FIND** (lines 206–208)

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.CustomerRegistrationImport, store.Id);
```

**REPLACE WITH**

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.CustomerRegistrationImport, store.Id);
```

**FIND** (lines 10–11)

```csharp
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Subsidies;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Subsidies;
```

### Change 17: The return e-mails

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Messages/ExchangeWorkflowMessageService.cs`
**Depends on:** change 4.

**FIND** (lines 249–251)

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnAuthorisedPaymentCustomer, store.Id);
```

**REPLACE WITH**

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnAuthorisedPaymentCustomer, store.Id);
```

**FIND** (lines 195–197)

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnAuthorisedExceptedCustomer, store.Id);
```

**REPLACE WITH**

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnAuthorisedExceptedCustomer, store.Id);
```

**FIND** (lines 142–144)

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnReceipt, store.Id);
```

**REPLACE WITH**

```csharp
        languageId = await EnsureLanguageIsActiveAsync(languageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(CWMessageTemplateSystemNames.ReturnReceipt, store.Id);
```

**FIND** (lines 90–92)

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(templateName, store.Id);
```

**REPLACE WITH**

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var messageTemplates = await GetActiveMessageTemplatesAsync(templateName, store.Id);
```

**FIND** (lines 7–8)

```csharp
using Nop.Plugin.CW.Core.Domain.Messages;
using Nop.Services.Affiliates;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.Messages;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Affiliates;
```

### Change 18: The return confirmation

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Messages/ExchangeMessageService.cs`
**Depends on:** change 4.

**FIND** (lines 154–156)

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        var emailAccount = await GetEmailAccountOfMessageTemplateAsync(messageTemplate, languageId);
```

**REPLACE WITH**

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var emailAccount = await GetEmailAccountOfMessageTemplateAsync(messageTemplate, languageId);
```

**FIND** (lines 5–6)

```csharp
using Nop.Plugin.CW.Core.Domain.Messages;
using Nop.Services.Localization;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Domain.Messages;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Localization;
```

### Change 19: The approval e-mails

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Messages/OrderApprovalWorkflowMessageService.cs`
**Depends on:** change 4.

**FIND** (lines 173–175)

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, order.StoreId);

        var tokens = await PrepareCommonTokensAsync(order, approval, languageId);
```

**REPLACE WITH**

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, order.StoreId);

        using var subsidyWording = SubsidyWordingScope.Begin(order.StoreId);

        var tokens = await PrepareCommonTokensAsync(order, approval, languageId);
```

**FIND** (lines 150–152)

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        var tokens = await PrepareCommonTokensAsync(order, approval, languageId);
```

**REPLACE WITH**

```csharp
        var languageId = await EnsureLanguageIsActiveAsync(order.CustomerLanguageId, store.Id);

        using var subsidyWording = SubsidyWordingScope.Begin(store.Id);

        var tokens = await PrepareCommonTokensAsync(order, approval, languageId);
```

**FIND** (lines 9–10)

```csharp
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Services.Affiliates;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Affiliates;
```

### Change 20: The import knows its headings in both words

**File:** `Plugins/Nop.Plugin.CW.Core/Services/PackNames/Import/PackNameImportLayout.cs`
**Depends on:** change 1.

**FIND** (lines 328–330)

```csharp
        return _optional.Any(known => string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase))
            || Regex.IsMatch(trimmed, @"^Subsidy \d+( credit| start| end)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            || trimmed.StartsWith(CustomerAttributePrefix, StringComparison.OrdinalIgnoreCase)
```

**REPLACE WITH**

```csharp
        return _optional.Any(known => string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase))
            || _subsidyHeader.IsMatch(trimmed)
            || trimmed.StartsWith(CustomerAttributePrefix, StringComparison.OrdinalIgnoreCase)
```

**FIND** (lines 316–318)

```csharp
    ];

    /// <summary>
```

**REPLACE WITH**

```csharp
    ];

    /// <summary>
    /// The header of a subsidy group in any store's word (see SubsidyWording): "Subsidy 1 credit", "Allowance 1 credit"
    /// </summary>
    private static readonly Regex _subsidyHeader = new(
        $@"^({string.Join('|', Enum.GetNames<SubsidyWording>())}) (?<rest>\d+( credit| start| end)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Whether two headers name the same column. A subsidy group's is the same in every store's word: the template may
    /// have been downloaded at another store's address, or before the store changed its word.
    /// </summary>
    public static bool AreSame(string header, string other)
    {
        if (string.Equals(header, other, StringComparison.OrdinalIgnoreCase))
            return true;

        var subsidyHeader = _subsidyHeader.Match(header ?? string.Empty);
        var otherSubsidyHeader = _subsidyHeader.Match(other ?? string.Empty);

        return subsidyHeader.Success && otherSubsidyHeader.Success
            && string.Equals(subsidyHeader.Groups["rest"].Value, otherSubsidyHeader.Groups["rest"].Value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
```

### Change 21: The template is written in the store's word, and read in either

**File:** `Plugins/Nop.Plugin.CW.Core/Services/PackNames/Import/PackNameImportService.cs`
**Depends on:** changes 5 and 20.

**FIND** (lines 1578–1591)

```csharp
                        Key = PackNameImportColumns.SubsidyPrefix + i,
                        Header = string.Format(PackNameImportHeaders.SubsidyFormat, i),
                        Kind = PackNameImportColumnKind.Dropdown,
                        Options = subsidyOptions
                    },
                    Credit = settings.PackNamesOwnGlobalValue
                        ? new() { Key = PackNameImportColumns.SubsidyCreditPrefix + i, Header = string.Format(PackNameImportHeaders.SubsidyCreditFormat, i), Kind = PackNameImportColumnKind.Decimal }
                        : null,
                    DurationStart = settings.PackNamesOwnStartAndFinishDates
                        ? new() { Key = PackNameImportColumns.SubsidyStartPrefix + i, Header = string.Format(PackNameImportHeaders.SubsidyStartFormat, i), Kind = PackNameImportColumnKind.Date }
                        : null,
                    DurationEnd = settings.PackNamesOwnStartAndFinishDates
                        ? new() { Key = PackNameImportColumns.SubsidyEndPrefix + i, Header = string.Format(PackNameImportHeaders.SubsidyEndFormat, i), Kind = PackNameImportColumnKind.Date }
                        : null
```

**REPLACE WITH**

```csharp
                        Key = PackNameImportColumns.SubsidyPrefix + i,
                        Header = await SubsidyHeaderAsync(PackNameImportHeaders.SubsidyFormat, i),
                        Kind = PackNameImportColumnKind.Dropdown,
                        Options = subsidyOptions
                    },
                    Credit = settings.PackNamesOwnGlobalValue
                        ? new() { Key = PackNameImportColumns.SubsidyCreditPrefix + i, Header = await SubsidyHeaderAsync(PackNameImportHeaders.SubsidyCreditFormat, i), Kind = PackNameImportColumnKind.Decimal }
                        : null,
                    DurationStart = settings.PackNamesOwnStartAndFinishDates
                        ? new() { Key = PackNameImportColumns.SubsidyStartPrefix + i, Header = await SubsidyHeaderAsync(PackNameImportHeaders.SubsidyStartFormat, i), Kind = PackNameImportColumnKind.Date }
                        : null,
                    DurationEnd = settings.PackNamesOwnStartAndFinishDates
                        ? new() { Key = PackNameImportColumns.SubsidyEndPrefix + i, Header = await SubsidyHeaderAsync(PackNameImportHeaders.SubsidyEndFormat, i), Kind = PackNameImportColumnKind.Date }
                        : null
```

**FIND** (lines 1404–1406)

```csharp
    #region Utilities - the layout of a file

    /// <summary>
```

**REPLACE WITH**

```csharp
    #region Utilities - the layout of a file

    /// <summary>
    /// The header of a subsidy group's column, in the word of the store the template is downloaded at
    /// </summary>
    private async Task<string> SubsidyHeaderAsync(string format, int group)
    {
        return await _subsidyWordingService.ApplyAsync(string.Format(format, group));
    }

    /// <summary>
```

**FIND** (lines 559–562)

```csharp
            }

            var layoutColumn = layout.Columns.FirstOrDefault(candidate => string.Equals(candidate.Header, header, StringComparison.OrdinalIgnoreCase));

```

**REPLACE WITH**

```csharp
            }

            var layoutColumn = layout.Columns.FirstOrDefault(candidate => PackNameImportHeaders.AreSame(candidate.Header, header));

```

**FIND** (lines 163–164)

```csharp
        _subsidyService = subsidyService;
        _cwFeatureService = cwFeatureService;
```

**REPLACE WITH**

```csharp
        _subsidyService = subsidyService;
        _subsidyWordingService = subsidyWordingService;
        _cwFeatureService = cwFeatureService;
```

**FIND** (lines 140–141)

```csharp
        ISubsidyService subsidyService,
        ICWFeatureService cwFeatureService,
```

**REPLACE WITH**

```csharp
        ISubsidyService subsidyService,
        ISubsidyWordingService subsidyWordingService,
        ICWFeatureService cwFeatureService,
```

**FIND** (lines 66–67)

```csharp
    protected readonly ISubsidyService _subsidyService;
    protected readonly ICWFeatureService _cwFeatureService;
```

**REPLACE WITH**

```csharp
    protected readonly ISubsidyService _subsidyService;
    protected readonly ISubsidyWordingService _subsidyWordingService;
    protected readonly ICWFeatureService _cwFeatureService;
```

**FIND** (lines 16–17)

```csharp
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.MultiStores;
```

### Change 22: The setting on its two pages: the model

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Models/Settings/MultiStoreSettingsModel.cs`
**Depends on:** change 2.

**FIND** (lines 183–185)

```csharp
    public bool SubsidyEnable_OverrideForStore { get; set; }

    #endregion
```

**REPLACE WITH**

```csharp
    public bool SubsidyEnable_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Core.Admin.MultiStores.Settings.SubsidyWordingId")]
    public int SubsidyWordingId { get; set; }
    public bool SubsidyWordingId_OverrideForStore { get; set; }
    public IList<SelectListItem> AvailableSubsidyWordings { get; set; }

    #endregion
```

**FIND** (lines 23–24)

```csharp
        AvailableRegistrationSubsidies = new List<SelectListItem>();
    }
```

**REPLACE WITH**

```csharp
        AvailableRegistrationSubsidies = new List<SelectListItem>();
        AvailableSubsidyWordings = new List<SelectListItem>();
    }
```

### Change 23: The setting: its list and its override tick

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Factories/CWSettingModelFactory.cs`
**Depends on:** changes 1 and 22.

**FIND** (lines 241–243)

```csharp
            model.AvailableOrderPONumberAttributes.Add(new SelectListItem { Value = attribute.Id.ToString(), Text = attribute.Name });

        //how the registration form shows the department and the subsidy
```

**REPLACE WITH**

```csharp
            model.AvailableOrderPONumberAttributes.Add(new SelectListItem { Value = attribute.Id.ToString(), Text = attribute.Name });

        //the words themselves, not language resources: a resource would show the store's word for both
        foreach (var wording in Enum.GetValues<SubsidyWording>())
            model.AvailableSubsidyWordings.Add(new SelectListItem { Value = ((int)wording).ToString(), Text = wording.ToString() });

        //how the registration form shows the department and the subsidy
```

**FIND** (lines 176–177)

```csharp
            model.SubsidyEnable_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.SubsidyEnable, storeId);

```

**REPLACE WITH**

```csharp
            model.SubsidyEnable_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.SubsidyEnable, storeId);
            model.SubsidyWordingId_OverrideForStore = await _settingService.SettingExistsAsync(storeSettings, x => x.SubsidyWordingId, storeId);

```

### Change 24: The setting: save it on both pages

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/MultiStoreController.cs`
**Depends on:** changes 2 and 22.

The two pages save with the same lines, so both FIND blocks have the same text: go by the line numbers.

**FIND** (lines 3254–3255)

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyEnable, model.SubsidyEnable_OverrideForStore, storeId, false);

```

**REPLACE WITH**

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyEnable, model.SubsidyEnable_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyWordingId, model.SubsidyWordingId_OverrideForStore, storeId, false);

```

**FIND** (lines 2965–2966)

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyEnable, model.SubsidyEnable_OverrideForStore, storeId, false);

```

**REPLACE WITH**

```csharp
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyEnable, model.SubsidyEnable_OverrideForStore, storeId, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(storeSettings, x => x.SubsidyWordingId, model.SubsidyWordingId_OverrideForStore, storeId, false);

```

### Change 25: Two fixed texts of the return page become language resources

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Controllers/ReturnsController.cs`
**Depends on:** nothing; the texts are change 26.

**FIND** (lines 285–287)

```csharp
        if (workflowResult.FeesNotDeductible)
            _notificationService.WarningNotification($"The Return Request with ID: {returnRequest.Id} carries fees, but the returned item was paid by subsidy, so there is no Credit Note to deduct them from. Nothing has been charged. Set the Repackaged / Re-Shipped quantities to zero and remove the additional fee BEFORE authorising a return like this one — once it is authorised the case is final and those boxes can no longer be edited.");

```

**REPLACE WITH**

```csharp
        if (workflowResult.FeesNotDeductible)
            _notificationService.WarningNotification(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.FeesNotDeductible"), returnRequest.Id));

```

**FIND** (lines 279–281)

```csharp
        if (workflowResult.SubsidyWasRestored)
            _notificationService.SuccessNotification($"The subsidy spent on the returned item was given back to the employee's entitlement for the Return Request with ID: {returnRequest.Id}");

```

**REPLACE WITH**

```csharp
        if (workflowResult.SubsidyWasRestored)
            _notificationService.SuccessNotification(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Admin.Returns.SubsidyGivenBack"), returnRequest.Id));

```

### Change 26: The new texts

**File:** `Plugins/Nop.Plugin.CW.Core/CWCorePlugin.cs`
**Depends on:** nothing.

**FIND** (lines 1936–1937)

```csharp
            ["Plugins.CW.Core.Admin.Returns.Reopen.UnitsReturnedAgain"] = "This return cannot be re-opened: the customer has returned the same units again in another return. Decide that return instead.",
            ["Plugins.CW.Core.Admin.Returns.Fields.StaffShipQty"] = "Re-Shipped Quantity",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Admin.Returns.Reopen.UnitsReturnedAgain"] = "This return cannot be re-opened: the customer has returned the same units again in another return. Decide that return instead.",
            ["Plugins.CW.Core.Admin.Returns.SubsidyGivenBack"] = "The subsidy spent on the returned item was given back to the employee's entitlement for the Return Request with ID: {0}",
            ["Plugins.CW.Core.Admin.Returns.FeesNotDeductible"] = "The Return Request with ID: {0} carries fees, but the returned item was paid by subsidy, so there is no Credit Note to deduct them from. Nothing has been charged. Set the Repackaged / Re-Shipped quantities to zero and remove the additional fee BEFORE authorising a return like this one \u2014 once it is authorised the case is final and those boxes can no longer be edited.",
            ["Plugins.CW.Core.Admin.Returns.Fees.GivenBackTo"] = "(returned to whatever paid for it \u2014 subsidy to the employee's entitlement, cash as a Credit Note)",
            ["Plugins.CW.Core.Admin.Returns.Fees.CreditIsUpperBound"] = "Anything on this line paid for by subsidy is given back to the employee's entitlement when the return is authorised, not raised as a Credit Note, so the figure above is an upper bound until then.",
            ["Plugins.CW.Core.Admin.Returns.Fields.StaffShipQty"] = "Re-Shipped Quantity",
```

**FIND** (lines 1795–1796)

```csharp
            ["Plugins.CW.Core.Order.PackNameOrderMustUsePackNameCheckout"] = "This order contains PackName items and must be placed through the PackName checkout.",
            ["Plugins.CW.Core.Order.PackNameCartNotOrderable"] = "None of the packname items in your cart can be ordered right now. Open the checkout to see why.",
```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Order.PackNameOrderMustUsePackNameCheckout"] = "This order contains PackName items and must be placed through the PackName checkout.",
            ["Plugins.CW.Core.Order.PaymentMethod.Subsidy"] = "Subsidy",
            ["Plugins.CW.Core.Order.PaymentMethod.SubsidyAndCreditNote"] = "Subsidy & CreditNote",
            ["Plugins.CW.Core.Order.PackNameCartNotOrderable"] = "None of the packname items in your cart can be ordered right now. Open the checkout to see why.",
```

**FIND** (lines 1560–1561)

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.Subsidy"] = "Enable Subsidy",

```

**REPLACE WITH**

```csharp
            ["Plugins.CW.Core.Admin.MultiStores.Settings.Subsidy"] = "Enable Subsidy",
            //each text shows the store's word, so the hint cannot name both: the list does
            ["Plugins.CW.Core.Admin.MultiStores.Settings.SubsidyWordingId.Hint"] = "The word this store reads for its subsidies: in the shop, in its e-mails and invoices, and in the admin area when it is opened at this store's address.",
            ["Plugins.CW.Core.Admin.MultiStores.Settings.SubsidyWordingId"] = "Word for subsidies",

```

### Change 27: The setting on Manage Store › Store Settings

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/_StoreSettings.cshtml`
**Depends on:** change 22.

**FIND** (lines 384–387)

```html
                        <span asp-validation-for="SubsidyEnable"></span>
                    </div>
                </div>
            </div>
```

**REPLACE WITH**

```html
                        <span asp-validation-for="SubsidyEnable"></span>
                    </div>
                </div>
                <div class="form-group row">
                    <div class="col-md-3">
                        <nop-override-store-checkbox asp-for="SubsidyWordingId_OverrideForStore" asp-input="SubsidyWordingId" asp-store-scope="@Model.ActiveStoreScopeConfiguration" />
                        <nop-label asp-for="SubsidyWordingId" />
                    </div>
                    <div class="col-md-9">
                        <nop-select asp-for="SubsidyWordingId" asp-items="Model.AvailableSubsidyWordings" />
                        <span asp-validation-for="SubsidyWordingId"></span>
                    </div>
                </div>
            </div>
```

### Change 28: The setting on Default settings

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/MultiStore/Settings.cshtml`
**Depends on:** change 22.

**FIND** (lines 348–351)

```html
                                    <span asp-validation-for="SubsidyEnable"></span>
                                </div>
                            </div>
                        </div>
```

**REPLACE WITH**

```html
                                    <span asp-validation-for="SubsidyEnable"></span>
                                </div>
                            </div>
                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="SubsidyWordingId" />
                                </div>
                                <div class="col-md-9">
                                    <nop-select asp-for="SubsidyWordingId" asp-items="Model.AvailableSubsidyWordings" />
                                    <span asp-validation-for="SubsidyWordingId"></span>
                                </div>
                            </div>
                        </div>
```

### Change 29: Two more fixed texts of the return page

**File:** `Plugins/Nop.Plugin.CW.Core/Areas/Admin/Views/ReturnRequest/_CreateOrUpdate.FeesAndCharges.cshtml`
**Depends on:** the texts are change 26.

**FIND** (lines 199–205)

```html
                            <div class="form-text-row">
                                <em>
                                    Anything on this line paid for by subsidy is given back to the employee's
                                    entitlement when the return is authorised, not raised as a Credit Note, so
                                    the figure above is an upper bound until then.
                                </em>
                            </div>
```

**REPLACE WITH**

```html
                            <div class="form-text-row">
                                <em>@T("Plugins.CW.Core.Admin.Returns.Fees.CreditIsUpperBound")</em>
                            </div>
```

**FIND** (lines 146–148)

```html
                                <span class="amount">@Math.Abs(priceDifference).ToString("F2")</span>&nbsp;
                                <span>(returned to whatever paid for it — subsidy to the employee's entitlement, cash as a Credit Note)</span>
                            </div>
```

**REPLACE WITH**

```html
                                <span class="amount">@Math.Abs(priceDifference).ToString("F2")</span>&nbsp;
                                <span>@T("Plugins.CW.Core.Admin.Returns.Fees.GivenBackTo")</span>
                            </div>
```

### Change 30: The version, so the new texts are installed

**File:** `Plugins/Nop.Plugin.CW.Core/plugin.json`
**Depends on:** change 26.

**FIND** (lines 4–6)

```json
  "SystemName": "CW.Core",
  "Version": "2026_12_28_DATA_0.12",
  "SupportedVersions": [ "5.00" ],
```

**REPLACE WITH**

```json
  "SystemName": "CW.Core",
  "Version": "2026_12_28_DATA_0.13",
  "SupportedVersions": [ "5.00" ],
```

### Change 31: Two error messages that do not need the word

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`
**Depends on:** nothing.

**FIND** (lines 1369–1371)

```csharp
        if (!lockAcquired)
            throw new NopException($"Could not place order: another operation is already applying subsidy credit for one of these PackNames ({string.Join(",", packNameIds.Distinct())}). Please try again.");

```

**REPLACE WITH**

```csharp
        if (!lockAcquired)
            throw new NopException($"Could not place order: another operation is already using the credit of one of these PackNames ({string.Join(",", packNameIds.Distinct())}). Please try again.");

```

**FIND** (lines 552–554)

```csharp
            if (!orderItemIdByCartItemId.TryAdd(sc.Id, orderItem.Id))
                throw new NopException($"Return order {order.Id} has more than one cart item with id {sc.Id}; subsidy settlement cannot tell them apart.");

```

**REPLACE WITH**

```csharp
            if (!orderItemIdByCartItemId.TryAdd(sc.Id, orderItem.Id))
                throw new NopException($"Return order {order.Id} has more than one cart item with id {sc.Id}; the settlement cannot tell them apart.");

```

### Change 32: The same, for a return

**File:** `Plugins/Nop.Plugin.CW.Core/Services/Subsidies/SubsidyCreditService.cs`
**Depends on:** nothing.

**FIND** (lines 713–715)

```csharp
        if (!lockAcquired)
            throw new NopException($"Could not restore subsidy for order item {request.OrderItemId}: another operation is already restoring it. Please try again.");

```

**REPLACE WITH**

```csharp
        if (!lockAcquired)
            throw new NopException($"Could not give back what paid for order item {request.OrderItemId}: another operation is already doing it. Please try again.");

```

### Change 33: The note on the Odoo sales order

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`
**Depends on:** changes 4, 5 and 9.

**FIND** (lines 511–514)

```csharp
            lines.Add($"Order discount {Money(order.OrderDiscount)}.");

        var method = string.IsNullOrWhiteSpace(order.PaymentMethodSystemName) ? string.Empty : $" ({order.PaymentMethodSystemName})";
        lines.Add(order.PaymentStatus == PaymentStatus.Paid ? $"Paid in nop{method}." : $"On account{method}.");
```

**REPLACE WITH**

```csharp
            lines.Add($"Order discount {Money(order.OrderDiscount)}.");

        var method = string.IsNullOrWhiteSpace(order.PaymentMethodSystemName) ? string.Empty : $" ({await _subsidyWordingService.ApplyAsync(order.PaymentMethodSystemName)})";
        lines.Add(order.PaymentStatus == PaymentStatus.Paid ? $"Paid in nop{method}." : $"On account{method}.");
```

**FIND** (lines 495–499)

```csharp
            if (settlement.SubsidyStockAmount > 0)
                lines.Add($"Subsidy paid {Money(settlement.SubsidyStockAmount)} of the goods (incl. tax).");
            if (settlement.SubsidyShippingAmount > 0)
                lines.Add($"Subsidy paid {Money(settlement.SubsidyShippingAmount)} of the shipping (incl. tax).");
            if (settlement.CreditNoteAmount > 0)
```

**REPLACE WITH**

```csharp
            if (settlement.SubsidyStockAmount > 0)
                lines.Add(await _subsidyWordingService.ApplyAsync($"Subsidy paid {Money(settlement.SubsidyStockAmount)} of the goods (incl. tax)."));
            if (settlement.SubsidyShippingAmount > 0)
                lines.Add(await _subsidyWordingService.ApplyAsync($"Subsidy paid {Money(settlement.SubsidyShippingAmount)} of the shipping (incl. tax)."));
            if (settlement.CreditNoteAmount > 0)
```

**FIND** (lines 475–477)

```csharp
        static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

        var lines = new List<string>
```

**REPLACE WITH**

```csharp
        static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

        //the word the order's store uses for its subsidies, whether staff or the scheduled task sends the order
        using var subsidyWording = SubsidyWordingScope.Begin(order.StoreId);

        var lines = new List<string>
```

**FIND** (lines 132–133)

```csharp
        _stateProvinceService = stateProvinceService;
        _settings = settings;
```

**REPLACE WITH**

```csharp
        _stateProvinceService = stateProvinceService;
        _subsidyWordingService = subsidyWordingService;
        _settings = settings;
```

**FIND** (lines 110–111)

```csharp
        IStateProvinceService stateProvinceService,
        OdooSettings settings)
```

**REPLACE WITH**

```csharp
        IStateProvinceService stateProvinceService,
        ISubsidyWordingService subsidyWordingService,
        OdooSettings settings)
```

**FIND** (lines 83–84)

```csharp
    protected readonly IStateProvinceService _stateProvinceService;
    protected readonly OdooSettings _settings;
```

**REPLACE WITH**

```csharp
    protected readonly IStateProvinceService _stateProvinceService;
    protected readonly ISubsidyWordingService _subsidyWordingService;
    protected readonly OdooSettings _settings;
```

**FIND** (lines 15–16)

```csharp
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Orders;
```

**REPLACE WITH**

```csharp
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Orders;
```

---

## 6. Tests

Added to `Tests/CW.Tests` with the changes:

- **`SubsidyWordingHelperTests`**: number, case, "a / an", and what is skipped. It also reads **every text and e-mail template CW.Core
  installs, its activity types, and every text of the Dashboard**, changes the word, and checks that none is left with "subsidy" or "a allowance".
- **`LocalizationOverrideServiceTests`**: texts by store, a window inside another, the template's edit page left alone.
- **`SubsidyWordingEmailTests`**: each of the nine CW e-mails and the printed return confirmation, sent from the *other* store's address.
- **`SubsidyWordingPagesTests`**: activity log, order page, e-mail codes, invoice, import headings.
- **`PackNameImportServiceTests`**: the template in the store's word, a file in either word, a column in both.
- **`OrderSyncServiceTests`**: the note for Odoo, for a store of each word.

**Result on that copy, with every change applied: 2,562 pass, 0 fail** (2,477 before, 85 new). The three changed admin views compile. I
also broke the new code on purpose in eleven files, before the review; the tests failed for every one of those breaks.

**Independent review:** two, by the same reviewer. The first found the design and the code sound, and no way that a changed text breaks what nop does with it. It
found the note for Odoo and the fixed error messages, which are changes 31–33, and mistakes in this document and its test plan, which
are corrected. The second checked those changes and corrections and found them sound.

### Test plan on the dev site

You build, restart and sign in as the administrator; I do the rest. Store 1 (`https://localhost:59579`) is switched between the two
words. Store 2 (`http://zztest2.localhost:59580`) stays on *Subsidy* and shows that the address decides. **A sign-in belongs to one
address, so you sign in twice:** at store 1, and at store 2 once I have added its address (T0).

**Side effects:** store 2's *Hosts* gets `zztest2.localhost:59580`, because nop compares the port too; I put it back at the end. Store 1 gets its own value for the setting; at the end I untick it, so it follows the default again. One order is placed and paid by
subsidy, shipped, and one unit of it returned and approved; all of it stays. Its e-mails go into nop's queue, to an
`example.test` address. The import file has one row with an error, so no packname is created. No record is deleted.

| # | Step | Expected |
|---|---|---|
| T0 | After the restart: the version; the setting on both settings pages. Add store 2's address; you sign in there | 0.13. *Word for subsidies* in both *Subsidy* cards, with *Subsidy* and *Allowance*, on *Subsidy* |
| T1 | With nothing set: the admin menu, the Subsidies page, the customer's *My Subsidies* and the subsidy catalogue | As today |
| T2 | Set store 1 to *Allowance*; no restart. The same pages, the settings page, the Dashboard and its subsidy report | "Allowance" everywhere, "an allowance" where there was "a subsidy", no "subsidy" left except names staff typed and the page addresses |
| T3 | The admin area and shop of store 2, at its own address | "Subsidy" |
| T4 | As a customer of store 1 with a packname and credit: the bar, the cart, the checkout, and place an order that subsidy pays for in full, with free delivery or pickup (otherwise the shipping leaves something to pay, and the order has a real payment method) | "Allowance" in all of them. The payment method on the order page is "Allowance" |
| T5 | That order in the admin area, its invoice PDF and its e-mails in the queue. Then open the same order and print its invoice **from store 2's address** | "Allowance" at store 1. From store 2 the page says "Subsidy" and the invoice still says "Allowance" |
| T6 | Ship the order, return one unit for credit, print the return confirmation, approve the return from store 2's address | The page's messages and fees panel say "Subsidy" there; the customer's e-mail says "Allowance" |
| T7 | *Message templates* and *Languages*: open the expiry reminder and one text with the word. Do not save | The subject, the body and the language text show "subsidy", as stored |
| T8 | Activity log and activity types | "… allowance" in the type names. Older comments unchanged |
| T9 | Download the packname template with *Allowance*; set the store back to *Subsidy*; upload that file with one row that has an error | Headings "Allowance 1", …; the file is read and only the row's error is reported |
| T10 | With *Allowance*, switch *Subsidy* off for store 1; look at the shop and the settings page; switch it on again | The shop shows no subsidy page, bar or menu in either word. The settings page still says "Allowance" |
| T11 | Untick the store's own value | Store 1 reads "Subsidy" again at once |

**Not in the run:** the note for Odoo, because no order is sent while the new staging is missing, and the welcome e-mail, the three expiry reminders and the approval e-mails, because they need new accounts, a season
about to end and a held order. The unit tests build each of them for both words.

### Results of the run (2026-12-29)

All steps pass, T2 in part. The unit tests before the run: 2,562 pass.

| # | Result | Seen |
|---|---|---|
| T0 | Pass | Version 0.13; the setting on both pages, on *Subsidy*, greyed out until the store sets its own value |
| T1 | Pass | "Subsidy" in the admin area, *My Subsidies*, the catalogue, the bar and the order page |
| T2 | In part | At once, with no restart: "Allowance" on every admin page opened. Left as typed by staff: "Summer uniform subsidy". **The Dashboard is not installed on this site**, so its pages were not opened; a unit test covers its texts |
| T3 | Pass | The same pages of store 1, opened at store 2's address: "Subsidy". Store 2 has no subsidies, so its shop has no text with the word |
| T4 | Pass | Order 6086: $39.95 paid by the allowance, $9.95 of it shipping. Payment method "Allowance" |
| T5 | Pass | Admin page, invoice and three e-mails (receipt, store owner, order completed): "Allowance". From store 2: the page "Subsidy", the invoice "Allowance" |
| T6 | Pass | Return 4015, one unit, authorised from store 2: the page says "The subsidy spent on the returned item was given back…", the e-mail "What your allowance paid for this item has been given back to your allowance". $15.00 given back, no credit note. The printed return note has neither word |
| T7 | Pass | The expiry reminder and the language texts show "subsidy" |
| T8 | Pass | 11 activity types with "allowance"; old comments unchanged |
| T9 | Pass | Headings "Allowance 1", … read by the store on *Subsidy*; only the row's own two errors reported; no packname created |
| T10 | Pass | No bar, page or menu item in the shop; the past order still shows how it was paid; the settings page says "Allowance" |
| T11 | Pass | "Subsidy" at once |

**Stay on the site:** order 6086, shipment 5020, return 4015 and e-mails 11499–11507 in the queue. **Put back:** store 2's *Hosts*, store 1's
settings.

**Found on the way, not caused by this change:** the first page with a country list after the cache is emptied can fail once. It is item 4.28
of `Subsidy_PackName_Open_Items.md`.
