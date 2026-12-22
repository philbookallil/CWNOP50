using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Security;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Filters;
using Nop.Plugin.CW.Core.Services.Registration;
using Nop.Web.Controllers;
using Nop.Web.Models.Customer;
using NUnit.Framework;
using AdminCustomerController = Nop.Web.Areas.Admin.Controllers.CustomerController;

namespace CW.Tests.Core.Filters;

/// <summary>
/// CW's fields of nop's registration post: read from the form, checked before nop's action, refused through ModelState,
/// and left for the event consumer only when they are right. Every other request goes through untouched.
/// </summary>
[TestFixture]
public class SelfRegistrationFilterTests
{
    #region Fields

    private const int STORE = 1;

    private Mock<ISelfRegistrationService> _service = null!;
    private CustomerSettings _customerSettings = null!;
    private CaptchaSettings _captchaSettings = null!;
    private SelfRegistrationContext _context = null!;
    private Dictionary<string, string> _errors = null!;
    private SelfRegistrationChoice? _checked;
    private SelfRegistrationChoice? _toApply;
    private string? _packNameName;

    #endregion

    #region Utilities

    [SetUp]
    public void SetUp()
    {
        _errors = [];
        _checked = null;
        _packNameName = null;
        _toApply = new SelfRegistrationChoice(5, 0, 0);
        _context = new SelfRegistrationContext();
        _captchaSettings = new CaptchaSettings();
        _customerSettings = new CustomerSettings { UserRegistrationType = UserRegistrationType.AdminApproval, FirstNameEnabled = true, LastNameEnabled = true };

        _service = new Mock<ISelfRegistrationService>();
        _service.Setup(service => service.ValidateAsync(STORE, It.IsAny<SelfRegistrationChoice>(), It.IsAny<string>()))
            .Callback<int, SelfRegistrationChoice, string>((_, choice, name) => { _checked = choice; _packNameName = name; })
            .ReturnsAsync(() => new SelfRegistrationValidation(_errors, _toApply!));
    }

    /// <summary>nop's storefront action that receives the registration form</summary>
    private static MethodInfo RegisterPost() => typeof(CustomerController).GetMethods()
        .Single(method => method.Name == nameof(CustomerController.Register) && method.GetCustomAttributes<HttpPostAttribute>().Any());

    private async Task<(ModelStateDictionary modelState, bool reachedAction)> RunAsync(IDictionary<string, string>? form = null,
        MethodInfo? action = null, object? controller = null, string? verb = null,
        bool captchaSolved = false, bool refusedByNop = false)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = verb ?? HttpMethods.Post;

