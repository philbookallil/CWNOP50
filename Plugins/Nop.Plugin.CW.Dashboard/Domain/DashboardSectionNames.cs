namespace Nop.Plugin.CW.Dashboard.Domain;

/// <summary>
/// The dashboard's sections: their system names, their place on the page and their defaults.
/// </summary>
/// <remarks>
/// A section added later (approvals, vending, insights, AI questions) is one more entry here and one more
/// section class; the settings page and the stored settings pick it up from this list.
/// </remarks>
public static class DashboardSectionNames
{
    public const string InvoicedSpend = "InvoicedSpend";
    public const string OpenOrders = "OpenOrders";
    public const string Employees = "Employees";
    public const string MonthlySpend = "MonthlySpend";
    public const string SpendByBranch = "SpendByBranch";
    public const string SpendByCategory = "SpendByCategory";
    public const string AttentionBar = "AttentionBar";
    public const string SubsidyOverview = "SubsidyOverview";
    public const string LatestOrders = "LatestOrders";

    /// <summary>
    /// Every section in page order, with its default state.
    /// </summary>
    public static IReadOnlyList<DashboardSectionSetting> Defaults { get; } = new List<DashboardSectionSetting>
    {
        new() { SystemName = InvoicedSpend, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = OpenOrders, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = Employees, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = MonthlySpend, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = SpendByBranch, Enabled = true, DefaultState = DashboardSectionState.Expand },
        new() { SystemName = SpendByCategory, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = AttentionBar, Enabled = true, DefaultState = DashboardSectionState.Expand },
        new() { SystemName = SubsidyOverview, Enabled = true, DefaultState = DashboardSectionState.AlwaysShow },
        new() { SystemName = LatestOrders, Enabled = true, DefaultState = DashboardSectionState.Expand },
    };

    /// <summary>
    /// The locale resource key of a section's title.
    /// </summary>
    /// <param name="systemName">The section's system name</param>
    public static string TitleResourceKey(string systemName) =>
        $"{DashboardDefaults.LocalePrefix}.Section.{systemName}";
}
