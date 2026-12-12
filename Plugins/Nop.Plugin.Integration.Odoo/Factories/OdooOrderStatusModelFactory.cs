using System.Globalization;
using Nop.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Infrastructure;
using Nop.Plugin.Integration.Odoo.Models.Orders;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Security;
using Nop.Services.Shipping;

namespace Nop.Plugin.Integration.Odoo.Factories;

/// <inheritdoc />
public class OdooOrderStatusModelFactory : IOdooOrderStatusModelFactory
{
    #region Fields

    protected const string Prefix = OdooLocaleResources.Prefix + ".Order";

    protected readonly IDateTimeHelper _dateTimeHelper;
    protected readonly ILocalizationService _localizationService;
    protected readonly IOdooShipmentService _odooShipmentService;
    protected readonly IPermissionService _permissionService;
    protected readonly IShipmentService _shipmentService;
    protected readonly OdooSettings _settings;
    protected readonly IOdooApiKeyProtector _apiKeyProtector;

    #endregion

    #region Ctor

    public OdooOrderStatusModelFactory(IDateTimeHelper dateTimeHelper,
        ILocalizationService localizationService,
        IOdooShipmentService odooShipmentService,
        IPermissionService permissionService,
        IShipmentService shipmentService,
        OdooSettings settings,
        IOdooApiKeyProtector apiKeyProtector)
    {
        _dateTimeHelper = dateTimeHelper;
        _localizationService = localizationService;
        _odooShipmentService = odooShipmentService;
        _permissionService = permissionService;
        _shipmentService = shipmentService;
        _settings = settings;
        _apiKeyProtector = apiKeyProtector;
    }

    #endregion

    #region Utilities

    protected async Task<string> TextAsync(string key) => await _localizationService.GetResourceAsync($"{Prefix}.{key}");

    protected static string Quantity(decimal? value) => value?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;

    protected static string Weight(decimal? kg) => kg is decimal value && value > 0 ? value.ToString("0.###", CultureInfo.CurrentCulture) + " kg" : null;

    protected async Task<string> LocalAsync(DateTime? utc, string format)
    {
        if (utc is not DateTime value)
            return null;

        return (await _dateTimeHelper.ConvertToUserTimeAsync(value, DateTimeKind.Utc)).ToString(format, CultureInfo.CurrentCulture);
    }

    protected async Task<string> DeliveryStatusTextAsync(string status) => status?.ToLowerInvariant() switch
    {
        "pending" => await TextAsync("DeliveryStatus.Pending"),
        "partial" => await TextAsync("DeliveryStatus.Partial"),
        "full" => await TextAsync("DeliveryStatus.Full"),
        null or "" => await TextAsync("DeliveryStatus.None"),
        _ => status
    };

    protected async Task<string> DeliveryStateTextAsync(OdooOrderStatusDelivery delivery)
    {
        if (delivery.IsDone)
        {
            var doneOn = await LocalAsync(delivery.DoneOnUtc, "d");
            return doneOn == null
                ? await TextAsync("Delivery.State.DoneNoDate")
                : string.Format(await TextAsync("Delivery.State.Done"), doneOn);
        }

        if (delivery.IsCancelled)
            return await TextAsync("Delivery.State.Cancelled");

        return string.Equals(delivery.State, "assigned", StringComparison.OrdinalIgnoreCase)
            ? await TextAsync("Delivery.State.Assigned")
            : await TextAsync("Delivery.State.Waiting");
    }

    protected async Task<string> PaymentStateTextAsync(string state) => state?.ToLowerInvariant() switch
    {
        "not_paid" => await TextAsync("PaymentState.NotPaid"),
        "partial" => await TextAsync("PaymentState.Partial"),
        "paid" => await TextAsync("PaymentState.Paid"),
        "in_payment" => await TextAsync("PaymentState.InPayment"),
        "reversed" => await TextAsync("PaymentState.Reversed"),
        _ => state
    };

    protected static List<OdooItemModel> Items(IEnumerable<OdooOrderStatusItem> items) =>
        items.Select(item => new OdooItemModel(item.Product, Quantity(item.Quantity))).ToList();

