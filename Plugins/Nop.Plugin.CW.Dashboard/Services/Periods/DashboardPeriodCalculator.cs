using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Services.Periods;

/// <summary>
/// Turns a dashboard period into dates, and local dates into UTC instants.
/// </summary>
internal static class DashboardPeriodCalculator
{
    /// <summary>
    /// The local dates a period covers on a given day.
    /// </summary>
    /// <param name="period">The period</param>
    /// <param name="today">Today in the store's time zone (the time part is ignored)</param>
    /// <param name="financialYearStartMonth">The month the financial year starts in (1–12; out of range reads as 7)</param>
    public static DashboardPeriodRange GetRange(DashboardPeriod period, DateTime today, int financialYearStartMonth)
    {
        today = today.Date;
        var tomorrow = today.AddDays(1);
        var thisMonth = new DateTime(today.Year, today.Month, 1);
        var financialYearStart = GetFinancialYearStart(today, financialYearStartMonth);

        return period switch
        {
            DashboardPeriod.ThisMonth => new DashboardPeriodRange(thisMonth, tomorrow),
            DashboardPeriod.Last12Months => new DashboardPeriodRange(thisMonth.AddMonths(-11), tomorrow),
            DashboardPeriod.PreviousFinancialYear => new DashboardPeriodRange(financialYearStart.AddYears(-1), financialYearStart),
            _ => new DashboardPeriodRange(financialYearStart, tomorrow),
        };
    }

    /// <summary>
    /// A period narrowed to one of its months: the days the two share. A month outside the period gives an empty
    /// range (start and end on the same day), which selects nothing.
    /// </summary>
    /// <param name="range">The period</param>
    /// <param name="month">Any day of the month (the time is ignored)</param>
    public static DashboardPeriodRange NarrowToMonth(DashboardPeriodRange range, DateTime month)
    {
        var monthStart = new DateTime(month.Year, month.Month, 1);
        var start = monthStart > range.Start ? monthStart : range.Start;
        var end = monthStart.AddMonths(1) < range.End ? monthStart.AddMonths(1) : range.End;

        return end > start ? new DashboardPeriodRange(start, end) : new DashboardPeriodRange(start, start);
    }

    /// <summary>
    /// The first day of the financial year a day falls in.
    /// </summary>
    /// <param name="day">The day</param>
    /// <param name="financialYearStartMonth">The month the financial year starts in (1–12; out of range reads as 7)</param>
    public static DateTime GetFinancialYearStart(DateTime day, int financialYearStartMonth)
    {
        if (financialYearStartMonth is < 1 or > 12)
            financialYearStartMonth = 7;

        var year = day.Month >= financialYearStartMonth ? day.Year : day.Year - 1;

        return new DateTime(year, financialYearStartMonth, 1);
    }

    /// <summary>
    /// The UTC instant of a local wall-clock time. A time skipped by a daylight-saving change (none of the
    /// period boundaries fall in one: they are midnights, and Australian zones change at 2 or 3 am) is moved
    /// forward an hour.
    /// </summary>
    /// <param name="local">The local time</param>
    /// <param name="timeZone">The store's time zone</param>
    public static DateTime ToUtc(DateTime local, TimeZoneInfo timeZone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(local))
            local = local.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
    }
}
