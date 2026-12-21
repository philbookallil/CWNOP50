using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Messages;
using Nop.Core.Domain.Shipping;
using Nop.Data;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Logging;
using Nop.Services.Messages;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// <c>%Shipment.TrackingLinks%</c>: the con notes of the Odoo delivery a shipment was recorded from, as links when
/// there is one, from the order's kept status; else the shipment's tracking number as text. Always encoded.
/// </summary>
[TestFixture]
public class OdooShipmentTokenConsumerTests
{
    private List<OdooOrderShipment> _records = null!;
    private List<OdooOrderSend> _sends = null!;
    private OdooSettings _settings = null!;
    private OdooShipmentTokenConsumer _consumer = null!;

    [SetUp]
    public void SetUp()
    {
        _records = new List<OdooOrderShipment>();
        _sends = new List<OdooOrderSend>();
        _settings = new OdooSettings { CourierTrackingUrls = "Standard delivery | https://track.example/?n={0}" };

        var records = new Mock<IRepository<OdooOrderShipment>>();
        records.Setup(repository => repository.Table).Returns(() => _records.AsQueryable());
        var sends = new Mock<IRepository<OdooOrderSend>>();
        sends.Setup(repository => repository.Table).Returns(() => _sends.AsQueryable());

        _consumer = new OdooShipmentTokenConsumer(Mock.Of<ILogger>(), sends.Object, records.Object, _settings);
    }

    private async Task<string> TokenAsync(Shipment shipment)
    {
        var tokens = new List<Token>();
        await _consumer.HandleEventAsync(new EntityTokensAddedEvent<Shipment>(shipment, tokens));

        var token = tokens.Should().ContainSingle().Subject;
        token.Key.Should().Be("Shipment.TrackingLinks");
        token.NeverHtmlEncoded.Should().BeTrue("the value is HTML the consumer encoded itself");
        return token.Value?.ToString() ?? string.Empty;
    }

    private Shipment OdooShipment(string statusJson, string reference = "WH/OUT/00148")
    {
        _records.Add(new OdooOrderShipment { NopOrderId = 5054, ShipmentId = 900, DeliveryReference = reference });
        _sends.Add(new OdooOrderSend { NopOrderId = 5054, StatusJson = statusJson });
        return new Shipment { Id = 900, OrderId = 5054, TrackingNumber = "TESTBOX148" };
    }

    [Test]
    public async Task An_Odoo_shipment_gives_its_con_notes_as_links()
    {
        (await TokenAsync(OdooShipment(OdooStatusFixtures.Delivered5054)))
            .Should().Be("<a href=\"https://track.example/?n=TESTBOX148\">TESTBOX148</a>");
    }

    [Test]
    public async Task A_con_note_with_no_link_is_plain_text()
    {
        _settings.CourierTrackingUrls = string.Empty;

        (await TokenAsync(OdooShipment(OdooStatusFixtures.Delivered5054))).Should().Be("TESTBOX148");
    }

    [Test]
    public async Task A_delivery_missing_from_the_kept_status_gives_the_tracking_number_as_text()
    {
        (await TokenAsync(OdooShipment(OdooStatusFixtures.Delivered5054, reference: "WH/OUT/99999"))).Should().Be("TESTBOX148");
        _records.Clear();
        _sends.Clear();
        (await TokenAsync(OdooShipment("not json"))).Should().Be("TESTBOX148");
    }

    [Test]
    public async Task A_shipment_added_by_hand_gives_its_tracking_number_encoded()
    {
        (await TokenAsync(new Shipment { Id = 901, OrderId = 5054, TrackingNumber = "<b>CN&1</b>" }))
            .Should().Be("&lt;b&gt;CN&amp;1&lt;/b&gt;");
    }

    [Test]
    public async Task A_shipment_with_no_tracking_number_gives_an_empty_token()
    {
        (await TokenAsync(new Shipment { Id = 902, OrderId = 5054 })).Should().BeEmpty();
    }

    [Test]
    public async Task The_token_is_listed_with_nop_shipment_tokens_or_when_no_group_is_given()
    {
        var shipmentGroup = new AdditionalTokensAddedEvent { TokenGroups = new[] { TokenGroupNames.ShipmentTokens } };
        var orderGroup = new AdditionalTokensAddedEvent { TokenGroups = new[] { TokenGroupNames.OrderTokens } };
        var allGroups = new AdditionalTokensAddedEvent();
        var noGroup = new AdditionalTokensAddedEvent { TokenGroups = Array.Empty<string>() };

        await _consumer.HandleEventAsync(shipmentGroup);
        await _consumer.HandleEventAsync(orderGroup);
        await _consumer.HandleEventAsync(allGroups);
        await _consumer.HandleEventAsync(noGroup);

        shipmentGroup.AdditionalTokens.Should().Equal("%Shipment.TrackingLinks%");
        orderGroup.AdditionalTokens.Should().BeEmpty();
        allGroups.AdditionalTokens.Should().Equal("%Shipment.TrackingLinks%");
        noGroup.AdditionalTokens.Should().ContainSingle().Which.Should().Be("%Shipment.TrackingLinks%", "nop's Test template page passes no group");
    }

    [Test]
    public async Task Links_made_current_by_the_shipping_code_are_used_and_no_table_is_read()
    {
        var shipment = OdooShipment(OdooStatusFixtures.Delivered5054);
        _records.Clear();
        _sends.Clear();

        using (OdooShipmentTokenScope.Begin(900, new List<OdooTrackingLink> { new("CN9", "https://x.example/CN9") }))
            (await TokenAsync(shipment)).Should().Be("<a href=\"https://x.example/CN9\">CN9</a>");

        using (OdooShipmentTokenScope.Begin(900, new List<OdooTrackingLink>()))
            (await TokenAsync(shipment)).Should().Be("TESTBOX148", "no link known: the tracking number as text");

        using (OdooShipmentTokenScope.Begin(999, new List<OdooTrackingLink> { new("CN9", null!) }))
            (await TokenAsync(shipment)).Should().Be("TESTBOX148", "another shipment's links are not this one's");
    }
}
