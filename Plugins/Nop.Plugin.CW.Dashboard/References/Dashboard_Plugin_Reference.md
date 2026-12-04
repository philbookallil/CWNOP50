# CW Dashboard — Plugin Reference

`Nop.Plugin.CW.Dashboard` (SystemName `CW.Dashboard`, version `2026_12_02_DATA_0.10`). The dashboard was built
2026-11-19 in four phases (working spec and phase records: `CWPlans/Deprecated/CWDashboard_Spec.md`), and its five
report pages on 2026-12-02 in three (`CWPlans/Deprecated/CWDashboard_Reports_Spec.md`).

## 1. What it is

A procurement overview of one store, in the **nop admin area**: spend, open and late orders, packnames, subsidy
credit and the latest orders, filtered by store, site (branch) and period. It is modelled on the "Procurement
overview" mockup without its *Quick actions* row. A second page, *Dashboard settings*, sets per store which sections
show and how they start (the "Dashboard Settings" mockup).

Each group of sections leads to a **report page** (§4.5): the section as a header, a grid of the detail under it, and
an Excel export. There are five: Orders, Spend by site, Spend by category, Open orders and Subsidy.

Store managers use it as well as administrators. A manager sees only their own store and nothing else in the admin
area.

## 2. Decisions

| # | Decision |
|---|---|
| D1 | Users are **store managers and administrators**, in the nop admin area |
| D2 | **Scope: role + own store.** *View own store* takes the store from the user's manager packname (`IMultiStoreService.GetManagerStoreIdAsync`); there is no store picker, and a store id in the request is ignored. *View all stores* adds the picker |
| D3 | **Configured by an administrator, per store**, with nop's store scope (an all-stores default plus *override for this store*). Users only collapse, expand and, where allowed, hide sections |
| D4 | **A separate plugin**: SystemName `CW.Dashboard`, locale keys `Plugins.CW.Dashboard.*`. It has no tables; `DASH_*` is reserved for later sections |
| D5 | **It reads CW.Core through the built DLL** (CLAUDE.md §10.2 Pattern C), like `Integration.Odoo`: `<Reference>` with `Private=false` / `ExcludeAssets=runtime`, `DependsOnSystemNames: ["CW.Core"]`, built after CW.Core in `NopCommerce.sln` |
| D6 | **Approvals, Vending, Insights and Ask (AI) are "to be defined"** and not built. Each can be added later as one section class (§6) |
| D7 | The mockup's "Allowance" is **Subsidy** everywhere (CLAUDE.md §7) |
| D8 | **The landing after admin sign-in does not change.** A manager lands on nop's admin home, which shows only the cards their role allows, and opens the dashboard from the menu |
| O1 | **Spend** is goods plus shipping excl. tax, **before** subsidy and store credit: what the organisation spent, whoever paid it (§5) |
| O2 | **Category** is nop's top-level category of each product, not the subsidy product groups (which only subsidy stores have, and which don't cover every product) |
| O3 | **Site** of a plain (non-packname) order line is the customer's current branch, else "Other" |
| O5 | **The manager** is the customer whose own packname has `Manager = true`; the store is that packname's list's store. A manager of several stores is not supported (`GetManagerStoreIdAsync` returns one) |
| R1 | **Five report pages**, one behind each group of sections: Orders, Spend by site, Spend by category, Open orders, Subsidy (2026-12-02) |
| R2 | **Each report:** the dashboard's own section as its header, nop's admin grid (server-side paging) under it, the dashboard's filters, and *Export to Excel* |
| R3 | **Access is the dashboard's** (§3): a manager sees their own store's reports only. Order numbers link to nop's order page only for `Orders.OrdersView` |
| R4 | **A report reads its figure's SQL** (`DashboardSql`'s line, site and category rules), so its total equals the dashboard figure |
| R5 | **A report follows its sections' *Shown* setting:** while the store shows none of the sections that open it, its page and export answer 404 and its grid no rows. No menu entry for the reports; no column sorting; the header keeps its 10-minute cache and says so; exports stop at 50,000 rows with a notice |

