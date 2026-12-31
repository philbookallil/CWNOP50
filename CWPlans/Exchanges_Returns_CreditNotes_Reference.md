# Exchanges, Returns & Credit Notes — Reference (CW.Core)

Migrated to nopCommerce 5.00 on 2026-10-31: checked against the 5.00 code; the 4.9 copy is in `NOP49/CWPlans/`.

**Status:** Current-state reference. Describes how Exchanges/Returns/Credit Notes work today — no
changelog, no history, no dates. Suitable for anyone (including a PM) who wants to understand how this
functionality behaves right now, and is one of the two inputs (with the companion document below) for
planning further work here.

**Companion document:** `CWPlans/Exchanges_Returns_CreditNotes_DevNotes.md` carries the changelog and the
design rationale behind decisions made in this area — developer-only, read it alongside this file when
planning new work. See §14 for how the two files work together going forward.

**Legacy reference:** `CWPlans/LegacyVersions/Legacy_NOP41_Exchanges_Subsidy_Reference.md` describes the original
nopCommerce 4.1 implementation this was ported from — the behaviour the business has relied on for ~10
years. Consult it before changing any rule, and especially before assuming something is missing by
design rather than lost in the port.

**Scope:** `Nop.Plugin.CW.Core` — the legacy "CW Exchange" plugin (originally built for nopCommerce 4.1)
that was merged into CW.Core and now runs on nopCommerce 5.00 / .NET 10. Covers three
tightly-coupled subsystems: **Return Requests / Exchanges**, **Credit Notes**, and their (partial)
integration with **Subsidies** and **PackNames**.

**Primary sources used to build this document:**
- Code under `Plugins/Nop.Plugin.CW.Core` (Domain, Data, Services, BusinessLogic, Controllers, Factories, Areas/Admin, Views) — read directly.
- `4 Exchange and Returns.docx` — original business/functional spec (2018).
- `4a Refunds and Changes.docx` — order cancellation/adjustment rules incl. subsidy interplay.
- `8c Subsidy Credit Note Scenarios.docx` — subsidy ↔ credit note interaction rules.
- `CWPlans/Deprecated/Subsidy_PackName_Integration_Plan.md` — the 4.9-migration plan that wired (partially) Exchanges/Credit Notes to Subsidy/PackName. Several steps in that plan are now implemented; this document reflects **current code state**, not the plan's aspirational state.
- `CWPlans/Feature_Toggles_Reference.md` — the per-store `CWFeature` gating system, which gates this whole area (§4).
- `CWPlans/subsidy-system.md` — **the canonical reference for the current Subsidy system.** Product groups, credit/quantity allocation, additive period-scoped topups, per-PackName variations, credit consumption order, caching. §9 below only summarises the slice of this system that Exchanges/Returns touches — treat `subsidy-system.md` as the source of truth for anything Subsidy-specific, not this document.
- `CWPlans/Deprecated/subsidy-catalog-spec.md` — implementation spec for the public-store Subsidy Catalog page; the manager "Change Topup" feature and the PackName identity strip / flyout are described in `CWPlans/subsidy-system.md` §8.1 and §8.7 (their specs were consumed on 2026-10-21). Cross-checked against §9 for consistency; no Exchanges/Returns/Credit Notes content lives in these.

**Important note on the business-spec docx files (§2 below):** they describe the **original 2018 legacy
Subsidy design** — a simpler model (one global credit pool + a loose "unit-based vs global" distinction,
no product groups, no topups, no per-PackName variation). The current Subsidy system is a **re-implementation,
not a port** — it has per-product-group quantity/credit allocation, additive period-scoped topups, global
credit that also covers shipping, and per-PackName credit/period overrides (`SubsidyVariation`). Where
§2/§9 reference the docx's concepts (e.g. "global vs unit-based subsidy"), read them as the *original
intent* that the current Product Group model fulfils in a more granular way — see §9.5 for the mapping.

---

## 1. At a glance

