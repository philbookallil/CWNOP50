# Integration.Odoo: the API key protected, and the branch sync counting only real changes (P1, P12, P13) — spec

**Closed 2026-12-11.** Built as §9b says; the dev-site run passed T0–T8 (T9 left to Eduardo). What survives is in
`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §10 (the run in §10.4), and P28 (the
department sync, Q2) is opened in its §7. Kept here for the history of the decisions.

Started 2026-12-09. Tier 2: three open items of
`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` §7, five code files and the plugin update.
Eduardo gave permission to edit plugin code this session, so once the design is approved Claude writes the code
itself. That is why there is no FIND / REPLACE section; §4 lists every file and what changes in it.

Integration.Odoo code only. CW.Core and nop do not change.

| Item | What is wrong today | This spec |
|---|---|---|
| P1 | The Odoo API key is stored in plain text in nop's `Setting` table (`odoosettings.apikey`). Anyone who can read the database, a backup of it or nop's *All settings* page can read the key and call Odoo as the integration user | §3.1: protected with ASP.NET Core Data Protection, as the SSO plugin stores its secrets |
| P12 | Every branch sync counts every branch *Updated* and writes every branch and its address, whether or not anything changed (seen 2026-11-30: all 10 staging branches) | §3.2: a branch and its address are written only when an Odoo field differs, and the log says which |
| P13 | A branch address the sync created cannot be saved in *CW Admin › Branches › Edit address* until first name, last name, email, postcode and phone are filled in | §3.3: **a decision for Eduardo; no code is proposed** |

**P13 changed between the chat and this spec.** In chat on 2026-12-09 I proposed to fix P13 by filling the first and
last name from the branch. Reading the code showed that names alone do not make the form save: nop's admin address form
also requires email, and by default postcode and phone, which the sync copies only when Odoo has them. §3.3 explains
why I now recommend no code for P13.

---

## 1. What happens today

**The key (P1).** `OdooSettings.ApiKey` is a plain `ISettings` property, so nop saves it as the row
`odoosettings.apikey` with the key as its value. Where it is read:

- `OdooApiService.SendRequestAsync` (the `Authorization: bearer` header of every call);
- `OdooAdminController`: `IsConnectionConfigured` (which every sync button, every order send and *Refresh status*
  pass through, by `QueueSyncAsync` and `RefreshOrderStatus`), `PrepareConfigurationModelAsync` (`HasApiKey`), the
  Configure POST (saved only when a new key is typed), `TestConnection` and `Diagnostics`;
- `OrderSyncService.GetStatusCardAsync` and `RunScheduledAsync`, and `OdooOrderStatusModelFactory`'s `ReadOnOpen`.
  These three only test that it is not empty.
- `Tests/CW.Tests/Integration.Odoo/OrderSyncServiceTests.cs` (lines 87, 788, 790).

The page never sends the key to the browser (`ApiKey = string.Empty`, a password box with a "leave blank to keep it"
placeholder). The model's comment already says "Stored encrypted", which is not true.

**Dead code found on the way.** `TestConnectionAsync(odooUrl, databaseName, apiKey)` passes `databaseName` and
`apiKey` to `CallAsync` and `CountProductsAsync`, but neither uses them. Every request goes through
`SendRequestAsync`, which reads the saved settings. The controller passes the saved values anyway, so the parameters only
look as if they choose the connection. `CallAsync`'s `odooUrl` parameter is used only by `TestConnectionAsync`, which
passes the saved URL. `OdooConnectionResult.DatabaseName` is read by nothing.

**The branch sync (P12).** `BranchSyncService.UpdateBranchAsync` sets the branch's name, active flag and parent from
the Odoo contact and saves it every time. `SyncAddressAsync` sets nine address fields from the contact and saves the
address every time. Both log "Updated …", and the outcome is always `SyncOutcome.Updated`. `SyncTally` already treats
"unchanged" as *Skipped* (its comment says so, and the store and product syncs do), so only the branch sync is wrong.

Also dead: `branch.UpdatedOnUtc = DateTime.UtcNow` before each `IBranchService.UpdateBranchAsync` (lines 131 and 414),
since CW.Core's `UpdateBranchAsync` sets it itself.

**The address form (P13).** CW.Core's branch address form (`CWAddressModelFactory`) marks first name, last name and
email required. nop's `AddressValidator` adds company, street, city, postcode, country and phone as the store's
`AddressSettings` require them (by default street, city, postcode and phone are required). The sync writes empty first
and last names, and copies company, street, street 2, city, postcode, country, state, phone and email from Odoo on
every run.

## 2. The decisions this spec asks for

| # | Decision | Recommendation |
|---|---|---|
| D1 | How the key is protected | **Data Protection**, stored as `dp1:` + ciphertext, the same as `ExternalAuth.SSO`'s `SsoSecretsService` (§3.1). Not nop's `IEncryptionService`, which `CW.ThemeCore` uses for its AI key. |
| D2 | The setting's name | **Renamed** `ApiKey` → `ApiKeyProtected` (row `odoosettings.apikeyprotected`). The update moves the old plain value across and deletes the old row |
| D3 | P13 | **No code.** The address the sync keeps belongs to Odoo, and the reference says so. §3.3 |

**Why Data Protection over `IEncryptionService` (D1).** nop's encryption key is itself a setting
(`securitysettings.encryptionkey`, shown on *General settings*), in the same table as the value it would protect. A
copy of the database, such as a backup restored on a developer's machine, would carry both. Data Protection's key ring
lives outside the database: nop keeps it in `App_Data/DataProtectionKeys`, which is gitignored (`CLAUDE.md` §0.9).
Two more reasons:

- nop's *Change encryption key* button re-encrypts only nop's own data, so it would make an `IEncryptionService` value
  unreadable without a word.
- The SSO plugin made the same choice for the same kind of secret (SSO reference, the secrets section), so the
  codebase has one way to store a connection secret.

The cost: a new server, a lost or replaced key ring, or the site moved to another folder cannot read the key, and the
admin types it again. The last one is because nop's `AddNopDataProtection` sets no application name, so Data Protection
tells applications apart by the site's content root path: the same key ring under a different folder still cannot
read it. The Configure page says so (§3.1), and so does every action that needs the key.

**Why rename (D2).** The new name says the value is not the key. Every reader of the old property stops compiling,
so each one is checked rather than left reading ciphertext as if it were the key. And nop's *All settings* page
shows a row whose name explains its `dp1:…` value.

## 3. The design

### 3.1 The key (P1)

**`IOdooApiKeyProtector` / `OdooApiKeyProtector`** (new, `Services/`), modelled on `SsoSecretsService`:

- `DataProtectionPurpose = "Nop.Plugin.Integration.Odoo.ApiKey.v1"`. Changing the purpose makes every stored key
  unreadable, as the constant's comment says.
- `CurrentFormatPrefix = "dp1:"`.
- `string Protect(string apiKey)`: empty stays empty; otherwise the prefix plus the protected text.
- `bool TryUnprotect(string stored, out string apiKey)`: empty gives true and an empty key. A value without the prefix,
  one from another key ring, or a damaged one gives false and an empty key. It never throws.
- `bool CanRead(string stored)`: a value is saved and `TryUnprotect` succeeds. The one test of "is the key usable",
  used by everything below that decides whether to call Odoo.

It is registered scoped in `NopStartup`. nop registers `IDataProtectionProvider` (`AddNopDataProtection`).

**`OdooSettings.ApiKeyProtected`** replaces `ApiKey`. Its comment says what the value is, and that it is read only
through `IOdooApiKeyProtector`.

**`OdooApiService`** takes `IOdooApiKeyProtector`. `SendRequestAsync` resolves the key once per instance, which is
once per scope:

- through `internal static string ResolveApiKey(IOdooApiKeyProtector protector, string stored)`;
- the method throws `OdooApiException` with the message (`OdooApiKeyProtector.UnreadableMessage`): "The saved Odoo
  API key cannot be read on this server (it was saved on another server or in another site folder, or this server's
  data protection keys changed). Enter it again on the Odoo settings page."

This is the last line of defence: the callers below check `CanRead` first, so in practice it is reached only by the
connection test and a background sync already queued. Nothing else changes in how a request is built. The key is never
logged.

**The dead parameters go** (§1):

- `TestConnectionAsync()` takes no parameters and tests the saved connection.
- `CallAsync` loses `odooUrl`, `databaseName` and `apiKey`.
- `CountProductsAsync` loses `databaseName` and `apiKey`.
- `OdooConnectionResult` loses `DatabaseName`.

The interface comment says the test uses the saved settings.

**`OdooAdminController`** takes `IOdooApiKeyProtector`:

- `IsConnectionConfigured` becomes an instance method: URL, database and `CanRead(ApiKeyProtected)`. A saved key it
  cannot read refuses every sync button, order send and *Refresh status* with `UnreadableMessage` (instead of the
  "Please fill in…" text, which would be wrong), so nothing is queued that would fail order by order.
- `Diagnostics`' `ApiKeyExists` tests `ApiKeyProtected` for a value; its connection test reports the unreadable
  message.
- `PrepareConfigurationModelAsync` sets `HasApiKey` as now, plus `ApiKeyUnreadable`: a value is saved and `CanRead`
  fails. The Configure POST's failed-validation path sets both too (today it loses `HasApiKey`).
- The Configure POST saves `Protect(model.ApiKey.Trim())`, only when a key is typed (unchanged rule). Saving a key
  also deletes any `odoosettings.apikey` row still there (see the plugin update below), so a plain key never outlives a new one.
- `TestConnection` and `Diagnostics` call `TestConnectionAsync()`.

**`ConfigurationModel`** gains `ApiKeyUnreadable`, and its `ApiKey` comment is corrected. **`Configure.cshtml`**
shows, under the key box when `ApiKeyUnreadable`, the text of the new resource
`Integration.Odoo.Fields.ApiKey.Unreadable`: "A key is saved, but this server cannot read it: it was saved on another
server or in another site folder, or this server's data protection keys changed. Enter the key again."

**`OrderSyncService`** and **`OdooOrderStatusModelFactory`** take `IOdooApiKeyProtector` and test `CanRead` where they
test the key today:

- `RunScheduledAsync` (every 5 minutes): with no key it returns as now. With a key it cannot read, it logs **one**
  error per run (`UnreadableMessage`) and returns **without touching any send row**. Otherwise every due order would be
  marked *Failed* with a growing retry delay, and every due status read pushed back 30 minutes, so orders would keep
  waiting after the key is entered again (`FailAsync`, and the status read's `catch`).
- `GetStatusCardAsync` and `ReadOnOpen`: an unreadable key reads nothing, like no key. The card shows what is kept.

**The plugin update** (`OdooIntegrationPlugin`, which takes `IOdooApiKeyProtector`):

- `internal static async Task ProtectSavedApiKeyAsync(ISettingService, IOdooApiKeyProtector, ILogger)` runs on every
  update, before the `DATA` block. It finds every `odoosettings.apikey` row, whatever its store (from
  `GetAllSettingsAsync`, as nop's `DeleteSettingAsync<T>` does), and does nothing when there is none.
- When the store-0 row has a value and `ApiKeyProtected` is empty, it saves `Protect(value.Trim())` as
  `ApiKeyProtected` (store 0). Then it deletes every old row, so a plain key never stays behind.
- **It never throws.** nop runs plugin updates inside its `AppStartedEvent`, and nop rethrows any error there, so a
  throwing update would stop the whole site from starting, on every restart, before anything is logged. So if
  protecting fails (a key ring that cannot be written), it logs a warning through nop's `ILogger` ("The Odoo API key
  is still stored in plain text: …; save the key again on the Odoo settings page") and leaves the old row. The update
  does not run again until the next version, so the next chance is the Configure page: saving a key there deletes the
  old row (above). Until then the plugin reads the new property, so it has no key, and the page shows "Enter API key".
- Uninstall deletes the `OdooSettings` rows by property name, so it no longer matches `odoosettings.apikey`. The
  uninstall therefore also deletes any old row, by the same helper.

`plugin.json`: `2026_12_09_DATA_2.3`, for the new resource.

### 3.2 The branch sync counts only real changes (P12)

Two pure helpers in `BranchSyncService`, `internal static` for the tests. Each brings one record into line with the
Odoo contact and returns, in field order, the words of what it changed. An empty list means nothing changed, and then
nothing was assigned.

- `ApplyPartnerToBranch(Branch branch, OdooPartnerResponse partner, int? parentBranchId)`: `name`, `active`, `parent`.
- `ApplyPartnerToAddress(Address address, OdooPartnerResponse partner, int? countryId, int? stateProvinceId)`:
  `company`, `street`, `street 2`, `city`, `postcode`, `country`, `state`, `phone`, `email`.

Text compares ordinally, with `null` and empty equal, so a field Odoo sends as `false` (read as empty) never counts as
a change against an address column that is `NULL`. An unchanged field is not assigned, so its `NULL` or empty stays as
it was.

A new address is built by the same helper (`ApplyPartnerToAddress` on a new `Address` with empty names), so the nine
fields are listed in one place instead of two.

`UpdateBranchAsync` returns whether anything changed:

- It calls `ApplyPartnerToBranch`. Only when that changed something does it save the branch and log "Updated branch
  'X' (ID n) from Odoo partner p: name, parent."
- Then `SyncAddressAsync`. The method returns `true` when it created an address, or updated one with changes. It
  logs "Updated address of branch 'X' (ID n): street, phone." only then.
- When neither changed, one line: "Branch 'X' (ID n) is unchanged (Odoo partner p)." The product sync logs the same
  kind of line.

The recorded-address marker (`OdooConstants.BranchAddressIdAttribute`) is still written only when it changes. On its
own it does not count as a change: it is the sync's bookkeeping, not data a person sees.

In `SyncAllBranchesAsync`, the head office and the delivery-address branches are `Updated` only when
`UpdateBranchAsync` returns true; otherwise they stay `Skipped`. `CreateBranchAsync` is unchanged. The two dead
`UpdatedOnUtc` assignments go (§1). The `BranchSyncResult` comment adds "unchanged" to what *Skipped* counts.

**Not in this spec:** the department sync has the same defect: every existing department is counted *Updated* and
saved on every run (`DepartmentSyncService`). It is not fixed here because that save also repairs a department whose
customer role was deleted (`SaveDepartmentCustomerRole` creates a missing one), which a "changed only" rule would
stop doing. Question Q2 (§8).

### 3.3 P13: the address the sync keeps belongs to Odoo (D3)

On every run, the sync writes company, street, street 2, city, postcode, country, state, phone and email from the
Odoo contact. So an edit to those fields in nop lasts only until the next run. The two ways to "fix" the form are
both wrong:

- **Fill the names from Odoo (my chat proposal).** Odoo's contact has one name, so first and last name would be a
  guess, and the form would still refuse a contact with no email, postcode or phone.
- **Fill placeholders** for what Odoo lacks. Made-up emails and phone numbers would reach the order addresses and
  e-mails that copy a branch address.

So: **no code.** The reference (§4.2, the branch sync) will say that a synced branch's address is changed in Odoo and arrives
with the next branch sync. First and last name are the exception: the sync never writes them, so an admin may type them
in nop and they stay. The form then asks for what Odoo has not filled in; the answer is to complete the contact in
Odoo. P13 is closed with that note.

## 4. Files

Everything is in `Plugins/Nop.Plugin.Integration.Odoo/` unless named otherwise. Each file listed under changes was read
for this spec.

| File | What changes |
|---|---|
| `Services/IOdooApiKeyProtector.cs`, `Services/OdooApiKeyProtector.cs` **new** | §3.1 |
| `Domain/OdooSettings.cs` | `ApiKey` → `ApiKeyProtected`, its comment |
| `Services/IOdooApiService.cs` | `TestConnectionAsync()`; `OdooConnectionResult` without `DatabaseName`; comments |
| `Services/OdooApiService.cs` | `IOdooApiKeyProtector`; `ResolveApiKey`; the key resolved once; the dead parameters of `TestConnectionAsync`, `CallAsync`, `CountProductsAsync` removed |
| `Controllers/OdooAdminController.cs` | `IOdooApiKeyProtector`; `IsConnectionConfigured` (instance, `CanRead`) and its refusal text in `QueueSyncAsync`, `RefreshOrderStatus` and `TestConnection`; `PrepareConfigurationModelAsync`; the Configure POST (protect, delete an old row, both flags on the invalid path); `Diagnostics` |
| `Models/ConfigurationModel.cs` | `ApiKeyUnreadable`; the `ApiKey` comment |
| `Views/OdooAdmin/Configure.cshtml` | the unreadable-key text under the key box |
| `Services/OrderSyncService.cs`, `Factories/OdooOrderStatusModelFactory.cs` | `IOdooApiKeyProtector`; `CanRead` in `RunScheduledAsync` (one error, no send touched), `GetStatusCardAsync` and `ReadOnOpen` |
| `Tests/CW.Tests/Integration.Odoo/OrderSyncServiceTests.cs` | the settings use `ApiKeyProtected` and a protector; the new cases of §5 |
| `Tests/CW.Tests/Integration.Odoo/` (any test constructing `OdooOrderStatusModelFactory` or the controller) | the new constructor argument |
| `Infrastructure/OdooLocaleResources.cs` | `Fields.ApiKey.Unreadable` |
| `Infrastructure/NopStartup.cs` | `IOdooApiKeyProtector` |
| `OdooIntegrationPlugin.cs` | `IOdooApiKeyProtector`, nop's `ILogger`; `ProtectSavedApiKeyAsync` on every update (never throws); the old rows deleted on uninstall |
| `Services/BranchSyncService.cs` | §3.2 |
| `Services/IBranchSyncService.cs` | the `BranchSyncResult` comment |
| `plugin.json` | `2026_12_09_DATA_2.3` |

## 5. Unit tests (Claude's, `Tests/CW.Tests/Integration.Odoo/`)

| Test class | What it pins |
|---|---|
| `OdooApiKeyProtectorTests` **new** | With `EphemeralDataProtectionProvider`: the round trip, with the prefix and without the key in the stored text. Empty stays empty and reads as an empty key. A plain key (no prefix), a value from another key ring and a damaged value read as false, with an empty key and no exception |
| `OdooApiKeyResolveTests` **new** | `OdooApiService.ResolveApiKey`: a protected key gives the key; an unreadable one throws `OdooApiException` with the "enter it again" message; empty gives empty |
| `OdooApiKeyUpdateTests` **new** | `ProtectSavedApiKeyAsync` against a mocked `ISettingService`: a plain row → `ApiKeyProtected` saved protected and the row deleted; an empty row → nothing saved, the row deleted; a row when `ApiKeyProtected` is already set → the protected key kept, the row deleted; a row for another store → deleted too; no row → nothing saved or deleted; **the protector throws → nothing thrown, nothing saved, nothing deleted, one warning logged** |
| `OrderSyncServiceTests` | With a saved key the protector cannot read: `RunScheduledAsync` logs one error, sends nothing and saves no send row; `GetStatusCardAsync` reads nothing. The existing cases run with a readable protected key |
| `BranchSyncChangeTests` **new** | `ApplyPartnerToBranch`: nothing differs → empty and nothing assigned; name, active and parent each reported. `ApplyPartnerToAddress`: an identical contact → empty; `null` against empty is no change and the `NULL` stays `NULL`; each field reported in order; country and state by id; text that differs only in case is a change |

## 6. Checks before the dev-site run

1. `dotnet build NopCommerce.sln`. The Configure view compiles at runtime, so T2 opens it.
2. Registrations: `IOdooApiKeyProtector` resolves in `OdooApiService` (scoped), the controller, the plugin and the
   background sync's own scope.
3. `dotnet test Tests/CW.Tests -p:SolutionDir=<repository root>`: all pass, with the Odoo filter
   `FullyQualifiedName~CW.Tests.Integration.Odoo`.
4. `grep -rn "\.ApiKey\b" Plugins/Nop.Plugin.Integration.Odoo --include=*.cs`: only the model's `ApiKey` (the typed
   box) is left.
5. The independent review of this spec (§9), then of the code once written.

## 7. Dev-site test plan

One run, with the dev site and the staging instance. Staging calls are reads only: the connection test, the
diagnostics, the store and branch syncs (which read Odoo and write nop) and one status read. No order is sent.

**Before T0:** have the staging API key at hand (Odoo › *Settings › Technical › API Keys* shows it only when it is made,
so a new one may have to be generated). After T1 the protected value is the only copy in nop. T7 damages it in a way
that can be undone without copying anything, but if anything goes wrong the way back is to type the key again.

**Side effects:**
- The setting row is renamed and its value protected; the old row is deleted (on purpose).
- One branch's name and one address's phone are changed by SQL in T5 and put back by the sync.
- Sync-log entries and, in T7, one error per run of the scheduled task while the key is damaged and something is waiting (the task runs every
  5 minutes and is enabled on the dev site).
- In T7 the key's value is damaged by SQL, and T8 restores it.

| # | Step | Expected |
|---|---|---|
| T0 | **Before the restart.** SQL: `SELECT Name, StoreId, LEN(Value) AS Length, LEFT(Value, 4) AS Starts FROM Setting WHERE Name LIKE 'odoosettings.apikey%'` | One row, `odoosettings.apikey`, store 0, the plain key |
| T1 | Build, restart; the plugin update runs. The T0 query again | The site starts. Plugin version `2026_12_09_DATA_2.3`. One row, `odoosettings.apikeyprotected`, starting `dp1:`, longer than the key; no `odoosettings.apikey`. No warning about the key in nop's log |
| T2 | *Odoo › Settings*: the page, then *Test connection*, then *Run diagnostics* | No warning under the key box, placeholder "A key is saved…". Test: "Success! Connected to Odoo version …". Diagnostics: connected, the access checks listed |
| T3 | *Sync Log*: *Sync stores*, then *Sync branches*; when it finishes, *Sync branches* again | Both finish. The first branch run may report real updates if Odoo changed since 30 November; each one names its fields. The **second** run: "0 created, 0 updated", and one "is unchanged" line per synced branch (eStore delivery addresses and archived partners are skipped without one) |
| T4 | SQL: `SELECT Id, Name, Active, ParentBranchId, UpdatedOnUtc FROM CORE_Branch WHERE BranchCode LIKE 'ODOO[_]%' ORDER BY Id`, once before the second run of T3 and once after | `UpdatedOnUtc` of every branch the same in both: the second run wrote nothing |
| T5 | SQL: change one synced branch's name and its maintained address's phone (Claude gives the two `UPDATE`s with the ids from T4). *Clear cache*, then *Sync branches* | Summary "1 updated". Log: "Updated branch '…' … : name." and "Updated address of branch '…' … : phone." Both back to Odoo's values; every other branch unchanged |
| T6 | Admin page of 5055 › *Refresh status* | The status is read (the key works for the order calls); nothing new is recorded |
| T7 | SQL: make one status read due, so the task has something it cannot do: `UPDATE Odoo_OrderSend SET NextStatusReadOnUtc = DATEADD(minute, -1, SYSUTCDATETIME()) WHERE NopOrderId = 5055`. Then `SELECT NopOrderId, StateId, Attempts, NextAttemptOnUtc, NextStatusReadOnUtc FROM Odoo_OrderSend ORDER BY NopOrderId` (keep it). Then `UPDATE Setting SET Value = Value + N'x' WHERE Name = 'odoosettings.apikeyprotected'`; *Clear cache*. Open *Odoo › Settings*; *Test connection*; *Sync branches*; 5055's *Refresh status*; then *System › Schedule tasks* › *Odoo: send orders and read their status* › *Run now*. Then the `Odoo_OrderSend` query again | Warning under the key box. Test: "Connection failed: The saved Odoo API key cannot be read on this server…". *Sync branches* and *Refresh status* refused at once with the same message; nothing queued. The task run logs one error: "N order(s) not sent and M status read(s) not made: The saved Odoo API key cannot be read…", M at least 1. `Odoo_OrderSend` exactly as before: no row marked failed or pushed back, 5055's read still due |
| T8 | SQL: `UPDATE Setting SET Value = LEFT(Value, LEN(Value) - 1) WHERE Name = 'odoosettings.apikeyprotected' AND Value LIKE N'%x'`; *Clear cache*; *Test connection*; then the task's *Run now* again | No warning; "Success!". The task reads 5055's status (the read held up in T7 was kept, not lost) and sets its next read |
| T9 | **If the key is at hand:** type it in the key box and save | The `dp1:` value changes (a new encryption); *Test connection* succeeds |

**Not covered on the dev site:** a key ring that cannot be written, which makes the update leave the plain row and
log a warning. That cannot be caused without changing the server. The unit test pins that the update then throws
nothing, saves nothing and deletes nothing, so the site still starts.

**Undo:** nothing; T5 and T8 put the data back.

## 8. Questions for Eduardo (each with a recommendation)

| # | Question | Recommendation |
|---|---|---|
| Q1 | D1–D3 as in §2? | Yes. D1 matches the SSO plugin and keeps the key's protection outside the database; D3 because any code for P13 would write made-up data or still not save |
| Q2 | Should the department sync also count only real changes (new open item P28)? | Not in this spec. It needs the role repair kept apart from the "changed" test: the role is repaired even when nothing else changed, and the department is saved only when its name or active flag changed. Small, but it is CW.Core's role logic, and it should be tested on its own. I would log it as P28 and do it next |
| Q3 | On a live site, Data Protection's key ring must be kept across deployments and shared between servers, and the site must keep its folder (the SSO plugin already requires the first two). Where should that be written? | In the reference's traps (§4.5), naming the SSO plugin's same requirement, since the two fail the same way. The integration guide has no go-live list to add it to |

## 9. Independent review

A sub-agent that had not seen the spec being written reviewed it against the code on 2026-12-09. Its findings, all
taken:

| # | Finding | What changed |
|---|---|---|
| R1 | A throwing update stops the site from starting: nop runs plugin updates in `AppStartedEvent` and `EventPublisher` rethrows there; and an update does not run again until the next version | §3.1: `ProtectSavedApiKeyAsync` never throws, logs a warning, leaves the row; the Configure save deletes a leftover row; unit test added |
| R2 | An unreadable key would mark every due order *Failed* with growing retry delays and push every status read back, every 5 minutes | §3.1: `CanRead`; the scheduled run logs one error and touches no send; the controller refuses to queue; T7 checks `Odoo_OrderSend` is untouched |
| R3 | T7's copy of a long ciphertext by hand could lose the only copy of the key | T7 appends a character, T8 removes it; the key at hand before T0 |
| R4 | `OrderSyncServiceTests` reads `ApiKey` and would not compile; the integration guide §3.4 says "plain text (P1)" | §1, §4, §10 |
| R5 | Data Protection also tells apps apart by the content root path (nop sets no application name) | §2 cost, the messages, the trap (Q3) |
| R6 | Old rows of other stores; uninstall no longer matches the old name | §3.1: every `odoosettings.apikey` row, on update and uninstall |
| R7 | T3 / T4 could fail for a real change in Odoo; "N = every staging partner" was loose | T3 runs the branch sync twice and checks the second; T4 compares around it |
| R8 | The nine address fields would be listed twice | §3.2: a new address is built by the same helper |
| R9 | The warning disappears after a failed Configure save | §3.1: both flags set on that path |
| R10 | §1 said "five places" and listed more; two sentences were unclear or wrong | §1 rewritten; §3.1's update paragraph rewritten |

Checked and right, by the review: the dead parameters; every reader of the key (views and script included); nop's
settings behaviour (lowercased names, the expression save and the delete both clear the cache); a plugin taking a
scoped service; the update running before the task scheduler and the hosted services; no ciphertext serialized
anywhere; the P13 reasoning (nop's validator also checks the email and phone formats); the tests can be written; the
T0 SQL.

## 9b. As built (2026-12-09), and the code review

Built as specified, with these differences. The reference document (§10) uses the names as built.

| Spec says | Built |
|---|---|
| `ProtectSavedApiKeyAsync` on the plugin class | `Services/OdooPlainApiKey.cs` (new, internal static): `ProtectAsync` (the update) and `DeleteRowsAsync` (the Configure save and uninstall) |
| `IsConnectionConfigured` becomes an instance method using `CanRead` | It stays static (URL, database, a key saved). Two instance methods beside it: `IsApiKeyUnreadable` and `GetConnectionProblem(settings, missingMessage)`, which every sync button, *Send*, *Refresh status*, *Test connection* and *Diagnostics* use. So every one says the key cannot be read before any call to Odoo |
| The update protects the plain key when `ApiKeyProtected` is empty | …when `ApiKeyProtected` is empty **or cannot be read** here: a readable plain key is never deleted in favour of an unreadable protected one |
| The scheduled run with an unreadable key logs one error | …only when something is waiting (an order due or a status read due), after its own "nothing to do" return, and the error says how many: "N order(s) not sent and M status read(s) not made: …". A site with nothing waiting writes nothing every 5 minutes |
| `ProtectAsync` never throws | Also when the warning itself cannot be written (the log is in the same database) |

A sub-agent that had not seen the code being written reviewed it on 2026-12-09. It found no bug. Its should-fix and nit
findings are the last four rows above, and test gaps, all taken: a whole-run branch sync test over mocks (nothing
changed → nothing saved, both skipped; one changed field → one updated; the recorded-address marker is no change; a new
address counts updated), the empty plain row, an unreadable protected value replaced by the plain one, a due order not
sent with an unreadable key, nothing logged when nothing is due, and `ReadOnOpen` with a readable, unreadable and no key.
Unit tests: 1,963 pass (35 new).

Out of scope, seen by the review: `DepartmentSyncService.cs` line 11 has a comment that cites a spec ("see spec §6"),
against the rule for source comments.

## 10. Documents, when the work closes

- Reference §7: P1, P12 and P13 closed with what was done; P28 opened if Q2 says so. §4.2 (the branch sync): the
  "changed only" rule, the unchanged line, and the P13 note on which fields belong to Odoo. §3 (the Settings row): the
  key is protected, and the unreadable-key message. §4.5 (traps): the key ring (Q3). §6: the new test classes.
- Integration guide: §3.1 version; §3.4's Settings row ("stored in plain text… P1") says it is protected.
- Next-chat starter: P1, P12 and P13 closed; the version.
- `CLAUDE.md` §3.2 Integration.Odoo row: the version and one clause.
- This spec moves to `CWPlans/Deprecated/` once the run passes.
