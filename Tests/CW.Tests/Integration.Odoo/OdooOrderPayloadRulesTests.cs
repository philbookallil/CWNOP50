using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The rules of the order send that need no nop or Odoo call: the destination's key and kind, the price, the retry
/// and the refusal, what a status answer says, when it is read next, and the JSON's field names.
/// </summary>
[TestFixture]
public class OdooOrderPayloadRulesTests
{
    #region Utilities

    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    private static OdooOrderStatusBranch Branch(string saleOrder, string state = "sale", string delivery = "full") =>
        new() { SaleOrder = saleOrder, State = state, DeliveryStatus = delivery };

    private static OdooOrderStatusInvoice Invoice(params string[] orders) =>
        new() { Type = "invoice", State = "posted", BranchOrders = orders.ToList() };

    private static OrderShipping Row(int packNameId, int addressId, string? method, decimal charge = 9.95m, bool pickup = false) =>
        new() { PackNameId = packNameId, ShippingAddressId = addressId, ShippingMethod = method, ShippingExclTax = charge, PickupInStore = pickup };

    #endregion

    [Test]
    public void A_destination_key_is_the_order_copy_of_its_address_or_P_for_a_pickup()
    {
        OdooOrderPayloadRules.DestinationKey(false, 4711).Should().Be("D4711");
        OdooOrderPayloadRules.DestinationKey(true, 4711).Should().Be("P");
    }

    [Test]
    public void A_packname_destination_is_an_address_and_a_method_numbered_when_one_address_has_several()
    {
        var destinations = OdooOrderPayloadRules.PackNameDestinations(new[]
        {
            Row(31, 102, "Express", 15m),
            Row(28, 102, "Standard"),
            Row(29, 102, "Standard"),
            Row(30, 101, "Standard", 5m),
            Row(33, 0, null, 0m, pickup: true),
            Row(32, 7, "Pickup", 0m, pickup: true),
            new OrderShipping { PackNameId = null, ShippingAddressId = 999, ShippingMethod = "Standard" }
        });

        destinations.Select(destination => (destination.Key, string.Join(",", destination.Rows.Select(row => row.PackNameId)), destination.ChargeExclTax))
            .Should().Equal(("D102-1", "28,29", 9.95m), ("D101", "30", 5m), ("D102-2", "31", 15m), ("P", "32,33", 0m));
        OdooOrderPayloadRules.PackNameDestinations(null!).Should().BeEmpty();
    }

    [TestCase(true, null, true)]
    [TestCase(false, null, false)]
    [TestCase(false, 1, false)]
    [TestCase(false, 2, true)]
    [TestCase(false, 3, true)]
    public void Odoo_takes_destinations_when_an_admin_says_so_or_it_reports_version_2(bool adminSaysSo, int? version, bool expected) =>
        OdooOrderPayloadRules.TakesDestinations(adminSaysSo, version).Should().Be(expected);

    [TestCase(DeliveryAddressSource.Branch, 15, 15, "A")]
    [TestCase(DeliveryAddressSource.Branch, 16, 15, "B")]
    [TestCase(DeliveryAddressSource.Branch, 15, 0, "B")]
    [TestCase(DeliveryAddressSource.PackName, 15, 15, "C")]
    [TestCase(DeliveryAddressSource.PackNameCustomer, 15, 15, "D")]
    [TestCase(DeliveryAddressSource.None, 15, 15, null)]
    public void A_packname_destination_kind_comes_from_where_the_checkout_offered_its_address(DeliveryAddressSource source,
        int sourceAddressId, int maintainedAddressId, string kind)
    {
        OdooOrderPayloadRules.PackNameKind(source, sourceAddressId, maintainedAddressId).Should().Be(kind);
    }

    [Test]
    public void The_same_place_ignores_case_and_spaces_but_not_the_country()
    {
        OdooOrderPayloadRules.SamePlace("10 Main St", " 10 main st ", null, "", "Sydney", "SYDNEY", "2000", "2000", 13, 13)
            .Should().BeTrue();
        OdooOrderPayloadRules.SamePlace("10 Main St", "10 Main St", null, null, "Sydney", "Sydney", "2000", "2000", 13, 14)
            .Should().BeFalse();
        OdooOrderPayloadRules.SamePlace("10 Main St", "12 Main St", null, null, "Sydney", "Sydney", "2000", "2000", 13, 13)
            .Should().BeFalse();
    }

    [Test]
    public void The_unit_price_is_the_line_total_over_its_quantity_to_cents()
    {
        OdooOrderPayloadRules.UnitPrice(100m, 3).Should().Be(33.33m);
        OdooOrderPayloadRules.UnitPrice(99.02m, 1).Should().Be(99.02m);
        OdooOrderPayloadRules.UnitPrice(10m, 0).Should().Be(0m);
    }

