# Order send: two fixes from the dev-site run — spec

Started 2026-12-02. **Stage: exact changes written (§4), applied by script to a copy of the repository, built and
unit-tested there (§6), independently reviewed and corrected (§8); applied to the repository by Claude at Eduardo's request
(2026-12-02), byte for byte the verified copy, with the rule's test of §5.1: 1,691 tests pass in the repository; the
dev-site run (§7) passed F1-1 to F2-4 the same day, against the staging instance (sales orders S00142–S00144), and its
setup was undone; retired 2026-12-02 into the plugin reference (`Odoo_Plugin_Reference.md` §8.5) and
`PackName_Order_Shipments.md` §3.7.** CW.Core also reports 112 build warnings, all existing ones, none on the changed lines.

The dev-site run of the order send v2 (`Odoo_Order_Send_v2_Spec.md` §14, 2 December) passed T1–T14 and found two
defects. This spec fixes both. The third finding of that run (synced products are not marked as shipped, so their
plain orders have no shipping address) is left for the product-sync work.

---

## 1. Fix 1 — a packname order to a synced branch address cannot be placed (CW.Core)

**What happens.** At *Confirm*, a packname order whose packname ships to a branch address made by the Odoo branch
sync fails with "Email is not valid for Odoo Test A". `PreparePackNamesShippingInfoAsync` refuses any delivery address
without a valid e-mail (`OrderProcessingOverrideService.cs` lines 807–808). The branch sync copies the Odoo contact's
e-mail onto the address (`BranchSyncService.cs` lines 200 and 220), and the branch contacts have none. Kind A — the packname shipped to its branch's own address — is the
one order Odoo takes today, so every such order fails. An address an admin types in by hand without an e-mail fails
the same way.

**The fix.** When the chosen address has no valid e-mail, the order's copy of it takes the **ordering customer's**
e-mail (the signed-in customer, or the one being impersonated: `details.Customer`). The order is refused only when the
customer has no valid e-mail either; the message stays the same.

- **Only the order's copy changes.** The address is read for this placement only (`addressMap`, a query of its own,
  never saved back). `SavePackNameOrderDetailsAsync` inserts a copy of it for the order
  (`ICWAddressService.InsertCheckoutAddressAsync`), so the copy carries the e-mail and the branch address is unchanged.
- **Packnames sharing the address still share one copy.** The e-mail is set on the one object every packname that chose
  the address reads, so the save still inserts one copy per address (the destinations Odoo groups by stay one).
- **The same rule as the exchange return order.** `PrepareReturnOrderDetailsAsync` already gives its billing address
  the customer's e-mail when it has none (lines 278–282).
- **What the e-mail is used for.** Nothing in nop sends to a shipping address; the order's e-mails go to the billing
  address, and nop's invoice and packing slip print no e-mail. The Odoo send puts it on a destination's address
  (`BuildAddressAsync`, `email`) only for kinds other than A (kind A sends no address, `OrderSyncService.cs` line 371). For a packname delivered elsewhere, the manager's e-mail on the delivery contact is the right
  contact for the delivery.
- **Feature switches.** The code runs only for a packname order (PackName on). No other feature's data is read.

**Rejected alternative.** Give the branch contacts an e-mail in Odoo, so the sync copies one. That fixes only synced
addresses, depends on data kept in another system, and leaves a contact edited later to break ordering again.

## 2. Fix 2 — *Send* within five minutes of placement delays the order half an hour (Integration.Odoo)

**What happens.** *Send* on an order placed less than five minutes ago holds it ("placed moments ago"), and
`HoldAsync` sets its next check by the held back-off: 30 minutes. With automatic send on, the scheduled task would have
sent the order at its first run after five minutes; once held, it waits until the 30 minutes are up. In the run,
NOP-5047 was held at 18:12 and due again only at 18:42.

**The fix.** A hold that ends at a known time is checked again when it ends. The placement hold ends
`PlacementSettle` (five minutes) after the order was placed, so its next check is `CreatedOnUtc + 5 minutes`, and the
task sends the order at its first run after that. Every other hold keeps the back-off.

- **The rule** is a new `OdooOrderPayloadRules.HeldNextAttemptOnUtc(now, heldSince, endsOn)`, beside `HeldRecheck`:
  `endsOn` when it is still ahead, else `now + HeldRecheck(now − heldSince)`.