## 3. Access and menu

| Permission | Key | Default role | Gives |
|---|---|---|---|
| View own store | `CW.Dashboard.ViewOwnStore` | none | The dashboard of the user's own store, with no picker. A user with no manager packname sees a "not linked to a store" notice |
| View all stores | `CW.Dashboard.ViewAllStores` | Administrators | The dashboard of any store, with a store picker. It wins over *View own store* |
| Configure | `CW.Dashboard.Configure` | Administrators | *Dashboard settings* |

**Giving a manager access:** create a customer role (locally: *Store managers*, id 9) with only nop's *Access admin
area* (`Security.AccessAdminPanel`) and *View own store*. Then give that role to customers whose packname is a manager.
Every other admin page answers Access denied for them.

**Menu:** a top-level **Statistics** item after nop's *Dashboard*, with *Dashboard* (`/Admin/CWDashboard/Index`) and
*Dashboard settings* (`/Admin/CWDashboard/Settings`). It is not under *CW Admin*, because CW.Core shows its whole
menu only to users who may manage plugins.

## 4. The page

### 4.1 Filters

**Store** (with *View all stores* only), **site** (every branch of the store, or one) and **period**:

| Period | Covers |
|---|---|
| FY to date (default) | The first day of the financial year to today |
| This month | The 1st to today |
| Last 12 months | Eleven whole months and the current one |
| Previous FY | The whole of the previous financial year |

All dates are in the store's time zone (§7.2). The financial year starts in `FinancialYearStartMonth` (July). The
filters reload the page with `storeId`, `branchId` and `period`. A branch of another store reads as "All sites".

### 4.2 Sections

| Section | Shows | Bound to the period |
|---|---|---|
| `InvoicedSpend` (tile) | Spend, and the number of orders it comes from | yes |
| `OpenOrders` (tile) | Orders pending or processing, and how many are late to ship | no: now |
| `Employees` (tile) | Active packnames (group packnames left out). **Only while PackName is on** for the store | no: now |
| `MonthlySpend` | Spend per month: one blue series, a line with an area beneath, every month of the period on the axis; a hidden table of the same figures for screen readers | yes |
| `SpendByBranch` | Spend per site: HTML bars in one colour, the four largest and a grey "Other" (the rest, and lines with no site) | yes |
| `SpendByCategory` | Spend per top-level category: a doughnut of the five largest and a grey "Other", with a legend (name, amount, share) | yes |
| `AttentionBar` | Open orders not shipped `DelayedOrderDays` days after they were placed, or a green "none" line | no: now |
| `SubsidyOverview` | Subsidy credit allocated, used and remaining, % used, and how many packnames have a subsidy. **Only while Subsidy is on** for the store. It covers the **current ordering periods**, not the dashboard period | no: current periods |
| `LatestOrders` | The five newest orders in scope: number, packname ("TEST Alice +1") or customer, site, total, status badge, date | no |

Amounts are in the primary store currency with no tax suffix; the page header says once that they exclude tax. Dates
follow the admin language's culture, as nop's own grids do.

**Order links** (the order numbers of *Latest orders* and of the order reports) are drawn only for a user holding
nop's `Orders.OrdersView`. A store manager gets plain text, since nop would refuse those pages. Every other link goes
to a report (§4.5), which a manager may open.

**Colours:** the data-viz reference palette, light mode (the admin area has no dark mode), defined once as CSS custom
properties at the top of `dashboard.css`; the script reads them from there. The categorical slots are used in fixed
order and never cycled: blue, orange, aqua, yellow, magenta, and grey for "Other". Status colours are kept for status
only (order badges always carry the status name; the attention bar has an icon and a sentence).

### 4.3 How the page loads

