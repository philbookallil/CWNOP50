using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// A product (<c>product.template</c>), read by <see cref="Services.OdooApiService.FetchProductsAsync"/>. An archived product is
/// read with its id and internal reference only.
/// Odoo sends only the fields the request names, so each property here is a field the request asks for.
/// </summary>
public class OdooProductResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [JsonPropertyName("image_1920")]
    [JsonConverter(typeof(OdooBinaryJsonConverter))]
    public string Image1920 { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("description")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Description { get; set; }

    [JsonPropertyName("description_sale")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DescriptionSale { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("categ_id")]
    public Many2One CategId { get; set; }

    [JsonPropertyName("list_price")]
    public double ListPrice { get; set; }

    [JsonPropertyName("weight")]
    public double Weight { get; set; }

    [JsonPropertyName("sale_ok")]
    public bool SaleOk { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("attribute_line_ids")]
    public List<int> AttributeLineIds { get; set; }

    [JsonPropertyName("product_variant_ids")]
    public List<int> ProductVariantIds { get; set; }

    [JsonPropertyName("product_variant_count")]
    public int ProductVariantCount { get; set; }

    [JsonPropertyName("barcode")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Barcode { get; set; }

    [JsonPropertyName("default_code")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DefaultCode { get; set; }

    [JsonPropertyName("create_date")]
    public string CreateDate { get; set; }

    [JsonPropertyName("write_date")]
    public string WriteDate { get; set; }

    [JsonPropertyName("taxes_id")]
    public List<int> TaxesId { get; set; }

    [JsonPropertyName("website_description")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string WebsiteDescription { get; set; }

    [JsonPropertyName("description_ecommerce")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DescriptionEcommerce { get; set; }

    [JsonPropertyName("compare_list_price")]
    public double CompareListPrice { get; set; }

    // ── eStore addon fields ──────────────────────────────────────────────

    /// <summary>Many-to-many ids of the stores this product is limited to (→ estore.store).</summary>
    [JsonPropertyName("estore_ids")]
    public List<int> StoreIds { get; set; } = new();

    /// <summary>Many-to-many ids of the departments this product belongs to; the archived ones when it has no other (→ estore.department).</summary>
    [JsonPropertyName("estore_department_ids")]
    public List<int> DepartmentIds { get; set; } = new();

    /// <summary>Change counter — used for incremental sync (stored per product as a generic attribute).</summary>
    [JsonPropertyName("estore_sync_revision")]
    public int SyncRevision { get; set; }

    /// <summary>
    /// Whether the customer can type a name to print: <c>none</c>, <c>optional</c> or <c>required</c>; null when Odoo
    /// sends it empty.
    /// </summary>
    [JsonPropertyName("estore_print_name")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string PrintName { get; set; }
}
