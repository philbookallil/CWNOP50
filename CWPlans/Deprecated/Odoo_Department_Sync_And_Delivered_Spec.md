# Integration.Odoo: the department sync counting only real changes, and Odoo shipments delivered later (P28, P29) — spec

**Closed 2026-12-21**, approved by Eduardo: built, unit-tested (2,016 pass) and run on the dev site, T0–T13 all passing.
What is current is in the plugin reference §11, with the results in §11.6; this file is the history.

Started 2026-12-14. Tier 2: two open items of `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §7,
about eight code files, a setting and the plugin update. Eduardo gave permission to edit plugin code this session, so
once the design is approved Claude writes the code and its unit tests. That is why there is no FIND / REPLACE section;
§4 lists every file and what changes in it.

Integration.Odoo code only. CW.Core and nop do not change. nop's message templates are not changed by code (D3).

| Item | What is wrong today | This spec |
|---|---|---|
| P28 | Every department sync counts every active department *Updated* and saves it, and calls CW.Core's role save, whether or not anything changed. The class comment cites a spec | §3.1: a department is saved only when its name or active flag differs, its role only when it is missing or misnamed; the log says which; the comment describes the code |
| P29 | A done Odoo delivery becomes a nop shipment that is shipped **and delivered at once**, so the customer gets both e-mails together, and nop's "Shipped" e-mail shows no con note | §3.2: the shipment is recorded as shipped only; a new token gives the con notes as tracking links; the scheduled task marks it delivered a set number of days later (3), with nop's "Delivered" e-mail |

**Where P29 comes from.** The manager's answer to Q18 on 2026-12-14 (`CWPlans/Odoo_Open_Questions_For_Manager.md`,
"Answers of 14 December"): the "shipped" e-mail should give the con note, and later the courier's tracking link; the
"delivered" e-mail should go when the courier confirms delivery, or after 3 days. Odoo's status answer has no delivered
date today. The Odoo team answered (second message of 14 December) that a delivered date per delivery is possible, but
its name and format are not agreed yet. So this spec builds the 3-day rule now, as the fallback, and leaves reading
Odoo's date for when the field exists (D6). The tracking link needs no courier work: the plugin already builds one
from Odoo's link or the courier tracking addresses on the Configure page (§9.7 of the reference).

---

## 1. What happens today

**The department sync (P28).** `DepartmentSyncService.SyncDepartmentsAsync`, for an active Odoo department that matches
a nop department by store and name (the plugin's extension `GetDepartmentByStoreAndNameAsync`,
`Services/MultiStoreServiceExtensions.cs`), sets `Name` and `Active`, calls
`ICustomerOverrideService.SaveDepartmentCustomerRole`, calls `UpdateDepartmentAsync` and counts *Updated*, every run.
What can actually differ:

- `Name`: only in case or in spaces at either end, since the lookup matched on it, trimmed and ignoring case;
- `Active`: only a department deactivated earlier and active again in Odoo (the branch runs only for active ones);
- the customer role: CW.Core's `SaveDepartmentCustomerRole` creates the role when `CustomerRoleId` points at none (and
  sets `CustomerRoleId`, which only the department save stores), and renames it when its name is not
  `DepartmentCustomerRoleName(department)` (`DEP_{storeId}_{name}`). Otherwise it writes nothing.

The archived path (deactivate) and the create path already count correctly. The class comment's rules cite "spec §6",
and its last bullet ("departments upsert every run") is what this spec changes.

**The shipment (P29).** `OdooShipmentService.CreateShipmentAsync` inserts the shipment and its items, adds the order
note, publishes nop's shipment events, then `ShipAsync(shipment, true)` (or `ReadyForPickupAsync` for a pickup order) and
`DeliverAsync(shipment, true)`, and sets both dates to Odoo's `date_done`. `RecordDeliveryAsync` sets the
`Odoo_OrderShipment` row's `ShipmentId` after all of that.

nop's e-mails are rendered when they are queued, inside `ShipAsync` and `DeliverAsync`. nop's default
*ShipmentSent.CustomerNotification* body (read from the dev database 2026-12-14) has no `%Shipment.TrackingNumber%` and
no `%Shipment.TrackingNumberURL%`. The second would be empty anyway: nop asks the order's shipping method for a shipment
tracker, and CW.Freight has none (`CWFreightPlugin.GetShipmentTrackerAsync` returns null). nop publishes
`EntityTokensAddedEvent<Shipment>` after adding a shipment's tokens, and `AdditionalTokensAddedEvent` when the admin
template page lists the allowed tokens; CW.Core's approval tokens use both.

nop's `DeliverAsync` refuses a shipment that is not shipped (or, for a pickup order, not ready for pickup) or already
delivered, sets `DeliveryDateUtc` to now, moves the order to *Delivered* when nothing is left, adds the note, books
reserved stock for a pickup, and queues the "Delivered" e-mail.

The scheduled task (`SendOdooOrdersTask`, every 5 minutes) claims the queue and calls `RunScheduledAsync`, which returns
at once when the URL or key is empty, and refuses its work when the key cannot be read.

## 2. The decisions this spec asks for

| # | Decision | Recommendation |
|---|---|---|
| D1 | A pickup order (the customer collects; `Order.PickupInStore`) | **Unchanged: ready for pickup and delivered at once.** Odoo marks a counter pickup done when the goods are handed over, so the customer has them; no courier is involved and nothing confirms later. Only shipped orders wait |
| D2 | The number of days, and the default | **A setting, *Mark delivered after (days)*, default 3, 0 to 60.** 0 keeps today's behaviour (delivered at once). With no row, nop's `LoadSettingAsync` already returns the class default, 3, so an existing site changes on update whatever the update does; that is what the manager asked for. The update saves the row only so *All settings* shows it |
| D3 | The con note in the "Shipped" e-mail | **A token, `%Shipment.TrackingLinks%`, and no change to nop's template by code.** The admin adds the token to *ShipmentSent.CustomerNotification* (a go-live step, the text in the reference). An update that rewrites a nop template would overwrite whatever an admin changed there |
| D4 | What the days count from | **Odoo's done date** (the shipment's shipped date). If the status is read late (more than the set days after the delivery was done), "Shipped" and "Delivered" go in the same run, as today |
| D6 | Odoo's own delivered date (the Odoo team says it can add one per delivery) | **Not in this build; a follow-up once the field is agreed.** The fields of the status answer are Odoo's to name, and guessing a name now would be dead code if they choose another. When it lands it is small: a parsed field on `OdooOrderStatusDelivery`, the shipment recorded delivered at that date (or the waiting one delivered at the next read), and the 3-day rule kept for a delivery without a date. Proposed to the Odoo team: `date_delivered`, in the format of `date_done` |
| D5 | Whether the delivered step needs the Odoo connection | **No.** It calls nothing in Odoo, so it runs even when the URL is empty or the key cannot be read; it is still part of the same scheduled task, under the same queue claim |

## 3. The design

### 3.1 The department sync counts only real changes (P28)

A new pure helper in `DepartmentSyncService`, tested on its own, as `BranchSyncService.ApplyPartnerToBranch` is:

```csharp
internal static IList<string> ApplyOdooToDepartment(Department department, string name)
```

It sets `Name` (ordinal comparison, so a change of case counts) and `Active = true`, and returns the names of what
changed, in order: `"name"`, `"active"`. Empty: nothing changed.

The update path becomes:

1. `var role = await _customerOverrideService.GetCustomerRoleByIdAsync(existing.CustomerRoleId ?? 0);`
   (`ICustomerOverrideService` extends `ICustomerService`; nop caches roles by id.)
2. `var changes = ApplyOdooToDepartment(existing, name);`
3. Role: missing (`role == null`) → `"customer role recreated"`; present but `role.Name !=
   _customerOverrideService.DepartmentCustomerRoleName(existing)` → `"customer role renamed"`. Computed **after** step 2,
   so a renamed department's role counts as renamed.
4. Nothing in the list → log "Department '{name}' (ID {id}, store {storeId}) is unchanged." and count *Skipped*; no
   write at all.
5. Otherwise: `SaveDepartmentCustomerRole(existing)` when the role is missing or misnamed; `UpdateDepartmentAsync(existing)`
   when the name or active flag changed or the role was recreated (its new `CustomerRoleId` must be stored); log
   "Updated department '{name}' (ID {id}, store {storeId}) from Odoo department {odooId}: {changes}." and count
   *Updated*.

A role renamed with the department unchanged writes the role only (CW.Core's save does that) and still counts *Updated*,
because something was written.

**The check mirrors CW.Core's rule.** "Missing or misnamed" is what `SaveDepartmentCustomerRole` itself tests today
(`CustomerOverrideService.cs` 519–552); the role's name still comes from CW.Core (`DepartmentCustomerRoleName`), so the
naming is not copied, only the condition. If CW.Core's save ever checks more (the role's system name, its active flag),
this check must follow, or the sync skips a repair silently. The rewritten class comment says so.

The class comment is rewritten to describe the rules as code: the last bullet becomes "a department and its role are
written only when the name, the active flag or the role differs (the role check mirrors the conditions of CW.Core's
`SaveDepartmentCustomerRole`); an unchanged department is counted skipped". The "(see spec §6)" goes.

Note for the test run: `GetCustomerRoleByIdAsync` reads nop's static cache of all roles, so a role renamed by SQL is
seen only after the cache is cleared (T2).

### 3.2 Shipped first, delivered later (P29)

**a. Recording a delivery.** In `CreateShipmentAsync`:

- the `Odoo_OrderShipment` row is passed in, and its `ShipmentId` is set and saved **right after the shipment is
  inserted**, so the token (b) finds the delivery from the shipment in e-mails sent later (an admin's resend); the
  e-mails nop queues while recording get the links from the recording itself (`OdooShipmentTokenScope`, §9.1 #2);
- a shipped order: `ShipAsync(shipment, true)`, `ShippedDateUtc` set to Odoo's done date, and `DeliverAsync` when the
  setting is 0 (delivered date = done date) or when Odoo did the delivery longer ago than the days, a status read late
  (D4: delivered now, with the delivered note, nop's delivered date; §9.1 #4);
- a pickup order: unchanged (D1).

`RecordDeliveryAsync` no longer sets `ShipmentId` itself; it still sets the note and saves the row once more.
The result message says "recorded as shipment #N (shipped; marked delivered after 3 days)" or, with 0, as today.

**b. The token `%Shipment.TrackingLinks%`.** A new consumer, `OdooShipmentTokenConsumer` (`Services/`), handles:

- `EntityTokensAddedEvent<Shipment>`: adds `Shipment.TrackingLinks`, an HTML token (`neverHtmlEncoded: true`):
  - the shipment's `Odoo_OrderShipment` row (by `NopOrderId == shipment.OrderId && ShipmentId == shipment.Id`, so the
    read uses the order's index and does not scan rows another order's recording transaction holds) → the order's
    `Odoo_OrderSend.StatusJson`
    (`OdooOrderStatusResponse.TryParse`) → the delivery with the row's reference → its links (below);
  - a shipment that is not Odoo's, or whose delivery is not in the kept status: its `TrackingNumber`, as text;
  - each number as `<a href="{link}">{number}</a>` when it has a link, else the number, both HTML-encoded, joined
    with ", "; empty when there is no number.
- `AdditionalTokensAddedEvent`: lists `%Shipment.TrackingLinks%` when the token groups include nop's shipment tokens
  (or none are given), so the admin template page shows it.

The links come from one new helper in `OdooTrackingLinks`, used by the token **and** by
`OdooOrderStatusModelFactory`, so the cards and the e-mail cannot disagree:

```csharp
public static IList<(string Number, string Url)> ForDelivery(OdooOrderStatusDelivery delivery,
    IReadOnlyDictionary<string, string> table)
