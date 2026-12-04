# Integration.Odoo: starter for the next chat

2026-12-04. Read this first when you pick up the Odoo work in a new chat. It lists what to read, where the work
stands and what comes next. It does not repeat the facts: each one lives in the document named. Update this file when
a piece of work closes. Retire it to `Deprecated/` when the Odoo work ends.

## 1. Read first, in this order

1. `CLAUDE.md` and `CLAUDE.local.md`. These are the working rules. Claude may not edit plugin code without permission.
   Changes are handed over as FIND / REPLACE blocks with line numbers, bottom to top. Claude owns `Tests/CW.Tests`,
   `CWPlans/` and `References/`. The user builds, restarts and commits.
2. `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`. This is the one current reference.
   - §7 holds the open items, P17–P25 being the live ones.
   - §8 is the order send as built: payload, destination kinds, `Odoo_OrderSend` states, the scheduled task,
     settings, traps.
   - §4 covers print name, branch addresses, the PO number and shipping (§4.7).
3. `CWPlans/Odoo_Integration_Guide.md`. Section 1 gives the state on one page. Sections 2 and 9 cover Odoo for
   newcomers, with SQL and PowerShell to call Odoo yourself. Section 7 has the CW business rules the send respects.
4. `CWPlans/Odoo_Open_Questions_For_Manager.md`. These are the questions still open with the manager, the client,
   the accountant and the Odoo team, each with our recommendation.
5. `CWPlans/OdooBriefs/`. These are the manager's briefs. `nopcommerce-orders-prompt_3Dec2026.md` is the current
   contract.

Finished specs and their test results are in `CWPlans/Deprecated/` (`Odoo_*`, `Exchange_PrintName_And_Odoo_Prep_Spec.md`,
`Handover/`). Read them only for the history of a decision.

## 2. Where it stands (2026-12-04)

- Plugin version: `2026_12_02_DATA_2.1`.
- Committed through `3c3e31b` (P20).
- The catalogue syncs (stores, departments, products, branches) work against the staging addon.
- The order send works on staging, through `estore_import_order` plus the scheduled task, and the status is read
  back. Test sales orders on staging: S00139–S00149.
- P20 closed on 2026-12-03: a synced product is shipped unless Odoo's `type` is `service`.

## 3. Next: P21, showing the status and recording shipments

Reference §7 P21 is not built. It covers:
- the status on the customer's order page and on the admin order page;
- a column on the admin order list;
- the courier tracking table;
- nop shipments recorded from Odoo's `deliveries` (option A, decided 2026-12-03). Until then, returns of synced
  products wait for an admin to add the shipment by hand.

How to start:
1. Read real `estore_order_status` answers for S00139–S00149 on staging. This is read-only.
2. Compare them with the stored `Odoo_OrderSend.StatusJson`.
3. Write the spec (Tier 2), with its test plan inside it.
4. Get the spec independently reviewed before it goes to Eduardo.

Other open items that may come up: P17 (no `contract_version`), P18 (kind E held), P19 (exchange-fee product), P22
(no cancel), P24 (checks on staging) and P25 (an admin's edit of the shipping total). The manager's answers may close
some of them.

## 4. Dev-site facts the last runs left in place

The local database and site are in `CLAUDE.local.md`. These facts were true on 2026-12-04. Check them before relying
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