`Index` draws the filters and one empty card per section shown (§4.4). `dashboard.js` then asks
`CWDashboard/Section?section=…&storeId=…&branchId=…&period=…` for each card's content, and draws the charts with
Chart.js 4.5.1 (the copy nop ships, `~/lib_npm/chart.js/chart.umd.min.js`). Each card loads on its own: a slow or
failing section doesn't hold up the others, and a failure shows a line of text in that card.

The `Section` action decides the store again exactly as `Index` does, so a manager cannot reach another store through
it. An unknown, switched-off or unavailable section answers 404.

### 4.4 Which sections show, and how they start

1. The store's settings switch a section on or off, and give it a rule (§8): *Always show*, *Expand*, *Collapse* or
   *Optional for user to hide*.
2. The section must have a class (§6) and something to show for the store (`IsAvailableAsync`: Employees needs PackName,
   Subsidy overview needs Subsidy).
3. The user's own last choice applies within the rule (`DashboardSectionView.Resolve`):

| Rule | Controls | The user's choice |
|---|---|---|
| Always show | none | ignored |
| Expand / Collapse | collapse | their last collapse or expand wins over the default |
| Optional for user to hide | collapse and hide | as above, and *Hidden* leaves the section out |

A stored *Hidden* counts only under *Optional for user to hide*. If the store takes the option away, the section shows
again; the choice is kept, not deleted, so it applies again if the option comes back. While the user has hidden any
section, the page offers **Show hidden sections (n)**, which brings them all back and keeps the filters. Collapse
choices are not affected.

The choices are kept per customer in the generic attribute `CW.Dashboard.SectionStates`, as JSON (section →
`Expanded`, `Collapsed` or `Hidden`). They apply in every store, since a section is the same section everywhere.
AdminLTE's card widget fires `collapsed.lte.cardwidget`, `expanded.lte.cardwidget` and `removed.lte.cardwidget` on
the card, and the script posts each to `SaveSectionState` with nop's `addAntiForgeryToken()`. Unknown sections and
states are refused (400) and dropped on read.

### 4.5 Report pages

`CWDashboardReportController` (`/Admin/CWDashboardReport/{Report}`), each report with a page, a `{Report}List` grid
action and a `{Report}Export` action. All three have the dashboard's two view permissions and decide the store again
on every call, so a manager's store id in any of them is ignored.

| Report | Opened from | Header | Grid (fixed order) |
|---|---|---|---|
| `Orders` | *View report* of Invoiced spend, Monthly spend and Latest orders; a month on the monthly chart; a site bar; a site row of Spend by site | Invoiced spend tile, monthly chart | One row per order of the period with a counted line in scope, newest first: order #, placed on, for, site, status, payment, lines, spend (in scope). Its count is the tile's order count. Narrowed by **month** (`month=yyyy-MM`, shown as a removable chip) |
| `Sites` | *View report* of Spend by site; its *Other* bar | Invoiced spend tile, site bars | One row per site, *No site* last, largest first: orders, units, spend, share, average order. A site opens the Orders report for it. An order with lines for two sites counts under both |
| `Categories` | *View report* of Spend by category; a slice or legend entry (*Other*: the report) | Invoiced spend tile, doughnut | One row per top-level category, *Uncategorised* last: products, units, spend, share. A category (`categoryId`, 0 = Uncategorised) lists its products: SKU, units, spend, share of the category, with a chip to go back. An id that is not a live top-level category reads as no filter |
| `OpenOrders` | *View report* of the Open orders tile; the attention bar's *View late orders* (at the late ones) | Open orders tile, attention bar | The orders the tile counts, oldest first: order #, placed on, days waiting, for, site, status, shipping, spend (0 for an order with no counted line), a *Late* badge with its word. *All open / Late to ship only* switch (`lateOnly`). Not bound to the period |
| `Subsidy` | *View report* of the Subsidy overview | Subsidy overview | One row per packname in scope and subsidy in its ordering period, the most used (by share) first, no credit given last: packname, site (its list's branch), subsidy, ordering period (today's occurrence), allocated, used, remaining, % used. Not bound to the period. Closes with the Subsidy switch, since its only section does |