| | |
|---|---|
| **Legacy origin** | "CW Exchange" plugin, nopCommerce 4.1, ~2018 |
| **Current home** | `Nop.Plugin.CW.Core` (merged in, not a separate plugin) |
| **Table prefix** | `CORE_EX_*` (Exchanges/Returns/Credit Notes), `CORE_SUB_*` (Subsidy); `vw_CORE_EX_*` (Credit Note live-balance views) |
| **Feature toggles** | `CWFeature.Exchanges` (`MultiStoreSettings.ExchangesEnable`), `CWFeature.CreditNotes` (`MultiStoreSettings.CreditNotesEnable`) — per store, via `ICWFeatureService` |
| **Public entry point** | "Return Item(s)" button on the customer's Order page → CW's own multi-step wizard (replaces nop's built-in one-shot return form) |
| **Admin entry point** | Admin ▸ Orders ▸ Return Requests (nop's grid/edit page, CW-extended) + Admin ▸ CW Core ▸ Exchanges and Returns (rules/fees/reports) |
| **Credit Notes = store credit.** | Not a nopCommerce concept — entirely built by this plugin. |
| **Subsidy integration** | PackName carry-through is done. Restoration in kind is built (`RestoreSubsidyForReturnedItemAsync`, `CORE_SUB_SubsidyRestoreItem`); it runs on every authorised line and the replacement draws on it — see §9 and `CWPlans/Exchanges_Rebuild_Record.md` §3–§4 and §8. |
| **Jim2/ERP sync** | **Not implemented.** The sync points are a `// TODO` and a commented-out ERP-number line — see §10.1. |

---

## 2. What this is supposed to do (business spec summary)

### 2.1 Exchange & Returns (`4 Exchange and Returns.docx`, 2018)

- Nop's built-in Return Authorisation (RA) system is the starting point; CW extended it.
- Customer flow: Orders page → "Return Item(s)" → pick quantities per item → pick **Return Reason** → reason drives which **Return Actions** are available (configurable Reason→Action linking) → customer picks Exchange or Credit Note.
  - **Exchange** sub-choices: *Same style* (same product, different variant), *Different style* (any allocated product), *Exact* (identical replacement).
  - **Credit Note**: simple interface, shows a statement of fees that will apply.
- Fees: repackaging fee + redelivery fee, calculated from rules, waived if the return reason is "faulty" (rule-driven), staff can adjust quantities used to calculate fees within order-quantity limits.
- Admin (Sales Support): Returns list → Edit Return form (CW-extended) → change status → a set of confirmations get sent once status = "Authorised" → if Exchange, a **new order is generated automatically** and logged against the original RMA/return-request ID.
- Backend configuration needed (all store-scoped): Return Reason rules, Return Action rules, Return Status rules (rule-based: **all** flags across status/reason/action rules must be `true` for a capability — e.g. store credit or exchange — to activate), and a Fee table (repackaging/redelivery), ideally with a "template store" other stores can inherit from.
- Downstream: return statuses and credit notes were meant to sync to **Jim2** (accounting system) via XML email or API — **this integration has not been built in CW.Core** (see §10.1).

### 2.2 Order Cancellations & Adjustments (`4a Refunds and Changes.docx`, 2018)

Payment-method/status matrix for how a cancellation or same-priced alteration should be settled:

| Payment Type | Status | Settlement |
|---|---|---|
| Prepaid | Pending / Released | Credit Note |
| Prepaid | Sent | Return & Exchange process |
| Subsidy | Pending / Released | Subsidy (give it back) |
| Subsidy | Invoiced | Credit Note, issued **to the employee** |
| Subsidy | Sent | Return & Exchange process, issued **to the employee** |

Key rule: **if a subsidised order can still be cancelled before it's processed/invoiced, reallocate the
subsidy back to the customer; once invoiced, issue a Credit Note instead.** This was the origin of the
4.1-era `RefundSubsidyForReturnAsync` / `UndoSubsidyForOrderAsync` stubs, which no longer exist. The manager has
since ruled that invoicing changes nothing: subsidy always goes back to the pot (decision 20, §9.1).

### 2.3 Subsidy ↔ Credit Note scenarios (`8c Subsidy Credit Note Scenarios.docx`, 2018)

- **Global ($) subsidy** vs **Unit-based subsidy**: a global-value subsidy isn't tied to specific products, so a standard credit note can always represent it. A unit-based subsidy is tied to a specific product group — a credit note standing in for it must represent the *same group*, not just a dollar amount.
- **Revoke flag concept**: instead of deleting a consumed-subsidy record when it's reversed (cancel / major adjustment), *flag it as revoked* so the original data survives for audit/reporting, and the flagged row is ignored going forward. The flag can carry a sub-value (`"s"` = still a subsidy, `"c"` = now a credit note) that downstream JIM2 sync logic reads to decide what to send.
- **Unit-subsidy price differences on exchange**: if the new item differs in value from the returned item:
  - New item **costs more** → the difference is charged to the customer directly (not sent to accounts as a subsidy gap).
  - New item **costs less** → the surplus becomes a **Credit Note** — either to the employee (their "benefit"), or, via a store setting, to the Branch Manager/Head Office instead.
- Exchanges against a unit-based subsidy must be filtered to the **same product group**; items already paid for out-of-pocket (subsidy exhausted) can exchange against anything.
- This is explicitly the most complex area and was expected to need both CW (NopCommerce) and Happen Business (Jim2) development. **The Jim2 side was never built; the NopCommerce side is partially built (see §9).**
- **This spec describes the original, simpler 2018 subsidy design.** The subsidy system was later re-implemented with materially more capability (per-product-group quantity *and* credit allocation across multiple groups, additive period-scoped topups, global credit that also pays for shipping, per-PackName credit/period overrides) — see §9.5 for the full mapping from these 2018 concepts to the current implementation, and `CWPlans/subsidy-system.md` for the canonical current-state reference.

---

## 3. Architecture overview

```
                         ┌─────────────────────────────────────────────┐
                         │              Customer (Public Store)         │
                         └───────────────────────┬───────────────────────┘
                                                  │ "Return Item(s)" on Order page
                                                  ▼
                     ReturnsController / ExchangesController (public)
              Gather info → Style/replacement pick → Summary → Confirm
                                                  │
                      registers ReturnRequest (nop) + ReturnRequestItem (CW)
                                                  │
                         ┌────────────────────────┴────────────────────────┐
                         ▼                                                 ▼
              Admin ▸ Return Requests grid/edit           CustomerReturnRequests / CreditsForMe
              (ReturnsController, admin area)             (customer-facing status + store credit)
                         │ status changed to "Return Authorized"
                         ▼
              ExchangesLogic.ExecuteApprovedLineAsync (locked per return request)
                 ├─ subsidy back in kind  → SubsidyCreditService.RestoreSubsidyForReturnedItemAsync
                 ├─ credit note needed?   → ExecuteCreditNoteWorkflowAsync → CreditNotesService
                 └─ exchange needed?      → ExecuteExchangeWorkflowAsync
                        ├─ settlement quote covers it + no fees → OrderProcessingOverrideService.PlaceReturnOrderAsync
                        │        (auto-places a new order, settled through the settlement pipeline)
                        └─ balance or fees due → add replacement to customer's cart
                                 (needs completion — customer must check out)
```

Everything lives inside `Nop.Plugin.CW.Core` — there is no longer a separate Exchange plugin assembly.
The main code groupings:

| Area | Path |
|---|---|
| Domain entities | `Domain/CreditNotes/*`, `Domain/Exchanges/*`, `Domain/Returns/*` (the return case) |
| DB mapping (table names) | `Data/Mapping/CWNameCompatibility.cs`, `Data/Mapping/CreditNotes/*`, `Data/Mapping/Exchanges/*`, `Data/Mapping/Returns/*` |
| Migrations | `Data/Migrations/SchemaMigration.cs` — one schema migration for all of CW.Core's tables and indexes |
| Services | `Services/CreditNotes/*`, `Services/Exchanges/*`, `Services/Returns/*`, `Services/Settlement/*` (the settlement pipeline), `Services/Orders/CWReturnRequestService.cs`, `Services/Orders/OrderProcessingOverrideService.cs` (return-order placement lives here) |
| Cross-cutting workflow ("business logic") | `BusinessLogic/ExchangesLogic.cs`, `BusinessLogic/ReturnSubmissionLogic.cs` (the wizard's checks and registration), `BusinessLogic/ReturnResolutionLogic.cs` (the case resolution) |
| Public controllers | `Controllers/ExchangesController.cs`, `Controllers/CreditNotesController.cs` |
| Filters | `Filters/ReturnRequestSubmitFilter.cs` (nop's own return post), `Filters/ReturnRequestAdminFilter.cs` |
| Admin controllers | `Areas/Admin/Controllers/ReturnsController.cs`, `ExchangesConfigController.cs`, `CreditNotesController.cs` |
| Admin factories | `Areas/Admin/Factories/CreditNotesModelFactory.cs`, `ExchangeSettingsModelFactory.cs`, `ReturnRequestExchangeModelFactory.cs`, `ReturnRequestOverrideModelFactory.cs` |
| Public factories | `Factories/ExchangesModelFactory.cs`, `Factories/ReturnRequestItemModelFactory.cs`, `Factories/ReturnRequestOverrideModelFactory.cs` |
| View components (widgets) | `Components/CreditNotesWidgetsViewComponent.cs`, `Components/ExchangesWidgetsViewComponent.cs`, `Components/ReturnRequestsConfirmationsViewComponent.cs`, `Areas/Admin/Components/OrderReturnRequestsViewComponent.cs`, `Areas/Admin/Components/ExchangeSettingsComponent.cs`, `Areas/Admin/Components/OrderListBadgesViewComponent.cs` |
| Views (public) | `Views/Exchanges/*`, `Views/ReturnRequest/*`, `Views/CreditNotes/CreditsForMe.cshtml`, `Views/Shared/Components/{CreditNotesWidgets,ExchangesWidgets,ReturnRequestsConfirmations}/*` |
| Views (admin) | `Areas/Admin/Views/ReturnRequest/*`, `Areas/Admin/Views/Exchanges/*`, `Areas/Admin/Views/CreditNotes/MainReport.cshtml`, `Areas/Admin/Views/Shared/Components/ExchangeSettings/*` |
| Credit-note settlement | `Services/Settlement/CreditNoteSettlementSource.cs` — credit notes are applied as the pipeline's second source when an order settles (`OrderProcessingOverrideService.SettleOrderAsync`); no event consumer applies them |

---

## 4. Feature toggles (per-store on/off)

Two independent `CWFeature` flags gate this whole area (see `CWPlans/Feature_Toggles_Reference.md` for
the full, authoritative reference — this is a summary):

- **`CWFeature.Exchanges`** ← `MultiStoreSettings.ExchangesEnable` — gates the CW return/exchange wizard (replaces nop's stock return form when on).
- **`CWFeature.CreditNotes`** ← `MultiStoreSettings.CreditNotesEnable` — gates store-credit issuance/consumption.

Rule of thumb baked into the code: **gate new work (starting a new wizard, applying credit on a *new*
order, issuing a *new* manual credit note), never gate finishing/displaying work that already exists**
(an in-flight return, an existing balance, undoing something on cancel must always run regardless of the
current setting). Concretely:

- Credit-note settlement on a new order — `CreditNoteSettlementSource.IsEnabledAsync` — is on when
  `IsEnabledForOrderAsync(CWFeature.CreditNotes, order)` is true **or the customer still holds a balance**
  (`CustomerHasCreditNotesBalanceAsync`): switching the feature off stops new notes, not the spending of a note the
  store already owes.
- Order cancellation reads no switch: the balance views exclude cancelled orders (§6.1, §9.6), so an old order's money
  comes back regardless of today's setting, and the stock and the staff notes of §9.6 follow the returns that exist.
- The exchange fee rows of the cart (`ExchangesWidgetsViewComponent`) — **not** gated: they show what the cart charges.
- `ExchangesLogic.ExecuteExchangeWorkflowAsync`'s credit-notes-balance check — **not** gated (completing an in-flight exchange).
- The wizard's *credit note* mode — `ExchangeService.DetermineEnabledReturnModesAsync` offers `CreditNote` only while
  `CWFeature.CreditNotes` is on for the store (both the wizard's buttons and `CheckSubmissionAsync` read it). A return
  already submitted for credit is still approved as credit, and an exchange still raises its own-money note.
- The exemptions of a replacement already in a cart (`ShoppingCartOverrideService.IsExchangeReplacementAsync` /
  `GetCartLineReplacementAsync`: selling quantities, required products, subsidy caps, catalogue window, options no longer sold) and its free
  delivery (`OrderTotalCalculationOverrideService.IsFreeShippingAsync`) — **not** gated by `CWFeature.Exchanges`.
- Admin `CreditNotesController.SaveCreditNote` / `DeleteCreditNote` — gated via `ICWFeatureGuard.BlockIfDisabledAsync` (new/destructive write).
- Admin list/report/history actions on `CreditNotesController` (balances owed) — **deliberately ungated**, they show money the store owes regardless of the toggle.
- `ExchangesConfigController.GetOrderReturnRequests` — deliberately ungated (pure read of requests that already exist).

---

## 5. Data model

### 5.1 Credit Notes

| Entity | Table | Purpose |
|---|---|---|
| `CreditNote` | `CORE_EX_CreditNote` | A store-credit balance: `CustomerId`, `OrderId` (source order), `Amount` (original), `ReturnReason`, `StoreId`, `ReturnRequestId` (nullable — null for manually-created notes), `CreatedByCustomerId` (nullable — who issued it; null for automatic return-driven notes) |
| `CreditNoteHistory` | `CORE_EX_CreditNoteHistory` | One row per consumption event, **permanent and insert-only, never updated or deleted**: `CreditNoteId`, `CustomerId`, `OrderId` (the order the credit was spent on), `Amount` (spent) |

`CreditNote.Remain` and `CreditNoteHistory.Remain` are not stored columns — both are `[NotColumn]`
properties computed live from `vw_CORE_EX_CreditNoteRemain` / `vw_CORE_EX_CreditNoteHistoryRemain`
(Amount minus every history row belonging to a non-cancelled order; 0 for the note of a return whose own order is
cancelled, §9.6), the same live-view pattern Subsidy uses for its own balances (§5.4).

Credit Notes are a **FIFO stack**: `CalculateAppliedCreditNotesAsync` always consumes the oldest note
(`OrderBy(c => c.CreatedOnUtc)`) first, spilling into the next when one is exhausted.

### 5.2 Exchanges / Returns

All of these extend nop's built-in `ReturnRequest` / `ReturnRequestReason` / `ReturnRequestAction` /
`ReturnRequestStatus` (unmodified core tables) with CW-only tables:

| Entity | Table | Purpose |
|---|---|---|
| `ReturnRequestItem` | `CORE_EX_ReturnRequestItem` | 1:1 extension of a nop `ReturnRequest`: `ReturnReasonId`/`ReturnActionId` (the authoritative reason/action — see §5.2.1), `ExchangeMode` (Exchange / CreditNote), `ExchangeType` (SameStyle / DifferentStyle / Exact), `ReplacementItem` (nav), `StaffShipQty`/`StaffRepackQty` (admin-adjusted fee quantities), `ReturnRequestGroup` (Guid batching several items submitted together), `NeedsCompletion`/`IsCompleted`, `ShoppingCartItemId` (while pending checkout), `OrderItemId` (once the exchange order is placed), `ReturnedOrderItemId`, `AdditionalFeeName`/`AdditionalFeeAmount` (staff-entered ad-hoc fee) |
| `ReturnReplacementItem` | `CORE_EX_ReturnReplacementItem` | The replacement product picked for an exchange: `ProductId`, attributes XML/info, `Quantity`, `UnitPrice` |
| `ReturnReasonRule` | `CORE_EX_ReturnReasonRule` | Per store, per nop Return Reason: `AllowStoreCredit`, `AllowExchange`, `AllowRepackagingFee`, `AllowShippingFee`, `BackInStock`, `IsDisabled` |
| `ReturnActionRule` | `CORE_EX_ReturnActionRule` | Same flag set, per store, per nop Return Action |
| `ReturnStatusRule` | `CORE_EX_ReturnStatusRule` | Per store, per nop Return Status: `PerformStoreCredit`, `PerformExchange`, `BackInStock`, `Authorised` |
| `ReasonActionRelationship` | `CORE_EX_ReasonActionRelationship` | Many-to-many: which Return Actions are offered for a given Return Reason, per store |
| `FeeRule` | `CORE_EX_FeeRule` | Per store, per `FeeType` (`ReShippingFee`/`RepackagingFee`; `AdditionalFee` is staff ad-hoc, has no rule row): `Amount`, `Operator` (`FixedPrice` / `PerUnitsQuantity`), `UnitsQuantity` |
| `ImpersonationToken` | `CORE_EX_ImpersonationToken` | The link that lets staff act as a customer on that customer's own store, to finish an exchange checkout for them, and the session it opened: `TokenHash` (SHA-256; the token itself is never stored), `OwnerId` (the member of staff), `CustomerId`, `StoreId` (the store the link opens), `OriginStoreId` and `ReturnRequestId` (where they go back to), `CreatedOnUtc`, `UsedOnUtc`. One per member of staff: a new link deletes their earlier ones and finishing the session deletes it, so there is no clean-up task (§8.1) |

All rule tables follow the same pattern: **the rule row is optional**. If no row exists for a given
reason/action/status + store, the DTO projection (`ReturnReasonRuleDTO`, `ReturnActionRuleDTO`) defaults
every flag to `false` — i.e. "not configured" = "not allowed," fail-closed. The same principle applies in
code: `GetFeeRulesForActionAndReasonAsync` returns an empty list when either rule row is missing, and
`IsCreditNoteNeeded`/`IsExchangeNeeded` treat a null rule as "not allowed."

### 5.2.1 Reason and action are identified by ID, not by name

nop's `ReturnRequest` stores the reason and action as free-text strings (`ReasonForReturn`,
`RequestedAction`), and those strings are **localized** — the value written depends on the customer's
language. They are therefore display-only. **Every behavioural lookup resolves the reason and action from
`ReturnRequestItem.ReturnReasonId` / `ReturnActionId`** (`ExchangeService.GetSelectedReasonAsync` /
`GetSelectedActionAsync`, both of which take the CW item, not the nop request).

Both representations are written together — the wizard sets them at creation, and the admin edit screen's
dropdowns update both through `ReturnsController` — but only the ids are ever read to make a decision.
A stored id may still fail to resolve if the reason or action is later deleted; every consumer treats that
as "no rule configured" and fails closed, logging a warning rather than throwing.

### 5.2.2 The return case

Beside nop's `ReturnRequest` sits CW's return case (`Domain/Returns`, tables `CORE_RET_*`): `ReturnCase` (one per
submission: store, customer, order, case number, reason / action ids, status), `ReturnCaseLine` (one per returned
item, 1:1 with a nop `ReturnRequest`: mode, exchange type, replacement, per-line `Disposition`, staff quantities),
`ReturnResolution` (written once when every line is decided; one per case, enforced by the unique index
`UX_CORE_RET_ReturnResolution_ReturnCaseId`, `Data/Migrations/SchemaMigration.cs:125`) and `ReturnCharge` (the fees
frozen at resolution, each tied to the line it is collected with). `IReturnCaseService` reads and writes them;
`IReturnResolutionLogic` resolves, settles and re-opens a case. History and rules: `CWPlans/Exchanges_Rebuild_Record.md` §3–§4.

### 5.3 Enums

```csharp
ExchangeReturnMode { Exchange = 1, CreditNote = 2 }
ExchangeType       { SameStyle = 1, DifferentStyle = 2, Exact = 3 }
FeeType            { ReShippingFee = 1, RepackagingFee = 2, AdditionalFee = 10 }
FeeRuleOperator    { FixedPrice = 1, PerUnitsQuantity = 2 }
```

### 5.4 Views / stored procedures

Credit Notes has two views, following the Subsidy `vw_CORE_SUB_*` pattern: `vw_CORE_EX_CreditNoteRemain`
and `vw_CORE_EX_CreditNoteHistoryRemain` (§5.1). Exchanges/Returns proper has none yet — the
reporting-query candidates in §11.2 remain open.

**All of this SQL is in the repository**, in `Services/DataBase/CWDatabaseService.cs`, as interpolated
strings re-executed by `CWCorePlugin.UpdateAsync` → `UpdateDatabaseScriptsAsync`. A rebuild alone does not
redeploy them — the `plugin.json` version has to change.

**Returns write one ledger of their own:** `CORE_SUB_SubsidyRestoreItem`, the compensating rows phase 5
writes when a return is authorised. They are netted into the two subsidy availability views through the
shared `SubsidyNetConsumptionSource` fragment, and **not** into the order's settlement row (`CORE_PN_OrderSettlement`, what the order settled at placement). Credit
notes have no equivalent: a returned item's value comes back as a newly issued note, not as a reversal
(§8.2, and `CWPlans/Exchanges_Rebuild_Record.md` §4 and §8).

---

## 6. Service layer

### 6.1 `ICreditNotesService` / `CreditNotesService` (`Services/CreditNotes/`)

The only place `IRepository<CreditNote>`/`IRepository<CreditNoteHistory>` are injected. Every read goes
through the live-balance views (`IRepository<CreditNoteBalance>` / `IRepository<CreditNoteHistoryBalance>`)
instead of the base tables, and `Remain` is never written — only `CreditNoteHistory` rows are ever
inserted.

| Method | Behaviour |
|---|---|
| `GetOpenCreditNotesByCustomerIdAsync(customerId)` | Notes with `Remain > 0` (computed by the view), oldest first (drives FIFO consumption). Cached per-request via `IShortTermCacheManager`. |
| `SearchCreditNotesByCustomerIdAsync(customerId, pageIndex, pageSize)` | All notes regardless of balance, DB-paged. Not cached — each call is its own request and admin views want current data. |
| `CalculateAppliedCreditNotesAsync(customerId, orderTotal, bypassCache)` | **Read-only** simulation of how much of `orderTotal` would be covered by the customer's current (live-computed) balance — doesn't write anything |
| `ApplyCreditNotesForOrderAsync(order, settleableAmount)` | **Writes**, under an `ILocker` lock keyed per customer (`creditnotes_apply_customer_{id}`): inserts `CreditNoteHistory` rows only — `Remain` is never touched, it's recomputed on next read. Called once per order, from `CreditNoteSettlementSource.ApplyAsync` when the order settles |
| `CreateCreditNotesForOrderAsync(order, returnForCredit, reason, returnRequestId?, createdByCustomerId?)` | Issues a new note tied to a return (the "automatic" path); `createdByCustomerId` records the acting user |
| `CreateManualCreditNoteAsync(customerId, orderId, amount, reason, createdByUser?)` | Admin-issued note, requires `CreditNotesPermissionConfigManager.ALLOW_MANUAL_CREDITNOTES`; stores `createdByUser` on `CreditNote.CreatedByCustomerId` |
| `UndoCreditNoteForReturnRequestAsync(returnRequestId)` | Deletes the note + its history created for a given return (used when an exchange workflow fails and needs to roll back). Distinct from order cancellation, which needs no explicit step (see below) |
| `CustomerHasCreditNotesAsync` / `CustomerHasCreditNotesBalanceAsync` | "Has ever had a note" (cached persistently via `IStaticCacheManager`) vs "has positive balance right now" — the former still shows the My Account tab even at zero balance |

**Order cancellation needs no explicit step here.** `vw_CORE_EX_CreditNoteRemain` excludes any
`CreditNoteHistory` row belonging to a cancelled or deleted order from its running sum, so such an order's
consumption stops counting the instant it is cancelled or deleted — no code runs, no history rows
are deleted. Both histories therefore still list it, labelled "Order cancelled or deleted, returned"
(`GetGivenBackOrderIdsAsync`); a use by an order waiting for approval is labelled too (`Order_Approval_Analysis.md` §13.4).

**Payment-method labelling** (in `OrderProcessingOverrideService.ApplySettlementPaymentMethodAsync`, not the
service): after settlement, an order whose `PaymentMethodSystemName` is still **empty** takes `"CreditNote"`,
`"Subsidy"` or `"Subsidy & CreditNote"` from what the plan applied (`Constants/CWPaymentMethodSystemNames.cs`). A
payment method the customer chose is never overwritten.

### 6.2 `IExchangeService` / `ExchangeService` (`Services/Exchanges/`)

The rules/config + return-request-item data-access layer. Large surface; grouped by region:

- **Reason / Action / Status rules** — CRUD + `GetReturn{Reason,Action}RulesAsync(storeId)` which
  LEFT-JOINs every nop reason/action against the CW rule table so ungated reasons/actions still show up
  (with all-false defaults) in the admin grid. This join pattern is efficient — no N+1 here.
- **Fee rules** — CRUD + `GetRuleByFeeTypeAsync(feeTypeId, storeId, fallbackToDefault)` (store override
  falls back to store 0 = global template, matching the docx's "template store other stores inherit
  from" idea).
- **Return Request Items** — the CW extension row: create/read/update, plus `GetReturnRequestItemFor{CartItem,OrderItem}Async` used to reconnect a cart/order item back to its originating return.
- **Reason → Action linking** — `LinkReasonToActionsAsync` diffs and syncs the M:N relationship; `GetActiveActionsByReasonIdAsync` is the query the customer wizard calls via AJAX (`GetActionsForReason`) to populate the Action dropdown once a Reason is picked.
- **Fee calculation** — `CalculateExchangeFeeAmountsForCaseAsync` prices each line of a return case on its own
  (rejected lines charge nothing); `GetExchangeFeeAmountsForCaseAsync` returns the frozen `ReturnCharge` rows once
  the case is resolved, and prices live before that. `CalculateExchangeFeesAmountAsync(ReturnRequestItem)` and
  `GetExchangeFeesAmountsAsync` (item / cart / order overloads, grouped by `FeeType`) read through them and feed the
  cart-total and order-detail displays. See §11.1 for the per-item query here.
- **Reason / action resolution** — `GetSelectedReasonAsync` / `GetSelectedActionAsync` take a
  `ReturnRequestItem` and resolve from its stored ids (§5.2.1). Both return null for an unset or
  since-deleted id; callers fail closed.
- **Order flags** — `GetOrderReturnFlagsAsync(orderIds)` answers, for a page of orders in two batched queries, whether
  each order holds an exchange replacement (**E**) and whether one of its items was returned and the return authorised
  (**R**). Read by the admin order-list badges (§8.4).
- **Returnable quantities** — `GetReturnableQuantitiesAsync(order)`: nop's own availability
  (`GetReturnRequestAvailabilityAsync` — ordered less already requested, without non-returnable products and, unless
  allowed, downloads; `Services/Orders/ReturnRequestOverrideService` recounts what is requested without the
  **Rejected** and Cancelled requests, so a rejected return's units can be returned again — nop counts Rejected) less
  the units not yet **sent**, in one shipped-units query per order. A unit is sent when its parcel has a shipped date, or,
  for a pickup, a delivery date (nop never marks a pickup parcel as shipped); a parcel only packed or ready for pickup
  does not count. An item that needs no shipping counts as sent once the order is Complete. The return page, the
  wizard's server checks, `ReturnRequestSubmitFilter` and the rule of when an order takes a return (§7) all read it. `CountReturnedUnitsAsync` (one grouped query)
  is still on the interface but has no caller.
- **Store and customer scope** — `GetActiveReasonIdsAsync(storeId)` (the reasons with an active reason rule: the only
  ones the wizard offers or accepts) and `GetCustomerReturnRequestsByIdsAsync(customerId, ids)` (the customer's own
  requests only — the confirmation panel and the receipts).
- **Text carried to a replacement** — `GetCarriedTextOptionsAsync(returnedOrderItem, replacementMappings)` reads the
  returned product's current attribute mappings and the returned line's values (`AttributesXml`) and passes them to the
  pure `ExchangesHelper.FindCarriedTextOptions`. The answer maps a replacement mapping id to the text it takes (a print
  name). `GetTextOptionChoicesAsync(mappings)` maps a text option to the checkbox that shows it
  (`TextOptionChoice(ChoiceMappingId, ValueIds)`, read from the option's condition). The rule and its four callers are
  in §7.2.
- **Miscellaneous** — `DetermineEnabledReturnModesAsync` (which of Exchange/CreditNote the customer is
  allowed to pick, from the Reason+Action rule intersection; CreditNote only while `CWFeature.CreditNotes` is on),
  `IsReturnRequestAlreadyPerformed` (idempotency guard keyed by `ReturnRequestGroup` Guid so re-posting
  the same wizard submission doesn't double-create requests).

### 6.3 The admin return list

nop's own (`ReturnRequestController.List`, nop's `ReturnRequestModelFactory`): number, status and date filters, a
Customer column. CW's override of it, `CWReturnRequestService` and `CWReturnRequestSearchModel` were deleted on
2026-11-09 — the override read a first / last name filter no screen posted and otherwise did what nop's does. The 4.1
name filters were not ported (decided). The admin `ReturnRequestOverrideModelFactory` remains only for the one-return
model of the exchange configuration screens.

### 6.4 `ExchangesLogic` / `IExchangesLogic` (`BusinessLogic/ExchangesLogic.cs`)

**This is the workflow engine** — the piece that actually decides "does this return get a credit note,
an exchange order, both, or neither," and executes it. Registered and consumed via `IExchangesLogic`.

Entry point: `ExecuteApprovedLineAsync(returnRequest, newStatusId)`, called from admin
(`ReturnsController.ExecuteStatusChangeWorkflowAsync`, on the `EditExchangeRequest` post) when the status field
changed and the return has CW exchange data. The controller commits the staff quantities, ad-hoc fee, reason and
action **before** the call, so the workflow reads the persisted row (no overlay). The body runs under an `ILocker`
lock per return request (60 s); a busy lock executes nothing and returns an error, so the status is not advanced.
Logic (`ExecuteApprovedLineCoreAsync`):

1. Anything other than `ReturnAuthorized` **stops** here.
2. Load the `ReturnStatusRule` for the new status. If none exists or `Authorised == false`, **stop** — no credit
   note, no exchange, regardless of anything else. *Configuration note:* the *Return authorized* rule must also have
   *Perform store credit* / *Perform exchange* ticked, or an authorisation raises nothing.
3. Resolve the reason and action from the item's ids (§5.2.1) and load their rules; an unresolvable id stops the
   workflow with a warning. `ReturnToStock` is set here (`ExchangesHelper.IsBackInStock`: the status, reason and
   action rules all tick `BackInStock`), before anything can stop the workflow; the controller then raises the
   returned quantity to the whole return before nop's own stock adjustment (§8.1).
4. `IsExchangeNeeded` = mode is `Exchange` **and** status `PerformExchange`, reason and action `AllowExchange`.
   `IsCreditNoteNeeded` = `(statusRule.PerformStoreCredit && reasonRule.AllowStoreCredit && actionRule.AllowStoreCredit) || exchangeNeeded`
   (decision 17: an exchange always gives the customer's own money back). If neither, stop.
5. **Subsidy back in kind first** — `RestoreReturnedLineAsync` → `SubsidyCreditService.RestoreSubsidyForReturnedItemAsync`
   (§9.1), before the note is sized and before the replacement reaches the cart.
6. If a credit note is needed → `ExecuteCreditNoteWorkflowAsync`: the returned value
   (`DetermineExchangeCreditNoteAmountAsync`) minus `SubsidyRestoreResult.MoneyEquivalent`, minus the fees in
   Credit-Note mode, rounded to cents; nothing is written for zero or less (a fully subsidised line raises no note).
   `FeesNotDeductible` is set when Credit-Note-mode fees have no money to come off.
7. If an exchange is needed → `ExecuteExchangeWorkflowAsync`, inside `ExchangeReplacementScope`:
   - **Pathway A (settlement covers the replacement, no fees on this line, and the replacement passes nop's cart
     validation):** decided by `QuoteReturnOrderSettlementAsync`, which walks the same pipeline
     `PlaceReturnOrderAsync` will settle. Places the replacement order immediately, marks the return complete,
     sends the "approved" customer notification. No customer action needed.
   - **Pathway B (a balance or fees owed):** adds the replacement to the customer's cart (carrying the packname —
     see §9.2), marks `NeedsCompletion = true`, and sends the "pending payment" notification with the amount still
     owed. At checkout the ordinary pipeline settles it against the restored entitlement first.
   - On any failure in either pathway: `CleanupFailedExchangeWorkflowAsync` — undoes the credit note (if
     one was created this run), the subsidy restore rows and any cart items added. When the cart refuses the replacement, the
     page of the return shows the cart's own reasons under the general message (`RegisterApprovedExchangedItemsAsync` returns
     them), for example that the item is not available in the options chosen.
   Otherwise (no exchange) the line is marked complete and `SendCreditApprovalEmailAsync` queues
   `ReturnAuthorisedCredit.CustomerNotification` (the note raised and/or the subsidy given back; nothing is sent when
   neither came back). A failure to queue it is logged and never undoes the approval.
8. Returns a `ReturnRequestWorkflowResult` (`CreditNoteWasCreated`, `SubsidyWasRestored`, `FeesNotDeductible`,
   `ReturnToStock`, `NeedsCompletion`, `OrderWasPlaced`, `Errors`) that the admin controller turns into notification banners. The
   return case's resolution is written by `IReturnResolutionLogic.TryResolveCaseAsync` once every line is decided.

**The customer e-mails at approval and rejection** (`ExchangeWorkflowMessageService`). Pathway A queues
`ReturnAuthorisedExcepted.CustomerNotification` ("approved, nothing to pay", with the order placed); pathway B queues
`ReturnAuthorisedPayment.CustomerNotification` ("approved, please complete your order", with the fees and the amount
due); an approval without an exchange queues `ReturnAuthorisedCredit.CustomerNotification` (token group *Return credit
tokens*: `%ReturnRequest.CreditNoteAmount%` in the primary store currency, `%ReturnRequest.HasCreditNote%`,
`%ReturnRequest.ReturnedToSubsidy%`). `SendReturnRejectedNotificationAsync` queues
`ReturnRejected.CustomerNotification` (token group *Return rejection tokens*: `%ReturnRequest.DecisionNote%`, encoded
with its line breaks kept, and `%ReturnRequest.HasDecisionNote%`) — called by the admin save (§8.1). The credit and
rejection sends share `SendReturnCustomerNotificationAsync`. `CWCorePlugin` installs all five once each, on install and
on update (`InstallReturnApprovalTemplatesAsync`, `InstallReturnOutcomeTemplatesAsync`), beside `Return.Receipt`. All carry a
`%PackName.Name%` line (the returned line's packname, empty for a plain order item, so the template's `%if%` drops
the line). The payment e-mail names an additional fee when there is one ("It also includes …"), through
`%ReturnRequest.HasAdditionalFee%` — a bool, so its `%if%` works whatever the fee's name holds (a string token with a
double quote breaks nop's condition, which then drops the whole block). The id of the queued e-mail is kept on `ReturnRequestItem.ApprovalQueuedEmailId`: an undo, or a failed
approval's cleanup, deletes that row while it is still unsent; an e-mail already sent is left alone.

Other responsibilities in this class: building the "single product" transient cart used to reuse nop's
official price-calculation pipeline (`CalculateCartItemsTotalAmountAsync`), the "modify exchanged item
attributes" wizard action (`ModifyExchangedItemDetailsAsync`, which writes the carried text again, §7.2), and `UndoReturnRequestApprovalAsync` (admin "undo approval" button — resets
status to Pending and rolls back everything the workflow did).

### 6.5 Order placement integration (`Services/Orders/OrderProcessingOverrideService.cs`)

`PlaceReturnOrderAsync(returnRequest, returnRequestItem)` is a customised copy of nop's standard
order-placement pipeline, specialised for "place an order that represents an approved exchange":

- Builds order details from the return's replacement item(s), saves the `Order`, moves cart items to
  `OrderItem`s (`MoveShoppingCartItemsToOrderItemsAsync`), relates each new `OrderItem` back to the
  `ReturnRequestItem` (`RelateOrderItemToReturnRequest`), and **clones the PackName** from the originally
  returned item onto the new order item (see §9.2).
- Settlement runs inside it like any packname order: `SettleOrderAsync` (subsidy first, credit notes second — the
  settlement pipeline, `subsidy-system.md` §7) with the returned item's packname, so the entitlement restored at
  approval is what pays for the replacement; the order's `OrderTotal` is rewritten after settlement to what the
  customer still owes. Exchange orders settle under the packname locks (20 tries half a second apart) and settle
  unlocked after that, logged as a warning, because the order is already placed and paid.
- **An approved replacement is added to the cart through the packname `AddToCartAsync(…, packNameId, …,
  addRequiredProducts: false)` inside `ExchangeReplacementScope`**, which exempts it from the closed-ordering-period and
  branch checks, from the allocated-quantity cap (the returned units were given back at approval, and a refusal would
  roll the whole authorisation back), from the catalogue's selling quantities and **required products**
  (`GetRequiredProductWarningsAsync`; `addRequiredProducts: false` also stops nop's add-to-cart adding them) and, by
  exchange type, from the allocation gate (see §7 step 3). A cart, or a packname destination, whose lines are all
  replacements has **no delivery charge** (`OrderTotalCalculationOverrideService.IsFreeShippingAsync` →
  `IsReplacementOnlyCartAsync`; a mixed parcel is rated as usual): the redelivery fee is the replacement's delivery
  charge. None of these follow the Exchanges switch. The exemption ends when the
  scope closes; at checkout each row is judged by its own `ReturnRequestItem.ShoppingCartItemId` link. Two known
  gaps: the packname cart view hides a replacement line whose packname's period is closed, so such a replacement can
  be paid only through `PlaceReturnOrderAsync`; and an exchange cannot be authorised at all once the customer's
  packname is closed for ordering (`Subsidy_PackName_Open_Items.md`).

---

## 7. Public store workflow

> The customer-facing flow was repaired and reworked after the redesign was paused at Phase 1c. See
> `CWPlans/Deprecated/Exchanges_Wizard_Fixes_And_Improvements.md` for the defect history, the two-stage picker, the
> validation redesign and the query-count reductions.

Entry point is the standard nop "Return Item(s)" button on an order in *My Account ▸ Orders*, gated by
`IOrderProcessingService.IsReturnRequestAllowedAsync`.

**When an order takes a return** (4.1's rule, `OrderProcessingOverrideService.IsReturnRequestAllowedAsync` with
`Helpers/OrderReturnPeriodHelper`; it replaces nop's rule and does not call it):

- **Status:** Complete, or Processing once a parcel has been sent. Never Pending (an order held for approval included)
  or Cancelled. nop's *Allow return requests only for completed orders* still limits it to Complete when ticked, and nop
  installs it **ticked**. The payment status is not read.
- **Days:** *Number of days that the return request is available*, counted from the last parcel sent (a pickup: from the
  day it was collected). 0 = no limit. Each new parcel opens the days again for the whole order. An order that needs no
  shipping counts from its order date, once Complete.
- **Something left:** at least one unit in `GetReturnableQuantitiesAsync`, so the button never opens an empty page.

The rule closes the order when the last unit is asked for, so *Confirm* posted again (Back, then *Confirm*) first looks
for the requests the attempt registered and shows them; an item added to such a post is checked like any other.

The wizard is for the order's own signed-in customer; a
guest's withdrawal link (nop 5.00's withdrawal form) goes through nop's own form. With *Exchanges* on,
`ReturnRequestSubmitFilter` keeps nop's own return post to that withdrawal path, and on every path refuses a quantity
above what CW's return page offers. From there:

1. **`ReturnRequestOverrideModelFactory.PrepareSubmitReturnRequestModelAsync`** (overrides nop's stock
   factory) builds the initial "which items, how many" form. With *Exchanges* on, only the store's active return
   reasons are offered (`GetActiveReasonIdsAsync`); if there is none, the page shows a message instead of the form.
   With *Exchanges* off the page keeps nop's own lists. Each returnable item's *available quantity* is
   `ExchangeService.GetReturnableQuantitiesAsync(order)` — nop's availability less the units **not yet sent**,
   one query per order (§6.2). The step also renders attribute-aware product thumbnails.
2. **`ExchangesController.ReturnRequestGatherInfo`** (`[HttpPost, ActionName("Gather")]`) — customer
   picked quantities + reason/action; builds a `ReturnRequestGatherInfoModel` (one row per selected
   item, with `AvailableExchangeModes` = the reason/action-driven allowed modes) and shows the "how would
   you like to proceed" step (Figure 5/6 in the docx: pick Exchange vs Credit Note, and for Exchange
   pick Same Style / Different Style / Exact).
3. **Replacement picker** — two AJAX stages. **`ReplacementProductList`** returns a paged, searchable
   grid built from `ProductOverviewModel`; **`ReplacementProductOptions`** returns one product's
   size/colour form built from `ProductDetailsModel`. *Same Style* enters stage 2 directly. This replaced
   `StyleChangeList`, which loaded the whole catalogue and built a full product-details model per product.
   An option that takes no values (a print name) has no field: the replacement takes the returned line's text for it
   (§7.2).
4. **`DisplayReturnRequestSummary`** (`ReturnRequestSummary` action) — the posted form is parsed once
   into a `ReturnWizardSubmission`, validated by `ReturnWizardSubmissionValidator` and checked on the server by
   `IReturnSubmissionLogic.CheckSubmissionAsync` (the reason is active and its action linked, returnable shipped
   units, the mode allowed, each replacement against its type, its required options (chosen, or carried from the
   returned line, §7.2), a choice that can still be ordered, and the item's packname catalogue). The same check runs on the gather post and on *Confirm*. On failure the
   gather step is **redisplayed with the customer's selections intact**; on success it computes
   `EstimatedFees` from the applicable `FeeRule`s and shows the summary (Figure 8/9: fees, "if faulty no
   cost" messaging comes from the rule engine, not hard-coded). Fee *rules* are also previewed on the
   gather step, before the customer commits.
5. **`ConfirmReturnRequestSummary`** (`[FormValueRequired("confirm-return-request")]`) —
   `IReturnSubmissionLogic.RegisterReturnRequestDataAsync` creates the nop `ReturnRequest` (status = `Pending`) + the CW
   `ReturnRequestItem` (mode/type/replacement), registered under a lock per order and guarded by
   `IsReturnRequestAlreadyPerformed` so a double-submit of the same `ReturnRequestGroup` doesn't duplicate. Sends nop's stock new-return emails
   **and** the CW `SendReturnRequestReceivedNotificationAsync`. Redirects to `CustomerReturnRequests`.
6. **`CustomerReturnRequests`** / **`GenerateReturnRequestReceipt(s)`** — customer's status list + PDF
   receipt download (`ICWPdfService`). A **confirmation panel** (`ReturnRequestsConfirmations` view
   component) opens over the list immediately after submitting, showing each new return and the
   `Return.Receipt` message template (with a "For:" line naming the returned line's packname), with an optional print-before-closing guard
   (`MultiStoreSettings.AllowCloseWithoutPrintingReturnNote`). Pending returns offer **Edit Exchange
   Item**, which reopens the picker for the chosen replacement (`EditExchangedItem`; options not posted keep their
   value, and a carried text is written again, §7.2). The list shows the exchange block (type, replacement) only for an `ExchangeReturnMode.Exchange` request
   (`CustomerReturnRequests.cshtml:125`); a credit-note request and a plain nop request show nop's lines only.
7. If approved for exchange and the customer needs to **pay/complete** (Pathway B in §6.4) — the
   replacement is already sitting in their cart; they check out normally. The settlement pipeline applies the
   restored subsidy, then any credit notes, at that point.
8. **Store Credit page** (`CreditNotesController.CreditsForMe`, `Views/CreditNotes/CreditsForMe.cshtml`, *My account
   › My Store Credit*) — customer's credit-note balance, issued notes (oldest first) and consumption ledger (newest
   first), in the customer's currency. The subsidy position has its own page (*My Subsidies*, `customer/subsidies`).

### 7.1 Widgets on cart / order pages

- `CreditNotesWidgetsViewComponent` → `WIDGET_CREDITNOTES_FOR_CART` / `_ORDER_CUSTOMER` (public): shows
  the amount of credit that *would* apply to the current cart, or *did* apply to a placed order, as a *Store credit*
  row written as a deduction; before the cart's amount is known the row reads nop's *Calculated during checkout*.
  On the admin order page (`_ORDER_ADMIN`) the same amount is unsigned and bracketed. A packname order's settlement
  block shows its store credit itself, so the customer order page uses the widget only for an order without one.
  The admin Customer edit page's *Credit notes* card (manual issuance form, balance summary, grids) is not a widget:
  `Areas/Admin/Views/Customer/_CreateOrUpdate.CreditNotes.cshtml` calls the admin `CreditNotesController` directly
  (§8.3).
- `ExchangesWidgetsViewComponent` → `WIDGET_EXCHANGES_FEES_FOR_CART` (public cart): the fees the cart
  charges for the exchange items in it, also while *Exchanges* is off. `_FOR_ORDER` / `_FOR_ORDER_ADMIN`: fees actually charged on a
  placed order, customer- and admin-facing.

### 7.2 Text options carried to the replacement (a print name)

An option that takes no values is never chosen in the picker. A *Same Style* or *Different Style* replacement takes the
text the **returned** order line has for an option of the same product attribute: the name already printed for that
person. An *Exact* exchange reuses the returned line's options as they are.

- **Which options.** "Takes no values" is nop's own test, `ProductAttributeMapping.IsNonCombinable()`: a text box, a
  multiline text box, a date picker or a file upload. Both sides must be such an option. A returned dropdown's value id
  is never carried as text, and a replacement dropdown never receives text.
- **Matching.** On `ProductAttributeId`, not on the mapping id, so a *Different Style* product with the same print-name
  attribute takes the text too. Blank or whitespace text is not carried.
- **Required options.** A required option that takes no values is met when the returned line has non-empty text for
  its attribute. It is refused only when the returned line has none: the gather step is redisplayed with
  `Plugins.CW.Core.Exchanges.Wizard.ReplacementNotAvailable`.
- **One rule, two layers.** `ExchangesHelper.FindCarriedTextOptions` is pure and decides
  (`ExchangesHelperCarriedTextTests`); `IExchangeService.GetCarriedTextOptionsAsync` reads the data and calls it
  (§6.2). Four callers use it:
  - the server check, `ReturnSubmissionLogic.IsReplacementValidAsync`: a required mapping the returned line carries
    text for needs no chosen value;
  - the replacement builder, `ExchangesModelFactory.PrepareReplacementProductModelAsync`: the text goes into the
    replacement's `AttributesXml` and `AttributesInfo`, so the summary, the confirmation, the registered
    `ReturnReplacementItem` and then the placed order or the cart line all carry it;
  - the picker, `ExchangesModelFactory.PrepareReplacementProductOptionsModelAsync`:
    `ProductsHelper.FindUncollectableRequiredAttributes(product, carriedMappingIds)` does not report a carried option,
    so *Choose this product* stays enabled;
  - the customer's edit (*Edit Exchange Item*), `ExchangesLogic.ModifyExchangedItemDetailsAsync`: it rebuilds the
    options from value ids, then writes the carried text again. A registered replacement that lacks the text gets it
    on its next edit.
- **A checkbox that shows the text option is set by the carry, never chosen** (an "Add Name" checkbox priced at the
  name's extra, which the Odoo product sync gives an optional print name:
  `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §4.6). `GetTextOptionChoicesAsync` reads each text option's condition as nop does and keeps it only when
  the option it depends on is a **checkbox** of the product. A text option shown by a size or colour leaves that size
  or colour the customer's to pick. `ExchangesHelper.FindCarriedChoices` ticks the choice of every text option the
  returned line carries text for, and `ExchangesHelper.GetChoiceMappingIds` names the choices
  (`ExchangesHelperCarriedChoiceTests`). The four callers apply it:
  - the picker does not show a choice (it is removed from the product model's attributes);
  - the builder and the customer's edit tick it only with a carried name, clear it otherwise, and ignore a posted
    value;
  - the server check requires neither the choice nor, when no text is carried, the text option it shows (nop requires
    the text only with the choice).

  So a same-style jacket replacement for a jacket bought with a name keeps the name and the charge (no price
  difference); a polo with a name exchanged for the jacket pays the extra in the difference; a jacket bought without
  a name is replaced without one. The picker has nowhere to type a name, so offering the checkbox there would make an
  exchange that can never complete. The extra is priced by CW.Core's cart (`ShoppingCartOverrideService.GetUnitPriceAsync`,
  `CLAUDE.md` §13.4), so the exchange's price difference includes it.
- **Where the customer sees it.** Not on the gather step, which shows only the picker's dropdowns
  (`exchanges-gather.js`). The text first appears on the summary, before *Confirm*, and on every page after it. This
  is by decision: nothing the customer chooses changes it. Showing it earlier would need a read-only line in
  `_ReplacementProductAttrs.cshtml` and a change to `exchanges-gather.js`.
- **Feature switch.** Reached only with *Exchanges* on: the wizard and picker actions and `EditExchangedItem` carry
  `[CheckCWFeature(CWFeature.Exchanges)]`. The approval works on the replacement as registered. The rule reads no
  feature data.
- Known gaps: §10.7.

---

## 8. Admin workflow

### 8.1 Return Requests (extends nop's own admin area)

`Areas/Admin/Controllers/ReturnsController : ReturnRequestController` (nop's own admin controller,
subclassed — not a parallel controller) overrides/adds:

- **`EditExchangeRequest`** — the real workhorse. If the return is already in a *final* status
  (`ExchangesHelper.IsFinalReturnRequestStatus` — currently **only** `ReturnAuthorized` counts as final;
  worth double-checking against the intended status list, see §10.4), only `StaffNotes` can still be
  edited — quantities/fees/status are locked. Otherwise: if the status field changed **and** the return
  has CW exchange data, calls `IExchangesLogic.ProcessReturnRequestStatusChangeAsync` (§6.4) and surfaces
  its result as success/warning/error notifications. The CW fields (staff quantities clamped to the returned
  quantity, ad-hoc fee, reason, action) are committed before the workflow runs, and the status only after it
  succeeds; nop's own fields are persisted onto the base `ReturnRequest`, and stock is returned to
  inventory for any quantity delta — raised to the whole returned quantity when the workflow reports
  `ReturnToStock`.
  The case line follows the status (`MapStatusToLineState`): Authorized → Accepted, Rejected/Cancelled → Rejected,
  Pending/Received → **Pending** (a rejected line set back is re-opened: any resolution voided, decision note
  cleared), Refunded/Repaired → untouched. Re-opening a Rejected or Cancelled return is refused
  (`AreReturnedUnitsStillFreeAsync`, resource `Plugins.CW.Core.Admin.Returns.Reopen.UnitsReturnedAgain`) when its units
  are no longer free — the customer returned them again — so the same units can never be approved twice.
  On a return whose **order is cancelled or deleted**, approving it or putting units back in stock is refused before
  anything is saved (`Plugins.CW.Core.Admin.Returns.OrderCancelled`, §9.6); rejecting, cancelling and staff notes still
  save. The rule that the fees stay under the credit is not checked when the return is rejected or cancelled, so a return
  of a $0 item can be closed too. A refusal discards what was typed. A save that
  moves the status **to** Rejected/Cancelled from any other status sends the rejection e-mail
  (`NotifyCustomerIfRejectedAsync`, after the status is saved; a failure is logged, never fails the save).
  Labels come from resources (`Plugins.CW.Core.Admin.Returns.Fields.*`). The extra buttons below are posts to the same action name
  (`[HttpPost, ActionName("EditExchangeRequest")]` with `FormValueRequired`), and each checks
  `StandardPermission.Orders.RETURN_REQUESTS_CREATE_EDIT_DELETE`.
- **`ImpersonateForCompletion`** — the *Impersonate* button for Pathway B returns
  (`ICustomersLogic.ImpersonateForReturnAsync`). For a return of the **same store** the customer's cart opens at once.
  For **another store** the browser follows a link to it, `{Store URL}/impersonation/{token}`
  (`ImpersonationController.Start` → `ImpersonateByTokenAsync`): it signs the member of staff in there for the browser
  session, starts nop's impersonation and opens the cart. The link is random, works once, for 5 minutes and only on its
  own store; anything else shows "This link is no longer valid" on the home page.
  - **Finishing.** nop's *Finish session* (`/logout`) ends the impersonation; `ImpersonationFinishedFilter` then signs
    staff out of the store the link opened, also when they were signed in there before, and sends them to the return on the
    store they came from. Finished on the **first** store, the return opens but the other store keeps the sign-in until
    the browser closes or the next session there is finished. A same-store session ends as nop's does, on the customer page.
  - **Refused, on the return and with the reason:** no `Customers.CUSTOMERS_IMPERSONATION` permission (the button is
    hidden too), a missing or inactive customer, a non-administrator acting as an administrator, staff already acting as
    somebody else, a store closed to the customer (its page has no *Finish session* link), a store with no *Store URL*. The link checks
    the permission, the customer and the closed store again when it is used.
  - **Limits.** Both stores need a correct *Store URL* and *Host values*. nop keeps the impersonation on the customer
    record, so until they finish, staff are the customer on every store. The other store's own sign-in rules (second
    factor, SSO only) are not asked. nop's *Impersonate* on the customer page still opens the current store.
  - It does not read the *Exchanges* switch: an exchange approved before the switch went off can still be finished.
- **`NotifyCustomer`** (override) — nop's "resend status e-mail".
- **`NotifyCompletionRequired`** (the *Checkout Notification* button, pathway B returns not yet completed) — calls
  `IExchangesLogic.SendCompletionRequiredNotificationAsync`: under the approval lock it withdraws the earlier unsent
  approval e-mail and queues `ReturnAuthorisedPayment` again with what the cart asks for now, recording the new id.
  Nothing is queued for a return that does not need completion (a warning says so).
- **`UndoReturnRequestApproval`** — calls `IExchangesLogic.UndoReturnRequestApprovalAsync`, resets status
  to Pending and rolls back credit notes/cart items created by a previous (mistaken) approval.
- **`ReturnActionsForReason`** (GET, JSON) — the *Requested action* dropdown's items for the reason chosen on the
  page (`IReturnRequestExchangeModelFactory.PrepareAvailableReturnActionsAsync`).
- **`ReturnRequestReasonCreatePopup`** / **`ReturnRequestActionCreatePopup`** — nop-standard popups for
  creating new Reason/Action master records (the CW rule rows are configured separately, see below).

**Reason and requested action on the edit page** (an exchange line only; a plain nop return has no line, stores neither
choice and keeps nop's lists). *Requested action* lists "Select an action", the actions the return's store offers for
the chosen reason (`IExchangeService.GetStaffActionsByReasonIdAsync`: the storefront wizard's rule, or every action
when the store has no enabled action rule at all), and the line's saved action while its saved reason is chosen. It
reloads when the reason changes (`Content/Admin/Exchanges/return-request-actions.js`, config div
`.cw-return-actions-config`). `ReturnExchangeRequestValidator` refuses any other action
(`ExchangesHelper.IsReturnActionAllowed`); a refused save redisplays what was posted. *Reason for return* lists every
reason.

**Deleting a reason or an action** in nop's settings (*Settings → Order settings → Return request reasons / actions*):
`ReturnReasonActionDeleteGuardFilter` (global MVC filter, on nop's `ReturnRequestReasonDelete` /
`ReturnRequestActionDelete`, also reached through `ReturnsController`) refuses it while any return line or case, of any
status, records it, and sends staff back to its page with a message (rename it instead). When the delete goes ahead,
`ReturnReasonActionDeletedEventConsumer` deletes its per-store rules and its reason-action links.

**Deleting a return:** nop removes its own row and nothing else. `ReturnRequestDeleteGuardFilter` (global MVC filter, on
nop's `Delete`, also reached through `ReturnsController`, no feature check) refuses it unless the return is Rejected or
Cancelled and put no units back in stock (`Plugins.CW.Core.Admin.Returns.Delete.NotAllowed`), and sends staff back to
the return. Otherwise its units could be returned a second time while the first credit stays, the count of units put
back would be lost, and an undecided line would leave its case open for good. So an approved return cannot be deleted;
the exception is an exchange still waiting for its checkout, after *Undo Approval* and a rejection.

The admin **Edit Return** view (`Areas/Admin/Views/ReturnRequest/Edit.cshtml`) is the CW-extended version
of nop's stock page (Figure 11/12 in the docx): *Basic Data* shows store, branch, packname, exchange mode, and for an
exchange the type and the replacement (product linked to its admin page, options, price); a credit return draws no
exchange-type row. Then staff-adjustable repack/ship quantities, additional-fee toggle, and (once completed) links to
the auto-generated exchange order. A Rejected/Cancelled line (`CWReturnRequestModel.IsRejected`) shows "Nothing
Credited or Charged (Return Rejected)" at 0 in the fees panel, live re-pricing included. The *Decision note* hint says
the customer sees the note: My returns shows it (`CustomerExchangeRequestModel.DecisionNote`, read from the case line
once the return is Authorized, Rejected or Cancelled).

### 8.2 Exchanges configuration (`ExchangesConfigController`)

Where it shows: the admin menu's *CW Admin ▸ Exchanges & Returns* node holds *Fee Settings* (the global, store 0,
fee rules — `GlobalFeeSettings`) and the *Credit Notes Report* (§8.3); the per-store grids are on the store editor's
*Exchanges and Returns* and *Fee Settings* tabs (`ExchangeSettingsComponent`,
`Areas/Admin/Views/Shared/Components/ExchangeSettings/*`).

One consolidated controller (merged from a former split `ExchangesController` + `ExchangesConfigController`)
covering:

- **Fee rules** (`GlobalFeeSettings` page and the store tab) — CRUD grid for `FeeRule`, per store, with global (store 0)
  templates that a store can override (editing an inherited row from a store context **creates** a new
  store-level row rather than mutating the shared one — "4.10 behavior" per the code comment).
- **Return Reason rules / Return Action rules / Return Status rules** — three CRUD grids
  (`GetReturnReasonsRules`/`UpdateReturnReasonRule`, etc.), each upsert-style (looks up an existing rule
  row for the reason/action/status + store, updates it if found, otherwise creates it).
- **Reason → Action linking popup** (`AddLinkedActionsPopup`) — per store, tick which Actions are offered
  for a given Reason (feeds `GetActiveActionsByReasonIdAsync`, which the public wizard's AJAX
  `GetActionsForReason` call uses).
- **Order-details return-requests grid** (`GetOrderReturnRequests`) — powers the widget embedded in the
  standard nop Order Details admin page (via `OrderReturnRequestsViewComponent`, zone
  `AdminWidgetZones.OrderDetailsBlock`) showing return requests + credit notes applied for that order.

All actions are permission-gated with `CWPermissionConfigManager.ADMIN_ACCESS_EXCHANGES` and feature-gated
with `[CheckCWFeature(CWFeature.Exchanges, ...)]` — except `GetOrderReturnRequests`, deliberately left
open (it's a pure read of requests that already exist, per §4).

#### `AllowStoreCredit` gates two different things, and one of them is not obvious

The same flag on `ReturnReasonRule` / `ReturnActionRule` decides:

1. whether **Credit Note mode is offered** in the customer wizard —
   `ExchangeService.DetermineEnabledReturnModesAsync`;
2. whether a **credit note is issued on approval** for a return for credit — `ExchangesLogic.IsCreditNoteNeeded`, which is
   `(statusRule.PerformStoreCredit && reasonRule.AllowStoreCredit && actionRule.AllowStoreCredit)
   || exchangeNeeded`.

On an exchange the second clause raises the note whatever the tick says (decision 17), so an exchange never leaves
the customer paying twice for a garment.

**On an exchange, the credit note carries only the money the customer put in** — the returned value minus
the subsidy given back in kind (phase 4b, `ExchangesLogic.ExecuteCreditNoteWorkflowAsync`). Phase 5 built
no `RestoreAsync` for credit notes because a note is re-issued, never reversed (`CWPlans/Exchanges_Rebuild_Record.md`
§4 and §8).

**Live 4.1 rules, checked 2026-09-10:** the Exchange action allows store credit in 84 of 85 stores, every
exchange-enabled reason allows it in all but one store, and the *Return Authorized* status rule is
`1,1,1` everywhere. So the previous system raised a full-price note on every exchange, subsidised or not.
Since phase 4b `IsCreditNoteNeeded` is *rules allow store credit, or an exchange is being performed*
(decision 17), so the tick no longer changes what an exchange gives back; it still decides whether
Credit-Note mode is offered and whether a return for credit raises a note. The 4.1 clause "or the
replacement is cheaper" is gone — the difference falls out of the arithmetic.

### 8.4 Order lists — the E and R badges

*Sales → Orders* and the *Orders* tab of a customer mark each order with **E** (yellow, "Order has exchanged items")
when it holds the replacement of an exchange — a `ReturnRequestItem` with `ExchangeMode == Exchange` whose
`OrderItemId` is one of the order's items — and **R** (blue, "Order has returned items") when one of its own items was
returned and the return is *Return authorised*, *Item(s) repaired* or *Item(s) refunded*. Pending, received, rejected
and cancelled returns do not count. An order can show both. E is 4.1's badge (same column, same mode test, on the
exchange order); R is new. `OrderListBadgesViewComponent` (zones `OrderListButtons`, `CustomerDetailsButtons`) renders
a config div and `Content/Admin/Orders/admin.order.badges.js`; after each grid draw the script posts the page's order
ids to `CWOrder/OrderBadges` (`IExchangeService.GetOrderReturnFlagsAsync`, §6.2) and appends the badges to the
order-number cell. Nothing is cached; vendors get no badges. The badges read existing data and are never gated by the
exchanges or credit-notes switches.

### 8.3 Credit Notes (admin) (`Areas/Admin/Controllers/CreditNotesController`)

- **Customer-scoped**: `CustomerCreditNotesList` / `CreditNoteHistoryList` (grids on the Customer edit
  page's Credit Notes card), `GetCreditNotesSummary` (balance for the summary chip),
  `GetAvailableOrders` + `SaveCreditNote` (manual issuance form — requires
  `CreditNotesPermissionConfigManager.ALLOW_MANUAL_CREDITNOTES` **in addition to**
  `ADMIN_ACCESS_CREDITNOTES`), `DeleteCreditNote` (refused while the note has consumption history —
  `CreditNoteHasHistoryAsync`, resource `Plugins.CW.Core.Admin.CreditNotes.Delete.Spent`; the grid draws *Delete* only
  while *Remaining* equals *Amount*). The grid's *Status* column says "Order cancelled or deleted, withdrawn" for
  the note of a return whose order is cancelled or deleted (§9.6); such a note has 0 remaining, so it draws no *Delete*.
- **Store-level reporting** (`#region Liability report`): `MainReport` page, `StoreLiabilityList` (per
  store: notes issued, notes fully consumed, issued value, remaining liability value, % used),
  `StoreCustomerCreditNotesList` (per store: which customers are holding a balance). The outstanding and
  per-customer values add up what is **left** on the notes (`Remain`), not their original amounts. **These loop over
  every store and every note in application code** rather than aggregating in SQL — see §11.2, the
  clearest "should be a DB view" candidate in this whole area.

---

## 9. Subsidy / PackName integration — current state

The subsidy integration is built: subsidy settles first, an authorised line gives its subsidy back in kind, and the
replacement draws on it. What is still missing is in §9.4.

### 9.1 Subsidy — implemented vs stubbed

`ISubsidyCreditService` (in `Services/Subsidies/`) is shared by the whole Subsidy subsystem, not just
Exchanges. The three methods Exchanges/Returns actually calls:

| Method | State | Notes |
|---|---|---|
| ~~`GetSubsidyAppliedToOrderAsync(orderId)`~~ | **Gone** | No caller was left and it no longer exists; `GetSubsidyTotalByOrderIdAsync` and the `vw_CORE_SUB_OrderSubsidyTotal` view behind it were removed by phase 6 (2026-10-02). What an order settled is its settlement row: `ICWOrderService.GetOrderSettlementAsync` → `CORE_PN_OrderSettlement`. |
| `RestoreSubsidyForReturnedItemAsync(SubsidyRestoreRequest)` | ✅ **Implemented (phase 5); reachable on every authorised line since phase 4b** | Writes insert-only compensating rows to `CORE_SUB_SubsidyRestoreItem`, one per consumption bucket, keyed on the return case line (idempotent, locked per order item), netted into the availability views by `SubsidyNetConsumptionSource`. Returns a `SubsidyRestoreResult`; its `MoneyEquivalent` sizes the credit note. The 4.1-era stubs `RefundSubsidyForReturnAsync` / `UndoSubsidyForOrderAsync` no longer exist. |
| `DeleteSubsidyRestoreItemsForCaseLineAsync(returnCaseLineId)` | ✅ **Implemented** | Undo / re-open path. Cancellation needs no write: the views exclude cancelled orders (§9.6). |

**Authoritative credit-application priority rules** (from `CWPlans/Deprecated/Subsidy_PackName_Integration_Plan.md`,
verified against current code — still true):

1. **On order placement:** **Subsidy first, Credit Notes on the remainder** (decision 15, phase 4b;
   before 4b the rebuild ran credit notes first). Both the cart-total display and placement walk the same
   `ISettlementPipeline`, and the order is the sources' `Priority` values.
2. **On return/exchange:** subsidy is given back **in kind** on every authorised line (decision 18) and the
   replacement then **spends** it through the ordinary pipeline. A cheaper replacement leaves the
   difference where it came from — on the note if money-funded, in the pot if subsidy-funded (decision 7).
   The 2018 "surplus → credit note" rule is superseded.

> **Two placement pipelines, one settlement.** `PlaceReturnOrderAsync` (Pathway A, auto-placed exchange)
> settles with a packname cart projected onto the **returned order item's** packname
> (`BuildReturnOrderPackNameCartAsync`), so the entitlement restored by the approval pays for the replacement; a
> non-packname original settles with credit notes only. Pathway B puts the replacement in the customer's normal cart and
> checkout settles it through `MovePackNameShoppingCartItemsToOrderItemsAsync` → `SettleOrderAsync`, where
> the restored entitlement is the first thing the pipeline finds. Nothing consumes twice because the
> original consumption was reversed at approval.
3. Within one approval the order is: restore subsidy, then the credit note, then the exchange. An Exchange-mode
   line raises a note (its own money back) **and** the replacement; a Credit-Note-mode line raises the note only.

### 9.2 PackName — fully carried through

Unlike Subsidy, the PackName carry-through work described in the integration plan (Tier 2, Steps 2–4) is
**complete and live**:

- **Display**: `IExchangesDisplayService.GetPacknameAsync(orderItemId)` reads the real packname via
  `ICWOrderService.GetPackNameOrderItemAsync`; the public `ReturnRequestItemModelFactory`, the public
  `ReturnRequestOverrideModelFactory` and the admin `ReturnRequestExchangeModelFactory` all call it.
- **Exchange order placement**: `OrderProcessingOverrideService.MoveShoppingCartItemsToOrderItemsAsync`
  clones the returned item's `PackNameOrderItem` onto the new exchange order item.
- **Exchange cart add**: `ExchangesLogic.RegisterApprovedExchangedItemsAsync` resolves the source
  packname and adds the replacement to the cart via the packname-aware
  `IShoppingCartOverrideService.AddToCartAsync(..., packNameId, ...)` overload.

None of them carries a TODO marker any more.

### 9.3 Subsidy and store credit on the customer's pages

*My Store Credit* (`CreditsForMe.cshtml`) shows credit notes only. The subsidy position is on its own page, *My
Subsidies* (`CustomerSubsidiesController`, `customer/subsidies`). The never-shown subsidy section of the store-credit
page and its stub were removed.

### 9.4 What's genuinely missing (not just stubbed)

- The **Jim2/ERP sync** side of everything in §2.3 (flag-based subsidy-vs-credit-note determination sent
  to Jim2, the SQL-view hook Jim2 was meant to expose back) — **not started** in this codebase; it lives
  entirely outside NopCommerce and there's no local scaffold for it (see §10.1).
- The **unit-based-subsidy exchange filtering** rule ("exchange must stay within the same Product Group
  once the subsidy is unit-based, unless already paid out of pocket") is met by the **allocation gate** (`CLAUDE.md`
  §15.2): the replacement picker and the options page open the returned item's packname in `PackNameCatalogScope`
  with the exchange type — the grid as *Different Style*, the options page as *Same Style* for the returned product
  and *Different Style* otherwise — so a Different Style replacement is offered and accepted only from the packname's
  allocation (when its subsidies restrict to allocated products), while Exact / Same Style are unrestricted and a
  closed period never blocks a replacement. A saved replacement line carries its type from its `ReturnRequestItem`.
  Options answers 404 for a product the packname may not see. The wizard's **submission** checks the posted
  replacement the same way (`ReturnSubmissionLogic.IsReplacementValidAsync`: its type, every required option with
  one of the product's values or carried from the returned line (§7.2), a choice that can still be ordered
  (`IOrderableCombinationService`; an exact exchange is checked with the returned line's own options), published and visible
  individually, and the
  packname's catalogue as *Different Style*). One residue: the picker's list (`ExchangesModelFactory.PrepareReplacementProductListModelAsync`) still
  offers grouped-product parents (`Subsidy_PackName_Open_Items.md`).
- The **Branch Manager / Head Office credit-note routing setting** mentioned in §2.3 Option 2 does not
  exist as a `MultiStoreSettings` flag anywhere in the codebase.

### 9.5 Current subsidy architecture (quick primer, from `subsidy-system.md`)

The current Subsidy system is a re-implementation, not a lift-and-shift of the 2018 design §2.3 describes.
Mapping old concept → current implementation:

| 2018 docx concept (`8c Subsidy Credit Note Scenarios.docx`) | Current implementation |
|---|---|
| "Global ($) subsidy" | `Subsidy.Credit` — a global credit pool per `SubsidyPackName`, consumed **last**, after product-group allocations (see order below). Also the **only** source used to subsidise shipping (`ISubsidyCreditService.GetPackNameShippingRemaining`) — a capability the 2018 design didn't call out at all. |
| "Unit-based subsidy tied to a small group of products" | `ProductGroup` + `SubsidyProductGroup` — a subsidy can link **multiple** product groups, each with its own `Quantity` (unit cap) **and** `Credit` (dollar cap), not a single flat unit allocation. Quantity and credit allocation are mutually exclusive per product (§5.2 of `subsidy-system.md`). |
| (not present in 2018 design) | **Additive, period-scoped topups** — `SubsidyTopup` (global) and `ProductGroupTopup` (per product group). Entering an amount always *adds* to the current period's topup, never sets it. Period membership is computed dynamically from `CreatedOnUtc` vs. the subsidy's `DurationEnd`/`AnnualRecurrence` — nothing is stored on the topup row itself, so changing the subsidy's dates automatically reclassifies existing topups. Topups added in the gap between periods roll onto the *next* period. Both a store admin (admin area) and a manager PackName (public store "Change Topup" panel, gated by `AllowEditSubsidyTopup` + `AllowManagersToAddPackNames`) can add topups; every change is written to an immutable `SubsidyTopupHistory`/`ProductGroupTopupHistory` audit row. |
| (not present in 2018 design) | **Per-PackName credit/period override** — `SubsidyVariation` (max one per `SubsidyPackName`) can replace the subsidy's global `Credit` and/or `DurationStart`/`DurationEnd` for one specific PackName. Whether the override applies is controlled by two store settings (`PackNamesOwnGlobalValue`, `PackNamesOwnStartAndFinishDates`), enforced **entirely in the SQL views** (`vw_CORE_SUB_SubsidyPackNameCredit`, `vw_CORE_SUB_SubsidyVariationInOrderingPeriod`) — the C# service layer never branches on these settings itself. |
| Strict consumption order (implicit in the docx) | Explicit and layered: **(1)** product-group quantity base → **(2)** product-group quantity topup → **(3)** product-group credit base → **(4)** product-group credit topup → **(5)** global subsidy credit base → **(6)** global subsidy topup. Across *all* of a PackName's active subsidies, all quantity is drained (steps 1–2) before any credit is touched (steps 3–6) — this is a three-pass sweep, not a per-subsidy loop, precisely so a product that's in a product group in two different subsidies doesn't get billed to Subsidy A's credit while Subsidy B still has quantity left. |

This is the model `ISubsidyCreditService` sits on top of. Exchanges calls only its restoration methods (§9.1), which
reverse the allocator's own buckets; they do not reimplement the consumption order.

### 9.6 Cancellation vs. return/exchange — two different mechanisms

Credit Notes and Subsidy use the same mechanism for order cancellation: both balances are computed by
views that exclude cancelled orders (`vw_CORE_EX_CreditNoteRemain`, §5.1; and
`vw_CORE_SUB_SubsidyPackNameCredit`/`vw_CORE_SUB_ProductGroupPackNameCredit`, per `subsidy-system.md` §4;
the `OrderStatusId != 40` filters in `Services/DataBase/CWDatabaseService.cs`), so a plain cancellation
(`OrderStatusId` → `Cancelled`) frees up both a customer's credit note balance and a PackName's subsidy the instant
the status changes, with zero explicit code needed.

**An order cancelled after a return of it was approved:**

- **Stock.** nop puts back what each line ordered; `OrderProcessingOverrideService.ReturnOrderStockAsync` puts back that
  less the units returns of the line already put back (`ReturnRequest.ReturnedQuantity`). An order deleted without being
  cancelled follows the same rule, for its stock and for its store credit. *Change status* moves no stock, as in nop.
- **Store credit.** `vw_CORE_EX_CreditNoteRemain` gives 0 for a note that names a return (`ReturnRequestId`) and whose
  order is cancelled or deleted. Nothing is deleted: the balance returns if the status changes back. A manual note is never touched.
- **What was already given.** `CancelledOrderReturnsEventConsumer` (on `OrderStatusChangedEvent`) leaves a staff-only
  order note for each authorised return whose store credit another live order spent, whose replacement order is not
  cancelled, or whose replacement is still in the cart (undo the approval to take it out). Those are not reversed.
- **Afterwards** no return of the order can be approved or put units back (§8.1).

Limits: deleting an order leaves no staff note about what its returns gave, because nop does not open a deleted order:
cancel it first. Deleting one line of an order puts back the whole line, the returned units included
(`Subsidy_PackName_Open_Items.md` 2.1.19). With several warehouses the available quantity is right,
but units shipped, returned and then cancelled can show twice in a warehouse's stock and once as reserved. The return
page still shows the credit the return raised. The liability report counts a withdrawn note as consumed.

**Return/exchange is different from cancellation.** The original order in a return/exchange is **not** cancelled —
it stays in whatever completed/paid status it was in, so its consumption keeps counting. The compensating action is
the restore row: `RestoreSubsidyForReturnedItemAsync` writes `CORE_SUB_SubsidyRestoreItem` rows (positive amounts,
negated by the availability views), tagged with the return case line. This is the current form of the docx's "revoke
flag" idea (`8c Subsidy Credit Note Scenarios.docx` §2.3): the consumption row is never changed or deleted, so
history and reporting stay intact.

---

## 10. Known issues / dead code / old-style code

Concrete, file-level findings from reviewing this area:

### 10.1 Jim2/ERP sync stubs

- `ExchangesLogic.ExecuteExchangeWorkflowAsync` (pathway A): `// TODO Sync the new order to the ERP`
  (`ExchangesLogic.cs:351`) — no service exists.
- `ReturnRequestExchangeModelFactory.PrepareRequestContextAsync`: `//model.ErpNumber = GetERPNumber(returnRequest);
  //TODO: ERP integration is pending` (`ReturnRequestExchangeModelFactory.cs:99`) — no ERP number is shown. The
  branch on the same screen is real: `GetBranchInfo` reads the customer's branch (`IBranchService.GetBranchByCustomerIdAsync`).

### 10.2 Dead / superseded code

- `IExchangeService.CountReturnedUnitsAsync` has no caller (the wizard reads `GetReturnableQuantitiesAsync`).
- `CreditNoteModel.AllowDelete` is never set and never read.

### 10.3 Duplicated "overlay unsaved admin edits" logic

Two places handle the admin's in-flight form values for the same `ReturnRequestItem` fields (reason, action, staff
quantities, ad-hoc fee), and they must be kept in step by hand:

- `ReturnExchangeRequestValidator.ValidFeesAmountAsync` — overlays the posted values on a freshly-loaded item so the
  "fees exceed the credit note" check uses them.
- `ReturnsController.UpdateExchangeReturnDataAsync` — persists those same fields, **before** the approval workflow
  runs. The workflow itself (`ExecuteApprovedLineCoreAsync`) no longer overlays: it reads the committed row.

Adding a field that participates in fee or rule evaluation means touching both. Tracked for
consolidation as roadmap item **B2**.

### 10.4 `ExchangesHelper.IsFinalReturnRequestStatus`

```csharp
private static readonly IList<ReturnRequestStatus> _finalStatuses = new List<ReturnRequestStatus>
{
    ReturnRequestStatus.ReturnAuthorized
};
```

Only `ReturnAuthorized` is treated as a "final, no longer editable" status (as in 4.1). `ItemsRepaired` and
`ItemsRefunded` stay labels (decided 2026-11-16). `RequestRejected` and `Cancelled` stay editable on purpose: a
rejected line can be re-opened (its case line goes back to Pending), refused once its units are in another return
(§8.1). `ExchangesHelper.IsRejectedReturnRequestStatus` names the two.

### 10.5 Old-style code smells (general)

- Several admin factory methods build reports by loading **entire entity lists into memory per store**
  and aggregating with LINQ (`Sum`, `Count`, `Where`) rather than querying aggregates — see §11.2, this
  is the biggest lever for the performance work the user flagged.

### 10.6 Business-logic layer — known issues

None open.

### 10.7 Replacement options and the wizard — known gaps

Open gaps around the replacement's options (§7.2) and the wizard's pages.

- **`ReturnCaseLine.ReplacementAttributesXml` / `ReplacementAttributesInfo` are read by nothing.**
  `ReturnSubmissionLogic` writes them at registration and no code in `Plugins/` reads them. The customer's edit updates
  the `ReturnReplacementItem` but not the case line, so the two drift after an edit. Either the columns are dead or a
  reader is missing.
- **The server check and the picker disagree on conditional options.** `IsReplacementValidAsync` demands every required
  mapping, conditional ones included; the picker's mirror, `FindUncollectableRequiredAttributes`, skips conditional ones
  on purpose. A product with a required conditional option is offered by the picker and then refused by the server.
  The one exception is a text option shown by a checkbox (§7.2), which the server check skips.
- **`EditExchangedItem` checks no required options.** The server check runs only on the wizard's posts.
- **A stricter text box on a *Different Style* replacement.** When the replacement's text box has a stricter
  `ValidationMaxLength` than the returned line's text, the server check passes and nop's cart warnings fail at
  approval. The auto-place path then falls back to the cart, which fails loudly and leaves the case open. Rare while
  the print name is one nop attribute that the Odoo product sync sets up the same way on every product.
- **The carry reads the returned product's current mappings.** The Odoo product sync deletes the print-name mapping
  when `estore_print_name` becomes *none*, and creates a new one (a new id) when it becomes optional or required again.
  A line ordered before such a change names a mapping that no longer exists, so nothing is carried, and a required
  print name on the replacement is refused. The line alone cannot recover the attribute. Rare; accepted.
- **Lines from before the "Add Name" checkbox existed** (pre-production, a note). A jacket line ordered earlier
  with a typed name has no checkbox: exchanging it now ticks the checkbox on the replacement, so the difference includes
  the extra. A replacement registered earlier keeps its saved options (the name, no checkbox) until it is edited.
- **Browser *Back* from the summary gives 404.** `/exchangereturns/gather/{orderId}` (`ReturnRequestGatherInfo`)
  answers POST only.
- **The order-completed page has no *Exchange fees* row.** The packname checkout shows the row; the completed page
  leaves it out, although its payable balance includes the fees.

---

## 11. Performance findings (N+1 / redundant-query patterns)

Concrete, file-and-method-level list — Subsidy already uses DB views/SPs for reports and historical data
(`vw_CORE_SUB_*`); Exchanges/Credit Notes mostly does not yet (Credit Notes' balance views are the
exception — §5.4).

### 11.1 N+1 query patterns

| Location | Pattern | Fix direction |
|---|---|---|
| `ExchangeService.AddReturnedItemsFeesToTargetAsync` (behind `GetExchangeFeesAmountsAsync` for a cart or an order) | Loops every `ReturnRequestItem` and reads its return case line with `GetReturnCaseLineByReturnRequestIdAsync` **per item**; each case is then priced once (memoised within the call). An item raised before the case model existed is priced on its own (`CalculateExchangeFeeAmountsForItemAsync`, which loads its `ReturnRequest`). | Batch-load the case lines for the item set up front. |
| *My Returns* (`Views/ReturnRequest/CustomerReturnRequests.cshtml` and its factory) | About ten queries per row (recorded by the 5.00 port, phase 5g). | Batch per page. |
| `Areas/Admin/Factories/CreditNotesModelFactory.CustomersCreditNotesDetailsAsync` | Loads **all** credit notes with balance for a store, then for each **distinct customer** calls `_customerService.GetCustomerByIdAsync` inside the loop. | Batch-load customers by the distinct ID set once. |

### 11.2 "Should be a DB view / SP" candidates (reporting)

These loop over every store (or every note) in application code, loading full entity lists just to
`.Sum()`/`.Count()` them — classic candidates for a SQL aggregate view, following the exact pattern
Subsidy already uses (`vw_CORE_SUB_SubsidyPackNameCredit`, `vw_CORE_SUB_ProductGroupPackNameCredit`, etc.):

- **`CreditNotesModelFactory.PrepareCreditNotesReportModelAsync`** — loops `GetAllStoresAsync()`, and for
  each store loads **every** credit note for that store into memory to count/sum. One query per store,
  fetching full rows just to aggregate two numbers. → a single `vw_CORE_EX_CreditNoteStoreSummary` view
  (or a grouped SP) returning `{StoreId, CountWithBalance, TotalValue}` would collapse this to one query
  total.
- **`CreditNotesModelFactory.StoresLiabilityDataAsync`** — same store loop, plus computes
  `IssuedCreditNotesValue`, `LiabilityValue`, `PercentageUsed` per store in memory. Same fix.
- **`CreditNotesModelFactory.CustomersCreditNotesDetailsAsync`** — loads every credit note with balance
  for a store, groups by customer in memory (`Dictionary<int, ...>` accumulation), then resolves each
  customer's name one at a time (§11.1). → a view joining `CORE_EX_CreditNote` to `Customer`, grouped by
  customer, would replace this entirely and remove the N+1 in the same stroke.

**General recommendation:** once any of the above reports needs real production data volumes, add
a `vw_CORE_EX_CreditNoteStoreSummary` view (or similar) mirroring the Subsidy views' approach (the SQL in
`Services/DataBase/CWDatabaseService.cs`, run by the plugin update — §5.4 — and a `Domain/*/Views/*.cs` read-only
view entity registered in `CWNameCompatibility`), rather than continuing to aggregate in C#.

---

## 12. Open TODOs found in code (verbatim)

- `Areas/Admin/Factories/ReturnRequestExchangeModelFactory.cs:99` — `//model.ErpNumber = GetERPNumber(returnRequest); //TODO: ERP integration is pending`
- `BusinessLogic/ExchangesLogic.cs:351` — `// TODO Sync the new order to the ERP`

No packname or subsidy "exchanges integration" TODO is left in the code.

---

## 13. Cross-reference: business spec → implementation

| Spec item | Implemented where | Status |
|---|---|---|
| Return Item(s) wizard, reason→action linking | `ExchangesController` + `ReturnRequestOverrideModelFactory` + `ReasonActionRelationship` | ✅ Done |
| Exchange: Same/Different Style/Exact | `ExchangeType` enum, the two-stage replacement picker (§7 step 3), `PackNameCatalogScope` with the exchange type | ✅ Done (Different Style follows the packname's allocation — §9.4) |
| Credit Note system (doesn't exist in nop) | `CreditNote`/`CreditNoteHistory` + `CreditNotesService` | ✅ Done |
| Repackaging/redelivery fees, faulty = no cost | `FeeRule`, `ReturnReasonRule.AllowRepackagingFee`/`AllowShippingFee` | ✅ Done |
| Staff-adjustable fee quantities within order limits | `ReturnRequestItem.StaffShipQty`/`StaffRepackQty`, `ExchangesHelper.DetermineFeeRuleQuantity` | ✅ Done |
| Exchange approval auto-generates order | `ExchangesLogic.ExecuteExchangeWorkflowAsync` Pathway A → `OrderProcessingOverrideService.PlaceReturnOrderAsync` | ✅ Done |
| Return Reason/Action/Status rule tables (per store) | `ReturnReasonRule`/`ReturnActionRule`/`ReturnStatusRule` + `ExchangesConfigController` | ✅ Done |
| Fee table, store-level with template inheritance | `FeeRule` (store 0 = global, `fallbackToDefault`) | ✅ Done |
| Cross-store impersonation to complete a pending exchange | `ReturnsController.ImpersonateForCompletion` → `CustomersLogic.ImpersonateForReturnAsync`; `ImpersonationController`, `ImpersonationFinishedFilter`, `ImpersonationToken` | ✅ Same store and another store (§8.1) |
| Sync return/credit-note status to Jim2 | — | ❌ Not started (§10.1) |
| Cancel before invoice → subsidy back | `vw_CORE_SUB_SubsidyPackNameCredit`/`ProductGroupPackNameCredit` excluding cancelled orders (`OrderStatusId != 40`) | ✅ Done by design — no code runs on cancel (§9.6) |
| Invoiced/returned → subsidy back as credit to employee | `SubsidyCreditService.RestoreSubsidyForReturnedItemAsync` → `CORE_SUB_SubsidyRestoreItem` | ✅ Done, **in kind** rather than as a credit note: invoicing changes nothing, subsidy always returns to the pot (decision 20); only the customer's own money becomes a note (§9.1) |
| Global vs unit-based subsidy credit-note representation | `Subsidy.Credit` (global) vs `ProductGroup`/`SubsidyProductGroup` (unit-based, now multi-group) — see §9.5 | ✅ Re-implemented with more granularity (multiple product groups, quantity + credit per group) — the credit-**note** side specifically (product-group-aware credit notes for returns) is still ❌ not started |
| Revoke-flag concept for reversed subsidy | `CORE_SUB_SubsidyRestoreItem` (insert-only compensating rows; the consumption row is never changed) | ✅ Done for returns (§9.6); not needed for cancellation |
| Unit-subsidy price-difference handling (over/under) on exchange | Restore in kind, then settle the replacement through the pipeline (§6.4, §9.1) | ✅ Dearer: the difference settles normally, the customer pays the rest. Cheaper: a unit-funded original leaves no difference; a money-funded one leaves it on the note or in the pot. The 2018 "surplus → credit note" rule is superseded. ❌ The "route surplus to Branch Manager/Head Office" option is not built (§9.4) |
| PackName carried through returns/exchanges | `IExchangesDisplayService.GetPacknameAsync`, `OrderProcessingOverrideService`, `ExchangesLogic.RegisterApprovedExchangedItemsAsync` | ✅ Done (§9.2) |
| Subsidy and credit notes shown to the customer | *My Store Credit* (`CreditsForMe.cshtml`) and *My Subsidies* (`customer/subsidies`) | ✅ Two pages (§9.3) |
| Per-store on/off switch for Exchanges / Credit Notes | `CWFeature.Exchanges`/`CreditNotes` via `ICWFeatureService` | ✅ Done |

---

## 14. Keeping this document current

This file and `Exchanges_Returns_CreditNotes_DevNotes.md` are used together as the input for any further
work on Exchanges, Returns, Credit Notes, or their Subsidy/PackName integration.

When you land a fix, refactor, or feature in this area:

1. Update the relevant section above (data model, service behaviour, workflow step, known issues, or the
   cross-reference table in §13) to describe the *new current state* — present tense, no dates, no "as
   of," no "previously." This document should always read as if it were written today, regardless of when
   a given piece of functionality was actually built.
2. Add a dated entry to the DevNotes file's Changelog summarising what changed and why, with a pointer to
   the section(s) here it affects.
3. If the change involved comparing real options or a tradeoff worth remembering, add a section to the
   DevNotes file recording the evaluation — future work in this area should check there before
   re-litigating a decision already made.
4. If you close a gap listed in §9 or §10, remove or rewrite the entry here instead of leaving it — the
   "why it changed" story belongs in the DevNotes file, not here.
5. If you fix a performance item from §11, remove it from the table.
6. Periodically re-run `grep -rn "TODO" Plugins/Nop.Plugin.CW.Core --include=*.cs` scoped to
   Exchanges/CreditNotes/Subsidy files and reconcile against §12.
