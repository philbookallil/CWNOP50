# CW nopCommerce 5.00 — Project Reference for Claude & Contributors

> **Read this document first on every task.** It is the working agreement for all contributors (human and AI) on this codebase.
>
> Adapted on 2026-10-20 from the 4.9 repository's `CLAUDE.md`, and realigned on 2026-10-22 with the latest copy of it
> (the 4.90 source's `CLAUDE.md`, §3.1). The rules are the same; what describes code lists what is in **this** repository.
> §13–§21 (CW.Core) were brought up to date with the 5.00 code on 2026-10-31.

---

## 0. Agent / AI Workflow Rules

These rules govern how Claude and any AI agent must behave on this codebase. They take precedence over any general defaults.

### 0.1 Code Touch Policy

**Claude does not edit source code unless the developer explicitly says it may.** At the **start of each session**,
request permission **once** to modify code directly. Ask a single time per session and abide by the answer for the rest
of that session — do not re-ask after a decision has been made. No answer, or anything short of an explicit yes, is a no.

- **If permission is granted:** you may edit, write, and modify source files to carry out the session's tasks — subject to every other rule here (Approval Gates §0.2, Scope Discipline §0.5, Quality Standards §0.6) and the Cardinal Rule (§2: never modify original nopCommerce code — customisations live in plugins).
- **If permission is denied (or not yet requested):** **Never change the code directly.** Always provide the information and instructions needed to make the change, but leave the programmer to implement it. Do not edit, write, or delete source files in the project folders.
  - **How a change is handed over.** Exact changes the developer can apply as given: the file, the text being replaced
    and the text replacing it — never a description of the change in prose. Each developer's preferred format (and any
    standing exception, such as files Claude may always edit) is in their `CLAUDE.local.md` (§0.10).

### 0.2 Approval Gates

- **Never mark a task complete or indicate work is done without explicit human approval.**
- Do not use sub-agents without user approval.
- Do not commit any changes to the repository. **Commits and pushes are the user's**, even when asked to "add it to
  the repository": prepare it (`.gitignore`, secret scrub, file review) and hand over the exact git commands. Never
  retry a refused push through another tool or the user's terminal (`tasks/lessons.md` #1).

### 0.3 Complexity Tiers

Before starting any task, self-classify its complexity:

**Tier 1 — Simple** (act directly, no plan mode required):
- Single-file change or an obvious fix with a clear, unambiguous solution
- No architectural decisions involved
- Fewer than 3 meaningful steps

**Tier 2 — Complex** (plan mode required):
- 3 or more distinct steps, or touches multiple files or layers
- Involves architectural decisions, new patterns, or new entities
- Requirements are ambiguous or underspecified

### 0.4 Process Rules

- Write a detailed spec or task breakdown upfront for Tier 2 tasks only.
- Ask clarifying questions for Tier 2 tasks, or when a Tier 1 task reveals hidden complexity mid-execution.
- If a Tier 1 task turns out to be more complex than expected, stop and re-classify before continuing.
- If something goes wrong mid-task, stop and re-plan immediately. Do not keep pushing through a broken approach.
- Use plan mode for verification steps on Tier 2 tasks, not just for building.
- **Working documents are consumed, not kept.** An exact-change spec describes a state that stops existing the
  moment it is applied. When work lands, fold what survives — the design, the decisions, the traps, what is
  still open — into **one** document per topic, then **move the originals to
  `CWPlans/Deprecated/`** (never delete them). Do **not** carry a "documents this replaces" list into
  the consolidated file.
- **Specs, plans and phase records live in `CWPlans/`** at the repository root (e.g.
  `CWPlans/CWCore_Port_Reference.md`); superseded ones go in `CWPlans/Deprecated/`. CW.Core's 4.90 documents were
  migrated on 2026-10-31: the references were checked against the 5.00 code and are in `CWPlans/` (the exchanges
  functional guide in `CWDocs/`); finished 4.9 working documents are in `CWPlans/Deprecated/` as history. **Analyses of the earlier versions** (4.1, 4.6,
  4.9 — what they did, and what 5.00 still lacks from them) live in `CWPlans/LegacyVersions/`. A plugin's own reference document — what the plugin is and how it works — stays
  in the plugin's `References/` folder (e.g. `Plugins/Nop.Plugin.ExternalAuth.SSO/References/`).
- **A phase's test plan lives inside that phase's document**, not beside it. One file to hand someone, not two.
- **Check every feature reader against the feature switch before specifying it** (CW.Core features, once ported).
  Any change that reads a feature's data — C#, Razor, JavaScript or SQL — is checked against
  `CWPlans/Feature_Toggles_Reference.md` §1: the entry
  points close when the feature is off (§1.1), and so does every restriction the feature puts on the rest of the
  store (§1.5). SQL is a reader too; subsidy SQL reads the switch from
  `vw_CORE_SUB_StoreSubsidyVariationSetting.SubsidyEnabled`. The test plan includes the feature-off case.

### 0.5 Scope Discipline

> **Read §0.8 first.** While this project is pre-production, §0.8 relaxes the "smallest possible change"
> rule below in favour of getting the design right.

- Focus strictly on the assigned task. Do not improve, refactor, or clean up code that is not directly related to it.
- Do not delete comments or modify code outside the task scope, even if it looks wrong.
- Make every change as small as possible. Avoid introducing unintended side effects.
- Note any problems spotted outside scope for a follow-up task rather than fixing them silently.

### 0.6 Quality Standards

- Find root causes. No temporary fixes or workarounds. Apply the solution a senior developer would.
- For non-trivial changes, pause and ask: *"Is there a more elegant way?"* before implementing.
- If a fix feels hacky, step back: *"Knowing everything I know now, what is the correct solution?"*
- Skip this reflection for simple, obvious fixes — do not over-engineer.

### 0.7 Self-Improvement (Lessons)

Lessons follow a two-stage lifecycle: **capture** in `tasks/lessons.md`, then **promotion** to `CLAUDE.md §24` by the human when validated.

**Capturing a lesson** — after any correction from the user, record it in `tasks/lessons.md`:
```
| # | Mistake | Rule |
|---|---|---|
| 1 | Short description of what went wrong | Concrete rule that prevents it |
```
End the response with:
> ⚠️ New lesson recorded in `tasks/lessons.md` — review for promotion to `CLAUDE.md` when convenient.

**Applying a lesson** — when a past lesson is directly applicable, note it:
> ✅ Lesson applied: *[lesson text]* (`tasks/lessons.md` #N).

A reused lesson is a signal it is stable and ready for promotion.

**Session start** — review `tasks/lessons.md` and `§24 Lessons Learned` for rules relevant to the current task.

This repository keeps two lesson files. **`tasks/lessons.md`** holds the lessons learned on 5.00 (#1–#9 carried over
from 4.9 in short form); new lessons go there. **`tasks/lessons-4.9.md`** holds the 4.9 history, brought across on
2026-10-22 with its own numbers and cited as "4.9 #N", with a **5.00:** note on each lesson whose facts 5.00 changed.
Read it when porting a 4.9 plugin. Lessons about how one developer works with Claude are in that developer's
`CLAUDE.local.md` (§0.10).

### 0.8 Project Stage — pre-production (added 2026-08-14)

**The 5.00 codebase is not in production and has no users.** The 4.1 system is the one serving customers,
and it is untouched by this work. Nothing here can break a live store.

That changes the trade-off. **Getting the design right outweighs avoiding breakage.** In order of priority:

1. **Correct** — the behaviour matches what the business needs
2. **Readable** — a developer meeting the code cold can follow it
3. **Maintainable** — a change lands in one place, not five
4. **Performant** — this will run across many stores against a large database
5. *Then* — not breaking things

**What this permits**, without asking first:

- Redesigning a component rather than patching it, when the existing shape is the reason it keeps breaking
- Deleting dead code, dead properties, dead CSS, and abandoned abstractions on sight
- Changing method signatures, moving logic between layers, renaming for clarity
- Fixing latent bugs found while working nearby, rather than logging them for later
- Reshaping a data access path for performance even when the current one "works" at demo scale

**What it does not permit** — these are unchanged and not up for negotiation:

- **§2 Cardinal Rule.** Never modify nopCommerce core. This is about keeping upgrades a clean drop-in, not
  about avoiding breakage, so pre-production status is irrelevant to it.
- **§0.1 Code Touch Policy** and **§0.2 Approval Gates.** Still ask, still get approval, still no commits.
- **§0.3 Complexity Tiers.** A redesign is Tier 2 and still needs a spec and clarifying questions upfront.
- Silent scope creep. Wide changes are fine; *unannounced* wide changes are not. Say what is being
  changed and why before doing it.

**Revisit this section when the 5.00 system goes live.** At that point §0.5 resumes as written and this
section should be deleted rather than softened — a half-applied version of either rule is worse than
committing to one.

### 0.9 Public Repository (added 2026-10-20)

This repository is pushed to a **public** GitHub repository. Anything committed is readable by anyone, and stays in
the history even after it is removed.

- **Never put real tenant IDs, client secrets, certificates, PFX files, passwords, connection strings or customer
  data in a tracked file.** Test values and seeds use placeholders (`00000000-0000-0000-0000-000000000000`); real
  values are typed in locally and never committed.
- Files that hold real values stay in `.gitignore` — e.g. `SAMLSSOConfig_*.json` and the `miniorange.saml/` vendor
  copy in the SSO plugin, `App_Data/appsettings*.json`, `App_Data/DataProtectionKeys/`.
- Before handing over git commands (§0.2), scan the staged files for secrets and say what was checked.

### 0.10 Shared and personal instructions (added 2026-10-22)

This file is **shared**: it is committed and every developer's Claude reads it. It holds architecture, standards and
code practices, the things that are true on every machine.

What belongs to one developer goes in **`CLAUDE.local.md`** at the repository root. That covers where the reference
sources live (§3.1), the local database and dev-site address, and personal working preferences. The file is in
`.gitignore`, and Claude Code loads it right after this one. Start it from `CLAUDE.local.example.md`, which is committed.

- Never write a personal path, machine name, database name or URL into this file. Name the thing by its role (for
  example "the 4.90 source") and let `CLAUDE.local.md` say where it is.
- If `CLAUDE.local.md` is missing, ask where a reference source is. Do not guess a path.

---

## 1. Project Identity

| Property | Value |
|---|---|
| **Product** | nopCommerce **5.00** customized for CW (rebranded from Total Image Group / TIG). Fix releases **5.00.1** applied 2026-11-11 and **5.00.2** applied 2026-12-03 (§10.6) |
| **Runtime** | .NET **10.0** (`Directory.Build.props`) |
| **Database** | SQL Server (`appsettings.json` → `DataProvider: "sqlserver"`); each developer's local database is in `CLAUDE.local.md` |
| **Solution file** | `NopCommerce.sln` at repo root |
| **Repository** | Public GitHub repository — see §0.9 |
| **Port status** | See §3.2 — one row per plugin, kept current as each lands |
| **Port source** | The 4.90 source: the CW plugins as they stand in 4.9, `CWPlans/`, `CWDocs/` and the 4.9 lessons (§3.1) |

---

## 2. Cardinal Rule

**Never modify the original nopCommerce code. All customisations live in plugins.**

This applies to every project shipped by nopCommerce:
- `Libraries/Nop.Core`, `Libraries/Nop.Data`, `Libraries/Nop.Services`
- `Presentation/Nop.Web`, `Presentation/Nop.Web.Framework`
- `Tests/Nop.Tests`
- Any `Plugins/Nop.Plugin.*` that ships with nopCommerce out of the box

**`Nop.Plugin.ExternalAuth.SSO` is CW-owned**, even though its name follows nop's `ExternalAuth.*` pattern rather than
`CW.*`: every CW rule applies to it, and the ban on editing nop plugins does not. It keeps its name, its SystemName
`ExternalAuth.SSO` and its `Plugins.ExternalAuth.SSO.*` locale keys — a rename would change all three for no gain
(decided 2026-10-20).

**`Nop.Plugin.Payments.NABGateway` is CW-owned** on the same terms: its name follows nop's `Payments.*` pattern, every
CW rule applies to it, and it keeps its SystemName `Payments.NABGateway`, its `Plugins.Payments.NABGateway.*` locale
keys and its `NABXMLTransaction` table (decided 2026-10-23).

**`Nop.Plugin.Integration.Odoo` is CW-owned** on the same terms: its name follows nop's `Integration.*` pattern (nop 5.00
ships no Odoo plugin), every CW rule applies to it, and it keeps its SystemName `Integration.Odoo` and its `Odoo_*` tables;
its locale keys are `Integration.Odoo.*` (decided 2026-10-26; the prefix was `Plugins.Integration.Odoo.*` until
2026-11-17, and the plugin update deletes the rows left under it).

If a customisation seems to require editing one of those projects, stop and re-plan. The correct path is almost always one of:

1. Add or extend a plugin under `Plugins/Nop.Plugin.CW.*`.
2. Override the relevant service — either inside the consuming plugin (feature-local) or in `Nop.Plugin.CW.Core` (shared). See §10.
3. Add a Razor view in the plugin and let the plugin's `ViewLocationExpander` shadow the core view.
4. Add an event consumer (`IConsumer<TEvent>`) instead of patching a service.

Upgrades to nopCommerce must remain a clean drop-in. If a core file has any TIG/CW diff, the upgrade path is broken.

---

## 3. Solution Layout

```
CW_NOP_5/
├── Libraries/              Nop.Core, Nop.Data, Nop.Services              (DO NOT EDIT)
├── Presentation/           Nop.Web, Nop.Web.Framework                    (DO NOT EDIT)
├── Plugins/                nop OOTB plugins (DO NOT EDIT)
│                           + Nop.Plugin.ExternalAuth.SSO (CW-owned — see §2)
│                               └── References/   the plugin's reference document
│                               └── miniorange.saml/  old vendor copy, gitignored, never built — reference only
├── CWLibraries/
│   └── CW.Common           Shared utilities for CW plugins (no domain logic — §11)
├── Tests/Nop.Tests         nop's NUnit tests (DO NOT EDIT)
├── Tests/CW.Tests          Tests for the CW-owned plugins, one folder per plugin (§22 Note A)
├── Build/                  ClearPluginAssemblies.proj
├── Directory.Build.props   Central .NET 10.0 + version metadata
├── CWPlans/                Specs, plans and phase records (Deprecated/ for superseded ones — §0.4)
│   └── LegacyVersions/     Analyses of the 4.1, 4.6 and 4.9 versions and the 4.1 → 5.00 gap list (§0.4)
├── tasks/lessons.md        Captured lessons (§0.7)
├── CLAUDE.local.md         Personal instructions — gitignored (§0.10); template: CLAUDE.local.example.md
└── NopCommerce.sln
```

The reference sources of earlier versions (§3.1) are never committed, never added to `NopCommerce.sln`, and never built
or edited. Where each developer keeps them is in their `CLAUDE.local.md`.

### 3.1 Researching legacy code

| What | Where | Use it for |
|---|---|---|
| **4.90 source** (the port source) | `CLAUDE.local.md` | `Nop.Plugin.CW.Core`, `.CW.Freight`, `.CW.ThemeCore`, `.CW.Theme.Standard` and `CWLibraries/` as they stand in 4.9; their plans (`CWPlans/`) and docs (`CWDocs/`); the 4.9 `CLAUDE.md`, `tasks/lessons.md` and `Tests/CW.Tests` (the CW.Core suite) |
| **5.00 beta port source** | `CLAUDE.local.md` | CW.Core as ported to the 5.00 beta (phases 1–5), `CWLibraries/CW.Common`, the CW.Core suite in `Tests/CW.Tests/Core`, the phase specs in `CWPlans/Deprecated/` and the test data in `CWPlans/TestData/`, its `CLAUDE.md` and `tasks/`. The starting point of the move to the final 5.00 (`CWPlans/CWCore_Final500_Strategy.md`); its `Libraries/` and `Presentation/` are the unmodified beta |
| **4.6 source** | `CLAUDE.local.md` | Where the packname / subsidy port came from (`Nop.Plugin.Jim2.BE` = packnames, `Jim2.Allowances` = subsidies, `Jim2.Common`) |
| **4.1 source** | `CLAUDE.local.md` | Checking original behaviour when a port is suspected of having dropped something (`Nop.Plugin.TIG.Base`, `.Exchanges`, `.Subsidy`, `.CreditNotes`, `.BulkOrdering`) |

All of them are **reference material**: read them, never edit them, never build them here, and never copy a folder
across wholesale. Port deliberately, into the 5.00 patterns (§10.5).

> **Name collision — scope every search.** The same names live in several places: a CW.Core class exists in the 4.90
> source and, once ported, in `Plugins/Nop.Plugin.CW.Core`; `TIG.Exchanges` and `TIG.Subsidy` exist in the 4.1 source.
> Where a reference source sits inside the repository folder, a search from the root hits it too. Search `Plugins/` (and `CWLibraries/`,
> `Tests/`) for 5.00 code and name the reference folder explicitly for legacy code.

> **Rename status (carried from 4.9).** The brand moved from **TIG** to **CW** (Cityweb): `CW.Core`, `CW.Freight`,
> `CW.ThemeCore`, `CW.Theme.Standard` and the `CW.Standard` / `CW.StandardTest` themes use `CW` throughout (namespaces,
> SystemNames, table names, cache keys, permission keys, routes, locale keys, CSS custom properties). The 4.1
> `TIG.NAB.XMLPayment` was already renamed in 4.9 to `Payments.NABGateway` (nop's `Payments.*` pattern, like
> `ExternalAuth.SSO`), so no plugin is left on the `TIG` prefix. Ported plugins arrive already renamed.

### 3.2 Port status

