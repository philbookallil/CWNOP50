using FluentValidation;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models;
using Nop.Services.Localization;
using Nop.Web.Framework.Validators;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Validators;

/// <summary>
/// Validates the dashboard settings page.
/// </summary>
public class DashboardSettingsValidator : BaseNopValidator<DashboardSettingsModel>
{
    public DashboardSettingsValidator(ILocalizationService localizationService)
    {
        // A store that does not override a value posts nothing for it (nop disables the input), so it binds as 0;
        // the value is checked only where it is saved: at the all-stores scope, or with its override ticked
        RuleFor(model => model.FinancialYearStartMonth)
            .InclusiveBetween(1, 12)
            .WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Dashboard.Fields.FinancialYearStartMonth.Range"))
            .When(model => model.ActiveStoreScopeConfiguration == 0 || model.FinancialYearStartMonth_OverrideForStore);

        RuleFor(model => model.DelayedOrderDays)
            .InclusiveBetween(1, 365)
            .WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Dashboard.Fields.DelayedOrderDays.Range"))
            .When(model => model.ActiveStoreScopeConfiguration == 0 || model.DelayedOrderDays_OverrideForStore);

        RuleForEach(model => model.Sections)
            .Must(section => Enum.IsDefined(section.DefaultState));
    }
}
