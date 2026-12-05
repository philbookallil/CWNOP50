using System.Text.Json;
using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The status answer of the addon's <c>estore_order_status</c>, read from real answers of the staging instance
/// (<see cref="OdooStatusFixtures"/>) and from answers with fields of an unexpected shape, which must never keep the
/// rest of the answer unread.
/// </summary>
[TestFixture]
public class OdooStatusParseTests
{
    [Test]
    public void A_delivery_packed_in_a_satchel_reads_with_its_con_note_box_and_items()
    {
        var status = OdooStatusResponse(OdooStatusFixtures.Delivered5054);

        status.Found.Should().BeTrue();
        status.OrderNumber.Should().Be("NOP-5054");
        status.ContractVersion.Should().BeNull();
        status.Invoices.Should().BeEmpty();

        var branch = status.Branches.Single();
        branch.SaleOrder.Should().Be("S00145");
        branch.Kind.Should().Be("C");
        branch.AddressToCheck.Should().BeNull("Odoo sends false for an address with nothing to check");
        branch.Lines.Single().LineId.Should().Be("5100");
        branch.Lines.Single().PoNumber.Should().BeNull();
        branch.Lines.Single().Ordered.Should().Be(1m);

        var delivery = branch.Deliveries.Single();
        delivery.Reference.Should().Be("WH/OUT/00148");
        delivery.IsDone.Should().BeTrue();
        delivery.DoneOnUtc.Should().Be(new DateTime(2026, 12, 4, 21, 29, 18, DateTimeKind.Utc));
        delivery.DoneOnUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
        delivery.Tracking.Should().BeNull();
        delivery.BackorderOf.Should().BeNull();
        delivery.Weight.Should().Be(0.7m);
        delivery.Address!.ToSingleLine().Should().Be("Odoo TestC, 14 Hill St, Springfield, 4000, AU");

        var conNote = delivery.ConNotes.Single();
        conNote.Number.Should().Be("TESTBOX148");
        conNote.Url.Should().BeNull();
        conNote.Boxes.Should().Equal("SAT000001");

        var box = delivery.Boxes.Single();
        box.Name.Should().Be("SAT000001");
        box.Type.Should().Be("Satchel");
        box.Number.Should().BeNull();
        box.ConNote.Should().Be("TESTBOX148");
        box.Satchels.Should().BeEmpty();
        box.Items.Single().OrderItemId.Should().Be(5100);
        delivery.Items.Single().Quantity.Should().Be(1m);
    }

    [Test]
    public void A_backorder_names_the_delivery_it_is_the_rest_of_and_the_invoice_reads_with_its_sales_orders()
    {
        var status = OdooStatusResponse(OdooStatusFixtures.BackorderInvoiced5055);

        status.Branches.Select(branch => branch.SaleOrder).Should().Equal("S00146", "S00147");
        status.Branches.SelectMany(branch => branch.Deliveries).Select(delivery => delivery.Reference)
            .Should().Equal("WH/OUT/00149", "WH/OUT/00150", "WH/OUT/00153");
        status.Branches[1].Deliveries.Single(delivery => delivery.Reference == "WH/OUT/00153").BackorderOf.Should().Be("WH/OUT/00150");
        status.Branches[1].Lines.Select(line => line.PoNumber).Should().Equal("PO-ODOO-A", "PO-ODOO-B");

        var address = status.Branches[0].Deliveries[0].Address!;
        address.Zip.Should().BeNull();
        address.Country.Should().BeNull();

        var invoice = status.Invoices.Single();
        invoice.Number.Should().Be("INV/2026/00001");
        invoice.PaymentState.Should().Be("not_paid");
        invoice.AmountTotal.Should().Be(309.46m);
        invoice.Currency.Should().Be("USD");
        invoice.InvoiceDate.Should().Be(new DateTime(2026, 12, 4));
        invoice.BranchOrders.Should().Equal("S00147", "S00146");
    }

    [Test]
    public void A_waiting_delivery_with_no_items_and_an_address_to_check_reads()
    {
        var branch = OdooStatusResponse(OdooStatusFixtures.Waiting5056).Branches.Single();

        branch.AddressToCheck.Should().Be("no country");
        branch.DeliveryStatus.Should().Be("pending");

        var delivery = branch.Deliveries.Single();
        delivery.State.Should().Be("waiting");
        delivery.IsDone.Should().BeFalse();
        delivery.DoneOnUtc.Should().BeNull();
        delivery.Carrier.Should().BeNull();
        delivery.Items.Should().BeEmpty();
        delivery.ScheduledOnUtc.Should().Be(new DateTime(2026, 12, 2, 23, 40, 15, DateTimeKind.Utc));
    }

    [Test]
    public void An_order_Odoo_does_not_have_reads_as_not_found()
    {
        var status = OdooStatusResponse(OdooStatusFixtures.NotFound);

        status.Found.Should().BeFalse();
        status.Branches.Should().BeEmpty();
    }

    [Test]
    public void Fields_of_an_unexpected_shape_read_as_empty_and_the_rest_of_the_answer_still_reads()
    {
        const string json = """
            {"order_number": 5054, "found": true, "contract_version": "2",
             "branches": [
               {"sale_order": 145, "state": null, "lines": false, "deliveries": [
                 "not a delivery",
                 {"reference": "WH/OUT/1", "state": "done", "date_done": false, "address": "14 Hill St",
                  "con_notes": [{"number": 42, "boxes": [false, 7, "B1"]}], "boxes": {}, "items": null, "weight": "1.5"}
               ]}
             ],
             "invoices": false}
            """;

        var status = OdooStatusResponse(json);

        status.OrderNumber.Should().Be("5054");
        status.Invoices.Should().BeEmpty();

        var branch = status.Branches.Single();
        branch.SaleOrder.Should().Be("145");
        branch.State.Should().BeNull();
        branch.Lines.Should().BeEmpty();

        var delivery = branch.Deliveries.Single();
        delivery.Reference.Should().Be("WH/OUT/1");
        delivery.DoneOnUtc.Should().BeNull();
        delivery.Address.Should().BeNull();
        delivery.ConNotes.Single().Number.Should().Be("42");
        delivery.ConNotes.Single().Boxes.Should().Equal("7", "B1");
        delivery.Boxes.Should().BeEmpty();
        delivery.Items.Should().BeEmpty();
        delivery.Weight.Should().Be(1.5m);
    }

    [Test]
    public void An_answer_that_is_not_JSON_cannot_be_parsed_and_TryParse_gives_null()
    {
        FluentActions.Invoking(() => OdooOrderStatusResponse.Parse("<html>gateway timeout</html>")).Should().Throw<JsonException>();
        OdooOrderStatusResponse.TryParse("<html>gateway timeout</html>").Should().BeNull();
        OdooOrderStatusResponse.TryParse(null!).Should().BeNull();
    }

    [Test]
    public void Found_must_be_a_bool()
    {
        OdooOrderStatusResponse.TryParse("{\"found\":\"yes\"}").Should().BeNull("an order is never taken as found on a guess");
    }

    private static OdooOrderStatusResponse OdooStatusResponse(string json) =>
        OdooOrderStatusResponse.Parse(json) ?? throw new AssertionException("The answer parsed as null.");
}
