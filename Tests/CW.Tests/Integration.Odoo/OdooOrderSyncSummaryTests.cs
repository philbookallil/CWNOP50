using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// What a row of the Orders page says about an order and which button it offers: Send while Odoo has not taken a live
/// order, Refresh status once it has, and "to cancel in Odoo" for an order cancelled in nop after Odoo took it (Odoo
/// cannot be asked to cancel).
/// </summary>
[TestFixture]
public class OdooOrderSyncSummaryTests
{
    #region Utilities

    private static OdooOrderSend Row(OdooOrderSendState state, OdooOrderProgress progress = OdooOrderProgress.None) =>
        new() { State = state, Progress = progress };

    #endregion

    [Test]
    public void A_live_order_never_tried_offers_Send()
    {
        OdooOrderSyncSummary.For(false, null)
            .Should().Be(new OdooOrderSyncSummary(OdooOrderSyncSummary.NotSent, CanSend: true, CanRefresh: false));
    }

    [TestCase(OdooOrderSendState.Held, OdooOrderSyncSummary.Held)]
    [TestCase(OdooOrderSendState.Failed, OdooOrderSyncSummary.Failed)]
    [TestCase(OdooOrderSendState.Refused, OdooOrderSyncSummary.Refused)]
    public void A_live_order_Odoo_has_not_taken_offers_Send(OdooOrderSendState state, string status)
    {
        OdooOrderSyncSummary.For(false, Row(state)).Should().Be(new OdooOrderSyncSummary(status, true, false));
    }

    [TestCase(OdooOrderProgress.None, OdooOrderSyncSummary.Sent)]
    [TestCase(OdooOrderProgress.InProgress, OdooOrderSyncSummary.InProgress)]
    [TestCase(OdooOrderProgress.Shipped, OdooOrderSyncSummary.Shipped)]
    [TestCase(OdooOrderProgress.Invoiced, OdooOrderSyncSummary.Invoiced)]
    [TestCase(OdooOrderProgress.Cancelled, OdooOrderSyncSummary.CancelledInOdoo)]
    public void A_sent_order_shows_its_progress_and_offers_Refresh(OdooOrderProgress progress, string status)
    {
        OdooOrderSyncSummary.For(false, Row(OdooOrderSendState.Sent, progress)).Should().Be(new OdooOrderSyncSummary(status, false, true));
    }

    [Test]
    public void An_order_cancelled_after_Odoo_took_it_is_to_cancel_in_Odoo_until_Odoo_shows_it_cancelled()
    {
        OdooOrderSyncSummary.For(true, Row(OdooOrderSendState.Sent, OdooOrderProgress.InProgress))
            .Should().Be(new OdooOrderSyncSummary(OdooOrderSyncSummary.ToCancel, false, true));
        OdooOrderSyncSummary.For(true, Row(OdooOrderSendState.Sent, OdooOrderProgress.Cancelled))
            .Should().Be(new OdooOrderSyncSummary(OdooOrderSyncSummary.CancelledInOdoo, false, true));
    }

    [TestCase(null)]
    [TestCase(OdooOrderSendState.Held)]
    [TestCase(OdooOrderSendState.Refused)]
    public void A_cancelled_order_Odoo_never_took_offers_nothing(OdooOrderSendState? state)
    {
        OdooOrderSyncSummary.For(true, state is OdooOrderSendState s ? Row(s) : null)
            .Should().Be(new OdooOrderSyncSummary(OdooOrderSyncSummary.NotSentCancelled, false, false));
    }
}
