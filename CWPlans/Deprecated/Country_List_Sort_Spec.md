# The country and state lists that can fail — CW.Core spec

**Date:** 2026-12-29. **Tier 2.** **Status:** closed 2026-12-29: applied, and tested on the dev site the same day (§6.1). **Open item:** 4.28 of `Subsidy_PackName_Open_Items.md`.
**Version:** CW.Core stays at `2026_12_28_DATA_0.13`: there is nothing to install, so a build and a restart are enough.

**How to read the changes (§4).** Every block is **ADD FILE** or **ADD LINES** (FIND → REPLACE WITH, whole lines, at the line numbers given).
The change numbers are the apply order. Build once, after change 4. In change 4 the blocks go bottom to top, so none moves the lines of the
next.

---

## 1. What happens

A page with a list of countries or states can fail with "Failed to compare two elements in the array". The next load works. Seen twice on
the dev site on 2026-12-29, both times on the packname import page, right after a settings save.

**Cause.** nop sorts both lists by the name in the visitor's language, and reads each name while it sorts
(`CountryService.GetAllCountriesAsync`, `StateProvinceService.GetStateProvincesByCountryIdAsync`). .NET 10 has a bug there: `ThenBy` starts
to sort without waiting for the names. It works only when every name is ready at once, from the cache.

**When a name is not ready.** To read a name, nop first counts the published languages, and that list is not in the cache:

- after a settings save in *Manage Store* (it empties the whole cache), after nop's *Clear cache*, and after a restart;
- **after 60 minutes**, which is how long nop keeps a cache entry. So a quiet site can fail with nobody having changed anything.

Any page that reads the name of a category, a product or another record with translations puts that list back. So the error goes to whoever
makes the first request after it is gone, if that request sorts countries or states before it reads such a name. Reading the visitor's own
language does not help: nop keeps that under another cache key.

**Which pages.** With one published language, as on the dev site:

- *My account › Addresses › Add new*;
- nop's checkout, for a customer with no saved address;
- the *add an address* form of the packname checkout;
- *Add packname*, when it can also create an account;
- the packname import, in the shop and in the admin area;
- the states, when a country is chosen.

Registration, *Customer info*, the packname checkout itself and the shipping estimate of the cart ask for the same lists, but they read a newsletter's
or a product's name first, so they normally work. **With two published languages they can fail too,** because then the names of the
countries can also be missing from the cache. The other admin pages ask for the lists without a language and are safe.

**No wrong order.** I looked for a worse case, a list in the wrong order that nop then keeps in its cache. It does not happen: the list is
either right or the page fails.

## 2. Why not wait for Microsoft

Microsoft fixed the bug on 2026-10-12 (`dotnet/runtime` pull request 135356), but only for .NET 12. The 10.0 branch still has it, read on
2026-12-29, and so has 10.0.16, the latest release. Another user asked on 2026-12-25 to bring the fix to .NET 10 and 11 (issue 139863); it has
no answer yet.

## 3. The fix

CW.Core replaces nop's two services with its own, which **read the names first and sort after**. That is also the workaround Microsoft gives.

- **Everything else is nop's.** The records come from nop's own method, called without a language. So published, store limits and
  *Allows billing* / *shipping* work as before, and **no nop method body is copied**.
- **The same order.** Display order, then name, by the same rules. Tested against nop's own list with 250 names in three cultures.
- **The same cache key as nop's list,** so nop clears it when a country or a state changes.
- **All callers get it,** nop's pages and the other plugins included, because they ask for nop's interfaces.

The one difference: the list without a language is now also in the cache, one more entry per store and per country.

**Other ways considered**

| Way | Why not |
|---|---|
| Read the languages into the cache just before calling nop's method | Shorter, but it does not cover two published languages, and the entry can expire in between |
| Copy nop's two methods and change the sort | Two more copied bodies to compare at every nop upgrade |
| Wait for .NET or nop | No date (§2) |

**When it can go.** When every server runs a .NET or nop release with the fix. A unit test runs nop's own list with names that wait. The day it
no longer fails, the test is reported as *inconclusive*, with a message saying the two services can be removed. It does not fail the suite.

**Also checked:** these two are the only sorts of this kind in nop and in the plugins. nop's two other async sorts have a single key, which
.NET handles well (measured).

## 4. Changes

### 1. `Plugins/Nop.Plugin.CW.Core/Helpers/LocalizedNameSortHelper.cs` — ADD FILE

