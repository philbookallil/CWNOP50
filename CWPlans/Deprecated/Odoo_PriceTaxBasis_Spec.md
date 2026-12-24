# GST on products synced from Odoo — Odoo plugin spec

**Date:** 2026-12-23. **Tier 2.** **Status:** changes 1 to 15 approved and applied 2026-12-23; the dev-site run passed except T5 (§9).
Changes 16 to 18 (§9.2) fix T5: approved and applied the same day; the retest passed. **Closed 2026-12-23.** **Plugin version:** `2026_12_23_DATA_2.6`.

**Asked by:** P14 of the Odoo reference (§7). The manager's direction of 14 December: read Odoo's own tax setting instead
of assuming one, and convert to nop's *Prices include tax*. Eduardo chose approach A on 2026-12-23.

**How to read the changes (§5).** Every block is **FIND → REPLACE WITH** (replace exactly the FIND lines, whole lines, at
the line numbers given) or **ADD FILE** (a new file, whole). Line numbers are counted in the file as it stands today. When
one file takes several blocks they are listed bottom to top, so no block moves the lines of the next. The numbers are the
apply order. A file keeps the line endings it has.

---

## 1. What is wrong, and what changes

Odoo's price for the Summit Jacket is $91.52 **before** tax. The sync copies it into nop as it is, and nop keeps prices
**with** tax. The sync also gives the product no tax category, so nop finds no tax in the price. The shop therefore shows
and charges $91.52, and Odoo adds its tax on top of $91.52. The customer paid $91.52 and Odoo bills $100.67 (at 10%).

| | Today | After the change (10% GST) |
|---|---|---|
| The shop shows and charges | $91.52 | $100.67 |
| GST in nop's order | $0.00 | $9.15 |
| Unit price sent to Odoo, without tax | $91.52 | $91.52 |
| Odoo's total for one jacket | $100.67 | $100.67 |

After the change the sync:

1. reads each product's sales tax from Odoo: its rate, and whether the product's price already includes it;
2. adds the tax to every price, or takes it out, when Odoo and nop's *Prices include tax* differ. Every price means the
   product's price, its old price, each variant's price, each option's extra and the print-name extra;
3. gives the product the nop tax category chosen on a new setting, *Tax category of taxed products*. A product with no
   sales tax in Odoo, or a 0% one (GST-free), is marked tax exempt instead;
4. converts the products already synced at the next sync, though nothing changed on them in Odoo.

---

## 2. The rule to agree on: no matching tax, no sync

**nop must charge the same rate as Odoo, or the product is not synced.** nop takes the tax out of a price with **its own**
rate. If nop's rate for the category is missing or different, a converted price would be sent to Odoo with the tax still
in it, and the customer would be billed GST twice.

So the sync checks before it writes. When the check fails, the product stays exactly as it is in nop, a new product is not
created, and the sync log says why in one line for each product. It is tried again at every sync.

| Case | What the log says |
|---|---|
| No category chosen on *Odoo › Settings* | "…no nop tax category is chosen for taxed products. Choose it on Odoo > Settings." |
| The rates differ | "…'10% GST' is 10%, but nop charges 0% for the tax category 'GST'. Set the same rate in nop…" |
| Rates by country, and no default tax address | nop's own message, and where to set the address. An address without a country reads as "nop charges 0%" |
| Two sales taxes on one product, a fixed amount, a group of taxes | Which taxes, and that the sync works with one percentage |
| A combo (several products sold as one) | That Odoo keeps the tax on its parts. Today a combo is synced; it would pass for a product without tax |

Two cases stop the whole run before anything is written, with one error: Odoo's taxes cannot be read (the API user has no
right to them), and the linked nop stores differ in *Prices include tax* (a nop product has one price for every store).

**This means the site needs its tax set up first.** After the update, no taxed product syncs until §7 is done.

**The alternative I do not recommend:** sync the product with Odoo's price unconverted and write a warning. The catalogue
would stay up to date, but customers would pay the wrong price and only the log would say so.

---

## 3. Design

- **Which nop rate.** The sync asks nop's active tax provider for the category's rate, once per linked store, at the
  store's default tax address (the one nop uses for a customer without an address).
- **The tax provider is built by the sync itself, not through nop's plugin manager.** The sync runs in the background.
  Outside a web request, nop builds a plugin once and it keeps its settings until the site restarts. After a change from
  fixed rates to rates by country, the check would go on with the old ones.
- **Four decimals, not cents.** The jacket becomes 100.672 in the database, and nop shows and charges 100.67. Rounding to
  cents here would round the price and the print-name extra separately, and Odoo could get a cent more or less. A test
  goes through 4,286 prices at 10% and at 15%: Odoo gets back exactly the price it sent, with and without the extra.
- **The change marker.** The sync skips a product whose revision and date did not move. The tax is now part of that marker,
  so a new rate, a switch in Odoo or in nop, or this update itself converts the product at the next sync.
- **A tax category changed by hand in nop is put back at the next sync**, as *Published* and *Shipping enabled* already are.
- **An option's extra now follows Odoo.** Until now it was written only when the option was created. A conversion has to
  reach the existing ones, so an extra typed by hand in nop on a synced product is replaced when the product syncs.
- **A sync that stops halfway is done again.** The marker is now removed before a product is updated and saved when
  everything succeeded, each variant included. Until now a variant that failed to save was only logged, and the product
  counted as synced. That variant would have kept its price without GST on a product with GST.
- **A variant that is no longer in Odoo loses its own price.** The sync never deletes such a variant (an archived size,
  for example) and Odoo no longer sends its price, so nothing would convert it. nop then charges the product's price plus
  the extras of its options, as Odoo does.
- **Products without tax are named in the sync log**, in one line. A tax that the API user has no right to read looks the
  same as no tax, so this line is where a product that should have GST would show up.
- **The order send does not change.** It already sends each line's price without tax, and nop can now work that out.

**Nothing changed from approach A as you approved it.** §2 is the part of it that was still open. The three points on
half-done syncs, missing variants and combos came from the independent review of this spec.

---

## 4. Limits to know about

- **Staging has 15%, not included in the price.** The other direction (Odoo's price includes the tax) is covered by unit
  tests only, until the AUD staging database is there. **One question for the Odoo team with it:** the send gives a price
  without tax; when Odoo's own tax is "included in price", does their import add the tax to it? If not, the order would be
  short by the GST in Odoo. Nothing in the eStore can settle this.
- **Rates by country are checked at one address only**, the default tax address. At the checkout nop uses the customer's
  own address, and a country without a rate has 0% there. Fixed rates do not have this problem: I recommend them (§7).
- **An exact exchange of something sold before this change** keeps the old price, as exact exchanges do. That price had no
  GST in it, and nop now takes GST out of it: Odoo gets $83.20 instead of $91.52 for a jacket. It concerns orders placed
  before the update, which are all test orders.
- **GST shown on a packname order with a discount** can be too low when subsidy pays for the goods: nop works out the tax on
  the full discount, and the order applies only the part that subsidy left to pay. The amount to pay is right. It is in
  CW.Core and was invisible while tax was 0; I would record it as an open item and fix it on its own.
- **Several units.** nop works from the shown price: 3 jackets are $302.01, of which $27.46 is GST. Odoo works from $91.52:
  $302.02. A cent of difference on a line of several units is normal between a system with tax and one without.
- **Shipping and fees are not part of this.** nop has its own settings for the tax of shipping and of payment fees (§7).
  The tax of exchange fees is P19.
- **Prices typed in nop are not touched:** tier prices, products not from Odoo, special prices. They are read as nop's
  *Prices include tax* says, as today.
- **A price of 0 in Odoo** leaves nop's price as it is, as today, so it is not converted either.
- **Orders already placed** do not change. A cart shows the new price at the next page.
- **Found on the way, not part of this change:** the sync reads at most 200 variants of a product. Any above that are not
  created in nop, and nothing says so. Few products have that many, so it is recorded as a new open item (P34).

---

## 5. The changes

### Change 1: An Odoo tax as the API sends it

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooTaxResponse.cs`
**Depends on:** nothing.

**ADD FILE** (whole file)

```csharp
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// An Odoo tax (<c>account.tax</c>, endpoint <c>/json/2/account.tax/search_read</c>).
/// </summary>
public class OdooTaxResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>
    /// The rate in percent when <see cref="AmountType"/> is <c>percent</c>, e.g. 10.
    /// </summary>
    [JsonPropertyName("amount")]
    public double Amount { get; set; }

    /// <summary>
    /// How Odoo works the tax out: <c>percent</c>, <c>fixed</c>, <c>division</c> or <c>group</c>.
    /// </summary>
    [JsonPropertyName("amount_type")]
    public string AmountType { get; set; }

    /// <summary>
    /// Whether the price typed on a product already includes this tax: the tax's own setting, else the company's.
    /// </summary>
    [JsonPropertyName("price_include")]
    public bool PriceInclude { get; set; }
}
```

### Change 2: The API call that reads the taxes

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`
**Depends on:** change 1.