| Plugin | Purpose | Status in 5.00 | Reference doc |
|---|---|---|---|
| `Nop.Plugin.ExternalAuth.SSO` | Single sign-on with Entra ID (OIDC / SAML 2.0) | **Ported** 2026-10-19; reviewed and extended (plugin version `…_DATA_0.12`); unit tests in `Tests/CW.Tests` (94 cases). OIDC and SAML sign-in pass against Keycloak 26 (2026-10-21); Entra still open (§22 Note C) | `Plugins/Nop.Plugin.ExternalAuth.SSO/References/SSO_Plugin_Reference.md` |
| `Nop.Plugin.CW.Freight` | Shipping rate computation: flat-rate methods per store, restricted countries; the methods CW.Core's packname checkout offers | **Ported** 2026-10-26 (`2026_10_26_DATA_1.2`); one installation migration, admin fixes. Unit tests in `Tests/CW.Tests` (8 cases); installed on a local site 2026-10-26 and T3–T7 passed (admin pages, cart shipping estimate) | `Plugins/Nop.Plugin.CW.Freight/References/Freight_Plugin_Reference.md` |
| `Nop.Plugin.CW.Core` | Base CW infrastructure, service overrides, exchanges, subsidies, packnames, admin menu root | **Ported** 2026-10-31 — phases 1–5 on the 5.00 beta, then moved to the final 5.00 (M1–M4), phase 6 (outputs) and phase 7 (regression: 173 of 182 pass, none fail) approved, the deferred fixes applied (`2026_10_31_DATA_0.2`); subsidy expiry reminders added 2026-11-10 (`2026_11_09_DATA_0.2`, `subsidy-system.md` §15); the order approval engine added 2026-11-23 and its screens the same day (`2026_11_24_DATA_0.2`, `Order_Approval_Analysis.md` §10–§13); storefront self-registration with branch, department and subsidy added 2026-12-21, with every new account given a branch address to bill (`2026_12_14_DATA_0.8`, `MultiStore_Management_Reference.md` §8i); one PO number for the whole order, typed at checkout or entered by the approver, added 2026-12-22 (`2026_12_22_DATA_0.9`, `Order_Approval_Analysis.md` §14); in a store linked to Odoo, an order without a packname delivered only to the customer's branch, added the same day (`2026_12_22_DATA_0.11`, `PackName_Order_Shipments.md` §9.0b); a choice of options that Odoo does not sell, such as an archived size, refused wherever a product enters a cart, added 2026-12-28 (`2026_12_28_DATA_0.12`, `Odoo_Plugin_Reference.md` §15); "Allowance" instead of "Subsidy" for the stores that choose it, in the shop, the admin area, the e-mails and the invoices, added the same day (`2026_12_28_DATA_0.13`, `subsidy-system.md` §16; the dev-site run passed 2026-12-29); the country and state lists, which could fail when a name was not in the cache, read by CW.Core's own services since 2026-12-29 (§13.4; nothing to install, the version stays); an order in progress can be returned once a parcel was sent, the days counted from the last parcel, 2026-12-30 (nothing to install; `Exchanges_Returns_CreditNotes_Reference.md` §7); the GST of an order whose discount is limited by subsidy or store credit worked out with the discount given, the checkout refreshes reading the packname lines, the branch caches cleared by a permanent delete, and admin top-ups and saves refused for a switched-off or deleted subsidy, 2026-12-30 (`2026_12_30_DATA_0.14`, `subsidy-system.md` §7); an exchange of a customer of another store finished from the return page, through a one-use link that signs staff in on that store, 2026-12-31 (`2026_12_31_DATA_0.15`, `Exchanges_Returns_CreditNotes_Reference.md` §8.1); cancelling an order after a return of it no longer counts the returned units twice and withdraws the return's store credit, and the cart shows the exchange fees it charges with *Exchanges* off, the same day (`2026_12_31_DATA_0.16`, same reference §9.6); an order deleted without being cancelled gives its store credit back, and only a rejected or cancelled return that put nothing back in stock can be deleted, the same day (`2026_12_31_DATA_0.17`, same reference §8.3 and §9.6); self-registration asks for the department with every registration method, required by default, a store can have its own registration method, and a person registered without a packname gets their branch's address, the same day (`2026_12_31_DATA_0.18`, `MultiStore_Management_Reference.md` §8i). Unit tests in `Tests/CW.Tests/Core` (1,779 cases). §13–§21 describe its 5.00 code | `CWPlans/CWCore_Port_Reference.md`; the feature references in `CWPlans/` (`subsidy-system.md`, `MultiStore_Management_Reference.md`, `Exchanges_Returns_CreditNotes_Reference.md`, `PackName_Order_Shipments.md`, `BulkOrdering_Design.md`, `Feature_Toggles_Reference.md`) |
| `Nop.Plugin.CW.ThemeCore` | Theme framework: accent colours, custom CSS, layout options, logos, Brand Designer with live preview | **Ported** 2026-10-29 (now `2026_11_06_DATA_1.6`); installed on a local site with `CW.Standard` active, Configure page and live preview (home, category, product, cart, checkout) pass. Unit tests in `Tests/CW.Tests` (231 cases; the custom-CSS sanitizer reads CSS the way the browser does, 2026-10-30) | `Plugins/Nop.Plugin.CW.ThemeCore/References/ThemeCore_Plugin_Reference.md` |
| `Nop.Plugin.CW.Theme.Standard` | Settings for the `CW.Standard` theme (dark nav bar, square corners); the theme's own storefront text | **Ported** 2026-10-29 (`2026_11_06_DATA_1.2`), with ThemeCore (§10.2 framework exception, `DependsOnSystemNames`) | ThemeCore reference doc |
| `Themes/CW.Standard` | The CW storefront theme | **Ported** 2026-10-29: its views rebased on the 5.00 views, CSS and images on 5.00 `DefaultClean` | ThemeCore reference doc §3 |
| `Themes/CW.StandardTest` | Placeholder skin built on Voyage | **Deferred** — Voyage is a paid third-party theme and this repository is public (§0.9): decide licence / `.gitignore` before porting. Four of its views have no 5.00 counterpart | 4.90 source |
| `Nop.Plugin.Payments.NABGateway` | NAB Transact XML card payments + payment reports (the 4.1 `TIG.NAB.XMLPayment`) | **Ported** 2026-10-22 (`0.5_DATA`); card data now kept in memory between checkout steps, never in the database. Unit tests in `Tests/CW.Tests` (43 cases); install, Configure, reports and card form tested on a local site; not yet run against the NAB test gateway. Its view folder no longer goes ahead of nop's, which broke nop's payment page in the multi-page checkout (2026-12-22, reference §2.1) | `Plugins/Nop.Plugin.Payments.NABGateway/References/NABGateway_Plugin_Reference.md` |
| `Nop.Plugin.Integration.Odoo` | Odoo 20 (JSON-2 API) ↔ nop: stores, departments, products and branches from Odoo (against the client's `cityweb_estore` addon); orders sent to Odoo through the addon's import, their status read back | **Ported** 2026-10-26, with the CW standards pass; references the built CW.Core DLL (§10.2 Pattern C, `DependsOnSystemNames`). Moved to the `cityweb_estore` addon 2026-11-25; print name (text box and charged "Add Name" checkbox) 2026-11-30 / 12-01; the order send rebuilt on `estore_import_order` with a scheduled task and the status read 2026-12-02; synced products shipped unless Odoo calls them a service 2026-12-03; the status shown on nop's order pages and lists, and each delivery Odoo has done recorded as a nop shipment, 2026-12-04 (P21, reference §9); the API key stored protected with Data Protection and the branch sync saving only real changes 2026-12-11 (P1, P12, reference §10); the department sync saving only real changes, and a shipment recorded from Odoo shipped first and marked delivered some days later, with the con notes in the "Shipped" e-mail, 2026-12-21 (P28, P29, reference §11); in a linked store, an order without a packname goes only to the customer's branch, 2026-12-22 (P18; the rule is CW.Core's, `PackName_Order_Shipments.md` §9.0b); prices converted from Odoo's tax to nop's *Prices include tax* and each product given its tax category, 2026-12-23 (P14, now `2026_12_23_DATA_2.6`, reference §12; **no taxed product syncs until the site's GST is set up**, §12.3); every variant of a product read, however many, and a category, main image or web address that could not be saved tried again at the next sync, 2026-12-24 (P34, P35, reference §13); each colour of a product shown with its own picture, one gallery picture for each different image, 2026-12-28 (P37, reference §14); a variant archived in Odoo no longer sold in nop, its combination kept for past orders and returns, the same day (P36, reference §15; the refusal is CW.Core's); a product moved to another category in Odoo leaves the old one, the categories an admin added kept, 2026-12-29 (P38, reference §16); a product with departments in Odoo hidden, never opened to everyone, when nop cannot give it any, 2026-12-30 (O10, reference §17); an archived department no longer switching off an active one of the same name, the same day (P40, reference §11.7); a delivery address without a name in Odoo made a branch named after its company and city, and one unreadable contact no longer stopping the others, 2027-01-02 (P41, reference §18). Unit tests in `Tests/CW.Tests/Integration.Odoo`. Run on a local site against the client's staging Odoo (sales orders S00139–S00149), except the tax part, the paged read of variants, the variants' pictures, the archived variants, the category moves, the departments nop refuses and the contacts without a name, which ran against a stand-in and are still to be checked on a new staging. The open items are in the reference's §7 | `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`; for a developer new to Odoo, `CWPlans/Odoo_Integration_Guide.md` |
| `Nop.Plugin.CW.Dashboard` | Statistics dashboard in the admin area: spend, orders, packnames, subsidy credit and latest orders of a store, with store / site / period filters; store managers see their own store only; sections configured per store; each user's collapse and hide remembered. Five report pages behind its sections (Orders, Spend by site, Spend by category, Open orders, Subsidy): the section as header, a grid of the detail, Excel export | **New** 2026-11-19, built in four phases; the report pages added 2026-12-02 in three (now `2026_12_02_DATA_0.10`); references the built CW.Core DLL (§10.2 Pattern C, `DependsOnSystemNames`). No tables. Unit tests in `Tests/CW.Tests` (80 cases). Installed on a local site: install, store picker, settings override, feature switches off, the figures and every report against independent SQL, and a store-manager account (own store only, other admin pages refused) all pass. Approvals, Vending, Insights and AI questions are "to be defined" | `Plugins/Nop.Plugin.CW.Dashboard/References/Dashboard_Plugin_Reference.md` |

Update this table as each plugin lands. Coupling rules between them are in §10.2 and apply unchanged.

> Plugins `Misc.WebApi.Frontend`, `Misc.RFQ`, `Misc.Dynamics365`, `Misc.Brevo` are present in source but **not installed** — do not target them for new work.

---

## 4. Tech Stack (Locked Decisions)

| Concern | Choice |
|---|---|
| Web framework | ASP.NET Core MVC + Razor (no Blazor / SPA) |
| ORM / data access | **`IRepository<T>` exclusively** — no EF Core, no Dapper, no custom `DbContext` |
| Migrations | **FluentMigrator**, in each plugin's own `Data/Migrations/` folder |
| Validation (admin models) | **FluentValidation**, nop standard pattern |
| Object mapping | **Mapster** (nop 5.00 replaced AutoMapper) — profiles inherit `Nop.Core.Infrastructure.Mapper.BaseMapperProfile` (an `IOrderedMapperProfile`) and call its `CreateMap<,>()`, never the Mapster API directly. Mapping by hand in a factory is fine for a few fields (the SSO plugin has no profile). **nop's admin profile applies its `ForAllMaps` rules to plugin maps too** (one global Mapster configuration, load-order dependent): a map whose destination is ACL-, store- or discount-supported, localized, a settings model or a `BaseNopModel` can silently lose those members. Never copy a nop model into a CW model that extends it through the mapper — prepare the CW model in place; every CW map is covered by `CWMapperGlobalRulesTests` (add a new map's deliberate ignores to its list). The same goes for a CW model's copy constructor: derive from nop's record copy constructor (`: base(model)`), never copy members by hand |
| Script and style paths | nop 5.00's `AppendScriptParts` / `AddScriptParts` (and the CSS ones) take the app-relative `~/Plugins/...` path and strip its first character: pass the `~/` string, never `Url.Content(...)` (already `/Plugins/...`, it throws *The path in 'value' must start with '/'* when the page renders; the build does not catch it) |
| nop 5.00 options with packnames | Keep **off**: sign-in by phone code (`OtpSettings.LoginByPhoneEnabled`, skips nop's sign-in path and so CW's landing and packname set-up), vendors (`VendorSettings`, stashed packname lines vanish or double), price lists (per-customer prices cached per role), the withdrawal form, auto-cancel of unpaid orders. Decided 2026-10-23 / 2026-10-29; `CWPlans/CWCore_Port_Strategy.md` §7.3 |
| Dependency injection | Register via `INopStartup.ConfigureServices(IServiceCollection)`. Constructor injection only — no `EngineContext.Current.Resolve<T>()` in new code. |
| Caching | `IStaticCacheManager` (distributed cache supported) |
| Sorting by a localized name | **Never an async key in `ThenBy`** (`.ThenBy(async x => await …)`): .NET 10 sorts without waiting for it, and the list fails with "Failed to compare two elements in the array" whenever a name is not in the cache. Read the names first, then sort: `LocalizedNameSortHelper.SortAsync` (CW.Core, `Helpers/`). A single async key in `OrderBy` works |
| Frontend (admin) | jQuery 3.7 + AdminLTE 3.2 + **Bootstrap 4.6** |
| Asset bundling | WebOptimizer (`.scripts` / `.styles` suffixes) |
| Localization | XML resources + Globalize/CLDR |
| Test framework | NUnit 4.6 + AwesomeAssertions 9.6 + Moq 4.20, the same as nop 5.00's `Tests/Nop.Tests` (which adds SQLite). CW tests live in `Tests/CW.Tests` — never in `Tests/Nop.Tests` |

---

## 5. Layered Structure

Every feature follows this layered structure. Do not skip layers or create cross-layer dependencies.

| Layer | Location | Responsibility |
|---|---|---|
| **Domain** | `Domain/` | Plain entity classes inheriting `BaseEntity`. No logic, no dependencies. |
| **Data** | `Data/Mapping/`, `Data/Migrations/` | Schema definition (FluentMigrator builders) and migrations. |
| **Service** | `Services/` | Business logic. Depends on `IRepository<T>` and other services. Always async. |
| **Model** | `Models/` (or `Areas/Admin/Models/`) | View models. Inherit `BaseNopEntityModel` or `BaseSearchModel`. |
| **Controller** | `Controllers/` (or `Areas/Admin/Controllers/`) | Thin — delegates to services, maps to/from models. |
| **View** | `Views/` | Razor pages. Use NopCommerce tag helpers and Bootstrap 4.6 layout. |
| **Business Logic** *(optional)* | `BusinessLogic/` | Orchestrator classes that coordinate multiple services for one workflow. Only for genuine cross-service coordination — see §6.13. |

### 5.1 Layer Dependency Rules

| Layer | May reference |
|---|---|
| `Domain/` | Nothing else from this plugin. Entities, enums and value objects only. |
| `Data/` | `Domain/` |
| `Services/`, `BusinessLogic/` | `Domain/`, `Data/`, other services. **Never `Models/` or `Areas/Admin/Models/`.** |
| `Models/` (public) | `Domain/` types only where genuinely needed |
| `Factories/` (public) | `Models/`, `Services/`. **Never `Areas/Admin/Models/`.** |
| `Areas/Admin/Factories/` | `Areas/Admin/Models/`, `Services/`, and public `Models/` if a screen genuinely reuses one |
| Controllers / Views | Their own area's factories and models |

A service that needs data *from* a form takes an **explicit input record it owns**, never a view model.
Input records live beside their consumer — e.g. `BusinessLogic/Requests/ReturnRequestStatusChangeData`,
mapped from the model by the controller at the boundary.

---

## 6. NopCommerce 5.00 Key Patterns

> Examples that name a CW.Core class (`CWNameCompatibility`, `ExchangeService`, `ExchangesLogic`, …) point at 4.9 code
> until CW.Core is ported; the patterns themselves hold for 5.00. 5.00 differences are listed in §10.5.

### 6.1 Base Classes & Interfaces

| Type | Purpose |
|---|---|
| `BaseEntity` | All domain entities inherit this — provides `int Id` |
| `ISoftDeletedEntity` | Adds `bool Deleted` — use `GetAll...Async` with `showDeleted: false` |
| `ISettings` | Plugin settings (serialised to `Setting` table by store) |
| `ISlugSupported` | Entity has SEO slug support |
| `INameCompatibility` | Maps `Type → table name` for LinqToDB (used in `CWNameCompatibility`) |
| `INopStartup` | Plugin service registration entry point |
| `IRouteProvider` | Register custom routes; `Priority` controls order (higher = earlier) |
| `IWidgetPlugin` | Plugin renders widget zones |
| `BasePlugin` | Plugin install/uninstall/update lifecycle |
| `BaseAdminController` | Base for admin area controllers in CW.Core and plugins that reference it |
| `BasePluginController` | Base for standalone plugin admin controllers |

### 6.2 Data Access

- **Repository pattern:** `IRepository<T>` (from `Nop.Data`) — inject and use `InsertAsync`, `UpdateAsync`, `DeleteAsync`, `GetByIdAsync`, `GetAllAsync`, `GetAllPagedAsync`.
- **LinqToDB queries:** For complex queries, inject `IRepository<T>` and call `.Table` to get an `IQueryable<T>`. Use LinqToDB LINQ extensions.
- **Views/stored procedures:** Accessed via `IRepository<ViewEntity>` where the entity class name maps to a view via `CWNameCompatibility`. The `[NotColumn]` attribute (LinqToDB) marks computed-only properties.
- **Migrations:** FluentMigrator. Each migration class lives in `Data/Migrations/`. Version numbers are managed in `Data/MigrationVersions.cs`.
- **Table naming:** `CW.Core`'s tables use `CWNameCompatibility` (implements `INameCompatibility`). Register in your builder by inheriting `NopEntityBuilder<T>`.

### 6.3 Caching

- NopCommerce uses `IStaticCacheManager` (in-memory) and `ILocker`.
- Cache keys are `CacheKey` objects with typed parameters.
- Cache invalidation is done through `ICacheEventConsumer<T>` — implement one per entity to clear relevant keys when the entity changes.
- CW cache key prefixes: `CW.packname.*`, `CW.subsidy.*`, `CW.departments.*`, `CW.branch.*`, `CW.costcenter.*`, etc. (see §16).

### 6.4 Services Override Pattern

To replace a NopCommerce service, create a class that inherits the NOP service class and overrides methods. Register it in `NopStartup.ConfigureServices` **after** the base registrar (`Order = DependencyRegistrarConstants.OrderAfterBaseRegistrar`):

```csharp
services.AddScoped<ICustomerService, CustomerOverrideService>();
```

Existing examples in CW.Core: `CustomerOverrideService`, `ShoppingCartOverrideService`, `AclOverrideService`, `OrderTotalCalculationOverrideService`, `MessageTokenProviderOverride`.

### 6.5 Model Factory Pattern (Admin)

Admin area follows: **Controller → ModelFactory → Model → View**

- Model factories implement `I<Name>ModelFactory`.
- `SearchModel` extends `BaseSearchModel` (has paging).
- `ListModel<TModel>` extends `BasePagedListModel<TModel>`.
- Controllers call `[HttpPost] ActionResult List(SearchModel)` returning `Json(model)` consumed by a DataTables grid.

### 6.6 Permissions

- Permissions declared in classes implementing `IPermissionConfigManager`.
- Applied to controller actions via `[CheckPermission("permission.key")]` attribute.
- CW.Core's permissions are declared in three classes under `Services/Security/`: `CWPermissionConfigManager`,
  `CreditNotesPermissionConfigManager` and `ExchangesPermissionConfigManager`. The full list is §18.

### 6.7 Events & Notifications

- Publish events via `IEventPublisher.PublishAsync(event)`.
- Consume events by implementing `IConsumer<TEvent>`.
- Notification service: `INotificationService` — `.SuccessNotification()`, `.ErrorNotification()`, `.WarningNotification()`.

### 6.8 Localization

- `ILocalizationService` for translating resource strings.
- In views: `@T("Resource.Key")`.
- Strings installed/uninstalled in plugin lifecycle via `_localizationService.AddOrUpdateLocaleResourceAsync(...)`.
- **A CW plugin installs its resources from `UpdateAsync` only when the new `plugin.json` version contains `DATA`**
  (e.g. `2026_10_21_DATA_0.10`; `SSOAuthenticationMethod.UpdateAsync`, and `CWCorePlugin.UpdateAsync` in 4.9). A change
  that adds or renames a resource bumps the DATA version and runs the plugin update; a rebuild or restart does not
  install it and the key renders as lowercased text. The installer only adds and updates — a deleted resource's row is
  removed by hand (SQL) or by an explicit delete in `UpdateAsync`. CW.Core's SQL objects (views, functions, the history
  procedure) are recreated by the same update (`ICWDatabaseService.UpdateDatabaseScriptsAsync`, 4.9).

### 6.9 Activity Log

- `ICustomerActivityService.InsertActivityAsync("SystemKeyword", description, entity)`.
- Log types installed during plugin install (see `CWCorePlugin.InstallActivityLogTypesAsync`).

### 6.10 Settings (per-store)

- Implement `ISettings`. Load with `ISettingService.LoadSettingAsync<T>(storeId)`.
- Save with `ISettingService.SaveSettingAsync(settings, storeId)`.
- CW main settings class: `MultiStoreSettings`.

### 6.11 Widget Zones & View Components

- `IWidgetPlugin.GetWidgetZones()` returns zones where the plugin renders.
- Rendering is done via `ViewComponent` classes.
- `CWCorePlugin` renders to zones: `PublicWidgetZones.HeaderLinksAfter`, and several `CWWidgetsZones.*` constants defined in `Constants/` folder.

### 6.12 View Location Expander

CW.Core's `ViewLocationExpander` puts the nine locations of `ViewsPathsRegistry` (`~/Plugins/CW.Core/Views/...` and `~/Plugins/CW.Core/Areas/Admin/Views/...`) ahead of the theme's and nop's, so a CW view with the same name as a nop view replaces it (§10.4). The list is fixed; there is no runtime registration (the unused `ViewPathsRegistrar` was removed in the move to the final 5.00). `ViewLocationExpanderTests` pins the order.

### 6.13 Business Logic / Orchestrator Classes

A `Service` (§5) owns one entity/domain and its data-access rules. A **Business Logic** class is different: it exists only to coordinate *multiple* services to execute one workflow (e.g. impersonation, return-request status transitions) that doesn't belong to any single entity's service.

**When to use one:**
- The workflow genuinely calls into 3+ services/domains to do one job.
- Skip it if the "logic" is a single call or a trivial condition — put that directly in the controller, or on the one service it actually belongs to. A class that only wraps one dependency and one `if` is not a business logic class.

**Rules:**
- Lives in the plugin's `BusinessLogic/` folder.
- **Must have an interface**, following the same `IFooLogic` / `FooLogic` convention as every other service — no exceptions. This is what makes it mockable under NUnit + Moq (§4), consistent with the rest of the codebase.
- Registered in `NopStartup.cs` as `services.AddScoped<IFooLogic, FooLogic>()`, same as any other service — never as a bare concrete type.
- Consumed only by **controllers** (or other services), never `@inject`ed directly into a Razor view. Views must go through the Controller → ModelFactory → Model → View pattern (§6.5); injecting business logic into a view bypasses that pattern.

Existing examples in CW.Core: `ICustomersLogic`/`CustomersLogic` (impersonation), `IExchangesLogic`/`ExchangesLogic` (return/exchange workflow orchestration).

---

## 7. Code Conventions

- **File-scoped namespaces**: `namespace Nop.Plugin.CW.MyPlugin.Services;` (no braces).
- **Async-first**: every public service method returns `Task` / `Task<T>` and uses the `Async` suffix.
- **Constructor injection only**; fields are `protected readonly` and `_camelCase`.
- **`ImplicitUsings` enabled** — do not add `using System;`, `using System.Collections.Generic;`, etc. unless needed for disambiguation.
- **`record` for view models**: `public record MyModel : BaseNopEntityModel`.
- Naming: `IFooService` / `FooService`, `IFooModelFactory` / `FooModelFactory`, `FooOverrideService` for overrides.
- `#region` sectioning for classes with more than ~3 members, in this order: **`Fields` → `Ctor` → `Utilities` → public method region(s)**. **Visibility is the primary axis, topic the secondary one:** all protected/private helpers stay inside the single `Utilities` region, and when that region grows large it is subdivided with **nested** regions by topic rather than promoted to top level (see `ExchangesLogic`). Public methods are grouped into named top-level regions by domain slice (see `ExchangeService`). Avoid a `Miscellaneous` region — if members have no obvious home, they usually belong in an existing region. Protected/private helpers come *before* the methods that use them (see `ExchangeService`, `ReturnCaseService`). Larger services may split the public methods into several named regions (`#region Cases`, `#region Lines`, ...) rather than one `#region Methods`.
- Full XML doc comments on public APIs (matches nop core style).
- Nullable reference types: enabled in `CW.Common`; new CW plugins should opt in (`<Nullable>enable</Nullable>`).
- **Source comments describe the code and its hazards in their own terms** — never a phase number, change number,
  gap-analysis code, document name or dated note. Working documents are consumed and moved to `Deprecated/` (§0.4); a
  comment that cites one outlives it, and a reviewing developer will not read the specs anyway.
- **Terminology — "subsidy", never "allowance"** (decided 2026-11-16). The employee's entitlement is the **subsidy**
  everywhere: storefront and admin text, e-mails, language resources, message tokens, identifiers, comments and documents.
  "Allowance" was 4.6's name for it (`Jim2.Allowances`) and is not part of this system; it appears only where a legacy
  name is cited (a 4.6 class or plugin). Never propose it, and replace any you find. **One exception, asked for by the manager
  (2026-12-28):** a store can read "Allowance" instead (`MultiStoreSettings.SubsidyWordingId`). Texts are still written with "subsidy";
  the word is changed when a text is shown (`subsidy-system.md` §16). Only the wording classes and their tests name the other word.
  A person must never read a fixed text with the word: use a language resource, or `ISubsidyWordingService.ApplyAsync`.
- **Locale resource keys** follow the pattern `Plugins.CW.{PluginName}.Fields.{PropertyName}`. Exception:
  `ExternalAuth.SSO` keeps `Plugins.ExternalAuth.SSO.*` (§2); its strings live in `Infrastructure/SsoLocaleResources.cs`.
- **Table names** follow a per-plugin prefix pattern `{PLUGIN_ABBREVIATION}_{EntityName}` (e.g., `CORE_EX_CreditNote`, `CORE_SUB_Subsidy` for `CW.Core`). This changed during the TIG→CW rename: previously every plugin shared one company-wide `TIG_` prefix; now each plugin uses its own short abbreviation (`CW.Core` uses `CORE_`) so table names won't need to change again if the company brand changes. `Payments.NABGateway` keeps the unprefixed `NABXMLTransaction` it had in 4.9. Now-renamed `CW.Freight` uses `CW_FR_*` (e.g. `CW_FR_ShippingMethod`), migrated in place from the old `TIG_FR_*` names by a rename-table migration. `ExternalAuth.SSO` uses `SSO_*`
  (`SSO_AuthEvent`, `SSO_GroupRoleMapping`).
- **No Bootstrap 3** in views — use Bootstrap 4.6 (`card`, `float-left`, `float-right`, `col-md-*`).

---

## 8. Data Layer

### 8.1 Repository

```csharp
public class MyService : IMyService
{
    protected readonly IRepository<MyEntity> _repository;

    public MyService(IRepository<MyEntity> repository) => _repository = repository;

    public async Task<IList<MyEntity>> GetAllAsync()
        => await _repository.GetAllAsync(q => q.OrderBy(e => e.DisplayOrder));
}
```

### 8.2 Entity Builder

```csharp
public class MyEntityBuilder : NopEntityBuilder<MyEntity>
{
    public override void MapEntity(CreateTableExpressionBuilder table)
    {
        table
            .WithColumn(nameof(MyEntity.Name)).AsString(400).NotNullable()
            .WithColumn(nameof(MyEntity.DisplayOrder)).AsInt32().NotNullable();
    }
}
```

### 8.3 Migrations

**Schema migration (initial install)** — use `MigrationProcessType.Installation`:

