using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.CW.Core.Components;

/// <summary>
/// The branch, department and subsidy fields of the storefront registration form, called by CW.Core's copy of nop's
/// Customer/Register view inside nop's form. Nothing on a store without an active branch.
/// </summary>
[ViewComponent(Name = "SelfRegistration")]
public class SelfRegistrationViewComponent : NopViewComponent
{
    #region Fields

    protected readonly ISelfRegistrationModelFactory _selfRegistrationModelFactory;
    protected readonly IStoreContext _storeContext;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationViewComponent(ISelfRegistrationModelFactory selfRegistrationModelFactory,
        IStoreContext storeContext,
        SelfRegistrationContext selfRegistrationContext)
    {
        _selfRegistrationModelFactory = selfRegistrationModelFactory;
        _storeContext = storeContext;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Methods

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var store = await _storeContext.GetCurrentStoreAsync();

        var model = await _selfRegistrationModelFactory.PrepareSelfRegistrationFormModelAsync(store.Id, _selfRegistrationContext.Posted);

        return model == null ? Content(string.Empty) : await ViewAsync(model);
    }

    #endregion
}