    /// <summary>
    /// The model of every branch order and invoice of a status answer.
    /// </summary>
    protected async Task FillAsync(OdooOrderStatusModel model, OdooOrderStatusResponse status, bool isAdmin,
        IDictionary<string, Domain.OdooOrderShipment> recorded, ISet<int> existingShipmentIds, bool canViewShipments)
    {
        var table = OdooTrackingLinks.ParseTable(_settings.CourierTrackingUrls);

        foreach (var branch in status.Branches)
        {
            // The customer is shown neither a sales order Odoo cancelled nor (below) a cancelled delivery
            if (!isAdmin && branch.IsCancelled)
                continue;

            var branchModel = new OdooBranchOrderModel
            {
                SaleOrder = branch.SaleOrder,
                Branch = branch.Branch,
                Destination = branch.Destination,
                Kind = branch.Kind,
                State = branch.State,
                IsCancelled = branch.IsCancelled,
                DeliveryStatus = await DeliveryStatusTextAsync(branch.DeliveryStatus),
                AddressToCheck = isAdmin ? branch.AddressToCheck : null,
                Lines = branch.Lines.Select(line => new OdooLineModel
                {
                    Product = line.Product,
                    PackName = line.PackName,
                    PoNumber = line.PoNumber,
                    CostCentre = line.CostCentre,
                    Ordered = Quantity(line.Ordered),
                    Shipped = Quantity(line.Shipped),
                    ToCome = Quantity(line.ToCome)
                }).ToList()
            };

            foreach (var delivery in branch.Deliveries)
            {
                if (!isAdmin && delivery.IsCancelled)
                    continue;

                var conNotes = delivery.ConNotes
                    .Where(note => !string.IsNullOrWhiteSpace(note.Number))
                    .Select(note => new OdooLinkModel(note.Number, OdooTrackingLinks.For(delivery.Carrier, note.Number, note.Url, table)))
                    .ToList();

                var deliveryModel = new OdooDeliveryModel
                {
                    Reference = delivery.Reference,
                    State = delivery.State,
                    StateText = await DeliveryStateTextAsync(delivery),
                    IsDone = delivery.IsDone,
                    BackorderOf = delivery.BackorderOf,
                    ScheduledOn = await LocalAsync(delivery.ScheduledOnUtc, "g"),
                    DoneOn = await LocalAsync(delivery.DoneOnUtc, "g"),
                    Address = delivery.Address?.ToSingleLine(),
                    Carrier = delivery.Carrier,
                    ConNotes = conNotes,
                    Tracking = conNotes.Count == 0 && !string.IsNullOrWhiteSpace(delivery.Tracking)
                        ? new OdooLinkModel(delivery.Tracking, OdooTrackingLinks.For(delivery.Carrier, delivery.Tracking, null, table))
                        : null,
                    Weight = Weight(delivery.Weight),
                    Items = Items(delivery.Items),
                    Boxes = delivery.Boxes.Select(box => new OdooBoxModel
                    {
                        Name = box.Name,
                        Type = box.Type,
                        Number = box.Number,
                        Weight = Weight(box.Weight),
                        ConNote = string.IsNullOrWhiteSpace(box.ConNote)
                            ? null
                            : new OdooLinkModel(box.ConNote, OdooTrackingLinks.For(delivery.Carrier, box.ConNote, box.ConNoteUrl, table)),
                        Satchels = box.Satchels.Select(satchel => new OdooSatchelModel
                        {
                            Name = satchel.Name,
                            PackName = satchel.PackName,
                            Department = satchel.Department,
                            Items = Items(satchel.Items)
                        }).ToList(),
                        Items = Items(box.Items)
                    }).ToList()
                };

                if (isAdmin && delivery.Reference != null && recorded.TryGetValue(delivery.Reference, out var row))
                {
                    deliveryModel.IsRecorded = true;
                    deliveryModel.ShipmentId = row.ShipmentId;
                    deliveryModel.ShipmentExists = row.ShipmentId is int shipmentId && existingShipmentIds.Contains(shipmentId);
                    deliveryModel.CanViewShipment = canViewShipments;
                    deliveryModel.RecordedNote = row.Note;
                }

                branchModel.Deliveries.Add(deliveryModel);
            }

            model.BranchOrders.Add(branchModel);
        }

        foreach (var invoice in status.Invoices)
        {
            // Odoo sends posted ones; the storefront never shows another
            if (!isAdmin && !string.Equals(invoice.State, "posted", StringComparison.OrdinalIgnoreCase))
                continue;

            var isCreditNote = !string.Equals(invoice.Type, "invoice", StringComparison.OrdinalIgnoreCase);
            model.Invoices.Add(new OdooInvoiceModel
            {
                Number = invoice.Number,
                Type = await TextAsync(isCreditNote ? "Invoice.Type.CreditNote" : "Invoice.Type.Invoice"),
                State = invoice.State,
                PaymentState = await PaymentStateTextAsync(invoice.PaymentState),
                Amount = invoice.AmountTotal is decimal amount
                    ? $"{amount.ToString("N2", CultureInfo.CurrentCulture)} {invoice.Currency}".Trim()
                    : null,
                Date = invoice.InvoiceDate?.ToString("d", CultureInfo.CurrentCulture) ?? invoice.Date,
                BranchOrders = string.Join(", ", invoice.BranchOrders)
            });
        }
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<OdooOrderStatusModel> PrepareAdminModelAsync(Order order, OdooOrderSend send)
    {
        ArgumentNullException.ThrowIfNull(order);

        var summary = OdooOrderSyncSummary.For(order.Deleted || order.OrderStatus == OrderStatus.Cancelled, send);
        var model = new OdooOrderStatusModel
        {
            OrderId = order.Id,
            IsAdmin = true,
            Summary = summary.Status,
            Message = send?.Message,
            StatusReadOn = await LocalAsync(send?.StatusReadOnUtc, "g"),
            CanManage = await _permissionService.AuthorizeAsync(OdooPermissionConfigManager.SEND_ORDERS),
            CanRefresh = summary.CanRefresh,
            CanSend = summary.CanSend,
            ReadOnOpen = send != null && !order.Deleted && order.OrderStatus != OrderStatus.Cancelled
                && !string.IsNullOrWhiteSpace(_settings.OdooUrl) && _apiKeyProtector.CanRead(_settings.ApiKeyProtected)
                && OdooOrderPayloadRules.IsStatusStale(send.State, send.Progress, send.StatusTriedOnUtc, DateTime.UtcNow)
        };

        var status = send?.State == OdooOrderSendState.Sent ? OdooOrderStatusResponse.TryParse(send.StatusJson) : null;
        if (status?.Found != true)
            return model;

        model.HasStatus = true;

        var recorded = (await _odooShipmentService.GetRecordedDeliveriesAsync(order.Id))
            .GroupBy(row => row.DeliveryReference, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var shipmentIds = recorded.Values.Where(row => row.ShipmentId.HasValue).Select(row => row.ShipmentId.Value).ToArray();
        var existing = shipmentIds.Length == 0
            ? new HashSet<int>()
            : (await _shipmentService.GetShipmentsByIdsAsync(shipmentIds)).Select(shipment => shipment.Id).ToHashSet();

        var canViewShipments = await _permissionService.AuthorizeAsync(StandardPermission.Orders.SHIPMENTS_VIEW);

        await FillAsync(model, status, isAdmin: true, recorded, existing, canViewShipments);

        return model;
    }

    /// <inheritdoc />
    public async Task<OdooOrderStatusModel> PreparePublicModelAsync(Order order, OdooOrderSend send)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (send?.State != OdooOrderSendState.Sent)
            return null;

        var status = OdooOrderStatusResponse.TryParse(send.StatusJson);
        if (status?.Found != true || status.Branches.Count == 0)
            return null;

        var model = new OdooOrderStatusModel
        {
            OrderId = order.Id,
            HasStatus = true,
            StatusReadOn = await LocalAsync(send.StatusReadOnUtc, "g")
        };

        await FillAsync(model, status, isAdmin: false, new Dictionary<string, Domain.OdooOrderShipment>(), new HashSet<int>(), false);

        // Every sales order cancelled in Odoo and no invoice: nothing to tell the customer
        return model.BranchOrders.Count == 0 && model.Invoices.Count == 0 ? null : model;
    }

    #endregion
}
