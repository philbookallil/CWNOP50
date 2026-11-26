# Evolution Safety style seed — spec

> Status: approved 2026-11-26 with Q1 = set the theme; **built and tested the same day** (§10), awaiting sign-off.
> Tier 2 (`CLAUDE.md` §0.3).
> What it builds on: the Evolution Safety worked example in
> `Plugins/Nop.Plugin.CW.ThemeCore/References/ThemeCore_Plugin_Reference.md` §4d (store 1 on the local site).

## 1. Goal

When the Evolution Safety store exists in production, it gets the look worked out on the local site, with no one
setting it by hand. The settings, the Custom CSS and the logo are all in code. The seed:

- runs **once per database**, then never again;
- touches **only the store named "Evolution Safety"**, never another store or the all-stores defaults;
- **overwrites** whatever that store already had for the values it sets (decided 2026-11-26);
- works whether the store exists before the code is deployed or is created (or renamed) afterwards.

After it has run, staff own the settings: a later change is never undone by the seed.

## 2. Decisions taken

| # | Decision | Chosen |
|---|---|---|
| D1 | How the store is found | By **name**: "Evolution Safety", spaces at the ends and capitals ignored. "Evolution Safety Pty Ltd" does not match |
| D2 | Values the store already has | **Overwritten** |
| D3 | Where the values live | **All in code**, one class; the logo as a Base64 constant (15 KB PNG, about 20 KB of text) |
| D4 | Public repository (§0.9) | Accepted: the logo and Custom CSS become visible on GitHub. Both are already public on the live site. No secrets are involved |

## 3. What is applied

All values are written as **store-specific** rows for the matched store (the same as ticking *override for this store*
and saving). The values are store 1's on the local site, 2026-11-26.

### 3.1 CW Theme settings (`CwThemeSettings`, CW.ThemeCore)