- **An old order without its number.** The placement guard also holds an order that never got its number. Its five
  minutes are long past, so it falls back to the back-off; without that it would be checked on every run.
- **The message promised a send that may never come.** "It is sent once its placement has finished" is untrue when
  automatic send is off, when the order was placed before *Send orders placed from*, or when it is unpaid on a method
  that is not on account: the scheduled task never takes it. The message now promises nothing about who sends it: "The
  order was placed moments ago; it can go once its placement has finished, five minutes after it was placed." (Naming
  who sends it would repeat the conditions of `GetDueOrderIdsAsync` in a second place; the review proposed it, and it
  was declined for that reason.)
- **Priority in a scheduled batch.** A placement-held order is taken with the held orders, after orders never tried and
  failed sends that are due (`GetDueOrderIdsAsync`). Only with 50 or more of those waiting (`ScheduledBatchSize`) does
  it wait one run more.

## 3. What does not change

- No resource, setting, table or migration: **neither `plugin.json` version moves**, and no plugin update is needed.
  A rebuild and restart apply both fixes.
- No view or script: the bundle cache needs no emptying.
- No nop code and no copied nop method body (`CLAUDE.md` §10.3): `PreparePackNamesShippingInfoAsync` is CW's own.

## 4. The exact changes

**Labels.** **REPLACE `name`** — the FIND is a whole member, with its doc comment, and the REPLACE WITH is its new
text. **REPLACE** — a FIND / REPLACE WITH pair of whole lines. Every FIND gives the lines it sits at, counted in the
file as it stands when the change is reached; the blocks of one file are listed bottom to top.

| # | File | Label | Depends on |
|---|---|---|---|
| 1 | `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs` | REPLACE | nothing |
| 2 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderPayload.cs` | REPLACE `HeldRecheck` (it stays; the new rule is added after it) | nothing |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs` | 3a REPLACE, 3b REPLACE `HoldAsync` | 2 (3a and 3b call the rule; they compile only with it) |

### Change 1 — `Plugins/Nop.Plugin.CW.Core/Services/Orders/OrderProcessingOverrideService.cs`

**1a. REPLACE** — in `PreparePackNamesShippingInfoAsync`. The two lines become ten.

**FIND (lines 807–808)**

```csharp
            if (!CommonHelper.IsValidEmail(shippingAddress.Email))
                throw new NopException($"Email is not valid for {packName.Name}");
```

**REPLACE WITH (10 lines)**

```csharp
            //A delivery address with no valid e-mail of its own (a branch address the Odoo branch sync made from a contact
            //with none, one typed in by hand) goes on the order with the ordering customer's. Only this placement's read of
            //the address takes it: the order is given its own copy (SavePackNameOrderDetailsAsync); the address is unchanged.
            if (!CommonHelper.IsValidEmail(shippingAddress.Email))
            {
                if (!CommonHelper.IsValidEmail(details.Customer.Email))
                    throw new NopException($"Email is not valid for {packName.Name}");

                shippingAddress.Email = details.Customer.Email;
            }
```

### Change 2 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderPayload.cs`

**2a. REPLACE `HeldRecheck`** — `HeldRecheck` is unchanged; `HeldNextAttemptOnUtc` is added after it. Two members in
the block, so the file gains one.

**FIND (lines 202–208)**

```csharp
    /// <summary>
    /// How long a held order waits before the scheduled task checks it again: every 30 minutes on its first day, every
    /// six hours after that, so orders that stay held cost little.
    /// </summary>
    /// <param name="heldFor">How long the order has had its send row</param>
    public static TimeSpan HeldRecheck(TimeSpan heldFor) =>
        heldFor < TimeSpan.FromDays(1) ? TimeSpan.FromMinutes(30) : TimeSpan.FromHours(6);
```

**REPLACE WITH (18 lines)**