```csharp
namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// Sorts records by their names in a language
/// </summary>
public static class LocalizedNameSortHelper
{
    /// <summary>
    /// The records by display order, then by name; records equal in both keep their order
    /// </summary>
    /// <remarks>
    /// The names are read one after the other before the sort. An async key in <c>ThenBy</c> is not safe: .NET 10 sorts
    /// without waiting for it.
    /// </remarks>
    /// <typeparam name="T">Record type</typeparam>
    /// <param name="items">Records</param>
    /// <param name="displayOrder">Reads a record's display order</param>
    /// <param name="nameAsync">Reads a record's name in the language</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the sorted records
    /// </returns>
    public static async Task<List<T>> SortAsync<T>(IEnumerable<T> items, Func<T, int> displayOrder, Func<T, Task<string>> nameAsync)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(displayOrder);
        ArgumentNullException.ThrowIfNull(nameAsync);

        var named = new List<(T Item, string Name)>();
        foreach (var item in items)
            named.Add((item, await nameAsync(item)));

        return named
            .OrderBy(entry => displayOrder(entry.Item))
            .ThenBy(entry => entry.Name)
            .Select(entry => entry.Item)
            .ToList();
    }
}
```

Depends on: nothing.

### 2. `Plugins/Nop.Plugin.CW.Core/Services/Directory/CountryOverrideService.cs` — ADD FILE (new folder)

```csharp
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Data;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.Services.Directory;

/// <summary>
/// nop's country service, with a list in a language that also loads when a name has to be read from the database first
/// </summary>
public class CountryOverrideService : CountryService
{
    #region Ctor

    public CountryOverrideService(IStaticCacheManager staticCacheManager,
        ILocalizationService localizationService,
        IRepository<Country> countryRepository,
        IStoreContext storeContext,
        IStoreMappingService storeMappingService) : base(staticCacheManager,
            localizationService,
            countryRepository,
            storeContext,
            storeMappingService)
    {
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets all countries, in nop's order
    /// </summary>
    /// <remarks>
    /// nop reads the names in the language while it sorts by them. .NET 10 starts such a sort before the names are read,
    /// so the list fails whenever one is not in the cache. Here the names are read first. The list is kept under nop's
    /// own cache key, so nop clears it when a country changes.
    /// </remarks>
    /// <param name="languageId">Language identifier. It's used to sort countries by localized names (if specified); pass 0 to skip it</param>
    /// <param name="showHidden">A value indicating whether to show hidden records</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the countries
    /// </returns>
    public override async Task<IList<Country>> GetAllCountriesAsync(int languageId = 0, bool showHidden = false)
    {
        if (languageId <= 0)
            return await base.GetAllCountriesAsync(languageId, showHidden);

        var store = await _storeContext.GetCurrentStoreAsync();
        var key = _staticCacheManager.PrepareKeyForDefaultCache(NopDirectoryDefaults.CountriesAllCacheKey, languageId,
            showHidden, store);

        return await _staticCacheManager.GetAsync<IList<Country>>(key, async () =>
            await LocalizedNameSortHelper.SortAsync(await base.GetAllCountriesAsync(0, showHidden),
                country => country.DisplayOrder,
                country => _localizationService.GetLocalizedAsync(country, x => x.Name, languageId)));
    }

    #endregion
}
```

Depends on: change 1.

### 3. `Plugins/Nop.Plugin.CW.Core/Services/Directory/StateProvinceOverrideService.cs` — ADD FILE

```csharp
using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Data;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Directory;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Services.Directory;

/// <summary>
/// nop's state service, with a list in a language that also loads when a name has to be read from the database first
/// </summary>
public class StateProvinceOverrideService : StateProvinceService
{
    #region Ctor

    public StateProvinceOverrideService(IStaticCacheManager staticCacheManager,
        ILocalizationService localizationService,
        IRepository<StateProvince> stateProvinceRepository) : base(staticCacheManager,
            localizationService,
            stateProvinceRepository)
    {
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets the states/provinces of a country, in nop's order
    /// </summary>
    /// <remarks>
    /// The names in the language are read before the list is sorted by them, for the reason given in
    /// <see cref="CountryOverrideService.GetAllCountriesAsync" />
    /// </remarks>
    /// <param name="countryId">Country identifier</param>
    /// <param name="languageId">Language identifier. It's used to sort states by localized names (if specified); pass 0 to skip it</param>
    /// <param name="showHidden">A value indicating whether to show hidden records</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the states
    /// </returns>
    public override async Task<IList<StateProvince>> GetStateProvincesByCountryIdAsync(int countryId, int languageId = 0, bool showHidden = false)
    {
        if (languageId <= 0)
            return await base.GetStateProvincesByCountryIdAsync(countryId, languageId, showHidden);

        var key = _staticCacheManager.PrepareKeyForDefaultCache(NopDirectoryDefaults.StateProvincesByCountryCacheKey, countryId, languageId, showHidden);

        return await _staticCacheManager.GetAsync(key, async () =>
            await LocalizedNameSortHelper.SortAsync(await base.GetStateProvincesByCountryIdAsync(countryId, 0, showHidden),
                state => state.DisplayOrder,
                state => _localizationService.GetLocalizedAsync(state, x => x.Name, languageId)));
    }

    #endregion
}
```

Depends on: changes 1 and 2 (its comment points to the country service).

