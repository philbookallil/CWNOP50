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