- **Header.** Drawn by the section class and partial the dashboard uses, over the whole period even when the grid is
  narrowed to a month; it is never collapsed or hidden on a report. Its figures keep their 10-minute cache (§7.3) while
  the grid is read live, and the page says so.
- **Filters.** The dashboard's `_Filters` partial, posting back to the report. It keeps the page's own values
  (`categoryId`, `lateOnly`) as hidden fields (`FilterKeep`). A report that reads no period (Open orders, Subsidy) has
  the period as a hidden field only, to return to the dashboard with it (`DashboardReportModel.UsesPeriod`).
  *Back to dashboard* keeps store, site and period.
- **Reaching a report** (`DashboardReportNames`): `Sections` lists the sections that open each report, and a report is
  reachable while the store shows one of them (R5). `ForSection` gives each section's *View report* link; the
  attention bar has none, since its own link opens the late orders. Links from inside a section (bars, legend entries,
  the attention bar's link) carry `data-report`, `data-param` and `data-id`. `dashboard.js` sets their address from the
  page's config div, which holds every report's address with the page's filters, replacing a parameter rather than
  adding it twice. Chart clicks (a month, a slice) use the same addresses.
- **Excel** (`DashboardExcelWriter`, ClosedXML): title lines (report, store, site, the period with its dates for a
  report that reads one, the month, category or *late only* when narrowed, when exported), a header row, then typed
  rows (money `#,##0.00`, dates as dates, shares `0.0%`). Every row the filters select, up to 50,000, with a notice
  when cut.
- **Feature switches** (CLAUDE.md §0.4): the Subsidy report closes with Subsidy (page and export 404, grid no rows, no
  link). The site columns stay when PackName is off: a plain order takes its customer's branch.

## 5. What the figures mean

| Figure | Definition |
|---|---|
| **Spend line** | An order item's price excl. tax, plus its share (by value) of the order's shipping excl. tax less its subtotal discount. Every spend figure sums these lines, so the tile, the monthly chart and both breakdowns describe the same total. Each figure is rounded to cents on its own, so slices added up can be a cent off it; the doughnut's centre therefore shows the period total (the tile's figure), not the sum of its slices |
| Orders that count | In the store; not deleted, not cancelled (40), not refunded (40) or voided (50) |
| Not counted | An exchange's **replacement** item (`ReturnRequestItem.OrderItemId`): left out of the lines and of the order value the shipping is shared over. The order-total discount (`Order.OrderDiscount`): nop stores it incl. tax only |
| Subsidy and store credit | Not deducted: they say who paid, not what was spent |
| Site of a line | The branch snapshot taken when a packname order was placed (`PackNameOrderItem.BranchId`), else the customer's current branch (`CustomerBranch`). A packname order can span sites, which is why the site belongs to the line |
| Category of a line | The top-level parent of the product's first category by display order; deleted categories skipped. A product in none, or under a deleted parent, is in "Other" |
| Open / late to ship | Pending (10) or processing (20) now / of those, not shipped (20) or partly shipped (25) and placed more than `DelayedOrderDays` ago |
| Employees | Active, non-group packnames in the store's live lists (with a site filter: that branch's lists) |
| Subsidy | Global and product-group credit with top-ups, and their use net of returns, from `vw_CORE_SUB_SubsidyPackNameCredit` and `vw_CORE_SUB_ProductGroupPackNameCredit`. Both views hold only assignments in their current ordering period |
| Latest orders | The newest orders with a counted line in scope, whatever the period; their total is that of their lines in scope |

## 6. Code map, and adding a section

