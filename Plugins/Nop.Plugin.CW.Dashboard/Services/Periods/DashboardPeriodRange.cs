namespace Nop.Plugin.CW.Dashboard.Services.Periods;

/// <summary>
/// The dates a dashboard period covers, in the store's own time zone.
/// </summary>
/// <param name="Start">The first day (local midnight)</param>
/// <param name="End">The day after the last day (local midnight, exclusive)</param>
public record DashboardPeriodRange(DateTime Start, DateTime End)
{
    /// <summary>
    /// The first of each month the period touches, in order.
    /// </summary>
    public IReadOnlyList<DateTime> Months
    {
        get
        {
            var months = new List<DateTime>();
            for (var month = new DateTime(Start.Year, Start.Month, 1); month < End; month = month.AddMonths(1))
                months.Add(month);

            return months;
        }
    }
}