```csharp
    /// <summary>
    /// How long a held order waits before the scheduled task checks it again: every 30 minutes on its first day, every
    /// six hours after that, so orders that stay held cost little.
    /// </summary>
    /// <param name="heldFor">How long the order has had its send row</param>
    public static TimeSpan HeldRecheck(TimeSpan heldFor) =>
        heldFor < TimeSpan.FromDays(1) ? TimeSpan.FromMinutes(30) : TimeSpan.FromHours(6);

    /// <summary>
    /// When the scheduled task checks a held order again. A hold that ends at a known time (an order's placement,
    /// <see cref="PlacementSettle"/> after it was placed) is checked again when it ends; any other hold, or one whose
    /// end has already passed, waits <see cref="HeldRecheck"/>.
    /// </summary>
    /// <param name="nowUtc">When the order is held</param>
    /// <param name="heldSinceUtc">When the order got its send row</param>
    /// <param name="endsOnUtc">When the hold ends, for a hold that ends at a known time; null for any other</param>
    public static DateTime HeldNextAttemptOnUtc(DateTime nowUtc, DateTime heldSinceUtc, DateTime? endsOnUtc) =>
        endsOnUtc is DateTime endsOn && endsOn > nowUtc ? endsOn : nowUtc.Add(HeldRecheck(nowUtc - heldSinceUtc));
```

### Change 3 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`

**3a. REPLACE** — in `SendOrderAsync`, the placement guard. Seven lines become eight.

**FIND (lines 746–752)**

```csharp
        // nop writes an order in steps with no transaction: its number, lines, snapshots and approval hold come after
        // the order row. An order caught part-way would go without them, and Odoo would then keep it as it was.
        if (!OdooOrderPayloadRules.IsPlacementDone(order.CustomOrderNumber, order.CreatedOnUtc, DateTime.UtcNow))
        {
            await HoldAsync(run, logEventId, order, send, "The order was placed moments ago; it is sent once its placement has finished.");
            return SyncOutcome.Skipped;
        }
```

**REPLACE WITH (8 lines)**

```csharp
        // nop writes an order in steps with no transaction: its number, lines, snapshots and approval hold come after
        // the order row. An order caught part-way would go without them, and Odoo would then keep it as it was.
        if (!OdooOrderPayloadRules.IsPlacementDone(order.CustomOrderNumber, order.CreatedOnUtc, DateTime.UtcNow))
        {
            await HoldAsync(run, logEventId, order, send, "The order was placed moments ago; it can go once its placement has finished, five minutes after it was placed.",
                order.CreatedOnUtc + OdooOrderPayloadRules.PlacementSettle);
            return SyncOutcome.Skipped;
        }
```

**3b. REPLACE `HoldAsync`** — the member, with its doc comment. Eighteen lines become nineteen.

**FIND (lines 689–706)**

```csharp
    /// <summary>
    /// Holds an order with its reason, to be checked again later (sooner while the hold is new). A scheduled run logs
    /// the reason only when it is new, so an order that stays held does not fill the log; a send from the Orders page
    /// always says why.
    /// </summary>
    protected async Task HoldAsync(SendRun run, int logEventId, Order order, OdooOrderSend send, string reason)
    {
        var known = send.State == OdooOrderSendState.Held && send.Message == reason;
        var now = DateTime.UtcNow;

        send.State = OdooOrderSendState.Held;
        send.Message = reason;
        send.NextAttemptOnUtc = now.Add(OdooOrderPayloadRules.HeldRecheck(now - send.CreatedOnUtc));
        await SaveSendAsync(send);

        if (!known || !run.Scheduled)
            await _odooLog.WarningAsync($"Order {order.CustomOrderNumber} held: {reason}", logEventId, entityType: "Order", nopEntityId: order.Id);
    }
```

**REPLACE WITH (19 lines)**

```csharp
    /// <summary>
    /// Holds an order with its reason, to be checked again later: when the hold ends, for a hold that ends at a known
    /// time, else on the held back-off (sooner while the hold is new). A scheduled run logs the reason only when it is
    /// new, so an order that stays held does not fill the log; a send from the Orders page always says why.
    /// </summary>
    /// <param name="endsOnUtc">When the hold ends, for a hold that ends at a known time; null for any other</param>
    protected async Task HoldAsync(SendRun run, int logEventId, Order order, OdooOrderSend send, string reason, DateTime? endsOnUtc = null)
    {
        var known = send.State == OdooOrderSendState.Held && send.Message == reason;
        var now = DateTime.UtcNow;

        send.State = OdooOrderSendState.Held;
        send.Message = reason;
        send.NextAttemptOnUtc = OdooOrderPayloadRules.HeldNextAttemptOnUtc(now, send.CreatedOnUtc, endsOnUtc);
        await SaveSendAsync(send);

        if (!known || !run.Scheduled)
            await _odooLog.WarningAsync($"Order {order.CustomOrderNumber} held: {reason}", logEventId, entityType: "Order", nopEntityId: order.Id);
    }
```

