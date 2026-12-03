# Order send: the 3 December brief — spec

Started 2026-12-02. **Stage: retired 2026-12-02.** Exact changes written (§5), applied by script to a copy of the
repository, built and unit-tested there (§7), independently reviewed and corrected (§9); applied to the repository by
Claude at Eduardo's request, byte for byte the verified copy, with the §6.1 tests (1,700 tests pass). Dev-site run §8
against the staging instance: T1–T8 pass (sales orders S00145–S00148). Folded into
`Plugins/Nop.Plugin.Integration.Odoo/References/Odoo_Plugin_Reference.md` (§6, §7 P17 and P25, §8.2, §8.6, §8.7) and
`CWPlans/Odoo_Integration_Guide.md` (§6, §8.1).**

The Odoo side sent a new order brief (`CWPlans/OdooBriefs/nopcommerce-orders-prompt_3Dec2026.md`) with the manager's
notes on it. The order send built on 2 December (`Odoo_Plugin_Reference.md` §8) already sends most of it. Three things
change, and checking the second one found a defect in today's send (§2.2). Integration.Odoo only; CW.Core does not
change.

---

## 1. The contract version gate becomes a setting

**What happens today.** An order whose every destination is the branch itself (kind A) goes at once. Any other order
(kinds B, C, D, and P, a pickup) goes only when Odoo's status answer reports `contract_version` 2 or later
(`OrderSyncService.SendOrderAsync`, lines 774–775 and 792–797). Staging runs `cityweb_estore` 20.0.4.0.1, which takes
destinations (the Odoo side: from 20.0.4.0.0, P10; the brief said 20.0.3.0.0), but reports no `contract_version`, and the manager's notes say no answer
carries it yet. So every packname order to a packname's own address is held (open item P17).

**The fix.** A new setting on *Odoo › Settings*, *Orders to Odoo* card: **Odoo takes delivery addresses**
(`OdooSettings.OdooTakesDestinations`), off until saved.

- **Ticked:** orders to other destinations go too (kinds B, C and D, and a plain pickup), and Odoo is not asked its contract version. A packname pickup and a plain order to the customer's own address (kind E) still wait, as today. Orders already held go at their next check (within six hours) or at once with *Send* on the Orders page.
- **Unticked:** as today. nop asks Odoo once per run; an order to any destination other than the branch itself waits
  until Odoo reports version 2. The hold message and the sync log now name the setting.
- **The rule** is a new `OdooOrderPayloadRules.TakesDestinations(adminSaysSo, contractVersion)`: true when the setting
  is ticked or Odoo reports version 2 or later.
- **Diagnostics** says which of the three it is: Odoo reports version 2; it does not but the setting is ticked; it does
  not and the setting is unticked (with what to tick).

**Why a setting and not a fixed answer.** The brief says an older addon ignores destinations and ships
every order to its branch. Sending them to such an Odoo would ship a packname's goods to the wrong place with no error,
so the admin says when the addon is new enough. When Odoo starts reporting the version, the setting no longer matters.

**Rejected alternative.** Read the addon's installed version from `ir.module.module`. The API user (group *eStore /
Integration*) cannot read that model, and the brief offers no method for it.

## 2. A destination is a delivery address and a shipping method

### 2.1 The grouping

**What happens today.** A packname order's destinations are grouped by delivery address only
(`AddPackNameDestinationsAsync`, line 320). Two packnames shipping to one address by different methods become one
destination, with both method names joined ("Standard, Express") and their charges added up.

**The brief** (§1b) says packnames with the same address **and the same method** form one destination, "as
NopCommerce already groups them". nop does: the checkout rates each (address, method) pair once
(`OrderTotalCalculationOverrideService.GetShippingTotalsByPackNames`), and the admin order page's destinations
(`CWOrderService.GetOrderShippingDestinationsAsync`) group by the same pair.

**The fix.** A new rule, `OdooOrderPayloadRules.PackNameDestinations(shippings)`, groups the order's shipping rows by
pickup, the order's copy of the address, and the method's name, as the admin page does. A pickup is one destination, `P`: placement never writes one on a packname row
(`PickupInStore = false`), and it would be held anyway. `AddPackNameDestinationsAsync` loops over what it returns.

**The key.** Unchanged when an address has one method: `D` and the id of the order's copy of the address
(`D5154`). When packnames sent goods to one address by different methods, each method's destination adds `-1`, `-2`…
in the order of its smallest packname id (`D5154-1`, `D5154-2`). The brief allows any text unique in the order. The
rows never change after placement, so the keys are the same on every resend, and every order sent so far keeps its key: none of the six sent (S00139–S00144) has an address with two methods
(checked in SQL, 2026-12-02).

### 2.2 The charge is counted once (a defect in today's send)

The checkout rates a destination once and gives **each** of its packnames' shipping rows that whole charge
(`OrderProcessingOverrideService.CalculateShippingTotalsAsync`, lines 872–881: every packname in the rated group gets
`shippingTotal.PriceExclTaxt`). Today's send adds the rows up (`rows.Sum(row => row.ShippingExclTax)`, line 375). Two
packnames sharing an address and a method are charged 9.95 in nop and sent to Odoo as 19.90; the order's note says the
same. The dev-site runs had one packname per destination, so it never showed.

The fix takes one row's charge (`OdooPackNameDestination.ChargeExclTax`). The rows of one destination all hold it,
since the grouping is now the checkout's. The test that pinned the sum
(`Packnames_sharing_an_address_share_one_destination_and_add_up_its_shipping`) gave each row a part of the charge,
which the checkout never does; it now gives both rows the whole charge and expects it once.

