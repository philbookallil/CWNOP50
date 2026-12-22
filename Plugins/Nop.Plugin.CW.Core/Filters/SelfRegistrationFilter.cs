using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Security;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Web.Controllers;
using Nop.Web.Models.Customer;

namespace Nop.Plugin.CW.Core.Filters;

/// <summary>
/// Checks the branch, department and subsidy of nop's storefront registration form before nop's Register action runs.
/// </summary>
/// <remarks>
/// <para>
/// The fields are drawn inside nop's form by CW.Core's copy of the view (SelfRegistrationViewComponent) and posted as
/// <c>CWRegistration.*</c> to nop's <c>CustomerController.Register</c>, whose model knows nothing of them. They are read
/// from the form and checked here; an error goes into ModelState, so nop registers nobody and draws the form again with the error under
/// the field. A valid choice is left in <see cref="SelfRegistrationContext"/> for SelfRegistrationEventConsumer, which
/// applies it once nop has registered the customer.
/// </para>
/// <para>
/// What is required comes from the store, never from what was posted: a post without the fields is refused like a form
/// left empty.
/// </para>
/// <para>
/// <b>Matched on nop's controller type and method name.</b> Both are pinned to nop by <c>SelfRegistrationFilterTests</c>.
/// </para>
/// </remarks>
public class SelfRegistrationFilter : IAsyncActionFilter
{
    #region Fields

    /// <summary>
    /// The prefix of the fields
    /// </summary>
    public const string FormPrefix = nameof(SelfRegistrationFormModel.CWRegistration);

    /// <summary>
    /// The name of nop's action argument that holds the posted form
    /// </summary>
    public const string ModelArgument = "model";

    /// <summary>
    /// The name of nop's action argument that says whether the captcha was solved; nop's own filter fills it before this
    /// one runs
    /// </summary>
    public const string CaptchaArgument = "captchaValid";

    private const string RegisterMethod = nameof(CustomerController.Register);

    protected readonly CaptchaSettings _captchaSettings;
    protected readonly CustomerSettings _customerSettings;
    protected readonly ISelfRegistrationService _selfRegistrationService;
    protected readonly IStoreContext _storeContext;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationFilter(CaptchaSettings captchaSettings,
        CustomerSettings customerSettings,
        ISelfRegistrationService selfRegistrationService,
        IStoreContext storeContext,
        SelfRegistrationContext selfRegistrationContext)
    {
        _captchaSettings = captchaSettings;
        _customerSettings = customerSettings;
        _selfRegistrationService = selfRegistrationService;
        _storeContext = storeContext;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Whether the request is a post of nop's storefront registration form
    /// </summary>
    /// <param name="context">The action context</param>
    protected virtual bool IsRegistrationPost(ActionExecutingContext context)
    {
        return context.Controller is CustomerController
            && context.ActionDescriptor is ControllerActionDescriptor actionDescriptor
            && actionDescriptor.MethodInfo.Name == RegisterMethod
            && HttpMethods.IsPost(context.HttpContext.Request.Method);
    }

    /// <summary>
    /// The CW fields as posted; a field left out, or not a number, is 0
    /// </summary>
    /// <param name="request">The request</param>
    protected virtual SelfRegistrationChoice ReadPostedChoice(HttpRequest request)
    {
        int Read(string field) => request.HasFormContentType && int.TryParse(request.Form[$"{FormPrefix}.{field}"], out var id) ? id : 0;

        return new SelfRegistrationChoice(Read(nameof(SelfRegistrationChoice.BranchId)),
            Read(nameof(SelfRegistrationChoice.DepartmentId)),
            Read(nameof(SelfRegistrationChoice.SubsidyId)));
    }

    /// <summary>
    /// Whether nop would go on to register this form: its own rules accept it and the captcha, when the page has one, was
    /// solved
    /// </summary>
    /// <param name="context">The action context</param>
    protected virtual bool IsAcceptedSoFar(ActionExecutingContext context)
    {
        var hasCaptcha = _captchaSettings.Enabled && _captchaSettings.ShowOnRegistrationPage;

        return context.ModelState.IsValid
            && (!hasCaptcha || context.ActionArguments.TryGetValue(CaptchaArgument, out var solved) && solved is true);
    }

    /// <summary>
    /// The name nop's registration will give the customer, read the way nop saves it, so the packname name checked here
    /// is the one provisioning gives
    /// </summary>
    /// <param name="model">The posted form</param>
    protected virtual string GetPackNameName(RegisterModel model)
    {
        return PackNameCustomerNameHelper.GetName(
            _customerSettings.FirstNameEnabled ? model.FirstName : null,
            _customerSettings.LastNameEnabled ? model.LastName : null,
            model.Email,
            _customerSettings.UsernamesEnabled ? model.Username : model.Email);
    }

    #endregion

    #region Methods

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!IsRegistrationPost(context)
            || _customerSettings.UserRegistrationType == UserRegistrationType.Disabled
            || !context.ActionArguments.TryGetValue(ModelArgument, out var argument)
            || argument is not RegisterModel registerModel)
        {
            await next();
            return;
        }

        var choice = ReadPostedChoice(context.HttpContext.Request);
        _selfRegistrationContext.Posted = choice;

        var store = await _storeContext.GetCurrentStoreAsync();

        //"the branch already has this name" tells who is in a branch, so it is answered only to a form nop would register,
        //never to a script that posts names; a name left out is not checked
        var packNameName = IsAcceptedSoFar(context) ? GetPackNameName(registerModel) : null;
        var validation = await _selfRegistrationService.ValidateAsync(store.Id, choice, packNameName);

        foreach (var (field, message) in validation.Errors)
            context.ModelState.AddModelError(string.IsNullOrEmpty(field) ? string.Empty : $"{FormPrefix}.{field}", message);

        //null when the store offers no field; a form nop refuses for its own reasons registers nobody, so it is never applied
        if (validation.Errors.Count == 0)
            _selfRegistrationContext.Choice = validation.Choice;

        await next();
    }

    #endregion
}
