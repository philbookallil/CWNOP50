using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Customers;
using Nop.Services.Helpers;
using Nop.Services.Logging;
using Nop.Web.Areas.Admin.Factories;
using Nop.Web.Areas.Admin.Models.Logging;

namespace Nop.Plugin.CW.Core.Areas.Admin.Factories;

/// <summary>
/// The activity log pages, with the names of the activity types in the store's word. The names are kept in the database,
/// not in language resources. What each entry says stays as it was written.
/// </summary>
public class ActivityLogOverrideModelFactory : ActivityLogModelFactory
{
    #region Fields

    protected readonly ISubsidyWordingService _subsidyWordingService;

    #endregion

    #region Ctor

    public ActivityLogOverrideModelFactory(IBaseAdminModelFactory baseAdminModelFactory,
        ICustomerActivityService customerActivityService,
        ICustomerService customerService,
        IDateTimeHelper dateTimeHelper,
        ISubsidyWordingService subsidyWordingService) : base(baseAdminModelFactory,
            customerActivityService,
            customerService,
            dateTimeHelper)
    {
        _subsidyWordingService = subsidyWordingService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The activity types page
    /// </summary>
    protected override async Task<IList<ActivityLogTypeModel>> PrepareActivityLogTypeModelsAsync()
    {
        var models = await base.PrepareActivityLogTypeModelsAsync();

        foreach (var model in models)
            model.Name = await _subsidyWordingService.ApplyAsync(model.Name);

        return models;
    }

    #endregion

    #region Methods

    /// <summary>
    /// The activity type filter of the activity log page
    /// </summary>
    public override async Task<ActivityLogSearchModel> PrepareActivityLogSearchModelAsync(ActivityLogSearchModel searchModel)
    {
        var model = await base.PrepareActivityLogSearchModelAsync(searchModel);

        foreach (var item in model.ActivityLogType)
            item.Text = await _subsidyWordingService.ApplyAsync(item.Text);

        return model;
    }

    /// <summary>
    /// The entries of the activity log page
    /// </summary>
    public override async Task<ActivityLogListModel> PrepareActivityLogListModelAsync(ActivityLogSearchModel searchModel)
    {
        var model = await base.PrepareActivityLogListModelAsync(searchModel);

        foreach (var entry in model.Data ?? [])
            entry.ActivityLogTypeName = await _subsidyWordingService.ApplyAsync(entry.ActivityLogTypeName);

        return model;
    }

    #endregion
}