### 4. `Plugins/Nop.Plugin.CW.Core/Infrastructure/NopStartup.cs` — ADD LINES, three blocks

Depends on: changes 2 and 3.

**Block 1 of 3, line 66.** FIND:

```csharp
        services.AddScoped<ISubsidyWordingService, SubsidyWordingService>();
```

REPLACE WITH (the same line and four new ones):

```csharp
        services.AddScoped<ISubsidyWordingService, SubsidyWordingService>();

        //the country and state lists, which can fail in nop when a name is not in the cache
        services.AddScoped<ICountryService, CountryOverrideService>();
        services.AddScoped<IStateProvinceService, StateProvinceOverrideService>();
```

**Block 2 of 3, line 37.** FIND:

```csharp
using Nop.Services.Customers;
```

REPLACE WITH (the same line and a new one):

```csharp
using Nop.Services.Customers;
using Nop.Services.Directory;
```

**Block 3 of 3, line 18.** FIND:

```csharp
using Nop.Plugin.CW.Core.Services.DataBase;
```

REPLACE WITH (the same line and a new one):

```csharp
using Nop.Plugin.CW.Core.Services.DataBase;
using Nop.Plugin.CW.Core.Services.Directory;
```

## 5. Unit tests

I add these to `Tests/CW.Tests` when the change is applied; there is nothing for you to do. They are in `Core/Services/Directory/`: a fixture
with nop's real memory cache and names that can be made to wait, `CountryOverrideServiceTests` and `StateProvinceOverrideServiceTests`,
24 cases.

- **Seen to fail first:** with services that only called nop, the five cases where a name waits failed with the site's own exception.
- **The new code broken on purpose** in five rounds (order, hidden records, cache keys twice, own key): tests failed in every round. The review
  found that two wrong cache keys were not caught; two more tests now catch them.
- **The whole suite in a copy of the repository, in one run:** 2,588 pass (2,564 before). The start-up tests show that the site resolves both
  services and that no service needs itself.
- No view changes, so there is no Razor to compile.

**A fault in my tests of the "Allowance" change, found by the review.** In one run of the whole suite, 15 cases of `SubsidyWordingPagesTests` failed.
The site was never affected: that class set up nop's mapper a second time, which nop's mapper refuses. I had always run the suite in three parts,
where it does not show. **The test class is already corrected in the repository** (one line and a comment), so it is in your next commit whatever you
decide about this spec.

## 6. Test plan on the dev site

You build, restart and sign in as the administrator at store 1. I do the rest, with no other tab of the site open. If Visual Studio stops on this
exception, the fix has failed.

**"First request"** below means: I send *Clear cache* without following the redirect it answers with, and the request under test is the next one.
Otherwise the home page would fill the cache before the test.

**Side effects:** the cache is emptied about ten times. Steve Gates, the manager of store 1, is impersonated once, which writes to the activity log.
No setting, order, cart or address is saved.

| # | Step | Expected |
|---|---|---|
| T1 | The packname import page of the admin area as the first request, three times | It opens each time. This is the page that failed twice before the change |
| T2 | *Addresses › Add new* in the shop as the first request, three times | It opens each time |
| T3 | The states of Australia as the first request, then those of Albania, which has none | Australia's states after "Select state"; for Albania the single entry "Other" |
| T4 | The countries of T2 and the states of T3 against the database | The same records, by display order and then by name |
| T5 | *Clear cache*, impersonate Steve Gates without following the redirect, then open the *add an address* form of the packname checkout for his own packname | It opens |
| T6 | Registration, and *Customer info* as the administrator | They still open, with the countries. They worked before too, so this only checks that nothing broke |
| T7 | The error log since the restart | No "Failed to compare two elements in the array" |

**Not covered on the site:** two published languages. Adding one would change the dev site for everyone. The unit tests cover names that wait and names
in another language.

### 6.1 Results, 2026-12-29

**T1–T5 and T7 pass; T6 in part.** Nothing stopped in Visual Studio, and the log is empty since the restart.

- T1 and T2 opened three times out of three, T5 opened. T3: Australia's 8 states after "Select state"; "Other" for Albania.
- T4: the same 249 countries and 8 states as the database, in the same order.
- **T6:** registration and *Customer info* open, but show no country list: *Country* is switched off in this site's customer settings. So the list was
  not checked on those two pages.
- The cache was emptied twelve times. The impersonation of Steve Gates is ended.

## 7. Documents, updated when it closed

`CLAUDE.md`: §13.4 (the two services), §10.3 (not a copy, but to be checked at each upgrade: can it go?) and §4 (never an async key in `ThenBy`
on .NET 10). The test count in §3.2 (CW.Core) goes up too.
`Subsidy_PackName_Open_Items.md`: item 4.28 closed; `Odoo_Next_Chat_Starter.md` also names it. This file moved to `CWPlans/Deprecated/`.
