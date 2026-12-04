namespace Nop.Plugin.CW.Dashboard.Domain;

/// <summary>
/// The period the dashboard's figures cover.
/// </summary>
public enum DashboardPeriod
{
    /// <summary>
    /// From the start of the current financial year to today.
    /// </summary>
    FinancialYearToDate = 1,

    /// <summary>
    /// From the first of the current month to today.
    /// </summary>
    ThisMonth = 2,

    /// <summary>
    /// The last twelve whole months and the current month to date.
    /// </summary>
    Last12Months = 3,

    /// <summary>
    /// The whole of the previous financial year.
    /// </summary>
    PreviousFinancialYear = 4
}
