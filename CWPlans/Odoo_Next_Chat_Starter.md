# Integration.Odoo: starter for the next chat

2026-12-22. Read this first when you pick up the Odoo work in a new chat. It lists what to read, where the work
stands and what comes next. It does not repeat the facts: each one lives in the document named. Update this file when
a piece of work closes. Retire it to `Deprecated/` when the Odoo work ends.

## 1. Read first, in this order

1. `CLAUDE.md` and `CLAUDE.local.md`. These are the working rules. Claude may not edit plugin code without permission.
   Changes are handed over as FIND / REPLACE blocks with line numbers, bottom to top. Claude owns `Tests/CW.Tests`,
   `CWPlans/` and `References/`. The user builds, restarts and commits.
2. `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`. This is the one current reference.
   - §7 holds the open items. The live ones are P17, P19, P22–P25, P27, P30, P31 and P33. P30–P33 came from the answers of
     2026-12-14.
   - §8 is the order send as built: payload, destination kinds, `Odoo_OrderSend` states, the scheduled task,
     settings, traps.
   - §9 is the status shown on nop's order pages and the shipments recorded from Odoo's deliveries.
   - §4 covers print name, branch addresses, the PO number and shipping (§4.7).
   - §10 is the API key protected with Data Protection and the branch sync saving only real changes.
   - §11 is the department sync saving only real changes, and shipments shipped first and delivered later.
3. `CWPlans/Odoo_Integration_Guide.md`. Section 1 gives the state on one page. Sections 2 and 9 cover Odoo for
   newcomers, with SQL and PowerShell to call Odoo yourself. Section 7 has the CW business rules the send respects.
4. `CWPlans/Odoo_Open_Questions_For_Manager.md`. These are the questions still open with the manager, the client,
   the accountant and the Odoo team, each with our recommendation.
5. `CWPlans/OdooBriefs/`. These are the manager's briefs. `nopcommerce-orders-prompt_3Dec2026.md` is the current
   contract.

Finished specs and their test results are in `CWPlans/Deprecated/` (`Odoo_*`, `Exchange_PrintName_And_Odoo_Prep_Spec.md`,
`Handover/`). Read them only for the history of a decision.

## 2. Where it stands (2026-12-22)

- Plugin version: `2026_12_22_DATA_2.5`.
- Committed: P28 / P29 in `a242308`, then P18 (2026-12-22).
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
- P28 and P29 closed on 2026-12-21 (reference §11):
  - the department sync saves and counts only real changes;
  - a shipment recorded from Odoo is shipped first, and the scheduled task marks it delivered 3 days after Odoo shipped
    it (*Mark delivered after (days)*);
  - the token `%Shipment.TrackingLinks%` shows the con notes in the "Shipped" e-mail. **Go-live step:** add it to the
    template on each site (reference §11.5).

  The dev-site run passed T0–T13 (reference §11.6).

## 3. Next

P18 closed on 2026-12-22: in a store linked to Odoo, an order without a packname goes only to the customer's branch
(`PackName_Order_Shipments.md` §9.0b), and the hold of kind E stays as a safety net. Everything left needs an answer
first. The manager answered most questions on 2026-12-14,
and the Odoo team's ten questions in a second message the same day: see the last two sections of
`Odoo_Open_Questions_For_Manager.md` for what each settled and what is still open. Two research tasks came from the
second message, Odoo 20's standard order cancel (P22) and its returns (P31). The research is done:
`CWPlans/Odoo_Cancel_And_Returns_Research.md`, with 11 questions for the Odoo team. P22, P27 and P31 in the reference do
not carry its results yet.

The rest waits mostly on answers:
- P33: the name and format of Odoo's delivered date (proposed `date_delivered`).
- P27: the direction of a transfer (`picking_type_code`), before returns go into Odoo.
- P30: the name of the field Odoo adds for the order-level PO number. The number itself is on the nop order since
  2026-12-22 (CW.Core, `Order_Approval_Analysis.md` §14); `IOrderPONumberService.GetOrderPONumberAsync` reads it.
- The older open items:
  - P17: no `contract_version`;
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

The local database and site are in `CLAUDE.local.md`. These facts were true on 2026-12-21. Check them before relying
on them.

| What | State |
|---|---|
| *Send orders automatically* | Off. The send only happens from *Odoo › Orders* |
| *Odoo takes delivery addresses* | Unticked |
| `Odoo_StoreMapping` | Odoo store 2 is mapped to nop store 5 (Summit), together with the other mappings listed in guide §8.1 step 0 |
| Packname customer | Steve (customer 4), in branch 1, with his own packname selected |
| A kind A branch | Branch 25 *Junior Campus*: card code 27, maintained address 5123 (`Odoo.BranchAddressId`) |
| Plain orders | In a linked store, only a customer **without** a packname who is in a synced branch can place one, and it goes to that branch (P18). On the dev site that is the admin, who needs a temporary `CORE_CustomerBranch` row, removed afterwards. A packname customer who clears the selector falls back to their own packname (reference §4.7) |
| Test data left on purpose | Order NOP-5057 with shipment 3013 (sent as S00149). The synced products stay shipped |
| The scheduled task *Odoo: send orders and read their status* | Enabled (switched back on during the P21 run). It reads the status of every *Sent* order on its schedule, which records shipments for new done deliveries |
| `Odoo_OrderSend` | The *Sent* rows 5046 and 5049–5057 carry `OdooStoreId` 2 (set by hand: they were sent before the column existed) |
| `Odoo_OrderShipment` and nop shipments | 5054 `WH/OUT/00148` → shipment 4019; 5055 `WH/OUT/00149` → none (an admin's hand shipment 3014 already held its item), `WH/OUT/00150` → 4016, `WH/OUT/00153` → 4017 (recorded again on 2026-12-21; both orders *Delivered*). Leave them as they are: a removed row makes the next read look at that delivery again |
| *Courier tracking addresses* | Empty |
| *Mark delivered after (days)* | 3 |
| A hand shipment | 4020 on NOP-5047, shipped and never delivered on purpose: the delivered step must leave it alone |
| The "Shipped" template (*ShipmentSent.CustomerNotification*) | Carries `Tracking: %Shipment.TrackingLinks%` |
| E-mails | Queued only; this site has never sent one |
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