```

It returns the delivery's con note numbers, distinct (case ignored) in Odoo's order, each with `For(carrier, number,
note.Url, table)`; with no con note, Odoo's `tracking` with `For(carrier, tracking, null, table)`; else nothing. The
factory's con-note and tracking blocks read it instead of building their own; the only visible change is that a con note
number listed twice by Odoo shows once.

**c. Delivered after the set days.** A new method, `IOdooShipmentService.MarkDueShipmentsDeliveredAsync(DateTime
nowUtc, int days, int batchSize, DateTime stopAtUtc)`, returns an `OdooShipmentRecordResult`, which gains a
`ShipmentsDelivered` count. It finds, oldest shipped date first, at most `batchSize` shipments that:

- have an `Odoo_OrderShipment` row (so a shipment an admin added by hand is never touched) whose `DeliverFailedOnUtc`
  is empty or more than 6 hours ago (the backoff, below);
- are shipped (`ShippedDateUtc` set, at or before `nowUtc - days`) and not delivered (`DeliveryDateUtc` null);
- belong to an order that exists, is not deleted and is not cancelled, and is not a pickup order.

The query starts from `Odoo_OrderShipment` rows with a `ShipmentId`, joined to `Shipment` and `Order`; a new index on
`Odoo_OrderShipment.ShipmentId` (the migration below) keeps the join from scanning rows that a recording transaction of
another order holds.

Each one, until `stopAtUtc`, under the same per-order lock as recording (`Odoo.OrderShipments.{orderId}`, its time
moved to one shared constant, `OdooOrderShipmentRules.RecordLockTime`, 10 minutes, which `OrderSyncService` reads too)
and in its own transaction (`OdooTransaction.Begin`): `DeliverAsync(shipment, true)`, then an order note "Shipment# {id}
marked delivered: Odoo shipped it on {date, UTC}; after the {days}-day wait it is taken as delivered. Odoo has not
reported the delivery." A shipment whose order's lock is taken waits for the next run.

**A failure** rolls that shipment back. Then, outside the rolled-back transaction, its row's `DeliverFailedOnUtc` is set
to now, an error is logged, and the order's other shipments are skipped this run (nop's request-cached order may hold
values the rollback undid, the same reason recording stops). The 6-hour backoff keeps a shipment that keeps failing
from being taken first on every run, filling the batch and the log every 5 minutes. A later success clears
`DeliverFailedOnUtc`.

`IOrderSyncService` gets `MarkShipmentsDeliveredAsync()`. It reads the setting and calls the method with `days` = the
setting **even when it is 0**: then every recorded shipment still waiting is delivered at once. That way, switching from
3 to 0 does not leave shipments recorded under 3 waiting for ever. It uses `ScheduledBatchSize` (50) and its own budget,
`DeliveredRunBudget`, 20 seconds. It logs only when something happened, in its own log event "Shipments delivered
(scheduled)", and never throws: an exception is logged to the Odoo log.

`SendOdooOrdersTask.ExecuteAsync`, inside the same claim, calls `MarkShipmentsDeliveredAsync` **first**, then
`RunScheduledAsync` as today. Its 20 seconds and the send's 60 stay inside nop's 100-second task request. An exception
from `RunScheduledAsync` still reaches nop's task log, as today. The task's class comment is rewritten to say it also
marks shipments delivered.

An admin who marks a shipment delivered by hand first (nop's shipment page) simply takes it off the list.

**d. The setting.** `OdooSettings.MarkDeliveredAfterDays` (int, default 3). On the *Orders to Odoo* card, after the
courier tracking addresses: a number box, label "Mark delivered after (days)", hint "Odoo reports when a delivery leaves
the warehouse, not when it arrives. A shipment recorded from Odoo is marked shipped at once (the customer gets the
"Shipped" e-mail) and delivered this many days later (the "Delivered" e-mail). 0: delivered at once. Pickup orders are
ready and collected at once." The save refuses a value outside 0–60, naming the field
(`OdooOrderShipmentRules.IsValidDeliveredAfterDays`).

**e. The plugin update.** Version `2026_12_14_DATA_2.4`:

- the resources (the field, its hint, the range message);
- `MarkDeliveredAfterDays = 3` saved when the setting has no row (as `CourierTrackingUrls` is);
- a migration, `DeliveredStepMigration` (`MigrationVersions.DeliveredStep = "2026/12/14 00:00:00"`, `NoMatter`): adds
  the nullable `Odoo_OrderShipment.DeliverFailedOnUtc` and the index `IX_Odoo_OrderShipment_ShipmentId`, each checked
  on its own as `OrderStatusMigration` does; its `Down` drops them. The entity, its builder and
  `OdooOrderShipment`'s comment follow.

**What does not change.** Shipments recorded before the update are already delivered and stay so. The status reads
keep §8.3's schedule; the delivered step reads only nop. The customer's Odoo card still says "Shipped on {date}".

**What does change, besides the e-mails.** A paid order now stays *Processing* until its last shipment is delivered,
the set days after Odoo shipped it, and only then becomes *Complete*. So:

- it counts among CW.Dashboard's *Open orders* in the meantime;
- nop's "Order completed" e-mail, its reward points and any gift-card activation tied to *Complete* come with
  "Delivered", days later.

With *Return requests for completed orders only* off, as the manager decided for Q19, returns do not wait for it. A
packname order's per-packname shipping rows move to *Delivered* when CW.Core handles `ShipmentDeliveredEvent`, which now
happens in the scheduled task (T11).

**The token goes in the body only.** It is HTML; nop does not encode a template's subject, so the go-live note says to
put it in the body.

## 4. Files

| File | Change |
|---|---|
| `Services/DepartmentSyncService.cs` | `ApplyOdooToDepartment`; the update path of §3.1; the class comment |
| `Services/OdooShipmentService.cs` | `CreateShipmentAsync` and `RecordDeliveryAsync` (§3.2a); `MarkDueShipmentsDeliveredAsync` (§3.2c); takes `OdooSettings`, `IRepository<Shipment>`, `IRepository<Order>` and `ILocker`; the class remarks ("shipped … and delivered") rewritten |
| `Services/IOdooShipmentService.cs`, `OdooShipmentRecordResult` (where it is declared) | the new method; `ShipmentsDelivered` |
| `Domain/OdooOrderShipment.cs`, its builder in `Data/Mapping/`, `Data/MigrationVersions.cs`, `Data/Migrations/DeliveredStepMigration.cs` (new) | `DeliverFailedOnUtc`, the `ShipmentId` index (§3.2e) |
| `Services/OdooShipmentTokenConsumer.cs` | new (§3.2b) |
| `Services/OdooTrackingLinks.cs` | `ForDelivery` |
| `Services/OdooOrderShipmentRules.cs` | `IsValidDeliveredAfterDays`, `RecordLockTime` |
| `Factories/OdooOrderStatusModelFactory.cs` | reads `ForDelivery` |
| `Services/IOrderSyncService.cs`, `Services/OrderSyncService.cs` | `MarkShipmentsDeliveredAsync`, `DeliveredRunBudget`; `ShipmentRecordLockTime` replaced by `OdooOrderShipmentRules.RecordLockTime` |
| `Services/SendOdooOrdersTask.cs` | calls it before `RunScheduledAsync`; the class comment |
| `Domain/OdooSettings.cs`, `Models/ConfigurationModel.cs`, `Controllers/OdooAdminController.cs`, `Views/OdooAdmin/Configure.cshtml` | the setting (§3.2d) |
| `Infrastructure/OdooLocaleResources.cs` | three resources |
| `OdooIntegrationPlugin.cs`, `plugin.json` | §3.2e |

Where the lock lives: `OrderSyncService` holds it for recording today (`RecordDeliveriesAsync`). The delivered step
takes it per order inside `OdooShipmentService`, since that is where it loops over orders; the recording lock stays
where it is.

## 5. Unit tests (Claude's, `Tests/CW.Tests/Integration.Odoo/`)

- `DepartmentSyncChangeTests` (new): `ApplyOdooToDepartment` — no change; a change of case; a reactivation; both, in
  order. The service with mocks: an unchanged department writes nothing and counts skipped; a misnamed role is saved
  and the department is not; a missing role saves both; a changed name saves both and logs the fields.
- `OdooTrackingLinksTests`: `ForDelivery` — con notes with Odoo's links, with the courier table, without either;
  a number listed twice; no con note but `tracking`; nothing.
- `OdooShipmentServiceTests`:
  - recording with 3 days: shipped, not delivered, `ShipmentId` saved before `ShipAsync`;
  - with 0: shipped and delivered, as today;
  - a pickup order: ready and delivered at once, whatever the setting;
  - the delivered step: due, not yet due, already delivered, a hand shipment, a cancelled or deleted order, a pickup
    order; a failure rolls back, stamps `DeliverFailedOnUtc` and skips that order's other shipments; a shipment that
    failed less than 6 hours ago is not taken, one that failed earlier is, and a success clears the stamp; the batch
    size; it stops at `stopAtUtc`; with 0 days every waiting shipment is due;
  - the token inside the recording: the row's `ShipmentId` is saved before `ShipAsync`, and the consumer, called from
    the mocked `ShipAsync`, finds the delivery and gives its links.
- `OdooShipmentTokenConsumerTests` (new): an Odoo shipment with links; one whose delivery is missing from the status;
  a hand shipment; no tracking number; HTML in a number or a link is encoded; the token is listed for the shipment group
  only.
- `OrderSyncServiceTests`: `MarkShipmentsDeliveredAsync` with 0 still delivers the waiting shipments; with an empty URL
  or an unreadable key it still runs; it logs only when something happened; an exception is logged, not thrown.
- `SendOdooOrdersTask`: the delivered step runs first, and `RunScheduledAsync` runs after it whatever it did.
- The range check: a static `OdooOrderShipmentRules.IsValidDeliveredAfterDays` (0–60), which the Configure POST calls;
  tested at -1, 0, 60, 61 (there are no controller tests to extend).

## 6. Checks before the dev-site run

- The build, with the Razor views (`Configure.cshtml` changes).
- `dotnet test Tests/CW.Tests` (the whole suite, 1,963 before this change).
- The registrations: the token consumer is found by nop (an `IConsumer<>`), nothing new in `NopStartup` unless the
  service's new dependencies need it.
- The resources: every key the code reads is in `OdooLocaleResources`.
- No source comment cites a document, phase or item number.

## 7. Dev-site test plan

Against the staging instance; all dev data. Before the run Eduardo builds, restarts, and lets the update run
(`2026_12_14_DATA_2.4`). Side effects: shipments recorded on dev orders, e-mails queued to dev customers (nop's queue;
nothing leaves unless an e-mail account is set up), one setting changed and changed back, two departments' names
and roles changed by SQL and put back by the sync, shipment dates moved back by SQL, and (if no new staging order is
used) a dev order's recorded shipments deleted and its statuses reset by SQL.

| # | Step | Expected |
|---|---|---|
| T0 | After the update | *Odoo › Settings* shows *Mark delivered after (days)* = 3; the sync log shows no error |
| T1 | *Sync Departments* twice | The second run: every department *Skipped*, "is unchanged" lines, created 0, updated 0. `CORE_Department` has no update stamp, so the check is the log, and the `CustomerRole` rows of the `DEP_` roles unchanged |
| T2 | SQL: change department A's name to a different case **and** its `DEP_` role's name to match it; change department B's role name only; *Clear cache* (nop's role cache would hide the role changes); *Sync Departments* | 2 updated: A "…: name, customer role renamed." (the sync puts Odoo's case back, so the role follows); B "…: customer role renamed."; the rest skipped. The names are back as they were |
| T3 | Configure: save 61, then -1 | Refused, naming the field; nothing saved |
| T4 | Admin: add `%Shipment.TrackingLinks%` to *ShipmentSent.CustomerNotification*; open the template's *Test template* page | The token is offered in the template's allowed tokens, and has a field on the test page |
| T5 | A sent order with a done delivery not yet recorded. Best: a new card-paid order, sent and shipped in staging. Else a dev order recorded before: delete its `Odoo_OrderShipment` rows and their nop shipments, and reset `Order.ShippingStatusId` to *Not yet shipped* and `OrderStatusId` to *Processing* by SQL (otherwise the order is already *Delivered* and *Complete*, and T6 proves nothing). Staging's done deliveries are older than 3 days, so a re-recorded one would take the late path (T13): first set the days to **30** on Configure. *Refresh status* | One nop shipment, *Shipped*, not delivered, its shipped date Odoo's done date; the order *Shipped*, not *Complete*; one "Shipped" e-mail queued, its body with the con note(s) as links (courier table filled for the test, or Odoo's link) or as text; no "Delivered" e-mail; the log line ends "Shipped; marked delivered 30 day(s) after Odoo shipped it." |
| T6 | Set the days back to 3; *Run now* | The shipment delivered (Odoo shipped it more than 3 days ago); the note "Odoo shipped it on {date}; after the 3-day wait…"; one "Delivered" e-mail queued (the token, if put in that template too, gives the same links); the order *Delivered*, and *Complete* if paid, with nop's "Order completed" e-mail; a log event "Shipments delivered (scheduled)" |
| T7 | *Run now* again | Nothing more; no new log event |
| T8 | Record another delivery with the days at 30 (as T5), then set the days to 0 and *Run now* | The waiting shipment is delivered at the run (the backlog under 0). Then repeat T5 on a further delivery with 0: shipped and delivered at once, both e-mails, delivered date = Odoo's done date (today's behaviour). Set back to 3 |
| T9 | A hand shipment on a dev order (added on nop's page, with a tracking number), shipped 4 days ago by SQL; *Run now* | Not touched. Its "Shipped" e-mail (if sent when it was added) shows the tracking number as text |
| T10 | The order page's Odoo card and the customer's "Delivery progress" | Con notes and links as before |
| T11 | A packname order: T5 and T6 on it | After T6 its packname shipping rows (`CORE_PN_OrderShipping`) read *Delivered*, as CW.Core's handler of the delivered event sets them, now from the task |
| T12 | The backoff: a waiting shipment (recorded under 30, as T5), the days back at 3; SQL sets its `DeliverFailedOnUtc` to now; *Run now*; then the stamp 7 hours back; *Run now* | The first run leaves it; the second delivers it and clears the stamp |
| T13 | A status read late: with the days at 3, record a delivery Odoo did more than 3 days ago (as T5, without changing the days) | Shipped and delivered in the same read: both e-mails, the shipped date Odoo's done date, the delivered date now; the delivered note as in T6; the log line ends "Shipped and marked delivered: Odoo shipped it more than 3 day(s) ago." |

## 8. Questions for Eduardo (each with a recommendation)

1. **D1, pickup orders:** recommended unchanged (ready and collected at once when Odoo says done), since the customer
   has the goods by then. It matters little: the manager says 99% of stores will not offer pickup. The alternative, the same days for a pickup, would tell a customer the goods were collected
   when they may still be waiting at the counter.
2. **D2, default 3 on existing sites:** recommended, as the manager asked. The alternative (today's behaviour kept
   until an admin changes it) would need the update to save 0 explicitly, because with no row nop already reads the
   class default, 3.
3. **D3, the template:** recommended that the admin adds the token, with the exact line in the reference
   ("Con note: %Shipment.TrackingLinks%"). The alternative, an update that appends it when the template lacks it, saves
   a step but edits nop data an admin may have customised.
4. **D4, counting from Odoo's done date:** recommended. Counting from when the eStore recorded it would keep the two
   e-mails apart even after a late read, but a customer who has had the goods for days would be told late.
5. **D6, Odoo's delivered date:** recommended as a follow-up once the Odoo team names the field (proposed
   `date_delivered`, like `date_done`). The alternative, reading a guessed name now, ships code that may never match.

## 9. Independent review

A sub-agent that had not seen the spec written checked it against the plugin, CW.Core and nop on 2026-12-14. It found no
blocker; every finding was taken:

| # | Finding | Where it went |
|---|---|---|
| 1 | With 0, the delivered step did nothing, so shipments recorded under 3 would wait for ever | §3.2c: 0 still runs the step and delivers the backlog; test; T8 |
| 2 | T2 expected the wrong log line, and nop's role cache hides a role renamed by SQL | §3.1 note; T2 rewritten, with *Clear cache* |
| 3 | The delivered step had no time budget beside the send's 60 seconds | §3.2c: `stopAtUtc`, 20 seconds, run first |
| 4 | A shipment that keeps failing would be taken first every run and flood the log | §3.2c backoff, `DeliverFailedOnUtc`; §3.2e migration; test; T12 |
| 5 | "A failure of one never stops the other" was not specified | §3.2c: the delivered step logs and never throws; the send runs after it, its exceptions reach nop as today |
| 6 | T5/T6 on an order recorded before prove nothing about the order status | T5: a new staging order, or the statuses reset by SQL |
| 7 | The token's lookup by `ShipmentId` had no index and could block behind another order's transaction | §3.2b: looked up by order and shipment; §3.2c and §3.2e: an index on `ShipmentId` |
| 8 | "What does not change" left out the order staying *Processing* (Dashboard's open orders, "Order completed" e-mail, reward points) | §3.2 "What does change" |
| 9 | The note said "3 days after" even when the step ran late | §3.2c: the note gives Odoo's date |
| 10 | D2's premise: with no row nop already reads 3 | D2 and question 2 |
| 11 | The department lookup is a plugin extension, matching trimmed and ignoring case | §1 |
| 12 | The lock's time and the result's delivered count were unnamed | §3.2c: `RecordLockTime`, `ShipmentsDelivered` |
| 13 | The role check repeats CW.Core's condition | §3.1: said so, and in the class comment |
| 14 | The task's and service's comments, and the token in a subject | §4; §3.2 "The token goes in the body only" |
| 15 | Missing tests: the backlog, the deadline, the token inside the recording; a packname order on the site | §5; T11 |

Checked and found correct by the review: every P28 write case is still written; saving `ShipmentId` early is safe
(no unique index on it, rollback undoes both updates); nop's `ShipAsync` / `DeliverAsync` behave as §1 says; nothing in
the plugin reads `DeliveryDateUtc`; returns depend on delivery only through *Return requests for completed orders only*;
the e-mail is built when it is queued; `StatusJson` is saved before recording; the event and token names; `ILocker`
and the task request's HTTP context are there; the settings and update pattern.

### 9.1 Review of the code

A second sub-agent read the code against this spec, the plugin and nop on 2026-12-14. No blocker. What was done with
each finding:

| # | Finding | Done |
|---|---|---|
| 1 | After a rollback, nop's request-cached order may hold the undone values (Delivered, Complete), and a later save in the same task request (the send and read after the delivered step) would write them back | Taken: `ForgetCachedOrder` removes the order's per-request entry after a failed recording and a failed delivery; tests |
| 2 | The token's table reads ran inside the recording and delivered transactions; under locking read committed a scan can wait on, or deadlock with, another order's uncommitted rows | Taken: the code that ships or delivers makes the links current (`OdooShipmentTokenScope`, an async-local value) and the token reads no table then; the delivered step reads the kept status before its transaction opens; tests |
| 3 | The token was not offered on nop's *Test template* page, which passes an empty group list | Taken: an empty list lists it; test; T4 |
| 4 | D4 says a status read late sends both e-mails in that read; the code left it to the next task run | Taken: a courier delivery Odoo did longer ago than the days is delivered in the same read, with the delivered note; its delivered date is nop's, as the step's are; test; T13. The T5 plan now sets 30 days first, since staging's deliveries are older than 3 days |
| 5 | The days were clamped in one place only | Taken: `OdooOrderShipmentRules.DeliveredAfterDays`, used by the recording, its message and the step; test |
| 6 | nop's own *Mark as delivered* does not take the order's lock, so an admin and the step could both deliver one shipment at the same instant and send two e-mails | Left: it needs the two within milliseconds of each other; the re-read under the lock covers every Odoo path |
| 7 | One shipment's transaction can run to its 60-second timeout after the 20-second budget, then the send's 60 seconds: past nop's 100-second task request in the worst case | Left: the send already had this shape; a run cut short is finished by the next one |

## 10. Documents, when the work closes

- Reference: a new §11 (the department sync rule, shipped first and delivered later, the token, the setting, the run);
  §9's D1, D3 and §9.3 "What follows in nop" updated to say delivered comes later; §7 P28 and P29 closed; the go-live
  step (the template line) added where the go-live steps are listed.
- Integration guide §4 (the department sync) and §5 (shipments).
- Next-chat starter; `CLAUDE.md` Odoo row (version).
- The status doc for the manager (*eStore and Odoo: where we are*): Q18 built.
- This spec retired to `CWPlans/Deprecated/`.