    [Test]
    public void The_on_account_list_is_comma_separated_with_case_and_spaces_ignored()
    {
        OdooOrderPayloadRules.IsListed(" Payments.CheckMoneyOrder , Payments.Manual", "payments.manual").Should().BeTrue();
        OdooOrderPayloadRules.IsListed("Payments.CheckMoneyOrder", "Payments.PayPalCommerce").Should().BeFalse();
        OdooOrderPayloadRules.IsListed("Payments.CheckMoneyOrder", null).Should().BeFalse();
        OdooOrderPayloadRules.IsListed(null, "Payments.CheckMoneyOrder").Should().BeFalse();
    }

    [Test]
    public void A_failed_send_waits_5_15_and_60_minutes_then_hourly()
    {
        new[] { 1, 2, 3, 7 }.Select(OdooOrderPayloadRules.RetryDelay)
            .Should().Equal(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(60));
    }

    [Test]
    public void Only_a_4xx_answer_about_the_order_is_a_refusal()
    {
        OdooOrderPayloadRules.IsRefusal(400).Should().BeTrue();
        OdooOrderPayloadRules.IsRefusal(422).Should().BeTrue();
        OdooOrderPayloadRules.IsRefusal(500).Should().BeFalse();
        OdooOrderPayloadRules.IsRefusal(null).Should().BeFalse();
        new[] { 401, 403, 404, 408, 429 }.Should().AllSatisfy(status => OdooOrderPayloadRules.IsRefusal(status).Should().BeFalse());
    }

    [Test]
    public void An_order_is_sent_only_once_it_has_its_number_and_is_five_minutes_old()
    {
        OdooOrderPayloadRules.IsPlacementDone("1042", Now.AddMinutes(-5), Now).Should().BeTrue();
        OdooOrderPayloadRules.IsPlacementDone("1042", Now.AddMinutes(-4), Now).Should().BeFalse();
        OdooOrderPayloadRules.IsPlacementDone("", Now.AddHours(-1), Now).Should().BeFalse();
    }

    [Test]
    public void A_held_order_is_checked_every_30_minutes_on_its_first_day_then_every_6_hours()
    {
        OdooOrderPayloadRules.HeldRecheck(TimeSpan.FromHours(23)).Should().Be(TimeSpan.FromMinutes(30));
        OdooOrderPayloadRules.HeldRecheck(TimeSpan.FromDays(2)).Should().Be(TimeSpan.FromHours(6));
    }

