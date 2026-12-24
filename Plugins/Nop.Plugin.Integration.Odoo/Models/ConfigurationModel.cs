using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.Integration.Odoo.Models;

/// <summary>
/// View model for the Odoo connector configuration page in the NopCommerce admin area.
/// </summary>
public record ConfigurationModel : BaseNopModel
{
    /// <summary>
    /// The base URL of the Odoo instance (e.g. https://mycompany.odoo.com).
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.OdooUrl")]
    [Required(ErrorMessage = "Odoo URL is required")]
    [Url(ErrorMessage = "Please enter a valid URL")]
    public string OdooUrl { get; init; } = string.Empty;

    /// <summary>
    /// The Odoo database name. For SaaS this is the subdomain portion.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.DatabaseName")]
    [Required(ErrorMessage = "Database name is required")]
    public string DatabaseName { get; init; } = string.Empty;

    /// <summary>
    /// The Odoo user login / email used to identify the API user.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.Username")]
    [Required(ErrorMessage = "Username is required")]
    public string Username { get; init; } = string.Empty;

    /// <summary>
    /// A new API key from Odoo Settings → Technical → API Keys, as typed; empty keeps the saved one. Never filled from
    /// the saved key, which is stored protected and never goes to the page.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ApiKey")]
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>
    /// True when an API key is already persisted (UI renders a "Change key" pattern).
    /// </summary>
    public bool HasApiKey { get; init; }

    /// <summary>
    /// True when a key is saved that this server cannot read, so it has to be entered again.
    /// </summary>
    public bool ApiKeyUnreadable { get; init; }


    public DateTime? LastSyncDateTime { get; set; }

    public string ConnectionStatus { get; set; }

    public string TestResultMessage { get; set; }

    /// <summary>
    /// Internal reference of the Odoo service product used for exchange fee lines.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ExchangeFeeProductCode")]
    public string ExchangeFeeProductCode { get; init; }

    /// <summary>
    /// Whether the scheduled task sends the orders that may go.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.SendOrdersAutomatically")]
    public bool SendOrdersAutomatically { get; init; }

    /// <summary>
    /// The automatic send's start, in the admin's time zone: earlier orders are not sent on their own.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.SendOrdersFrom")]
    [UIHint("DateTimeNullable")]
    public DateTime? SendOrdersFrom { get; init; }

    /// <summary>
    /// The payment methods whose orders go when placed, comma separated.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.OnAccountPaymentMethods")]
    public string OnAccountPaymentMethods { get; init; }

    /// <summary>
    /// Whether Odoo takes orders to destinations other than the branch, so they are sent without asking its contract
    /// version.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.OdooTakesDestinations")]
    public bool OdooTakesDestinations { get; init; }

    /// <summary>
    /// The tracking address of each courier, one per line: <c>Courier name | https://…{0}…</c>.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.CourierTrackingUrls")]
    public string CourierTrackingUrls { get; init; }

    /// <summary>
    /// How many days after Odoo shipped a delivery its nop shipment is marked delivered; 0 at once.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.MarkDeliveredAfterDays")]
    public int MarkDeliveredAfterDays { get; init; }

    /// <summary>
    /// The nop tax category of products Odoo charges sales tax on; 0 when none is chosen.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.ProductTaxCategoryId")]
    public int ProductTaxCategoryId { get; init; }

    /// <summary>
    /// The tax categories to choose from, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableTaxCategories { get; set; } = new List<SelectListItem>();

    /// <summary>
    /// The nop product attribute that carries Odoo's print-name option; 0 when print names are not synced.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.PrintNameProductAttributeId")]
    public int PrintNameProductAttributeId { get; init; }

    /// <summary>
    /// The nop product attribute of the "add a name" checkbox of an optional print name; 0 when an optional print name
    /// is a plain text box.
    /// </summary>
    [NopResourceDisplayName("Integration.Odoo.Fields.PrintNameChoiceProductAttributeId")]
    public int PrintNameChoiceProductAttributeId { get; init; }

    /// <summary>
    /// The product attributes to choose from for the print name, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableProductAttributes { get; set; } = new List<SelectListItem>();

    /// <summary>
    /// The product attributes to choose from for the "add a name" checkbox, "None" (0) first.
    /// </summary>
    public IList<SelectListItem> AvailableChoiceProductAttributes { get; set; } = new List<SelectListItem>();
}