```
Nop.Plugin.CW.Dashboard/
├── DashboardPlugin.cs, DashboardDefaults.cs (names, cache key, attribute name)
├── Domain/                DashboardSectionNames (the section list, page order, defaults), DashboardSectionState,
│                          DashboardUserSectionState, DashboardPeriod, DashboardSectionSetting
├── Settings/              DashboardSettings
├── Services/
│   ├── DashboardScopeService            which store the user sees (D2)
│   ├── DashboardSectionSettingsSerializer   the Sections setting ↔ the section list
│   ├── Periods/DashboardPeriodCalculator    period → local dates → UTC
│   ├── Queries/DashboardQueryService, DashboardSql, results   one SQL statement per figure, cached
│   ├── Queries/DashboardContextService   time zone, settings, the period's range and UTC limits (dashboard and reports)
│   ├── Reports/DashboardReportService, DashboardExcelWriter   the report rows (paged, not cached), the export file
│   ├── Preferences/DashboardPreferenceService, DashboardSectionView   the user's choices and the rule
│   └── Security/DashboardPermissionConfigManager
├── Areas/Admin/
│   ├── Controllers/CWDashboardController    Index, Section, SaveSectionState, ShowHiddenSections, Settings, RestoreDefaults
│   ├── Controllers/CWDashboardReportController   the report pages, their grids and exports (§4.5)
│   ├── Factories/DashboardModelFactory      page, settings page, one section
│   ├── Factories/Sections/                  IDashboardSection, one class per section, DashboardFormatter, DashboardOrderDisplay
│   ├── Factories/Reports/                   DashboardReportModelFactory, DashboardReportNames (sections ↔ reports)
│   ├── Models/ (+ Sections/, Reports/), Validators/DashboardSettingsValidator
│   ├── Views/Dashboard/ Index, Settings, _Filters, Sections/_*.cshtml
│   └── Views/DashboardReport/ one view per report, _ReportHeader (title, filters, export), _ReportTop (config div, header row)
├── Infrastructure/        NopStartup, EventConsumer (menu), DashboardLocaleResources
└── Content/Admin/Dashboard/ dashboard.css (palette), dashboard.js (loading, charts, choices, report links),
                           dashboard-reports.js (the report grids' cell renderers)
```

The section classes live under `Areas/Admin/Factories/` because they build view models, which a service may not
reference (CLAUDE.md §5.1).

**To add a section** (approvals, vending, insights, AI questions):

1. Add its name and default rule to `DashboardSectionNames` (its place in the list is its place on the page).
2. Add its title resource (`Plugins.CW.Dashboard.Section.{Name}`) and any text to `DashboardLocaleResources`, and bump
   `plugin.json` to a new `DATA` version.
3. Write the class (`IDashboardSection`) and its partial view under `Views/Dashboard/Sections/`; register the class in
   `NopStartup`; add the view to the `.csproj` (each view needs its own `CopyToOutputDirectory` entry).
4. Give it a column width in `Index.cshtml` (the `columns` map; default full width).
5. If it reads a CW feature, check the switch in `IsAvailableAsync` (CLAUDE.md §0.4).
6. If it opens a report, add it to `DashboardReportNames` (`Sections`, and `ForSection` for a *View report* link).

**To add a report:** its SQL in `DashboardSql`, built on the figure's own CTEs and paged in the statement (`Page`;
rows carry `TotalRows`, `IDashboardPagedRow`); a paged and a capped read in `IDashboardReportService`; its name and
sections in `DashboardReportNames`; the page, grid and export methods in the report factory, each checking
`IsReachableAsync`; the three controller actions; its view (on `_ReportHeader` and `_ReportTop`, with its own
`.csproj` entry); its address on both config divs (`data-{report}-report-url`) if anything links to it by script.

The settings page and the stored settings pick a new section up from `DashboardSectionNames` with no change; stores
that already saved their table get its default rule.

## 7. Data and performance

### 7.1 Queries

Every figure is **one aggregate SQL statement** (`DashboardSql`) run through `INopDataProvider.QueryAsync`, the way
CW.Core runs its procedures. Table names come from `NameCompatibilityManager`. Raw SQL rather than LINQ, because the
monthly chart needs SQL Server's `AT TIME ZONE` to put each order in its local month, and the category breakdown needs
a recursive CTE to find each category's top-level parent. It is written for SQL Server 2016 SP1, like CW.Core's views
(no `STRING_AGG`).

