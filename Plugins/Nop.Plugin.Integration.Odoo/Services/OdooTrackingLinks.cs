using System.Net;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// A number a customer tracks a delivery by, and its link (null when there is none).
/// </summary>
public record OdooTrackingLink(string Number, string Url);

/// <summary>
/// The tracking link of a con note: Odoo's own when it gives one, else built from the courier tracking addresses on
/// the Configure page, else none. Pure, so it is unit-tested. Only http and https addresses ever become a link.
/// </summary>
public static class OdooTrackingLinks
{
    /// <summary>
    /// What stands for the con note number in a courier's address.
    /// </summary>
    public const string NumberPlaceholder = "{0}";

    /// <summary>
    /// Whether a text is an http or https address, the only kind a page may link to.
    /// </summary>
    public static bool IsWebAddress(string url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>
    /// The link of a con note.
    /// </summary>
    /// <param name="carrier">The courier's name, as Odoo gives it</param>
    /// <param name="number">The con note number</param>
    /// <param name="odooUrl">Odoo's link; used when it is an http or https address</param>
    /// <param name="table">The courier tracking addresses, by courier name (see <see cref="ParseTable"/>)</param>
    /// <returns>The link; null when there is none</returns>
    public static string For(string carrier, string number, string odooUrl, IReadOnlyDictionary<string, string> table)
    {
        if (IsWebAddress(odooUrl))
            return odooUrl.Trim();

        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(carrier) || table == null
            || !table.TryGetValue(carrier.Trim(), out var template))
            return null;

        // Replace, never string.Format: a stray brace in an address an admin typed must not throw while a page renders
        var url = template.Replace(NumberPlaceholder, Uri.EscapeDataString(number.Trim()));

        return IsWebAddress(url) ? url : null;
    }

    /// <summary>
    /// The numbers a customer tracks a delivery by, each with its link: the delivery's con notes, distinct (case
    /// ignored) in Odoo's order; with no con note, Odoo's tracking reference; else none. The order pages and the
    /// shipment e-mail both read this, so they show the same numbers and links.
    /// </summary>
    /// <param name="delivery">A delivery of Odoo's status answer</param>
    /// <param name="table">The courier tracking addresses, by courier name (see <see cref="ParseTable"/>)</param>
    public static IList<OdooTrackingLink> ForDelivery(OdooOrderStatusDelivery delivery, IReadOnlyDictionary<string, string> table)
    {
        if (delivery == null)
            return new List<OdooTrackingLink>();

        var conNotes = delivery.ConNotes
            .Where(note => !string.IsNullOrWhiteSpace(note.Number))
            .DistinctBy(note => note.Number.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(note => new OdooTrackingLink(note.Number.Trim(), For(delivery.Carrier, note.Number, note.Url, table)))
            .ToList();

        if (conNotes.Count > 0 || string.IsNullOrWhiteSpace(delivery.Tracking))
            return conNotes;

        return new List<OdooTrackingLink>
        {
            new(delivery.Tracking.Trim(), For(delivery.Carrier, delivery.Tracking, null, table))
        };
    }

    /// <summary>
    /// The links of a delivery found by reference in an order's kept status answer.
    /// </summary>
    /// <param name="statusJson">The order's kept status answer</param>
    /// <param name="deliveryReference">The delivery's reference</param>
    /// <param name="table">The courier tracking addresses, from <see cref="ParseTable"/></param>
    /// <returns>The links; empty when the answer cannot be read or no longer lists the delivery</returns>
    public static IList<OdooTrackingLink> FromStatus(string statusJson, string deliveryReference, IReadOnlyDictionary<string, string> table)
    {
        var delivery = OdooOrderStatusResponse.TryParse(statusJson)?.Branches
            .SelectMany(branch => branch.Deliveries)
            .FirstOrDefault(d => string.Equals(d.Reference, deliveryReference, StringComparison.OrdinalIgnoreCase));

        return ForDelivery(delivery, table);
    }

    /// <summary>
    /// The tracking numbers as HTML for an e-mail: each number a link when it has one, else plain text, joined with
    /// commas; every number and address HTML-encoded.
    /// </summary>
    /// <returns>The HTML; empty when there is no number</returns>
    public static string ToHtml(IEnumerable<OdooTrackingLink> links) =>
        string.Join(", ", (links ?? Enumerable.Empty<OdooTrackingLink>())
            .Where(link => !string.IsNullOrWhiteSpace(link.Number))
            .Select(link => IsWebAddress(link.Url)
                ? $"<a href=\"{WebUtility.HtmlEncode(link.Url.Trim())}\">{WebUtility.HtmlEncode(link.Number)}</a>"
                : WebUtility.HtmlEncode(link.Number)));

    /// <summary>
    /// Reads the courier tracking addresses setting: one courier per line, <c>Courier name | https://…{0}…</c>.
    /// Lines that are not valid are left out; the first line of a courier wins.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseTable(string setting)
    {
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in SplitLines(setting))
        {
            if (TryParseLine(line, out var name, out var template) && !table.ContainsKey(name))
                table[name] = template;
        }

        return table;
    }

    /// <summary>
    /// Checks the courier tracking addresses setting before it is saved.
    /// </summary>
    /// <returns>One message per line that is not valid; empty when every line is</returns>
    public static IList<string> ValidateTable(string setting)
    {
        var errors = new List<string>();
        var lineNumber = 0;

        foreach (var line in (setting ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (!TryParseLine(line, out _, out _))
                errors.Add($"Line {lineNumber} (\"{line.Trim()}\") must read: courier name | an https:// or http:// address holding {NumberPlaceholder} where the con note number goes.");
        }

        return errors;
    }

    /// <summary>
    /// The non-empty lines of the setting.
    /// </summary>
    private static IEnumerable<string> SplitLines(string setting) =>
        (setting ?? string.Empty).Replace("\r\n", "\n").Split('\n').Where(line => !string.IsNullOrWhiteSpace(line));

    /// <summary>
    /// Reads one line: a name, a bar, and an http or https address holding the placeholder.
    /// </summary>
    private static bool TryParseLine(string line, out string name, out string template)
    {
        name = null;
        template = null;

        var bar = line.IndexOf('|');
        if (bar <= 0)
            return false;

        name = line[..bar].Trim();
        template = line[(bar + 1)..].Trim();

        return name.Length > 0
            && template.Contains(NumberPlaceholder, StringComparison.Ordinal)
            && IsWebAddress(template.Replace(NumberPlaceholder, "0"));
    }
}
