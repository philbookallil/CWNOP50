using System.Text.Json.Serialization;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The order <c>estore.store/estore_import_order</c> takes. A null property is left out of the JSON: Odoo refuses a
/// field it does not know, and an empty optional field is simply not sent.
/// </summary>
public class OdooImportPayload
{
    [JsonPropertyName("store_id")]
    public int StoreId { get; set; }

    [JsonPropertyName("order_number")]
    public string OrderNumber { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; }

    [JsonPropertyName("destinations")]
    public List<OdooImportDestination> Destinations { get; set; } = new();

    [JsonPropertyName("lines")]
    public List<OdooImportLine> Lines { get; set; } = new();
}

/// <summary>
/// One destination of an order (a delivery address and a shipping method), with its kind and its shipping charge.
/// </summary>
public class OdooImportDestination
{
    /// <summary>Stable for the order: the status answer names it back.</summary>
    [JsonPropertyName("key")]
    public string Key { get; set; }

    /// <summary>A, B, C, D, E or P (<see cref="OdooOrderPayloadRules"/>).</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    /// <summary>The packnames whose goods go there; each with its <c>ref</c> for kinds C and D.</summary>
    [JsonPropertyName("packnames")]
    public List<OdooImportPackName> PackNames { get; set; }

    /// <summary>For kinds B to E; null for A (the branch itself) and P (collected).</summary>
    [JsonPropertyName("address")]
    public OdooImportAddress Address { get; set; }

    /// <summary>Null for P.</summary>
    [JsonPropertyName("shipping")]
    public OdooImportShipping Shipping { get; set; }
}

public class OdooImportPackName
{
    [JsonPropertyName("ref")]
    public string Ref { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }
}

/// <summary>
/// A delivery address, exactly as the order's copy holds it.
/// </summary>
public class OdooImportAddress
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("company")]
    public string Company { get; set; }

    [JsonPropertyName("street")]
    public string Street { get; set; }

    [JsonPropertyName("street2")]
    public string Street2 { get; set; }

    [JsonPropertyName("city")]
    public string City { get; set; }

    [JsonPropertyName("zip")]
    public string Zip { get; set; }

    [JsonPropertyName("state_code")]
    public string StateCode { get; set; }

    [JsonPropertyName("country_code")]
    public string CountryCode { get; set; }

    [JsonPropertyName("phone")]
    public string Phone { get; set; }

    [JsonPropertyName("email")]
    public string Email { get; set; }
}

/// <summary>
/// A destination's shipping: the fee nop charged, tax excluded, and the method's name as text. Odoo adds the line on
/// its own freight-fee product.
/// </summary>
public class OdooImportShipping
{
    [JsonPropertyName("method")]
    public string Method { get; set; }

    [JsonPropertyName("charge")]
    public decimal Charge { get; set; }
}

/// <summary>
/// One order line.
/// </summary>
public class OdooImportLine
{
    /// <summary>The nop order item id; an exchange fee line has none.</summary>
    [JsonPropertyName("line_id")]
    public int? LineId { get; set; }

    /// <summary>The Odoo variant (<c>product.product</c>).</summary>
    [JsonPropertyName("product_id")]
    public int ProductId { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    /// <summary>The Odoo contact of the line's branch.</summary>
    [JsonPropertyName("branch_id")]
    public int BranchId { get; set; }

    [JsonPropertyName("destination")]
    public string Destination { get; set; }

    [JsonPropertyName("packname")]
    public string PackName { get; set; }

    [JsonPropertyName("department")]
    public string Department { get; set; }

    [JsonPropertyName("print_name")]
    public string PrintName { get; set; }

    [JsonPropertyName("po_number")]
    public string PoNumber { get; set; }

    [JsonPropertyName("cost_centre")]
    public string CostCentre { get; set; }

    /// <summary>What the customer paid for one, tax excluded.</summary>
    [JsonPropertyName("unit_price")]
    public decimal UnitPrice { get; set; }
}

/// <summary>
/// One destination of a packname order: the shipping rows of the packnames that chose the same delivery address and
/// the same shipping method (<see cref="OdooOrderPayloadRules.PackNameDestinations"/>).
/// </summary>
public class OdooPackNameDestination
{
    /// <summary>The destination's key in the order.</summary>
    public string Key { get; init; }

    /// <summary>The rows, smallest packname id first; never empty.</summary>
    public IReadOnlyList<OrderShipping> Rows { get; init; }

