# Integration.Odoo: starter for the next chat

2026-12-11. Read this first when you pick up the Odoo work in a new chat. It lists what to read, where the work
stands and what comes next. It does not repeat the facts: each one lives in the document named. Update this file when
a piece of work closes. Retire it to `Deprecated/` when the Odoo work ends.

## 1. Read first, in this order

1. `CLAUDE.md` and `CLAUDE.local.md`. These are the working rules. Claude may not edit plugin code without permission.
   Changes are handed over as FIND / REPLACE blocks with line numbers, bottom to top. Claude owns `Tests/CW.Tests`,
   `CWPlans/` and `References/`. The user builds, restarts and commits.
2. `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`. This is the one current reference.
   - §7 holds the open items. The live ones are P17–P19 and P22–P28, plus what P20 leaves open (an order of services
     alone is held). P28 (the department sync saves every department) is ours to build; the rest wait on answers.
   - §8 is the order send as built: payload, destination kinds, `Odoo_OrderSend` states, the scheduled task,
     settings, traps.
   - §9 is the status shown on nop's order pages and the shipments recorded from Odoo's deliveries.
   - §4 covers print name, branch addresses, the PO number and shipping (§4.7).
   - §10 is the API key protected with Data Protection and the branch sync saving only real changes.
3. `CWPlans/Odoo_Integration_Guide.md`. Section 1 gives the state on one page. Sections 2 and 9 cover Odoo for
   newcomers, with SQL and PowerShell to call Odoo yourself. Section 7 has the CW business rules the send respects.
4. `CWPlans/Odoo_Open_Questions_For_Manager.md`. These are the questions still open with the manager, the client,
   the accountant and the Odoo team, each with our recommendation.
5. `CWPlans/OdooBriefs/`. These are the manager's briefs. `nopcommerce-orders-prompt_3Dec2026.md` is the current
   contract.

Finished specs and their test results are in `CWPlans/Deprecated/` (`Odoo_*`, `Exchange_PrintName_And_Odoo_Prep_Spec.md`,
`Handover/`). Read them only for the history of a decision.

## 2. Where it stands (2026-12-11)

- Plugin version: `2026_12_09_DATA_2.3`.
- Committed through `c75a592` (P21); P1 / P12 / P13 is the commit after it.
- The catalogue syncs (stores, departments, products, branches) work against the staging addon.
- The order send works on staging, through `estore_import_order` plus the scheduled task. Test sales orders on staging:
  S00139–S00149.
- P20 closed on 2026-12-03: a synced product is shipped unless Odoo's `type` is `service`.
- P21 closed on 2026-12-04 (reference §9): an Odoo card on the admin and customer order pages, a badge on the admin
  order lists, the courier tracking table, and one nop shipment per delivery Odoo has done (option A). The dev-site run
  passed T1–T13 (reference §9.10). T14 is Eduardo's: the card and badges for a user with *Orders › View* only.
- P1, P12 and P13 closed on 2026-12-11 (reference §10):
  - the API key is stored protected (`odoosettings.apikeyprotected`, `dp1:…`), and a key the server cannot read is
    refused everywhere with one message;
  - the branch sync saves and counts only real changes;
  - a synced branch's address belongs to Odoo (no code).

  The dev-site run passed T0–T8 (reference §10.4). T9, typing the key on Configure, is Eduardo's.

## 3. Next

Ready to build: **P28**, the department sync counting only real changes, with the missing-role repair kept apart
(reference §7 P28). It needs a spec (Tier 2) like P12's.

The rest waits mostly on answers:
- Q18–Q21 in `Odoo_Open_Questions_For_Manager.md`, added 2026-12-04:
  - Q18: option A against Q9's "show only";
  - Q19: returns of on-account orders (P26);
  - Q20: return transfers among the deliveries (P27);
  - Q21: the USD invoices on staging.
