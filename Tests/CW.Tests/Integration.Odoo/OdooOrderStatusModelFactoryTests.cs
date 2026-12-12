using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Moq;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Factories;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Security;
using Nop.Services.Shipping;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The Odoo cards drawn from a kept status: the customer's leaves out what Odoo cancelled, the admin's shows
/// everything with the nop shipment each delivery was recorded as.
/// </summary>
[TestFixture]
public class OdooOrderStatusModelFactoryTests
{
    #region Utilities

    private readonly Order _order = new() { Id = 5055, CustomOrderNumber = "NOP-5055", OrderStatus = OrderStatus.Processing };
    private List<OdooOrderShipment> _recorded = null!;
    private List<Shipment> _existingShipments = null!;
    private bool _canViewShipments;
    private OdooOrderStatusModelFactory _factory = null!;
    private OdooSettings _settings = null!;
    private readonly OdooApiKeyProtector _protector = new(new EphemeralDataProtectionProvider());

    [SetUp]
    public void SetUp()
    {
        _recorded = new List<OdooOrderShipment>();
        _existingShipments = new List<Shipment>();
        _canViewShipments = true;
        _settings = new OdooSettings();

        var dates = new Mock<IDateTimeHelper>();
        dates.Setup(helper => helper.ConvertToUserTimeAsync(It.IsAny<DateTime>(), It.IsAny<DateTimeKind>()))
            .ReturnsAsync((DateTime value, DateTimeKind _) => value);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        var odooShipments = new Mock<IOdooShipmentService>();
        odooShipments.Setup(service => service.GetRecordedDeliveriesAsync(It.IsAny<int>())).ReturnsAsync(() => _recorded);

        var permissions = new Mock<IPermissionService>();
        permissions.Setup(service => service.AuthorizeAsync(It.IsAny<string>()))
            .ReturnsAsync((string permission) => permission != StandardPermission.Orders.SHIPMENTS_VIEW || _canViewShipments);

        var shipments = new Mock<IShipmentService>();
        shipments.Setup(service => service.GetShipmentsByIdsAsync(It.IsAny<int[]>()))
            .ReturnsAsync((int[] ids) => _existingShipments.Where(shipment => ids.Contains(shipment.Id)).ToList());

        _factory = new OdooOrderStatusModelFactory(dates.Object, localization.Object, odooShipments.Object, permissions.Object,
            shipments.Object, _settings, _protector);
    }

    /// <summary>
    /// NOP-5055's status (sales orders S00146 and S00147, one invoice), changed by <paramref name="change"/>.
    /// </summary>
    private static OdooOrderSend Sent(Action<JsonNode>? change = null)
    {
        var json = JsonNode.Parse(OdooStatusFixtures.BackorderInvoiced5055)!;
        change?.Invoke(json);

        return new OdooOrderSend
        {
            NopOrderId = 5055,
            State = OdooOrderSendState.Sent,
            Progress = OdooOrderProgress.Invoiced,
            StatusJson = json.ToJsonString(),
            StatusReadOnUtc = DateTime.UtcNow
        };
    }

    #endregion

    [Test]
    public async Task The_customer_card_leaves_out_a_sales_order_Odoo_cancelled_which_the_admin_card_shows()
    {
        var send = Sent(json => json["branches"]![0]!["state"] = "cancel");

        var publicModel = await _factory.PreparePublicModelAsync(_order, send);
        var adminModel = await _factory.PrepareAdminModelAsync(_order, send);

        publicModel!.BranchOrders.Select(branch => branch.SaleOrder).Should().Equal("S00147");
        adminModel.BranchOrders.Select(branch => branch.SaleOrder).Should().Equal("S00146", "S00147");
        adminModel.BranchOrders[0].IsCancelled.Should().BeTrue();
    }

    [Test]
    public async Task The_customer_card_leaves_out_a_cancelled_delivery()
    {
        var send = Sent(json => json["branches"]![1]!["deliveries"]![0]!["state"] = "cancel");

        var publicModel = await _factory.PreparePublicModelAsync(_order, send);
        var adminModel = await _factory.PrepareAdminModelAsync(_order, send);

        publicModel!.BranchOrders[1].Deliveries.Should().HaveCount(adminModel.BranchOrders[1].Deliveries.Count - 1);
    }

    [Test]
    public async Task An_order_whose_sales_orders_Odoo_all_cancelled_and_never_invoiced_draws_no_customer_card()
    {
        var send = Sent(json =>
        {
            foreach (var branch in json["branches"]!.AsArray())
                branch!["state"] = "cancel";
            json["invoices"] = new JsonArray();
        });

        (await _factory.PreparePublicModelAsync(_order, send)).Should().BeNull();
    }

    [Test]
    public async Task The_customer_card_is_drawn_only_from_a_status_Odoo_found()
    {
        (await _factory.PreparePublicModelAsync(_order, null!)).Should().BeNull();
        (await _factory.PreparePublicModelAsync(_order, new OdooOrderSend { State = OdooOrderSendState.Held })).Should().BeNull();
        (await _factory.PreparePublicModelAsync(_order, Sent(json => json["found"] = false))).Should().BeNull();
    }

    [Test]
    public async Task The_admin_card_says_which_nop_shipment_each_delivery_became_and_whether_it_still_exists()
    {
        _recorded.Add(new OdooOrderShipment { DeliveryReference = "wh/out/00149", ShipmentId = 900 });
        _recorded.Add(new OdooOrderShipment { DeliveryReference = "WH/OUT/00150", ShipmentId = 901 });
        _recorded.Add(new OdooOrderShipment { DeliveryReference = "WH/OUT/00153", Note = "Nothing left to record." });
        _existingShipments.Add(new Shipment { Id = 900 });
        _canViewShipments = false;

        var deliveries = (await _factory.PrepareAdminModelAsync(_order, Sent()))
            .BranchOrders.SelectMany(branch => branch.Deliveries).ToDictionary(delivery => delivery.Reference);

        deliveries["WH/OUT/00149"].Should().BeEquivalentTo(new { IsRecorded = true, ShipmentId = (int?)900, ShipmentExists = true, CanViewShipment = false });
        deliveries["WH/OUT/00150"].Should().BeEquivalentTo(new { IsRecorded = true, ShipmentId = (int?)901, ShipmentExists = false });
        deliveries["WH/OUT/00153"].Should().BeEquivalentTo(new { IsRecorded = true, ShipmentId = (int?)null, RecordedNote = "Nothing left to record." });
    }

    [Test]
    public async Task The_admin_card_reads_on_open_only_with_a_saved_key_this_server_can_read()
    {
        var send = Sent();
        send.Progress = OdooOrderProgress.Shipped;
        send.StatusTriedOnUtc = null;
        _settings.OdooUrl = "https://odoo.test";

        _settings.ApiKeyProtected = _protector.Protect("key");
        (await _factory.PrepareAdminModelAsync(_order, send)).ReadOnOpen.Should().BeTrue();

        _settings.ApiKeyProtected += "x";
        (await _factory.PrepareAdminModelAsync(_order, send)).ReadOnOpen.Should().BeFalse("the read would only fail");

        _settings.ApiKeyProtected = string.Empty;
        (await _factory.PrepareAdminModelAsync(_order, send)).ReadOnOpen.Should().BeFalse();
    }
}
