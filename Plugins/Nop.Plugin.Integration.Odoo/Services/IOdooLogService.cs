using Nop.Core;
using Nop.Core.Domain.Logging;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Services;

public interface IOdooLogService
{
    Task InsertLogAsync(LogLevel logLevel, int eventId, string shortMessage, string fullMessage = null,
        string entityType = null, int? odooEntityId = null, int? nopEntityId = null);

    Task<OdooLog> GetLogByIdAsync(int logId);

    Task ClearLogAsync();

    // Convenience methods
    Task InformationAsync(string shortMessage, int eventId, string fullMessage = null,
        string entityType = null, int? odooEntityId = null, int? nopEntityId = null);

    Task WarningAsync(string shortMessage, int eventId, string fullMessage = null,
        string entityType = null, int? odooEntityId = null, int? nopEntityId = null);

    Task ErrorAsync(string shortMessage, int eventId, string fullMessage = null,
        string entityType = null, int? odooEntityId = null, int? nopEntityId = null);

    // ── Log Event methods ────────────────────────────────────────────────

    /// <summary>
    /// Creates a new log event; each log call then names it by its id.
    /// </summary>
    Task<OdooLogEvent> CreateLogEventAsync(string name, SyncEventType eventType);

    /// <summary>
    /// Marks the log event as finished and stores its summary statistics.
    /// </summary>
    Task CompleteLogEventAsync(int logEventId,
        int totalCreated = 0, int totalUpdated = 0,
        int totalSkipped = 0, int totalProcessed = 0);

    Task<OdooLogEvent> GetLogEventByIdAsync(int logEventId);

    Task<IPagedList<OdooLogEvent>> GetAllLogEventsAsync(
        SyncEventType? eventType = null,
        int pageIndex = 0, int pageSize = int.MaxValue);

    Task<IPagedList<OdooLog>> GetLogsByEventIdAsync(
        int logEventId,
        int pageIndex = 0, int pageSize = int.MaxValue);

    Task DeleteLogEventsAsync(IList<OdooLogEvent> logEvents);

    /// <summary>
    /// Returns trace count and whether errors exist for each event ID.
    /// </summary>
    Task<Dictionary<int, (int TraceCount, bool HasErrors)>> GetEventStatisticsAsync(IList<int> eventIds);
}
