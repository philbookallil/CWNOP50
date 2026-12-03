namespace Nop.Plugin.Integration.Odoo.Infrastructure;

/// <summary>
/// The plugin's locale resources, installed by <see cref="OdooIntegrationPlugin"/> on install and on
/// a DATA version update.
/// </summary>
public static class OdooLocaleResources
{
    /// <summary>
    /// Prefix of every resource key the plugin owns; uninstall deletes by it.
    /// </summary>
    public const string Prefix = "Integration.Odoo";

    /// <summary>
    /// The prefix the resources were first installed under; the plugin update deletes what is left under it.
    /// </summary>
    public const string PreviousPrefix = "Plugins.Integration.Odoo";

    /// <summary>
    /// Key → English text.
    /// </summary>
    public static Dictionary<string, string> All => new()
    {
        // Admin menu
        [$"{Prefix}.Menu.Root"] = "Odoo",
        [$"{Prefix}.Menu.Settings"] = "Settings",
        [$"{Prefix}.Menu.Orders"] = "Orders",
        [$"{Prefix}.Menu.SyncLogs"] = "Sync Log",

        // Configure page
        [$"{Prefix}.Fields.OdooUrl"] = "Odoo URL",
        [$"{Prefix}.Fields.OdooUrl.Hint"] = "Enter the base URL of your Odoo instance, e.g. https://mycompany.odoo.com",
        [$"{Prefix}.Fields.DatabaseName"] = "Database Name",
        [$"{Prefix}.Fields.DatabaseName.Hint"] = "The Odoo database name. For SaaS this is the subdomain, e.g. mycompany",
        [$"{Prefix}.Fields.Username"] = "Username",
        [$"{Prefix}.Fields.Username.Hint"] = "The login of the Odoo API user, a username or an email address.",
        [$"{Prefix}.Fields.ApiKey"] = "API Key",
        [$"{Prefix}.Fields.ApiKey.Hint"] = "Generate an API key in Odoo: Settings → Technical → API Keys",
        [$"{Prefix}.Fields.ExchangeFeeProductCode"] = "Odoo exchange fee product",
        [$"{Prefix}.Fields.ExchangeFeeProductCode.Hint"] = "Internal reference of the Odoo service product used for exchange fee lines. An exchange order with fees is held until Odoo has a product with this reference.",
        [$"{Prefix}.Fields.SendOrdersAutomatically"] = "Send orders automatically",
        [$"{Prefix}.Fields.SendOrdersAutomatically.Hint"] = "Send each order to Odoo on its own once it may go: paid (or placed, for the on-account payment methods), not held for approval, placed on or after the date below. Checked every five minutes. Off, orders are sent only from the Orders page.",
        [$"{Prefix}.Fields.SendOrdersFrom"] = "Send orders placed from",
        [$"{Prefix}.Fields.SendOrdersFrom.Hint"] = "Only orders placed on or after this time are sent automatically, so the site's earlier orders never go. Left empty when the automatic send is switched on, it is set to that moment.",
        [$"{Prefix}.Fields.OnAccountPaymentMethods"] = "On-account payment methods",
        [$"{Prefix}.Fields.OnAccountPaymentMethods.Hint"] = "System names of the payment methods of customers who pay on account, comma separated (e.g. Payments.CheckMoneyOrder). Their orders go when placed; any other order goes when it is paid.",
        [$"{Prefix}.Fields.OdooTakesDestinations"] = "Odoo takes delivery addresses",
        [$"{Prefix}.Fields.OdooTakesDestinations.Hint"] = "Tick once Odoo's eStore addon is cityweb_estore 20.0.4.0.0 or later. Orders to other addresses than the branch itself (a packname's own address, another branch address, a plain pickup) are then sent with their delivery addresses, without asking Odoo which contract version it answers by; orders already held go at their next check, or at once with Send on the Orders page. Unticked, such an order waits until Odoo reports contract version 2. An older addon ignores the addresses and ships everything to the branch, so leave it unticked there.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId"] = "Print name attribute",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.Hint"] = "The product attribute the product sync uses for Odoo's print name option. A product whose print name is optional or required in Odoo gets it as a text box, required when Odoo requires it; a product with no print name loses it. Choose None to leave print names alone. Choose the same attribute as the \"Print Name\" Product Attribute of the CW store settings, so that the packname's print name is filled in on the product page.",
        [$"{Prefix}.Fields.PrintNameProductAttributeId.None"] = "None (print names not synced)",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId"] = "\"Add a name\" attribute",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.Hint"] = "The product attribute of the checkbox a product with an optional print name gets, priced at the extra Odoo charges for the name (the value of Odoo's print name attribute, such as \"Add Name\"). The name box shows, and must be filled in, only when the checkbox is ticked. Choose None to give an optional print name a plain text box, with no charge. Use an attribute of its own, not the print name attribute.",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.None"] = "None (an optional print name is free)",
        [$"{Prefix}.Fields.PrintNameChoiceProductAttributeId.SameAsPrintName"] = "Choose an attribute other than the print name attribute.",

        // Orders page
        [$"{Prefix}.Orders.List.Store"] = "Store",
        [$"{Prefix}.Orders.List.CreatedFrom"] = "Placed from",
        [$"{Prefix}.Orders.List.CreatedTo"] = "Placed to",
        [$"{Prefix}.Orders.List.Status"] = "Odoo sync",
        [$"{Prefix}.Orders.List.PaymentStatus"] = "Payment status",

        // Sync events grid
        [$"{Prefix}.LogEvent.List.EventType"] = "Event type",
        [$"{Prefix}.LogEvent.Fields.Name"] = "Name",
        [$"{Prefix}.LogEvent.Fields.EventType"] = "Event type",
        [$"{Prefix}.LogEvent.Fields.StartedOn"] = "Started on",
        [$"{Prefix}.LogEvent.Fields.FinishedOn"] = "Finished on",
        [$"{Prefix}.LogEvent.Fields.TraceCount"] = "Traces",
        [$"{Prefix}.LogEvent.Fields.HasErrors"] = "Errors",

        // Sync traces
        [$"{Prefix}.Log.List.CreatedOnFrom"] = "Created from",
        [$"{Prefix}.Log.List.CreatedOnTo"] = "Created to",
        [$"{Prefix}.Log.List.Message"] = "Message",
        [$"{Prefix}.Log.List.LogLevel"] = "Log level",
        [$"{Prefix}.Log.Fields.LogLevel"] = "Log level",
        [$"{Prefix}.Log.Fields.ShortMessage"] = "Short message",
        [$"{Prefix}.Log.Fields.FullMessage"] = "Full message",
        [$"{Prefix}.Log.Fields.EntityType"] = "Entity type",
        [$"{Prefix}.Log.Fields.OdooEntityId"] = "Odoo entity ID",
        [$"{Prefix}.Log.Fields.NopEntityId"] = "Nop entity ID",
        [$"{Prefix}.Log.Fields.CreatedOn"] = "Created on",
    };
}
