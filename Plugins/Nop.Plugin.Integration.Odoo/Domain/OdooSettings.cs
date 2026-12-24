using Nop.Core.Configuration;

namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Global settings for the Odoo Integration plugin.
/// Stored via NopCommerce's ISettingService and scoped globally (StoreId = 0).
/// </summary>
public class OdooSettings : ISettings
{
    /// <summary>
    /// The base URL of the Odoo instance, e.g. https://mycompany.odoo.com
    /// </summary>
    public string OdooUrl { get; set; } = string.Empty;

    /// <summary>
    /// The Odoo database name (for SaaS this is the subdomain, e.g. mycompany).
    /// Required as the X-Odoo-Database header when the instance hosts multiple databases.
    /// </summary>
    public string DatabaseName { get; set; } = string.Empty;

    /// <summary>
    /// The Odoo login / username (email address) of the API user.
    /// Stored for reference only – the JSON-2 API authenticates via API key, not username+password.
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// The API key generated in Odoo (Settings → Technical → API Keys), protected: not the key itself, but what
    /// <see cref="Services.IOdooApiKeyProtector"/> made of it, and read only through it. Sent as the
    /// <c>Authorization: bearer</c> header of every call.
    /// </summary>
    public string ApiKeyProtected { get; set; } = string.Empty;

    public DateTime? LastSyncDateTime { get; set; }

    /// <summary>
    /// Internal reference (<c>default_code</c>) of the Odoo service product used for exchange fee lines.
    /// </summary>
    public string ExchangeFeeProductCode { get; set; } = string.Empty;

    /// <summary>
    /// Whether the scheduled task sends the orders that may go. Off until saved: a site sends nothing on its own until
    /// an admin switches it on.
    /// </summary>
    public bool SendOrdersAutomatically { get; set; }

    /// <summary>
    /// The scheduled task sends only orders placed at or after this time (UTC), so a site never sends its history. Set
    /// to the moment of the save when the automatic send is switched on without a date.
    /// </summary>
    public DateTime? SendOrdersFromUtc { get; set; }

    /// <summary>
    /// The payment methods (system names, comma separated) of customers who pay on account: their orders go when
    /// placed. Any other order goes when it is paid.
    /// </summary>
    public string OnAccountPaymentMethods { get; set; } = "Payments.CheckMoneyOrder";

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option (<c>product.template.estore_print_name</c>):
    /// the product sync gives a product a text box mapping of it, required or not, or removes it. 0 = print names are
    /// not synced.
    /// </summary>
    public int PrintNameProductAttributeId { get; set; }

    /// <summary>
    /// The nop product attribute of the "add a name" checkbox a product with an optional print name gets, priced at
    /// the extra Odoo charges for the name; the name's text box shows, and is required, only when it is ticked.
    /// 0 = an optional print name is a plain text box with no charge.
    /// </summary>
    public int PrintNameChoiceProductAttributeId { get; set; }

    /// <summary>
    /// The nop tax category the product sync gives a product Odoo charges sales tax on. nop must charge Odoo's rate for
    /// it, or the product is not synced. 0 = none chosen, and no taxed product is synced.
    /// </summary>
    public int ProductTaxCategoryId { get; set; }

    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch itself (the eStore addon's destinations, from
    /// <c>cityweb_estore</c> 20.0.4.0.0), as an admin says. On, such orders are sent with their destinations without
    /// asking Odoo for its contract version; off, they wait until Odoo reports contract version 2. Off until saved.
    /// </summary>
    public bool OdooTakesDestinations { get; set; }

    /// <summary>
    /// The tracking address of each courier, one per line: <c>Courier name | https://…{0}…</c>, where <c>{0}</c> takes
    /// the con note number. Used for a con note Odoo sent no link for, matched on the delivery's carrier
    /// (<see cref="Services.OdooTrackingLinks"/>). Empty: such con notes show without a link.
    /// </summary>
    public string CourierTrackingUrls { get; set; }

    /// <summary>
    /// How many days after Odoo shipped a delivery its nop shipment is marked delivered (nop's "Delivered" e-mail);
    /// 0 marks it delivered as it is recorded. Odoo reports when a delivery leaves, not when it arrives. Pickup orders
    /// are ready and delivered as they are recorded, whatever this says.
    /// </summary>
    public int MarkDeliveredAfterDays { get; set; } = DefaultMarkDeliveredAfterDays;

    /// <summary>
    /// The days of <see cref="MarkDeliveredAfterDays"/> when the setting was never saved.
    /// </summary>
    public const int DefaultMarkDeliveredAfterDays = 3;

    /// <summary>
    /// The most days <see cref="MarkDeliveredAfterDays"/> takes.
    /// </summary>
    public const int MaxMarkDeliveredAfterDays = 60;
}