```csharp
[NopMigration(MigrationVersions.InitialSchema, "CW.MyPlugin base schema", MigrationProcessType.Installation)]
public class SchemaMigration : AutoReversingMigration
{
    public override void Up()
    {
        // nop 5.00: CreateTableIfNotExists replaces Create.TableFor<T>() and checks existence itself.
        this.CreateTableIfNotExists<MyEntity>();
    }
}
```

**Update migration (add column)** — use `MigrationProcessType.NoMatter`. **Use `Migration` as base class, NOT `MigrationBase`** (which does not exist in this codebase).

```csharp
[NopMigration(MigrationVersions.AddSomeColumn, "CW.MyPlugin add SomeColumn", MigrationProcessType.NoMatter)]
public class AddSomeColumnMigration : Migration
{
    public override void Up()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(MyEntity));
        if (!Schema.Table(table).Column(nameof(MyEntity.SomeColumn)).Exists())
            Alter.Table(table).AddColumn(nameof(MyEntity.SomeColumn))
                 .AsBoolean().NotNullable().WithDefaultValue(false);
    }

    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(MyEntity));
        if (Schema.Table(table).Column(nameof(MyEntity.SomeColumn)).Exists())
            Delete.Column(nameof(MyEntity.SomeColumn)).FromTable(table);
    }
}
```

### 8.4 Migration Version Constants

Centralise migration timestamps per plugin in `Data/MigrationVersions.cs`:

```csharp
public static class MigrationVersions
{
    public const string InitialSchema = "2026/01/01 00:00:00";
    public const string AddSomeColumn = "2026/06/01 00:00:00";
}
```

Accepted formats: `yyyy/MM/dd HH:mm:ss`, `yyyy-MM-dd HH:mm:ss`, `yyyy.MM.dd HH:mm:ss`.

### 8.5 Table Name Mapping

```csharp
public class MyPluginNameCompatibility : INameCompatibility
{
    public Dictionary<Type, string> TableNames => new()
    {
        { typeof(MyEntity), "XX_MyEntity" }, // XX = this plugin's own abbreviation, e.g. CORE_ for CW.Core
    };
    public Dictionary<(Type, string), string> ColumnName => new();
}
```

### 8.6 Plugin Lifecycle

```csharp
public class MyPlugin : BasePlugin
{
    public override async Task InstallAsync()
    {
        await _settingService.SaveSettingAsync(new MySettings { /* defaults */ });
        await _localizationService.AddOrUpdateLocaleResourceAsync(new Dictionary<string, string>
        {
            ["Plugins.CW.MyPlugin.Fields.SomeSetting"] = "Some setting",
        });
        await base.InstallAsync();
    }

    public override async Task UninstallAsync()
    {
        await _settingService.DeleteSettingAsync<MySettings>();
        await _localizationService.DeleteLocaleResourcesAsync("Plugins.CW.MyPlugin");
        await base.UninstallAsync();
    }
}
```

---

## 9. Admin UI Conventions

### 9.1 Controllers — Base Class Choice

Two valid base classes; choice depends on the plugin's relationship to CW.Core:

- **`BaseAdminController`** — for CW.Core itself, and for plugins that have a reference to CW.Core. Already applies `[Area(AreaNames.ADMIN)]`, `[AuthorizeAdmin]`, `[AutoValidateAntiforgeryToken]`, `[ValidateIpAddress]`, `[ValidateVendor]`, `[SaveSelectedTab]`, `[NotNullValidationMessage]`. **Do not re-apply these attributes** when inheriting it.
- **`BasePluginController`** — for standalone plugins (no reference to CW.Core). Each controller must declare the admin attributes explicitly:

```csharp
[AuthorizeAdmin]
[Area(AreaNames.ADMIN)]
[AutoValidateAntiforgeryToken]
public class MyController : BasePluginController
{
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure() { ... }

    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PLUGINS)]
    public async Task<IActionResult> Configure(MyModel model) { ... }
}
```

A standalone plugin with several admin controllers puts these attributes on **one abstract base** of its own instead
of repeating them — `ExternalAuth.SSO`'s `SsoAdminControllerBase` (`[AuthorizeAdmin]`, `[Area]`,
`[AutoValidateAntiforgeryToken]`). `[CheckPermission]` cannot go there: it is method-only, so it stays on each action.

Other rules:
- **Permission checks via `[CheckPermission(...)]` attribute on actions.** Do not call `_permissionService.AuthorizeAsync(...)` inline in new code. (Some existing plugins use the inline pattern — leave them alone.)
- Use `_notificationService.SuccessNotification(...)` / `_notificationService.ErrorNotification(...)` for user feedback.
- Return explicit view paths: `View("~/Plugins/CW.<Feature>/Views/Configure.cshtml", model)`.

### 9.2 Models

```csharp
// List/search page model
public record ConfigurationModel : BaseSearchModel
{
    [NopResourceDisplayName("Plugins.CW.MyPlugin.Fields.SomeSetting")]
    public bool SomeSetting { get; set; }
}

// Entity edit model
public record MyEntityModel : BaseNopEntityModel
{
    [NopResourceDisplayName("Plugins.CW.MyPlugin.Fields.Name")]
    public string Name { get; set; }
}

// Grid list model
public record MyEntityListModel : BasePagedListModel<MyEntityModel> { }
```

Call `model.SetGridPageSize()` in the controller before passing a `BaseSearchModel` to a view.

### 9.3 Grid (DataTables)

Use `DataTablesModel` + `PrepareToGridAsync` — never Kendo UI:

```csharp
[HttpPost]
public async Task<IActionResult> EntityList(ConfigurationModel searchModel)
{
    var entities = await _service.GetAllAsync();
    var paged = entities.ToPagedList(searchModel);

    var gridModel = await new MyEntityListModel().PrepareToGridAsync(searchModel, paged, () =>
    {
        return paged.SelectAwait(async e => new MyEntityModel { Id = e.Id, Name = e.Name });
    });

    return Json(gridModel);
}
```

```cshtml
@await Html.PartialAsync("Table", new DataTablesModel
{
    Name = "my-grid",
    UrlRead = new DataUrl("EntityList", "MyController", null),
    Length = Model.PageSize,
    LengthMenu = Model.AvailablePageSizes,
    ColumnCollection = new List<ColumnProperty>
    {
        new ColumnProperty(nameof(MyEntityModel.Name)) { Title = T("...").Text },
        new ColumnProperty(nameof(MyEntityModel.Id))
        {
            Title = T("Admin.Common.Edit").Text,
            ClassName = NopColumnClassDefaults.Button,
            Render = new RenderButtonEdit(new DataUrl("Edit", "MyController", null))
        }
    }
})
```

### 9.4 View Layout and Markup

- Configure pages: `Layout = "_ConfigurePlugin";`
- Edit/Create/List pages: `Layout = "_AdminLayout";`
- Use **Bootstrap 4.6** classes consistent with AdminLTE 3.2: `card`, `card-body`, `cards-group`, `float-left`, `float-right`, `col-md-*`.
- Do **not** use Bootstrap 3 classes: `panel`, `pull-left`, `pull-right`.
- Use NopCommerce tag helpers: `<nop-label>`, `<nop-editor>`, `<nop-select>`, `<nop-textarea>`, `<nop-delete-confirmation>`.
- Set the active menu item: `NopHtml.SetActiveMenuItemSystemName("...")`.

Standard view skeleton:

```cshtml
@model MyPlugin.Models.MyEntityModel
@{
    Layout = "_AdminLayout";
    NopHtml.SetActiveMenuItemSystemName("...");
}

<form asp-controller="MyController" asp-action="Edit" method="post">
    <div class="content-header clearfix">
        <h1 class="float-left">
            Edit — @Model.Name
            <small><a asp-controller="MyController" asp-action="Configure">back to list</a></small>
        </h1>
        <div class="float-right">
            <button type="submit" name="save" class="btn btn-primary">
                <i class="far fa-save"></i> @T("Admin.Common.Save")
            </button>
            <button type="button" id="entity-delete" class="btn btn-danger">
                <i class="fas fa-trash-alt"></i> @T("Admin.Common.Delete")
            </button>
        </div>
    </div>

    <section class="content">
        <div class="container-fluid">
            <div class="form-horizontal">
                @await Html.PartialAsync("~/Plugins/CW.MyPlugin/Views/_CreateOrUpdate.cshtml", Model)
            </div>
        </div>
    </section>
</form>

<nop-delete-confirmation asp-model-id="@Model.Id"
                         asp-button-id="entity-delete"
                         asp-action="@Url.Action("Delete", "MyController")" />
```

### 9.5 `_ViewImports.cshtml`

```cshtml
@inherits Nop.Web.Framework.Mvc.Razor.NopRazorPage<TModel>
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
@addTagHelper *, Nop.Web.Framework

@using Microsoft.AspNetCore.Mvc.ViewFeatures
@using Nop.Web.Extensions
@using Nop.Web.Framework
@using Nop.Web.Framework.Extensions
@using Nop.Web.Framework.UI
@using System.Text.Encodings.Web
```

### 9.6 View Location Registration

```csharp
services.Configure<RazorViewEngineOptions>(options =>
{
    options.ViewLocationExpanders.Add(new ViewLocationExpander());
});
```

```csharp
public class ViewLocationExpander : IViewLocationExpander
{
    private const string PLUGIN_FOLDER = "CW.MyPlugin";

    public void PopulateValues(ViewLocationExpanderContext context) { }

    public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        var pluginLocations = new[]
        {
            $"~/Plugins/{PLUGIN_FOLDER}/Views/{{0}}.cshtml",
            $"~/Plugins/{PLUGIN_FOLDER}/Views/{{1}}/{{0}}.cshtml",
        };
        return pluginLocations.Concat(viewLocations);
    }
}
```

**Add an expander only when the plugin must find its views by name.** It works for every page of the site, so any plugin view
with the name of a nop view takes its place: `Payments.NABGateway`'s `PaymentInfo` broke nop's payment page for every
payment method. A plugin that opens its views by full path (`~/Plugins/<Folder>/Views/….cshtml`, partials included)
needs none. `PluginViewsTests` catches the clash on the storefront (§10.4).

### 9.7 Admin Menu Integration

Secondary plugins attach their menu items via `AdminMenuCreatedEvent` — no compile-time dependency on CW.Core required:

```csharp
public class EventConsumer : IConsumer<AdminMenuCreatedEvent>
{
    public async Task HandleEventAsync(AdminMenuCreatedEvent eventMessage)
    {
        var coreMenu = eventMessage.RootMenuItem.GetItemBySystemName("CW.Core");
        if (coreMenu is null)
            return;

        var myMenu = new AdminMenuItem
        {
            SystemName = "CW.MyPlugin",
            Title = await _localizationService.GetResourceAsync("CW.Admin.Menu.MyPlugin"),
            IconClass = "fa fa-...",
            ChildNodes = new List<AdminMenuItem> { /* ... */ }
        };

        coreMenu.InsertAfter("CW.Core.BranchesAdminMenu", myMenu);
    }
}
```

### 9.8 Admin UI Libraries Reference

**CSS / UI**

| Library | Source | Purpose |
|---|---|---|
| AdminLTE 3.2 | `lib_npm/admin-lte/` | Admin template/layout (sidebar, navbar, cards) |
| Bootstrap 4.6 | `lib_npm/bootstrap/` | Grid, components |
| FontAwesome | `lib_npm/@fortawesome/fontawesome-free/` | Icons (`fa fa-*`) |
| jQuery UI | `lib_npm/jquery-ui-dist/` | Datepicker, dialogs, sortable |
| DataTables + BS4 | `lib_npm/datatables.net-bs4/` | All admin grids |
| Select2 | `lib_npm/admin-lte/plugins/select2/` | Standard NOP dropdowns |
| Bootstrap TouchSpin | `lib_npm/bootstrap-touchspin/` | Numeric spinners |
| OverlayScrollbars | `lib_npm/overlayscrollbars/` | Custom scrollbars |

**JavaScript**

| Library | Purpose |
|---|---|
| jQuery 3.7 | Core |
| jQuery Migrate | Backward compat |
| jQuery Validation + Unobtrusive | Form validation |
| Globalize + CLDR | Number/date/currency formatting per locale |
| Moment.js | Date formatting in DataTables |
| Typeahead.js | Autocomplete |
| DataTables Buttons | Export buttons |

**NOP Admin JS Globals**: `admin.common.js`, `admin.navigation.js`, `admin.search.js`, `rootAppPath`, `culture`.

**CW-Specific**: `Content/Admin/MultiStore/admin.store.navigation.js` — CW multi-store navigation; `lib/tom-select/tom-select.complete.min.js` — **Tom Select** (used in CW views instead of Select2 for enhanced dropdowns).

### Where plugin assets live

nop 5.00 plugins keep their own assets under `Content/` — see `Widgets.Swiper` (`Content/js/`),
`Integration.Odoo` (`Content/js/`), `Payments.NABGateway` (`Content/`). There is **no `Scripts/`
convention** in modern nop plugins; that was the 4.1 era.

For CW plugins:

| Kind | Location |
|---|---|
| Third-party / vendored libraries | `lib/` (e.g. `lib/tom-select/`) |
| **CW's own CSS and JS — public store** | **`Content/{Feature}/`** — keep a feature's stylesheet and script together (e.g. `Content/Exchanges/exchanges-wizard.css` + `exchanges-gather.js`) |
| **CW's own CSS and JS — admin area** | **`Content/Admin/{Feature}/`** (e.g. `Content/Admin/Exchanges/return-request.css`, `Content/Admin/MultiStore/admin.store.navigation.js`) |

Do not add CW-authored scripts to `lib/` — it holds `tom-select` only; every CW script sits in its feature folder
(`Content/PackName/public.packname.checkout.js`, `Content/SubsidyCatalog/subsidy-catalog.js`, …).

**Admin assets do not go under `Areas/Admin/`.** `Areas/` is an MVC routing construct — it governs
controller routing (`[Area(AreaNames.ADMIN)]`) and Razor view discovery, and nothing else. Static files
are served by the static-file middleware keyed on URL path, so areas play no part: the path passed to
`AddCssFileParts` is a literal URL, and wherever the file physically sits *is* the URL. Filing admin CSS
under `Areas/Admin/` would produce browser-facing URLs advertising a server-side concept
(`~/Plugins/CW.Core/Areas/Admin/Content/...`) and would break the rule that everything under
`Areas/Admin/Views/` is Razor.

The dividing line: **`Areas/Admin/` is for what the framework routes or compiles; `Content/` is for what
the browser fetches.** Audience is a folder *inside* `Content/`, never outside it. Note the asymmetry —
public assets are not under `Content/Public/`, because public is the majority case and admin is the
marked exception. This is deliberate; do not "fix" it.

**Every CSS/JS file needs its own csproj entry or it will not deploy** — there is no glob, so a missing
entry is a silent 404 with no build warning:

```xml
	  <None Update="Content\Admin\Exchanges\return-request.css">
	    <CopyToOutputDirectory>Always</CopyToOutputDirectory>
	  </None>
```

#### Where to register an asset

Register it as **narrowly as the markup that needs it**. A stylesheet registered globally is downloaded
on every page of both storefront and admin, and becomes a mystery to whoever later greps for why it
loads.

| Situation | Register in | Why |
|---|---|---|
| A view or partial rendered **with a layout** | The view/partial itself, in its `@{ }` block | Razor renders the whole body — partials and view components included — *before* the layout executes, so `NopHtml` registrations from anywhere in the body still reach `<head>`, and only when that view actually runs. See `Views/PackNameCheckout/_OrderSummary.cshtml`. |
| A partial returned by an AJAX action (`return PartialView(...)`) | The **host page** that loads it | An AJAX fragment has no layout, so a registration inside it goes nowhere. |
| A core view CW does not own, or an asset gated on a feature flag / route | `PageRenderingEvent` consumer in `Services/EventConsumer.cs` | Last resort. Always gate it — check `AreaNames.ADMIN` and `eventMessage.GetRouteName()` so an admin-only stylesheet is not pushed onto every storefront page. |
| Anything | **Never an inline `<style>` or `<script>` block in a partial** | Re-emitted on every render, invisible to bundling, and impossible to cache. |

**Adding scripts/CSS in admin views:**
```csharp
@{
    NopHtml.AddScriptParts(ResourceLocation.Footer, "~/path/to/script.js");
    NopHtml.AddCssFileParts("~/path/to/style.css");
}
```

**Adding scripts in public store plugin views:**
```csharp
@{
    NopHtml.AppendScriptParts(ResourceLocation.Footer, "~/Plugins/CW.Core/path/to/script.js");
    NopHtml.AppendCssFileParts("~/Plugins/CW.Core/path/to/style.css");
}
```

#### `Add*` vs `Append*` — the naming is misleading

**`Append` prepends.** In `NopHtmlHelper`, `AddCssFileParts` does `_cssParts.Add(...)` (end of the list)
while `AppendCssFileParts` does `_cssParts.Insert(0, ...)` (start of the list). `AddScriptParts` /
`AppendScriptParts` behave the same way.

The choice is about **cascade order only** — it does not depend on whether the caller is a view, a partial
or a view component:

| Use | When |
|---|---|
| `Add*` | The file must come **after** what is already registered — i.e. it needs to win ties on equal specificity. Default for admin, where CW CSS is layered on top of AdminLTE. |
| `Append*` | The file is a base the theme is allowed to override. Default for the storefront, so a theme's stylesheet still wins. |

Follow the area default above unless a specificity fight forces the other. If you do deviate, say why in a
comment — a lone `Add*` on the storefront looks like a typo otherwise.

### 9.9 DataTables Grid (JS Pattern)

```javascript
var dataTable = $('#grid-name').DataTable({
    serverSide: true,
    processing: true,
    ajax: {
        url: '@Url.Action("List", "Controller")',
        type: 'POST',
        data: addAntiForgeryToken
    },
    columns: [ ... ]
});
```

NOP provides `addAntiForgeryToken` globally.

### 9.10 Common Admin UI Patterns

**Tabs:**
```html
<ul class="nav nav-tabs">
    <li class="nav-item"><a class="nav-link active" data-toggle="tab" href="#tab-info">Info</a></li>
</ul>
<div class="tab-content">
    <div class="tab-pane active" id="tab-info">...</div>
</div>
```

**Cards:**
```html
<div class="card">
    <div class="card-body">...</div>
</div>
```

**Tom Select (CW enhanced dropdowns):**
```javascript
new TomSelect('#element-id', {
    valueField: 'id',
    labelField: 'text',
    searchField: 'text',
    load: function(query, callback) {
        fetch('/Branch/SearchBranches?storeId=X&term=' + query)
            .then(r => r.json())
            .then(data => callback(data.results));
    }
});
```

**NOP Standard Popup:**
```javascript
openPopup('#popup-id');
$('#popup-id').dialog('close');
```

### 9.11 Bundling and Minification — Three Traps

Admin JS and CSS are bundled and minified by **WebOptimizer**
(`App_Data/appsettings.json` → `WebOptimizer.EnableJavaScriptBundling` / `EnableCssBundling`, wired at
`ServiceCollectionExtensions.AddNopWebOptimizer`, ~line 418). Each of the following produced a silent failure that looked
like an application bug.

**1. A `.js` / `.css` edit needs `Presentation/Nop.Web/wwwroot/bundles` emptied.**
`EnableDiskCache: true` points `CacheDirectory` at that folder, so the minified bundle survives a
rebuild **and** a full restart. `.cshtml` and `.cs` are fine on hot reload — which is why view
changes appear instantly in the same session where JS changes appear to do nothing.
Diagnosis, one line in the browser console: compare the module's exports against the source file. If
the file has the export and the console does not, it is the cache. Do not debug the code.

**2. Use `var`, not `let`, for a closure variable read by a hoisted inner function.**
NUglify inverts an early-`return` guard into a wrapping `if` block and moves `let` declarations
inside it, while `function` declarations stay hoisted at function scope — so the inner function binds
to an unrelated outer variable. Symptom: a silent no-op with no console error, reproducible **only**
in the minified bundle. `var` is function-scoped whatever the minifier does with the declaration.

**3. A minified bundle is not your source.** When live behaviour contradicts the file, read the
function back (`SomeModule.someFn.toString()`) before theorising. That also catches a debugging probe
left in the page from an earlier session.

See `tasks/lessons.md` #4, #5, #7 (4.9 #74, #73, #77).

### 9.12 Delegated Handlers on Long-Lived Containers

A partial that binds **delegated** handlers to an element it does not own must `.off('.ns')` first
and namespace every handler:

```javascript
var $panel = $('#some-panel').off('.mine');
$panel.on('click.mine', '.btn-x', ...);
```

A container created once and then refilled with `$panel.html(...)` outlives every render of the
partial inside it, so handler sets accumulate — one confirm dialog becomes four. Handlers bound to
elements **inside** the replaced markup are safe: those are new elements each render. Say which case
applies in a comment, because the two look identical.

