using LinqToDB;
using LinqToDB.Data;
using Nop.Plugin.CW.Dashboard.Services.Periods;
using Nop.Plugin.CW.Dashboard.Settings;
using Nop.Services.Configuration;
using Nop.Services.Helpers;

namespace Nop.Plugin.CW.Dashboard.Services.Queries;

/// <summary>
/// What every query of a store needs: its time zone, its dashboard settings and the period's dates.
/// </summary>
/// <param name="TimeZone">The store's time zone</param>
/// <param name="Settings">The store's dashboard settings</param>
/// <param name="Range">The local dates the query covers (the period, narrowed to the query's month when it has one)</param>
public record DashboardContext(TimeZoneInfo TimeZone, DashboardSettings Settings, DashboardPeriodRange Range)
{
    public DateTime FromUtc => DashboardPeriodCalculator.ToUtc(Range.Start, TimeZone);

    public DateTime ToUtc => DashboardPeriodCalculator.ToUtc(Range.End, TimeZone);
}

/// <summary>
/// Resolves a query's store time zone, settings and dates, for the dashboard figures and the reports alike.
/// </summary>
public interface IDashboardContextService
{
    /// <summary>
    /// The context of a query.
    /// </summary>
    Task<DashboardContext> GetContextAsync(DashboardQuery query);
}

/// <inheritdoc />
public class DashboardContextService : IDashboardContextService
{
    #region Fields

    protected readonly ISettingService _settingService;

    #endregion

    #region Ctor

    public DashboardContextService(ISettingService settingService)
    {
        _settingService = settingService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The store's time zone: nop's store setting, else the server's own zone (nop's fallback too).
    /// </summary>
    protected virtual async Task<TimeZoneInfo> GetStoreTimeZoneAsync(int storeId)
    {
        var dateTimeSettings = await _settingService.LoadSettingAsync<DateTimeSettings>(storeId);

        if (!string.IsNullOrWhiteSpace(dateTimeSettings.DefaultStoreTimeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(dateTimeSettings.DefaultStoreTimeZoneId.Trim(), out var timeZone))
            return timeZone;

        return TimeZoneInfo.Local;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<DashboardContext> GetContextAsync(DashboardQuery query)
    {
        var timeZone = await GetStoreTimeZoneAsync(query.StoreId);
        var settings = await _settingService.LoadSettingAsync<DashboardSettings>(query.StoreId);
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).Date;
        var range = DashboardPeriodCalculator.GetRange(query.Period, today, settings.FinancialYearStartMonth);
        if (query.Month.HasValue)
            range = DashboardPeriodCalculator.NarrowToMonth(range, query.Month.Value);

        return new DashboardContext(timeZone, settings, range);
    }

    #endregion
}

/// <summary>
/// The parameters <see cref="DashboardSql"/> takes.
/// </summary>
internal static class DashboardSqlParameters
{
    /// <summary>
    /// <c>@storeId</c> and <c>@branchId</c>, then any others.
    /// </summary>
    public static DataParameter[] Scope(DashboardQuery query, params DataParameter[] more) =>
        new[]
        {
            new DataParameter("storeId", query.StoreId, DataType.Int32),
            new DataParameter("branchId", query.BranchId, DataType.Int32)
        }.Concat(more).ToArray();

    /// <summary>
    /// The scope, <c>@fromUtc</c> and <c>@toUtc</c>, then any others.
    /// </summary>
    public static DataParameter[] Period(DashboardQuery query, DashboardContext context, params DataParameter[] more) =>
        Scope(query, new[]
        {
            new DataParameter("fromUtc", context.FromUtc, DataType.DateTime2),
            new DataParameter("toUtc", context.ToUtc, DataType.DateTime2)
        }.Concat(more).ToArray());
}
