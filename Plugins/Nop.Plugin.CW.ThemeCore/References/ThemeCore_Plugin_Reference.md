# CW.ThemeCore, CW.Theme.Standard and the CW.Standard theme — reference

| Piece | What it is | SystemName / folder | Version |
|---|---|---|---|
| `Nop.Plugin.CW.ThemeCore` | The theme framework: per-store accent colours (CSS custom properties), font, corner radius, custom CSS, layout options per storefront section, logos, the Brand Designer and its live preview | `CW.ThemeCore` | `2026_11_19_DATA_1.8` |
| `Nop.Plugin.CW.Theme.Standard` | Settings of the `CW.Standard` theme (page width, header, navigation bar and footer styles, home categories band, quantity box with −/+, square corners) and the theme's own storefront text | `CW.Theme.Standard`, depends on `CW.ThemeCore` | `2026_11_19_DATA_1.7` |
| `Themes/CW.Standard` | The storefront theme | `Presentation/Nop.Web/Themes/CW.Standard` | — |

Ported from 4.90 on 2026-10-29 (`CWPlans/Deprecated/ThemeCore_Port_Spec.md`). Two companion documents sit beside this one:
`CW_Theme_DesignSwap_Guide.md` (how to reskin, how to add a theme) and `CW_ThemeCore_Nop_Upgrade_Checklist.md` (the nop
internals ThemeCore relies on — **run it on every nopCommerce upgrade**).

## 1. How the pieces couple

- **Theme.Standard → ThemeCore:** a `<ProjectReference>` with `Private=false` / `ExcludeAssets=runtime` (`CLAUDE.md` §10.2
  framework exception); it inherits `BaseCwThemeAdminController`, `BaseCwThemeSettingsModel`, `BaseCwThemeSettings`. The
  build leaves a reference copy of ThemeCore in `Plugins/CW.Theme.Standard/refs/` — the same as 4.90, harmless.
- **Theme → plugins:** the theme reads settings **by key** (`standardthemesettings.lightnavbar`, `.squarecorners`,
  `cwthemesettings.logopictureid`, `cwthemesettings.reverselogos`), never by type, so it renders with defaults when
  a plugin is not installed. It renders ThemeCore's `CwSecondLogo` component by name.
- ThemeCore reads no CW.Core feature switch; nothing to check against `Feature_Toggles_Reference.md`.

## 2. What the 5.00 port changed (plugins)

| Change | Where |
|---|---|
| `net10.0`, `SupportedVersions: ["5.00"]`, both projects added to `NopCommerce.sln` | csproj, `plugin.json` |
| `IWebHelper` → `Nop.Services.Helpers` | both plugin classes |
| `IThemeContext` moved from `Nop.Web.Framework.Themes` to `Nop.Services.Themes` | `CwThemeHeadViewComponent`, `ThemeLayoutPageClassFilter` |
| `UpdateAsync` installs the resources only for a `DATA` version (`CLAUDE.md` §6.8) | `CwThemeCorePlugin`; Theme.Standard gained an `UpdateAsync` |
| `Plugins.CW.Theme.Standard.HeaderLinks.GoToCart` — the header's "Go to cart" was hard-coded English. The view reads it with `returnEmptyIfNotFound` and falls back to nop's own cart label, so the theme still renders without the plugin | `StandardThemePlugin`, theme `HeaderLinks` view |
| `StandardThemePlugin` is an `IMiscPlugin`, so `_ConfigurePlugin` gives its page the "Configure" heading and back link | `StandardThemePlugin` |
| The two documents moved into `References/` | — |

Nothing else needed changing: no Mapster profile, no migrations, no `IActionContextAccessor` or `EngineContext`; the
copied `OnePageCheckout` tail in `CwPreviewCheckoutFilter` is identical in 5.00.

## 3. What the 5.00 port changed (theme)

Every view started from its 5.00 counterpart (`DefaultClean` file if it has one, else `Nop.Web/Views`) with CW's change
put back on top. Each view's header comment states what CW changes.

