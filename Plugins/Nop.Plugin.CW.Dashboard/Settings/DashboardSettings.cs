using Nop.Core.Configuration;

namespace Nop.Plugin.CW.Dashboard.Settings;

/// <summary>
/// The dashboard's rules, per store, with an all-stores default (store 0).
/// </summary>
public class DashboardSettings : ISettings
{
    /// <summary>
    /// The sections' rows (shown, default state) as JSON; read and written through
    /// <see cref="Services.DashboardSectionSettingsSerializer"/>. Empty means every section's default.
    /// </summary>
    /// <remarks>
    /// One setting for the whole table, so a store overrides the section table as a whole. nop's setting
    /// service stores simple values only, and the list grows as sections are added.
    /// </remarks>
    public string Sections { get; set; } = string.Empty;

    /// <summary>
    /// The month the financial year starts in (1–12); 7 (July) for Australia.
    /// </summary>
    public int FinancialYearStartMonth { get; set; } = 7;

    /// <summary>
    /// An order not shipped after this many days counts as delayed in the attention bar.
    /// </summary>
    public int DelayedOrderDays { get; set; } = 3;
}