| Setting | Value | Shown in admin as |
|---|---|---|
| `PrimaryColor` | `275cab` | Primary colour |
| `PrimaryTintColor` | `e9eff8` | Primary tint |
| `DarkColor` | `262627` | Dark colour |
| `SuccessColor` | `5bc236` | Success colour (the quantity box's green) |
| `ButtonRadius` | `5` | Button corner radius |
| `CornerRadius` | `16` | Corner radius |
| `FontFamily` | `poppins` | Font |
| `LogoPictureId` | the picture the seed inserts (§3.4) | Logo |
| `CustomCss` | store 1's Custom CSS, copied verbatim at implementation time (about 11 KB, with the closed description box of 2026-11-26) | Custom CSS |

Not set (the store keeps the defaults): danger and warning colours, second logo and its link, reverse logos, disable
accent colours, Custom CSS URL policy.

### 3.2 Layout (`IThemeLayoutService`, CW.ThemeCore)

| Theme / section | Value |
|---|---|
| `CW.Standard` / `catalog` | `centred` (Centred cards, subcategories as tiles) |

Home, product and checkout keep the defaults.

### 3.3 CW Standard theme settings (`StandardThemeSettings`, CW.Theme.Standard)

| Setting | Value |
|---|---|
| `PageWidth` | `Wide` |
| `HeaderStyle` | `Dark` |
| `NavBarStyle` | `Brand` |
| `FooterStyle` | `Dark` |
| `HomeCategoriesBand` | `true` |
| `QuantityBox` | `true` |

`SquareCorners` is not set (the default, false).

### 3.4 Logo

The live site's logo (white lettering, PNG, 15,189 bytes; local picture 18, SEO file name `evolution-logo`). It is
held as a Base64 constant, decoded at run time and inserted through nop's `IPictureService.InsertPictureAsync`, the
same path as an admin upload. So it is stored wherever the site stores pictures (database or disk). Its id goes into
`LogoPictureId` (§3.1). nop's own `StoreInformationSettings.LogoPictureId` is not touched: CW.Standard draws the CW
Theme logo.

### 3.5 nop settings

| Setting | Value | Admin page |
|---|---|---|
| `CatalogSettings.ShowSkuOnCatalogPages` | `true` | Catalog › Show SKU on catalog pages |
| `CatalogSettings.CompareProductsEnabled` | `false` | Catalog › Compare products |
| `TaxSettings.DisplayTaxSuffix` | `true` | Tax › Display tax suffix |

### 3.6 Not included

- The English texts tried earlier ("Ex. GST", "Add") and the "Code:" label: reverted on 2026-11-26. Locale texts are per
  language, not per store, so they cannot be limited to one store.
- (The store's theme *is* included: `StoreInformationSettings.DefaultStoreTheme` = `CW.Standard` for the store, Q1.)
- Menus, footer columns, topics, the home-page slider and content: store content, not theme configuration.
- Brand Designer AI settings.

## 4. When it runs

A consumer in CW.Theme.Standard tries the seed on three events:

| Event | Why |
|---|---|
| `AppStartedEvent` | The store already exists when the site starts (the usual case after a deploy) |
| `EntityInsertedEvent<Store>` | The store is created while the site runs (admin, or the Odoo store sync) |
| `EntityUpdatedEvent<Store>` | An existing store is renamed to "Evolution Safety" |

Each attempt does this, in order, and stops at the first step that fails:

1. **Already done?** If the marker setting (§5) exists, do nothing.
2. **Both plugins installed?** CW.ThemeCore and CW.Theme.Standard must be installed. If not, do nothing; a later start
   tries again. (On the first start after a deploy, nop installs plugins during the same `AppStartedEvent`, and the
   order of consumers is not fixed.)
3. **Find the store.** Exactly one store whose trimmed name equals "Evolution Safety", ignoring case. Read from the
   store table, not nop's cached store list (§10).
   - None: do nothing, silently. This is the normal state of every other database.
   - Two or more: do nothing, and log a warning that names their ids. The seed never guesses.
4. **Apply** §3 for that store: insert the logo picture, write every setting.
5. **Rebuild the store's CSS.** Clear the settings cache, then `ICwThemeCssFileService.GenerateAsync(storeId)`, the same
   as the Configure page's Save does. Without this the store would keep serving an old generated Custom CSS file.
6. **Write the marker** (§5) and log an information entry: "Evolution Safety style applied to store {id} ({name})".

**Failure never stops the site.** nop rethrows an exception from any `AppStartedEvent` consumer, and the site then
fails to start. The seed catches every exception, logs it as an error with the store id, and writes no marker, so the
next start tries again. A half-applied seed is then completed by the retry, because every write overwrites (D2). The
one thing a retry repeats is the logo insert: a failed run can leave an unused picture behind (§7).

## 5. The marker

One setting on the all-stores scope (store 0):
`cw.storeseed.evolutionsafety.appliedtostoreid`, with the store's id as its value.

- It means "done for this database". Once it exists, the seed never runs again, even if the store is later renamed,
  deleted or recreated.
- It is not shown on any admin page.
- **To run the seed again on purpose**, delete that one setting row (*Settings › All settings*) and restart the site.
  That re-applies everything and overwrites staff changes (D2).

## 6. Code

All in **CW.Theme.Standard**, which already writes `StandardThemeSettings` and references CW.ThemeCore (§10.2 framework
exception), so it can use `CwThemeSettings`, `IThemeLayoutService` and `ICwThemeCssFileService`. No new reference.

| File | Content |
|---|---|
| `StoreSeeds/EvolutionSafety/EvolutionSafetyStyle.cs` | The values of §3 as constants: store name, marker key, every setting, the Custom CSS (a raw string literal) and the logo (Base64). No logic |
| `StoreSeeds/EvolutionSafety/IEvolutionSafetySeed.cs`, `EvolutionSafetySeed.cs` | `TryApplyAsync()`: steps 1–6 of §4. Registered as scoped in the plugin's `NopStartup` |
| `StoreSeeds/EvolutionSafety/EvolutionSafetySeedConsumer.cs` | `IConsumer` of the three events of §4. Calls `TryApplyAsync` inside a try / catch that logs |

- Settings are written with `ISettingService.SetSettingAsync(key, value, storeId, clearCache: false)`, keys built from
  `nameof` as `StandardThemePlugin` already does; one `ClearCacheAsync` at the end.
- The two `EntityXxxEvent<Store>` checks are cheap: once the marker exists, step 1 returns before any other query. Before
  that, a store event that is not about a store named "Evolution Safety" returns at step 3.
- No plugin version bump: no locale resources, settings defaults or migrations change. The code runs as soon as the
  new DLL is deployed.
- Comments describe the code, not this spec (`CLAUDE.md` §7).

**After go-live** the seed has done its job. A later release may delete the `StoreSeeds/EvolutionSafety/` folder and its
registration. The marker row stays harmlessly.

## 7. Risks

| Risk | Effect | Handling |
|---|---|---|
| The production store's name differs ("Evolution Safety Pty Ltd", a typo) | The seed never runs | Confirm the exact name before go-live; check the log for the "applied" entry after the first start |
| The store is renamed *to* "Evolution Safety" months later | The seed runs then and overwrites that store's settings | Acceptable while the seed exists; delete the folder after go-live (§6) |
| A failed run after the logo insert | One unused picture in *Media* | Rare; the retry inserts a new one. It can be deleted by hand |
| Custom CSS depends on theme markup that changes later | Some one-off rules stop matching | Same as typing the CSS by hand; nothing new |
| The seed runs on a developer database whose store happens to have that name | That database gets the look | Intended |

## 8. Open questions

- **Q1 — the theme. Decided 2026-11-26: set it.** The seed writes `StoreInformationSettings.DefaultStoreTheme` =
  `CW.Standard` for the store, so the settings always come with the theme that reads them.
- **Q2 — the Custom CSS text.** It is copied from store 1 when the code is written. Any later change to store 1's Custom
  CSS on the local site will not reach production unless the class is updated too.

## 9. Test plan

### 9.1 Unit tests (`Tests/CW.Tests/CW.Theme.Standard/`)

Moq for the services, no database.

| # | Case | Expected |
|---|---|---|
| U1 | Marker exists | No store lookup, no write |
| U2 | No store named "Evolution Safety" | No write, no marker, no warning |
| U3 | One store named " evolution SAFETY " | Every §3 value written for that store id only; nothing for store 0 or other stores; marker written last |
| U4 | Two stores with the name | No write, no marker, a warning naming both ids |
| U5 | A plugin not installed | No write, no marker |
| U6 | A settings write throws | The consumer logs an error and does not rethrow; no marker |
| U7 | The logo constant | Decodes to bytes that start with the PNG signature; 15,189 bytes |
| U8 | The Custom CSS constant | Passes `CwCssSanitizer` with nothing removed |

### 9.2 On the local site

Before: note store 1's values (they are the Evolution values already), then reset store 1 to the defaults by deleting
its store-specific rows for the §3 settings, and delete `cw.storeseed.evolutionsafety.appliedtostoreid` if present.

| # | Step | Expected |
|---|---|---|
| L1 | Start the site; store 1 is still "Your store name" | Nothing applied; no log entry; no marker |
| L2 | Rename store 1 to "Evolution Safety" in admin (no restart) | Applied straight away: the log has the "applied" entry; the marker holds 1; the storefront shows the Evolution look (header, nav, fonts, logo, centred cards, quantity box, description box) |
| L3 | Compare the settings with the values noted before | Same values, except the logo's picture id (a new picture) |
| L4 | Change the primary colour in admin, restart | The change stays (no second run) |
| L5 | Stores 6 and 7 (Acme, Summit) and the all-stores defaults | Unchanged |
| L6 | Delete the marker row, restart | Applied again; the primary colour goes back to `275cab` |
| L7 | Rename store 1 back to "Your store name"; tidy the extra logo pictures | Back to the starting state |

## 10. Built and tested (2026-11-26)

Files: `Plugins/Nop.Plugin.CW.Theme.Standard/StoreSeeds/EvolutionSafety/` (`EvolutionSafetyStyle.cs`,
`IEvolutionSafetySeed.cs`, `EvolutionSafetySeed.cs`, `EvolutionSafetySeedConsumer.cs`), the plugin's new
`Infrastructure/NopStartup.cs` (order 3001) and `InternalsVisibleTo` for the tests; tests in
`Tests/CW.Tests/CW.Theme.Standard/EvolutionSafetySeedTests.cs`.

**One change from §4 step 3, found in L2.** The first rename in admin did nothing: the seed read the stores through
`IStoreService.GetAllStoresAsync`, which is cached, and nop clears that cache from its own consumer of the same
`EntityUpdatedEvent<Store>`, in no fixed order. The seed now reads `IRepository<Store>` with no cache key, and the U3
test checks it.

| Test | Result |
|---|---|
| U1–U8 (9 cases, U5 twice) | Pass; the whole suite 1,490 |
| L1 start, store not named | Nothing applied, no marker, no log entry |
| L2 rename in admin, no restart | Applied: log "Evolution Safety style applied to store 1 (Evolution Safety)", marker 1. The writes take a few seconds after the Save returns. Storefront: centred cards, Poppins, the new logo, quantity boxes, Custom CSS |
| L3 values | All 19 equal the values before; the logo is a new picture (62); the Custom CSS differs only in line endings (LF); plus the store's theme row |
| L4 change, restart | The change stays |
| L5 other stores | Stores 6 and 7 have no rows; the all-stores defaults are unchanged |
| L6 marker deleted, restart | Applied again (primary colour back, new logo 63) |
| L7 tidy | Store 1 renamed back, its own rows and logo 18 restored, pictures 62 and 63 and their thumbnails deleted, marker deleted |

## 11. Docs to update when it lands

- `ThemeCore_Plugin_Reference.md` §4d: the worked example is also applied by the seed in production (pointer to the
  code folder and the marker).
- This spec is consumed (`CLAUDE.md` §0.4): what survives goes into that reference doc, and this file moves to
  `CWPlans/Deprecated/`.