The other four callers of `HoldAsync` pass no end, so they keep the back-off.

## 5. Unit tests (Claude's)

| File | Cases | What they pin | State today |
|---|---|---|---|
| `Tests/CW.Tests/Core/Services/Orders/PackNameDeliveryAddressEmailTests.cs` (new) | 5 | Through `PreparePackNamesShippingInfoAsync` itself: an address with no e-mail, or an invalid one, goes with the ordering customer's, and the address is never written back (`UpdateAsync` never called); two packnames sharing that address share one object, so the order still inserts one copy; an address with its own e-mail keeps it; no e-mail on either refuses the order with today's message | In the repository. Three fail until change 1 is applied (they reproduce the defect); the own-e-mail and refusal cases pass |
| `Tests/CW.Tests/Integration.Odoo/OrderSyncServiceTests.cs` (3 added; the setup now gives `GetDueOrderIdsAsync` the test order) | 3 | An order held for its placement is next checked at placement + 5 minutes; through `GetDueOrderIdsAsync`, the query the scheduled run sends from, it is not due a minute before that and is due a second after; an old order without its number gets the 30-minute back-off | In the repository. Two fail until changes 2–3 are applied; the back-off case passes |
| `Tests/CW.Tests/Integration.Odoo/OdooOrderPayloadRulesTests.cs` (1 added) | 1 | `HeldNextAttemptOnUtc`: the end when still ahead; the back-off when there is no end or it has passed; six hours for a day-old send | **Added once changes 2–3 are applied**: it calls the new rule, so the project does not compile without it. Given in §5.1 |

The existing `An_order_placed_moments_ago_or_without_its_number_waits` still checks "placed moments ago", which the new
message keeps.

### 5.1 The rule's test, added after change 2

Added by Claude to `OdooOrderPayloadRulesTests.cs`, after `A_held_order_is_checked_every_30_minutes_on_its_first_day_then_every_6_hours`:

```csharp
    [Test]
    public void A_hold_with_a_known_end_is_checked_again_when_it_ends_and_any_other_on_the_back_off()
    {
        var placedOn = Now.AddMinutes(-1);
        var endsOn = placedOn + OdooOrderPayloadRules.PlacementSettle;

        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, endsOn).Should().Be(endsOn);
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, null).Should().Be(Now.AddMinutes(30));
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, Now.AddHours(-1)).Should().Be(Now.AddMinutes(30));
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now.AddDays(-2), null).Should().Be(Now.AddHours(6));
    }
```

## 6. Checks

Run on a copy of the repository (the working tree, legacy folders and build output left out), 2 December 2026.

1. **The spec against the code.** A script applied every block of §4 to the copy at the line numbers given, refusing
   any FIND that did not match those lines exactly and any REPLACE WITH whose line count differs from its heading.
   Every block matched and applied (4 blocks).
2. **Build.** `Nop.Plugin.CW.Core` and `Nop.Plugin.Integration.Odoo`: 0 warnings, 0 errors each. Build CW.Core first
   when building the plugins one by one: Integration.Odoo compiles against CW.Core's built DLL (`CLAUDE.md` §10.2
   Pattern C); `NopCommerce.sln` already orders them. No view changes, so nothing compiles at run time that the build
   did not.
3. **Registration and cycles.** No constructor changes and no new service: nothing to register.
4. **Unit tests**, with §5.1 added: `dotnet test Tests/CW.Tests`, **1,691 passed, 0 failed** (1,682 before, plus 5 + 3 + 1). In the repository today, without the changes: 1,690 run, the five that reproduce the defects fail (§5).
5. **Independent review** (§8).

## 7. Dev-site test plan

After the rebuild and restart. Run in one site, no restart in between. **Side effects:** one packname order and two
plain orders on the dev site, and **three sales orders on staging** (F1-3, F2-2, F2-3); the setup is undone
afterwards (F1-4, F2-4). The refusal when the customer has no valid e-mail either is unit-tested only: nop does not let
an admin save a customer with an invalid e-mail.

