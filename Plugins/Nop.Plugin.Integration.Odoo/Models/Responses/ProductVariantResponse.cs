using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// A variant of a product (<c>product.product</c>), read by <see cref="Services.OdooApiService.GetProductVariantsAsync"/>.
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductVariantResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("lst_price")]
    public double LstPrice { get; set; }

    [JsonPropertyName("default_code")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DefaultCode { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("barcode")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Barcode { get; set; }

    [JsonPropertyName("product_template_attribute_value_ids")]
    public List<int> ProductTemplateAttributeValueIds { get; set; }

    [JsonPropertyName("image_variant_1920")]
    [JsonConverter(typeof(OdooBinaryJsonConverter))]
    public string ImageVariant1920 { get; set; }

    [JsonPropertyName("qty_available")]
    public double QuantityAvailable { get; set; }
}
