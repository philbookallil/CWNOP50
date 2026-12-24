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