`e.stopPropagation()` does not fix this and hides the diagnosis — duplicates sit on the **same**
element, and `stopPropagation` stops bubbling to ancestors, not siblings on the same node.
(MultiStore: `#pnlists-panel`, `#cc-panel`, `#branch-addresses-panel` — see
`CWPlans/MultiStore_Management_Reference.md` §8b. Lesson #75.)

### 9.13 FluentValidation Runs Before the Controller Body

`BaseNopValidator<T>` runs at **model binding**, so a controller cannot derive a value that its
validator requires. A rule like `RuleFor(x => x.StoreId).NotEqual(0)` rejects a post that omits
`StoreId` before the action can take the store from the posted branch.

This is invisible when the view has no span for that property and no validation summary: the request
returns **200** with the validation-failure partial, and the UI reports nothing. If an AJAX save
"succeeds" and nothing changes, check the validator before the controller.


### 9.14 No Razor Inside a `<script>` — Use a Config Div

Razor **HTML-encodes** `@T(...)` and `@Model` output on its way into a JavaScript string literal. An
apostrophe arrives as `&#x27;` and renders as mojibake; a quote terminates the literal. Attribute
values encode and decode symmetrically, so the same text survives intact.

Server values therefore reach a script through a hidden div, never through interpolation:

```html
<div class="thing-config"
     data-store-id="@Model.StoreId"
     data-delete-url="@Url.Action("DeleteThing", "Controller")"
     style="display: none;"></div>
```

```javascript
var $cfg = $panel.find('.thing-config');
var storeId = $cfg.data('storeId');
```

The same rule retires hard-coded action URLs: `@Url.Action(...)` on the div, never
`'/Admin/Area/Action'` in the script. Renaming an action then breaks the build instead of breaking a
button silently.

Two consequences worth knowing. A `<script>` block inside a `.cshtml` is **never bundled**, so it is
never minified and never checked; moving the code out is what subjects it to the minifier — see
§9.11. And localised text must come from a resource bundle serialised once (`Html.Raw` of a
dictionary, read back through a `res(key, fallback)` helper), not from `@T()` at each call site.

**A partial rendered on a page that does not load the shared module** (e.g. a view component that also
appears on nop's own customer page) cannot use that module's render namespace or resource bundle. Give it
its own namespace, declared once however many times the view renders —
`window.CW = window.CW || {}; CW.Thing = CW.Thing || (function () { ... })();` — with its labels on the
config div, and delegate its handlers from its own container with `.off('.ns')` first.

**A CW admin popup refreshes the page that opened it** through `Areas/Admin/Views/Shared/_PopupRefresh.cshtml`
(`PopupRefreshModel`): the popup's `@if (ViewBag.RefreshPage == true)` renders the partial, which writes the link's
`formId` / `btnId` (or a button id, a name and a field) as `data-` attributes, and `Content/Admin/Common/admin.popup.refresh.js`
uses them only to look elements up. It clicks only a hidden button, sets only a hidden input and shows a name with
`textContent`. No popup writes a query or ViewBag value into a script: `PopupRefreshViewsTests` scans every CW view.
Keep nop's `[ValidateQueryParams]` on the popup's GET action as a second layer (`AdminPopupQueryParamsTests`).

### 9.15 One Script Block Per Partial, and It Is an IIFE

A partial gets at most one `<script>`, and its whole body is `(function () { ... })()`. Nothing it
defines is reachable from outside.

A function that must be global to serve an `onclick="doThing()"` three hundred lines above is the
smell this removes: bind the handler instead, delegated from the partial's own container. Grid
buttons carry `data-id` and nothing else, with the render function living in a shared namespace —
`RenderCustom` emits its argument as a raw JS expression, so `new RenderCustom("App.render.edit")`
works. Any other field the handler needs comes from
`$(grid).DataTable().row($(this).closest('tr')).data()`.

Interpolating a record's own text into an `onclick` is both a quoting bug and a stored-value
injection vector: a name containing `"` closes the attribute and spills the rest of the button into
the DOM as attributes.

Errors go to `display_nop_error({ error: ... })`, which also handles a ModelState error array, not to
`alert()`.

### 9.16 A Ready Callback Never Runs Before the Script That Follows It

nop's `Table` partial initialises its DataTable inside `$(function () { … })`. jQuery 3 runs ready callbacks
**asynchronously** even when the document is already ready, so in HTML injected with `.html()` the inline script that
follows the table runs *before* the table exists as a DataTable. Calling `updateTable('#grid')` (or any
`$('#grid').DataTable()`) from that script creates an empty DataTable and the real initialisation is then refused
("Cannot reinitialise DataTable"). Touch a grid only from a handler or a callback; a load-time toggle guards the call
with `$.fn.dataTable.isDataTable(sel)`. Found on `_Branches.PackNameListDetail.cshtml` (2026-10-08).

---

## 10. Override Strategy & Cross-Plugin Coupling

When functionality in nop core needs different behaviour for CW, **do not edit the core service**. The override goes in a plugin.

### 10.1 Where the Override Lives

**Option A — inside the consuming plugin** (preferred when feature-local):
- The override is conceptually part of one feature and no other CW plugin needs it.
- Implement in `Plugins/Nop.Plugin.CW.<Feature>/Services/<Name>OverrideService.cs`.
- Register in that plugin's `NopStartup` with `Order` that runs after both nop default and `CW.Core`.

**Option B — inside `CW.Core`** (preferred when shared across plugins):
- The behaviour is foundational or two or more CW plugins need it.
- Define the interface in `CW.Core`, implement in `CW.Core/Services/`, register in `CW.Core/Infrastructure/NopStartup.cs`.

Decision rule: *"If a brand-new CW plugin were added tomorrow, would it want this override automatically?"* Yes → Option B. No → Option A. Unsure → start with A; promoting later is safe, demoting is disruptive.

Existing Option B examples: `BranchService`, `MultiStoreService`, `CustomerOverrideService`, `AclOverrideService`, `ShoppingCartOverrideService`, `PackNameService`, `CustomerOverrideModelFactory`.

### 10.2 Cross-Plugin Coupling Patterns

Choosing how a secondary plugin consumes a CW.Core service is an **architectural decision — always ask before implementing.**

**Pattern A — Pure runtime DI (no compile-time link):**
```csharp
var branchService = _serviceProvider.GetService(
    Type.GetType("Nop.Plugin.CW.Core.Services.Branches.IBranchService, Nop.Plugin.CW.Core"));
```
Most decoupled, but reflection-heavy and brittle to renames.

**Pattern B — Shared interface in `CW.Common`:** Contract lives in `CW.Common`. CW.Core implements it; secondary plugin consumes by interface. No reflection, no project reference between plugins. Good for stable, reusable contracts.

**Pattern C — DLL reference with `<Private>false</Private>`:** Secondary plugin references the built CW.Core DLL. No `<ProjectReference>`, no build-order coupling.
```xml
<Reference Include="Nop.Plugin.CW.Core">
  <HintPath>..\..\Presentation\Nop.Web\Plugins\CW.Core\Nop.Plugin.CW.Core.dll</HintPath>
  <Private>false</Private>
  <ExcludeAssets>runtime</ExcludeAssets>
</Reference>
```

**Pattern D — NopCommerce events:** Use `IEventPublisher` + `IConsumer<TEvent>` for "X happened" semantics rather than "give me data."

**Forbidden:** A `<ProjectReference>` from a secondary CW **peer feature plugin** to `Nop.Plugin.CW.Core.csproj` (or another peer plugin). This couples build order and tangles the plugin loader.

**Exception — framework packages (added 2026-07-24):** a plugin that is a *dependent extension* of a CW **framework package** (e.g. a per-theme plugin `Nop.Plugin.CW.Theme.<Name>` that inherits base classes from `Nop.Plugin.CW.ThemeCore`) **may** use a `<ProjectReference>` to that framework's `.csproj`, provided it sets `<Private>false</Private>` + `<ExcludeAssets>runtime</ExcludeAssets>`. Rationale: the two objections above don't apply — (a) build-order coupling is *intended* (the extension genuinely depends on the framework), and (b) the flags keep the framework DLL out of the extension's output, so there's no duplicate assembly / loader tangle, while the compile-time reference (base-class inheritance) and an automatic build-order edge are retained. This applies **only** to a declared framework→extension relationship, not to peer plugins. The ThemeCore example: `Plugins/Nop.Plugin.CW.ThemeCore/References/ThemeCore_Plugin_Reference.md` §1 (how it was decided: `CWPlans/Deprecated/CW_Theme_Build_Plans.md`, Phase 2c).

### 10.3 Copied nop method bodies — **re-diff these on every nopCommerce upgrade**

> **CW.Core's copies were re-diffed against 5.00 in its phase 2** (the beta port source's `CWPlans/Deprecated/CWCore_Phase2_Spec.md` §3): the
> three nop originals that changed (`SaveOrderDetailsAsync`, `PlaceOrderAsync`, `AddToCartAsync`), `SearchProductsAsync`
> and the two PDF methods were brought up to 5.00; the rest are unchanged in 5.00. The SSO plugin copies no nop method
> bodies. **Re-checked against 5.00.1** (2026-11-11): none of the nop files in the table below changed
> (`CWPlans/Nop_5.00.1_Upgrade_Record.md`). **Re-checked against 5.00.2** (2026-12-03): of the nop files below only
> the admin `CustomerController` changed, and `ExtendedCustomerController` was re-diffed (nop's two administrator
> checks on `Edit` POST and `RemoveBindMFA`, and `int.TryParse` in the attribute parser). The two attribute-parser
> copies 5.00.2 found are now in the table (`CWPlans/Nop_5.00.2_Upgrade_Record.md`).

Overriding a nop service normally means calling `base` and adjusting. In the places below that was impossible
because nop builds the thing **inline with no hook**, so the method body was copied and one part changed.
A nop upgrade can change the copied body underneath us with **no compile error and no test failure** —
the override simply goes on doing what the old version did.

**On every nopCommerce upgrade, diff the base method against our copy and re-apply the change:**

| Our file | Copied from | What we changed |
|---|---|---|
| `CW.Core/Services/Shipping/ShipmentOverrideService.GetAllShipmentsAsync` | `Nop.Services/Shipping/ShipmentService.cs` (~113 lines) | the four location filters join `vw_CORE_PN_ShipmentAddress` instead of `o.ShippingAddressId` |
| `CW.Core/Services/Common/PdfOverrideService.PrintOrderToPdfAsync` | `Nop.Services/Common/PdfService.cs` (~60 lines) | builds a `CWInvoiceDocument` for a packname order **and for a plain order with a settlement row or exchange fees** (`HasCWTotalsAsync`; nop's own document otherwise), and sets `ShippingAddress` + `ShippingDestinations` (a plain order: its shipping address); `GetTotalsAsync` returns a `CWInvoiceTotals` (with `IsPackNameOrder`) for an order with a settlement row or exchange fees (gross, subsidy for goods and shipping, store credit, exchange fees, payable, and the subtotal and order discounts **apart** — nop's `InvoiceTotals` has one `Discount` slot, which nop fills with the subtotal discount and then overwrites with the order discount) |
| `CW.Core/Services/Common/Pdf/CWInvoiceDocument.CreateSummary` | `Nop.Web.Framework/…/InvoiceDocument.CreateSummary` (~25 rows) | when `Totals` is a `CWInvoiceTotals` the block reads in the order the money moved — "Total before subsidy and credit", subsidy (items / shipping), store credit, subtotal discount, fee, order discount, gift cards, reward points, exchange fees, payable; for a plain order (`IsPackNameOrder` false) `CreatePlainOrderSummary` copies nop's rows and adds store credit and exchange fees before the order total; nop's own block when `Totals` is nop's (nop places its order total last and offers no seam) |
| `CW.Core/Services/Catalog/ProductOverrideService.SearchProductsAsync` | `Nop.Services/Catalog/ProductService.cs` | nop's query with one addition: the restricted packname's visible product ids (`IPackNameCatalogGate`) applied inside the query (the method is marked with an upgrade note in code); re-diffed against the final 5.00 (the AI branch only for a keyword search and joined to the query, a category's products in their own display order) |
| `CW.Core/Services/Common/PdfOverrideService.PrintPackagingSlipToPdfAsync` | `Nop.Services/Common/PdfService.cs` | builds a `CWShipmentDocument` (prints each product's attribute lines — and so the For line — under its name, which nop's `ShipmentDocument` does not); `Address` comes from the shipment's destination via a stand-in `Order` |
| `CW.Core/Services/Messages/MessageTokenProviderOverride.WriteTotalsAsync` | `Nop.Services/Messages/MessageTokenProvider.cs` (~200 lines) | for a **packname** order with a settlement row (`CORE_PN_OrderSettlement`): nop's subtotal-discount and payment-fee rows are skipped; after the tax rows `WriteSettlementTotalsAsync` writes "Total before subsidy and credit", subsidy for goods, subsidy for shipping and store credit, then `AppendTotalsRow` writes the subtotal discount and the fee; the order discount and total rows take the CW labels ("Order discount", "Payable balance"). A **plain** order keeps nop's layout, with a store-credit row (when it has a settlement row) after the reward points. Before the total, `WriteExchangeFeesTotalsAsync` (fees come after every deduction) — seven places differ from nop's body |
| `CW.Core/Services/Orders/OrderProcessingOverrideService.SavePackNameOrderDetailsAsync`, `.SaveReturnOrderDetailsAsync` | `Nop.Services/Orders/OrderProcessingService.SaveOrderDetailsAsync` | the packname order (one shipping row per packname, CW's checkout address copies; each row records where its address was chosen from and the id of the address chosen, `DeliveryAddressSource` / `SourceAddressId`) and the exchange return order (paid, no payment method). The return order's shipping row copies the source of the returned packname's row on the original order when it has a delivery address. The replacement ships where that packname's goods went: `PrepareReturnOrderDetails` takes the pickup flag, address and method from the packname's own row of the original order, and the order-level values only for a plain order (`PackName_Order_Shipments.md` §3.7). 5.00's desired-delivery-date block is **not** in the packname copy (post-port work) |
| `CW.Core/Services/Orders/OrderProcessingOverrideService.PlacePackNameOrderAsync`, `.PreparePlacePackNameOrderDetailsAsync`, `.PrepareAndValidatePackNameCartAndCheckoutAttributesAsync`, `.PrepareAndValidatePackNameTotalsAsync`, `.MovePackNameShoppingCartItemsToOrderItemsAsync`, `.ReOrderAsync` | `OrderProcessingService.PlaceOrderAsync` (with its lock), `PreparePlaceOrderDetailsAsync`, `PrepareAndValidateShoppingCartAndCheckoutAttributesAsync`, `PrepareAndValidateTotalsAsync`, `MoveShoppingCartItemsToOrderItemsAsync`, `ReOrderAsync` | the packname placement: the packname cart, its settlement and shipping data. The cart check is nop's with one difference: it loads the packname cart, so a line of no packname is neither checked nor counted towards the minimum order amounts. Each line's `PackNameOrderItem` snapshot also takes the packname's PO number (`POEntry`, from the cart view); an exchange replacement's line takes the returned line's |
| `CW.Core/Services/Orders/ShoppingCartOverrideService.AddToCartAsync` (the packname add) | `Nop.Services/Orders/ShoppingCartService.AddToCartAsync` | the line is added to the selected packname's cart and mapped to it (`CORE_PN_PackNameCartItem`) |
| `CW.Core/Services/Catalog/ProductOverrideService.GetProductsMarkedAsNewAsync` | `ProductService.GetProductsMarkedAsNewAsync` | the restricted packname's visible products (upgrade note in code) |
| `CW.Core/Services/Subsidies/SubsidyCatalogCartService.SearchProductsAsync` | `ProductService.SearchProductsAsync` (a cut-down copy) | the subsidy catalogue's product query by product ids |
| `CW.Core/Services/Customers/CustomerOverrideService.GetAllCustomersDataAsync` | `CustomerService.GetAllCustomersAsync` | the admin customer list's CW filters |
| `CW.Core/Areas/Admin/Controllers/ExtendedCustomerController` (re-diffed against 5.00 in CW.Core part 4b, and against 5.00.2) | `Nop.Web/Areas/Admin/Controllers/CustomerController.cs`: `Create` / `Edit` (GET and POST), `List`, `CustomerList`, `Delete`, `ChangePassword`, `GdprDelete`, the VAT, affiliate, MFA, impersonate and message actions, and the helpers | takes nop's `admin/customer/list`, `create` and `edit/{id}` routes (`RouteProvider`); `Create` and `Edit` save the customer's branch and provision the packname; CW's model and view paths; `PlaceOrder` (impersonation landing) is CW's own |
| `CW.Core/Areas/Admin/Factories/CustomerOverrideModelFactory.PrepareCustomerListModelAsync`, `.PrepareExtendedCustomerModelAsync` (re-diffed in part 4b) | `Nop.Web/Areas/Admin/Factories/CustomerModelFactory.PrepareCustomerListModelAsync`, `.PrepareCustomerModelAsync` | the branch column and store filter; the branch, packname and credit-notes data of the edit page; the welcome and activation buttons read the registration method of the store the customer registered in |
| `CW.Core/Controllers/PackNameController.ParseCustomCustomerAttributesAsync` | `Nop.Web/Controllers/CustomerController.ParseCustomCustomerAttributesAsync` | the storefront *Add packname* form's customer attributes; the body is nop's (`int.TryParse` since 5.00.2) |
| `CW.Core/Controllers/PackNameCheckoutController.ParseAndSaveCheckoutAttributesAsync` | `Nop.Web/Controllers/ShoppingCartController.ParseAndSaveCheckoutAttributesAsync` | the packname checkout's checkout attributes; the body is nop's (`int.TryParse` since 5.00.2) |
| `CW.Core/Services/Orders/ShoppingCartOverrideService.RemoveOrderPONumberWarningsAsync` (nop's message text, not a method body) | `Nop.Services/Orders/ShoppingCartService.GetShoppingCartWarningsAsync` and the attribute parser it calls | nop's "required" and "too short" messages of a checkout attribute carry no attribute id, so the order's PO number messages are built from the same resources and taken out when the customer may leave the number for the approver. A nop change to how they are written leaves them in; `OrderPONumberCartTests` runs nop's own check and fails then |
| `CW.Core/Services/Orders/OrderProcessingOverrideService.IsReturnRequestAllowedAsync` (a rule replaced, not a copied body) | `Nop.Services/Orders/OrderProcessingService.IsReturnRequestAllowedAsync` | does not call nop's method: an order in progress takes a return once a parcel was sent, the days count from the last parcel, and something must be left to return. A condition nop adds to its rule must be added here by hand |
| `CW.Core/Services/Orders/OrderProcessingOverrideService.ReturnOrderStockAsync` | `Nop.Services/Orders/OrderProcessingService.ReturnOrderStockAsync` (a few lines) | each line puts back what was ordered less the units its returns already put back |
| `CW.Core/Services/Orders/OrderReportOverrideService.ProfitReportAsync` | `Nop.Services/Orders/OrderReportService.cs` (the order filter, ~90 lines) | the filtered orders are joined to their settlement rows (`CORE_PN_OrderSettlement`) and the subsidy (goods + shipping) is added back onto nop's profit; store credit is not (it is customer money the store already holds) |
| `CW.Core/Areas/Admin/Views/Reminder/Index.cshtml` (a view, not a method) | `Nop.Web/Areas/Admin/Views/Reminder/Index.cshtml` (the whole page) | one widget zone added inside nop's form, after its three cards: `CWWidgetsZones.ADMIN_REMINDERS_BOTTOM` (`cw_admin_reminders_bottom`), where the subsidy expiry card draws so nop's Save posts it (`subsidy-system.md` §15). A nop change to the page is silently lost until the copy is re-diffed |
| `CW.Core/Views/Customer/Register.cshtml` (a view, not a method) | `Nop.Web/Views/Customer/Register.cshtml` (the whole page) | one line added inside nop's form, after the profile fields: `@await Component.InvokeAsync(typeof(SelfRegistrationViewComponent))`, the branch, department and subsidy fields of self-registration (`MultiStore_Management_Reference.md` §8i), plus a header comment. `RegisterViewCopyTests` compares the copy with nop's view and fails when nop changes it |
| `CW.Core/Views/BranchDelivery/OpcShippingAddress.cshtml`, `ShippingAddress.cshtml` and `CW.Core/Filters/BranchDeliveryCheckoutFilter` (views and names, not a method) | `Nop.Web/Views/Checkout/OpcShippingAddress.cshtml`, `ShippingAddress.cshtml`; `CheckoutController`'s actions and form fields | the delivery step of an order that goes to the customer's branch: nop's pickup choice, the branch's address instead of the address list. They follow nop's page (the `PickupInStore` and `shipping_address_id` fields); a test compares the filter's list of actions with nop's controller, but not the views |
| `CW.Core/Areas/Admin/Views/Order/Edit.cshtml` and `_CWOrderDetails.BillingAddress`, `.Info`, `.Payments`, `.BillingShipping.cshtml` (views, not methods) | `Nop.Web/Areas/Admin/Views/Order/Edit.cshtml` and its `_OrderDetails.*` partials | the order page picks CW's billing/shipping card for a packname order (shipping destinations, no products card) and adds the subsidy, store credit and return blocks; the info and payments partials carry the subsidy and store-credit rows. A nop change to these views is silently lost until the copies are re-diffed (`PackName_Order_Shipments.md` §3.1) |

Everything else in the CW plugins overrides by calling `base` and post-processing, or by overriding a
`protected virtual` hook, and needs no such check. Background and rationale: `CWPlans/Exchanges_Rebuild_Record.md`
§4; the invoice rows: `CWPlans/subsidy-system.md` §7.

**One override to try to remove at each nop or .NET upgrade:** `CountryOverrideService` and `StateProvinceOverrideService`
only work around a .NET bug (`dotnet/runtime` issue 135343, fixed for .NET 12). They copy no nop body. A unit test runs nop's
own list; the day it no longer fails, the test is reported as *inconclusive* and the two services can go.

### 10.4 Themes and view resolution — **read this before enabling a theme**

> **The collision set below is CW.Core's storefront views**, checked on 5.00 against `CW.Standard` (2026-11-06). The SSO plugin
> ships no storefront view that a theme could shadow except its login button (`PublicInfo.cshtml`).

`CW.Core/Infrastructure/ViewLocationExpander.cs` **prepends** the plugin's view paths to the Razor search
list, ahead of everything — including any theme's `~/Themes/{theme}/Views/…`.

**Consequence, and it is silent.** Where a theme customises a view the plugin also ships, the plugin wins
and the theme's version **never renders**. No error, no warning, no log line. `CW.Standard` ships none of the views
below, so nothing collides today; the check below is for any other theme, and for any view added to `CW.Standard`.

**The collision set — the storefront views CW.Core forks from nop:**

| View | Why the plugin forks it |
|---|---|
| `Views/Order/Details.cshtml` | packname sections (its model is `CWOrderDetailsModel : OrderDetailsModel`, prepared by `OrderOverrideModelFactory` — no `@inject` in the view), the shipments **Delivered to** column (phase 9) |
| `Views/ReturnRequest/ReturnRequest.cshtml` | the returns wizard entry |
| `Views/ReturnRequest/CustomerReturnRequests.cshtml` | the customer's returns list |
| `Views/Shared/Components/OrderTotals/Default.cshtml` | subsidy and credit-note lines in the totals |
| `Views/Shared/Components/FlyoutShoppingCart/Default.cshtml` | packname-aware flyout cart |
| `Views/Customer/Register.cshtml` | the branch, department and subsidy fields of self-registration (`CW.Standard` ships none; it has `Customer/Login.cshtml` only) |

`PluginViewsTests` holds this list for every CW plugin and fails when a plugin's view takes the place of a nop storefront
view that is not on it. Two more replace nop's **only in a request whose order goes to the customer's branch** (a store linked
to Odoo): `Views/BranchDelivery/OpcShippingAddress.cshtml` and `ShippingAddress.cshtml`, over a theme's `Checkout/` views too.

The order totals and the flyout cart are the ones a theme is most likely to have restyled; the registration page is the
next, since nop's themes often restyle the form.

**When enabling or changing a theme, do this:**

1. Confirm which theme is active per store and per environment —
   `SELECT Name, Value, StoreId FROM Setting WHERE Name LIKE 'storeinformationsettings.defaultstoretheme'`.
   Also check `storeinformationsettings.allowcustomertoselecttheme`: if it is on, customers can land on a
   theme nobody tested and the answer is not single-valued.
2. For each active theme, check whether any of the six files above exists under `~/Themes/{theme}/Views/`.
   Known today (4.9 source, 2026-10-26): `CW.StandardTest` ships four of them (`Order/Details`, both `ReturnRequest`
   views, `FlyoutShoppingCart`), so with CW.Core installed its versions of those four never render; `CW.Standard` ships
   none of them.
3. Every hit is a decision, not a bug: either the plugin's fork absorbs that theme's styling, or that view
   moves out of the plugin. Do not "fix" it by reordering the expander — putting themes first would break
   every packname screen.
4. Re-run this check after any phase that forks a new storefront view. Keep the table above current; it is
   the whole point of this section.

Admin views are unaffected — themes do not apply to the admin area.

**Final 5.00: a theme can also replace a plugin view given by path** (`Nop.Web.Framework/Themes/ThemeableRazorViewEngine.cs`,
new in the final release, registered as `IRazorViewEngine`). When a storefront request asks for a view by an explicit
`~/Plugins/<folder>/….cshtml` path (`View(path)`, `PartialView(path)`, `<partial name="~/Plugins/…">`,
`RenderPartialViewToStringAsync(path, …)`), nop first tries `~/Themes/{theme}/Plugins/<folder>/….cshtml` and uses the
plugin's file only when the theme has none. It does not apply to the admin area, to paths with an `Admin` segment, or to
views found **by name** — CW.Core's forks of nop views above still come from the expander, ahead of the theme. So a
theme cannot replace a CW fork, but it can replace any CW.Core storefront view CW.Core opens by path (the packname
checkout, subsidy catalogue and other CW-own views). When a theme is enabled, also check for a
`~/Themes/{theme}/Plugins/CW.Core/` folder: anything in it replaces CW.Core's file silently.

### 10.5 Porting a plugin from 4.90 to 5.00

Found porting `ExternalAuth.SSO` (2026-10-19). Check every one of these in each plugin brought across; most fail
**silently** — a clean build proves little.

| # | Change | What to do | How it fails if missed |
|---|---|---|---|
| 1 | `net9.0` → `net10.0`; `plugin.json` `SupportedVersions` `"4.90"` → `"5.00"` | Edit the `.csproj` and `plugin.json` | Plugin not loaded |
| 2 | `IWebHelper` moved from `Nop.Core` to `Nop.Services.Helpers` | `using Nop.Services.Helpers;` — in C# **and** in views (`@inject`, `_ViewImports`) | C#: build error. Views: Razor error on first request (lessons #3) |
| 3 | AutoMapper replaced by Mapster | Rewrite profiles on `BaseMapperProfile` (§4); `AutoMapperConfiguration` → `MapperConfiguration` | Build error |
| 4 | `Create.TableFor<T>()` removed | `this.CreateTableIfNotExists<T>()` (§8.3) | Build error |
| 5 | **Plugin views compile at runtime** (`AddRazorRuntimeCompilation`) | Grep every `.cshtml` for moved or renamed types, then load each page | Build passes, page dies on first request |
| 6 | **nop's JSON keeps C# names as declared** (Newtonsoft + `DefaultContractResolver`, `ServiceCollectionExtensions.cs:331`) — a model's properties arrive PascalCase (`data.Success`, DataTables rows), an anonymous `new { success }` arrives lowercase | Read the action before writing the handler, and read the name it actually sends | `undefined` everywhere, no error — buttons silently do nothing (lessons #10; 4.9 #23) |
| 7 | Host package versions changed (e.g. `Microsoft.IdentityModel.*` 8.16.0 in `Nop.Web` 5.00) | Pin plugin packages to the host's versions, and take third-party packages at a version whose floor is at or below them | Builds, then a `FileLoadException` / `MissingMethodException` at runtime |
| 8 | Plugin updates run only when the version changes | Bump `plugin.json` `Version` (`…_DATA_x.y`) for any change `UpdateAsync` or an `Update` migration must apply | Update code never runs |
| 9 | Copied nop method bodies (§10.3) | Re-diff each against the 5.00 base method | Old behaviour, no error |
| 10 | **nop 5.00 no longer registers `IActionContextAccessor`** (obsolete in ASP.NET Core 10, ASPDEPR006) | Build the context from the endpoint (`httpContext.GetEndpoint()?.Metadata.GetMetadata<ActionDescriptor>()` + `GetRouteData()`), as `CW.Common`'s `HttpContextHelper` now does; check every `EngineContext.Current.Resolve<T>()` / `GetService` in the plugin against 5.00's registrations | Resolves to `null`; every controller / action check answers false, no error (lessons #19) |
| 11 | **A plugin that compiles against another plugin's DLL** (§10.2 Pattern C) | Declare it in `plugin.json`: `"DependsOnSystemNames": [ "CW.Core" ]` — nop then refuses the install until CW.Core is installed | Installs, then the site fails to start: the plugin's types cannot load without the other plugin's assembly (lessons #22) |
| 12 | **Nullable context and MVC model binding** | Leave a ported plugin without a nullable context unless its models are written for one; remove stray `?` annotations rather than adding `<Nullable>annotations</Nullable>` | With annotations on, every non-nullable `string` on a bound model is implicitly `[Required]`: a form that leaves one blank fails validation silently and saves nothing (lessons #23) |
| 13 | **`NopHtml.Add*/Append*ScriptParts` and `*CssFileParts` take the raw `~/` path** | Pass `"~/Plugins/<Folder>/…"`, never `Url.Content(...)` | `ArgumentException: The path in 'value' must start with '/'` on first request of the page (lessons #24) |

After a port: build, start the site, open every admin and storefront page the plugin owns, and run its flows. Record
what the port changed in the plugin's reference doc (`References/`).

### 10.6 Applying a nopCommerce fix release (5.00.x)

A fix release changes `NopVersion.MINOR_VERSION` only; `CURRENT_VERSION` stays "5.00", so every plugin's
`SupportedVersions: ["5.00"]` still loads. Checked for 5.00.1 on 2026-11-11 (`CWPlans/Nop_5.00.1_Upgrade_Record.md`)
and for 5.00.2 on 2026-12-03 (`CWPlans/Nop_5.00.2_Upgrade_Record.md`).

1. **Diff the release against the last commit, ignoring line endings.** The release ships different line endings,
   so `git diff` lists almost every file. Extract the committed nop folders (`git archive HEAD Libraries Presentation
   Build Tests/Nop.Tests` plus the nop plugins) and compare with `diff -rq --strip-trailing-cr` against the release.
   Compare the working tree with the release the same way to confirm it was copied in completely.
2. Look up every changed file in §10.3 (copied method bodies), §10.4 (CW.Core's forked views) and the `CW.Standard`
   theme's views, and check whether a CW class derives from, replaces or calls it.
   **2b.** For every nop action that gains a filter attribute or a guard, look for CW actions or copies of the same
   kind: CW has them without the fix. 5.00.2's `[ValidateQueryParams]` on nop's admin popups pointed at sixteen CW
   popups that wrote the same query values into script.
3. Compare package references added to nop's `.csproj` files with the CW plugins' packages (lessons #11).
4. A change to a nop `IPermissionConfigManager` default reaches new databases only: `InsertPermissionsAsync` adds
   missing permission records at start-up and never changes existing mappings.
5. A nop plugin whose `plugin.json` version moved is updated at the next start (`UpdatePluginsAsync`). If it has no
   `UpdateAsync`, its new resources and settings are not installed on an existing database.
6. Record the result in `CWPlans/Nop_<version>_Upgrade_Record.md`.

---

## 11. Project Reference Rules

| Plugin | References |
|---|---|
| `ExternalAuth.SSO` | `Nop.Web` (since 2026-10-20, for `SystemWarningCreatedEvent`, which feeds System → Warnings) |
| `Payments.NABGateway` | `Nop.Web` only (the 4.9 references to `Nop.Web.Framework`, which `Nop.Web` brings, and to the unused `CW.Common` were dropped in the 5.00 port) |
| `Integration.Odoo` | `Nop.Web`, and the built `Nop.Plugin.CW.Core.dll` (§10.2 Pattern C; `NopCommerce.sln` builds CW.Core first). The 4.9 reference to `Nop.Web.Framework` was dropped |
| `CW.Dashboard` | `Nop.Web`, and the built `Nop.Plugin.CW.Core.dll` (§10.2 Pattern C, the same as `Integration.Odoo`; `NopCommerce.sln` builds CW.Core first) |
| `CW.Core` | `Nop.Web`, `CW.Common` |
| `CW.Freight` | `Nop.Web` only. CW.Core reaches it by SystemName through `IShippingPluginManager`, with no assembly reference either way |
| `CW.ThemeCore` | `Nop.Web` only. No reference to CW.Core in either direction |
| `CW.Theme.Standard` | `Nop.Web`, and `Nop.Plugin.CW.ThemeCore` as a `<ProjectReference>` with `Private=false` and `ExcludeAssets=runtime` (§10.2 framework exception). `DependsOnSystemNames` names `CW.ThemeCore` |
| Any new secondary plugin | `Nop.Web`, optionally `CW.Common`. Coupling to `CW.Core` per §10.2 — ask first. |

`Nop.Web` transitively brings in `Nop.Core`, `Nop.Data`, `Nop.Services`, and `Nop.Web.Framework` — do not add those as separate references.

`CW.Common` is a lightweight library for utilities with no plugin-specific logic (`PluginHelper`, `FormatHelper`, `HttpContextHelper`). It must remain free of domain logic.

---

## 12. Plugin Scaffold

### Folder Structure

```
Plugins/Nop.Plugin.CW.<Feature>/
├── Nop.Plugin.CW.<Feature>.csproj
├── plugin.json
├── logo.jpg
├── <Feature>Plugin.cs                           : BasePlugin
├── Infrastructure/
│   ├── NopStartup.cs                            : INopStartup (DI registration + Order)
│   ├── ViewLocationExpander.cs                  (if plugin ships Razor views)
│   └── RouteProvider.cs                         (if plugin ships routes)
├── Domain/                                      Entity classes : BaseEntity
├── Data/
│   ├── Mapping/                                 NopEntityBuilder<T> for each entity
│   ├── Migrations/                              FluentMigrator [NopMigration(...)]
│   ├── MigrationVersions.cs                     Centralised migration timestamp constants
│   └── <Plugin>NameCompatibility.cs             INameCompatibility
├── Services/                                    IXxxService + XxxService
├── Mapping/Builders/                            IOrderedMapperProfile entries
├── Validators/                                  AbstractValidator<TModel>
├── Models/
├── Areas/Admin/
│   ├── Controllers/
│   ├── Factories/
│   ├── Models/
│   └── Validators/
└── Views/
    ├── _ViewImports.cshtml
    ├── Configure.cshtml
    └── <Feature>/...
```

### `.csproj` Template

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <OutputPath>$(SolutionDir)\Presentation\Nop.Web\Plugins\CW.<Feature></OutputPath>
    <OutDir>$(OutputPath)</OutDir>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
  </PropertyGroup>
  <ItemGroup>
    <Content Include="logo.jpg"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
    <Content Include="plugin.json"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
    <Content Include="Views\Configure.cshtml"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="$(SolutionDir)\Presentation\Nop.Web\Nop.Web.csproj" />
    <ClearPluginAssemblies Include="$(SolutionDir)\Build\ClearPluginAssemblies.proj" />
  </ItemGroup>
  <Target Name="NopTarget" AfterTargets="Build">
    <MSBuild Projects="@(ClearPluginAssemblies)" Properties="PluginPath=$(OutDir)" Targets="NopClear" />
  </Target>
</Project>
```

### `plugin.json` Template

```json
{
  "Group": "CW",
  "FriendlyName": "CW <Feature>",
  "SystemName": "CW.<Feature>",
  "Version": "1.0",
  "SupportedVersions": [ "5.00" ],
  "Author": "Total Image Group",
  "DisplayOrder": 10,
  "FileName": "Nop.Plugin.CW.<Feature>.dll",
  "Description": "..."
}
```

### Required Wiring Checklist

- [ ] `plugin.json` present, `SupportedVersions: ["5.00"]`, `SystemName` unique
- [ ] `INopStartup` registers all services as `AddScoped` with a sensible `Order` (after `CW.Core` if depending on it)
- [ ] FluentMigrator migrations under `Data/Migrations/` with timestamps from `MigrationVersions.cs`
- [ ] `INameCompatibility` registered for every entity (`{PLUGIN_ABBREVIATION}_{EntityName}` — see §7)
- [ ] Admin controller inherits the right base (see §9.1)
- [ ] Admin forms have FluentValidation validators
- [ ] Mapster profile (`BaseMapperProfile`) if the plugin maps more than a few fields
- [ ] Plugin views reachable through `ViewLocationExpander` registered in `NopStartup`
- [ ] No edits to anything outside `Plugins/Nop.Plugin.CW.*` or `CWLibraries/CW.Common`

---

## 13. Nop.Plugin.CW.Core — Full Reference

> **§13–§21 describe CW.Core on nopCommerce 5.00**, checked against this repository's code on 2026-10-31, after the
> port (`CWPlans/CWCore_Port_Reference.md`). Where they say "phase N" without more, they mean a phase of the 4.9
> subsidy / packname fix strategy (`CWPlans/Deprecated/Subsidy_PackName_Fix_Strategy.md`), which is when that behaviour
> was built; the port's own parts are named as such. Keep these sections current when the code changes.

### 13.1 Plugin Metadata

| Field | Value |
|---|---|
| SystemName | `CW.Core` |
| Group | `CW` |
| FriendlyName | `CW Core Plugin` |
| Supported NOP Version | `5.00` (`plugin.json` `SupportedVersions`; version `2026_10_31_DATA_0.2` at the end of the port, `2026_11_09_DATA_0.2` with the subsidy expiry reminders, `2026_11_25_DATA_0.4` with order approvals, `2026_11_25_DATA_0.5` with the packname customer key, `2026_12_01_DATA_0.6` with the delivery address source and PO number at placement, `2026_12_01_DATA_0.7` with the product-page grid standing aside for a product that takes text, `2026_12_14_DATA_0.8` with self-registration, `2026_12_22_DATA_0.9` with the order's PO number, `2026_12_22_DATA_0.11` with the branch delivery of orders without a packname in a store linked to Odoo, `2026_12_28_DATA_0.12` with the refusal of a choice Odoo does not sell, `2026_12_28_DATA_0.13` with the word each store reads for its subsidies, `2026_12_30_DATA_0.14` with the refusals of a switched-off or deleted subsidy, `2026_12_31_DATA_0.15` with the link that finishes an exchange on another store, `2026_12_31_DATA_0.16` with the store credit of a return withdrawn when its order is cancelled, `2026_12_31_DATA_0.17` with the store credit of a deleted order given back, `2026_12_31_DATA_0.18` with the registration method per store and the department with every method) |
| DLL | `Nop.Plugin.CW.Core.dll` |

### 13.2 Key Domains

| Domain | Entity | Service Interface |
|---|---|---|
| Branches | `Branch`, `BranchAddressMapping` | `IBranchService` |
| MultiStores | `Department`, `CostCenter` | `IMultiStoreService` |
| PackNames | `PackName`, `PackNameList` | `IPackNameService` |
| Customers | `CustomerBranch` | `ICustomerOverrideService` |

### 13.3 Folder Structure

```
Nop.Plugin.CW.Core/
├── Areas/Admin/
│   ├── Components/        — Admin ViewComponents (panels injected into NOP pages)
│   ├── Controllers/       — Admin controllers
│   ├── Factories/         — Admin model factories
│   ├── Models/            — Admin view models (grouped by feature)
│   ├── Validators/        — FluentValidation validators
│   └── Views/             — Admin Razor views
├── BusinessLogic/         — Orchestrator classes coordinating multiple services (see §6.13)
├── Data/
│   ├── Mapping/           — LinqToDB entity builders (NopEntityBuilder<T>), one folder per feature
│   ├── Mapping/CWNameCompatibility.cs  — Entity → table name map
│   ├── Migrations/        — one SchemaMigration: every table and the extra indexes (the 4.9 history of 33
│   │                        migrations was not ported, decision D1; the SQL views, functions and procedures are
│   │                        created by ICWDatabaseService on install and update); a table added since also has
│   │                        an Update migration for sites already installed (Subsidies/SubsidyReminderMigration)
│   └── MigrationVersions.cs — InitialSchema, SubsidyReminder, OrderApproval, ApprovalRuleUniqueScope, PackNameCustomerForeignKey, PackNameOrderDeliveryDetails, ImpersonationTokenLink
├── Background/            — IBackgroundTaskQueue + QueuedHostedService
├── Components/            — Public store ViewComponents (selector, info strip, subsidy bar, widgets)
├── Constants/             — Widget zones, activity types, message template / token names
├── Content/               — CW's own CSS / JS, by feature (admin under Content/Admin/) — see §9.8
├── Domain/                — Domain entities grouped by feature
├── Extensions/            — Extension methods (icon HTML helpers, entity and import-result extensions)
├── Factories/             — Public store model factories
├── Filters/               — Action filters; the global MVC filters are listed in §13.4
├── Helpers/               — Business helpers
├── Infrastructure/        — DI startup, Mapster profile, view expander and its nine locations, packname panel providers
├── Models/                — Public store view models
├── Services/              — Service layer grouped by feature
├── Validators/            — Public store FluentValidation validators
├── Views/                 — Public store Razor views
├── lib/                   — Vendored JS libs (tom-select only)
├── CWCoreDefaults.cs     — Constants (route names, menu system names, SP names)
├── CWCorePlugin.cs       — Plugin lifecycle
└── RouteProvider.cs       — Custom route registrations
```

### 13.4 Service Registrations (NopStartup)

All registered as **Scoped** unless noted:

| Interface | Implementation |
|---|---|
| `ICustomerService` | `CustomerOverrideService` |
| `IShoppingCartService` | `ShoppingCartOverrideService` — also the unit price: when the line's combination has its own price, the price of a ticked checkbox no combination is made of is added to it (nop adds no option's price to a combination price). A percentage adjustment is a percentage of the combination's price; the sum is rounded as nop rounds; the amount added takes no discount, as nop discounts a combination price on that price alone. Calls nop's method first, so it copies no nop body. In a store linked to Odoo its cart check refuses an order without a packname from a visitor or a customer without a branch, exchange replacements excepted (`GetBranchDeliveryWarningAsync`, `PackName_Order_Shipments.md` §9.0b). It refuses a complete choice of options that the product's list does not have (`GetShoppingCartItemAttributeWarningsAsync`, `IOrderableCombinationService`), except in the wishlist and for an approved replacement already in the cart |
| `IOrderableCombinationService` | `OrderableCombinationService` (`Services/Catalog/`) — the combinations of a product that can be ordered, kept in the product's generic attribute `CW.OrderableCombinations`. A product without a list is sold as nop sells it. The Odoo product sync writes the list (`Odoo_Plugin_Reference.md` §15); the cart, the bulk-ordering grid and the exchange form read it. No switch |
| `IBranchDeliveryService`, `BranchDeliveryContext` (scoped) | `BranchDeliveryService` — the delivery address of an order without a packname in a store that delivers them only to the customer's branch: the customer's own copy of the branch's address. Which stores, and which address, is another plugin's answer (`IBranchDeliveryProvider`, `Infrastructure/`; implemented by the Odoo plugin). No provider, no store limited |
| `ICheckoutModelFactory` | `CheckoutOverrideModelFactory` — nop's checkout models; when the order goes to the branch, no "Ship to the same address" and no other delivery address |
| `IProductAttributeParser` | `ProductAttributeParserOverride` — finds a line's combination without the checkboxes no combination is made of (nop would match none, and the line would lose the variant's price, SKU, stock and picture). Only checkboxes, so a new dropdown or colour still matches nothing, as nop's *Generate all combinations* and *Add combination* need. A caller comparing every option (`ignoreNonCombinableAttributes: false`) gets nop's answer, and a product without combinations finds none. Both rules return to nop at once for a line that ticks no checkbox, and read no feature switch. The Odoo product sync resolves this override too. Built for the Odoo sync's "Add Name" checkbox (`Odoo_Plugin_Reference.md` §4.6) |
| `IAclService` | `AclOverrideService` |
| `IOrderTotalCalculationService` / `IOrderTotalCalculationOverrideService` | `OrderTotalCalculationOverrideService` — the packname settlement quote and totals, and the tax with the subtotal discount the order gives (`SubTotalDiscountLimitScope`; `subsidy-system.md` §7) |
| `IOrderProcessingService` / `IOrderProcessingOverrideService` | `OrderProcessingOverrideService` — packname placement, `SettleOrderAsync`, the delegated placement for own-placement payment methods |
| `IProductService` | `ProductOverrideService` — the catalogue gate in search and the featured / homepage lists |
| `IPdfService` / `ICWPdfService` | `PdfOverrideService` / `CWPdfService` |
| `IOrderReportService` | `OrderReportOverrideService` — subsidy added back to the profit report |
| `IShipmentService` | `ShipmentOverrideService` — shipment list filters by destination address |
| `IReturnRequestService` | `ReturnRequestOverrideService` — return availability counts requested units without Rejected / Cancelled returns, so a rejected return's units can be returned again (`Exchanges_Returns_CreditNotes_Reference.md` §6.2) |
| `IPluginService` | `PluginOverrideService` — plugin role limits read the signed-in roles |
| `ICustomerRegistrationService` | `CustomerRegistrationOverrideService` — the landing after sign-in |
| `IPackNameCatalogGate` | `PackNameCatalogGate` — what a packname may see (§15.2) |
| `ICWFeatureService` / `ICWFeatureGuard` / `ICWFeatureBlockResultBuilder` | the feature switches (`Feature_Toggles_Reference.md`) |
| `ICWOrderService`, `ICWAddressService`, `IPackNameShippingAssignmentService`, `ISubsidyCatalogCartService`, `ISubsidyAllocationService` | packname order / address / shipping-assignment / bar / allocation services |
| `ISettlementPipeline` | `SettlementPipeline` over `SubsidySettlementSource` (1) and `CreditNoteSettlementSource` (2) |
| `IReturnCaseService`, `IExchangeMessageService`, `IExchangesDisplayService`, `IExchangeWorkflowMessageService` | exchanges / returns |
| `IBulkOrderService`, `IBulkOrderGridBuilder`, `IBulkOrderAvailabilityProvider`, `IBulkOrderPricingService`, `IBulkOrderProductPageService`, `IBulkOrderEntryService`, `BulkOrderProductPageContext` | bulk ordering (its own docs) |
| `IMessageTokenProvider` | `MessageTokenProviderOverride` |
| `IBranchService` | `BranchService` — also `GetNearestDefaultShipAddressAsync`: the branch's default ship address, else the nearest parent's (deleted branches passed over, a loop stopped), the address an account without one is given a copy of |
| `IMultiStoreService` | `MultiStoreService` |
| `IPackNameContext` | `PackNameContext` |
| `IPackNameService` | `PackNameService` |
| `ICWDatabaseService` | `CWDatabaseService` |
| `ILocalizationService` | `LocalizationOverrideService` — every language resource, and an e-mail template's subject and body while an e-mail is prepared, in the word the store reads for its subsidies. An e-mail or PDF about an order or a customer opens `SubsidyWordingScope.Begin(storeId)` first; a page uses the store of its address (`subsidy-system.md` §16) |
| `ISubsidyWordingService` | `SubsidyWordingService` — changes the word in one text that is not a language resource. nop's localization service depends on it, so it must not ask for a service that reads resources |
| `ICountryService`, `IStateProvinceService` | `CountryOverrideService`, `StateProvinceOverrideService` (`Services/Directory/`) — the lists in a language, which fail in nop when a name is not in the cache (§4, *Sorting by a localized name*). The records come from nop's own method, and the list is kept under nop's cache key. They go when every server runs a .NET or nop release with the fix (§10.3) |
| `IActivityLogModelFactory` | `ActivityLogOverrideModelFactory` — the activity type names in the store's word |
| `ICreditNotesService` | `CreditNotesService` |
| `IExchangeService` | `ExchangeService` |
| `ISubsidyService` | `SubsidyService` |
| `ISubsidyOrderingService` | `SubsidyOrderingService` |
| `ISubsidyCreditService` | `SubsidyCreditService` |
| `ISubsidyReportingService` | `SubsidyReportingService` |
| `IPackNameShippingMethodService` | `PackNameShippingMethodService` — the CW.Freight methods of a store, for the store and branch pickers, and the filter that keeps only offered names on every save (no reference to CW.Freight) |
| `IPackNameProvisioningService` | `PackNameProvisioningService` — a new branch's default list (`UseBranchesAsPackNameList`) and a packname for a customer an admin links to a branch (`UseStaffAsPackName`), PackName-gated; also what the two Generate buttons run. Called explicitly, not an event consumer. Provisioning skips a customer whose name the target list already has: `ProvisionCustomerBranchAsync` / `ApplyCustomerBranchAsync` return the reason (the customer page shows it as a warning), *Generate packnames* logs it. A customer without an address of their own gets a copy of the nearest branch address (their name and e-mail, the branch name as company when the store shows one) as billing and shipping, since the packname checkout bills the ordering customer's own addresses. A packname created for a customer whose account is not active yet is switched off, and the customer's `CW_PackNameAwaitsAccount` attribute names it until the account is activated (`PackNameAccountActivationEventConsumer`). The customer's own cart lines of no packname, exchange replacements included, move into the packname's cart (`AssignWaitingCartItemsAsync`, called by `PackNameCustomerBranchEventConsumer` on every packname save, so also for one created or linked by hand). `SetShippingAddressFromBranchAsync` gives a customer registered without a packname the same copy as shipping address. `CreatesPackNameForBranchCustomersAsync` / `NewCustomerPackNameNameExistsAsync` answer the self-registration form before nop creates the account |
| `IPackNameRegistrationService` | `PackNameRegistrationService` — registers a packname with its optional account (random password, profile, attributes, default roles, branch link, its own copy of the delivery address — else of a valid profile address, else of the nearest branch address), subsidy assignments and welcome e-mail in one transaction (`PackNameTransaction.Begin`, read committed); the storefront add form and the Excel import both call it, and the name is checked again inside the transaction |
| `IPackNameImportService` | `PackNameImportService` — the Excel import for **two importers**: a manager (`BuildLayoutAsync`, storefront `PackNameController`) and an administrator (`BuildAdministratorLayoutAsync`, `MultiStoreController` region *PackName Import*); both build the layout through the protected `BuildLayoutForImporterAsync`. Template per store settings (the manager settings shape only a manager's), the file check (`CheckFileAsync`), read (the upload is copied into memory), check every row (nop's `CustomerInfoValidator` / `AddressValidator` included), then write ten rows per transaction, stopping at a batch refused while written; error report. The page's JSON is `PackNameImportResultExtensions.ToPageAnswer()` |
| `IPackNameBulkService` | `PackNameBulkService` (`Services/PackNames/Bulk/`) — the admin packname grids' bulk Activate / Deactivate / Move / Delete (single save's and delete's rules, ten per transaction, each batch reading its rows and target again, the consumer's cache keys cleared again after each commit) and the Excel export; see `CWPlans/MultiStore_Management_Reference.md` §8h |
| `ISelfRegistrationService`, `SelfRegistrationContext` (scoped), `ISelfRegistrationModelFactory` | Storefront self-registration (`MultiStore_Management_Reference.md` §8i): what the store's form offers (`GetOptionsAsync`), the check of a post (`ValidateAsync`, run by `SelfRegistrationFilter` before nop's action, the choice kept in the context) and the write on `CustomerRegisteredEvent` (`ApplyAsync` from `SelfRegistrationEventConsumer`, in one transaction: branch link, packname, department, subsidy; the branch's address when there is no packname). The fields are drawn by `SelfRegistrationViewComponent` in CW.Core's copy of nop's `Customer/Register.cshtml` |
| `IPackNameLandingService` | `PackNameLandingService` — where a customer lands after sign-in, packname selection or impersonation (subsidy catalogue, then bulk ordering) |
| `IPackNameWorkflowMessageService` | `PackNameWorkflowMessageService` — the welcome e-mail of a manager-created customer (`Customer.Subsidy.CustomerRegistrationImport`, nop's set-password link, `%PackName.*%` / `%Subsidy.SubsidyName%` tokens) and the subsidy expiry reminders (`Customer.Subsidy.ExpiryReminder.FollowUp1` – `3`, `%Subsidy.ExpiryDetails%` / `%Subsidy.DaysLeft%`) |
| `ICustomerSubsidiesModelFactory` | `CustomerSubsidiesModelFactory` — the My Subsidies page |
| `ISubsidyReminderService` | `SubsidyReminderService` — the subsidy expiry reminders: the send of the hourly task `ProcessSubsidyExpiryRemindersTask` and the save of the card on Promotions › Reminders (`subsidy-system.md` §15) |
| `IBackgroundTaskQueue` | `BackgroundTaskQueue` (Singleton); `QueuedHostedService` as `IHostedService` |
| `ICustomersLogic`, `IExchangesLogic`, `IReturnSubmissionLogic`, `IReturnResolutionLogic`, `IBulkOrderLogic` | the business-logic classes (§6.13). `CustomersLogic` starts and ends a session as the customer of a return, on the current store or through a link to another one |
| `IPackNamePanelProvider` | `SubsidyPackNamePanelProvider` (§21) |
| `IOrderApprovalRuleService`, `IOrderApprovalService`, `IOrderApprovalWorkflowMessageService`, `IOrderApprovalInstallService`, `OrderApprovalPlacementContext` (scoped) | Order approvals (`CWPlans/Order_Approval_Analysis.md` §9–§10): the rule check on the placed order (payment method, order total, the ordering customer's branch and departments); the hold, decisions, reminders and expiry (depends on `IOrderProcessingOverrideService`); the e-mails; the install of templates and task; a held plain order's e-mails kept until it is settled |
| `IOrderPONumberService` | `OrderPONumberService` — the PO number of a whole order, kept in the checkout attribute the store chooses (`Order_Approval_Analysis.md` §14): which attributes can be used, filling it in from the one packname of the cart, whether the customer may leave it for the approver, reading it from an order, copying it to an exchange replacement, and the approver's entry (`SetByApproverAsync` changes the order and leaves the save to the caller). Its rules without a database are in `Helpers/OrderPONumberHelper`. It takes `IOrderApprovalRuleService` as `Lazy<>`, which breaks a constructor cycle (`ServiceCycleTests`) |
| `IApprovalRuleService` | `ApprovalRuleService` — the one rule of a branch or department, and the approvers its e-mails name (found or created per store) |
| `IApproverService`, `IOrderApprovalReportService` | `ApproverService` — the list of approvers, edit, replace in every rule, remove; `OrderApprovalReportService` — the admin list of approvals (repositories only: the menu reads it) |
| `IOrderApprovalModelFactory` (public), `IOrderApprovalAdminModelFactory`, `IOrderApprovalListModelFactory`, `IApprovalRuleModelFactory` | The approver's review page and the status the customer sees; the Approval card of the admin order page; the admin lists of orders and approvers; the approval panel of the branch and department forms |
| Admin factories | `CustomerOverrideModelFactory` (as nop's `ICustomerModelFactory` too), `BranchModelFactory`, `MultiStoreModelFactory`, `PackNameModelFactory`, `SubsidyModelFactory`, `CWSettingModelFactory`, `CWAddressModelFactory`, `CreditNotesModelFactory`, `ReturnRequestOverrideModelFactory` (CW interface only: the admin return list is nop's), `SubsidyReminderModelFactory`, `ExchangeSettingsModelFactory`, `PackNameOrderModelFactory`, `ReturnRequestExchangeModelFactory` |
| Public factories | `PackNameModelFactory`, `ShoppingCartOverrideModelFactory` (as nop's `IShoppingCartModelFactory` too), `PackNameCheckoutModelFactory`, `ExchangesModelFactory`, `ReturnRequestItemModelFactory`, `ReturnRequestOverrideModelFactory` (as nop's), `PackNameOrderModelFactory`, `SubsidyCatalogModelFactory`, `CustomerSubsidiesModelFactory`, `OrderOverrideModelFactory` (as nop's `IOrderModelFactory`), `BulkOrderModelFactory`, `SelfRegistrationModelFactory`. `PackNameCheckoutModelFactory` pre-selects the ordering customer's own address for a packname whose branch has none while home delivery is on |

**Global MVC filters** (`services.Configure<MvcOptions>`, order 1): `ReturnRequestAdminFilter`,
`PackNameCheckoutRedirectFilter` (nop's cart and checkout go to the packname checkout), `BranchDeliveryCheckoutFilter`
(order 2: in a store linked to Odoo, nop's checkout delivers an order without a packname to the customer's branch),
`AddShipmentDestinationFilter`, `PackNameOrderAdminGuardFilter`,
`ReturnRequestSubmitFilter` (new in 5.00: nop's return post with *Exchanges* off or a guest's withdrawal link refuses more
units than CW's return page offers), `ReturnReasonActionDeleteGuardFilter` (nop's delete of a return reason or action
is refused while a return records it), `ReturnRequestDeleteGuardFilter` (nop's delete of a return is refused unless it
was rejected or cancelled and put no units back in stock), `SubsidyRemindersSaveFilter` (nop's save of Promotions › Reminders also
validates and saves the subsidy expiry card; acts only on a post that carries the card),
`OrderApprovalAdminGuardFilter` (nop's admin status change, shipment and line / total / shipping-method edits are
refused on an order held for approval), `SelfRegistrationFilter` (nop's storefront registration post: the branch,
department and subsidy the store asks for, and a packname name the branch's list already has, are refused before nop
creates the account) and `ImpersonationFinishedFilter` (after nop's `/logout` ends a session a link opened, signs staff
out of that store and sends them back to the return).

**Event consumers** are found by nop, not registered here; besides `EventConsumer`, the ones a reader looks for are
`PackNameCustomerBranchEventConsumer` (customer and packname kept in one branch; the customer's waiting cart lines moved into the packname),
`PackNameCustomerDeletedEventConsumer` (a deleted customer is no packname's customer, GDPR delete included) and
`CustomerPermanentlyDeletedEventConsumer` (a GDPR delete also deletes the packname cart lines the cart override hides) and
`ReturnReasonActionDeletedEventConsumer` (a deleted return reason or action takes its CW rules and links with it) and
`CancelledOrderReturnsEventConsumer` (a staff note on a cancelled order for what its approved returns already gave) and
`OrderApprovalEventConsumer` (checks and holds an order on `OrderPlacedEvent`, sends a plain order's approval e-mails on
`PlainOrderSettledEvent`, keeps a held order Pending on `OrderStatusChangedEvent`, ends the approval of a cancelled or
deleted order) and `ApprovalRuleEventConsumer` (switches off the approval rule of a deleted branch or department) and
`SelfRegistrationEventConsumer` (writes the self-registration choice; acts only when the filter kept one, so the
`CustomerRegisteredEvent` of the manager's add and the import is left alone) and `PackNameAccountActivationEventConsumer`
(on every customer update: switches on the packname that waits for the account, the first time the account is active).

The full list is `Infrastructure/NopStartup.cs`; this table names what a reader is likely to look for.

### 13.5 Route Overrides

| Route Name | Pattern | Controller → Action |
|---|---|---|
| `CW.Plugin.Admin.Customer.List` | `admin/customer/list` | `ExtendedCustomer.List` |
| `CW.Plugin.Admin.Customer.Create` | `admin/customer/create` | `ExtendedCustomer.Create` |
| `CW.Plugin.Admin.Customer.Edit` | `admin/customer/edit/{id}` | `ExtendedCustomer.Edit` |
| `CW.Plugin.Admin.MultiStore.Edit` | `admin/multistore/edit/{id}` | `MultiStore.Edit` |
| `PackNameCheckout` | `packname/checkout` | `PackNameCheckout.Checkout` |
| `CW.Exchanges.Gather` / `CW.Exchanges.Summary` | `exchangereturns/gather/{orderId}` / `exchangereturns/summary` | `Exchanges.Gather` / `Exchanges.ReturnRequestSummary` |
| `Plugin.CW.Core.SubsidyCatalog.Items` / `.Bar` / `.ProductGroupHeaders` | `SubsidyCatalog/Items` / `Bar` / `ProductGroupHeaders` | `SubsidyCatalog.*` (AJAX) |
| `CWCoreDefaults.BULKORDER_*` | `bulkordering`, `bulkordering/items`, `/grid`, `/addtocart` | `BulkOrder.*` |
| `Plugin.CW.Core.CreditsForMe` | `Credits/CreditsForMe` | `CreditNotes.CreditsForMe` |
| `Plugin.CW.Core.CustomerSubsidies` | `customer/subsidies` | `CustomerSubsidies.Index` (My Subsidies, follows the selected packname) |
| `Plugin.CW.Core.SubsidyCatalog` | `SubsidyCatalog` | `SubsidyCatalog.Index` — the landing route name (`CWCoreDefaults.SubsidyCatalogRouteName`) |
| `PackNameCheckoutCompleted` | `packname/checkout/completed/{orderId:int?}` | `PackNameCheckout.Completed` — nop's `checkout/completed` re-routes here for a packname order (`PackNameCheckoutRedirectFilter`) |
| `Plugin.CW.Core.OrderApproval.Review` / `.Accept` / `.Decline` | `orderapproval/{token}`, `/accept`, `/decline` | `OrderApproval.*` — the approver's page from the e-mail link; open on a private or closed store; registered by `Infrastructure/OrderApprovalRouteProvider` |
| `Plugin.CW.Core.Impersonation` | `impersonation/{token}` | `Impersonation.Start` — the link that lets staff act as a customer of another store, from *Impersonate* on a return |

### 13.6 Admin Controllers

| Controller | Key Responsibilities |
|---|---|
| `BranchController` | The standalone *CW Admin › Branches* page (`Branch/Index` → `List`): branch list, create / edit / delete, branch addresses. **Kept by the manager (as in 4.1)** and held to the same rules as Manage Store's `SaveBranch` — shipping picker and filter, provisioning on create, parent same-store and loop checks, store never written on edit, the children delete rule (`CWPlans/MultiStore_Management_Reference.md` §8f). Its address grid posts the branch as `EntityId` (`AddressDelete(int id, int entityId)`) |
| `MultiStoreController` | MultiStore/store management, departments, cost centers, packName lists, packNames |
| `SubsidyController` | CRUD for product groups, subsidies, subsidy-packName assignments, variations, topups |
| `ExtendedCustomerController` | Overrides nop's customer admin (`admin/customer/*` routes) — PackName and CreditNotes tabs, the branch link (provisioning on Create / Edit) |
| `ExchangesConfigController` | Exchange configuration: fee rules, reason / action / status rules, exchange settings (the storefront `Controllers/ExchangesController` is the returns wizard) |
| `OrderApprovalAdminController` | *Order approvals*: the list of orders and the list of approvers; approve, decline, send again, change approver (AJAX; not gated on the Approvals switch) |
| `CreditNotesController` | Credit notes: issue, delete, history, `MainReport` and the liability reports |
| `ReturnsController` | nop's return-request admin, overridden for the exchange workflow |
| `CWOrderController` | Admin shipment list with packname destinations; `OrderBadges` (POST, `Orders.OrdersView`) — the E / R flags of one page of an admin order grid (`IExchangeService.GetOrderReturnFlagsAsync`; nothing for a vendor; at most 500 ids) |

### 13.7 Admin View Components

| Component | Where injected |
|---|---|
| `PackNameExtensionPanelsViewComponent` | Customer edit page — extra panels |
| `PackNameSubsidiesViewComponent` | Customer edit page — subsidies card, rendered only for a role holding `CW.CORE.Admin.AccessMultiStore` (the view skips the card; the component also answers empty) |
| `AclDepartmentsViewComponent` | Category / Manufacturer / Product ACL — department mappings, listing only the departments of the stores the entity is mapped to (`MultiStore_Management_Reference.md` §8 9f) |
| `ExchangeSettingsComponent` | Exchange settings page |
| `FeeConceptViewComponent` | Fee concept UI |
| `FeeSettingsComponent` | Fee settings page |
| `OrderReturnRequestsViewComponent` | Order detail page — return requests |
| `OrderSubsidyCreditViewComponent` | Order detail page — the "Subsidy and store credit" rows on the Info and Payments cards (`subsidy-system.md` §7) |
| `PackNameOrderAdminDetailsViewComponent` | `AdminWidgetZones.OrderDetailsBlock` — the packname card of an order (destinations, per-packname lines) |
| `CWShipmentDestinationViewComponent` | Shipment add / details pages — the destination picker |
| `BulkOrderProductPageAdminViewComponent` | Product edit page — bulk-ordering settings |
| `OrderListBadgesViewComponent` | `OrderListButtons` (Sales → Orders) and `CustomerDetailsButtons` (customer edit page, Orders tab) — renders the `.cw-order-badges-config` div and registers `Content/Admin/Orders/admin.order.badges.js`, which adds the **E** / **R** badges to the order-number cell after each draw of `#orders-grid` / `#order-grid`; nothing for a vendor or without `Orders.OrdersView` |
| `SubsidyExpiryRemindersViewComponent` | Promotions › Reminders, zone `cw_admin_reminders_bottom` of CW.Core's copy of nop's page — the subsidy expiry card (switch, start date, three follow-ups); nothing while Subsidy is off for the store scope (for every store at the all-stores scope) |
| `OrderApprovalAdminViewComponent` | CW.Core's copy of nop's order page (`Order/Edit.cshtml`), first card — the order's approval, the links sent, and Approve / Decline / Send again / Change approver (`OrderApprovalAdminController`, AJAX); nothing for an order that never needed approval |

---

## 14. Domain Entities & Database Tables

### 14.1 Table Naming Convention

As of the CW rename, `CW.Core`'s tables were migrated from the old company-wide `TIG_` prefix to a plugin-specific `CORE_` prefix (see §7 and `CWNameCompatibility`):

- `CORE_*` — Branch / CustomerBranch / Department entities (no sub-abbreviation)
- `CORE_PN_*` — PackName, CostCenter, DepartmentManagerMapping, PackName order/cart/shipping entities
- `CORE_SUB_*` — Subsidy entities
- `CORE_EX_*` — Exchanges / CreditNote entities
- `CORE_RET_*` — Return cases (`ReturnCase`, `ReturnCaseLine`, `ReturnResolution`, `ReturnCharge`; `Domain/Returns`, enums `ReturnCaseStatus`, `ReturnLineDisposition`, `ReturnResolutionStatus` — `Exchanges_Returns_CreditNotes_Reference.md`)
- `CORE_APR_*` — Order approvals (`Approver`, `ApprovalRule`, `ApprovalRuleApprover`, `OrderApproval` — one per held order, unique `OrderId`, and `OrderApprovalRequest` — one per link sent, only the SHA-256 hash of its token; `Domain/Approvals`, enums `ApprovalScopeType` (branch, department), `OrderApprovalStatus` — `Order_Approval_Analysis.md`)
- `vw_CORE_*` — SQL Views (read-only, accessed via LinqToDB repositories)

Historical note: in 4.9 these tables were first named `TIG_CO_*`, `TIG_SUB_*`, `TIG_EX_*` and `vw_TIG_*`, and a rename migration (`RenameCWTablesVersion`) moved them in place. 5.00 starts from a new database (decisions D1, D2): `SchemaMigration` creates the `CORE_*` names directly, and no CW plugin uses the `TIG_` prefix any more.

### 14.2 PackName / Branch Entities

#### `Branch` → `CORE_Branch`
```
Id, ParentBranchId (nullable — hierarchy), BranchCode, Name, CardCode,
BranchNumber, StoreId (required), PaymentTerms, DomainRegistrationFilter,
ShippingMethod, Active, DefaultAddressId (nullable), CreatedOnUtc, UpdatedOnUtc, Deleted
```
Hierarchical via `ParentBranchId`; a parent is in the same store and never a descendant (both branch saves check).
Has many addresses via `BranchAddressMapping`. `Active` means "no new assignments" (`MultiStore_Management_Reference.md`
§7c). `PaymentTerms` is editable on both branch forms and read by nothing (`Subsidy_PackName_Open_Items.md`). `ShippingMethod` is a comma list of
CW.Freight method names that overrides the store's `MultiStoreSettings.ShippingMethod` for the branch's packnames (empty
= the store's). `DomainRegistrationFilter` is unused — no page shows or writes it since store self-registration was
deleted (phase 8 Part 1); the column stays.

#### `BranchAddressMapping` → `CORE_BranchAddresses`
```
Id, BranchId, AddressId (FK to NOP Address table)
```

#### `CustomerBranch` → `CORE_CustomerBranch`
```
Id (= NOP CustomerId), BranchId (nullable), JimCardCode, LastModifiedDateUtc
```
1:1 with NOP `Customer`. Stores which branch the customer admin belongs to. **Kept in step with the customer's
packname** (5.00, CW.Core part 4b.1). Changing the branch on the customer page moves the packname into the new branch's
default list (refused on a name clash, for another store, or when clearing the branch of a customer whose packname is in
a branch). Saving a packname or a list puts the customer in the packname's branch (`PackNameCustomerBranchEventConsumer`).
Packnames in store-wide lists and stores with PackName off are left alone (`IPackNameProvisioningService`).

#### `PackNameList` → `CORE_PN_PackNameList`
```
Id, Name, StoreId, BranchId (nullable), Active, IsDefault,
AllManagers, ParentManagers, CreatedOnUtc, Deleted
```
- `IsDefault`: the list used for automatic PackName assignment (provisioning, import, admin create).
- `AllManagers`: visible to every manager of the store; `ParentManagers`: visible to the managers of ancestor branches;
  `PackNameListManagerMapping`: explicit owners. Every list is visible to the managers of its **own** branch whatever
  the flags — the four paths are `MultiStore_Management_Reference.md` §7b.2. `Active = false` hides the list from
  ordering and takes no new packnames; it does not revoke administration.
- `BranchId` is nullable by decision but set by every insert path (§7d there).

#### `PackNameListManagerMapping` → `CORE_PN_PackNameListManagers`
```
Id, PackNameListId, PackNameId
```

#### `PackName` → `CORE_PN_PackName`
```
Id, Name, Colour, Gender, PrintName, Group, Active,
PackNameListId (required), CustomerId (nullable — links to NOP Customer),
DepartmentId (nullable), CostCenterId (nullable),
Manager (bool), EmployeeNumber, POEntry, Comments, Deleted
```
- `CustomerId != null` → PackName is also a Customer → can order.
- `Manager = true` → must also have `CustomerId` → can order on behalf of others.
- `IsCustomer` (computed, `[NotColumn]`): `CustomerId.HasValue && CustomerId > 0`.
- Deleting the customer clears `CustomerId` and `Manager` (`PackNameCustomerDeletedEventConsumer`), on deleted packnames too;
  the packname and its order snapshots stay. nop's GDPR (permanent) delete publishes `CustomerPermanentlyDeleted`, never
  `EntityDeletedEvent<Customer>`, so a handler of customer deletes answers both. Neither delete touches the packname's own
  data (decided 2026-11-25). The key is SET NULL on delete: nop's *Delete guests* removes guests in one statement without
  events, and a key that refuses one guest stops it for all (`CustomerForeignKeyTests`; `CWPlans/PackName_Deleted_Customer_Link.md`).
  A GDPR delete also deletes the customer's hidden packname cart lines
  (`CustomerPermanentlyDeletedEventConsumer`). Deleting the packname (soft) deletes its cart lines and shipping assignment.
- A packname provisioning creates for a customer whose account is not active yet (self-registration with e-mail
  validation or admin approval, an admin-created inactive customer) is created switched off and waits for the account
  (§15.1 `CW_PackNameAwaitsAccount`): no manager can order for it before the account is activated. To refuse a
  registration the admin deletes the customer; the packname stays switched off without a customer.
- `Colour` is always a six-digit hex colour (`PackNameColourHelper.Normalize`, on the storefront, the import and every
  admin save; an invalid colour keeps the old one on an edit, a new packname gets a random one).

#### `PackNameAddressMapping` → `CORE_PN_PackNameAddresses`
```
Id, PackNameId, AddressId
```
#### `PackNameCartItem` → `CORE_PN_PackNameCartItem`
```
Id, ShoppingCartItemId (FK, cascade), PackNameId (FK, cascade)
```
#### `PackNameOrderItem` → `CORE_PN_PackNameOrderItem`
```
Id, OrderItemId (FK, cascade), PackNameId, PackName, PackNameCustomerId?, BranchId, BranchCode, Branch,
DepartmentId, Department, CostCenterId, CostCenter, POEntry
```
A snapshot of the packname and its branch / department / cost centre / PO number **as they were at placement**, so an
order reads the same after the packname moves, is renamed or changes its PO number. `POEntry` is taken whatever
`POEntryEnabled` says (a hidden field is empty); lines placed before it was added have none.
#### `OrderShipping` → `CORE_PN_OrderShipping` (`Domain/Orders`)
```
Id, OrderId, PackNameId?, ShippingAddressId?, PickupAddressId?, PickupInStore, ShippingStatusId,
ShippingMethod, ShippingRateComputationMethodSystemName, ShippingInclTax, ShippingExclTax,
DeliveryAddressSourceId, SourceAddressId?
```
One row per packname of a packname order — `PackName_Order_Shipments.md`. `ShippingAddressId` is the order's copy of the
address; `SourceAddressId` is the address chosen at checkout (no foreign key: it may be deleted later), and
`DeliveryAddressSource` (enum: `None` 0, `Branch` 1, `PackName` 2, `PackNameCustomer` 3) says where the checkout
offered it from (`IShoppingCartOverrideService.GetCheckoutAddressSourceAsync`). Rows saved before the columns were added
read `None` / null.
#### Views: `PackNameShoppingCartItem` → `vw_CORE_PN_PackNameShoppingCartItem` (the lines of the packname cart, with `CanOrder` — `subsidy-system.md` §8.6), `PackNameFullOrderItem` → `vw_CORE_PN_PackNameOrderItem`, `ShipmentAddress` → `vw_CORE_PN_ShipmentAddress` (the shipment list's destination filters)

### 14.3 MultiStore Entities (Department / CostCenter)

#### `Department` → `CORE_Department`
```
Id, StoreId, Name, CustomerRoleId (nullable — NOP CustomerRole for ACL), Active, Deleted
```
Flat (no hierarchy). Store-scoped. Managers assigned via `DepartmentManagerMapping`.

#### `DepartmentManagerMapping` → `CORE_PN_DepartmentManagers`
```
Id, PackNameId (the manager), DepartmentId
```

#### `CostCenter` → `CORE_PN_CostCenter`
```
Id, StoreId, BranchId (nullable), Name, Active, Deleted
```
`BranchId = null` → store-level cost center. `BranchId != null` → restricted to that branch + children.

#### `CostCenterAddressMapping` → `CORE_PN_CostCenterAddresses`

### 14.4 Subsidy Entities

#### `ProductGroup` → `CORE_SUB_ProductGroup`
```
Id, StoreId, Name, Description, Icon (a `pg-icons.svg` symbol id), Colour, DisplayOrder, CreatedOnUtc, Active, Deleted
```

#### `ProductGroupProduct` → `CORE_SUB_ProductGroupProduct`
```
Id, ProductGroupId, ProductId (FK to NOP Product)
```

#### `Subsidy` → `CORE_SUB_Subsidy`
```
Id, StoreId, Name, Description, Credit (global credit amount),
DurationStart, DurationEnd, AnnualRecurrence,
OrderOutsidePeriod, OnlyAllocatedProducts, IncludeManagers,
RestrictToAllocatedQty, Active, CreatedOnUtc, Deleted
```

#### `SubsidyProductGroup` → `CORE_SUB_SubsidyProductGroup`
```
Id, SubsidyId, ProductGroupId, Quantity (total qty allowed),
Credit (credit for this group), DisplayOrder, CreatorId, CreatedOnUtc, Deleted
```

#### `SubsidyPackName` → `CORE_SUB_SubsidyPackName`
```
Id, PackNameId, SubsidyId, CreatorId, CreatedOnUtc, Active, Deleted
```

#### `SubsidyVariation` → `CORE_SUB_SubsidyVariation`
```
Id, SubsidyPackNameId, Credit (override — nullable), DurationStart (nullable), DurationEnd (nullable), CreatedOnUtc, Deleted
```

#### `SubsidyTopup` → `CORE_SUB_SubsidyTopup`
```
Id, SubsidyPackNameId, Credit (additional credit), CreatedOnUtc
```

#### `ProductGroupTopup` → `CORE_SUB_ProductGroupTopup`
```
Id, SubsidyPackNameId, ProductGroupId, Quantity (extra qty), Credit (extra credit), CreatedOnUtc
```

Top-ups are **insert-only** — one row per save, `SUM`med by the credit views (`subsidy-system.md` §2.6). One live
assignment per (subsidy, packname), one live allocation per (subsidy, product group) and one live variation per
assignment are enforced by filtered unique indexes on `Deleted = 0`.

Also: `SubsidyOrderItem`, `SubsidyOrderShipping`, `SubsidyTopupHistory`, `SubsidyVariationHistory`, `ProductGroupTopupHistory`.

#### `SubsidyReminder` → `CORE_SUB_SubsidyReminder`
```
Id, SubsidyPackNameId (FK, no cascade), PeriodEnd (date), LastFollowUpNumber, LastFollowUpOnUtc
```
The last expiry reminder sent per assignment and season end, unique on the pair; a new season or a moved end starts
again from #1 (`subsidy-system.md` §15).

#### `SubsidyRestoreItem` → `CORE_SUB_SubsidyRestoreItem`
```
Id, OrderId, OrderItemId, SubsidyId, ProductGroupId?, SubsidyOrderItemId?,
ReturnCaseLineId, ReturnRequestId?, ReturnedQuantity,
Quantity, QuantityTopup, Credit, CreditTopup, ProductGroupCredit, ProductGroupCreditTopup,
CreatedByCustomerId?, CreatedOnUtc
```
What an approved return gave back, bucket for bucket. **Insert-only, never a mutation of the consumption
it reverses**, and amounts are stored **positive** — the availability views negate them. `OrderId` and
`OrderItemId` are the **original** order's, which is what keeps a restoration inside the same
cancelled-order and ordering-period window as the consumption. See `CWPlans/Exchanges_Rebuild_Record.md` §4 and §8.

#### `OrderSettlement` → `CORE_PN_OrderSettlement` (`Domain/Orders`)
```
Id, OrderId (unique, FK to Order, cascade delete), SettleableAmount, SubsidyStockAmount,
SubsidyShippingAmount, CreditNoteAmount, CreatedOnUtc
```
One row per order that subsidy or store credit paid for, written once by `SettleOrderAsync` from the
`SettlementPlan` it applied (`OrderSettlementHelper.FromPlan`; nothing is written when nothing was covered).
All money incl. tax. `SettleableAmount` is what the pipeline was offered — goods at their line prices plus
shipping (packname carts; a plain cart offers nop's own total, §14.5). **Every reader of an order's
subsidy / store credit reads this row** (`ICWOrderService.GetOrderSettlementAsync`, cached): customer order
page, admin order cards, admin packname card, e-mail, invoice PDF, profit report. Never derive it again from
the ledgers. (On 4.9, orders placed before fix-strategy phase 6 had no row; 5.00 starts from a new database.) Not updated on cancel —
the credit returns through the views; the row records the placement. No fee and no payable column by design: fees
are read from their own ledger and the payable is `Order.OrderTotal`, which the return-order path rewrites after
settlement.

#### SQL Views (read-only)

| View Class | DB View | Purpose |
|---|---|---|
| `SubsidyPackNameCredit` | `vw_CORE_SUB_SubsidyPackNameCredit` | Total available credit for a PackName/Subsidy |
| `ProductGroupPackNameCredit` | `vw_CORE_SUB_ProductGroupPackNameCredit` | Credit per product group per PackName |
| `SubsidyPackNameCanOrder` | `vw_CORE_SUB_SubsidyPackNameCanOrder` | Whether a PackName can currently order |
| `SubsidyInOrderingPeriod` | `vw_CORE_SUB_SubsidyInOrderingPeriod` | Subsidies in ordering period |
| `SubsidyVariationInOrderingPeriod` | `vw_CORE_SUB_SubsidyVariationInOrderingPeriod` | Variations in ordering period |
| `StoreSubsidyVariationSetting` | `vw_CORE_SUB_StoreSubsidyVariationSetting` | Store-level variation settings |

The per-order total view (`vw_CORE_SUB_OrderSubsidyTotal`, `OrderSubsidyTotal`) was removed by phase 6
(2026-10-02); the settlement row above replaces it.

### 14.5 Subsidy Credit Consumption Order

When a PackName orders, credits are consumed in this sequence:
1. Product-group `Quantity` (`SubsidyProductGroup.Quantity`)
2. Product-group topup `Quantity` (`ProductGroupTopup.Quantity`)
3. Product-group `Credit` (`SubsidyProductGroup.Credit`)
4. Product-group topup `Credit` (`ProductGroupTopup.Credit`)
5. Global Subsidy `Credit` (`Subsidy.Credit`)
6. Subsidy topup `Credit` (`SubsidyTopup.Credit`)

Per cart line, in cart order. With several subsidies, units come first across every subsidy's groups; then credit
goes subsidy by subsidy (its group credit, then its global credit). Global credit does not pay for a product outside
the groups of a subsidy whose `OnlyAllocatedProducts` applies (`subsidy-system.md` §6).

**Subsidy is consumed before credit notes** (business decision 15, 2026-09-10): `SubsidySettlementSource`
is settlement priority 1 and `CreditNoteSettlementSource` priority 2. Return fees are added after both.

**Consumption is netted by restorations — in the availability views only.**
`vw_CORE_SUB_SubsidyPackNameCredit` and `vw_CORE_SUB_ProductGroupPackNameCredit` union the consumption
rows with `CORE_SUB_SubsidyRestoreItem` negated, via the shared `CWDatabaseService.SubsidyNetConsumptionSource`
fragment. What an order consumed is recorded on the order itself — its settlement row
(`CORE_PN_OrderSettlement`) — which a later return does not change.

**What subsidy and store credit settle (phase 6, decisions 5 and 6).** A packname cart offers the pipeline
its goods at the line prices (incl. tax, before the subtotal discount) plus shipping (incl. tax). Subsidy,
then credit notes, settle that; what is left is the balance due. The customer's share is then: balance due −
the subtotal discount **actually applied** (never more than the balance due) + payment-method fee − order
discount − gift cards − reward points; exchange fees are added last. The order keeps nop's gross columns
(`OrderSubtotal*`, `OrderShipping*`, `OrderTax`); `OrderTotal` is what the customer pays;
`OrderSubTotalDiscount*` holds the discount actually applied. A **plain** cart keeps nop's order: its credit
notes settle nop's total, after discounts and gift cards. Detail: `CWPlans/subsidy-system.md` §7.

### 14.6 Exchanges & Credit Note Entities

The exchanges entities carry **no `CW` prefix** in code (`Domain/CreditNotes`, `Domain/Exchanges`, `Domain/Returns`).

#### `CreditNote` → `CORE_EX_CreditNote`
```
Id, CustomerId, OrderId, CreatedOnUtc, Reference (long, nullable),
Name, Amount, ReturnReason, StoreId, ReturnRequestId (nullable), CreatedByCustomerId (nullable)
Remain — [NotColumn], read from vw_CORE_EX_CreditNoteRemain (CreditNoteBalance); the history view is
vw_CORE_EX_CreditNoteHistoryRemain (CreditNoteHistoryBalance)
```

#### `CreditNoteHistory` → `CORE_EX_CreditNoteHistory`

#### `FeeRule` → `CORE_EX_FeeRule`
```
Id, StoreId, FeeTypeId (FeeType enum), Amount, OperatorId (FeeRuleOperator enum), UnitsQuantity
```
`FeeType`: `ReShippingFee = 1`, `RepackagingFee = 2`, `AdditionalFee = 10`

#### `ReturnReasonRule` → `CORE_EX_ReturnReasonRule`
```
Id, ReturnReasonId, StoreId, AllowStoreCredit, AllowExchange, AllowRepackagingFee, AllowShippingFee, BackInStock, IsDisabled
```

#### `ReturnActionRule` → `CORE_EX_ReturnActionRule`
```
Id, ReturnActionId, StoreId, AllowStoreCredit, AllowExchange, AllowRepackagingFee, AllowShippingFee, BackInStock, IsDisabled
```

#### `ReturnStatusRule` → `CORE_EX_ReturnStatusRule`
```
Id, ReturnStatusId, StoreId, PerformStoreCredit, PerformExchange, BackInStock, Authorised
```

#### `ReasonActionRelationship` → `CORE_EX_ReasonActionRelationship`
Links return reasons to valid actions.

#### `ReturnRequestItem` → `CORE_EX_ReturnRequestItem`
```
Id, ReturnRequestId (FK to NOP ReturnRequest), ExchangeModeId (ExchangeReturnMode),
ExchangeTypeId (ExchangeType), ReturnReasonId, ReturnActionId, StaffShipQty?, StaffRepackQty?,
ReturnRequestGroup (Guid?), NeedsCompletion, IsCompleted,
ShoppingCartItemId?, OrderItemId?, ReturnedOrderItemId,
AdditionalFeeName, AdditionalFeeAmount?, ApprovalQueuedEmailId? (the approval e-mail queued for this line; deleted while unsent on undo)
```
The replacement is `ReturnReplacementItem.ReturnRequestItem` (the navigation lives on the replacement, not here).

#### `ReturnReplacementItem` → `CORE_EX_ReturnReplacementItem`
#### `ImpersonationToken` → `CORE_EX_ImpersonationToken`
```
Id, TokenHash, OwnerId, CustomerId, StoreId, OriginStoreId, ReturnRequestId, CreatedOnUtc, UsedOnUtc?
```
The link to act as a customer on their own store, and the session it opened; one per member of staff, deleted when they finish.

#### `ReturnCase` / `ReturnCaseLine` / `ReturnResolution` / `ReturnCharge` → `CORE_RET_*` — the return case beside nop's `ReturnRequest`; `Exchanges_Returns_CreditNotes_Reference.md`

#### Enums
```csharp
ExchangeReturnMode { Exchange = 1, CreditNote = 2 }
ExchangeType { SameStyle = 1, DifferentStyle = 2, Exact = 3 }
FeeType { ReShippingFee = 1, RepackagingFee = 2, AdditionalFee = 10 }
FeeRuleOperator { FixedPrice = 1, PerUnitsQuantity = 2 }
```

---

## 15. Customer Attributes, Roles & Settings

### 15.1 CW Custom Customer Generic Attributes (`ExtendedCustomerAttributeNames`)

The class is `Domain/Customers/ExtendedCustomerAttributeNames`; stored in NOP's `GenericAttribute` table:
- `CW_PackNameAwaitsAccount` (`PackNameAwaitsAccount`) — the id of the packname provisioning switched off because the
  customer's account was not active; removed once `PackNameAccountActivationEventConsumer` has switched it on
- `CW_OrderPONumberPrefill` (`OrderPONumberPrefill`), per store — the order PO number the checkout filled in last from the
  packname; tells a number the customer typed from one that follows the packname. Removed at sign-in and once the order
  is placed

A manager-created customer has **no** CW attribute: the packname link is `PackName.CustomerId`, the password is a
random one nobody sees and the welcome e-mail carries nop's own password-recovery token
(`NopCustomerDefaults.PasswordRecoveryTokenAttribute`, valid `CustomerSettings.PasswordRecoveryLinkDaysValid` days);
the former `ForceToChangePassword`, `StoreId`, `BranchId`, `EmployeeId` and `PinnedStores` names were dead and were
removed (phase 7, 2026-10-08). nop signs the customer in when the password is set through that link.

### 15.2 CW Customer Roles

Department-linked customer roles use `DEP_` prefix (`ExtendedCustomerRoleNames.DepartmentPrefix`); a department's role is minted per store.

**Two role sets in the packname context** (phase 5 Part 1, 2026-10-01). In the public store, while the signed-in
customer has a packname selected, `ICustomerService.GetCustomerRoleIdsAsync` returns what the catalogue **sees**:
the packname's account roles (or Registered + `DefaultPackNameCustomerRoleIds` for a packname without an account)
plus `Department.CustomerRoleId`, followed by the signed-in roles as **negative ids** (cache-key material only —
`Helpers/CustomerRoleSetHelper`). Everything nop keys or filters ACL on follows it. What the customer **pays and may
do** follows the signed-in customer: `GetCustomerRolesAsync` is not overridden, and code that filters on role ids
for paying (tier prices, plugin role limits) uses `ICustomerOverrideService.GetSignedInCustomerRoleIdsAsync`.
Never look roles up by those ids. The negative ids exist because nop keys `ProductPriceCacheKey` /
`ProductMultiplePriceCacheKey` on the role ids while computing the price from the signed-in customer — without them a
manager and the employee would share a cached price. The context applies outside `/Admin`, for the signed-in customer
(impersonation included), with a packname selected; inside a `PackNameCatalogScope` window the role set is that
packname's, in admin too. To check something against a packname other than the selected one, open
`PackNameCatalogScope.Begin(packName)` **in the calling method** (4.9 lessons #89).

**The allocation gate** (phase 5 Part 2, 2026-10-01). When every active subsidy of a packname has
`OnlyAllocatedProducts`, it sees only its allocated products (with their grouped-product relatives) and the
categories / manufacturers holding them; a closed ordering period shows nothing. One service answers it,
`IPackNameCatalogGate`, and `AclOverrideService` applies it in `AuthorizeAsync<TEntity>` and `ApplyAcl` — so every
ACL check and ACL query filter follows it (the gate is on the **generic** `AuthorizeAsync<TEntity>` because nop
answers `true` for an entity not subject to ACL before it reads roles — a product-level restriction cannot ride on
the role check). Do not filter on allocation anywhere else. The answer is carried into nop's cache keys by a
restriction marker appended to the role set (an int in `[int.MinValue, int.MinValue + 999,999,999]`, below any
negated role id, matching no ACL record). For an exchange replacement, open
`PackNameCatalogScope.Begin(packName, exchangeType)`: Exact / Same Style are unrestricted, Different Style follows
the allocation, and a closed period never blocks either.

### 15.3 MultiStoreSettings (per-store)

`Domain/Settings/MultiStoreSettings.cs`; edited on Manage Store → *Store Settings* (per store, with *override for this
store*) and *CW Admin → Default settings* (store 0). Rewritten from the class at phase 8 Part 1 (2026-10-11).

**Order approvals** — `ApprovalsEnable` (the sixth switch, off until saved, independent of PackName),
`ApprovalPaymentMethods` (only orders paid with these can be held; a card order or one with nothing to pay never is; default `Payments.CheckMoneyOrder`),
`ApprovalFirstReminderDays` / `ApprovalSecondReminderDays` / `ApprovalExpiryDays` (3 / 7 / 0; 0 switches each off, so by default nothing expires).

**Order PO number** — `OrderPONumberAttributeId` (the checkout attribute that holds the PO number of the whole order; 0 = none.
Only a one-line text box shown on every order; whether it is required is set on the attribute) and
`OrderPONumberByApprover` (the approver can enter it, so a customer with an approval rule may leave a required number
empty; needs Approvals on). `Order_Approval_Analysis.md` §14.

**Feature switches** — `PackNameEnable`, `SubsidyEnable`, `CreditNotesEnable`, `ExchangesEnable`, `BulkOrderEnable`:
see `CWPlans/Feature_Toggles_Reference.md`. The install seeds the first four (`CWCorePlugin`); `BulkOrderEnable` has no row until it
is saved, so a new store starts with bulk ordering off. The `BulkOrder*` group is described in `CWPlans/BulkOrdering_Design.md` §12.

| Setting | Purpose |
|---|---|
| `UseStaffAsPackName` | A customer an admin links to a branch gets a packname in the branch's default list (created if missing); the *Generate PackNames* button does it now for customers without one (`IPackNameProvisioningService`) |
| `UseBranchesAsPackNameList` | A new branch gets its default packname list; the *Generate PackName Lists* button does it now for branches without one |
| `PackNameListNameFrom` | How those lists are named: `0` branch code, `1` branch name |
| `EmployeeNumberEnabled` / `PrintNameEnabled` / `POEntryEnabled` / `CommentsEnabled` / `GenderEnabled` | Show that packname field |
| `PrintNameProductAttributeId` | The product attribute the print name pre-fills (`PrintNamePrefillEventConsumer`) |
| `ShowDepartmentPackNamesByBranch` | Department managers see each branch's list with only the department's packnames instead of one department list |
| `AllowManagersToAddPackNames` | Store managers may add, edit and delete packnames on the storefront; also a precondition of the manager's Excel import and of top-up editing |
| `AllowToAddCustomerToPackName` | Managers may create a customer account with a new packname on the storefront add form (never for a Group packname); the account columns of a **manager's** Excel template (an administrator's always has them) |
| `AllowSubsidySelection` | Subsidy checkboxes on the manager's add / edit packname form and the subsidy columns of a manager's Excel template (Subsidy feature on). Managers only: an administrator's import assigns subsidies whatever it says (`PackNameRegistration.ByAdministrator`) |
| `AllowEditSubsidyTopup` | Managers can edit top-ups (also needs `AllowSubsidySelection`, under which the screens nest it, and `AllowManagersToAddPackNames`). A top-up made before a period opens counts for that period (`subsidy-system.md` §2.6) |
| `AllowToAddByExcel` / `AllowSubsidyCountByExcel` | The manager's Excel import (the selector's Excel icon and `PackName/ImportPackNames`, with `AllowManagersToAddPackNames`) and the number of subsidy column groups in its template (1–10, validated where the settings screens show it) |
| `LimitAssignedBranches` | Limit managers to adding packnames to the branches they are assigned to (the add form and the Excel template offer only branches where the manager owns a list). Managers only: an administrator's import offers every active branch |
| `PackNamesOwnGlobalValue` / `PackNamesOwnStartAndFinishDates` | Packnames may carry their own subsidy credit value / dates |
| `ShippingMethod` | Comma list of CW.Freight method names packnames of the store may use, the first the default; empty = every method. A branch's own list overrides it. Saves keep only names the plugin offers |
| `AllowHomeDelivery` | Packname / customer addresses are offered at the checkout besides the branch addresses |
| `AllowCustomersToAddAddress` | Packnames can add an address at the checkout (`PackNameCanAddAddress`; needs `AllowHomeDelivery` too) |
| `DoNotPreSelectShippingAddress` | No address pre-selected at the checkout; switching it on clears the selected addresses |
| `SubsidyWordingId` | The word the store reads for its subsidies (`SubsidyWording`: 0 Subsidy, 1 Allowance; an unknown value reads as Subsidy). Shop, e-mails, invoices, and the admin area opened at the store's address. Works whether `SubsidyEnable` is on or off (`subsidy-system.md` §16) |
| `IncludeShippingOnSubsidy` | Subsidy credit also pays shipping (off by default — decision 4) |
| `SubsidySendUserAfterLogin` | After sign-in, packname selection and impersonation the customer lands on the subsidy catalogue when the selected packname has active product groups (phase 7, decision H); read before `BulkOrderSendUserAfterLogin` by `IPackNameLandingService` |
| `DefaultPackNameCustomerRoleIds` | Customer roles added to a customer a manager registers from the storefront *Add packname* form (phase 7, decision E — not when an admin links an existing customer); a packname without an account sees the catalogue with them (§15.2) |
| `RegistrationDepartmentMode` / `RegistrationSubsidyMode` / `RegistrationSubsidyIds` | The department and subsidy fields of the storefront registration form (`RegistrationFieldMode`: 0 hidden, 1 optional, 2 required; an unknown value reads as hidden) and the subsidies it offers. The department is **required by default**. Both show only while registration creates a packname (PackName on and `UseStaffAsPackName`); the subsidy also needs Subsidy on and nop's *Registration method* AdminApproval. That method is nop's `CustomerSettings.UserRegistrationType`, which the same card saves for one store (nop's own page saves it for all stores). The branch field needs no setting: it shows whenever the store has an active branch, and is then required. Edited on the *Registration* card of Manage Store › Store Settings (`MultiStore_Management_Reference.md` §8i) |
| `AllowCloseWithoutPrintingReturnNote` | Exchanges: the customer may dismiss the return confirmation without printing the return note |
| `OwnPlacementPaymentMethods` | Not on any screen — payment methods that place the order in their own pages (default `Payments.PayPalCommerce`); see `MultiStore_Management_Reference.md` §6.1 |

Gone: `UseBranchAddress` (never existed in 4.9 — P-12, not needed), `GenderFiltering` (phase 5 Part 2),
`RegistrationScreen` / `RegistrationScreenPageName` (store self-registration deleted, phase 8 Part 1).

### 15.4 SubsidyReminderSettings (per-store)

`Domain/Settings/SubsidyReminderSettings.cs`; edited on the subsidy card of Promotions › Reminders (`subsidy-system.md` §15).

| Setting | Purpose |
|---|---|
| `ExpiryRemindersEnabled` | Send the subsidy expiry reminders (off until switched on) |
| `ExpiryRemindersStartDateUtc` | A follow-up that fell due before it is not sent. Set to the moment of the save when the reminders are switched on (or the date is emptied) without a typed date, so switching on sends no backlog |

The three follow-ups (on/off, lead time) are stored on their message templates, as nop's own reminders are.

---

## 16. Caching Reference

### PackName caches (`PackNameServicesDefaults`)
- `CW.packname.bycustomer.{customerId}`
- `CW.packname.activepacknames.bylistid.{listId}`
- `CW.packname.cartcounts.bycustomer.{customerId}`
- `CW.packname.activepacknames.fordepartments.bylistid.{listId}-{departmentId}`
- `CW.packname.activepackname.bymanagerid.{managerId}`
- `CW.packname.addresses.{packNameId}`
- `CW.packname.addresses.{packNameId}-{addressId}`
- `CW.departments.bymanager.{managerId}`
- `CW.packnames.bymanager.{managerId}`
- `CW.packname.ownedids.bymanager.{managerId}` (the owned set; `MultiStore_Management_Reference.md` §7.1)
- `CW.packnamelists.bydepartment.ids.{departmentId}-{storeId}`
- `CW.catalogue.visible.products.{fingerprint}`, `CW.catalogue.visible.categories.{fingerprint}`, `CW.catalogue.visible.manufacturers.{fingerprint}` — the catalogue gate (§15.2), keyed by the fingerprint of the visible product set

### Subsidy caches (`SubsidyServicesDefaults`)
- `CW.subsidy.active.subsidies.bystore.{storeId}`
- `CW.subsidy.packnames.bysubsidy.{subsidyId}`
- `CW.subsidy.subsidies.bypackname.{packNameId}`
- `CW.subsidy.inordering.subsidies.bypackname.{packNameId}`
- `CW.subsidy.orderingblocked.bypacknameid.{packNameId}`
- `CW.subsidy.hasactiveproductgroups.bypacknameid.{packNameId}`
- `CW.subsidy.subsidyvariation.bysubsidypacknameid.{id}`
- `CW.subsidy.productgroups.icons`
- `CW.subsidy.nextstatuschange.bypacknameid.{packNameId}`
- `CW.subsidy.orderingproducts.bypacknameid.{packNameId}`
- `CW.subsidy.products.byproductgroup.{productGroupId}`
- `CW.subsidy.productgroups.bysubsidy.{subsidyId}`
- A packname's **credit** is not statically cached — it is read once per request and memoised in the scoped `SubsidyCreditService` (`subsidy-system.md` §4)

### Branch / MultiStore caches (`BranchServicesDefaults`, `MultiStoreServicesDefaults`)
- `CW.branch.bystore.{storeId}`
- `CW.branch.addresses.{branchId}`, `CW.branch.addresses.{branchId}-{addressId}`
- `CW.branch.breadcrumb.{branchId}`
- `CW.branch.staffcount.{branchId}`
- `CW.manager.storeId.{customerId}`
- `CW.shippingmethods.bybranch.{branchId}`
- `CW.costcenter.addresses.{costCenterId}`, `CW.costcenter.addresses.{costCenterId}-{addressId}`
- `CW.costcenter.selectitems.{storeId}`
- `CW.packnamelistids.bymanager.{managerId}-{requireActiveList}`
- `CW.packnamelists.bymanager.{managerId}`
- `CW.branch.bycustomerid.{customerId}`

### Orders / cart caches (`OrderServicesDefaults`) — mostly per request (`_shortTermCacheManager`)
- `CW.order.settlement.{orderId}` (static; `OrderSettlementCacheEventConsumer`)
- `CW.ordershipping.all.{orderId}`, `CW.order.packname.groups.{orderId}`
- `CW.packname.shoppingcart.{…}`, `CW.packname.shoppingcartitems.{…}`, `CW.packname.hiddencartitemids.{customerId}`
- `CW.cart.settlementplan.{…}`, `CW.cart.returnrequestitems.{customerId}`, `CW.cart.linepacknames.{customerId}`, `CW.cart.packnamesubtotal.{…}`

### Other prefixes
- `CW.creditnotes.balance.bycustomerid.{customerId}`, `CW.creditnotes.byid.{id}`, `CW.creditnotes.hasany.bycustomerid.{customerId}`
- `CW.department.all.customerroles.ids.` (the department roles)
- `CW.feature.anystore.all` (the feature switches)
- `CW.bulkorder.visiblecategoryids.{…}`, `CW.bulkorder.skeleton.{…}`

---

## 17. Stored Procedures

| SP Name | Used In |
|---|---|
| `packname_get_listids_by_manager` | `CWCoreDefaults.GetPackNameListIdsByManagerSPName` — `MultiStoreService.GetPackNameListIdsByManagerIdAsync` (`MultiStore_Management_Reference.md` §7b.2) |
| `subsidy_get_history` | `CWCoreDefaults.GetSubsidyHistorySPName` — `SubsidyReportingService.GetSubsidyPackNameHistoryAsync` (`subsidy-system.md` §12.1) |

Plus two inline table-valued functions, `subsidy_current_period` and `subsidy_topup_period_end` (`subsidy-system.md` §3).
The SQL text lives in `Services/DataBase/CWDatabaseService.cs`; `ICWDatabaseService.UpdateDatabaseScriptsAsync` (run by
the plugin's install / update, not on restart) creates or alters the objects. The procedures are **executed** by their
services with `_dataProvider.QueryAsync`, not through `ICWDatabaseService`.

---

## 18. Permissions Reference

| Constant | Key String | Default Role |
|---|---|---|
| `ADMIN_ACCESS_BRANCH` | `CW.CORE.Admin.AccessBranch` | Administrators |
| `ADMIN_ACCESS_MULTISTORE` | `CW.CORE.Admin.AccessMultiStore` | Administrators |
| `ADMIN_ACCESS_MULTISTORE_SETTINGS` | `CW.CORE.Admin.AccessMultiStoreSettings` | Administrators |
| `ADMIN_ACCESS_DEFAULT_STORE_SETTINGS` | `CW.CORE.Admin.AccessDefaultStoreSettings` | Administrators |
| `ADMIN_ACCESS_EXCHANGES` | `CW.CORE.Admin.AccessExchanges` | Administrators |
| `ADMIN_ACCESS_CREDITNOTES` | `CW.CORE.Admin.AccessCreditNotes` | Administrators |
| `ORDERS_ACCESS_PAYMENTS` | `Orders.AccessPayments` | Administrators |
| `PUBLIC_ACCESS_BULKORDERING` | `CW.CORE.PublicStore.AccessBulkOrdering` | Registered, Administrators |
| `ADMIN_MANAGE_ORDER_APPROVALS` | `CW.CORE.Admin.ManageOrderApprovals` | Administrators |
| `CreditNotesPermissionConfigManager.ALLOW_MANUAL_CREDITNOTES` | `CW.Plugin.AllowManualCreditNotes` | Administrators |
| `ExchangesPermissionConfigManager.ACCESS_EXCHANGES` | `CW.Plugin.AccessExchanges` | Administrators |

The first eight and `ADMIN_MANAGE_ORDER_APPROVALS` are in `CWPermissionConfigManager` (`Services/Security/`).

---

## 19. Public Store — Navigation & Widgets

### Customer Area Navigation

| Tab | Route | CSS Class | Tab Id |
|---|---|---|---|
| My Store Credit (`Plugins.CW.Core.CustomerCreditsForMe`) | `Plugin.CW.Core.CreditsForMe` — `Credits/CreditsForMe` | `credits-forme` | 21 (`CWCoreDefaults.CustomerCreditsForMeMenuTab`) |
| Subsidies (`Plugins.CW.Core.CustomerSubsidies`) | `Plugin.CW.Core.CustomerSubsidies` — `customer/subsidies` | `customer-subsidies` | 22 (`CWCoreDefaults.CustomerSubsidiesMenuTab`) |

Each page passes its own tab id to `CustomerNavigationViewComponent`; nop highlights an item only when
`SelectedTab == item.Tab`, so `-1` means "never highlighted". Both pages use a page-scoped stylesheet under
`Content/MyAccount/` (no `<style>` in the view) and the same card layout.

### Widget Zones

Registered in `CWCorePlugin` (`GetWidgetZonesAsync` / `_widgetComponents`):

- `PublicWidgetZones.HeaderLinksBefore` → `BulkOrderLinkViewComponent`
- `PublicWidgetZones.HeaderLinksAfter` → `PackNameSelectorViewComponent`
- `PublicWidgetZones.ContentBefore` → `PackNameInfoViewComponent`
- `PublicWidgetZones.CheckoutCompletedTop` / `OrderDetailsPageTop` → `OrderApprovalStatusViewComponent` (where the order's approval stands; nothing for an order that never needed one)
- `PublicWidgetZones.ProductDetailsOverviewBottom` / `ProductDetailsBottom` / `ContentAfter` → `BulkOrderProductPageViewComponent` (draws in the first the theme renders)
- `AdminWidgetZones.OrderDetailsBlock` → `PackNameOrderAdminDetailsViewComponent`
- `AdminWidgetZones.ProductDetailsBlock` → `BulkOrderProductPageAdminViewComponent`
- `AdminWidgetZones.OrderShipmentAddButtons` / `OrderShipmentDetailsButtons` → `CWShipmentDestinationViewComponent`
- `AdminWidgetZones.OrderListButtons` / `CustomerDetailsButtons` → `OrderListBadgesViewComponent` (E / R badges; nop also renders `CustomerDetailsButtons` on *Create customer*, where the script finds no grid and does nothing)
- `CWWidgetsZones.WIDGET_CREDITNOTES_FOR_CART` → `CreditNotesWidgetsViewComponent`
- `CWWidgetsZones.WIDGET_CREDITNOTES_ORDER_CUSTOMER` → `CreditNotesWidgetsViewComponent`
- `CWWidgetsZones.WIDGET_CREDITNOTES_ORDER_ADMIN` → `CreditNotesWidgetsViewComponent`
- `CWWidgetsZones.WIDGET_EXCHANGES_FEES_FOR_CART` → `ExchangesWidgetsViewComponent`
- `CWWidgetsZones.WIDGET_EXCHANGES_FEES_FOR_ORDER` → `ExchangesWidgetsViewComponent`
- `CWWidgetsZones.WIDGET_EXCHANGES_FEES_FOR_ORDER_ADMIN` → `ExchangesWidgetsViewComponent`
- `CWWidgetsZones.ADMIN_REMINDERS_BOTTOM` (`cw_admin_reminders_bottom`, added by CW.Core's copy of nop's Reminders page) → `SubsidyExpiryRemindersViewComponent`

---

## 20. Activity Log Types

Branch: `AddNewBranch`, `EditBranch`, `DeleteBranch`
Department: `AddNewDepartment`, `EditDepartment`, `DeleteDepartment`
CostCenter: `AddNewCostCenter`, `EditCostCenter`, `DeleteCostCenter`
PackNameList: `AddNewPackNameList`, `EditPackNameList`, `DeletePackNameList`
PackNameList: also `EditPackNameListDefault`, `AddPackNameListManager`, `DeletePackNameListManager`
PackName: `AddNewPackName`, `EditPackName`, `DeletePackName`, `PackNameSelection.Started` / `.Finished`
Department managers: `AddDepartmentManager`, `DeleteDepartmentManager`
Subsidy: `AddNewSubsidy`, `EditSubsidy`, `DeleteSubsidy`, `AddSubsidyPackName`, `DeleteSubsidyPackName`, `AddNewSubsidyProductGroup`, `EditSubsidyProductGroup`, `DeleteSubsidyProductGroup`, `EditSubsidyTopup`, `EditProductGroupTopup`, `AddSubsidyVariation`, `EditSubsidyVariation`
ProductGroup: `AddNewProductGroup`, `EditProductGroup`, `DeleteProductGroup`, `AddProductGroupProduct`, `DeleteProductGroupProduct`
Settings: `EditStoreSettings`, `EditDefaultStoreSettings`, `GeneratePackNames`, `GeneratePackNameLists`
PackName Excel import: `PublicStore.ImportPackNames` (manager, storefront), `ImportPackNames` (*Import packnames from Excel (admin)*)
Credit notes (`Constants/CustomerActivityTypes`): `CreditNotesUndo`, `CreditNotesManual`
(plus the exchange / return actions)

---

## 21. Extension Patterns & Background Jobs

### IPackNamePanelProvider

CW.Core defines `IPackNamePanelProvider` so other plugins can inject extra panels into the PackName admin UI without modifying CW.Core. `SubsidyPackNamePanelProvider` is the built-in implementation.

### Background Jobs

`IBackgroundTaskQueue` / `QueuedHostedService` (registered as `IHostedService`) — for fire-and-forget async operations (e.g., sending messages after order processing without blocking the request).

### Scheduled tasks

`ProcessSubsidyExpiryRemindersTask` ("Process subsidy expiry reminders", hourly) — installed on install and update, deleted
on uninstall; sends the subsidy expiry reminders (`subsidy-system.md` §15).

`ProcessOrderApprovalsTask` ("Process order approvals", hourly) — installed by `IOrderApprovalInstallService` on install
and update, deleted on uninstall; sends the approval reminders and expires the approvals not answered in time, whatever
the Approvals switch says now.

---

## 22. Notes for Future Revision

These are intentionally deferred and should be resolved before they block real work:

- **Note A — Tests for CW plugins. DECIDED 2026-10-20.** CW tests live in **`Tests/CW.Tests`** (in the solution), one
  folder per plugin, with nop's own stack (§4). `Tests/Nop.Tests` is never edited (Cardinal Rule). Start with pure
  logic — no database, no network, no nop engine — and expose a plugin's private helper to the tests by making it
  `internal` with `<InternalsVisibleTo Include="CW.Tests" />` in the plugin's `.csproj`, not by making it public.
  First suite: `ExternalAuth.SSO` (66 cases, 2026-10-20). Still open: service tests over SQLite (they need nop's
  test bootstrap) and the SSO sign-in flows against a real IdP (Note C). Second suite: `Payments.NABGateway` (43 cases, 2026-10-23). Run: `dotnet test Tests/CW.Tests -p:SolutionDir=<repo root>` (137 cases, 2026-10-23) — the plugin's `.csproj` paths use `$(SolutionDir)`, so the project needs it when built on its own; from Visual Studio or `dotnet test NopCommerce.sln` it is set.
  The 4.9 CW.Core suite is in the 4.90 source's `Tests/CW.Tests` (§3.1) and is migrated with CW.Core.
- **Note B — Default theme. CLOSED 2026-08-27.** `CW.Standard` is the CW theme on 5.00 and ships none of CW.Core's forked views, so nothing collides and there is no decision outstanding. The underlying hazard is real but is now written down where it will be found: **§10.4** records that `ViewLocationExpander` puts plugin views ahead of theme views, lists the storefront views CW.Core forks, and gives the four-step check to run when a theme is enabled. `Voyage` and `Pavilion` remain `.gitignore`d; if either is enabled, run §10.4 step 2 first.
- **Note C — SSO sign-in against a real IdP. Keycloak DONE 2026-10-21; Entra still open.** OIDC and SAML sign-in and
  sign-out pass end to end against Keycloak 26 (SSO reference §12.1); the run found seven defects, all fixed
  (D10, admin lockout, fixed the same day). Microsoft Entra itself is the remaining confirmation; the cases still to run are in
  the SSO reference §12.2.

---

## 23. Quick Reference: Do / Don't

**Do**
- Add features as new plugins under `Plugins/Nop.Plugin.CW.*`
- Override nop services via the consuming plugin (feature-local) or `CW.Core` (shared) — see §10
- Use `IRepository<T>`, FluentMigrator, FluentValidation, Mapster `BaseMapperProfile`
- Inherit `BaseAdminController` (plugin references CW.Core) or `BasePluginController` (standalone) — see §9.1
- Use `[CheckPermission(...)]` on admin actions
- Keep migrations in the plugin's own `Data/Migrations/` with timestamps in `MigrationVersions.cs`
- Use table-name convention `{PLUGIN_ABBREVIATION}_{EntityName}` via `INameCompatibility` (e.g. `CORE_` for `CW.Core`)
- Use locale resource key convention `Plugins.CW.{PluginName}.Fields.{PropertyName}`
- Hook the admin menu via `AdminMenuCreatedEvent` against the `CW.Core` system-name anchor
- Ask before introducing any cross-plugin coupling — pattern choice in §10.2 is case-by-case
- Give business logic / orchestrator classes an interface (`IFooLogic`/`FooLogic`), same as any other service — see §6.13
- Run the §10.5 checklist on every plugin ported from 4.90, then open each page it owns — views compile at runtime
- Bump `plugin.json` `Version` whenever `UpdateAsync` or an `Update` migration must run
- Keep specs, plans and phase records in `CWPlans/`; move superseded ones to `CWPlans/Deprecated/` — see §0.4
- Hand over git commands; leave committing and pushing to the user — see §0.2

**Don't**
- Commit a real tenant ID, secret, certificate or connection string — the repository is public — see §0.9
- Read camelCase properties from nop admin JSON in plugin JS — it is PascalCase — see §10.5
- Return `Redirect(...)` / a `RedirectResult` for an address whose query carries Base64 or a signature (SAML, signed
  links): nop's `NopRedirectResultExecutor` URL-decodes the whole address first. Set `Location` yourself — see the SSO
  plugin's `SamlRedirectResult` (`tasks/lessons.md` #16)
- Edit anything under `Libraries/Nop.*`, `Presentation/Nop.*`, `Tests/Nop.Tests`, or any OOTB `Nop.Plugin.*`
- Use a different ORM, validation library, or mapper
- Use `EngineContext.Current.Resolve<T>()` in new code
- Call Autofac APIs directly — register via `IServiceCollection` in `INopStartup`
- Use Bootstrap 3 idioms (`panel`, `pull-left`, `pull-right`)
- Use Kendo UI grids — use `DataTablesModel` + `PrepareToGridAsync`
- Expect a `.js`/`.css` edit to take effect without emptying `Presentation/Nop.Web/wwwroot/bundles` — see §9.11
- Use `let` for a closure variable read by a hoisted inner function in bundled admin JS — see §9.11
- Bind delegated handlers to a long-lived panel without `.off('.ns')` and a namespace — see §9.12
- Delegate from `document` when a nearer stable ancestor exists; it outlives every reload — see §9.12
- Put `@T(...)`, `@Model` or a hard-coded action URL inside a `<script>` — use a config div — see §9.14
- Interpolate a record's own text into an `onclick` — bind the handler and read the row — see §9.15
- Combine a `!important` display utility (`d-flex`, `d-none`) with a scripted show/hide on one element
- Add a `<ProjectReference>` from a secondary **peer** plugin to `Nop.Plugin.CW.Core.csproj` (peers only — a framework→extension package may, with `<Private>false>`/`<ExcludeAssets>runtime>`; see §10.2 exception)
- Put plugin migrations into `Nop.Data/Migrations/`
- Skip `INopStartup.Order` — silent ordering bugs are painful to diagnose
- Target the uninstalled plugins (`Misc.WebApi.Frontend`, `Misc.RFQ`, `Misc.Dynamics365`, `Misc.Brevo`) for new work

---

## 24. Lessons Learned

Entries promoted from `tasks/lessons.md` — validated rules for this codebase.

| # | Mistake | Rule |
|---|---|---|
| 1 | Used `MigrationBase` as base class for update migrations | Use `Migration` (FluentMigrator) for update migrations and `AutoReversingMigration` for schema ones — never `MigrationBase` directly. |

---

*Merged from CLAUDE.md + AGENTS.md + AGENTS_M1.md — 2026-06-08. Adapted for nopCommerce 5.00 — 2026-10-20. Realigned with the 4.9 copy — 2026-10-22.*