    /// <summary>
    /// The shipping nop charged for the destination, tax excluded. The checkout rates a destination once and gives each
    /// of its packnames' rows that whole charge, so it is read from one row, never added up.
    /// </summary>
    public decimal ChargeExclTax => Rows[0].ShippingExclTax;
}

/// <summary>
/// The rules of the order send that need no nop or Odoo call, so they are unit-tested.
/// </summary>
public static class OdooOrderPayloadRules
{
    /// <summary>The branch contact itself.</summary>
    public const string KindBranch = "A";

    /// <summary>Another address of the branch.</summary>
    public const string KindBranchExtra = "B";

    /// <summary>The packname's own address.</summary>
    public const string KindPackName = "C";

    /// <summary>An address of the packname's login account.</summary>
    public const string KindPackNameCustomer = "D";

    /// <summary>A plain order's address from the customer's own address book.</summary>
    public const string KindCustomer = "E";

    /// <summary>Collected in store (plain orders only).</summary>
    public const string KindPickup = "P";

    /// <summary>
    /// The contract version from which Odoo takes destinations other than the branch itself.
    /// </summary>
    public const int ContractVersionWithDestinations = 2;

    /// <summary>
    /// Whether Odoo takes destinations other than the branch itself: an admin says it does (an addon that takes them
    /// but reports no contract version), or it reports <see cref="ContractVersionWithDestinations"/> or later.
    /// </summary>
    /// <param name="adminSaysSo">The Odoo Settings page's "Odoo takes delivery addresses"</param>
    /// <param name="contractVersion">The version Odoo reports; null when it does not, or was not asked</param>
    public static bool TakesDestinations(bool adminSaysSo, int? contractVersion) =>
        adminSaysSo || contractVersion >= ContractVersionWithDestinations;

    /// <summary>
    /// How long the status of a done order (delivered and invoiced, or cancelled) is still read, once a day.
    /// </summary>
    public static readonly TimeSpan ReadDoneOrdersFor = TimeSpan.FromDays(30);

    /// <summary>
    /// How old a sent order's last try may be before opening its admin page reads the status again.
    /// </summary>
    public static readonly TimeSpan StatusStaleAfter = TimeSpan.FromMinutes(15);

    /// <summary>
    /// When an order whose Odoo store is unknown (not kept on the row, not in the mapping) is tried again.
    /// </summary>
    public static readonly TimeSpan UnmappedStoreRetry = TimeSpan.FromHours(6);

    /// <summary>
    /// How old an order must be before it is sent: nop writes an order in steps with no transaction (its number,
    /// lines, packname snapshots and approval hold come after the order row), and this is far longer than that takes.
    /// </summary>
    public static readonly TimeSpan PlacementSettle = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Whether nop has finished writing an order: it has its number, and it is older than <see cref="PlacementSettle"/>.
    /// </summary>
    public static bool IsPlacementDone(string customOrderNumber, DateTime createdOnUtc, DateTime nowUtc) =>
        !string.IsNullOrWhiteSpace(customOrderNumber) && nowUtc - createdOnUtc >= PlacementSettle;

    /// <summary>
    /// How long a held order waits before the scheduled task checks it again: every 30 minutes on its first day, every
    /// six hours after that, so orders that stay held cost little.
    /// </summary>
    /// <param name="heldFor">How long the order has had its send row</param>
    public static TimeSpan HeldRecheck(TimeSpan heldFor) =>
        heldFor < TimeSpan.FromDays(1) ? TimeSpan.FromMinutes(30) : TimeSpan.FromHours(6);

    /// <summary>
    /// When the scheduled task checks a held order again. A hold that ends at a known time (an order's placement,
    /// <see cref="PlacementSettle"/> after it was placed) is checked again when it ends; any other hold, or one whose
    /// end has already passed, waits <see cref="HeldRecheck"/>.
    /// </summary>
    /// <param name="nowUtc">When the order is held</param>
    /// <param name="heldSinceUtc">When the order got its send row</param>
    /// <param name="endsOnUtc">When the hold ends, for a hold that ends at a known time; null for any other</param>
    public static DateTime HeldNextAttemptOnUtc(DateTime nowUtc, DateTime heldSinceUtc, DateTime? endsOnUtc) =>
        endsOnUtc is DateTime endsOn && endsOn > nowUtc ? endsOn : nowUtc.Add(HeldRecheck(nowUtc - heldSinceUtc));

