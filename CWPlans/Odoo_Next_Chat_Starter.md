# Integration.Odoo: starter for the next chat

2027-01-02. Read this first when you pick up the Odoo work in a new chat. It lists what to read, where the work
stands and what comes next. It does not repeat the facts: each one lives in the document named. Update this file when
a piece of work closes. Retire it to `Deprecated/` when the Odoo work ends.

## 1. Read first, in this order

1. `CLAUDE.md` and `CLAUDE.local.md`. These are the working rules. Claude may not edit plugin code without permission.
   Changes are handed over as FIND / REPLACE blocks with line numbers, bottom to top. Claude owns `Tests/CW.Tests`,
   `CWPlans/` and `References/`. The user builds, restarts and commits.
2. `Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md`. This is the one current reference.
   - §7 holds the open items. The live ones are P14 (its checks on the new staging), P17, P19, P22–P24, P27, P30, P31
     and P33.
   - §8 is the order send as built: payload, destination kinds, `Odoo_OrderSend` states, the scheduled task,
     settings, traps.
   - §9 is the status shown on nop's order pages and the shipments recorded from Odoo's deliveries.
   - §4 covers print name, branch addresses, the PO number and shipping (§4.7).
   - §10 is the API key protected with Data Protection and the branch sync saving only real changes.
   - §11 is the department sync saving only real changes, and shipments shipped first and delivered later.
   - §12 is GST on synced products, with the set-up each site needs before its first sync (§12.3).
   - §13 is what makes a synced product complete: every variant, its category, its main image and its web address.
   - §14 is the variants' own pictures: the rules, how the sync knows the main picture, the limits.
   - §15 is the variants archived in Odoo, which nop no longer sells: the rule, options that change in Odoo, the limits.
   - §16 is the category of a synced product: moved, renamed or taken away in Odoo.
   - §17 is the products whose departments nop cannot give.
   - §18 is the contacts without a name in the branch sync.
3. `CWPlans/Odoo_Integration_Guide.md`. Section 1 gives the state on one page. Sections 2 and 9 cover Odoo for
   newcomers, with SQL and PowerShell to call Odoo yourself. Section 7 has the CW business rules the send respects.
4. `CWPlans/Odoo_Open_Questions_For_Manager.md`. These are the questions still open with the manager, the client,
   the accountant and the Odoo team, each with our recommendation.
5. `CWPlans/OdooBriefs/`. These are the manager's briefs. `nopcommerce-orders-prompt_3Dec2026.md` is the current
   contract.

Finished specs and their test results are in `CWPlans/Deprecated/` (`Odoo_*`, `Exchange_PrintName_And_Odoo_Prep_Spec.md`,
`Handover/`). Read them only for the history of a decision.

## 2. Where it stands (2027-01-02)

- Plugin version: `2026_12_23_DATA_2.6`.
- **The staging instance has expired** (a staging lasts one month). The manager is getting a new one.
- The catalogue syncs (stores, departments, products, branches) worked against the old staging's addon.
- The order send worked there too, through `estore_import_order` plus the scheduled task (S00139–S00149).
- P14 built on 2026-12-23 (reference §12): the product sync converts Odoo's prices to nop's *Prices include tax* and sets the
  product's tax category. The dev-site run passed T0–T11 against a stand-in for Odoo (reference §12.6).
- P34 and P35 closed on 2026-12-24 (reference §13): every variant is read, however many, and a category, main image or web
  address that could not be saved is tried again at the next sync. T0–T7 passed against the stand-in (reference §13.5).
- P37 closed on 2026-12-28 (reference §14): the shop shows each colour's own picture, one gallery picture for each different
  image. T0–T9 passed against the stand-in (reference §14.6).
- P36 closed on 2026-12-28 (reference §15, CW.Core `2026_12_28_DATA_0.12`): a variant archived in Odoo can no longer be ordered,
  and its combination stays for past orders and returns. Ten of eleven steps passed against the stand-in; the subsidy catalogue
  was not tested, because no subsidy has a synced product (reference §15.5).
- P38 closed on 2026-12-29 (reference §16): a product moved to another category in Odoo leaves the old one, and the categories an
  admin added stay. T0–T8 passed against the stand-in (reference §16.5).
- O10 closed on 2026-12-30 (reference §17): a product with departments in Odoo is hidden, never opened to everyone, when nop cannot give it any.
  T0–T9 passed against the stand-in (reference §17.3).
