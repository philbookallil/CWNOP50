using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// One option of one product (<c>product.template.attribute.line</c>).
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class ProductTemplateAttributeLineResponse
{
    [JsonPropertyName("attribute_id")]
    public Many2One Attribute { get; set; }
}