| File | CW change | 5.00 change taken |
|---|---|---|
| `Views/_ViewImports.cshtml` | extra usings, `INopUrlHelper` | `Nop.Web.Models.Boards`, `.News`, `.Polls` removed (those features left core) |
| `Views/Shared/Head.cshtml` | `cw-brand.css` after `styles.css`; Theme.Standard overrides into `:root` | `@using Nop.Services.Themes` (for `IThemeContext`) |
| `Views/Customer/Login.cshtml` | "Returning customer" title outside the `<form>`, no `fieldset` class | email / phone login switcher; in the final 5.00 the phone field and its button render only when `LoginByPhone` is on (rebased again 2026-11-02) |
| `Views/Shared/Components/HeaderLinks/Default.cshtml` | cart link as a button | `IWebHelper` namespace |
| `Views/Shared/Components/SocialButtons/Default.cshtml` | inline SVG per network | Twitter → X; RSS gone; TikTok, Snapchat, Pinterest, Tumblr added (new original SVGs) |
| `Views/Shared/Components/OrderSummary/Default.cshtml` | `.cw-cart-attr` around the checkout attributes | the cart table moved to `_ShoppingCartItems`; vendor list |
| `Footer`, `HomepageCategories`, `Logo`, `NewsletterBox`, `_Header` | — | none (4.90 = 5.00) — copied |
| `Views/Shared/_ProductBox.cshtml` (added 2026-11-19) | the quantity box and its button (setting *Quantity box with −/+*); the add-to-cart text in a `<span>` for the icon | nop 5.00's view as the base (no CW.Core fork of it) |
| `Views/Product/_AddToCart.cshtml` (added 2026-11-19) | the quantity field between − and + (setting *Quantity box with −/+*) | nop 5.00's view as the base (no CW.Core fork of it) |
| `Content/css/styles.css`, `.rtl.css`, `print.css` | one line: `.menu > .menu__item` background `#f5f5f5` (desktop media block, line 7528) | 5.00 `DefaultClean` files |
| `Content/images/` | — (4.90's set was `DefaultClean`'s) | 5.00 `DefaultClean` set (adds `up`/`down`, drops forum / news / poll icons) |
| `Content/css/cw-brand.css` | — | selectors checked against the 5.00 markup (cart, totals, checkout attributes, login, social, nav): all still match. Added: no empty `.cw-cart-attr` box when the store has no checkout attributes (present in 4.90 too) |

`brand-preview/home.html` keeps its poll mock: polls are now the `Misc.Polls` plugin, so a store may still show one.

**On a nopCommerce upgrade:** diff each of the eight rebased views against its new nop counterpart (the header comment names
the CW change), take `DefaultClean`'s new CSS and images, re-apply the `styles.css` line, and re-check `cw-brand.css`
against any markup nop changed.

## 4. Tested (local site, 2026-10-29)

| # | Check | Result |
|---|---|---|
| T1 | Both projects build | 0 errors, 0 warnings from the plugins |
| T2 | Theme.Standard install refused before ThemeCore; both install | Pass |
| T3 | ThemeCore Configure page | Loads; no errors |
| T4 | Live preview: home, category, product, cart, checkout | All five render live (not the mock) with the preview bridge |
| T5 | `CW.Standard` storefront: home, login, register, product, category, cart, wishlist, one-page checkout, account pages, search, sitemap, contact | All 200, no Razor errors, no missing assets |
| T6 | Cart on the 5.00 markup | Pass |
| T7 | Login: titles aligned; email ↔ phone switch | Pass |
| T8 | Footer icons with all eight networks set | All render (test links removed afterwards) |
| T9 | Light nav bar / square corners on and off | `:root` overrides appear and go (reset to off afterwards) |
| T10 | Uninstall Theme.Standard, then reinstall | Uninstall removes its 7 resources and 2 settings; the theme renders every page with the defaults (no `:root` override, radius 8px) and the cart button falls back to nop's "Shopping cart". Reinstall restores both and "Go to cart" |
| T4b | Preview customer's identity never reaches the browser (curl with a browser user agent, preview token for `/cart` and `/onepagecheckout`) | Both previews render the preview customer's 3-line cart; no `Set-Cookie` carries its GUID — the browser gets a fresh empty guest, and a follow-up `/cart` with those cookies is empty |

