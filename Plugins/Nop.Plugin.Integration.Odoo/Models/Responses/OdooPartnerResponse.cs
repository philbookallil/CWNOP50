using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// Maps the fields returned by Odoo's res.partner model used for companies,
/// contacts, and delivery addresses.
/// </summary>
public class OdooPartnerResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    /// <summary>
    /// The contact's name; null when it has none. Odoo requires a name only of a contact of type "contact", so a delivery
    /// address can be saved without one.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Name { get; set; }

    [JsonPropertyName("street")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Street { get; set; }

    [JsonPropertyName("street2")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Street2 { get; set; }

    [JsonPropertyName("city")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string City { get; set; }

    [JsonPropertyName("zip")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Zip { get; set; }

    /// <summary>
    /// State/province as a Many2One [id, name] pair. False when not set.
    /// </summary>
    [JsonPropertyName("state_id")]
    public Many2One StateId { get; set; }

    /// <summary>
    /// Country as a Many2One [id, name] pair. False when not set.
    /// </summary>
    [JsonPropertyName("country_id")]
    public Many2One CountryId { get; set; }

    [JsonPropertyName("phone")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Phone { get; set; }

    [JsonPropertyName("email")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Email { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    /// <summary>
    /// The eStore address type (<c>branch_extra</c>, <c>packname</c>, …) of a contact the eStore made as one of its own
    /// delivery addresses; null for any other contact, and when the field was not read (Odoo sends <c>false</c> when
    /// it is empty).
    /// </summary>
    [JsonPropertyName(OdooConstants.PartnerAddressTypeField)]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string AddressType { get; set; }
}