    [Test]
    public void A_hold_with_a_known_end_is_checked_again_when_it_ends_and_any_other_on_the_back_off()
    {
        var placedOn = Now.AddMinutes(-1);
        var endsOn = placedOn + OdooOrderPayloadRules.PlacementSettle;

        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, endsOn).Should().Be(endsOn);
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, null).Should().Be(Now.AddMinutes(30));
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now, Now.AddHours(-1)).Should().Be(Now.AddMinutes(30));
        OdooOrderPayloadRules.HeldNextAttemptOnUtc(Now, Now.AddDays(-2), null).Should().Be(Now.AddHours(6));
    }

    [Test]
    public void The_import_body_wraps_the_order_in_payload_and_leaves_out_what_is_empty()
    {
        var body = OdooApiService.SerializeBody(OdooApiService.ImportBody(new OdooImportPayload
        {
            StoreId = 2,
            OrderNumber = "NOP-1",
            Lines = { new() { ProductId = 234, Quantity = 1, BranchId = 26, Destination = "D7", UnitPrice = 11m } }
        }));

        body.Should().Be("{\"payload\":{\"store_id\":2,\"order_number\":\"NOP-1\",\"destinations\":[]," +
            "\"lines\":[{\"product_id\":234,\"quantity\":1,\"branch_id\":26,\"destination\":\"D7\",\"unit_price\":11}]}}");
    }

    [Test]
    public void A_status_with_a_branch_not_fully_delivered_is_in_progress()
    {
        var status = new OdooOrderStatusResponse { Found = true, Branches = { Branch("S1"), Branch("S2", delivery: "partial") } };

        OdooOrderPayloadRules.Summarise(status).Should().Be((OdooOrderProgress.InProgress, "S1, S2"));
    }

    [Test]
    public void A_status_fully_delivered_is_shipped_until_every_branch_order_is_on_a_posted_invoice()
    {
        var status = new OdooOrderStatusResponse { Found = true, Branches = { Branch("S1"), Branch("S2", delivery: null) }, Invoices = { Invoice("S1") } };
        OdooOrderPayloadRules.Summarise(status).Progress.Should().Be(OdooOrderProgress.Shipped);

        status.Invoices.Add(Invoice("S2"));
        OdooOrderPayloadRules.Summarise(status).Progress.Should().Be(OdooOrderProgress.Invoiced);
    }

    [Test]
    public void A_credit_note_or_a_draft_does_not_invoice_a_branch_order()
    {
        var status = new OdooOrderStatusResponse
        {
            Found = true,
            Branches = { Branch("S1") },
            Invoices =
            {
                new() { Type = "credit_note", State = "posted", BranchOrders = { "S1" } },
                new() { Type = "invoice", State = "draft", BranchOrders = { "S1" } }
            }
        };

        OdooOrderPayloadRules.Summarise(status).Progress.Should().Be(OdooOrderProgress.Shipped);
    }

    [Test]
    public void A_cancelled_branch_order_is_left_out_and_all_cancelled_is_cancelled()
    {
        var status = new OdooOrderStatusResponse { Found = true, Branches = { Branch("S1", "cancel", "pending"), Branch("S2") }, Invoices = { Invoice("S2") } };
        OdooOrderPayloadRules.Summarise(status).Progress.Should().Be(OdooOrderProgress.Invoiced);

        status.Branches[1].State = "cancel";
        OdooOrderPayloadRules.Summarise(status).Progress.Should().Be(OdooOrderProgress.Cancelled);
    }

    [Test]
    public void The_status_is_read_every_30_minutes_until_delivered_6_hourly_until_invoiced_then_daily_for_30_days()
    {
        OdooOrderPayloadRules.NextStatusRead(OdooOrderProgress.InProgress, null, Now).Should().Be(Now.AddMinutes(30));
        OdooOrderPayloadRules.NextStatusRead(OdooOrderProgress.Shipped, null, Now).Should().Be(Now.AddHours(6));
        OdooOrderPayloadRules.NextStatusRead(OdooOrderProgress.Invoiced, Now, Now).Should().Be(Now.AddDays(1));
        OdooOrderPayloadRules.NextStatusRead(OdooOrderProgress.Cancelled, Now.AddDays(-29), Now).Should().Be(Now.AddDays(1));
        OdooOrderPayloadRules.NextStatusRead(OdooOrderProgress.Invoiced, Now.AddDays(-30), Now).Should().BeNull();
    }

    [Test]
    public void The_payload_uses_the_contract_names_and_leaves_out_what_is_empty()
    {
        var payload = new OdooImportPayload
        {
            StoreId = 2,
            OrderNumber = "NOP-1",
            Destinations = { new() { Key = "D7", Kind = "A", Shipping = new() { Method = "Standard", Charge = 12.5m } } },
            Lines = { new() { LineId = 5, ProductId = 812, Quantity = 1, BranchId = 26, Destination = "D7", PackName = "James Pan", UnitPrice = 87.04m } }
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });

        json.Should().Be("{\"store_id\":2,\"order_number\":\"NOP-1\",\"destinations\":[{\"key\":\"D7\",\"kind\":\"A\",\"shipping\":{\"method\":\"Standard\",\"charge\":12.5}}]," +
            "\"lines\":[{\"line_id\":5,\"product_id\":812,\"quantity\":1,\"branch_id\":26,\"destination\":\"D7\",\"packname\":\"James Pan\",\"unit_price\":87.04}]}");
    }

    [Test]
    public void The_status_answer_reads_false_as_empty_and_a_missing_version_as_null()
    {
        var status = JsonSerializer.Deserialize<OdooOrderStatusResponse>(
            "{\"order_number\":\"NOP-1\",\"found\":true,\"branches\":[{\"branch_id\":26,\"sale_order\":\"S00231\",\"state\":\"sale\",\"delivery_status\":false,\"destination\":\"D7\"}],\"invoices\":[]}");

        status.ContractVersion.Should().BeNull();
        status.Branches[0].DeliveryStatus.Should().BeNull();
        status.Branches[0].SaleOrder.Should().Be("S00231");

        JsonSerializer.Deserialize<OdooOrderStatusResponse>("{\"found\":false,\"contract_version\":2,\"branches\":[],\"invoices\":[]}")
            .ContractVersion.Should().Be(2);
    }

    [TestCase(OdooOrderSendState.Sent, OdooOrderProgress.InProgress, 20, true)]
    [TestCase(OdooOrderSendState.Sent, OdooOrderProgress.Shipped, 16, true)]
    [TestCase(OdooOrderSendState.Sent, OdooOrderProgress.InProgress, 10, false)]
    [TestCase(OdooOrderSendState.Sent, OdooOrderProgress.Invoiced, 600, false)]
    [TestCase(OdooOrderSendState.Sent, OdooOrderProgress.Cancelled, 600, false)]
    [TestCase(OdooOrderSendState.Held, OdooOrderProgress.None, 600, false)]
    [TestCase(OdooOrderSendState.Refused, OdooOrderProgress.None, 600, false)]
    public void A_status_is_stale_when_Odoo_took_the_order_it_is_not_done_and_it_was_last_tried_over_15_minutes_ago(
        OdooOrderSendState state, OdooOrderProgress progress, int triedMinutesAgo, bool stale)
    {
        OdooOrderPayloadRules.IsStatusStale(state, progress, Now.AddMinutes(-triedMinutesAgo), Now).Should().Be(stale);
    }

    [Test]
    public void A_status_never_tried_is_stale_only_for_an_order_Odoo_took()
    {
        OdooOrderPayloadRules.IsStatusStale(OdooOrderSendState.Sent, OdooOrderProgress.None, null, Now).Should().BeTrue();
        OdooOrderPayloadRules.IsStatusStale(OdooOrderSendState.Failed, OdooOrderProgress.None, null, Now).Should().BeFalse();
    }
}