nop 5.00 note for testing: a **pending uninstall is applied by "Reload list of plugins"** (`PluginController.ReloadList`),
not at startup; a pending install is applied at startup. With curl's default user agent nop answers as its built-in
`SearchEngine` account, so cookie checks need a browser user agent.

**Re-run in this repository on the final 5.00 (2026-11-02).** The work was brought across from the beta checkout; every
nop file it rests on was compared, and only `Views/Customer/Login.cshtml` had changed (§3). Both plugins installed in
order; both Configure pages load with their headings; live preview renders all five pages live, the cart with the
preview customer's three lines; the storefront pages render on CW.Standard with no errors and no missing assets; Login
keeps both titles aligned and, with phone sign-in off, shows no phone field or button. Installing ThemeCore saved its
default settings over the values left from the earlier run in the shared database.

## 4a. Unit tests

`Tests/CW.Tests/CW.ThemeCore/` — 297 cases (2026-11-19), no database or nop engine:

| File | Covers |
|---|---|
| `CwCssSanitizerTests` | always-blocked constructs, the three url() policies, warnings, the size cap; URLs and keywords written with CSS escapes, `)` or escaped quotes in quoted URLs, backslash and other-scheme URLs, `image-set()` / `image()`; escapes that must survive (icon-font code points, escaped digits and colons in selectors) |
| `CwThemeCssServiceTests` | the `:root` block: only 3–8 hex digits are written, the accent-colour switch, the button radius; the corner radius (0, cap); the font faces (static and variable), the fonts URL, an unknown or injected font key writes nothing |
| `CwFontCatalogueTests` | every catalogued woff2 and its OFL.txt is shipped; keys, families, weights and file names are safe in a URL and in CSS; lookup by key |
| `CwPreviewTokenServiceTests` | round trip, other store, expired, tampered, foreign key ring, other purpose, garbage |
| `CwPreviewFramingMiddlewareTests` | `IsSafeOrigin` (no header or CSP injection) and `IsCartOrCheckout` (both `internal` for the tests) |
| `ThemeLayoutServiceTests` | selection with default and stale-value fallback, page classes, saving per store / all stores, overrides |
| `MockBrandGeneratorTests` | presets, base style, shape / intensity / lightness / warmth tweaks, region scoping, valid hex always |
| `BrandRegionsTests` | which fields each preview region may change; every region the Configure page offers is mapped |
| `BrandAiClientTests` | both clients against a fake handler: request shape, key headers, answer parsing, error mapping, the single retry, size cap |
| `CwBrandDesignerServiceTests` | who answers (preset, offline, AI), failures never fall back to the mock, colour validation, region filter, audit |
| `CwBrandAiSettingsServiceTests` | allowed addresses, when a connection counts as set, a key never following a changed provider or address |

## 4b. Custom CSS sanitizer — how it reads the CSS (fixed 2026-10-30)

The first version matched literal text, and the browser decodes CSS escapes before it acts, so `url(\68ttps://…)`,
`@\69mport`, `\75rl(…)`, `image-set("https://…")`, a `)` inside a quoted URL and `url("\\\\host/…")` all got past it.
`CwCssSanitizer` now:

- decodes **escaped letters** in the CSS it writes (an escaped letter means the same as the letter everywhere), so the
  keyword checks see `@import`, `url(`, `javascript`; other escapes stay as written, a kept hex escape always with its
  terminating space;
