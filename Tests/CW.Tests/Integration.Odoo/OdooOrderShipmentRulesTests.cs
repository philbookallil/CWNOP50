using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which of Odoo's deliveries become nop shipments, what each one holds, and its tracking number.
/// </summary>
[TestFixture]
public class OdooOrderShipmentRulesTests
{
    #region Utilities

    private static readonly HashSet<string> NoneRecorded = new(StringComparer.OrdinalIgnoreCase);

    private static OdooOrderStatusDelivery Delivery(params (string LineId, decimal? Quantity)[] items) => new()
    {
        Reference = "WH/OUT/1",
        State = "done",
        Items = items.Select(item => new OdooOrderStatusItem { LineId = item.LineId, Product = "Polo", Quantity = item.Quantity }).ToList()
    };

    private static Dictionary<int, OdooPlannableOrderItem> OrderItems(params OdooPlannableOrderItem[] items) =>
        items.ToDictionary(item => item.OrderItemId);

    #endregion

    [Test]
    public void Done_deliveries_of_live_sales_orders_are_recorded_oldest_first_with_the_backorder_after_its_first()
    {
        var status = OdooOrderStatusResponse.Parse(OdooStatusFixtures.BackorderInvoiced5055);

        OdooOrderShipmentRules.SelectDeliveries(status, NoneRecorded).Select(pair => pair.Delivery.Reference)
            .Should().Equal("WH/OUT/00149", "WH/OUT/00150", "WH/OUT/00153");
    }

    [Test]
    public void A_delivery_already_recorded_is_left_out_whatever_its_case()
    {
        var status = OdooOrderStatusResponse.Parse(OdooStatusFixtures.BackorderInvoiced5055);
        var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wh/out/00149" };

        OdooOrderShipmentRules.SelectDeliveries(status, recorded).Select(pair => pair.Delivery.Reference)
            .Should().Equal("WH/OUT/00150", "WH/OUT/00153");
    }

    [Test]
    public void Only_done_deliveries_with_a_reference_of_sales_orders_Odoo_has_not_cancelled_are_recorded()
    {
        var status = new OdooOrderStatusResponse
        {
            Found = true,
            Branches =
            {
                new OdooOrderStatusBranch
                {
                    State = "sale",
                    Deliveries =
                    {
                        new() { Reference = "WH/OUT/1", State = "assigned" },
                        new() { Reference = "WH/OUT/2", State = "cancel" },
                        new() { Reference = null, State = "done" },
                        new() { Reference = new string('X', 65), State = "done" },
                        new() { Reference = "WH/OUT/3", State = "DONE" },
                        new() { Reference = "wh/out/3", State = "done" }
                    }
                },
                new OdooOrderStatusBranch { State = "cancel", Deliveries = { new() { Reference = "WH/OUT/4", State = "done" } } }
            }
        };

        OdooOrderShipmentRules.SelectDeliveries(status, NoneRecorded).Select(pair => pair.Delivery.Reference).Should().Equal("WH/OUT/3");
        OdooOrderShipmentRules.HasDoneDelivery(status).Should().BeTrue();
    }

    [Test]
    public void An_answer_without_the_order_or_without_a_done_delivery_records_nothing()
    {
        OdooOrderShipmentRules.SelectDeliveries(OdooOrderStatusResponse.Parse(OdooStatusFixtures.NotFound), NoneRecorded).Should().BeEmpty();
        OdooOrderShipmentRules.SelectDeliveries(null!, NoneRecorded).Should().BeEmpty();
        OdooOrderShipmentRules.HasDoneDelivery(OdooOrderStatusResponse.Parse(OdooStatusFixtures.Waiting5056)).Should().BeFalse();
        OdooOrderShipmentRules.HasDoneDelivery(OdooOrderStatusResponse.Parse(OdooStatusFixtures.Delivered5054)).Should().BeTrue();
    }

    [Test]
    public void A_plan_holds_the_order_items_nop_ships_in_whole_units_and_says_what_it_left_out()
    {
        var plan = OdooOrderShipmentRules.PlanShipment(
            Delivery(("5100", 2m), ("9999", 1m), ("abc", 1m), ("5101", 1m), ("5102", 1.5m), ("5103", 0m), ("5100", 1m)),
            OrderItems(new(5100, true, 5, 0.7m), new(5101, false, 1, null), new(5102, true, 2, null), new(5103, true, 1, null)));

        plan.Lines.Should().Equal(new OdooShipmentPlanLine(5100, 3));
        plan.TotalWeight.Should().Be(2.1m);
        plan.Warnings.Should().HaveCount(5);
        plan.Warnings.Should().Contain(warning => warning.StartsWith("Line '9999'") && warning.EndsWith("not an item of this order; left out."));
        plan.Warnings.Should().Contain(warning => warning.StartsWith("Line 'abc'"));
        plan.Warnings.Should().Contain("Line 5101 (Polo) is not shipped in nop; left out.");
        plan.Warnings.Should().Contain(warning => warning.StartsWith("Line 5102") && warning.Contains("not a whole number"));
        plan.Warnings.Should().Contain(warning => warning.StartsWith("Line 5103") && warning.Contains("not a whole number"));
    }

    [Test]
    public void A_plan_never_ships_more_than_nop_can_still_add()
    {
        var plan = OdooOrderShipmentRules.PlanShipment(Delivery(("5100", 3m), ("5101", 2m)),
            OrderItems(new(5100, true, 1, null), new(5101, true, 0, null)));

        plan.Lines.Should().Equal(new OdooShipmentPlanLine(5100, 1));
        plan.TotalWeight.Should().BeNull();
        plan.Warnings.Should().Equal("Line 5100: 2 of 3 already in nop shipments; 1 recorded.", "Line 5101: all 2 already in nop shipments.");
    }

    [Test]
    public void A_delivery_whose_units_were_all_shipped_by_hand_plans_no_lines()
    {
        OdooOrderShipmentRules.PlanShipment(Delivery(("5100", 1m)), OrderItems(new OdooPlannableOrderItem(5100, true, 0, 0.7m))).Lines.Should().BeEmpty();
    }

    [Test]
    public void The_tracking_number_is_the_con_notes_distinct_in_order_else_Odoo_tracking_else_none()
    {
        OdooOrderShipmentRules.TrackingNumber(new OdooOrderStatusDelivery
        {
            Tracking = "TRK",
            ConNotes = { new() { Number = "CN1" }, new() { Number = " cn1 " }, new() { Number = null }, new() { Number = "CN2" } }
        }).Should().Be("CN1, CN2");

        OdooOrderShipmentRules.TrackingNumber(new OdooOrderStatusDelivery { Tracking = " TRK " }).Should().Be("TRK");
        OdooOrderShipmentRules.TrackingNumber(new OdooOrderStatusDelivery()).Should().BeNull();
    }
}
