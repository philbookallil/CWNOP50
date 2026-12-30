using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// One value an option has on one product, such as a size with its extra price
/// (<c>product.template.attribute.value</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductTemplateAttributeValueResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("ptav_active")]
    public bool PtavActive { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("price_extra")]
    public double PriceExtra { get; set; }

    [JsonPropertyName("attribute_id")]
    public Many2One Attribute { get; set; }

    [JsonPropertyName("html_color")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string HtmlColor { get; set; }
}