- reads each URL value the way the browser does before deciding (*data: / same-origin only*): every escape decoded,
  tabs and newlines dropped, ends trimmed, `\` read as `/`; only a relative URL or `data:` is kept, so any other scheme
  and any protocol-relative form is removed;
- matches quoted URLs as strings (a `)` or an escaped quote inside does not end them);
- treats `image-set()`, `-webkit-image-set()` and `image()` as URL holders: removed under *Block*, removed under
  *data: / same-origin only* when a string in them is external;
- catches `javascript` followed by an escaped colon.

## 4c. Settings validated on the storefront (2026-11-02)

Every setting was changed in the admin and measured on the storefront from the browser's computed styles (desktop width,
home, category, product, login and live-preview checkout): the six accent colours, the accent switch, the button radius
(0 = the theme's 5px), the colour check, both logos and the second-logo link, reverse logos, custom CSS with all three
URL policies, the four layouts, square corners, and a per-store override. All apply. Fixed by the run:

| Found | Fix |
|---|---|
| `CW.Standard/Views/Shared/Head.cshtml` registered `styles.css` then `cw-brand.css` with `AppendCssFileParts`, which inserts at the **front** of the list, so the bundle loaded the brand layer **before** nop's base and every base rule of equal specificity won: body text, content links, the success / error / warning bars, error text and side-block titles kept nop's colours (in 4.90 too) | Registered in reverse, with a comment: the page now loads jQuery UI, swiper, `styles.css`, then `cw-brand.css` |
| That new order then let every brand rule beat the base, including ones never seen working. On a desktop width `.header-menu { margin: 6px 0; }` dropped the base's `margin: 0 auto` and the menu sat at the left edge of the page; `a { color }` turned the *Administration* link blue on the dark bar. The first check missed both | `.header-menu` takes `margin: 6px auto`; `.admin-header-links a` inherits the bar's colour. Old and new orders compared by computed style at 1500 px on home, category, product, login, register, contact, search and cart: nothing else moves a page block off centre, the other differences are the brand's own cards, buttons and fields
| Two more from the same order, found on the checkout. Every `select` kept the base's fixed `height: 32px` under the brand's `padding: 10px 12px`, leaving 10 px for the text, so the selected option was cut off (billing address, sort and page size). The base's padding and `min-height` on the step number no longer applied, so its digit sat at the top of the circle, with the base's white right border showing | `select { height: auto; }` in the forms block; `.opc .step-title .number` is a 40 px flex circle with no border. The earlier comparison listed the select padding as brand styling because it compared properties, not whether the text still fit |
| Base blue left on the storefront: the *order details* link after checkout and the order total stayed nop's light blue, because `--accent-blue-color` was overridden rule by rule | `cw-brand.css` maps nop's two accent tokens to `--cws-primary` and `--cws-primary-dark`, so all of the base's accent follows the brand |
| Found on a phone and in the account pages: the header links wrapped over two lines and the cart button touched the edge; a blank band sat above the first cart item, with stray lines around the quantity; dots floated beside the account menu; the footer's *Selected offers* links were centred under a left-aligned title | A rule set for 480 px and below; cart rows reset to the base's stacked layout at 1000 px and below; the account menu's base bullet removed (its left border marks the item); footer blocks left-aligned |
| *Light navigation bar* changed nothing, because the bar is already light; dropdown text and the bar's grey items were not tokens | Replaced by *Dark navigation bar* (`DarkNavBar`, desktop screens only, the `2026_11_06_DATA_1.2` update removes the old setting and resources); `--cws-nav-item-bg` and `--cws-nav-divider` added, and the bar's text colour stops at the dropdowns |
| Brand Designer tweaks "darker" and "warmer" replaced the colours with a preset | `MockBrandGenerator` matches preset keywords as whole words; a changed field now pulses briefly (`cw-changed` in `Configure.cshtml`) |
| Saving the AI card stored every field empty, which turned the connection off: the action's parameter was named `model` and the card posts a field named `Model`, so MVC took it as the parameter's prefix and bound nothing. Unit tests call the service directly and could not see it | Parameter renamed `aiSettings`, with a comment. Groq then saved, tested and generated on the local site (2026-11-09) |

| The login page's *Forgot password?* link kept nop's grey: nop's `.login-page .returning-wrapper .inputs.reversed *` is more specific than the brand rule (in 4.90 too) | `cw-brand.css` targets `.inputs.reversed .forgot-password a`, with its hover |
| An invalid save showed the raw key `admin.common.formerrors`: both admin controllers asked for `Admin.Common.FormErrors`, which nop does not have | `Plugins.CW.ThemeCore.Configure.FormErrors`, installed by the `2026_11_02_DATA_1.4` update |

By design, not faults: the product-box *Add to cart* button also carries `button-2`, so it takes the outline style
(white, primary text and border); the header stacks at mobile widths.

## 4d. Store styling settings (2026-11-19)

Added so a staff member can reproduce a client's existing look from the admin, without a programmer or a designer
(first used for Evolution Safety, whose 4.x store runs on Voyage). Nothing is copied from Voyage.

**CW Theme (ThemeCore, `2026_11_19_DATA_1.8`), per store:**

| Setting | Emits | Notes |
|---|---|---|
| `FontFamily` | `@font-face` rules, then `--cw-font` in `:root` | One of `CwFontCatalogue`: Poppins, Inter, Roboto, Open Sans, Montserrat, Lato (empty = the theme's font). Files are shipped in `Content/Fonts/<key>/` with their `OFL.txt` and served by the store; no request to a font service. Poppins and Lato are static weights (400–700 / 400, 700), the others one variable file for 400–700. A new font: drop its woff2 and licence in a folder and add a line to the catalogue (the csproj copies the whole folder). The rules are written from the catalogue only, never from the setting text. The Configure page loads all six so each dropdown option shows in its own font; the live preview shows a new font after Save |
| `CornerRadius` | `--cw-radius` (0–48 px; 0 = the theme's) | Cards, panels, picture boxes. Live preview follows the slider. *Square corners* (Theme.Standard) still wins |

Both are written whatever *Don't apply accent colours* says (like `ButtonRadius`). The fonts URL goes through
`Url.Content`, so a site under a path base works.

**CW Standard theme (Theme.Standard, `2026_11_19_DATA_1.7`), per store:**

| Setting | Values | Colours used |
|---|---|---|
| `PageWidth` | Standard (default) · Wide | Wide: header, menu, content and footer follow the window up to 1650 px (`min(1650px, 100% − 30px)`), side column 20% / content 78% instead of 25% / 73%. Standard repeats the base's 980 px / 1200 px exactly (`cw-brand.css` *PAGE WIDTH*) |
| `HeaderStyle` | Light (default) · Dark | Dark: the main row (logo, search) in the Dark accent, to the window edges; white top bar |
| `NavBarStyle` | Light (default) · Dark · Brand | Dark / Brand: full-width bar in the Dark / Primary accent, white text (desktop only — below 1001 px it is the drawer) |
| `FooterStyle` | Light (default) · Dark | Dark: columns in the Dark accent, headings in a light shade of the Primary (`--cws-primary-on-dark`), legal bar in the Primary |
| `HomeCategoriesBand` | bool | Featured categories on a full-width band in the Dark accent, white titles |
| `QuantityBox` | bool | A quantity box with −/+ (Success accent): before the add-to-cart button on every product card (the button then adds that quantity), and around the product page's quantity field. Off: nop's card (adds one) and nop's plain field |

`NavBarStyle` replaced the *Dark navigation bar* checkbox: the update writes `navbarstyle = Dark` for every store row
that had `darknavbar = True`, then deletes the old rows and resources (tested with a seeded row). Enums are stored by
name; `Head.cshtml` reads the keys and writes fixed token overrides (the values only pick a branch, never reach the page),
under `html:root` so they beat `cw-brand.css`'s `:root` defaults whatever the order in the page.

**How the theme does it.** `cw-brand.css` has surface tokens whose defaults are the light look — `--cws-header-*`,
`--cws-nav-border` / `-margin`, `--cws-footer-*`, `--cws-legal-*`, `--cws-newsletter-divider`, `--cws-home-band-*`.
Full-width backgrounds (dark header row, nav bar, home band) are a fill-only `border-image` with a `100vmax` horizontal
outset on a `::before` behind the content: an outset adds no scroll width, and the nav bar's `::before` reaches over the
bar's 1px borders (`inset: -1px 0`), which a dark or brand bar makes transparent. The first version used a `box-shadow`
trimmed with `clip-path`; its anti-aliased edges, on a screen with a fractional pixel ratio, let the white page show as
a faint line between the dark row and the bar outside the page width, and it left the bar's border rows uncovered
(both reported on 2026-11-19 and fixed). With every new setting at its default,
store 1's computed styles (header bars, nav, footer, legal bar, text colours) matched the values before the change; the
newsletter divider is an inset shadow so it adds no height when there is none. The new tokens are in `cw-theme.json`'s
AI catalogue.

**Catalog layout "Centred cards"** (`cw-theme.json` → *Catalog screen*, class `cw-catalog--centred`, wireframe
`grid-centred`): flat white product cards (thin border, no shadow) with picture, title, rating, price and buttons
centred, a compact one-line add-to-cart, and subcategories as tiles — a `--cws-tile-bg` tile around a white picture box,
the name under it. Four to a row from 1001 px (the base's catalogue has three; the subcategory grid is floated, so its
row clears move to every 4th). The add-to-cart button gets a cart icon and the wishlist button becomes an outlined star
at the top right of the picture. It applies wherever the product and subcategory grids appear. Roomy and Compact are
unchanged.

**Quantity box with −/+** (`QuantityBox`; named `ProductCardQuantity` until it took the product page too — the
`2026_11_19_DATA_1.6` update moves each store's row to the new key). On the product page CW.Standard's
`Views/Product/_AddToCart.cshtml` (nop 5.00's, one marked change) puts the quantity text field between − and +; the
field keeps nop's name, id and handlers, so the form posts it and nop re-prices on its `input` event, which the script
fires after each −/+ (checked: three `product_quantity_changed` events for three clicks; size M with quantity 2 added
2). The allowed-quantities dropdown is left as nop draws it. On product cards: nop's product box has none: its button posts
`addproducttocart/catalog/{productId}/{cartTypeId}/1`. CW.Standard's `_ProductBox.cshtml` (nop 5.00's, three marked
changes) draws `.cw-qty` (−, a number field, +) and gives the button `data-cw-add-url` instead of nop's `onclick`;
`Content/js/cw-product-box.js` puts the field's value into the route's last segment (a `?forceredirection` query is
kept) and calls `AjaxCart.addproducttocart_catalog`. Below 1 or not a number reads as 1; nop still applies the
product's own minimum and step and shows its warning. Head.cshtml registers the script when the setting is on (product
boxes also arrive by AJAX, where a registration would be lost) with `AddScriptParts`, so it loads after jQuery and
AjaxCart; its handlers are delegated from `document`, namespaced. Checked: + twice then Add posts `…/12/1/3` and the
cart goes from 1 to 4; −, 0 and "abc" stay at 1; the box still works after a sort reloads the grid by AJAX; setting
off renders nop's card and no script.

**Two existing defects fixed on the way (2026-11-19):**

| Found | Fix |
|---|---|
| A store's own layout choice was deleted by the next Save of the Configure page. nop's `nop-override-store-checkbox` draws the box with `Html.CheckBox(name)`, which cannot look up a list item (`LayoutSections[1].OverrideForStore`), so the box always rendered unticked and the Save posted "not overridden" | `Configure.cshtml` draws the layout rows' override boxes by hand (same class, `data-for-input-selector` and `checkOverriddenStoreValue` hook; only for a single store). Checked: the box loads ticked and a plain Save keeps the value |
| The Custom CSS sanitizer removed every `>` as well as `<`, so a child selector (`li.active > a`) silently became a descendant one and matched more than written | Only `<` is removed (what `</style>` / `<script>` need); `>` is CSS. The generated CSS is served as its own file, and the preview inserts a draft with `textContent`. Test `The_child_combinator_is_kept` |

**Worked example — Evolution Safety (store 1 on the local site, 2026-11-19).** CW Theme: Primary `275cab`, tint
`e9eff8`, Dark `262627`, Success `5bc236` (the quantity box's green), button radius 5, corner radius 16, font Poppins,
the live site's logo (white lettering), Catalog screen *Centred cards*. CW Standard theme: page width Wide, header Dark,
nav bar Brand, footer Dark, home categories band on, quantity box with −/+ on. nop settings (store 1): Catalog ›
*Show SKU on catalog pages* on, *Compare products* off; Tax › *Display tax suffix* on. Custom CSS (store one-offs, about 40 lines): breadcrumb in a grey bar; plain 32 px page title (no
accent line); the side column as one grey panel, category rows white with the current one in the primary colour (the
base's dot is `a::before`), subcategory rows indented; the view / sort bar slim and grey with borderless selects;
10 px corners on catalogue cards and tiles (the store's 16 px stays for home tiles and product photos); solid
add-to-cart on cards; home category titles in capitals. Product page (about 40 more lines): no box around the details,
40 px bold title, 32 px price; price, quantity box and Add to cart on one row, the button 52 px tall with a cart icon; wishlist /
compare / email as grey 45 px icon squares (masked icons in place of the two-state sprites; on phones the base makes
each wrapper 80% wide, so the wrappers are reset); the specifications, tags and review headings as full-width
primary-colour bars over bordered bodies; the full description in a light-bordered box (see below);
related / also-purchased headings 26 px. Header search (about 10 lines): one white 50 px box, 8 px corners and a light
border, up to 500 px and centred in the header row, a grey magnifier (masked icon) at the left, the field borderless and
the blue "Search" button inside the box (5 px corners, normal case). The form does not wrap: on phones the base wraps it
and makes the field full width, which dropped the button below the box; the field is `input.search-box-text` with a
zero flex basis, because `cw-brand.css` also targets it as `input[type="text"]` (one element more specific) and a field's
default width otherwise pushed the box past the header padding. Checked side by side
with the live site at 1400 px (home, category with subcategories, product) and at 375 px; no horizontal scroll; the fonts load from the store. Not theme:
the live home's banner slider, "Our commitment" text, contact form and features strip are store content; the live side
menu's +/− expanders are Voyage markup.

**Applied in production by a one-time seed (2026-11-26).** CW.Theme.Standard's `StoreSeeds/EvolutionSafety/` holds
these values in code (settings, the store's theme, the catalogue layout, the Custom CSS, the logo as Base64). On site
start, and when a store is created or renamed, it writes them as the store's own settings to the one store named
"Evolution Safety" (capitals and spaces at the ends ignored), overwriting what it had. It then records
`cw.storeseed.evolutionsafety.appliedtostoreid` (all stores) and never runs again; delete that row and restart to
apply it once more. It does nothing while no store, or more than one, has the name (two are logged as a warning),
or while CW.ThemeCore or CW.Theme.Standard is not installed. It logs a failure instead of stopping the site: nop
rethrows an exception from an `AppStartedEvent` consumer. The marker is written last, so a failed run is completed by
the next start. A failure after the logo is inserted can leave one unused picture in Media.

- **Values:** `EvolutionSafetyStyle.cs` (values only; the Custom CSS is store 1's of 2026-11-26, so a later change to
  store 1's Custom CSS reaches production only if this file is updated too). Logic: `EvolutionSafetySeed.cs`; events:
  `EvolutionSafetySeedConsumer.cs`; registered in the plugin's `Infrastructure/NopStartup.cs`.
- **Trap:** the store is read from `IRepository<Store>` with no cache key, not `IStoreService.GetAllStoresAsync`. On a
  rename, nop clears its store cache from its own consumer of the same `EntityUpdatedEvent<Store>`, in no fixed order,
  so the cached list can still hold the old name.
- **Tests:** `Tests/CW.Tests/CW.Theme.Standard/EvolutionSafetySeedTests.cs` (9 cases). On the local site (store 1
  renamed): applied on the rename without a restart (a few seconds after Save), the same 19 values as before, a later
  change kept across restarts, other stores and the defaults untouched, applied again once the marker was deleted.
- **Go-live:** the production store must be named "Evolution Safety"; after the first start the log has "Evolution
  Safety style applied to store …". Once production has it, the folder can be deleted in a later release.

**Withdrawn from the example (2026-11-26).** Three changes reached every store, not only Evolution, and no settings page
holds them, so they were reverted: the English texts `{0} Ex. GST` / `{0} Inc. GST` and `Add` (nop's `{0} excl tax`,
`{0} incl tax` and `Add to cart` are back), and the "Code:" label before the SKU on product cards (the card's SKU is
nop's again; the resource `Plugins.CW.Theme.Standard.ProductBox.Code` was removed). The local test data went too: the
three "TEST" subcategories and *Show on home page* on categories 1–3. Evolution's wording belongs to a store-specific
language or the CW.Evolution theme, if one is built.

The "Description" heading over the product page's full description was withdrawn the same day. The theme's copies
of `ProductTemplate.Simple` / `.Grouped` were deleted (nop's templates are used again), with their `cw-brand.css`
rules and the resource `Plugins.CW.Theme.Standard.Product.Description`. Store 1's Custom CSS was kept.
`.product-details-page .full-description` had no top border, to join the heading bar. It now has all four edges, so
the description shows as a closed light-bordered box with 35 / 25 px padding. The rules naming `.cw-description-box`
(its margin, and the heading in the grouped title rule) now match nothing; they stay, as they are harmless.

## 5. Open
- Whether `FontFamily` and `CornerRadius` join the Brand Designer's `BrandStyle` (presets and AI answers), and whether
  the live preview should load a draft font before Save.
- Whether uppercase titles, the plain page title and the grey side panel / toolbar (Evolution's Custom CSS) become
  settings, if another store wants them.
- Evolution's live product card also has an outlined **Buy In** button and **EACH** (unit) under the price: 4.x
  Evolution features, not theme; to be ported separately.
- The review stars stay on Evolution's cards and product page (the live site shows none): a review-settings decision,
  not taken yet.
- **Pending — Evolution's cart page (and checkout) not yet compared.** The live site sends guests from `/cart` to its
  login page, so its cart cannot be seen without an Evolution customer account, and none is available yet
  (2026-11-19). When someone with an account can send screenshots of the live cart with a couple of items (desktop and
  phone), compare it with store 1's cart the same way as the home, category and product pages: measure, decide what is
  a setting and what is store Custom CSS, check desktop and phone.
- The search field's placeholder reads nop's "Search store" (the live site: "Search products..."): a language text
  (`Search.SearchBox.Tooltip`), shared by every store using English, so left as it is.
- Evolution's product page: "SKU" stays
  (texts are per language, not per store — a store-specific language was considered and not wanted for now);
  **Enquire Now** and **Data Sheet** are Evolution features; the share icons come from the store's ShareThis plugin,
  not the live site's round icons; Size shows as radio buttons because that test product's attribute is set up that
  way (the live one is a dropdown).


- `IsCartOrCheckout` matches `cart` / `checkout` as any path segment (e.g. `/category/cart`); preview requests only.

- `Themes/CW.StandardTest` is not ported (Voyage-based; `CLAUDE.md` §3.2).
- **Brand Designer AI assistant** — Phase A is built (`Services/BrandDesigner/Ai/`) and passed its tests against Groq on the local site (2026-11-09, spec §8); Claude, Gemini and Ollama are not yet run, and Phase B (AI-written CSS) is not started. The spec is `CWPlans/CW_Theme_AI_Assistant_Spec.md` (Claude, other providers
  and free options). The Configure page's suggestions come from the rule-based
  `MockBrandGenerator`.
- **Carried from the 4.90 build plan** (`CWPlans/Deprecated/CW_Theme_Build_Plans.md`, *Deferred / next steps* and the
  backlogs): whether `CwThemeSettings.LogoPictureId` should give way to nop's own store logo; the CW.Standard
  view-override backlog (waves 1–5, parity with Voyage); the token audit that moves CW.Core's storefront CSS onto
  `var(--cw-*)`; the bulk-order layout section.
- Generated custom CSS lives in the plugin's output folder (`Plugins/CW.ThemeCore/Content/generated/`): a deploy that
  replaces that folder removes every store's custom CSS until its settings are saved again (unchanged from 4.90).

## 6. Documents

| Document | What it is |
|---|---|
| `CW_Theme_DesignSwap_Guide.md` (this folder) | How to reskin and how to add a theme |
| `CW_ThemeCore_Nop_Upgrade_Checklist.md` (this folder) | What to re-check in nop on every upgrade |
| `CWPlans/CW_Theme_AI_Assistant_Spec.md` | The AI assistant, draft |
| `CWPlans/Deprecated/CW_Theme_Build_Plans.md`, `CW_Theme_Live_Preview_Phase3_Spec.md` | How the framework and the live preview were built (4.90, history) |

The other 4.90 theme documents (architecture foundation, layout system plan, live preview phases 1–2, effort estimate,
client overview, AI CSS editor feasibility) were not brought across; they are in the 4.90 source's `CWPlans/`.