    /// <summary>
    /// A destination's key: <c>P</c> for a pickup, else <c>D</c> and the id of the order's copy of the address. The
    /// copy belongs to the order, so the key is the same on every resend. A packname order's destinations add a number
    /// when one address has several shipping methods (<see cref="PackNameDestinations"/>).
    /// </summary>
    public static string DestinationKey(bool pickupInStore, int? shippingAddressId) =>
        pickupInStore ? KindPickup : $"D{shippingAddressId ?? 0}";

    /// <summary>
    /// The destinations of a packname order: its packnames' shipping rows grouped as the checkout rates them and the
    /// admin order page lists them, by the order's copy of the delivery address and the shipping method's name. A
    /// pickup (placement never writes one on a packname row) is one destination, <c>P</c>. The key is
    /// <see cref="DestinationKey"/>; when packnames sent goods to one address by different methods, each method's
    /// destination adds <c>-1</c>, <c>-2</c>… in the order of its smallest packname id. The rows
    /// never change after placement, so the keys are the same on every resend.
    /// </summary>
    /// <param name="shippings">The order's shipping rows; a row of no packname is left out</param>
    /// <returns>The destinations, smallest packname id first, each with its rows in the same order</returns>
    public static IList<OdooPackNameDestination> PackNameDestinations(IEnumerable<OrderShipping> shippings)
    {
        var groups = (shippings ?? Enumerable.Empty<OrderShipping>())
            .Where(shipping => shipping.PackNameId != null)
            .GroupBy(shipping => shipping.PickupInStore
                ? (Pickup: true, AddressId: (int?)null, Method: (string)null)
                : (Pickup: false, AddressId: shipping.ShippingAddressId, Method: shipping.ShippingMethod))
            .Select(group => group.OrderBy(shipping => shipping.PackNameId).ToList())
            .OrderBy(rows => rows[0].PackNameId)
            .ToList();

        return groups.Select(rows =>
        {
            var first = rows[0];
            var key = DestinationKey(first.PickupInStore, first.ShippingAddressId);

            if (!first.PickupInStore)
            {
                var sameAddress = groups.Where(other => !other[0].PickupInStore && other[0].ShippingAddressId == first.ShippingAddressId).ToList();
                if (sameAddress.Count > 1)
                    key = $"{key}-{sameAddress.IndexOf(rows) + 1}";
            }

            return new OdooPackNameDestination { Key = key, Rows = rows };
        }).ToList();
    }

    /// <summary>
    /// The kind of a packname destination, from where the checkout offered its address.
    /// </summary>
    /// <param name="source">Where the address came from, recorded at placement</param>
    /// <param name="sourceAddressId">The address chosen at checkout, before it was copied</param>
    /// <param name="maintainedAddressId">The address the branch sync keeps in step with the branch's Odoo contact</param>
    /// <returns>The kind; null when the source was not recorded</returns>
    public static string PackNameKind(DeliveryAddressSource source, int? sourceAddressId, int? maintainedAddressId) => source switch
    {
        DeliveryAddressSource.Branch => sourceAddressId is int id && id > 0 && id == maintainedAddressId ? KindBranch : KindBranchExtra,
        DeliveryAddressSource.PackName => KindPackName,
        DeliveryAddressSource.PackNameCustomer => KindPackNameCustomer,
        _ => null
    };

    /// <summary>
    /// Whether two addresses are the same place: street, second line, city, postcode and country, ignoring case and
    /// spaces around them. A plain order whose address is its branch's own goes to the branch (kind A).
    /// </summary>
    public static bool SamePlace(string street1, string street1Other, string street2, string street2Other,
        string city, string cityOther, string zip, string zipOther, int? countryId, int? countryIdOther)
    {
        static bool Same(string a, string b) =>
            string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        return Same(street1, street1Other) && Same(street2, street2Other) && Same(city, cityOther) && Same(zip, zipOther)
            && (countryId ?? 0) == (countryIdOther ?? 0);
    }

