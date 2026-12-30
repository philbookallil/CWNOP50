using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// An option products can have, such as a size or a colour (<c>product.attribute</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductAttributeResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("create_variant")]
    public string CreateVariant { get; set; }

    [JsonPropertyName("display_type")]
    public string DisplayType { get; set; }

    [JsonPropertyName("sequence")]
    public int Sequence { get; set; }

    [JsonPropertyName("attribute_line_ids")]
    public List<int> AttributeLineIds { get; set; }

    [JsonPropertyName("visibility")]
    public string Visibility { get; set; }
}