- The older open items:
  - P17: no `contract_version`;
  - P18: kind E held;
  - P19: the exchange-fee product;
  - P22: no cancel;
  - P24: checks on staging;
  - P25: an admin's edit of the shipping total.
- For the client: staging gained partner 129 "Southside" under Acme Sports Club, synced as branch 27 beside branch
  19 "Southside" (reference §10.4). Is it meant to be there?

  The manager's answers may close some of them.

When an answer turns into work:
1. If the work touches the status, read real `estore_order_status` answers on staging first (read-only).
2. Write the spec (Tier 2), with its test plan inside it.
3. Get the spec independently reviewed before it goes to Eduardo.

## 4. Dev-site facts the last runs left in place

The local database and site are in `CLAUDE.local.md`. These facts were true on 2026-12-11. Check them before relying
on them.

| What | State |
|---|---|
| *Send orders automatically* | Off. The send only happens from *Odoo › Orders* |
| *Odoo takes delivery addresses* | Unticked |
| `Odoo_StoreMapping` | Odoo store 2 is mapped to nop store 5 (Summit), together with the other mappings listed in guide §8.1 step 0 |
| Packname customer | Steve (customer 4), in branch 1, with his own packname selected |
| A kind A branch | Branch 25 *Junior Campus*: card code 27, maintained address 5123 (`Odoo.BranchAddressId`) |
| Plain orders | Only a customer **without** a packname can place one. On the dev site that is the admin, who needs a temporary `CORE_CustomerBranch` row, removed afterwards. A packname customer who clears the selector falls back to their own packname (reference §4.7) |
| Test data left on purpose | Order NOP-5057 with shipment 3013 (sent as S00149). The synced products stay shipped |
| The scheduled task *Odoo: send orders and read their status* | Enabled (switched back on during the P21 run). It reads the status of every *Sent* order on its schedule, which records shipments for new done deliveries |
| `Odoo_OrderSend` | The *Sent* rows 5046 and 5049–5057 carry `OdooStoreId` 2 (set by hand: they were sent before the column existed) |
| `Odoo_OrderShipment` and nop shipments | 5054 `WH/OUT/00148` → shipment 3015; 5055 `WH/OUT/00149` → none (an admin's hand shipment 3014 already held its item), `WH/OUT/00150` → 3016, `WH/OUT/00153` → 3017. Leave them as they are: a removed row makes the next read look at that delivery again |
| *Courier tracking addresses* | Empty |
| *Return requests for completed orders only* (nop's order settings) | On, so on-account orders offer no returns (P26) |
| The API key | Stored protected only (`odoosettings.apikeyprotected`, 180 characters); there is no `odoosettings.apikey` row. Moving the site folder or losing `App_Data/DataProtectionKeys` makes it unreadable: type it again on Configure |
| Odoo branches | Eleven: branches 17–26, and branch 27 *Southside* (`ODOO_129`, partner 129, made by the 2026-12-11 sync) |

## 5. Working habits that saved time

- The plugin's admin pages:
  - `/Admin/OdooAdmin/Configure`, which has *Run Diagnostics*;
  - `/Admin/OdooAdmin/SyncLogs`;
  - `/Admin/OdooAdmin/Orders`;
  - `/Admin/OdooAdmin/Diagnostics`, which returns JSON.
- Orders become sendable five minutes after placement (reference §8.5).
- The staging URL and API key are on *Odoo › Settings*. Never write them into a file: the repository is public.
- Each test run gets its own tracker artifact. Undo every piece of test setup afterwards and check it is undone.
- Sign-out rules are in lessons #103, #121 and P3 of `CLAUDE.local.md`. Make setting changes before you impersonate.
- SQL from Claude's shell: `(localdb)\MSSQLLocalDB` can show as stopped there while the site is using it. Connect
  through the instance's named pipe instead. Find `-sLOCALDB#…` on the running `sqlservr.exe`'s command line, then run
  `sqlcmd -S "np:\\.\pipe\LOCALDB#<id>\tsql\query" -d <catalog>` from the PowerShell tool.