## 3. An address with no country is no longer held

**What happens today.** `BuildAddressAsync` holds the order when a delivery address has no country (lines 284–286).

**The brief** says an address that looks wrong never stops the order: Odoo makes the delivery contact with what it got
and marks the order "Address to check" (`address_to_check` in the status answer). The manager confirmed it. The hold
goes; the address is sent without `country_code` (`Optional` leaves it out of the JSON).

**What stays held.** A destination of kind B, C or D with **no address at all** ("Destination … has no delivery
address"): the brief lists it among the refusals, so holding it here gives the clearer message. A plain order to the
customer's own address (kind E) also stays held: Odoo has not said it takes kind E.

## 4. What does not change

Checked against the brief and the manager's notes:

| Point | Why nothing changes |
|---|---|
| A shipping fee of 0 adds no line in Odoo | nop already sends the charge as it is; Odoo decides |
| Kinds E and P "not recognised; P ships to the branch" | E is held (above). P is sent as today (a plain pickup, with the version gate): Odoo ships it to the branch, which is where a pickup is collected |
| Odoo refuses unknown fields | Unchanged: a null property is left out of the JSON |
| `po_number` and `cost_centre` per line; `destination`, `kind`, `address_to_check` in the status | Already sent / already kept in the stored status JSON; showing the status on nop's pages is P21 |
| An order-level PO and a cancel method | Undecided on the Odoo side; nothing to build |
| The branch list's domain | We use our own rule, as the manager's notes say |
| `found: false` on a status read | Stays *Refused* for an admin to resend (the brief says "send it again"; an order deleted in Odoo on purpose must not come back on its own) |

**Feature switches.** The send reads packname shipping rows only for an order that has them (a packname order); no
CW.Core feature's data is read anew. **No view of nop's is touched, no copied nop method body** (`CLAUDE.md` §10.3).

## 5. The exact changes

**Labels.** **REPLACE `name`**: the FIND is a whole member, with its doc comment, and the REPLACE WITH is its new
text. **REPLACE**: a FIND / REPLACE WITH pair of whole lines. **ADD**: a REPLACE whose REPLACE WITH keeps the FIND's
lines and adds new ones after (or before) them. Every FIND gives the lines it sits at, counted in the file as it stands
when the change is reached; the blocks of one file are listed bottom to top, so no block moves the lines of the next.

| # | File | Blocks | Depends on |
|---|---|---|---|
| 1 | `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs` | 1a ADD | nothing |
| 2 | `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs` | 2a ADD | nothing |
| 3 | `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs` | 3a ADD, 3b ADD | 1, 2 |
| 4 | `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml` | 4a ADD, 4b REPLACE | 2 (the view compiles at run time) |
| 5 | `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs` | 5a ADD | nothing |
| 6 | `Plugins/Nop.Plugin.Integration.Odoo/plugin.json` | 6a REPLACE | 5 (the bump installs its resources) |
| 7 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderPayload.cs` | 7a REPLACE `DestinationKey`, 7b ADD, 7c ADD, 7d REPLACE | nothing |
| 8 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs` | 8a REPLACE, 8b REPLACE, 8c REPLACE `AddPackNameDestinationsAsync`, 8d REPLACE, 8e REPLACE | 1, 7 |
| 9 | `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs` | 9a REPLACE | 1 |

### Change 1 — `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs`

**1a. ADD** — the new setting, after `PrintNameChoiceProductAttributeId`. The two lines become nine.

**FIND (lines 73–74)**

```csharp
    public int PrintNameChoiceProductAttributeId { get; set; }
}
```

**REPLACE WITH (9 lines)**

```csharp
    public int PrintNameChoiceProductAttributeId { get; set; }

    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch itself (the eStore addon's destinations, from
    /// <c>cityweb_estore</c> 20.0.4.0.0), as an admin says. On, such orders are sent with their destinations without
    /// asking Odoo for its contract version; off, they wait until Odoo reports contract version 2. Off until saved.
    /// </summary>
    public bool OdooTakesDestinations { get; set; }
}
```

### Change 2 — `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs`

**2a. ADD** — the field, after `OnAccountPaymentMethods`. The two lines become nine.

**FIND (lines 76–77)**

```csharp
    [NopResourceDisplayName("Integration.Odoo.Fields.OnAccountPaymentMethods")]
    public string OnAccountPaymentMethods { get; init; }
```

**REPLACE WITH (9 lines)**

```csharp
    [NopResourceDisplayName("Integration.Odoo.Fields.OnAccountPaymentMethods")]
    public string OnAccountPaymentMethods { get; init; }

    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch, so they are sent without asking its contract
    /// version.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.OdooTakesDestinations")]
    public bool OdooTakesDestinations { get; init; }
```

### Change 3 — `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs`

**3a. ADD** — in the `Configure` post, the setting is saved after the on-account methods. The two lines become three.

**FIND (lines 274–275)**

```csharp
        settings.OnAccountPaymentMethods = string.Join(",", (model.OnAccountPaymentMethods ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
```

**REPLACE WITH (3 lines)**

```csharp
        settings.OnAccountPaymentMethods = string.Join(",", (model.OnAccountPaymentMethods ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        settings.OdooTakesDestinations = model.OdooTakesDestinations;
```

**3b. ADD** — in `PrepareConfigurationModelAsync`, the field is filled after the on-account methods. One line becomes
two.

**FIND (lines 144–144)**

```csharp
        OnAccountPaymentMethods = settings.OnAccountPaymentMethods,
```

**REPLACE WITH (2 lines)**

```csharp
        OnAccountPaymentMethods = settings.OnAccountPaymentMethods,
        OdooTakesDestinations = settings.OdooTakesDestinations,
```

### Change 4 — `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml`

**4a. ADD** — the checkbox, last in the *Orders to Odoo* card, after the exchange fee product. The nine lines become
eighteen; the card's closing `</div>` stays last.

**FIND (lines 133–141)**

```cshtml
                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="ExchangeFeeProductCode" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>
                        </div>
```

**REPLACE WITH (18 lines)**

```cshtml
                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="ExchangeFeeProductCode" />
                                </div>
                                <div class="col-md-9">
                                    <input asp-for="ExchangeFeeProductCode" type="text" class="form-control" />
                                </div>
                            </div>

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="OdooTakesDestinations" />
                                </div>
                                <div class="col-md-9">
                                    <nop-editor asp-for="OdooTakesDestinations" />
                                </div>
                            </div>
                        </div>
```

**4b. REPLACE** — the card's introduction names the destination as the brief defines it. One line.

**FIND (lines 102–102)**

```cshtml
                                Each order goes to Odoo whole, once, and Odoo makes its sales orders, one per branch and delivery address. Orders are sent from the Orders page, and on their own once the automatic send is on. Odoo adds the shipping line itself; exchange fees go on the product below.
```

**REPLACE WITH (1 line)**

```cshtml
                                Each order goes to Odoo whole, once, and Odoo makes its sales orders, one per branch and destination (a delivery address and a shipping method). Orders are sent from the Orders page, and on their own once the automatic send is on. Odoo adds the shipping line itself; exchange fees go on the product below.
```

### Change 5 — `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs`

**5a. ADD** — the setting's label and hint, after the on-account methods' hint. Two new resources: the two lines
become four. Installed by the plugin update that change 6 triggers.

**FIND (lines 45–46)**

```csharp
        [$"{Prefix}.Fields.OnAccountPaymentMethods"] = "On-account payment methods",
        [$"{Prefix}.Fields.OnAccountPaymentMethods.Hint"] = "System names of the payment methods of customers who pay on account, comma separated (e.g. Payments.CheckMoneyOrder). Their orders go when placed; any other order goes when it is paid.",
```

**REPLACE WITH (4 lines)**

```csharp
        [$"{Prefix}.Fields.OnAccountPaymentMethods"] = "On-account payment methods",
        [$"{Prefix}.Fields.OnAccountPaymentMethods.Hint"] = "System names of the payment methods of customers who pay on account, comma separated (e.g. Payments.CheckMoneyOrder). Their orders go when placed; any other order goes when it is paid.",
        [$"{Prefix}.Fields.OdooTakesDestinations"] = "Odoo takes delivery addresses",
        [$"{Prefix}.Fields.OdooTakesDestinations.Hint"] = "Tick once Odoo's eStore addon is cityweb_estore 20.0.4.0.0 or later. Orders to other addresses than the branch itself (a packname's own address, another branch address, a plain pickup) are then sent with their delivery addresses, without asking Odoo which contract version it answers by; orders already held go at their next check, or at once with Send on the Orders page. Unticked, such an order waits until Odoo reports contract version 2. An older addon ignores the addresses and ships everything to the branch, so leave it unticked there.",
```

### Change 6 — `Plugins/Nop.Plugin.Integration.Odoo/plugin.json`

**6a. REPLACE** — the DATA bump that installs change 5's resources on the plugin update. One line.

**FIND (lines 5–5)**

```json
  "Version": "2026_12_02_DATA_2.0",
```

**REPLACE WITH (1 line)**

```json
  "Version": "2026_12_02_DATA_2.1",
```

### Change 7 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooOrderPayload.cs`

**7a. REPLACE `DestinationKey`** — its doc comment points at the new rule, and `PackNameDestinations` is added after
it. Two members in the block, so the file gains one. `DestinationKey`'s body is unchanged.

**FIND (lines 221–226)**

```csharp
    /// <summary>
    /// A destination's key: <c>P</c> for a pickup, else <c>D</c> and the id of the order's copy of the address. The
    /// copy belongs to the order, so the key is the same on every resend.
    /// </summary>
    public static string DestinationKey(bool pickupInStore, int? shippingAddressId) =>
        pickupInStore ? KindPickup : $"D{shippingAddressId ?? 0}";
```

**REPLACE WITH (44 lines)**

```csharp
    /// <summary>
    /// A destination's key: <c>P</c> for a pickup, else <c>D</c> and the id of the order's copy of the address. The
    /// copy belongs to the order, so the key is the same on every resend. A packname order's destinations add a number
    /// when one address has several shipping methods (<see cref="PackNameDestinations"/>).
    /// </summary>
    public static string DestinationKey(bool pickupInStore, int? shippingAddressId) =>
        pickupInStore ? KindPickup : $"D{shippingAddressId ?? 0}";

    /// <summary>
    /// The destinations of a packname order: its packnames' shipping rows grouped as the checkout rates them and the
    /// admin order page lists them, by the order's copy of the delivery address and the shipping method's name. A
    /// pickup (placement never writes one on a packname row) is one destination, <c>P</c>. The key is
    /// <see cref="DestinationKey"/>; when packnames sent goods to one address by different methods, each method's
    /// destination adds <c>-1</c>, <c>-2</c>… in the order of its smallest packname id. The rows
    /// never change after placement, so the keys are the same on every resend.
    /// </summary>
    /// <param name="shippings">The order's shipping rows; a row of no packname is left out</param>
    /// <returns>The destinations, smallest packname id first, each with its rows in the same order</returns>
    public static IList<OdooPackNameDestination> PackNameDestinations(IEnumerable<OrderShipping> shippings)
    {
        var groups = (shippings ?? Enumerable.Empty<OrderShipping>())
            .Where(shipping => shipping.PackNameId != null)
            .GroupBy(shipping => shipping.PickupInStore
                ? (Pickup: true, AddressId: (int?)null, Method: (string)null)
                : (Pickup: false, AddressId: shipping.ShippingAddressId, Method: shipping.ShippingMethod))
            .Select(group => group.OrderBy(shipping => shipping.PackNameId).ToList())
            .OrderBy(rows => rows[0].PackNameId)
            .ToList();

        return groups.Select(rows =>
        {
            var first = rows[0];
            var key = DestinationKey(first.PickupInStore, first.ShippingAddressId);

            if (!first.PickupInStore)
            {
                var sameAddress = groups.Where(other => !other[0].PickupInStore && other[0].ShippingAddressId == first.ShippingAddressId).ToList();
                if (sameAddress.Count > 1)
                    key = $"{key}-{sameAddress.IndexOf(rows) + 1}";
            }

            return new OdooPackNameDestination { Key = key, Rows = rows };
        }).ToList();
    }
```

**7b. ADD** — `TakesDestinations`, after `ContractVersionWithDestinations`. The four lines become thirteen.

**FIND (lines 180–183)**

```csharp
    /// <summary>
    /// The contract version from which Odoo takes destinations other than the branch itself.
    /// </summary>
    public const int ContractVersionWithDestinations = 2;
```

**REPLACE WITH (13 lines)**

```csharp
    /// <summary>
    /// The contract version from which Odoo takes destinations other than the branch itself.
    /// </summary>
    public const int ContractVersionWithDestinations = 2;

    /// <summary>
    /// Whether Odoo takes destinations other than the branch itself: an admin says it does (an addon that takes them
    /// but reports no contract version), or it reports <see cref="ContractVersionWithDestinations"/> or later.
    /// </summary>
    /// <param name="adminSaysSo">The Odoo Settings page's "Odoo takes delivery addresses"</param>
    /// <param name="contractVersion">The version Odoo reports; null when it does not, or was not asked</param>
    public static bool TakesDestinations(bool adminSaysSo, int? contractVersion) =>
        adminSaysSo || contractVersion >= ContractVersionWithDestinations;
```

**7c. ADD** — the class `PackNameDestinations` returns, before the rules class. The four lines become twenty-three.

**FIND (lines 157–160)**

```csharp
/// <summary>
/// The rules of the order send that need no nop or Odoo call, so they are unit-tested.
/// </summary>
public static class OdooOrderPayloadRules
```

**REPLACE WITH (23 lines)**

```csharp
/// <summary>
/// One destination of a packname order: the shipping rows of the packnames that chose the same delivery address and
/// the same shipping method (<see cref="OdooOrderPayloadRules.PackNameDestinations"/>).
/// </summary>
public class OdooPackNameDestination
{
    /// <summary>The destination's key in the order.</summary>
    public string Key { get; init; }

    /// <summary>The rows, smallest packname id first; never empty.</summary>
    public IReadOnlyList<OrderShipping> Rows { get; init; }

    /// <summary>
    /// The shipping nop charged for the destination, tax excluded. The checkout rates a destination once and gives each
    /// of its packnames' rows that whole charge, so it is read from one row, never added up.
    /// </summary>
    public decimal ChargeExclTax => Rows[0].ShippingExclTax;
}

/// <summary>
/// The rules of the order send that need no nop or Odoo call, so they are unit-tested.
/// </summary>
public static class OdooOrderPayloadRules
```

**7d. REPLACE** — the payload's destination says what a destination is. One line.

**FIND (lines 31–31)**

```csharp
/// One delivery address of an order, with its kind and its shipping charge.
```

**REPLACE WITH (1 line)**

```csharp
/// One destination of an order (a delivery address and a shipping method), with its kind and its shipping charge.
```

### Change 8 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OrderSyncService.cs`

**8a. REPLACE** — in `SendOrderAsync`, the gate reads the setting and the hold names it. The six lines become seven.

**FIND (lines 792–797)**

```csharp
        if (!built.OnlyBranchDestinations && !(contractVersion >= OdooOrderPayloadRules.ContractVersionWithDestinations))
        {
            await HoldAsync(run, logEventId, order, send,
                $"Odoo does not report contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}, so only orders delivered to the branch itself are sent.");
            return SyncOutcome.Skipped;
        }
```

**REPLACE WITH (7 lines)**

```csharp
        if (!built.OnlyBranchDestinations && !OdooOrderPayloadRules.TakesDestinations(_settings.OdooTakesDestinations, contractVersion))
        {
            await HoldAsync(run, logEventId, order, send,
                $"Odoo does not report contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}, so only orders delivered to the branch itself are sent. "
                + "Once Odoo's eStore addon is 20.0.4.0.0 or later, tick \"Odoo takes delivery addresses\" on the Odoo Settings page.");
            return SyncOutcome.Skipped;
        }
```

**8b. REPLACE** — in `SendOrderAsync`, Odoo is not asked its version when the setting is ticked. The two lines become
three.

**FIND (lines 774–775)**

```csharp
            if (built.HoldReasons.Count == 0 && !built.OnlyBranchDestinations)
                contractVersion = await GetContractVersionAsync(run, logEventId, built.Payload.StoreId);
```

**REPLACE WITH (3 lines)**

```csharp
            // Odoo is asked its contract version only when an admin has not said it takes destinations
            if (built.HoldReasons.Count == 0 && !built.OnlyBranchDestinations && !_settings.OdooTakesDestinations)
                contractVersion = await GetContractVersionAsync(run, logEventId, built.Payload.StoreId);
```

**8c. REPLACE `AddPackNameDestinationsAsync`** — it loops over `PackNameDestinations`; each destination has one
method and takes its charge once (§2). The doc comment changes, the grouping and the shipping block change; the kind
checks are unchanged. One member.

**FIND (lines 306–381)**

```csharp
    /// <summary>
    /// The destinations of a packname order, one per delivery address, and the destination of each packname. The
    /// rows of the packnames that chose the same address share one copy of it (placement copies an address once per
    /// order), so grouping by the copy groups by address.
    /// </summary>
    protected async Task<Dictionary<int, string>> AddPackNameDestinationsAsync(SendRun run, Order order, BuiltOrder built,
        IReadOnlyDictionary<int, PackNameOrderItem> snapshots)
    {
        var destinationByPackName = new Dictionary<int, string>();
        var shippings = (await _cwOrderService.GetOrderShippingAsync(order.Id)).Where(shipping => shipping.PackNameId != null).ToList();

        // Who each packname is, and its branch, as they were at placement
        var packNames = snapshots.Values.GroupBy(snapshot => snapshot.PackNameId).ToDictionary(group => group.Key, group => group.First());

        foreach (var group in shippings.GroupBy(shipping => OdooOrderPayloadRules.DestinationKey(shipping.PickupInStore, shipping.ShippingAddressId)))
        {
            var key = group.Key;
            var rows = group.ToList();
            foreach (var row in rows)
                destinationByPackName[row.PackNameId.Value] = key;

            if (rows[0].PickupInStore)
            {
                built.HoldReasons.Add($"Destination {key} is collected in store, which Odoo takes on plain orders only.");
                continue;
            }

            var kinds = new List<string>();
            foreach (var row in rows)
            {
                var maintained = packNames.TryGetValue(row.PackNameId.Value, out var snapshot)
                    && await _branchService.GetBranchByIdAsync(snapshot.BranchId) is Branch branch
                    ? await GetMaintainedAddressIdAsync(run, branch)
                    : 0;
                kinds.Add(OdooOrderPayloadRules.PackNameKind(row.DeliveryAddressSource, row.SourceAddressId, maintained));
            }

            if (kinds.Any(kind => kind == null))
            {
                built.HoldReasons.Add($"Where the address of destination {key} came from is not recorded.");
                continue;
            }

            if (kinds.Distinct().Count() > 1)
            {
                built.HoldReasons.Add($"The packnames of destination {key} chose its address from different places ({string.Join(", ", kinds.Distinct())}).");
                continue;
            }

            var kind = kinds[0];
            var withRef = kind is OdooOrderPayloadRules.KindPackName or OdooOrderPayloadRules.KindPackNameCustomer;
            var methods = rows.Select(row => row.ShippingMethod).Where(method => !string.IsNullOrWhiteSpace(method)).Distinct().ToList();

            built.Payload.Destinations.Add(new OdooImportDestination
            {
                Key = key,
                Kind = kind,
                PackNames = rows.Select(row => row.PackNameId.Value).Distinct()
                    .Where(packNames.ContainsKey)
                    .Select(packNameId => new OdooImportPackName
                    {
                        Ref = withRef ? $"PN-{packNameId}" : null,
                        Name = packNames[packNameId].PackName
                    })
                    .ToList(),
                Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(rows[0].ShippingAddressId, key, built.HoldReasons),
                Shipping = new OdooImportShipping
                {
                    Method = methods.Count > 0 ? string.Join(", ", methods) : null,
                    Charge = OdooOrderPayloadRules.Money(rows.Sum(row => row.ShippingExclTax))
                }
            });
        }

        return destinationByPackName;
    }
```

**REPLACE WITH (75 lines)**

```csharp
    /// <summary>
    /// The destinations of a packname order, and the destination of each packname. A destination is the packnames that
    /// chose the same delivery address and the same shipping method, as the checkout rates and charges them
    /// (<see cref="OdooOrderPayloadRules.PackNameDestinations"/>).
    /// </summary>
    protected async Task<Dictionary<int, string>> AddPackNameDestinationsAsync(SendRun run, Order order, BuiltOrder built,
        IReadOnlyDictionary<int, PackNameOrderItem> snapshots)
    {
        var destinationByPackName = new Dictionary<int, string>();
        var destinations = OdooOrderPayloadRules.PackNameDestinations(await _cwOrderService.GetOrderShippingAsync(order.Id));

        // Who each packname is, and its branch, as they were at placement
        var packNames = snapshots.Values.GroupBy(snapshot => snapshot.PackNameId).ToDictionary(group => group.Key, group => group.First());

        foreach (var destination in destinations)
        {
            var key = destination.Key;
            var rows = destination.Rows;
            foreach (var row in rows)
                destinationByPackName[row.PackNameId.Value] = key;

            if (rows[0].PickupInStore)
            {
                built.HoldReasons.Add($"Destination {key} is collected in store, which Odoo takes on plain orders only.");
                continue;
            }

            var kinds = new List<string>();
            foreach (var row in rows)
            {
                var maintained = packNames.TryGetValue(row.PackNameId.Value, out var snapshot)
                    && await _branchService.GetBranchByIdAsync(snapshot.BranchId) is Branch branch
                    ? await GetMaintainedAddressIdAsync(run, branch)
                    : 0;
                kinds.Add(OdooOrderPayloadRules.PackNameKind(row.DeliveryAddressSource, row.SourceAddressId, maintained));
            }

            if (kinds.Any(kind => kind == null))
            {
                built.HoldReasons.Add($"Where the address of destination {key} came from is not recorded.");
                continue;
            }

            if (kinds.Distinct().Count() > 1)
            {
                built.HoldReasons.Add($"The packnames of destination {key} chose its address from different places ({string.Join(", ", kinds.Distinct())}).");
                continue;
            }

            var kind = kinds[0];
            var withRef = kind is OdooOrderPayloadRules.KindPackName or OdooOrderPayloadRules.KindPackNameCustomer;

            built.Payload.Destinations.Add(new OdooImportDestination
            {
                Key = key,
                Kind = kind,
                PackNames = rows.Select(row => row.PackNameId.Value).Distinct()
                    .Where(packNames.ContainsKey)
                    .Select(packNameId => new OdooImportPackName
                    {
                        Ref = withRef ? $"PN-{packNameId}" : null,
                        Name = packNames[packNameId].PackName
                    })
                    .ToList(),
                Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(rows[0].ShippingAddressId, key, built.HoldReasons),
                Shipping = new OdooImportShipping
                {
                    Method = OdooOrderPayloadRules.Optional(rows[0].ShippingMethod),
                    Charge = OdooOrderPayloadRules.Money(destination.ChargeExclTax)
                }
            });
        }

        return destinationByPackName;
    }
```

**8d. REPLACE** — in `BuildAddressAsync`, an address with no country no longer holds the order (§3). The three lines
become three: the hold's two lines give way to a comment.

**FIND (lines 284–286)**

```csharp
        var country = address.CountryId is int countryId ? await _countryService.GetCountryByIdAsync(countryId) : null;
        if (string.IsNullOrWhiteSpace(country?.TwoLetterIsoCode))
            reasons.Add($"The delivery address of destination {key} has no country.");
```

**REPLACE WITH (3 lines)**

```csharp
        // An address with no country still goes: Odoo makes the delivery contact with what it gets and marks the order
        // "Address to check", which its status answer reports
        var country = address.CountryId is int countryId ? await _countryService.GetCountryByIdAsync(countryId) : null;
```

**8e. REPLACE** — in `GetContractVersionAsync`, the sync log's line names the setting. The three lines become four.

**FIND (lines 262–264)**

```csharp
        if (run.ContractVersion is null)
            await _odooLog.InformationAsync("Odoo reports no contract version: only orders delivered to the branch itself are sent.",
                logEventId, entityType: "Order");
```

**REPLACE WITH (4 lines)**

```csharp
        if (run.ContractVersion is null)
            await _odooLog.InformationAsync("Odoo reports no contract version: only orders delivered to the branch itself are sent. "
                + "Once Odoo's eStore addon is 20.0.4.0.0 or later, tick \"Odoo takes delivery addresses\" on the Odoo Settings page.",
                logEventId, entityType: "Order");
```

### Change 9 — `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`

**9a. REPLACE** — in `CheckOrderMethodsAsync`, Diagnostics says what the send will do. The three lines become eight.

**FIND (lines 923–925)**

```csharp
            return status?.ContractVersion >= OdooOrderPayloadRules.ContractVersionWithDestinations
                ? new(name, true, $"Answers, contract version {status.ContractVersion}")
                : new(name, true, $"Answers, but reports no contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}: only orders delivered to the branch itself are sent");
```

**REPLACE WITH (8 lines)**

```csharp
            if (status?.ContractVersion >= OdooOrderPayloadRules.ContractVersionWithDestinations)
                return new(name, true, $"Answers, contract version {status.ContractVersion}");

            var noVersion = $"Answers, but reports no contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}";

            return _settings.OdooTakesDestinations
                ? new(name, true, $"{noVersion}; \"Odoo takes delivery addresses\" is ticked, so orders to other addresses are sent too")
                : new(name, true, $"{noVersion}: only orders delivered to the branch itself are sent (tick \"Odoo takes delivery addresses\" once the eStore addon is 20.0.4.0.0 or later)");
```

## 6. Unit tests (Claude's)

| File | Cases | What they pin | State today |
|---|---|---|---|
| `Tests/CW.Tests/Integration.Odoo/OrderSyncServiceTests.cs` | 1 changed, 2 added | Two packnames sharing an address and a method: one destination, its charge once (9.95, not 19.90). One address, two methods: two destinations `D102-1` and `D102-2`, each with its own method and charge, and each packname's lines keyed to its own. An address with no country is sent, without `country_code` | In the repository. All three fail until change 8 is applied (they reproduce §2 and §3) |
| `Tests/CW.Tests/Integration.Odoo/OrderSyncServiceTests.cs` | 1 added | With the setting ticked and no contract version, a packname order to its own address (kind C, the P17 case) is sent and Odoo is never asked its version | **Added once changes 1 and 8 are applied** (it sets the new setting). §6.1 |
| `Tests/CW.Tests/Integration.Odoo/OdooOrderPayloadRulesTests.cs` | 2 added | `PackNameDestinations`: the grouping, the keys and their numbering, pickups, rows of no packname, the charge read once. `TakesDestinations` both ways | **Added once change 7 is applied**. §6.1 |

The existing tests that expect "contract version 2" in a hold message still pass: the message keeps those words.

### 6.1 Tests added after the changes

In `OrderSyncServiceTests.cs`, after `A_contract_version_sent_as_false_reads_as_none`:

```csharp
    [Test]
    public async Task With_Odoo_takes_delivery_addresses_ticked_an_order_goes_without_asking_the_contract_version()
    {
        PackNames((28, "James Pan", 102, DeliveryAddressSource.PackName, 900, 5m));
        _settings.OdooTakesDestinations = true;
        _statusAnswer = Answer(found: false);

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
        _sent!.Destinations[0].Kind.Should().Be("C");
        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }
```

In `OdooOrderPayloadRulesTests.cs`, after `A_destination_key_is_the_order_copy_of_its_address_or_P_for_a_pickup` (the
helper `Row` goes in the `Utilities` region):

```csharp
    private static OrderShipping Row(int packNameId, int addressId, string? method, decimal charge = 9.95m, bool pickup = false) =>
        new() { PackNameId = packNameId, ShippingAddressId = addressId, ShippingMethod = method, ShippingExclTax = charge, PickupInStore = pickup };

    [Test]
    public void A_packname_destination_is_an_address_and_a_method_numbered_when_one_address_has_several()
    {
        var destinations = OdooOrderPayloadRules.PackNameDestinations(new[]
        {
            Row(31, 102, "Express", 15m),
            Row(28, 102, "Standard"),
            Row(29, 102, "Standard"),
            Row(30, 101, "Standard", 5m),
            Row(33, 0, null, 0m, pickup: true),
            Row(32, 7, "Pickup", 0m, pickup: true),
            new OrderShipping { PackNameId = null, ShippingAddressId = 999, ShippingMethod = "Standard" }
        });

        destinations.Select(destination => (destination.Key, string.Join(",", destination.Rows.Select(row => row.PackNameId)), destination.ChargeExclTax))
            .Should().Equal(("D102-1", "28,29", 9.95m), ("D101", "30", 5m), ("D102-2", "31", 15m), ("P", "32,33", 0m));
        OdooOrderPayloadRules.PackNameDestinations(null!).Should().BeEmpty();
    }

    [TestCase(true, null, true)]
    [TestCase(false, null, false)]
    [TestCase(false, 1, false)]
    [TestCase(false, 2, true)]
    [TestCase(false, 3, true)]
    public void Odoo_takes_destinations_when_an_admin_says_so_or_it_reports_version_2(bool adminSaysSo, int? version, bool expected) =>
        OdooOrderPayloadRules.TakesDestinations(adminSaysSo, version).Should().Be(expected);
```

## 7. Checks

Run on a copy of the repository (`Plugins`, `Tests` and `CWLibraries` refreshed from the working tree, build output
left out), 2 December 2026.

1. **The spec against the code.** A script applied every block of §5 to the copy at the line numbers given, refusing
   any FIND that did not match those lines exactly and any REPLACE WITH whose line count differs from its heading.
   Every block matched and applied (18 blocks).
2. **Build.** `Nop.Plugin.CW.Core` first (Integration.Odoo compiles against its built DLL, `CLAUDE.md` §10.2 Pattern C):
   0 errors, its 112 existing warnings. `Nop.Plugin.Integration.Odoo`: **0 warnings, 0 errors**. The view
   (`Configure.cshtml`) compiles at run time: it adds one `nop-editor` for a `bool` model property, as the
   *Send orders automatically* row above it does.
3. **Registration and cycles.** No constructor changes and no new service. `OdooApiService` already holds
   `OdooSettings`.
4. **Unit tests**, with §6.1 added: `dotnet test Tests/CW.Tests`, **1,700 passed, 0 failed** (1,691 before, plus 2 + 1
   in `OrderSyncServiceTests` and 1 + 5 cases in `OdooOrderPayloadRulesTests`). In the repository today, without the
   changes: the Odoo tests run 125, and the three of §6 that reproduce §2 and §3 fail; the rest pass.
5. **The defect in dev data.** Order 5039: two packnames at one address by *Standard Delivery*, each row 9.95; nop
   charged 9.95 (`Order.OrderShippingExclTax`), today's send would say 19.90. Order 5031: address 5095 by *Express* and
   *Standard* and address 5096 by *Standard*; nop charged 44.85, today's send would say 54.80 in two destinations; with
   the change, three destinations `D5095-1` (9.95), `D5095-2` (24.95), `D5096` (9.95) = 44.85. Neither was ever sent.
6. **Independent review** (§9).

## 8. Dev-site test plan

After the rebuild, the restart and the plugin update (the DATA bump installs the two resources). Run in one site, no
restart in between, against the staging instance. **Side effects:** three packname orders on the dev site; **three
orders on staging, four sales orders**, and **new delivery contacts** in the test branch there (one per packname
address sent, and probably a second one for T5's address with no country); the setup is undone afterwards (T8), the staging records stay as test data.

**Setup**, as in the fixes run: Odoo store 2 mapped to nop store 1; the jacket mapped to an Odoo variant and marked as
shipped; packname list 33 in branch 25 reactivated with three packnames, Odoo Test A (1039) and two more, Steve a
manager of the list; *Allow home delivery* on for store 1 so a packname's own address is offered; Odoo Test A given an
address of its own (with a country). *Send orders automatically* stays off: every send is from *Odoo › Orders*, at
least five minutes after placement. Branch 25 has no shipping methods of its own, so it offers the store's; check that
store 1 offers both *Standard Delivery* and *Express Delivery* (*Store settings*, `MultiStoreSettings.ShippingMethod`;
the all-stores value names both) and note any change for T8.

| # | Step | Expected |
|---|---|---|
| T1 | *Odoo › Settings*: the *Orders to Odoo* card | "Odoo takes delivery addresses" is there, unticked, with its hint. *Run Diagnostics*: "Answers, but reports no contract version 2: only orders delivered to the branch itself are sent (tick …)" |
| T2 | Impersonate Steve; order the jacket for Odoo Test A to **its own address** (kind C), *Standard Delivery*; one sign-out; *Send* it | *Held*: "Odoo does not report contract version 2 … tick \"Odoo takes delivery addresses\" on the Odoo Settings page." The Sync Log has the same advice |
| T3 | Tick the setting, *Save*; *Run Diagnostics*; *Send* T2's order again | Diagnostics: "… is ticked, so orders to other addresses are sent too". The order is *Sent*. On staging: one sales order shipping to a new delivery contact inside the branch (Odoo Test A's address), a "Shipping: Standard Delivery" line at 9.95; the stored status names the destination (`D…`, kind C) |
| T4 | Impersonate Steve; one order for three packnames, all to the **branch's address** (5123): two by *Standard*, one by *Express*. The cart shows 9.95 + 24.95 shipping; *Send* it | *Sent*, both destinations kind A (5123 is branch 25's maintained address). On staging: **two** sales orders, `D5…-1` (the two *Standard* packnames, one 9.95 shipping line) and `D5…-2` (the *Express* packname, one 24.95 line); nothing at 19.90 |
| T5 | Order the jacket for Odoo Test A to its own address again. Within the five minutes before *Send*, empty the country of the **order's copy** of the address in SQL (`CORE_PN_OrderShipping.ShippingAddressId` → `Address.CountryId = NULL`) | *Sent*, not held. Record what the stored status says in `address_to_check` (the brief names an unknown country, not a missing one, so Odoo may or may not flag it). Odoo matches contacts by name, street, postcode and country, so this probably makes a second contact for Odoo Test A |
| T6 | *Odoo › Orders*: the three orders | Each *Sent*, with its sales orders' names |
| T7 | Untick the setting, *Save*; *Run Diagnostics* | Back to the T1 message |
| T8 | Undo: the store mapping back to nop store 5, the jacket not shipped, list 33 and its packnames deactivated and marked deleted, the manager row removed, *Allow home delivery* and Odoo Test A's address as they were, the setting unticked | — |