    /// <summary>
    /// The text of an optional field, trimmed; null when empty, so it is left out of the JSON.
    /// </summary>
    public static string Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// An amount to cents, as Odoo keeps prices.
    /// </summary>
    public static decimal Money(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// A line's unit price excl. tax: nop's line total over its quantity, to cents.
    /// </summary>
    public static decimal UnitPrice(decimal lineTotalExclTax, int quantity) =>
        quantity > 0 ? Money(lineTotalExclTax / quantity) : 0m;

    /// <summary>
    /// Whether the payment methods setting names a method: comma separated, case and spaces ignored.
    /// </summary>
    public static bool IsListed(string commaList, string systemName) =>
        !string.IsNullOrWhiteSpace(systemName)
        && (commaList ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(systemName.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// How long a failed send waits before the next try: 5, 15 and 60 minutes, then hourly.
    /// </summary>
    /// <param name="attempts">The tries so far, this one included</param>
    public static TimeSpan RetryDelay(int attempts) => attempts switch
    {
        <= 1 => TimeSpan.FromMinutes(5),
        2 => TimeSpan.FromMinutes(15),
        _ => TimeSpan.FromMinutes(60)
    };

    /// <summary>
    /// Whether an HTTP status means Odoo refused the order (4xx: the data must change before it is sent again), as
    /// against a failure worth trying again (5xx, or no answer at all). A key or set-up problem (401, 403, 404), a
    /// timeout (408) and a rate limit (429) are tried again: fixing them changes nothing in the order.
    /// </summary>
    public static bool IsRefusal(int? httpStatus) =>
        httpStatus is >= 400 and < 500 and not (401 or 403 or 404 or 408 or 429);

    /// <summary>
    /// What a status answer says about the order, and its sales orders' references.
    /// </summary>
    public static (OdooOrderProgress Progress, string OrderNames) Summarise(OdooOrderStatusResponse status)
    {
        var branches = status?.Branches ?? new List<OdooOrderStatusBranch>();
        var names = string.Join(", ", branches.Select(branch => branch.SaleOrder).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct());

        if (branches.Count == 0)
            return (OdooOrderProgress.InProgress, names);

        var live = branches.Where(branch => !string.Equals(branch.State, "cancel", StringComparison.OrdinalIgnoreCase)).ToList();
        if (live.Count == 0)
            return (OdooOrderProgress.Cancelled, names);

        // A branch order with nothing to deliver has no delivery status
        if (live.Any(branch => branch.DeliveryStatus != null && !string.Equals(branch.DeliveryStatus, "full", StringComparison.OrdinalIgnoreCase)))
            return (OdooOrderProgress.InProgress, names);

        var invoiced = (status.Invoices ?? new List<OdooOrderStatusInvoice>())
            .Where(invoice => string.Equals(invoice.Type, "invoice", StringComparison.OrdinalIgnoreCase)
                && string.Equals(invoice.State, "posted", StringComparison.OrdinalIgnoreCase))
            .SelectMany(invoice => invoice.BranchOrders ?? new List<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return live.All(branch => branch.SaleOrder != null && invoiced.Contains(branch.SaleOrder))
            ? (OdooOrderProgress.Invoiced, names)
            : (OdooOrderProgress.Shipped, names);
    }

    /// <summary>
    /// When the status of a sent order is read next: every 30 minutes until it is delivered, every six hours while it
    /// waits for its invoice, then once a day for 30 days after it is done (invoiced or cancelled), then never.
    /// </summary>
    /// <param name="progress">What the last status said</param>
    /// <param name="doneOnUtc">When the order was first seen done; null when it is not</param>
    /// <param name="nowUtc">Now</param>
    public static DateTime? NextStatusRead(OdooOrderProgress progress, DateTime? doneOnUtc, DateTime nowUtc)
    {
        if (progress == OdooOrderProgress.Shipped)
            return nowUtc.AddHours(6);

        if (progress is not (OdooOrderProgress.Invoiced or OdooOrderProgress.Cancelled))
            return nowUtc.AddMinutes(30);

        var done = doneOnUtc ?? nowUtc;

        return nowUtc - done < ReadDoneOrdersFor ? nowUtc.AddDays(1) : null;
    }

    /// <summary>
    /// Whether opening a sent order's admin page should read its status again: sent, not invoiced or cancelled, and
    /// last tried more than <see cref="StatusStaleAfter"/> ago or never. A try that failed counts, so Odoo being down
    /// does not turn every page open into a call.
    /// </summary>
    public static bool IsStatusStale(OdooOrderSendState state, OdooOrderProgress progress, DateTime? triedOnUtc, DateTime nowUtc) =>
        state == OdooOrderSendState.Sent
        && progress is not (OdooOrderProgress.Invoiced or OdooOrderProgress.Cancelled)
        && (triedOnUtc == null || nowUtc - triedOnUtc.Value > StatusStaleAfter);
}
