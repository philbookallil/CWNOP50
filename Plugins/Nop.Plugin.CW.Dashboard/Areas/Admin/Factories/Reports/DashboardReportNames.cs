using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;

/// <summary>
/// The report pages (actions of <c>CWDashboardReportController</c>), the dashboard sections that open each one, and
/// the report each section's *View report* link opens.
/// </summary>
public static class DashboardReportNames
{
    public const string Orders = "Orders";

    public const string Sites = "Sites";

    public const string Categories = "Categories";

    public const string OpenOrders = "OpenOrders";

    public const string Subsidy = "Subsidy";

    /// <summary>
    /// The sections that open each report, by their *View report* link, a chart element or a link in their body. A
    /// report is reachable while the store shows at least one of them (and a section is shown only while its feature
    /// is on, so the Subsidy report closes with the Subsidy switch). A site bar opens the Orders report for its site,
    /// so Spend by site opens both.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Sections { get; } = new Dictionary<string, IReadOnlyList<string>>
    {
        [Orders] = new[]
        {
            DashboardSectionNames.InvoicedSpend, DashboardSectionNames.MonthlySpend, DashboardSectionNames.LatestOrders,
            DashboardSectionNames.SpendByBranch
        },
        [Sites] = new[] { DashboardSectionNames.SpendByBranch },
        [Categories] = new[] { DashboardSectionNames.SpendByCategory },
        [OpenOrders] = new[] { DashboardSectionNames.OpenOrders, DashboardSectionNames.AttentionBar },
        [Subsidy] = new[] { DashboardSectionNames.SubsidyOverview }
    };

    /// <summary>
    /// The report each section's *View report* link opens. The attention bar has none: its own link opens the Open
    /// orders report at the late ones.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> _sectionReports = new Dictionary<string, string>
    {
        [DashboardSectionNames.InvoicedSpend] = Orders,
        [DashboardSectionNames.MonthlySpend] = Orders,
        [DashboardSectionNames.LatestOrders] = Orders,
        [DashboardSectionNames.SpendByBranch] = Sites,
        [DashboardSectionNames.SpendByCategory] = Categories,
        [DashboardSectionNames.OpenOrders] = OpenOrders,
        [DashboardSectionNames.SubsidyOverview] = Subsidy
    };

    /// <summary>
    /// The report a section's *View report* link opens; null when it has none.
    /// </summary>
    public static string ForSection(string sectionSystemName) =>
        _sectionReports.GetValueOrDefault(sectionSystemName);
}
