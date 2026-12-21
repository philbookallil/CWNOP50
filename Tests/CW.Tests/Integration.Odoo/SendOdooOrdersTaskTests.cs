using AwesomeAssertions;
using Moq;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Logging;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The scheduled order task: under the order-send claim it first marks the due shipments delivered, which needs no
/// Odoo, then sends and reads; a failure of the first never stops the second.
/// </summary>
[TestFixture]
public class SendOdooOrdersTaskTests
{
    private Mock<IOdooSyncQueue> _queue = null!;
    private Mock<IOrderSyncService> _orders = null!;
    private Mock<ILogger> _logger = null!;
    private List<string> _calls = null!;
    private SendOdooOrdersTask _task = null!;

    [SetUp]
    public void SetUp()
    {
        _calls = new List<string>();
        _queue = new Mock<IOdooSyncQueue>();
        _queue.Setup(queue => queue.TryClaim(SyncEventType.OrderSend)).Returns(true);
        _queue.Setup(queue => queue.SetSyncCompleted(SyncEventType.OrderSend)).Callback(() => _calls.Add("released"));
        _orders = new Mock<IOrderSyncService>();
        _orders.Setup(service => service.MarkShipmentsDeliveredAsync()).Callback(() => _calls.Add("delivered")).Returns(Task.CompletedTask);
        _orders.Setup(service => service.RunScheduledAsync()).Callback(() => _calls.Add("send and read")).Returns(Task.CompletedTask);
        _logger = new Mock<ILogger>();

        _task = new SendOdooOrdersTask(_logger.Object, _queue.Object, _orders.Object);
    }

    [Test]
    public async Task The_delivered_step_runs_first_then_the_send_and_read_then_the_claim_is_released()
    {
        await _task.ExecuteAsync();

        _calls.Should().Equal("delivered", "send and read", "released");
    }

    [Test]
    public async Task A_failed_delivered_step_is_logged_and_the_send_and_read_still_run()
    {
        _orders.Setup(service => service.MarkShipmentsDeliveredAsync()).ThrowsAsync(new InvalidOperationException("log table gone"));

        await _task.ExecuteAsync();

        _calls.Should().Equal("send and read", "released");
        _logger.Verify(logger => logger.ErrorAsync(It.Is<string>(message => message.Contains("log table gone")), It.IsAny<Exception>(), null), Times.Once);
    }

    [Test]
    public async Task Nothing_runs_while_a_send_holds_the_claim()
    {
        _queue.Setup(queue => queue.TryClaim(SyncEventType.OrderSend)).Returns(false);

        await _task.ExecuteAsync();

        _calls.Should().BeEmpty();
    }
}