- P40 closed on 2026-12-30 (reference §11.7): an archived department does not switch off an active one of the same name. T0–T5 passed against the stand-in.
- P41 closed on 2027-01-02 (reference §18): a delivery address without a name in Odoo becomes a branch named after its company and city, and one contact
  that cannot be read no longer stops the others. T0–T6 passed against the stand-in (reference §18.3). It came from an error on a client site, where the cause is not confirmed yet.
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

**Next (2027-01-02):** nothing is in progress. The Odoo work waits for the new staging and for the answers below. P39, the
unused code, O10, the refused departments, and P40, departments with the same name, closed on 2026-12-30, and P41, contacts without a name, on 2027-01-02. The country and state lists that could fail once after the cache is emptied are fixed (CW.Core, closed
2026-12-29, `CLAUDE.md` §13.4). The manager's two requests are done: "Allowance" instead of "Subsidy" per
store closed on 2026-12-29 (`subsidy-system.md` §16), and a tier price for one store is nop's own (§2.3.1).

**When the new staging is ready:**
1. The addon `cityweb_estore` must be 20.0.4.0.0 or later. Type the address, database name and a new API key on
   *Odoo › Settings*.
2. *Run Diagnostics*. `account.tax` must be allowed.
3. **Before any sync, compare the Odoo record ids with nop's** (`Odoo_StoreMapping`, `ODOO_{id}` on products and variants,
   card codes on branches). nop finds records by id, so on a different database the same id can be another record.