**FIND** (line 48)

```csharp
    Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId, int limit = 100, int offset = 0);
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The active taxes the API user can read (<c>account.tax</c>), with their rate and whether a product's price
    /// already includes them. Read-only.
    /// </summary>
    Task<List<OdooTaxResponse>> GetTaxesAsync();

    Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId, int limit = 100, int offset = 0);
```

### Change 3: Reads the taxes, and the tax of each product; both in Run Diagnostics

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`
**Depends on:** changes 1 and 2.

**FIND** (line 837)

```csharp
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>()),
```

**REPLACE WITH**

```csharp
        ("account.tax", "account.tax", new[] { "read" }, TaxFields),
        ("product.pricelist.item", "product.pricelist.item", new[] { "read" }, Array.Empty<string>()),
```

**FIND** (lines 815–817)

```csharp
        "list_price", "compare_list_price", "image_1920",
        "attribute_line_ids", "product_variant_count", "product_variant_ids"
    };
```

**REPLACE WITH**

```csharp
        "list_price", "compare_list_price", "taxes_id", "image_1920",
        "attribute_line_ids", "product_variant_count", "product_variant_ids"
    };

    /// <summary>
    /// The account.tax fields the product sync reads to turn Odoo's prices into nop's.
    /// </summary>
    internal static readonly string[] TaxFields = { "id", "name", "amount", "amount_type", "price_include" };
```

**FIND** (lines 353–354)

```csharp
    /// <summary>
    /// Retrieves a list of product variants for the specified product template asynchronously.
```

**REPLACE WITH**

```csharp
    /// <inheritdoc/>
    public Task<List<OdooTaxResponse>> GetTaxesAsync() =>
        CallAsync<List<OdooTaxResponse>>("account.tax", "search_read", new { domain = Array.Empty<object>(), fields = TaxFields });

    /// <summary>
    /// Retrieves a list of product variants for the specified product template asynchronously.
```

### Change 4: The setting: which nop tax category taxed products get

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Domain/OdooSettings.cs`
**Depends on:** nothing.

**FIND** (lines 74–75)

```csharp
    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch itself (the eStore addon's destinations, from
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The nop tax category the product sync gives a product Odoo charges sales tax on. nop must charge Odoo's rate for
    /// it, or the product is not synced. 0 = none chosen, and no taxed product is synced.
    /// </summary>
    public int ProductTaxCategoryId { get; set; }

    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch itself (the eStore addon's destinations, from
```

### Change 5: One product's tax: converts a price, sets the nop product's tax, and its part of the change marker

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooProductTax.cs`
**Depends on:** nothing.

**ADD FILE** (whole file)

```csharp
using System.Globalization;
using Nop.Core.Domain.Catalog;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The sales tax of one Odoo product, and how it changes the product's prices on their way into nop.
/// </summary>
/// <param name="Rate">The rate in percent; 0 when Odoo charges no tax on the product</param>
/// <param name="OdooPricesIncludeTax">Whether the product's Odoo prices already include the tax</param>
/// <param name="NopPricesIncludeTax">nop's <i>Prices include tax</i></param>
/// <param name="TaxCategoryId">The nop tax category that charges this rate; 0 when there is no tax</param>
public record OdooProductTax(decimal Rate, bool OdooPricesIncludeTax, bool NopPricesIncludeTax, int TaxCategoryId)
{
    /// <summary>
    /// A product Odoo charges no sales tax on: its prices are the same with and without tax.
    /// </summary>
    public static OdooProductTax None { get; } = new(0m, false, false, 0);