All spend figures share one CTE (`Lines` / `Scoped`, §5). The shipping share is computed at `decimal(38, 12)` and each
figure is rounded to cents once, when it is summed. At the columns' own scale the shares of an order lost a cent
between them.

**Reports** reuse those CTEs and fragments: the category tree (`Tree`, `Categorised`), the open and late conditions
(`OpenOrder`, `LateToShip`), the packnames in scope (`InScope`) and the order row's customer, packname and site
columns (`OrderDetailColumns` / `OrderDetailJoins`). So a report cannot count differently from its figure. Each page
is one statement: `OFFSET … FETCH`, with the report's row count and total spend carried on every row
(`COUNT(*) OVER ()`, `SUM(SUM(Spend)) OVER ()`); the Orders report takes its count from the totals query. A grouped
row is rounded to cents on its own, as the dashboard's breakdowns are, so the rows can add up to a cent off the tile.
Report rows are not cached.

### 7.2 Time zone

The store's time zone is nop's `DateTimeSettings.DefaultStoreTimeZoneId` for the store, else the server's own zone,
which is nop's fallback too. Period boundaries are local midnights converted to UTC with the offset of that date, so
daylight saving is handled. **A live site needs the store's time zone set:** locally neither the store nor the
instance has one, so the dashboard runs on the server's zone (US Eastern on the development machine).

### 7.3 Cache

Each figure is cached for **10 minutes** under `CW.dashboard.{figure}.{store}-{branch}-{period start}-{period end}-{delay
days}`. Nothing clears it when orders change, so the dashboard may be up to 10 minutes behind. A new day, another
financial-year start or another delay threshold is a new key, not a stale one. A report's header uses the same cache,
while its grid and export are read live; a report page can therefore show rows up to 10 minutes newer than its header,
and says so in small print.

## 8. Settings (`DashboardSettings`, per store)

| Setting | Default | Notes |
|---|---|---|
| `Sections` | every section on, with the rule in `DashboardSectionNames` | JSON list of `{ SystemName, Enabled, DefaultState }`. One *override for this store* covers the whole table |
| `FinancialYearStartMonth` | 7 (July) | 1–12 |
| `DelayedOrderDays` | 3 | 1–365 |

The page is the mockup's two columns: the section table (shown, default view state) and the thresholds. Each card
opens with a short explanation (`Settings.Sections.Hint`, `Settings.Thresholds.Hint`; the second added 2026-12-01). The mockup's
*Apply rule set to [stores]* is nop's own store-scope selector. *Restore to defaults* deletes the store's overrides
(the store then follows the all-stores settings); at the all-stores scope it puts the plugin's defaults back. The
mockup lists *Vending Overview* twice, which was taken as a mistake.

A threshold that a store does not override is disabled on the page, and so is not posted (it binds as 0). Its range
rule therefore applies only where the value is saved: at the all-stores scope, or with its override ticked. The page
posts the scope it was opened under, and the controller redraws the page instead of saving when the scope has changed
since.

## 9. Tests