4. Choose the rate that matches its tax (nop's category "GST (Odoo staging)" is at 15%; an AUD database should have 10%).
5. P14's checks (reference §7): one product sync, then one plain and one packname order, compared with Odoo's totals. The
   same sync confirms the page-by-page read of variants (P34) and the variants' pictures (P37): run the query of reference
   §14.5 and look at a product with two colours.
6. P36's check: archive one variant in Odoo, sync, check that the shop refuses it, restore it and sync. The first sync with this
   version syncs every product once.
7. P38's check: move one product to another category, rename one category, and sync after each (reference §16).
8. O10's check: archive the only department of a test product, change the product, sync, and check that it keeps its department and gets no warning
   (reference §17).
9. P40's look: does a store have two departments with one name, and does Odoo let you create one? If so, ask the Odoo team which one an order's department name means.
10. The note on a sales order from a store set to "Allowance": it must say "Allowance paid …" (`subsidy-system.md` §16).

P18 closed on 2026-12-22: in a store linked to Odoo, an order without a packname goes only to the customer's branch
(`PackName_Order_Shipments.md` §9.0b), and the hold of kind E stays as a safety net. The manager answered most
questions on 2026-12-14,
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
  - P24: checks on staging.
- For the client: staging gained partner 129 "Southside" under Acme Sports Club, synced as branch 27 beside branch
  19 "Southside" (reference §10.4). Is it meant to be there?

  The manager's answers may close some of them.

**Waiting for Eduardo:**
- The client site whose branch sync ended in an error (P41): look at that company's delivery addresses in Odoo, archived ones too, for one without a name. Or deploy the fix
  there and run the branch sync: the log then says what is wrong.
- T9 of the API key run (type the key on Configure) and T14 of the status run (a user with *Orders › View* only).
- `CWPlans/TestData/OdooStatus/` can be deleted: the tests have their own copy in `Tests/CW.Tests/Integration.Odoo/Fixtures/OdooStatus/`.
- Review lessons #37–#40 of `tasks/lessons.md` for promotion to `CLAUDE.md`.
- Ask the manager for each store's exact addresses, with and without `www`, for *Hosts* (`subsidy-system.md` §16).
- Ask the Odoo team whether an order from a customer of a child branch is accepted (P32), and the 11 questions about cancels and returns.

**Can be done without waiting, not decided:** put the results of `Odoo_Cancel_And_Returns_Research.md` into P22, P27 and P31; list the
customers of the linked stores who have no branch or no packname (read-only query).

When an answer turns into work:
1. If the work touches the status, read real `estore_order_status` answers on staging first (read-only).
2. Write the spec (Tier 2), with its test plan inside it.
3. Get the spec independently reviewed before it goes to Eduardo.

## 4. Dev-site facts the last runs left in place

The local database and site are in `CLAUDE.local.md`. These facts were true on 2026-12-29 (the test branches: 2027-01-02). Check them before relying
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
| Tax | Category 6 "GST (Odoo staging)" at a fixed 15%, chosen on *Odoo › Settings*. *Prices include tax* on. The default tax address (7227) has only a postcode. The eight synced products have their prices with the 15% |
| Test products of the P34 and P37 runs | Products 1056 "Test Many Variants" (231 variants, four colours with a picture) and 1057 "Test Svg Image", categories 19 "Test workwear" and 20 "Phones", and 21 "Test coats" and 22 "Test phones again" of the P38 run: all unpublished. Their `Odoo.Category` records are 20 (Phones) and 19 (Test workwear) since the P39 run. The real Odoo does not know them. Since the P36 run, 1056 also has an option "Fit" and 231 more combinations, and 1057 a tier price of $40.00 for store 1 |
| *Ignore ACL rules* (*Catalog settings*) | **On**, so the shop hides no restricted product from anybody. Switch it off to see what a customer sees |
| Returns 4013 and 4014 | On order 5057, both rejected (the P36 run). Their units can be returned again |
| Pictures of the synced products | Acme Club Polo, Acme Cap and Summit Staff Polo have two gallery pictures each, one per colour; the other five have one. The 47 pictures saved before 2026-12-28 are still in the database, unused |
| Orders 6084 and 6085 | *Refused* by the stand-in, on purpose. They are in store 1, which is not linked to Odoo, so they cannot be sent |
| *Courier tracking addresses* | Empty |
| *Mark delivered after (days)* | 3 |
| A hand shipment | 4020 on NOP-5047, shipped and never delivered on purpose: the delivered step must leave it alone |
| The "Shipped" template (*ShipmentSent.CustomerNotification*) | Carries `Tracking: %Shipment.TrackingLinks%` |
| E-mails | Queued only; this site has never sent one |
| *Return requests for completed orders only* (nop's order settings) | On, so on-account orders offer no returns (P26) |
| The API key | Stored protected only (`odoosettings.apikeyprotected`, 180 characters); there is no `odoosettings.apikey` row. Moving the site folder or losing `App_Data/DataProtectionKeys` makes it unreadable: type it again on Configure |
| Odoo branches | Eleven: branches 17–26, and branch 27 *Southside* (`ODOO_129`, partner 129, made by the 2026-12-11 sync). Also three **inactive** test branches of the P41 run in store 4, 1027–1029 (Odoo 9500–9502), each with its address and a packname list; the real Odoo does not know them |

## 5. Working habits that saved time

- The plugin's admin pages:
  - `/Admin/OdooAdmin/Configure`, which has *Run Diagnostics*;
  - `/Admin/OdooAdmin/SyncLogs`;
  - `/Admin/OdooAdmin/Orders`;
  - `/Admin/OdooAdmin/Diagnostics`, which returns JSON.
- **The stand-in for Odoo**, while there is no staging: `CWPlans/TestData/OdooStandIn/`, only on Eduardo's machine (gitignored). `server.ps1` answers on
  `http://localhost:5098`, sends only the fields asked for and refuses unknown ones. It leaves archived departments out of a product's list, as Odoo does. Since P41 it also answers for contacts: company 9500 and its addresses 9501 and 9502 (without a name). Link the company to a store with `s3 partner_link_ids=[9500]`; `c9500 drop=true` drops the connection when its addresses are read. `change.pl` changes a product, variant, store, department or contact (`d19 active=false`). It cannot add a record: edit `data.json` for that. A POST to
  `/quit` stops it. During a run, switch off the task *Odoo: send orders and read their status*, and put the Odoo address back at the end.
- Orders become sendable five minutes after placement (reference §8.5).
- The staging URL and API key are on *Odoo › Settings*. Never write them into a file: the repository is public.
- Each test run gets its own tracker artifact. Undo every piece of test setup afterwards and check it is undone.
- Sign-out rules are in lessons #103, #121 and P3 of `CLAUDE.local.md`. Make setting changes before you impersonate.
- SQL from Claude's shell: `(localdb)\MSSQLLocalDB` can show as stopped there while the site is using it. Connect
  through the instance's named pipe instead. Find `-sLOCALDB#…` on the running `sqlservr.exe`'s command line, then run
  `sqlcmd -S "np:\\.\pipe\LOCALDB#<id>\tsql\query" -d <catalog>` from the PowerShell tool.
