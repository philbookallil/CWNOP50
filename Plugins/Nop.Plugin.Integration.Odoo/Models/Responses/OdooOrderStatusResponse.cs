using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nop.Plugin.Integration.Odoo.Models.Responses;

/// <summary>
/// Odoo's order status answer (<c>estore_import_order</c>, <c>estore_order_status</c>). The whole answer is kept as
/// Odoo sent it (<c>OdooOrderSend.StatusJson</c>) and read again from there by the pages that show it. Every field
/// reads leniently (<see cref="OdooTextJsonConverter"/> and its siblings): a field of an unexpected shape reads as
/// empty and never keeps the answer unread. Only <see cref="Found"/> must be a boolean.
/// </summary>
public class OdooOrderStatusResponse
{
    /// <summary>
    /// The options every status answer is read with.
    /// </summary>
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Reads a status answer.
    /// </summary>
    /// <exception cref="JsonException">The text is not JSON, or <c>found</c> is not a boolean.</exception>
    public static OdooOrderStatusResponse Parse(string json) =>
        JsonSerializer.Deserialize<OdooOrderStatusResponse>(json, JsonOptions);

    /// <summary>
    /// Reads a status answer kept on a send row; null when there is none or it cannot be read.
    /// </summary>
    public static OdooOrderStatusResponse TryParse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [JsonPropertyName("order_number")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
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
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusBranch> Branches { get; set; } = new();

    /// <summary>Posted invoices and credit notes.</summary>
    [JsonPropertyName("invoices")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusInvoice> Invoices { get; set; } = new();
}

/// <summary>
/// One Odoo sales order of a nop order: a branch and a destination.
/// </summary>
public class OdooOrderStatusBranch
{
    /// <summary>The <c>res.partner</c> id of the branch.</summary>
    [JsonPropertyName("branch_id")]
    [JsonConverter(typeof(OdooOptionalIntJsonConverter))]
    public int? BranchId { get; set; }

    /// <summary>The branch's name.</summary>
    [JsonPropertyName("branch")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Branch { get; set; }

    /// <summary>The sales order reference, e.g. S00231.</summary>
    [JsonPropertyName("sale_order")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string SaleOrder { get; set; }

    /// <summary><c>sale</c> confirmed, <c>cancel</c> cancelled.</summary>
    [JsonPropertyName("state")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string State { get; set; }

    /// <summary><c>pending</c>, <c>partial</c>, <c>full</c>, or null when there is nothing to deliver.</summary>
    [JsonPropertyName("delivery_status")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string DeliveryStatus { get; set; }

    /// <summary>The destination key the send gave.</summary>
    [JsonPropertyName("destination")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Destination { get; set; }

    /// <summary>The destination's kind (A branch, B department, C packname, D cost centre, E typed, P pickup).</summary>
    [JsonPropertyName("kind")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Kind { get; set; }

    /// <summary>What is wrong with the delivery address; null when nothing is.</summary>
    [JsonPropertyName("address_to_check")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string AddressToCheck { get; set; }

    /// <summary>Every order line of the sales order, with what was ordered, shipped and is still to come.</summary>
    [JsonPropertyName("lines")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusLine> Lines { get; set; } = new();

    /// <summary>One per transfer to the destination; a backorder is a further delivery.</summary>
    [JsonPropertyName("deliveries")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusDelivery> Deliveries { get; set; } = new();

    /// <summary>Whether Odoo cancelled the sales order.</summary>
    [JsonIgnore]
    public bool IsCancelled => string.Equals(State, "cancel", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// An order line of an Odoo sales order.
/// </summary>
public class OdooOrderStatusLine
{
    /// <summary>The nop order item id, as text.</summary>
    [JsonPropertyName("line_id")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string LineId { get; set; }

    [JsonPropertyName("product_id")]
    [JsonConverter(typeof(OdooOptionalIntJsonConverter))]
    public int? ProductId { get; set; }

    [JsonPropertyName("product")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Product { get; set; }

    [JsonPropertyName("packname")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string PackName { get; set; }

    [JsonPropertyName("po_number")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string PoNumber { get; set; }

    [JsonPropertyName("cost_centre")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string CostCentre { get; set; }

    [JsonPropertyName("ordered")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? Ordered { get; set; }

    [JsonPropertyName("shipped")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? Shipped { get; set; }

    [JsonPropertyName("to_come")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? ToCome { get; set; }
}

/// <summary>
/// A transfer of an Odoo sales order to its destination.
/// </summary>
public class OdooOrderStatusDelivery
{
    /// <summary>The format of Odoo's date and time values, which are UTC.</summary>
    public const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    /// <summary>The transfer's reference, e.g. WH/OUT/00148.</summary>
    [JsonPropertyName("reference")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Reference { get; set; }

    /// <summary><c>done</c> shipped, <c>assigned</c> ready, <c>cancel</c>; anything else is waiting.</summary>
    [JsonPropertyName("state")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string State { get; set; }

    [JsonPropertyName("scheduled_date")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string ScheduledDate { get; set; }

    [JsonPropertyName("date_done")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string DateDone { get; set; }

    /// <summary>The reference of the delivery this one is the rest of.</summary>
    [JsonPropertyName("backorder_of")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string BackorderOf { get; set; }

    [JsonPropertyName("address")]
    [JsonConverter(typeof(OdooObjectJsonConverter<OdooOrderStatusAddress>))]
    public OdooOrderStatusAddress Address { get; set; }

    /// <summary>The courier.</summary>
    [JsonPropertyName("carrier")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Carrier { get; set; }

    /// <summary>The delivery's tracking reference as Odoo has it.</summary>
    [JsonPropertyName("tracking")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Tracking { get; set; }

    [JsonPropertyName("con_notes")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusConNote> ConNotes { get; set; } = new();

    /// <summary>Weight in kg.</summary>
    [JsonPropertyName("weight")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? Weight { get; set; }

    [JsonPropertyName("boxes")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusBox> Boxes { get; set; } = new();

    /// <summary>Everything in the delivery, boxed or not.</summary>
    [JsonPropertyName("items")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusItem> Items { get; set; } = new();

    /// <summary>Whether the delivery has gone out.</summary>
    [JsonIgnore]
    public bool IsDone => string.Equals(State, "done", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether Odoo cancelled the delivery.</summary>
    [JsonIgnore]
    public bool IsCancelled => string.Equals(State, "cancel", StringComparison.OrdinalIgnoreCase);

    /// <summary>When it went out (UTC); null when Odoo gives no date or one that cannot be read.</summary>
    [JsonIgnore]
    public DateTime? DoneOnUtc => ParseUtc(DateDone);

    /// <summary>When it is planned (UTC); null when Odoo gives no date or one that cannot be read.</summary>
    [JsonIgnore]
    public DateTime? ScheduledOnUtc => ParseUtc(ScheduledDate);

    /// <summary>
    /// Reads one of Odoo's UTC date and time values.
    /// </summary>
    public static DateTime? ParseUtc(string value) =>
        DateTime.TryParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? DateTime.SpecifyKind(parsed, DateTimeKind.Utc)
            : null;
}

/// <summary>
/// Where a delivery goes.
/// </summary>
public class OdooOrderStatusAddress
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Name { get; set; }

    [JsonPropertyName("company")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Company { get; set; }

    [JsonPropertyName("street")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Street { get; set; }

    [JsonPropertyName("street2")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Street2 { get; set; }

    [JsonPropertyName("city")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string City { get; set; }

    [JsonPropertyName("zip")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Zip { get; set; }

    [JsonPropertyName("state")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string State { get; set; }

    /// <summary>The ISO country code.</summary>
    [JsonPropertyName("country")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Country { get; set; }

    /// <summary>
    /// The address on one line, its empty parts left out.
    /// </summary>
    public string ToSingleLine() =>
        string.Join(", ", new[] { Name, Company, Street, Street2, City, string.Join(" ", new[] { State, Zip }.Where(part => !string.IsNullOrWhiteSpace(part))), Country }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
}

/// <summary>
/// A courier consignment note of a delivery.
/// </summary>
public class OdooOrderStatusConNote
{
    [JsonPropertyName("number")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Number { get; set; }

    /// <summary>The tracking link; null when Odoo has none.</summary>
    [JsonPropertyName("url")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Url { get; set; }

    /// <summary>The boxes it covers; empty when it covers the whole delivery.</summary>
    [JsonPropertyName("boxes")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<string> Boxes { get; set; } = new();
}

/// <summary>
/// An outer box (or a satchel or package not in a box) of a delivery.
/// </summary>
public class OdooOrderStatusBox
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Name { get; set; }

    [JsonPropertyName("type")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Type { get; set; }

    [JsonPropertyName("number")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Number { get; set; }

    /// <summary>Weight in kg.</summary>
    [JsonPropertyName("weight")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? Weight { get; set; }

    [JsonPropertyName("con_note")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string ConNote { get; set; }

    [JsonPropertyName("con_note_url")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string ConNoteUrl { get; set; }

    /// <summary>The satchels inside, one per packname.</summary>
    [JsonPropertyName("satchels")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusSatchel> Satchels { get; set; } = new();

    /// <summary>The items loose in the box.</summary>
    [JsonPropertyName("items")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusItem> Items { get; set; } = new();
}

/// <summary>
/// A packname's satchel inside a box.
/// </summary>
public class OdooOrderStatusSatchel
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Name { get; set; }

    [JsonPropertyName("packname")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string PackName { get; set; }

    [JsonPropertyName("department")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Department { get; set; }

    [JsonPropertyName("items")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<OdooOrderStatusItem> Items { get; set; } = new();
}

/// <summary>
/// A quantity of an order line in a delivery, box or satchel.
/// </summary>
public class OdooOrderStatusItem
{
    /// <summary>The nop order item id, as text.</summary>
    [JsonPropertyName("line_id")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string LineId { get; set; }

    [JsonPropertyName("product_id")]
    [JsonConverter(typeof(OdooOptionalIntJsonConverter))]
    public int? ProductId { get; set; }

    [JsonPropertyName("product")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Product { get; set; }

    [JsonPropertyName("quantity")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? Quantity { get; set; }

    /// <summary>The nop order item id; null when <see cref="LineId"/> is not a whole number.</summary>
    [JsonIgnore]
    public int? OrderItemId => int.TryParse(LineId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
}

/// <summary>
/// A posted invoice or credit note of a nop order.
/// </summary>
public class OdooOrderStatusInvoice
{
    [JsonPropertyName("number")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Number { get; set; }

    /// <summary><c>invoice</c> or a credit note.</summary>
    [JsonPropertyName("type")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Type { get; set; }

    [JsonPropertyName("state")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string State { get; set; }

    /// <summary><c>not_paid</c>, <c>partial</c>, <c>paid</c>, <c>in_payment</c>, <c>reversed</c>.</summary>
    [JsonPropertyName("payment_state")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string PaymentState { get; set; }

    [JsonPropertyName("amount_total")]
    [JsonConverter(typeof(OdooNumberJsonConverter))]
    public decimal? AmountTotal { get; set; }

    /// <summary>Odoo's currency code, which need not be the nop order's.</summary>
    [JsonPropertyName("currency")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Currency { get; set; }

    /// <summary>The invoice date, <c>yyyy-MM-dd</c>.</summary>
    [JsonPropertyName("date")]
    [JsonConverter(typeof(OdooTextJsonConverter))]
    public string Date { get; set; }

    /// <summary>The sales orders the invoice covers.</summary>
    [JsonPropertyName("branch_orders")]
    [JsonConverter(typeof(OdooListJsonConverterFactory))]
    public List<string> BranchOrders { get; set; } = new();

    /// <summary>The invoice date; null when it cannot be read.</summary>
    [JsonIgnore]
    public DateTime? InvoiceDate =>
        DateTime.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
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
