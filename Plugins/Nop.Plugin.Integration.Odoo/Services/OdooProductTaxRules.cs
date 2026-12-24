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
