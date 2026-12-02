using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// The parts of Odoo's order status answer (<c>estore_import_order</c>, <c>estore_order_status</c>) the order send
/// reads. The whole answer is kept as Odoo sent it (<c>OdooOrderSend.StatusJson</c>); what a page shows is read from
/// there.
/// </summary>
public class OdooOrderStatusResponse
{
    [JsonPropertyName("order_number")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string OrderNumber { get; set; }

    /// <summary>False when Odoo has no order with the number: not sent yet, or the send failed.</summary>
    [JsonPropertyName("found")]
    public bool Found { get; set; }

    /// <summary>The version of the contract Odoo answers by; null when it does not say.</summary>
    [JsonPropertyName("contract_version")]
    [JsonConverter(typeof(OdooOptionalIntJsonConverter))]
    public int? ContractVersion { get; set; }

    /// <summary>One entry per Odoo sales order: a branch and a destination.</summary>
    [JsonPropertyName("branches")]
    public List<OdooOrderStatusBranch> Branches { get; set; } = new();

    /// <summary>Posted invoices and credit notes.</summary>
    [JsonPropertyName("invoices")]
    public List<OdooOrderStatusInvoice> Invoices { get; set; } = new();
}

/// <summary>
/// One Odoo sales order of a nop order.
/// </summary>
public class OdooOrderStatusBranch
{
    /// <summary>The sales order reference, e.g. S00231.</summary>
    [JsonPropertyName("sale_order")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string SaleOrder { get; set; }

    /// <summary><c>sale</c> confirmed, <c>cancel</c> cancelled.</summary>
    [JsonPropertyName("state")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string State { get; set; }

    /// <summary><c>pending</c>, <c>partial</c>, <c>full</c>, or null when there is nothing to deliver.</summary>
    [JsonPropertyName("delivery_status")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string DeliveryStatus { get; set; }

    /// <summary>The destination key the send gave.</summary>
    [JsonPropertyName("destination")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Destination { get; set; }
}

/// <summary>
/// A posted invoice or credit note of a nop order.
/// </summary>
public class OdooOrderStatusInvoice
{
    [JsonPropertyName("number")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Number { get; set; }

    /// <summary><c>invoice</c> or a credit note.</summary>
    [JsonPropertyName("type")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Type { get; set; }

    [JsonPropertyName("state")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string State { get; set; }

    /// <summary>The sales orders the invoice covers.</summary>
    [JsonPropertyName("branch_orders")]
    public List<string> BranchOrders { get; set; } = new();
}

/// <summary>
/// Reads an optional Odoo number: a number, a number in a string, or null when Odoo sends <c>false</c>, <c>null</c> or
/// anything else, so an answer is never refused for the shape of a field the send only notes.
/// </summary>
public class OdooOptionalIntJsonConverter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetInt32(out var number) ? number : null;
            case JsonTokenType.String:
                return int.TryParse(reader.GetString(), out var parsed) ? parsed : null;
            case JsonTokenType.StartObject:
            case JsonTokenType.StartArray:
                reader.Skip();
                return null;
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value is int number)
            writer.WriteNumberValue(number);
        else
            writer.WriteNullValue();
    }
}
