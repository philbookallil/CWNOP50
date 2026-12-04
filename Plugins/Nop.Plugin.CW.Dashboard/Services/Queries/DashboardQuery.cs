using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Services.Queries;

/// <summary>
/// What the dashboard's figures and reports are asked for.
/// </summary>
/// <param name="StoreId">The store (from <see cref="DashboardScope"/>; never taken from the request for a manager)</param>
/// <param name="BranchId">The branch; 0 for every branch</param>
/// <param name="Period">The period of the period-bound figures</param>
/// <param name="Month">
/// A month of the period to narrow it to (the first of the month, local); null for the whole period. A month outside
/// the period narrows it to nothing
/// </param>
public record DashboardQuery(int StoreId, int BranchId, DashboardPeriod Period, DateTime? Month = null);