        if (form != null)
        {
            httpContext.Request.ContentType = "application/x-www-form-urlencoded";
            httpContext.Request.Form = new FormCollection(form.ToDictionary(field => field.Key, field => new StringValues(field.Value)));
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor { MethodInfo = action ?? RegisterPost() });
        var arguments = new Dictionary<string, object?> { ["model"] = new RegisterModel { FirstName = "Ann", LastName = "Lee", Email = "ann@example.com" }, ["captchaValid"] = captchaSolved };
        controller ??= TestObject.Create<CustomerController>();
        var executing = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments, controller);
        var reachedAction = false;

        if (refusedByNop)
            executing.ModelState.AddModelError("Password", "Password is required.");

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = STORE });

        await new SelfRegistrationFilter(_captchaSettings, _customerSettings, _service.Object, storeContext.Object, _context)
            .OnActionExecutionAsync(executing, () =>
            {
                reachedAction = true;
                return Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller));
            });

        return (executing.ModelState, reachedAction);
    }

    private void ShouldBeUntouched(bool reachedAction)
    {
        reachedAction.Should().BeTrue();
        _checked.Should().BeNull();
        _context.Posted.Should().BeNull();
        _context.Choice.Should().BeNull();
    }

    #endregion

    #region Pinned to nop

    [Test]
    public void nops_registration_post_still_takes_its_form_as_model()
    {
        RegisterPost().GetParameters().Should().Contain(parameter =>
            parameter.Name == SelfRegistrationFilter.ModelArgument && parameter.ParameterType == typeof(RegisterModel));
        RegisterPost().GetParameters().Should().Contain(parameter =>
            parameter.Name == SelfRegistrationFilter.CaptchaArgument && parameter.ParameterType == typeof(bool));
    }

    #endregion

    #region Requests that are not the registration post

    [Test]
    public async Task The_registration_page_itself_goes_through()
    {
        var get = typeof(CustomerController).GetMethods().Single(method => method.Name == nameof(CustomerController.Register) && method != RegisterPost());

        ShouldBeUntouched((await RunAsync(action: get, verb: HttpMethods.Get)).reachedAction);
    }

    [Test]
    public async Task Another_post_of_the_same_controller_goes_through()
    {
        var login = typeof(CustomerController).GetMethods().First(method => method.Name == nameof(CustomerController.Login));

        ShouldBeUntouched((await RunAsync(action: login)).reachedAction);
    }

    [Test]
    public async Task The_admin_customer_controller_goes_through()
    {
        ShouldBeUntouched((await RunAsync(controller: TestObject.Create<AdminCustomerController>())).reachedAction);
    }

    [Test]
    public async Task With_registration_disabled_nops_own_refusal_answers()
    {
        _customerSettings.UserRegistrationType = UserRegistrationType.Disabled;

        ShouldBeUntouched((await RunAsync()).reachedAction);
    }

    #endregion

    #region The posted fields

    [Test]
    public async Task The_fields_are_read_from_the_form()
    {
        await RunAsync(new Dictionary<string, string> { ["CWRegistration.BranchId"] = "5", ["CWRegistration.DepartmentId"] = "20", ["CWRegistration.SubsidyId"] = "30" });

        _checked.Should().Be(new SelfRegistrationChoice(5, 20, 30));
        _context.Posted.Should().Be(_checked);
    }

    [Test]
    public async Task A_field_left_out_empty_or_not_a_number_is_none()
    {
        await RunAsync(new Dictionary<string, string> { ["CWRegistration.DepartmentId"] = "", ["CWRegistration.SubsidyId"] = "abc" });

        _checked.Should().Be(new SelfRegistrationChoice(0, 0, 0));
    }

    [Test]
    public async Task A_post_without_a_form_is_still_checked()
    {
        await RunAsync();

        _checked.Should().Be(new SelfRegistrationChoice(0, 0, 0));
    }

    [Test]
    public async Task The_packname_name_is_the_one_nop_will_save()
    {
        await RunAsync();
        _packNameName.Should().Be("Ann Lee");

        //nop saves no last name while the store does not ask for one, whatever was posted
        _customerSettings.LastNameEnabled = false;
        await RunAsync();
        _packNameName.Should().Be("Ann");

        _customerSettings.FirstNameEnabled = false;
        await RunAsync();
        _packNameName.Should().Be("ann@example.com");
    }

    #endregion

    #region Who is told that a name is taken

    [Test]
    public async Task A_form_nop_already_refuses_has_its_fields_checked_but_not_its_name()
    {
        await RunAsync(refusedByNop: true);

        _checked.Should().NotBeNull();
        _packNameName.Should().BeNull();
    }

    [TestCase(true, true, false, false)]
    [TestCase(true, true, true, true)]
    [TestCase(true, false, false, true)]
    [TestCase(false, true, false, true)]
    public async Task The_name_is_checked_only_once_the_captcha_of_the_page_is_solved(bool enabled, bool onRegistration, bool solved, bool nameChecked)
    {
        _captchaSettings.Enabled = enabled;
        _captchaSettings.ShowOnRegistrationPage = onRegistration;

        await RunAsync(captchaSolved: solved);

        _checked.Should().NotBeNull();
        _packNameName.Should().Be(nameChecked ? "Ann Lee" : null);
    }

    #endregion

    #region The answer

    [Test]
    public async Task Errors_land_under_their_field_and_nothing_is_left_to_apply()
    {
        _errors[nameof(SelfRegistrationChoice.BranchId)] = "Select your branch.";
        _errors[string.Empty] = "Name taken.";

        var (modelState, reachedAction) = await RunAsync();

        //nop's action still runs: it draws the form again with the errors
        reachedAction.Should().BeTrue();
        modelState["CWRegistration.BranchId"]!.Errors.Single().ErrorMessage.Should().Be("Select your branch.");
        modelState[string.Empty]!.Errors.Single().ErrorMessage.Should().Be("Name taken.");
        _context.Choice.Should().BeNull();
        _context.Posted.Should().NotBeNull();
    }

    [Test]
    public async Task A_valid_choice_is_left_for_the_event_consumer()
    {
        var (modelState, reachedAction) = await RunAsync();

        reachedAction.Should().BeTrue();
        modelState.IsValid.Should().BeTrue();
        _context.Choice.Should().BeSameAs(_toApply);
    }

    [Test]
    public async Task A_store_that_offers_nothing_leaves_nothing_to_apply()
    {
        _toApply = null;

        var (modelState, reachedAction) = await RunAsync();

        reachedAction.Should().BeTrue();
        modelState.IsValid.Should().BeTrue();
        _context.Choice.Should().BeNull();
    }

    #endregion
}
