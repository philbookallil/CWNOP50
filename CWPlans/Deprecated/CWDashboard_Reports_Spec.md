# CW Dashboard Reports — Spec (built; retired)

> Status: **approved 2026-12-02 (Q1–Q5 as proposed). All three phases built and approved; retired 2026-12-02** (§9). Extends `Nop.Plugin.CW.Dashboard`
> (`Plugins/Nop.Plugin.CW.Dashboard/References/Dashboard_Plugin_Reference.md`). When built, what survives folds into that
> reference and this draft moves to `CWPlans/Deprecated/` (CLAUDE.md §0.4).

## 1. What the client asked

> Each of the stats charts will lead to a reports page with the details and the Dashboard header (chart) at the top.
> It will end up being a table with a cool header with a graph or chart (based on what is shown in the dashboard).

## 2. Decisions taken (2026-12-02)

| # | Decision |
|---|---|
| R1 | **Five report pages**, one behind each group of dashboard sections (§4): Orders, Spend by site, Spend by category, Open orders, Subsidy |
| R2 | **Each report:** the dashboard's own section (chart or figures) as the header, then nop's standard admin grid (DataTables, server-side paging), with the dashboard's store, site and period filters and an **Export to Excel** button |
| R3 | **Access is the dashboard's**: *View own store* or *View all stores*. A store manager sees only their own store, here as on the dashboard. Order numbers link to nop's order page only for a user holding `Orders.OrdersView` |
| R4 | The reports live **in the same plugin** and read the same figures the same way (`DashboardSql`'s spend line, branch and category rules), so a report's total always equals its dashboard figure |

## 3. Page layout (all five)

```
Procurement overview › <Report name>                     [Store ▾] [Site ▾] [Period ▾]   [Export to Excel]
← Back to dashboard
┌─ header: the dashboard section, as on the dashboard (same partial, same model, same chart) ──────────────────┐
└──────────────────────────────────────────────────────────────────────────────────────────────────────────┘
┌─ table: nop's grid, 15 rows a page by default, the filters above applied ────────────────────────────────┐
└──────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

- The **header** is drawn by the section class the dashboard uses (`IDashboardSection.PrepareModelAsync` and its
  partial), so the chart is the same chart, with no second copy of it. The header is always open: no collapse or hide
  controls on a report.
- The **filters** carry over from the dashboard in both directions (the link passes `storeId`, `branchId`, `period`;
  *Back to dashboard* returns with them). A manager's store id is ignored as on the dashboard.
- The **grid** is nop's `Table` partial (`DataTablesModel`), server-side paged in SQL (`OFFSET … FETCH`), never loaded
  whole into memory. Its order is fixed per report (nop's admin grids do not sort by column). Amounts excl. tax in the
  primary currency; dates in the admin language's format.
- **Export to Excel** (ClosedXML, as CW.Core's packname export): every row the filters select, not only the page shown,
  with a first row naming the report, store, site and period. A cap of 50,000 rows, with a notice when it is reached.
- **Reaching a report from the dashboard:** a *View report* link in the section's card header; the tile itself is a
  link; clicking a chart element opens the report filtered by it (a month on the monthly chart, a site bar, a category
  slice). *Latest orders › View all orders* opens the Orders report instead of nop's order list, for everyone (a
  manager could not open nop's list).

## 4. The five reports

### 4.1 Orders (`Reports/Orders`)

- **From:** Invoiced spend tile, Monthly spend card (or a month on it), Latest orders *View all orders*, a site row of
  the Spend by site report.
- **Header:** the Invoiced spend tile and the Monthly spend chart, side by side.
- **Extra filter:** a month (from the chart), shown as a removable chip.
- **Table:** one row per order with a counted line in scope, newest first.

| Order # | Placed on | For | Site | Status | Payment | Lines | Spend (excl. tax) |
|---|---|---|---|---|---|---|---|

  *For* and *Site* as on the dashboard ("TEST Alice +1"). *Spend* is the order's spend in scope (with a site filter:
  that site's lines only). Cancelled, refunded and voided orders are not listed (they are not spend).

### 4.2 Spend by site (`Reports/Sites`)

- **From:** the Spend by site card or one of its bars.
- **Header:** the site bars.
- **Table:** one row per site with spend in the period (plus *No site*), largest first. Clicking a row opens the
  Orders report for that site.

| Site | Orders | Units | Spend | Share | Average order |
|---|---|---|---|---|---|

### 4.3 Spend by category (`Reports/Categories`)

- **From:** the Spend by category card or one of its slices.
- **Header:** the doughnut.
- **Table, two levels:** first one row per top-level category (*Uncategorised* last), largest first. Clicking a
  category opens the same page filtered to it, where the table lists that category's products.

| Category | Products | Units | Spend | Share |
|---|---|---|---|---|

| Product | SKU | Units | Spend | Share of the category |
|---|---|---|---|---|

### 4.4 Open orders (`Reports/OpenOrders`)

- **From:** the Open orders tile and the attention bar (*View orders*, which today links to nop's list for
  administrators only).
- **Header:** the Open orders tile and the attention bar.
- **Extra filter:** *All open* / *Late to ship only* (the attention bar opens *Late*). Not bound to the period, as on
  the dashboard.
- **Table:** pending and processing orders, oldest first (the most urgent on top).

| Order # | Placed on | Days waiting | For | Site | Status | Shipping | Spend | Late |
|---|---|---|---|---|---|---|---|---|

  *Late* is a badge with its word (a status colour never alone), when the order is past `DelayedOrderDays`.

### 4.5 Subsidy (`Reports/Subsidy`)

- **From:** the Subsidy overview card. **Only while Subsidy is on** for the store; otherwise the page answers 404.
- **Header:** the Subsidy overview (figures and the % used bar).
- **Table:** one row per packname and subsidy in its ordering period, the most used first.

| Packname | Site | Subsidy | Period | Allocated | Used | Remaining | % used |
|---|---|---|---|---|---|---|---|

  Allocated and used include product-group credit and top-ups; used is net of returns (the two credit views, as the
  overview). Not bound to the dashboard period: each subsidy's own ordering period.

## 5. Build

- **Controller:** `CWDashboardReportController` (`Admin/CWDashboardReport/{Orders|Sites|Categories|OpenOrders|Subsidy}`,
  each with a `…List` grid action and an `…Export` action), on `BaseAdminController`, with the dashboard's two view
  permissions. Store decided by `IDashboardScopeService` on every call, the grid and export calls included.
- **Queries:** `IDashboardReportService` beside `IDashboardQueryService`, one paged statement and one count per report,
  built on `DashboardSql`'s existing CTEs (`Lines` / `Scoped`), so the report and its figure cannot drift apart.
  Not cached (each page differs); the header figures keep their 10-minute cache. A report's rows may therefore be
  newer than its header for up to 10 minutes; the page says so in small print. (Alternative: no cache for the header
  on a report page.)
- **Export:** `IDashboardExportService` (ClosedXML), one sheet per report, formatted amounts as numbers with the
  currency format, dates as dates.
- **Views:** `Views/DashboardReport/_ReportLayout.cshtml` (title, filters, back link, export button, header slot, grid
  slot) and one view per report. The dashboard's section partials are reused as headers. Script: the dashboard's
  `dashboard.js` (chart drawing) plus `dashboard-reports.js` for chart clicks, filter chips and the export link; no
  Razor inside a script (§9.14).
- **Dashboard changes:** *View report* links in the five cards' headers, tile links, chart click handlers, Latest
  orders and attention-bar links to the reports. Text resources added; `plugin.json` DATA bump.
- **Feature switches (§0.4):** the Subsidy report closes when Subsidy is off (404, and no *View report* link). The
  site columns stay when PackName is off (a plain order takes its customer's branch).

## 6. Open questions

| # | Question | Proposed answer |
|---|---|---|
| Q1 | Does a report follow its section's *Shown* setting (Dashboard settings)? | **Yes**: a section a store has switched off has no report there either (404), so the settings stay the one place that decides what a store shows |
| Q2 | A Reports entry in the Statistics menu? | **No**: the reports are reached from the dashboard, which carries the filters. One menu entry would need its own filters anyway |
| Q3 | Header cache on a report page | Keep the 10-minute cache and say so (see §5) |
| Q4 | Excel row cap | 50,000 rows, with a notice |
| Q5 | Column sorting | Not in this version (nop's admin grids don't sort); the fixed order per report above |

## 7. Phases

1. **Framework and the Orders report:** report layout, scope and filters, grid plumbing, Excel export, the Orders
   report with its links from the dashboard (tile, monthly chart and month click, Latest orders).
2. **Spend by site and Spend by category:** both reports, bar and slice clicks, the category drill-down.
3. **Open orders and Subsidy:** both reports, the attention-bar link, the Subsidy feature switch.
4. **Wrap-up:** reference document, CLAUDE.md row, this spec retired to `Deprecated/`.

## 8. Test plan

| # | Case | Expected |
|---|---|---|
| RT1 | Each report against independent SQL (store 6 demo data, FY to date) | Row values match; the table's total equals the dashboard figure (spend, site, category, open, subsidy) |
| RT2 | Paging | Page 2 continues page 1 with no gap or repeat; the count matches |
| RT3 | Filters | Store, site, period and month change the table and the header together; *Back to dashboard* keeps them |
| RT4 | Manager | Own store only, a store id in any report, grid or export call ignored; no order links |
| RT5 | Export | The file opens in Excel; every filtered row, not only the page; the filter row is right; amounts are numbers |
| RT6 | Chart clicks | A month, a site bar and a category slice open the report filtered to it |
| RT7 | Subsidy off (store 3 rules) / section switched off | Report and export 404, grid no rows; no *View report* link |
| RT8 | Category drill-down | A category lists its products; their spend adds up to the category's |
| RT9 | Open orders | *Late only* matches the attention bar's count; oldest first |
| RT10 | Layout | No horizontal page scroll at 375 px (the grid scrolls inside its card) and at 1366 px |

## 9. Phase records

### Phase 1 — framework and the Orders report (built and approved 2026-12-02)

**Built** (plugin `2026_12_02_DATA_0.7`):

- **Shared parts.** `IDashboardContextService` (time zone, settings, the period's range and UTC limits, narrowed to a
  month when one is given) is used by the dashboard queries and the reports. `DashboardFilterModel` and the `_Filters`
  partial are shared by the dashboard and the reports. `DashboardModelFactory.PrepareFiltersAsync` and
  `GetShownSectionsAsync` are public.
- **Reaching a report.** `DashboardReportNames` maps each report to the sections that open it. A shown section gets a
  *View report* link in its card header (Orders: Invoiced spend, Monthly spend, Latest orders). A report none of whose
  sections is shown answers 404 (Q1). Latest orders' own link to nop's order list is gone (`Latest.ViewAll` is deleted
  by the update).
- **Month.** `DashboardQuery.Month` narrows the period to that month (`DashboardPeriodCalculator.NarrowToMonth`; a
  month outside the period selects nothing). A click on a point of the monthly chart opens the Orders report for that
  month. The month shows as a chip with a clear link.
- **Header.** The report header shows the dashboard's own section partials over the **whole period**, even when the
  table is narrowed to a month. It keeps the 10-minute cache, and the page says so (Q3).
- **Orders report.** `CWDashboardReportController` has `Orders`, `OrdersList` (grid) and `OrdersExport`, each with the
  dashboard's two view permissions; the scope is decided again on every call. The grid's count comes from the same
  totals query as the tile. The order number links to nop's order page only for a role with `Orders.OrdersView`.
- **Excel.** `DashboardExcelWriter` writes the title lines (report, store, site, period with its dates, month when
  given, when exported), a header row, then the typed rows (money `#,##0.00`, dates as dates). The cap is 50,000 rows,
  with a notice when the export is cut (Q4).

**Tests:** 61 dashboard unit tests (1,672 in `CW.Tests`, all pass). Added: month narrowing (3) and the Excel writer (6).

**Checked on the local site** as the store-manager test account, store 6 demo data, FY to date:

| # | Result |
|---|---|
| RT1 | Orders: 22 rows, $3,989.88, equal to the Invoiced spend tile. October: 3 rows, $728.30. Northside: 9 rows, $1,440.60. Both equal the dashboard's figures |
| RT2 | Pages of 15 + 7 rows, no gap or repeat; the count is 22 |
| RT3 | Site, period and month change the table; the header follows site and period but not the month (by design, above); *Back to dashboard* keeps the filters |
| RT4 | The manager sees store 6 only; `storeId=1` on the page, grid and export is ignored; no store picker; no order links |
| RT5 | The export opens in Excel with every filtered row (22, and 3 for October), numbers and dates typed, and correct title lines. Fixed during the check: with a month, the period line showed the month's dates |
| RT6 | A click on October opens the report for October 2026; clearing the chip returns to the whole period (22 rows) |

| RT10 | At 375 px the page is 375 px wide (no horizontal scroll); filters, export and the header cards stack |

RT7 was checked after phase 2 (below). The order number, date and status columns now stay on one line (found in the
browser check).

### Phase 2 — Spend by site and Spend by category (built and approved 2026-12-02)

**Built** (plugin `2026_12_02_DATA_0.8`):

- **Queries.** `DashboardSql.SitesPage`, `CategoriesPage` and `CategoryProductsPage` group the dashboard's own
  `Scoped` lines. The line CTE now carries the quantity (units). The category rule is shared with the dashboard's
  doughnut through two new fragments, `Tree` (`CategoryTree`) and `Categorised` (`CategorisedLines`), so the report and
  the chart cannot assign a product differently. Each row also carries the report's total spend (its share) and row
  count (paging), so one statement serves a page: `SUM(SUM(Spend)) OVER ()`, `COUNT(*) OVER ()`.
- **Spend by site.** One row per site, then *No site*: orders, units, spend, share, average order. A site's name opens
  the Orders report for that site. An order with lines for two sites counts under both (the page says so).
- **Spend by category.** One row per top-level category, then *Uncategorised*: products, units, spend, share. A
  category's name lists its products (`categoryId`, 0 for Uncategorised), with SKU, units, spend and share of the
  category. The category shows as a chip with a clear link. A change of site or period keeps it (the filter form now
  carries the page's own query values, `FilterKeep`). An id that is not a live top-level category reads as no filter.
- **Chart clicks.** Each slice of a breakdown keeps its id (`DashboardShareItemModel.Id`). A site bar opens the
  Orders report for that site, its *Other* bar the Spend by site report. A doughnut slice or legend entry lists that
  category's products, *Other* the Spend by category report. Links are set by script from the config div, which
  carries every report's address with the page's filters; a parameter is replaced in the address, never added twice.
  Because a site bar opens the Orders report, Spend by site also makes the Orders report reachable
  (`DashboardReportNames.Sections`). *View report* links now follow a separate table, one report per section.
- **Header.** Each report shows the Invoiced spend tile beside its chart (bars or doughnut), the same layout as the
  Orders report.
- **Shared.** The config div, token and header row are one partial (`_ReportTop.cshtml`) for all report pages. The
  grid's search model is now `DashboardReportSearchModel` (with `CategoryId`). Excel exports share one writer method.
  Shares show and export with one decimal ("7.0%", Excel `0.0%`).

**Deviation from §4.2:** a site bar opens the Orders report for that site, not the Spend by site report filtered to
it, which would be a single row. Its *Other* bar and the card's *View report* open Spend by site.

**Tests:** 73 dashboard unit tests (1,684 in `CW.Tests`, all pass). Added: report names and reachability (8), row
share and average order (3), the slice id (1).

**Checked on the local site** as the store-manager test account, store 6 demo data, FY to date:

| # | Result |
|---|---|
| RT1 | Sites: Northside 9 orders / 42 units / $1,440.60, Southside 4 / 26 / $1,186.54, Acme Sports Club 4 / 16 / $608.40, Eastside 3 / 16 / $539.42, Westside 2 / 12 / $214.92. The units and orders equal an independent SQL count; the spend adds up to the tile's $3,989.88 and 22 orders. Categories: Customised Products 3 products / 53 units / $2,273.18, Goods 1 / 15 / $701.65, Clothing & Apparel 1 / 16 / $536.59, Respiratory Protection 1 / 14 / $280.74, Eye & Face Protection 1 / 14 / $197.73. Products and units equal an independent SQL count. Their spend adds up to $3,989.89, a cent over the tile (each row rounded on its own, as on the dashboard) |
| RT3 | Changing the site to Northside on a category's products keeps the category and shows Northside's products |
| RT4 | `storeId=1` on the Sites export is ignored: the file is store 6's |
| RT5 | Sites, categories and a category's products export with their title lines (the category on its own line), numbers typed, shares as `0.0%` |
| RT6 | A click on the Goods slice on the dashboard opens Goods' products; the site bars and legend entries carry the right addresses; a site row opens its orders (Northside: 9, the same as its row) |
| RT8 | Customised Products' three products add up to the category's 53 units and $2,273.18 |
| RT10 | At 375 px the Sites and category-products pages are 375 px wide |

The demo data has no product without a category, so the *Uncategorised* row was seen only as an empty export.

**RT7, checked after phase 2** (2026-12-02) as the store-manager test account. A store-6 override of
`dashboardsettings.sections` was added in the database for each case, the site restarted, and the row deleted
afterwards (store 6 had no override of its own):

| Sections switched off | Result |
|---|---|
| Spend by site, Spend by category | Neither card nor its *View report* link is on the dashboard. Sites and Categories: page 404, export 404, grid no rows (the products grid too). Orders: unchanged, 22 rows |
| Invoiced spend, Monthly spend, Latest orders, Spend by site (everything that opens Orders) | Orders: page 404, export 404, grid no rows. Spend by category still opens, with the doughnut alone as its header |
| none (restored) | Every report, export and grid as before: 22 orders, 5 sites, 5 categories, 3 products |

**Fixed while checking:** the grids (`OrdersList`, `SitesList`, `CategoriesList`, `CategoryProductsList`) did not ask
whether their report was reachable, so a switched-off report still answered its grid's requests. Each now answers no
rows, as its page and export answer 404.

### Phase 3 — Open orders and Subsidy (built and approved 2026-12-02)

**Built** (plugin `2026_12_02_DATA_0.10`):

- **Queries.** `DashboardSql.OpenOrdersPage` picks the orders the tile counts, oldest first. It uses the same
  conditions as `OrderAlerts`, which now share two new fragments, `OpenOrder` and `LateToShip`, so the tile, the bar
  and the report cannot count differently. Each order's spend is the dashboard's spend of its lines in scope, or 0 for
  an order with none (a voided one). `DashboardSql.SubsidyPage` lists one row per assignment of the subsidy credit
  view, plus its product-group credit, for the packnames in scope: the rows the Subsidy overview adds up. The
  `InScope` CTE is now one fragment (`PackNamesInScope`) for both. The period is today's occurrence
  (`subsidy_current_period` with the store's `LocalToday`). Rows run most used first, by share; a row with no credit
  given comes last. An order row's customer, packname and site columns are now one fragment
  (`OrderDetailColumns` / `OrderDetailJoins`) for the Orders and Open orders reports.
- **Paging.** A report paged in SQL has a row type that carries `TotalRows` (`IDashboardPagedRow`). The grouped
  reports, open orders and subsidy rows all use the one paging helper.
- **Open orders.** The page shows pending and processing orders: order #, placed on, days waiting, for, site, status,
  shipping, spend and a *Late* badge with its word. An *All open / Late to ship only* switch sits in the grid card; a
  change of site keeps it, and the export takes it, with a title line for it. The header is the Open orders tile and
  the attention bar.
- **Attention bar.** Its *View late orders* link opens the report at the late orders, for everyone who sees the bar.
  It used to open nop's order list, for administrators only; the bar's `CanViewOrders` and its permission check are
  gone. The bar has no *View report* link of its own; its own link does that job.
- **Subsidy.** The page shows packname, site (its list's branch), subsidy, ordering period, allocated, used, remaining
  and % used (empty when no credit was given). The header is the Subsidy overview. The export gives the period as two
  date columns. The report is reachable only from the overview, which is shown only while Subsidy is on, so the
  feature switch closes it (§0.4 of `CLAUDE.md`).
- **No period.** Both reports read no period. On their pages the period filter is a hidden field
  (`DashboardReportModel.UsesPeriod`, `FilterHidePeriod`), kept only to return to the dashboard. Their exports have no
  period line.
- **Text.** The report note says *figures* instead of *charts* (the Open orders and Subsidy headers have no chart),
  and the bar's link is *View late orders*.

**Tests:** 80 dashboard unit tests (1,691 in `CW.Tests`, all pass). Added: report names and reachability of the two
reports (4) and the subsidy row's remaining and share used (3). The suite was run before the change to the note's text,
which touched no code a test reads.

**Checked on the local site** as the store-manager test account, store 6 demo data (delay threshold 3 days), against
an independent SQL count:

| # | Result |
|---|---|
| RT1 | Open orders: 8 rows (6 processing, 2 pending), equal to the tile. Each spend is the order's goods plus shipping (DEMO-023 $307.02). Subsidy: 15 rows, $3,750.00 allocated and $961.33 used in total, equal to the overview. Mia Thompson 77.9% first, the six unused rows last |
| RT2 | Open orders in pages of 3: 3 + 3 + 2 rows, no gap or repeat; a page past the end is empty with the count still 8 |
| RT3 | Northside: 3 open orders, all late, and the header follows (3 late). *Late to ship only* is kept across a change of site and carried to the export and *Back to dashboard* keeps the period |
| RT4 | `storeId=1` on the open-orders grid and export is ignored (store 6's rows). No order links |
| RT5 | Late-only open orders: 6 rows with title lines (report, store, site, *Orders: late to ship only*, exported on, no period), dates and money typed. Subsidy for Northside: 3 rows, period start and end as dates, % used as `0.0%` |
| RT7 | Store 6 with Subsidy off and the Open orders tile and attention bar switched off (temporary store-6 settings, site restarted, then deleted and restarted again): neither card nor link on the dashboard. Subsidy and Open orders: page 404, export 404, grid no rows. Orders unchanged |
| RT9 | *Late to ship only*: 6 rows, the attention bar's count, oldest first (DEMO-023, 15 days); the bar's link opens it |
| RT10 | At 375 px the Open orders page is 375 px wide; the grid scrolls inside its card |

**Fixed while checking:** the bar's link wrapped onto two lines in a narrow column, and it now stays on one. The
active button of the *All open / Late* switch was hard to see, and it is now filled (`btn-outline-primary`).
