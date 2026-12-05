using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The Odoo badge of an order on the admin order lists: none for an order never sent, the message of one held,
/// failed or refused, the sales orders of one Odoo took, and a red "cancel it in Odoo" for one cancelled in nop.
/// </summary>
[TestFixture]
public class OdooOrderBadgeTests
{
    private const string ToCancelTitle = "Cancelled in nop: cancel it in Odoo by hand.";

    private static OdooOrderSend Row(OdooOrderSendState state, OdooOrderProgress progress = OdooOrderProgress.None) =>
        new() { State = state, Progress = progress, Message = "No branch.", OdooOrderNames = "S00145, S00146" };

    private static OdooOrderBadge Badge(bool cancelled, OdooOrderSend send) =>
        OdooOrderBadge.For(OdooOrderSyncSummary.For(cancelled, send), send, ToCancelTitle);

    [Test]
    public void An_order_never_sent_has_no_badge()
    {
        Badge(false, null!).Should().BeNull();
        Badge(true, Row(OdooOrderSendState.Held)).Should().BeNull("a cancelled order Odoo never took is nothing to act on");
    }

    [TestCase(OdooOrderSendState.Held, "yellow")]
    [TestCase(OdooOrderSendState.Failed, "red")]
    [TestCase(OdooOrderSendState.Refused, "red")]
    public void An_order_Odoo_has_not_taken_shows_why(OdooOrderSendState state, string colour)
    {
        Badge(false, Row(state)).Should().Be(new OdooOrderBadge(colour, "No branch."));
    }

    [TestCase(OdooOrderProgress.None, "blue")]
    [TestCase(OdooOrderProgress.InProgress, "blue")]
    [TestCase(OdooOrderProgress.Shipped, "green")]
    [TestCase(OdooOrderProgress.Invoiced, "green")]
    [TestCase(OdooOrderProgress.Cancelled, "grey")]
    public void An_order_Odoo_took_shows_its_sales_orders(OdooOrderProgress progress, string colour)
    {
        Badge(false, Row(OdooOrderSendState.Sent, progress)).Should().Be(new OdooOrderBadge(colour, "S00145, S00146"));
    }

    [Test]
    public void An_order_cancelled_in_nop_that_Odoo_still_has_asks_for_the_cancel_in_Odoo()
    {
        Badge(true, Row(OdooOrderSendState.Sent, OdooOrderProgress.InProgress)).Should().Be(new OdooOrderBadge("red", ToCancelTitle));
    }
}
