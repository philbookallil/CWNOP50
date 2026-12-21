using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Services.Logging;
using Nop.Services.ScheduleTasks;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The scheduled task that marks delivered the shipments recorded from Odoo whose days have passed
/// (<see cref="IOrderSyncService.MarkShipmentsDeliveredAsync"/>), then sends the orders that may go and reads the
/// statuses that are due (<see cref="IOrderSyncService.RunScheduledAsync"/>).
/// </summary>
/// <remarks>
/// Installed by the plugin's install and update, removed by its uninstall; nop finds it by <see cref="TypeName"/>.
/// It runs only while no order send is queued or running from the Orders page, so the two never send the same order
/// at once. The delivered step calls nothing in Odoo and goes first, with its own short budget; a failure of it is
/// logged and never keeps the send from running.
/// </remarks>
public class SendOdooOrdersTask : IScheduleTask
{
    #region Fields

    /// <summary>The task's name in nop's schedule.</summary>
    public const string TaskName = "Odoo: send orders and read their status";

    /// <summary>The type name nop finds the task by.</summary>
    public const string TypeName = "Nop.Plugin.Integration.Odoo.Services.SendOdooOrdersTask, Nop.Plugin.Integration.Odoo";

    /// <summary>Every five minutes.</summary>
    public const int Seconds = 300;

    protected readonly ILogger _logger;
    protected readonly IOdooSyncQueue _syncQueue;
    protected readonly IOrderSyncService _orderSyncService;

    #endregion

    #region Ctor

    public SendOdooOrdersTask(ILogger logger, IOdooSyncQueue syncQueue, IOrderSyncService orderSyncService)
    {
        _logger = logger;
        _syncQueue = syncQueue;
        _orderSyncService = orderSyncService;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Executes the task
    /// </summary>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task ExecuteAsync()
    {
        if (!_syncQueue.TryClaim(SyncEventType.OrderSend))
            return;

        try
        {
            try
            {
                await _orderSyncService.MarkShipmentsDeliveredAsync();
            }
            catch (Exception ex)
            {
                await _logger.ErrorAsync($"Odoo: the shipments due to be marked delivered could not be handled: {ex.Message}", ex);
            }

            await _orderSyncService.RunScheduledAsync();
        }
        finally
        {
            _syncQueue.SetSyncCompleted(SyncEventType.OrderSend);
        }
    }

    #endregion
}
