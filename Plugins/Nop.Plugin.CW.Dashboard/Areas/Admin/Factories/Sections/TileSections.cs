using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// The three headline tiles: Invoiced spend, Open orders, Employees. One view draws all three.
/// </summary>
public abstract class DashboardTileSection : IDashboardSection
{
    protected readonly IDashboardQueryService _queryService;
    protected readonly ILocalizationService _localizationService;

    protected DashboardTileSection(IDashboardQueryService queryService, ILocalizationService localizationService)
    {
        _queryService = queryService;
        _localizationService = localizationService;
    }

    public abstract string SystemName { get; }

    public string ViewPath => $"{DashboardDefaults.ViewsPath}/Sections/_Tile.cshtml";

    public virtual Task<bool> IsAvailableAsync(DashboardQuery query) => Task.FromResult(true);

    public abstract Task<object> PrepareModelAsync(DashboardQuery query);

    protected async Task<string> TextAsync(string key, params object[] args) =>
        string.Format(await _localizationService.GetResourceAsync($"{DashboardDefaults.LocalePrefix}.{key}"), args);
}

/// <summary>
/// Spend of the period, with its order count.
/// </summary>
public class InvoicedSpendSection : DashboardTileSection
{
    protected readonly IDashboardFormatter _formatter;

    public InvoicedSpendSection(IDashboardQueryService queryService, ILocalizationService localizationService,
        IDashboardFormatter formatter) : base(queryService, localizationService)
    {
        _formatter = formatter;
    }

    public override string SystemName => DashboardSectionNames.InvoicedSpend;

    public override async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var totals = await _queryService.GetTotalsAsync(query);

        return new DashboardTileModel
        {
            IconClass = "fas fa-file-invoice-dollar",
            Accent = "primary",
            Value = await _formatter.MoneyAsync(totals.Spend),
            Caption = await TextAsync(totals.OrderCount == 1 ? "Tile.Order" : "Tile.Orders", totals.OrderCount)
        };
    }
}

/// <summary>
/// Orders pending or processing now, with how many of them are late to ship.
/// </summary>
public class OpenOrdersSection : DashboardTileSection
{
    public OpenOrdersSection(IDashboardQueryService queryService, ILocalizationService localizationService)
        : base(queryService, localizationService)
    {
    }

    public override string SystemName => DashboardSectionNames.OpenOrders;

    public override async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var alerts = await _queryService.GetOrderAlertsAsync(query);

        return new DashboardTileModel
        {
            IconClass = "fas fa-cart-shopping",
            Accent = "info",
            Value = alerts.OpenOrders.ToString("N0"),
            Caption = await TextAsync("Tile.Delayed", alerts.DelayedOrders)
        };
    }
}

/// <summary>
/// Active packnames now. Shown only while PackName is on for the store.
/// </summary>
public class EmployeesSection : DashboardTileSection
{
    public EmployeesSection(IDashboardQueryService queryService, ILocalizationService localizationService)
        : base(queryService, localizationService)
    {
    }

    public override string SystemName => DashboardSectionNames.Employees;

    public override async Task<bool> IsAvailableAsync(DashboardQuery query) =>
        await _queryService.GetEmployeeCountAsync(query) != null;

    public override async Task<object> PrepareModelAsync(DashboardQuery query)
    {
        var count = await _queryService.GetEmployeeCountAsync(query) ?? 0;

        return new DashboardTileModel
        {
            IconClass = "fas fa-users",
            Accent = "success",
            Value = count.ToString("N0"),
            Caption = await TextAsync("Tile.Employees")
        };
    }
}
