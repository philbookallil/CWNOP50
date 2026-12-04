using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Reports;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;
using Nop.Plugin.CW.Dashboard.Services.Reports;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Preferences;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Infrastructure;

/// <summary>
/// Registers the CW Dashboard plugin's services.
/// </summary>
public class NopStartup : INopStartup
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IDashboardScopeService, DashboardScopeService>();
        services.AddScoped<IDashboardContextService, DashboardContextService>();
        services.AddScoped<IDashboardQueryService, DashboardQueryService>();
        services.AddScoped<IDashboardReportService, DashboardReportService>();
        services.AddScoped<IDashboardReportModelFactory, DashboardReportModelFactory>();
        services.AddScoped<IDashboardPreferenceService, DashboardPreferenceService>();
        services.AddScoped<IDashboardModelFactory, DashboardModelFactory>();
        services.AddScoped<IDashboardFormatter, DashboardFormatter>();

        // The dashboard's sections; the page finds them by DashboardSectionNames
        services.AddScoped<IDashboardSection, InvoicedSpendSection>();
        services.AddScoped<IDashboardSection, OpenOrdersSection>();
        services.AddScoped<IDashboardSection, EmployeesSection>();
        services.AddScoped<IDashboardSection, MonthlySpendSection>();
        services.AddScoped<IDashboardSection, SpendByBranchSection>();
        services.AddScoped<IDashboardSection, SpendByCategorySection>();
        services.AddScoped<IDashboardSection, AttentionBarSection>();
        services.AddScoped<IDashboardSection, SubsidyOverviewSection>();
        services.AddScoped<IDashboardSection, LatestOrdersSection>();
    }

    /// <inheritdoc />
    public void Configure(IApplicationBuilder application)
    {
    }

    /// <summary>
    /// After nop's registrations and CW.Core's, whose services the plugin consumes.
    /// </summary>
    public int Order => 3000;
}