**Unit tests** (`Tests/CW.Tests/CW.Dashboard`, 80 cases): the period maths (financial year either side of July,
another start month, invalid months, months listed, Sydney's two offsets and the skipped hour, narrowing to a month);
the section-settings reading; the scope rule (all stores, a manager whatever is requested, no packname, a non-manager,
a list with no store, no permission); folding breakdowns into "Other" (with each slice's id), percentages, month
labels; the user's choices against the rule; which section opens and reaches which report; a report row's share,
average order and subsidy figures; and the Excel writer (title lines, typed cells, the cut notice). The SQL is not
unit-tested: it needs a database. It was checked against independent SQL on the local data instead.

**Checked on the local site (2026-11-19):**

| # | Case | Result |
|---|---|---|
| T1 | Install | Pass: menu, three permissions |
| T3 | Store picker | Pass: five stores; store 2 brings its two branches |
| T4 | Manager signs in | Pass: lands on nop's admin home; sees *Statistics → Dashboard* only; store 2, no picker; settings, order and customer lists refused |
| T5 | Manager asks for another store | Pass: page and `Section` both ignore it |
| T6 | Figures against independent SQL (store 2, FY to date) | Pass: spend $157.28 over 4 orders (goods $130.00 + shipping $27.28, the cancelled order left out); categories $101.22 / $33.03 / $23.03; 4 open, 4 employees; the delayed count 0 at 3 days and 4 with the cut-off at now |
| T7 | Site filter | Pass in SQL (branch 1 zeros, branch 2 everything, including plain orders through their customer's branch); in the browser only "All sites" was used |
| T8 | PackName and Subsidy off (store 3) | Pass: neither *Employees* nor *Subsidy overview* shows |
| T9 | Store override and *Restore to defaults* | Pass |
| T10 | Rules and user choices | Pass for the administrator and the manager, kept per customer; bad saves answer 400 |
| Layout | 375 px and 1366 px | No horizontal scroll |

**Reports, checked on the local site (2026-12-02)** as the test manager, store 6 demo data, FY to date, against
independent SQL:

| # | Case | Result |
|---|---|---|
| RT1 | Each report's rows and total | Orders 22 rows, $3,989.88 (the tile); October 3 rows, $728.30. Sites: Northside 9 orders / 42 units / $1,440.60 and four more, adding up to the tile. Categories: five, $3,989.89 (a cent over: each row rounded on its own). Open orders 8, 6 late. Subsidy 15 rows, $3,750.00 allocated, $961.33 used (the overview) |
| RT2 | Paging | Orders 15 + 7; open orders 3 + 3 + 2; no gap or repeat |
| RT3 | Filters | Site, period, month, category and *late only* change the grid; the header follows site and period; *Back to dashboard* keeps them |
| RT4 | Manager | Store 6 only; `storeId=1` on pages, grids and exports ignored; no order links |
| RT5 | Export | Every filtered row, typed cells, the right title lines |
| RT6 | Chart clicks | A month, a site bar and a category slice open their report |
| RT7 | Sections switched off, Subsidy off | The report's page and export 404, its grid no rows, no link; the other reports unchanged |
| RT8 | Category products | Add up to their category |
| RT9 | Late only | The attention bar's count, oldest first |
| RT10 | 375 px | No horizontal page scroll; grids scroll inside their card |

**Further checks (2026-12-04)**, same account and data:

| Case | Result |
|---|---|
| The attention bar's *View late orders*, clicked | Opens Open orders at *Late to ship only*: 7 rows, the bar's count that day, oldest first |
| Open orders at 1366 px; Subsidy at 375 px | Every column fits at 1366 px; at 375 px the page is 375 px wide and the grid scrolls in its card |
| Late open orders and Subsidy exports opened in Excel 16 | Open without a repair prompt; dates (`yyyy-mm-dd`), money (`#,##0.00`), days and shares (`0.0%`) are numbers; title lines right; header row frozen |
| Order links with `Orders.OrdersView` (granted to the store-manager role for the check, then removed) | Order numbers link to nop's order page (`/Admin/Order/Edit/{id}`, the right ids) and it opens; once removed, no links and nop's page refused again |
| Unit tests | 80 dashboard cases pass (1,788 in `CW.Tests`) |

**Test data** (the figures above were taken on an earlier local database, since reset; store 2 no longer exists):

- **Demo data** for every section: `CWPlans/TestData/Dashboard_Demo_Data.sql` adds to store 6 (Acme Sports Club
  Store) two sites, a packname list per site with three packnames, four products in the empty top-level categories,
  30 orders over the last 17 months (complete, processing, late to ship, pending, one cancelled, three plain orders)
  and a subsidy in its ordering period, partly used. `Dashboard_Demo_Data_Remove.sql` removes exactly what it added, by
  its markers (`DEMO-*` orders and SKUs, `DEMO_*` site codes, `DEMO …` lists and subsidy). Both are gitignored and
  for development databases only; they copy order 25, its item 29 and product 19, and refuse to run twice. Rows are
  written by SQL, so no nop event fires (no e-mails, approvals or settlement rows). Clear nop's cache after either.
  Checked 2026-12-01: FY to date $3,989.88 over 22 orders, 8 open and 5 late to ship, 16 packnames, five sites,
  five categories, subsidy $3,750 allocated and $961.33 used; *This month*, *Last 12 months* and *Previous FY* all
  have spend.
- **The test manager** (customer 63, role *Store managers* id 9) gets a manager packname in the demo Northside list,
  so their own store is store 6. The e-mail and password are in `CWPlans/TestData/Dashboard_Test_Accounts.md`
  (gitignored). Signing in with `curl` needs a browser User-Agent: nop treats a crawler-like agent as its
  search-engine account and ignores the sign-in cookie.

## 10. Traps

1. **`section` is a Razor directive.** A variable named `section` (`@section.Title`) fails to compile when the page
   is first opened; the build does not catch it.
2. **nop shows a menu leaf only to a user holding *all* its `PermissionNames`** (a parent: any of them). The
   *Dashboard* leaf therefore names the one view permission the current user holds.
3. **A disabled store-scoped input is not posted** (§8).
4. **A failed build can leave a plugin half-updated.** A build that fails on the locked DLL (`MSB3027`, site running)
   still copies the new `plugin.json`. A site started before the next good build runs the old DLL's `UpdateAsync` under
   the new version, so the new text is never installed and nop doesn't run the update again. Stop the site before
   building a plugin whose version changed; if it happened, bump the version again.
5. **Changed `.js` / `.css` needs the WebOptimizer disk cache cleared** (`Presentation/Nop.Web/wwwroot/bundles`,
   CLAUDE.md §9.11). Delete the cached `'js'…` / `'css'…` files by name.
6. **A narrow card** (a quarter of the row) leaves no room for a bar squeezed between two labels: the bar shrank to 2px.
   The site bars therefore put the name and value on one line with the bar beneath, and the category legend sits under
   the doughnut.
7. **nop's grid reads its filters by element id** (`FilterParameter(name)` → `$('#Name').val()`). A report's extra
   filter needs a field with that exact id (`#Month`, `#CategoryId`, `#LateOnly`), and the id is case-sensitive.
8. **A grid action is a door of its own.** Checking the report's reachability on the page and the export is not enough:
   the `…List` action answers a direct post, so each one checks it too (found while testing a store with sections
   switched off).
9. **Emptying `wwwroot/bundles` wholesale deletes nop's tracked `Index.htm`** in that folder (trap 5). Restore it with
   `git checkout -- Presentation/Nop.Web/wwwroot/bundles/Index.htm` before committing, or delete only the cached files.
10. **A section partial is drawn without the page's filters** (it loads through `Section`). A link inside one carries
    `data-report` / `data-param` / `data-id` and gets its address from the page's config div by script; a Razor
    `Url.Action` there would lose the store, site and period.

## 11. Open

- **To be defined (D6):** Approvals (needs an approval workflow), Vending (needs vending data), Insights (rule-based
  cards; the settings mockup's spend-change threshold comes with it) and Ask (AI questions; would send store data to an
  AI provider).
- **Not yet checked against data:** the replacement-line exclusion (no exchange has a replacement order locally), so
  T11 has not run; the reports' *Uncategorised* and *No site* rows (the demo data has neither; seen only as empty).
  T2 (install without CW.Core) and T12 (the cache timing) were not run either. The subsidy overview and the Subsidy
  report were checked on the demo data (§9).
- **Store time zone** must be set on a live site (§7.2).
- **Palette validator** was not run: Node is not installed on the development machine. The colours are the reference
  palette's documented light-mode values, unchanged.
- **Managers of several stores** are not supported (O5).
- **Outside this plugin:** the SSO plugin's four admin menu links carry no permission names, so they show to any
  admin-area user, a store manager included (the pages themselves refuse them). Offered as a separate task.
