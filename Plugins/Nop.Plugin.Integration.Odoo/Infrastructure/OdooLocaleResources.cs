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
        [$"{Prefix}.Fields.ApiKey.Unreadable"] = "A key is saved, but this server cannot read it: it was saved on another server or in another site folder, or this server's data protection keys changed. Enter the key again.",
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
        [$"{Prefix}.Fields.ProductTaxCategoryId"] = "Tax category of taxed products",
        [$"{Prefix}.Fields.ProductTaxCategoryId.Hint"] = "The nop tax category (e.g. GST) the product sync gives every product Odoo charges sales tax on. Its rate in nop (Configuration > Tax providers) must be the rate of the tax in Odoo. The sync reads from Odoo whether a product's price already includes the tax, and adds it or takes it out to match nop's \"Prices include tax\". A taxed product is not synced while no category is chosen or the rates differ; the sync log says which. A product without sales tax in Odoo is marked tax exempt.",
        [$"{Prefix}.Fields.ProductTaxCategoryId.None"] = "None (taxed products are not synced)",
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

        // Courier tracking links (Configure page)
        [$"{Prefix}.Fields.CourierTrackingUrls"] = "Courier tracking addresses",
        [$"{Prefix}.Fields.CourierTrackingUrls.Hint"] = "One courier per line, written: Courier name | https://…{0}… — {0} takes the con note number. Used for a con note Odoo sent no link for, matched on the delivery's carrier as Odoo names it. Only https:// or http:// addresses are accepted. Empty: such con notes show without a link.",

        // When a shipment recorded from Odoo is marked delivered (Configure page)
        [$"{Prefix}.Fields.MarkDeliveredAfterDays"] = "Mark delivered after (days)",
        [$"{Prefix}.Fields.MarkDeliveredAfterDays.Hint"] = "Odoo reports when a delivery leaves the warehouse, not when it arrives. A shipment recorded from Odoo is marked shipped at once (the customer gets the \"Shipped\" e-mail) and delivered this many days after Odoo shipped it (the \"Delivered\" e-mail). 0: delivered at once. Pickup orders are ready and collected at once. To show the con notes in the \"Shipped\" e-mail, add %Shipment.TrackingLinks% to the body of its message template.",
        [$"{Prefix}.Fields.MarkDeliveredAfterDays.Range"] = "Mark delivered after (days) must be from 0 to 60.",

        // The Odoo card of an order (admin and storefront) and the badges of the admin order lists
        [$"{Prefix}.Order.Title"] = "Odoo",
        [$"{Prefix}.Order.Public.Title"] = "Delivery progress",
        [$"{Prefix}.Order.Public.SaleOrder"] = "Order {0}",
        [$"{Prefix}.Order.Status"] = "Odoo status",
        [$"{Prefix}.Order.StatusReadOn"] = "Last updated {0}",
        [$"{Prefix}.Order.StatusNeverRead"] = "Status not read yet",
        [$"{Prefix}.Order.Refresh"] = "Refresh status",
        [$"{Prefix}.Order.Send"] = "Send to Odoo",
        [$"{Prefix}.Order.SendAgain"] = "Send again",
        [$"{Prefix}.Order.Reading"] = "Reading the status from Odoo…",
        [$"{Prefix}.Order.ReadFailed"] = "The Odoo status could not be loaded. Reload the page to try again.",
        [$"{Prefix}.Order.Cancelled"] = "Cancelled in Odoo",
        [$"{Prefix}.Order.Destination"] = "Destination",
        [$"{Prefix}.Order.Kind"] = "kind",
        [$"{Prefix}.Order.State"] = "Odoo order state",
        [$"{Prefix}.Order.DeliveryStatus"] = "Delivery status",
        [$"{Prefix}.Order.AddressToCheck"] = "Address to check: {0}",
        [$"{Prefix}.Order.NoDelivery"] = "No delivery yet.",
        [$"{Prefix}.Order.Line.Product"] = "Product",
        [$"{Prefix}.Order.Line.PackName"] = "Packname",
        [$"{Prefix}.Order.Line.PoNumber"] = "PO number",
        [$"{Prefix}.Order.Line.Ordered"] = "Ordered",
        [$"{Prefix}.Order.Line.Shipped"] = "Shipped",
        [$"{Prefix}.Order.Line.ToCome"] = "To come",
        [$"{Prefix}.Order.DeliveryStatus.Pending"] = "Not shipped yet",
        [$"{Prefix}.Order.DeliveryStatus.Partial"] = "Partly shipped",
        [$"{Prefix}.Order.DeliveryStatus.Full"] = "Shipped",
        [$"{Prefix}.Order.DeliveryStatus.None"] = "Nothing to ship",
        [$"{Prefix}.Order.Delivery.State.Done"] = "Shipped on {0}",
        [$"{Prefix}.Order.Delivery.State.DoneNoDate"] = "Shipped",
        [$"{Prefix}.Order.Delivery.State.Assigned"] = "Ready to ship",
        [$"{Prefix}.Order.Delivery.State.Waiting"] = "Being prepared",
        [$"{Prefix}.Order.Delivery.State.Cancelled"] = "Cancelled",
        [$"{Prefix}.Order.Delivery.BackorderOf"] = "backorder of {0}",
        [$"{Prefix}.Order.Delivery.Scheduled"] = "Scheduled",
        [$"{Prefix}.Order.Delivery.DoneOn"] = "Done",
        [$"{Prefix}.Order.Delivery.Address"] = "Address",
        [$"{Prefix}.Order.Delivery.Carrier"] = "Carrier",
        [$"{Prefix}.Order.Delivery.ConNotes"] = "Con notes",
        [$"{Prefix}.Order.Delivery.Tracking"] = "Tracking",
        [$"{Prefix}.Order.Delivery.Weight"] = "Weight",
        [$"{Prefix}.Order.Delivery.Shipment"] = "nop shipment",
        [$"{Prefix}.Order.Delivery.ShipmentNumber"] = "Shipment #{0}",
        [$"{Prefix}.Order.Delivery.ShipmentDeleted"] = "Shipment #{0} (deleted in nop)",
        [$"{Prefix}.Order.Delivery.NotRecorded"] = "Not recorded yet: it is recorded at the next status read.",
        [$"{Prefix}.Order.Box.ConNote"] = "con note",
        [$"{Prefix}.Order.Invoices"] = "Invoices",
        [$"{Prefix}.Order.Invoice.Number"] = "Number",
        [$"{Prefix}.Order.Invoice.Type"] = "Type",
        [$"{Prefix}.Order.Invoice.Type.Invoice"] = "Invoice",
        [$"{Prefix}.Order.Invoice.Type.CreditNote"] = "Credit note",
        [$"{Prefix}.Order.Invoice.State"] = "State",
        [$"{Prefix}.Order.Invoice.PaymentState"] = "Payment",
        [$"{Prefix}.Order.Invoice.Amount"] = "Amount",
        [$"{Prefix}.Order.Invoice.Date"] = "Date",
        [$"{Prefix}.Order.Invoice.BranchOrders"] = "Orders",
        [$"{Prefix}.Order.PaymentState.NotPaid"] = "Not paid",
        [$"{Prefix}.Order.PaymentState.Partial"] = "Partly paid",
        [$"{Prefix}.Order.PaymentState.Paid"] = "Paid",
        [$"{Prefix}.Order.PaymentState.InPayment"] = "In payment",
        [$"{Prefix}.Order.PaymentState.Reversed"] = "Reversed",
        [$"{Prefix}.Order.Badge"] = "Odoo: {0}",
        [$"{Prefix}.Order.Badge.ToCancel.Hint"] = "Cancelled in nop: cancel it in Odoo by hand.",
    };
}