## 9. Independent review

Reviewed 2026-12-02 by a sub-agent that did not see the spec written, against the repository and the copy with the
changes applied. **No blocking defect.** It confirmed:
- All 18 FINDs match at their lines, the blocks run bottom to top, and the line counts are right.
- No `using`, resource or version bump is missing.
- The Odoo tests pass in the copy (132).
- The checkout groups by (source address, option name), and placement copies an address once per source and stores the
  option's name, so the order's (copy, method) pairs are the checkout's groups. Every row of a group holds the group's
  charge, and the charges add up to `OrderShippingExclTax`.
- The keys cannot collide.
- The setting's gate is right on all three paths.
- Removing the no-country hold is safe: nothing else reads the country, and the brief refuses only B, C or D with no
  address.
- Each test fails if its change is reverted.
- Nothing in the 3 December brief is contradicted.

| # | Finding | What became of it |
|---|---|---|
| 1 | The hint and Diagnostics said "every order is sent": a packname pickup and kind E still wait | **Changed**: "orders to other addresses are sent too"; §1 names what still waits |
| 2 | Orders already held are not released when the setting is ticked; they wait for their next check (up to six hours) | **Said, not coded**: the hint and §1 say so and point to *Send* on the Orders page. Releasing them on save would give the Configure page a second job for one switch-over |
| 3 | The addon version: P10 records the Odoo side's answer (20.0.4.0.0 or higher), the spec used the brief's 20.0.3.0.0 | **Changed** to 20.0.4.0.0 in the setting's doc comment, the hint, the hold message, the sync log and Diagnostics |
| 4 | "Exactly as the admin page does" is not quite true for pickups; placement never writes a pickup on a packname row | **Changed**: §2.1 and the rule's comment say so. The test row stays; it pins the branch |
| 5 | "Every order sent so far keeps its key" was asserted, not checked | **Checked**: none of the six sent orders has an address with two methods (§2.1) |
| 6 | The setting test used a plain pickup; the real P17 case is kind C | **Changed**: §6.1's test sends a packname to its own address |
| 7 | T4 needs both methods offered to branch 25 | **Added** to the setup: branch 25 has none of its own, so store 1's list must name both |
| 8 | T4's kind; T5's expectation (the brief names an unknown country, not a missing one); T5 probably makes a second contact on staging; T5's SQL must run within the five minutes | **Changed**: T4 expects kind A; T5 records what Odoo says; the side effects list the contact; T5 says when |
| 9 | §2.2's line numbers (871–880) | Corrected to 872–881 |
| 10 | The no-country test checks the payload object, not the JSON | **No change**: the serializer leaves nulls out (`OdooApiService` line 42), and `OdooOrderPayloadRulesTests` already pins that on the JSON |
| 11 | Outside this spec: an admin's edit of the order's shipping total on nop's order page does not reach the packname rows, so Odoo gets the rows' charges | **Open item** for the reference (§10) |


## 10. Documents, when the spec is retired

- `Odoo_Plugin_Reference.md`: §8.1 / §8.2 (a destination is an address and a method; the key's number; the charge
  read once), §8.3 (no-country hold gone; the version gate and the setting), §8.6 (the new setting), §6 (the tests),
  §7 P17 (closed by the setting, or narrowed to "staging reports no version").
- `Odoo_Integration_Guide.md` §6: the 3 December brief is the current contract.
- A new open item: an admin's edit of a packname order's shipping total on nop's order page does not reach its
  `CORE_PN_OrderShipping` rows, so a later send gives Odoo the charges from placement (review finding 11).
- This spec to `CWPlans/Deprecated/`.
