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