**An eligible plain order** (F2) is one the send takes: paid, or on a method listed under *On-account payment methods*;
shipped to its branch's maintained address (kind A); its products linked to an Odoo variant and marked as shipped (the
v2 run's third finding: synced products are not, so one is marked by hand and put back afterwards).

| # | Step | Expected |
|---|---|---|
| F1-1 | Setup as in the v2 run: a packname list in a branch the Odoo sync made (branch 25), a packname in it, the Odoo store mapping to the dev store. The branch's synced address (5123 in the v2 run) has **no e-mail**; check it in SQL | `Address.Email` is NULL |
| F1-2 | Impersonate a manager with that packname; order for it, choose the branch's address at checkout; *Confirm* | The order is placed. Its shipping address (`CORE_PN_OrderShipping.ShippingAddressId` → `Address`) carries the manager's e-mail; address 5123 still has none |
| F1-3 | *Odoo › Orders*: *Send* it, more than five minutes after placement | *Sent*, kind A; staging has one sales order for it |
| F1-4 | Undo: deactivate the list and the packname, the store mapping back | — |
| F2-1 | *Send orders automatically* on with *Send orders placed from* **left empty** (the save sets it to now, so no older dev order goes to staging); place an eligible plain order; *Send* it at once from *Odoo › Orders* | *Held*: "placed moments ago; it can go once its placement has finished, five minutes after it was placed". `Odoo_OrderSend.NextAttemptOnUtc` = the order's `CreatedOnUtc` + 5 minutes, not + 30 |
| F2-2 | Wait for the task's first run after those five minutes (at most ten minutes) | The order is *Sent*; Sync Log "Order Send (scheduled)" |
| F2-3 | *Send orders automatically* off; place another eligible order; *Send* it at once, then again after five minutes | First *Held* with the same message; the second *Send* sends it |
| F2-4 | Undo: automatic send off, *Send orders placed from* back to empty, the product's shipping back | — |

## 8. Independent review

Reviewed 2026-12-02 by a sub-agent that did not see the spec written, against the repository and the copy with the
changes applied. It confirmed: every FIND matches at its lines, the line counts and block order are right, no using,
resource or version is missing; fix 1 never writes the address back (`addressMap` is a plain query, and the save
copies values into a new `Address`), shared addresses still give one copy (the save de-duplicates by the unchanged
`Id`), `details.Customer` is the signed-in or impersonated customer and is set before this step, and no other gate
refuses an address without an e-mail; fix 2's order is taken by the first scheduled run after placement + 5 minutes,
and the other `HoldAsync` callers are unaffected.

| # | Finding | What became of it |
|---|---|---|
| 1 | The new "the scheduled task sends it" message is untrue when the order was placed before *Send orders placed from*, or is unpaid on a method not on account | **Changed**: the message names no sender (§2, change 3a). The reviewer proposed repeating the task's conditions to choose the text; declined, since it copies `GetDueOrderIdsAsync`'s rules into a second place |
| 2 | §7: a *placed from* date earlier than now sends older dev orders to staging; F2 also makes sales orders; "eligible" was undefined | **Changed**: F2-1 leaves the date empty, the side effects list three sales orders, eligibility is spelt out |
| 3 | The core test's "address unchanged" assertion held whatever the service did | **Changed**: it now checks that `UpdateAsync` is never called, and a two-packname case checks the one shared object |
| 4 | The scheduled half of fix 2 was untested | **Changed**: a test drives `GetDueOrderIdsAsync` a minute before and a second after placement + 5 minutes |
| 5 | §5 said three core tests fail today; two did | Corrected (with the new test, three of five) |
| 6 | "Five other callers" of `HoldAsync`; there are four | Corrected |
| 7 | §1 said the branch sync writes no e-mail; it copies the contact's, and the contacts have none | Corrected in §1, the change-1 comment and the rejected alternative |
| 8 | The change-1 comment said the address "keeps none", wrong for an invalid e-mail | Changed to "the address is unchanged" |
| 9 | A placement-held order is taken with the held orders, behind new and failed ones | Noted in §2 |