    /// <summary>
    /// An Odoo price as nop keeps it: with or without the tax, as nop's <i>Prices include tax</i> says.
    /// </summary>
    /// <remarks>
    /// Four decimals, as nop stores prices. Rounded to cents here, a variant's price and its print-name extra would
    /// each carry a rounding, and the price sent back to Odoo could differ by a cent. nop rounds what it shows and
    /// charges.
    /// </remarks>
    public decimal ToNopPrice(double odooPrice)
    {
        var price = (decimal)odooPrice;

        if (Rate != 0m && OdooPricesIncludeTax != NopPricesIncludeTax)
            price = NopPricesIncludeTax
                ? price * (100m + Rate) / 100m
                : price * 100m / (100m + Rate);

        return Math.Round(price, 4, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The tax as part of a product's change marker: when it changes, in Odoo or in nop's settings, the product's
    /// prices are worked out again though nothing on the Odoo product moved.
    /// </summary>
    public string Marker => Rate == 0m
        ? "no tax"
        : string.Create(CultureInfo.InvariantCulture,
            $"tax {Rate:0.####}% {Basis(OdooPricesIncludeTax)}>{Basis(NopPricesIncludeTax)} category {TaxCategoryId}");

    /// <summary>
    /// Gives a nop product this tax: its category, or none and exempt.
    /// </summary>
    /// <returns>Whether the product changed</returns>
    public bool ApplyTo(Product product)
    {
        var exempt = Rate == 0m;
        if (product.TaxCategoryId == TaxCategoryId && product.IsTaxExempt == exempt)
            return false;

        product.TaxCategoryId = TaxCategoryId;
        product.IsTaxExempt = exempt;

        return true;
    }

    private static string Basis(bool includesTax) => includesTax ? "inc" : "ex";
}
```

### Change 6: Which tax a product has, or why it is not synced

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooProductTaxRules.cs`
**Depends on:** changes 1 and 5.

**ADD FILE** (whole file)

```csharp
using System.Globalization;
using Nop.Core.Domain.Tax;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Works out the tax of each Odoo product of one sync run, from Odoo's taxes and nop's tax settings as they were read
/// at its start (<see cref="IOdooProductTaxService"/>).
/// </summary>
/// <remarks>
/// A product whose tax nop would not charge at Odoo's rate has no answer but a problem, and is not synced: nop would
/// take the wrong tax out of its price, and the order would reach Odoo with a price the customer did not pay.
/// </remarks>
public class OdooProductTaxRules
{
    #region Fields

    private readonly Dictionary<int, OdooTaxResponse> _taxesById;
    private readonly bool _nopPricesIncludeTax;
    private readonly TaxCategory _taxCategory;
    private readonly IReadOnlyCollection<decimal> _nopRates;
    private readonly string _nopRateError;

    #endregion

    #region Ctor

    /// <param name="odooTaxes">Every tax the API user can read</param>
    /// <param name="nopPricesIncludeTax">nop's <i>Prices include tax</i></param>
    /// <param name="taxCategory">The nop tax category of taxed products; null when none is chosen</param>
    /// <param name="nopRates">What nop charges for that category in the linked stores, each rate once</param>
    /// <param name="nopRateError">Why nop could not say what it charges; null when it could</param>
    public OdooProductTaxRules(IEnumerable<OdooTaxResponse> odooTaxes, bool nopPricesIncludeTax, TaxCategory taxCategory = null,
        IReadOnlyCollection<decimal> nopRates = null, string nopRateError = null)
    {
        _taxesById = odooTaxes.ToDictionary(tax => tax.Id);
        _nopPricesIncludeTax = nopPricesIncludeTax;
        _taxCategory = taxCategory;
        _nopRates = nopRates ?? Array.Empty<decimal>();
        _nopRateError = nopRateError;
    }

    #endregion

    #region Utilities

    private static string Percent(decimal rate) => rate.ToString("0.####", CultureInfo.InvariantCulture) + "%";

    #endregion

    #region Methods

    /// <summary>
    /// The run's tax settings in one line, for the sync log.
    /// </summary>
    public string Description
    {
        get
        {
            var basis = _nopPricesIncludeTax ? "including" : "excluding";
            if (_taxCategory == null)
                return $"nop keeps prices {basis} tax. No nop tax category is chosen for taxed products.";

            var rates = _nopRateError ?? string.Join(" / ", _nopRates.Select(Percent));
            return $"nop keeps prices {basis} tax. Taxed products get the tax category '{_taxCategory.Name}' ({rates}).";
        }
    }

    /// <summary>
    /// The tax of a product, or why it cannot be worked out.
    /// </summary>
    /// <param name="odooTaxIds">The product's sales taxes (<c>taxes_id</c>)</param>
    /// <param name="productType">The template's <c>type</c>: goods, a service or a combo</param>
    /// <returns>The tax and no problem, or no tax and the problem, written to follow "not synced: "</returns>
    public (OdooProductTax Tax, string Problem) Resolve(IEnumerable<int> odooTaxIds, string productType = null)
    {
        // Odoo keeps no tax on a combo, so its empty list does not mean that it is sold without tax
        if (string.Equals(productType, "combo", StringComparison.OrdinalIgnoreCase))
            return (null, "it is a combo, and Odoo keeps the tax on its parts instead of on the combo.");

        var taxes = new List<OdooTaxResponse>();
        foreach (var id in odooTaxIds ?? Enumerable.Empty<int>())
        {
            if (!_taxesById.TryGetValue(id, out var found))
                return (null, $"its Odoo sales tax {id} could not be read.");

            // A percentage of nothing, such as Australia's GST-free tax, leaves the price as it is
            if (found.AmountType != "percent" || found.Amount != 0)
                taxes.Add(found);
        }

        if (taxes.Count == 0)
            return (OdooProductTax.None, null);

        if (taxes.Count > 1)
            return (null, $"it has {taxes.Count} sales taxes in Odoo ({string.Join(", ", taxes.Select(t => $"'{t.Name}'"))}), and the sync works with one. An API user of several companies sees the taxes of each.");

        var tax = taxes[0];
        if (tax.AmountType != "percent")
            return (null, $"its Odoo sales tax '{tax.Name}' is not a percentage (it is '{tax.AmountType}').");

        var rate = Math.Round((decimal)tax.Amount, 4);
        if (rate < 0)
            return (null, $"its Odoo sales tax '{tax.Name}' is negative ({Percent(rate)}).");

        if (_taxCategory == null)
            return (null, $"its Odoo sales tax is '{tax.Name}' ({Percent(rate)}), and no nop tax category is chosen for taxed products. Choose it on Odoo > Settings.");

        if (_nopRateError != null)
            return (null, $"nop could not say what it charges for the tax category '{_taxCategory.Name}': {_nopRateError}");

        if (_nopRates.Any(nopRate => nopRate != rate))
            return (null, $"its Odoo sales tax '{tax.Name}' is {Percent(rate)}, but nop charges {string.Join(" / ", _nopRates.Select(Percent))} for the tax category '{_taxCategory.Name}'. Set the same rate in nop, on Configuration > Tax providers.");

        return (new OdooProductTax(rate, tax.PriceInclude, _nopPricesIncludeTax, _taxCategory.Id), null);
    }

    #endregion
}
```

### Change 7: What the sync asks for at the start of a run

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooProductTaxService.cs`
**Depends on:** change 6.

**ADD FILE** (whole file)

```csharp
namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Reads what the product sync needs to turn Odoo's prices into nop's: Odoo's taxes and nop's own tax settings.
/// </summary>
public interface IOdooProductTaxService
{
    /// <summary>
    /// Reads the taxes and settings once, for a whole sync run.
    /// </summary>
    /// <param name="nopStoreIds">The nop stores linked to Odoo</param>
    /// <returns>The rules that give each product its tax</returns>
    /// <remarks>
    /// Throws, so that the run stops before it writes a price, when Odoo's taxes cannot be read and when the stores
    /// disagree on <i>Prices include tax</i>: a product has one price in nop, whatever stores it is on.
    /// </remarks>
    Task<OdooProductTaxRules> LoadRulesAsync(IReadOnlyCollection<int> nopStoreIds);
}
```

### Change 8: Reads Odoo's taxes and nop's tax settings once per run

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooProductTaxService.cs`
**Depends on:** changes 2, 4, 6 and 7.

**ADD FILE** (whole file)

```csharp
using Microsoft.Extensions.DependencyInjection;
using Nop.Core;
using Nop.Core.Domain.Tax;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Plugins;
using Nop.Services.Tax;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <inheritdoc />
public class OdooProductTaxService : IOdooProductTaxService
{
    #region Fields

    private readonly IAddressService _addressService;
    private readonly IOdooApiService _odooApiService;
    private readonly IPluginService _pluginService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ISettingService _settingService;
    private readonly ITaxCategoryService _taxCategoryService;
    private readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OdooProductTaxService(
        IAddressService addressService,
        IOdooApiService odooApiService,
        IPluginService pluginService,
        IServiceProvider serviceProvider,
        ISettingService settingService,
        ITaxCategoryService taxCategoryService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _odooApiService = odooApiService;
        _pluginService = pluginService;
        _serviceProvider = serviceProvider;
        _settingService = settingService;
        _taxCategoryService = taxCategoryService;
        _settings = settings;
    }

    #endregion

    #region Utilities

    private async Task<List<OdooTaxResponse>> ReadOdooTaxesAsync()
    {
        try
        {
            return await _odooApiService.GetTaxesAsync();
        }
        catch (Exception ex)
        {
            throw new OdooApiException(
                $"Odoo's taxes (account.tax) could not be read, so no product was synced: their prices could be with or without tax. {ex.Message}", ex);
        }
    }

    /// <summary>
    /// The tax provider of a store: the active one, else the first installed, as nop chooses it.
    /// </summary>
    /// <remarks>
    /// Not through nop's <see cref="ITaxPluginManager"/>: the sync runs with no web request, and there nop builds a
    /// plugin from the application's root container, which keeps the provider's settings as they were the first time
    /// until the application restarts. This builds it in the sync's own scope, so it reads them as they are now.
    /// </remarks>
    private async Task<ITaxProvider> GetTaxProviderAsync(int storeId, string systemName)
    {
        var descriptors = await _pluginService.GetPluginDescriptorsAsync<ITaxProvider>(storeId: storeId);
        var descriptor = descriptors.FirstOrDefault(d => d.SystemName == systemName) ?? descriptors.FirstOrDefault();

        return descriptor == null
            ? null
            : (ITaxProvider)ActivatorUtilities.CreateInstance(_serviceProvider, descriptor.PluginType);
    }

    /// <summary>
    /// What nop charges for a tax category in a store, at the store's default tax address: the address nop uses for a
    /// customer who has none. Only a provider that sets rates by country needs it.
    /// </summary>
    private async Task<(decimal Rate, string Error)> GetNopRateAsync(int storeId, TaxSettings taxSettings, int taxCategoryId)
    {
        var provider = await GetTaxProviderAsync(storeId, taxSettings.ActiveTaxProviderSystemName);
        if (provider == null)
            return (0m, "no tax provider is installed.");

        var result = await provider.GetTaxRateAsync(new TaxRateRequest
        {
            Address = await _addressService.GetAddressByIdAsync(taxSettings.DefaultTaxAddressId),
            CurrentStoreId = storeId,
            TaxCategoryId = taxCategoryId
        });

        return result.Success
            ? (Math.Round(result.TaxRate, 4), null)
            : (0m, $"{string.Join("; ", result.Errors)}. A provider that sets rates by country needs the default tax address of Configuration > Settings > Tax settings.");
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<OdooProductTaxRules> LoadRulesAsync(IReadOnlyCollection<int> nopStoreIds)
    {
        var odooTaxes = await ReadOdooTaxesAsync();

        // With no store linked yet, the settings of all stores (0) answer
        var settingsByStore = new Dictionary<int, TaxSettings>();
        foreach (var storeId in nopStoreIds.DefaultIfEmpty(0).Distinct())
            settingsByStore[storeId] = await _settingService.LoadSettingAsync<TaxSettings>(storeId);

        var pricesIncludeTax = settingsByStore.Values.First().PricesIncludeTax;
        if (settingsByStore.Values.Any(settings => settings.PricesIncludeTax != pricesIncludeTax))
            throw new NopException(
                "The nop stores linked to Odoo differ in \"Prices include tax\" (Configuration > Settings > Tax settings), so no product was synced: a product has one price for every store. Set it the same in all of them.");

        var taxCategory = _settings.ProductTaxCategoryId > 0
            ? await _taxCategoryService.GetTaxCategoryByIdAsync(_settings.ProductTaxCategoryId)
            : null;
        if (taxCategory == null)
            return new OdooProductTaxRules(odooTaxes, pricesIncludeTax);

        var nopRates = new HashSet<decimal>();
        foreach (var (storeId, taxSettings) in settingsByStore)
        {
            var (rate, error) = await GetNopRateAsync(storeId, taxSettings, taxCategory.Id);
            if (error != null)
                return new OdooProductTaxRules(odooTaxes, pricesIncludeTax, taxCategory, nopRateError: error);

            nopRates.Add(rate);
        }

        return new OdooProductTaxRules(odooTaxes, pricesIncludeTax, taxCategory, nopRates);
    }

    #endregion
}
```

### Change 9: Registers the service

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/NopStartup.cs`
**Depends on:** changes 7 and 8.

**FIND** (line 25)

```csharp
        // Register ProductSyncService with required NopCommerce services
```

**REPLACE WITH**

```csharp
        // Odoo's taxes and nop's tax settings, which turn Odoo's prices into nop's
        services.AddScoped<IOdooProductTaxService, OdooProductTaxService>();

        // Register ProductSyncService with required NopCommerce services
```

### Change 10: The product sync converts every price and sets the product's tax

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`
**Depends on:** changes 5 to 8.

**FIND** (line 1991)

```csharp
        if (tally.Created + tally.Updated + tally.Skipped == 0)
```

**REPLACE WITH**

```csharp
        // Named in the log because a tax the API user may not read looks the same as no tax
        if (_untaxedProductNames.Count > 0)
            await _odooLog.InformationAsync(
                $"{_untaxedProductNames.Count} product(s) have no sales tax in Odoo and are sold without tax: {string.Join(", ", _untaxedProductNames.Take(50))}{(_untaxedProductNames.Count > 50 ? ", ..." : ".")}",
                logEventId, entityType: "ProductSync");

        if (tally.Created + tally.Updated + tally.Skipped == 0)
```

**FIND** (lines 1941–1942)

```csharp
        _productIdByOdooLink = await LoadOdooLinkedProductsAsync();

```

**REPLACE WITH**

```csharp
        _productIdByOdooLink = await LoadOdooLinkedProductsAsync();

        // Odoo's taxes and nop's tax settings: without them no price can be written, and the run stops here
        _taxRules = await _productTaxService.LoadRulesAsync(_nopStoreIdByOdooStoreId.Values.Distinct().ToList());
        await _odooLog.InformationAsync(_taxRules.Description, logEventId, entityType: "ProductSync");
        _untaxedProductNames.Clear();

```

**FIND** (line 1654)

```csharp
        combination.OverriddenPrice = variant.LstPrice > 0 ? (decimal)variant.LstPrice : combination.OverriddenPrice;
```

**REPLACE WITH**

```csharp
        combination.OverriddenPrice = variant.LstPrice > 0 ? tax.ToNopPrice(variant.LstPrice) : combination.OverriddenPrice;
```

**FIND** (line 1645)

```csharp
    private void UpdateExistingCombination(ProductAttributeCombination combination, ProductVariantResponse variant)
```

**REPLACE WITH**

```csharp
    private void UpdateExistingCombination(ProductAttributeCombination combination, ProductVariantResponse variant, OdooProductTax tax)
```

**FIND** (lines 1605–1612)

```csharp
                    logEventId, fullMessage: ex.ToString(), entityType: "Variant", odooEntityId: variant.Id);
                failed++;
            }
        }

        await _odooLog.InformationAsync($"_____Variant sync for {parentProduct.Name}: {synced} synced, {failed} failed",
            logEventId, entityType: "Product", nopEntityId: parentProduct.Id);
    }
```

**REPLACE WITH**

```csharp
                    logEventId, fullMessage: ex.ToString(), entityType: "Variant", odooEntityId: variant.Id);
                failed++;
                allSaved = false;
            }
        }

        await ClearPricesOfMissingVariantsAsync(logEventId, parentProduct, returnedIds);

        await _odooLog.InformationAsync($"_____Variant sync for {parentProduct.Name}: {synced} synced, {failed} failed",
            logEventId, entityType: "Product", nopEntityId: parentProduct.Id);

        return allSaved;
    }

    /// <summary>
    /// Clears the own price of the combinations made from Odoo variants that Odoo did not return, such as an archived
    /// size. Nothing updates that price any more, so it could be in another tax basis than the product. Without it nop
    /// charges the product's price plus the extras of its options, which is how Odoo prices a variant too.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="returnedIds">The combinations of the variants Odoo returned</param>
    private async Task ClearPricesOfMissingVariantsAsync(int logEventId, Product product, HashSet<int> returnedIds)
    {
        var missing = (await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id))
            .Where(combination => combination.OverriddenPrice.HasValue
                && !returnedIds.Contains(combination.Id)
                && IsLinkedToAnotherVariant(combination, link: null))
            .ToList();

        foreach (var combination in missing)
        {
            combination.OverriddenPrice = null;
            await _productAttributeService.UpdateProductAttributeCombinationAsync(combination);
        }

        if (missing.Count > 0)
            await _odooLog.InformationAsync(
                $"_____{missing.Count} variant(s) of {product.Name} are no longer in Odoo ({string.Join(", ", missing.Select(c => c.Sku))}): their own price was removed, and they cost the product's price plus the extras of their options.",
                logEventId, entityType: "Product", nopEntityId: product.Id);
    }
```

**FIND** (line 1592)

```csharp
                existingCombinations.Add(combination);
```

**REPLACE WITH**

```csharp
                existingCombinations.Add(combination);
                returnedIds.Add(combination.Id);
```

**FIND** (line 1586)

```csharp
                    OverriddenPrice = variant.LstPrice > 0 ? (decimal)variant.LstPrice : null,
```

**REPLACE WITH**

```csharp
                    OverriddenPrice = variant.LstPrice > 0 ? tax.ToNopPrice(variant.LstPrice) : null,
```

**FIND** (line 1559)

```csharp
                    UpdateExistingCombination(existingCombination, variant);
```

**REPLACE WITH**

```csharp
                    UpdateExistingCombination(existingCombination, variant, tax);
```

**FIND** (line 1558)

```csharp
                    // Update existing combination
```

**REPLACE WITH**

```csharp
                    // Update existing combination
                    returnedIds.Add(existingCombination.Id);
```

**FIND** (lines 1536–1538)

```csharp
        var failed = 0;

        // The product's combinations, loaded once; copied because the service may return a cached list.
```

**REPLACE WITH**

```csharp
        var failed = 0;
        var allSaved = true;
        var returnedIds = new HashSet<int>();

        // The product's combinations, loaded once; copied because the service may return a cached list.
```

**FIND** (lines 1532–1535)

```csharp
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup)
    {
        var synced = 0;
```

**REPLACE WITH**

```csharp
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup,
        OdooProductTax tax)
    {
        var synced = 0;
```

**FIND** (line 1528)

```csharp
    private async Task SyncProductVariantsAsync(int logEventId,
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Creates or updates a combination for each Odoo variant, and clears the price of the ones Odoo did not return.
    /// </summary>
    /// <returns>False when a variant could not be saved, so that the product is synced again on the next run. A variant
    /// whose attributes have no match in nop does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductVariantsAsync(int logEventId,
```

**FIND** (line 1468)

```csharp
                var (syncedChoice, choiceValue, choiceChanged) = await SyncPrintNameChoiceAsync(logEventId, product, odooProduct, choice, text, mappings);
```

**REPLACE WITH**

```csharp
                var (syncedChoice, choiceValue, choiceChanged) = await SyncPrintNameChoiceAsync(logEventId, product, odooProduct, choice, text, mappings, tax);
```

**FIND** (lines 1385–1386)

```csharp
    private async Task<(bool Succeeded, bool Changed)> SyncPrintNameAttributeAsync(int logEventId, Product product,
        OdooProductResponse odooProduct)
```

**REPLACE WITH**

```csharp
    private async Task<(bool Succeeded, bool Changed)> SyncPrintNameAttributeAsync(int logEventId, Product product,
        OdooProductResponse odooProduct, OdooProductTax tax)
```

**FIND** (lines 1330–1331)

```csharp
        // nop keeps a price adjustment to four decimals; more would read as a change on every run
        var price = Math.Round((decimal)odooValue.PriceExtra, 4);
```

**REPLACE WITH**

```csharp
        var price = tax.ToNopPrice(odooValue.PriceExtra);
```

**FIND** (lines 1297–1298)

```csharp
        Product product, OdooProductResponse odooProduct, ProductAttributeMapping choice, ProductAttributeMapping text,
        IList<ProductAttributeMapping> mappings)
```

**REPLACE WITH**

```csharp
        Product product, OdooProductResponse odooProduct, ProductAttributeMapping choice, ProductAttributeMapping text,
        IList<ProductAttributeMapping> mappings, OdooProductTax tax)
```

**FIND** (lines 1293–1294)

```csharp
    /// <param name="mappings">The product's mappings, as read before this step</param>
    /// <returns>The checkbox, its value, and whether anything changed. A null checkbox when the template has no value
```

**REPLACE WITH**

```csharp
    /// <param name="mappings">The product's mappings, as read before this step</param>
    /// <param name="tax">The product's tax, for the checkbox's price</param>
    /// <returns>The checkbox, its value, and whether anything changed. A null checkbox when the template has no value
```

**FIND** (line 1132)

```csharp
            PriceAdjustment = (decimal)odooValue.PriceExtra,
```

**REPLACE WITH**

```csharp
            PriceAdjustment = priceAdjustment,
```

**FIND** (lines 1124–1127)

```csharp
        if (existing != null)
            return existing;

        var nopValue = new ProductAttributeValue
```

**REPLACE WITH**

```csharp
        if (existing != null)
        {
            if (existing.PriceAdjustment != priceAdjustment || existing.PriceAdjustmentUsePercentage)
            {
                existing.PriceAdjustment = priceAdjustment;
                existing.PriceAdjustmentUsePercentage = false;
                await _productAttributeService.UpdateProductAttributeValueAsync(existing);
            }

            return existing;
        }

        var nopValue = new ProductAttributeValue
```

**FIND** (lines 1113–1119)

```csharp
    /// <summary>
    /// Finds an existing attribute value under a mapping, or creates one.
    /// </summary>
    private async Task<ProductAttributeValue> FindOrCreateAttributeValueAsync(
        int mappingId, ProductTemplateAttributeValueResponse odooValue)
    {
        var valueName = odooValue.Name ?? odooValue.DisplayName ?? "Unknown";
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// Finds an existing attribute value under a mapping, or creates one. Its price adjustment is the extra Odoo
    /// charges for the value, so an existing value follows it too.
    /// </summary>
    private async Task<ProductAttributeValue> FindOrCreateAttributeValueAsync(
        int mappingId, ProductTemplateAttributeValueResponse odooValue, OdooProductTax tax)
    {
        var valueName = odooValue.Name ?? odooValue.DisplayName ?? "Unknown";
        var priceAdjustment = tax.ToNopPrice(odooValue.PriceExtra);
```

**FIND** (line 1000)

```csharp
                await SyncProductVariantsAsync(logEventId, nopProduct, variants, templateAttrValues, attributeMappingLookup, attrValueLookup);
```

**REPLACE WITH**

```csharp
                return await SyncProductVariantsAsync(logEventId, nopProduct, variants, templateAttrValues, attributeMappingLookup, attrValueLookup, tax);
```

**FIND** (line 948)

```csharp
                        var nopValue = await FindOrCreateAttributeValueAsync(nopMapping.Id, odooValue);
```

**REPLACE WITH**

```csharp
                        var nopValue = await FindOrCreateAttributeValueAsync(nopMapping.Id, odooValue, tax);
```

**FIND** (lines 902–904)

```csharp
                await _odooLog.InformationAsync($"_____No attribute lines found for product {odooProduct.Id}",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);
                return true;
```

**REPLACE WITH**

```csharp
                await _odooLog.InformationAsync($"_____No attribute lines found for product {odooProduct.Id}",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);
                await ClearPricesOfMissingVariantsAsync(logEventId, nopProduct, []);
                return true;
```

**FIND** (lines 888–890)

```csharp
            await _odooLog.InformationAsync($"_____No attributes or variants for product {nopProduct.Name}",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            return true;
```

**REPLACE WITH**

```csharp
            await _odooLog.InformationAsync($"_____No attributes or variants for product {nopProduct.Name}",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            await ClearPricesOfMissingVariantsAsync(logEventId, nopProduct, []);
            return true;
```

**FIND** (line 884)

```csharp
    private async Task<bool> SyncAttributesAndVariants(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
```

**REPLACE WITH**

```csharp
    private async Task<bool> SyncAttributesAndVariants(int logEventId, Product nopProduct, OdooProductResponse odooProduct, OdooProductTax tax)
```

**FIND** (lines 881–883)

```csharp
    /// <returns>False when the step failed as a whole (the error is logged); the product must then not
    /// be recorded as synced, or the next run would skip it as unchanged and its attributes and
    /// variants would never be created.</returns>
```

**REPLACE WITH**

```csharp
    /// <returns>False when the step failed as a whole, or for one of the variants (the error is logged); the product
    /// must then not be recorded as synced, or the next run would skip it as unchanged and what failed would never be
    /// created, or would keep a price from before the product's tax was known.</returns>
```

**FIND** (lines 842–843)

```csharp
        product.Price = odooProduct.ListPrice > 0 ? (decimal)odooProduct.ListPrice : product.Price;
        product.OldPrice = odooProduct.CompareListPrice > 0 ? (decimal)odooProduct.CompareListPrice : product.OldPrice;
```

**REPLACE WITH**

```csharp
        product.Price = odooProduct.ListPrice > 0 ? tax.ToNopPrice(odooProduct.ListPrice) : product.Price;
        product.OldPrice = odooProduct.CompareListPrice > 0 ? tax.ToNopPrice(odooProduct.CompareListPrice) : product.OldPrice;
        tax.ApplyTo(product);
```

**FIND** (lines 828–834)

```csharp
        product.MarkAsNewEndDateTimeUtc = product.CreatedOnUtc.AddMonths(1);

        return product;
    }

    private async Task UpdateExistingProduct(int logEventId, Product product, OdooProductResponse odooProduct)
    {
```

**REPLACE WITH**

```csharp
        product.MarkAsNewEndDateTimeUtc = product.CreatedOnUtc.AddMonths(1);
        tax.ApplyTo(product);

        return product;
    }

    private async Task UpdateExistingProduct(int logEventId, Product product, OdooProductResponse odooProduct, OdooProductTax tax)
    {
```

**FIND** (lines 794–795)

```csharp
            Price = odooProduct.ListPrice > 0 ? (decimal)odooProduct.ListPrice : decimal.Zero,
            OldPrice = odooProduct.CompareListPrice > 0 ? (decimal)odooProduct.CompareListPrice : 0m,
```

**REPLACE WITH**

```csharp
            Price = odooProduct.ListPrice > 0 ? tax.ToNopPrice(odooProduct.ListPrice) : decimal.Zero,
            OldPrice = odooProduct.CompareListPrice > 0 ? tax.ToNopPrice(odooProduct.CompareListPrice) : 0m,
```

**FIND** (lines 788–789)

```csharp
    private Product MapOdooToNopProduct(OdooProductResponse odooProduct, string odooSku)
    {
```

**REPLACE WITH**

```csharp
    private Product MapOdooToNopProduct(OdooProductResponse odooProduct, string odooSku, OdooProductTax tax)
    {
```

**FIND** (lines 656–657)

```csharp
    private Task SaveProductSyncMarkerAsync(Product product, OdooProductResponse odooProduct) =>
        _genericAttributeService.SaveAttributeAsync(product, OdooProductSyncMarkerAttribute, GetSyncMarker(odooProduct));
```

**REPLACE WITH**

```csharp
    private Task SaveProductSyncMarkerAsync(Product product, OdooProductResponse odooProduct, OdooProductTax tax) =>
        _genericAttributeService.SaveAttributeAsync(product, OdooProductSyncMarkerAttribute, GetSyncMarker(odooProduct, tax));
```

**FIND** (lines 645–650)

```csharp
    /// The change marker for an Odoo template: <c>estore_sync_revision|write_date</c>. What bumps the
    /// revision is configured in Odoo and not guaranteed to cover every edit; write_date is maintained
    /// by the ORM on every write, so the pair only matches when neither has moved.
    /// </summary>
    private static string GetSyncMarker(OdooProductResponse odooProduct) =>
        $"{odooProduct.SyncRevision}|{odooProduct.WriteDate}";
```

**REPLACE WITH**

```csharp
    /// The change marker for an Odoo template: <c>estore_sync_revision|write_date|tax</c>. What bumps the
    /// revision is configured in Odoo and not guaranteed to cover every edit; write_date is maintained
    /// by the ORM on every write, so the pair only matches when neither has moved. A tax's rate, whether prices
    /// include it, and nop's own tax settings change without touching the product, so the tax is part of the marker.
    /// </summary>
    internal static string GetSyncMarker(OdooProductResponse odooProduct, OdooProductTax tax) =>
        $"{odooProduct.SyncRevision}|{odooProduct.WriteDate}|{tax.Marker}";
```

**FIND** (line 482)

```csharp
            await SaveProductSyncMarkerAsync(product, odooProduct);
```

**REPLACE WITH**

```csharp
            await SaveProductSyncMarkerAsync(product, odooProduct, tax);
```

**FIND** (lines 475–476)

```csharp
    private async Task SyncVisibilityAndMarkSyncedAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        bool attributesSynced)
```

**REPLACE WITH**

```csharp
    private async Task SyncVisibilityAndMarkSyncedAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        OdooProductTax tax, bool attributesSynced)
```

**FIND** (lines 472–473)

```csharp
    /// (<paramref name="attributesSynced"/>). Otherwise the marker is left as it was, so the product is
    /// re-processed on the next run (it stays restricted meanwhile; both visibility steps fail closed).
```

**REPLACE WITH**

```csharp
    /// (<paramref name="attributesSynced"/>). Otherwise the product has no marker, so it is
    /// re-processed on the next run (it stays restricted meanwhile; both visibility steps fail closed).
```

**FIND** (line 453)

```csharp
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, attributesCreated && printNameCreated);
```

**REPLACE WITH**

```csharp
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, tax, attributesCreated && printNameCreated);
```

**FIND** (lines 446–447)

```csharp
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct)).Succeeded;
```

**REPLACE WITH**

```csharp
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct, tax)).Succeeded;
```

**FIND** (line 429)

```csharp
            var product = MapOdooToNopProduct(odooProduct, odooSku);
```

**REPLACE WITH**

```csharp
            var product = MapOdooToNopProduct(odooProduct, odooSku, tax);
```

**FIND** (lines 420–423)

```csharp
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct)).Succeeded;
                await SyncProductCategory(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, attributesSynced && printNameSynced);
```

**REPLACE WITH**

```csharp
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                await SyncProductCategory(logEventId, existingProduct, odooProduct);
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax, attributesSynced && printNameSynced);
```

**FIND** (line 417)

```csharp
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct);
```

**REPLACE WITH**

```csharp
                // Without a marker until every step is done: one that stops halfway is synced again on the next run, even when
                // the tax settings are by then the ones the old marker was saved with
                await _genericAttributeService.SaveAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute, null);
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct, tax);
```

**FIND** (lines 382–389)

```csharp
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct);

                    // Odoo decides what is published and what is shipped (its product type), so a product changed in
                    // NOP follows Odoo again without a full resync.
                    var shipped = IsShipped(odooProduct.Type);
                    if (!existingProduct.Published || existingProduct.IsShipEnabled != shipped)
                    {
                        var changes = new List<string>();
```

**REPLACE WITH**

```csharp
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax);

                    // Odoo decides what is published, what is shipped (its product type) and what is taxed, so a product
                    // changed in NOP follows Odoo again without a full resync.
                    var shipped = IsShipped(odooProduct.Type);
                    var taxChanged = tax.ApplyTo(existingProduct);
                    if (!existingProduct.Published || existingProduct.IsShipEnabled != shipped || taxChanged)
                    {
                        var changes = new List<string>();
                        if (taxChanged)
                            changes.Add(tax.Rate == 0m ? "marked as tax exempt: it has no sales tax in Odoo" : "given its tax category again");
```

**FIND** (lines 368–374)

```csharp
                return await UnpublishProductOnNoStoreAsync(logEventId, existingProduct, odooProduct);

            if (existingProduct != null)
            {
                // Incremental: skip only when BOTH the revision and write_date match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
                var currentMarker = GetSyncMarker(odooProduct);
```

**REPLACE WITH**

```csharp
                return await UnpublishProductOnNoStoreAsync(logEventId, existingProduct, odooProduct);

            // No price is written without knowing its tax: the product stays as it is, and is tried again on every run
            var (tax, taxProblem) = _taxRules.Resolve(odooProduct.TaxesId, odooProduct.Type);
            if (taxProblem != null)
            {
                await _odooLog.ErrorAsync($"Product '{odooProduct.Name}' (SKU {odooSku}) not synced: {taxProblem}",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct?.Id);
                return SyncOutcome.Skipped;
            }

            if (tax.Rate == 0m)
                _untaxedProductNames.Add(odooProduct.Name);

            if (existingProduct != null)
            {
                // Incremental: skip only when the revision, the write_date and the tax all match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
                var currentMarker = GetSyncMarker(odooProduct, tax);
```

**FIND** (lines 143–144)

```csharp
        _productAttributeParser = productAttributeParser;
        _settings = settings;
```

**REPLACE WITH**

```csharp
        _productAttributeParser = productAttributeParser;
        _productTaxService = productTaxService;
        _settings = settings;
```

**FIND** (lines 125–126)

```csharp
        IProductAttributeParser productAttributeParser,
        OdooSettings settings)
```

**REPLACE WITH**

```csharp
        IProductAttributeParser productAttributeParser,
        IOdooProductTaxService productTaxService,
        OdooSettings settings)
```

**FIND** (line 96)

```csharp
    /// (<c>estore_sync_revision|write_date</c>, see <see cref="GetSyncMarker"/>).
```

**REPLACE WITH**

```csharp
    /// (<c>estore_sync_revision|write_date|tax</c>, see <see cref="GetSyncMarker"/>).
```

**FIND** (lines 66–67)

```csharp
    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// What gives each product its tax, read from Odoo and nop at the start of each run.
    /// </summary>
    private OdooProductTaxRules _taxRules;

    /// <summary>
    /// The products of the run that have no sales tax in Odoo, for the line that names them in the log.
    /// </summary>
    private readonly List<string> _untaxedProductNames = new();

    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
```

**FIND** (lines 40–41)

```csharp
    private readonly IProductAttributeParser _productAttributeParser;
    private readonly OdooSettings _settings;
```

**REPLACE WITH**

```csharp
    private readonly IProductAttributeParser _productAttributeParser;
    private readonly IOdooProductTaxService _productTaxService;
    private readonly OdooSettings _settings;
```

### Change 11: The texts of the new setting

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Infrastructure/OdooLocaleResources.cs`
**Depends on:** nothing.

**FIND** (line 50)

```csharp
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
```

**REPLACE WITH**

```csharp
        [$"{Prefix}.Fields.ProductTaxCategoryId"] = "Tax category of taxed products",
        [$"{Prefix}.Fields.ProductTaxCategoryId.Hint"] = "The nop tax category (e.g. GST) the product sync gives every product Odoo charges sales tax on. Its rate in nop (Configuration > Tax providers) must be the rate of the tax in Odoo. The sync reads from Odoo whether a product's price already includes the tax, and adds it or takes it out to match nop's \"Prices include tax\". A taxed product is not synced while no category is chosen or the rates differ; the sync log says which. A product without sales tax in Odoo is marked tax exempt.",
        [$"{Prefix}.Fields.ProductTaxCategoryId.None"] = "None (taxed products are not synced)",
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
```

### Change 12: The setting on the Settings page's model

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Models/ConfigurationModel.cs`
**Depends on:** nothing.

**FIND** (lines 103–104)

```csharp
    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The nop tax category of products Odoo charges sales tax on; 0 when none is chosen.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ProductTaxCategoryId")]
    public int ProductTaxCategoryId { get; init; }

    /// <summary>
    /// The tax categories to choose from, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableTaxCategories { get; set; } = new List<SelectListItem>();

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
```

### Change 13: Fills and saves the setting

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Controllers/OdooAdminController.cs`
**Depends on:** changes 4 and 12.

**FIND** (line 336)

```csharp
        settings.PrintNameProductAttributeId = Math.Max(model.PrintNameProductAttributeId, 0);
```

**REPLACE WITH**

```csharp
        settings.ProductTaxCategoryId = Math.Max(model.ProductTaxCategoryId, 0);
        settings.PrintNameProductAttributeId = Math.Max(model.PrintNameProductAttributeId, 0);
```

**FIND** (line 302)

```csharp
            // The attribute lists are not posted back; without them the dropdowns would come back empty
```

**REPLACE WITH**

```csharp
            // The lists are not posted back; without them the dropdowns would come back empty
            model.AvailableTaxCategories = await PrepareAvailableTaxCategoriesAsync();
```

**FIND** (lines 186–187)

```csharp
        MarkDeliveredAfterDays = settings.MarkDeliveredAfterDays,
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
```

**REPLACE WITH**

```csharp
        MarkDeliveredAfterDays = settings.MarkDeliveredAfterDays,
        ProductTaxCategoryId = settings.ProductTaxCategoryId,
        AvailableTaxCategories = await PrepareAvailableTaxCategoriesAsync(),
        PrintNameProductAttributeId = settings.PrintNameProductAttributeId,
```

**FIND** (lines 163–164)

```csharp
    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
```

**REPLACE WITH**

```csharp
    /// <summary>
    /// The tax categories the product sync can give taxed products, "None" (0) first.
    /// </summary>
    protected async Task<IList<SelectListItem>> PrepareAvailableTaxCategoriesAsync()
    {
        var items = new List<SelectListItem>
        {
            new() { Text = await _localizationService.GetResourceAsync(TaxCategoryNoneResource), Value = "0" }
        };

        foreach (var taxCategory in await _taxCategoryService.GetAllTaxCategoriesAsync())
            items.Add(new SelectListItem { Text = taxCategory.Name, Value = taxCategory.Id.ToString() });

        return items;
    }

    /// <summary>
    /// The Configure page model from the saved settings, dates in the admin's time zone. The API key itself never
```

**FIND** (lines 91–92)

```csharp
        _apiKeyProtector = apiKeyProtector;
        _settingService = settingService;
```

**REPLACE WITH**

```csharp
        _apiKeyProtector = apiKeyProtector;
        _taxCategoryService = taxCategoryService;
        _settingService = settingService;
```

**FIND** (lines 86–87)

```csharp
        IOdooApiKeyProtector apiKeyProtector)
    {
```

**REPLACE WITH**

```csharp
        IOdooApiKeyProtector apiKeyProtector,
        ITaxCategoryService taxCategoryService)
    {
```

**FIND** (lines 63–64)

```csharp
    protected readonly IOdooApiKeyProtector _apiKeyProtector;

```

**REPLACE WITH**

```csharp
    protected readonly IOdooApiKeyProtector _apiKeyProtector;
    protected readonly ITaxCategoryService _taxCategoryService;

```

**FIND** (line 47)

```csharp
    /// <summary>The "None" entry of the "add a name" checkbox attribute's list</summary>
```

**REPLACE WITH**

```csharp
    /// <summary>The "None" entry of the tax category list</summary>
    protected const string TaxCategoryNoneResource = "Integration.Odoo.Fields.ProductTaxCategoryId.None";

    /// <summary>The "None" entry of the "add a name" checkbox attribute's list</summary>
```

**FIND** (line 19)

```csharp
using Nop.Services.Stores;
```

**REPLACE WITH**

```csharp
using Nop.Services.Stores;
using Nop.Services.Tax;
```

### Change 14: Shows the setting, first in the "Products from Odoo" card

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Views/OdooAdmin/Configure.cshtml`
**Depends on:** changes 11 and 12.

**FIND** (lines 179–183)

```cshtml
                            <p>
                                The product sync gives each product the print name option Odoo sets on it: a text box for the name to print, optional or required, or none. An optional print name can also cost extra in Odoo: with an "add a name" attribute chosen, the product gets a checkbox priced at that extra, and the name box shows when it is ticked.
                            </p>
                            <hr />

```

**REPLACE WITH**

```cshtml
                            <p>
                                The product sync turns Odoo's prices into nop's, with or without tax as nop keeps them, and gives each taxed product the tax category below.
                            </p>
                            <p>
                                The product sync gives each product the print name option Odoo sets on it: a text box for the name to print, optional or required, or none. An optional print name can also cost extra in Odoo: with an "add a name" attribute chosen, the product gets a checkbox priced at that extra, and the name box shows when it is ticked.
                            </p>
                            <hr />

                            <div class="form-group row">
                                <div class="col-md-3">
                                    <nop-label asp-for="ProductTaxCategoryId" />
                                </div>
                                <div class="col-md-9">
                                    <nop-select asp-for="ProductTaxCategoryId" asp-items="Model.AvailableTaxCategories" />
                                </div>
                            </div>

```

### Change 15: The version, so that the update installs the texts

**File:** `Plugins/Nop.Plugin.Integration.Odoo/plugin.json`
**Depends on:** nothing.

**FIND** (line 5)

```json
  "Version": "2026_12_22_DATA_2.5",
```

**REPLACE WITH**

```json
  "Version": "2026_12_23_DATA_2.6",
```

---

## 6. Tests

### 6.1 Done in the trial copy

- The solution's plugins and the test project build without errors; the changed Settings view compiles.
- Unit tests: **2,354 pass**, 0 fail (913 without CW.Core's, 1,441 of CW.Core).
- New: `OdooProductTaxTests` (conversion, marker, which tax a product has), `OdooProductTaxServiceTests` (what is read, and
  when a run stops) and `ProductSyncTaxTests` (whole sync runs against a fake Odoo).
- The new tests were checked by breaking the code in seven places; each time at least one failed.
- An independent review of the spec and the code found eleven points. The ones in the sync are fixed, the others are in §4
  and §7.
- I add the three test files to `Tests/CW.Tests` when you approve; they do not compile without the changes.

### 6.2 On the dev site

Side effects: one new nop tax category *GST (Odoo staging)* at 15%; the eight synced products change price (§1); two test
orders and their sales orders on staging. T7, T8 and T9 change a tax setting and put it back. The category and the setting
stay, or the products would stop syncing.

| # | Do | Expect |
|---|---|---|
| T0 | Open *Odoo › Settings* | *Tax category of taxed products* is first under "Products from Odoo", on "None (taxed products are not synced)" |
| T1 | *Run Diagnostics* | A line `account.tax`: "Allowed: read". `product.template` still passes |
| T2 | Product sync with no category chosen | A line "No nop tax category is chosen", then eight errors "not synced… no nop tax category is chosen"; no price changed; the run completes |
| T3 | Create the category without a rate, choose it, sync | Eight errors "is 15%, but nop charges 0%" |
| T4 | Set the rate to 15%, sync | Eight updated. Jacket and its variants 105.248, category set, not exempt. The product page shows $105.25 |
| T5 | Sync again | Eight skipped as unchanged |
| T6 | Give the jacket another tax category in nop, sync | One updated: "given its tax category again"; the price stays |
| T7 | Untick *Prices include tax* for one linked store only, sync | The run stops with one error that names the setting; no price changed |
| T8 | Untick it for all stores, sync; tick it again, sync | Prices without tax (91.52), and the shop still shows $105.25; then 105.248 again |
| T9 | Switch the tax provider to rates by country, sync; switch back, sync | Eight errors "nop charges 0%" (saving the tax settings in T8 made a blank default tax address), **without a restart**; then unchanged |
| T10 | A plain order of 1 jacket by a customer in a branch, sent to Odoo | nop: $105.25, of which $13.73 GST. Odoo: unit price $91.52, line total $105.25 |
| T11 | A packname order of 2 jackets with subsidy, sent to Odoo | The subsidy pays the amount with GST; Odoo gets $91.52 each |

---

## 7. To do on each site before the first sync (goes into the reference)

1. *Configuration › Tax categories*: add "GST".
2. *Configuration › Tax providers*: give it Odoo's rate (10%), as a **fixed rate**. If a site needs rates by country, set
   *Tax based on* to the default address in *Tax settings*, and give that address its country.
3. *Tax settings*: *Tax display type* on "Including tax" (a new nop site has "Excluding tax", and would show $91.52), and
   *Prices include tax* the same in every linked store. If shipping carries GST, choose the GST category as
   its tax category too; on the dev site it has none.
4. *Odoo › Settings*: choose "GST" as *Tax category of taxed products*. Run Diagnostics: `account.tax` must be allowed.
5. Run the product sync and read its log, the line of products without tax included.

---

## 8. Documents, when it closes

Odoo reference: §4.6 (the tax paragraph), a new §12 (this design and §7), §7 (P14 closed for the "not included" case, its
AUD check and the question of §4 kept open; P34 added). Subsidy and packname open items: the GST of a discounted order. Integration guide, next-chat starter, the manager's questions
(GST) and the `CLAUDE.md` row. This spec then moves to `Deprecated/`.

---

## 9. The dev-site run, and one fix

### 9.1 Results (2026-12-23)

Odoo's staging had expired, so the run used a small stand-in on this computer. It answered with the eight products as they
were last read from staging, and a 15% tax not included in the price. It read the orders nop sent and refused them, so
nothing was imported.

| # | Result |
|---|---|
| T0 to T4 | Pass. T1 on nop's side only: the real access to `account.tax` waits for the new staging |
| T5 | **Failed, then passed.** The first repeat updated all eight products again, with the same prices; the second skipped them. Fixed by §9.2 and retested |
| T6 to T9 | Pass. T9's rate change reached the sync without a restart |
| T10 | Pass in nop: order 6084, $105.25, of which $13.73 GST; nop sent a unit price of 91.52 |
| T11 | Pass in nop: order 6085, subsidy $210.50 for two jackets; nop sent 91.52 each |

Still to do on the new staging: Run Diagnostics, one product sync, and sending one plain and one packname order, to see
Odoo's own totals. Orders 6084 and 6085 cannot be used: they are in store 1, which was linked for the test only.

For §7: nop refuses to save *Tax settings* for all stores until the default tax address has a postcode (*Zip / postal code
is required*). Enter one before saving.

### 9.2 The fix

Before it updates a product, the sync deletes the product's change marker, so that a sync that stops halfway is done
again. It saves the new marker at the end. Outside a web request nop keeps the product's attributes as it first read them,
so that save updates the row just deleted, and no marker is stored. The product is then fully synced once more on the next
run. No price is wrong. The sync now overwrites the marker with a value that never matches, in place of deleting it.

An independent review found the fix correct. The unit tests now copy nop's behaviour: two of them fail without the fix,
and all 2,354 pass with it. No version change: nothing is installed.

### Change 16: The comment on when a marker is saved

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, line 503. Depends on: nothing.

**FIND**

```csharp
    /// (<paramref name="attributesSynced"/>). Otherwise the product has no marker, so it is
```

**REPLACE WITH**

```csharp
    /// (<paramref name="attributesSynced"/>). Otherwise no matching marker is saved, so it is
```

### Change 17: The old marker is overwritten, not deleted

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, lines 445–447. Depends on: change 18.

**FIND**

```csharp
                // Without a marker until every step is done: one that stops halfway is synced again on the next run, even when
                // the tax settings are by then the ones the old marker was saved with
                await _genericAttributeService.SaveAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute, null);
```

**REPLACE WITH**

```csharp
                // No marker that can match until every step is done: a sync that stops halfway is done again on the next run,
                // even when the tax settings are by then the ones the old marker was saved with. The old marker is overwritten,
                // not deleted: outside a web request nop keeps the product's attributes as first read, so a marker saved after
                // a delete in the same run would update a row that is gone
                if (!string.IsNullOrEmpty(storedMarker))
                    await _genericAttributeService.SaveAttributeAsync(existingProduct, OdooProductSyncMarkerAttribute, UnfinishedSyncMarker);
```

### Change 18: The value that never matches

`Plugins/Nop.Plugin.Integration.Odoo/Services/ProductSyncService.cs`, line 109. Depends on: nothing.

**FIND**

```csharp
    private const string OdooProductSyncMarkerAttribute = "Odoo.ProductSyncMarker";
```

**REPLACE WITH**

```csharp
    private const string OdooProductSyncMarkerAttribute = "Odoo.ProductSyncMarker";

    /// <summary>
    /// The marker of a product whose sync has started and not finished: it matches no product, so the next run syncs it again.
    /// </summary>
    private const string UnfinishedSyncMarker = "unfinished";
```

`Tests/CW.Tests/Integration.Odoo/ProductSyncTaxTests.cs` changes with it; I put it in when the fix is applied.

**Retest (2026-12-23, after a rebuild, with the stand-in):** *Prices include tax* unticked, two syncs: eight updated, then
eight skipped. Ticked again, two syncs: eight updated, then eight skipped. Prices as before the retest.

### 9.3 An older gap the review found

When a product's category or main image cannot be saved, the error is logged but the product is still marked as synced. It
stays without its category or image until it changes in Odoo. This was so before this change. It goes to the open list of
the Odoo reference, with P34.
