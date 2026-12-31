using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Filters;
using Nop.Web.Controllers;
using NUnit.Framework;

namespace CW.Tests.Core.Filters;

/// <summary>
/// Finishing a session a link opened goes back to the return; every other log-out keeps nop's answer
/// </summary>
[TestFixture]
public class ImpersonationFinishedFilterTests
{
    private readonly Customer _owner = new() { Id = 10 };
    private readonly Customer _customer = new() { Id = 20 };
    private readonly IActionResult _nopResult = new EmptyResult();
    private Mock<ICustomersLogic> _logic = null!;

    [SetUp]
    public void SetUp()
    {
        _logic = new Mock<ICustomersLogic>();
        _logic.Setup(logic => logic.FinishImpersonationAsync(_owner, _customer)).ReturnsAsync("https://one.example.com/Admin/ReturnRequest/Edit/7");
    }

    private async Task<IActionResult?> RunAsync(string method = nameof(CustomerController.Logout), bool impersonating = true, Exception? exception = null)
    {
        //nop's log-out clears the session, so the filter has to read who was acting as whom before it
        var loggedOut = false;
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(() => loggedOut ? _owner : _customer);
        workContext.SetupGet(context => context.OriginalCustomerIfImpersonated).Returns(() => impersonating && !loggedOut ? _owner : null!);

        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(),
            new ControllerActionDescriptor { MethodInfo = typeof(CustomerController).GetMethods().First(candidate => candidate.Name == method) });
        var controller = TestObject.Create<CustomerController>();
        var executed = new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller) { Result = _nopResult, Exception = exception };

        await new ImpersonationFinishedFilter(_logic.Object, workContext.Object).OnActionExecutionAsync(
            new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object?>(), controller),
            () =>
            {
                loggedOut = true;
                return Task.FromResult(executed);
            });

        return executed.Result;
    }

    [Test]
    public async Task A_session_a_link_opened_goes_back_to_the_return()
        => (await RunAsync()).Should().BeOfType<RedirectResult>().Which.Url.Should().Be("https://one.example.com/Admin/ReturnRequest/Edit/7");

    [Test]
    public async Task Any_other_session_keeps_nops_answer()
    {
        _logic.Setup(logic => logic.FinishImpersonationAsync(_owner, _customer)).ReturnsAsync((string)null!);

        (await RunAsync()).Should().BeSameAs(_nopResult);
    }

    [TestCase(nameof(CustomerController.Logout), false, false)]
    [TestCase(nameof(CustomerController.Info), true, false)]
    [TestCase(nameof(CustomerController.Logout), true, true)]
    public async Task A_real_log_out_another_page_and_a_failed_log_out_are_left_alone(string method, bool impersonating, bool failed)
    {
        (await RunAsync(method, impersonating, failed ? new InvalidOperationException() : null)).Should().BeSameAs(_nopResult);

        _logic.Verify(logic => logic.FinishImpersonationAsync(It.IsAny<Customer>(), It.IsAny<Customer>()), Times.Never);
    }
}
