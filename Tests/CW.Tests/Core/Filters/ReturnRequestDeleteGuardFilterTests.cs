using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Filters;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Web.Areas.Admin.Controllers;
using NUnit.Framework;

namespace CW.Tests.Core.Filters;

/// <summary>
/// Only a rejected or cancelled return that put no units back in stock can be deleted
/// </summary>
[TestFixture]
public class ReturnRequestDeleteGuardFilterTests
{
    private const int ReturnId = 7;

    private Mock<IReturnRequestService> _returnRequestService = null!;
    private Mock<INotificationService> _notificationService = null!;
    private ReturnRequestDeleteGuardFilter _filter = null!;

    [SetUp]
    public void SetUp()
    {
        _returnRequestService = new Mock<IReturnRequestService>();
        _notificationService = new Mock<INotificationService>();
        _filter = new ReturnRequestDeleteGuardFilter(new Mock<ILocalizationService>().Object, _notificationService.Object, _returnRequestService.Object);
    }

    private void GivenReturn(ReturnRequestStatus status, int putBack)
    {
        _returnRequestService.Setup(service => service.GetReturnRequestByIdAsync(ReturnId))
            .ReturnsAsync(new ReturnRequest { Id = ReturnId, Quantity = 2, ReturnRequestStatus = status, ReturnedQuantity = putBack });
    }

    private async Task<(IActionResult? result, bool reachedAction)> PostAsync(Type controllerType, string method, Dictionary<string, object?>? arguments = null)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;

        var actionDescriptor = new ControllerActionDescriptor
        {
            ActionName = method,
            MethodInfo = controllerType.GetMethods().First(candidate => candidate.Name == method)
        };
        var actionContext = new ActionContext(httpContext, new RouteData(), actionDescriptor);
        var controller = typeof(TestObject).GetMethod(nameof(TestObject.Create))!.MakeGenericMethod(controllerType).Invoke(null, null)!;
        var executing = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments ?? new() { ["id"] = ReturnId }, controller);
        var reachedAction = false;

        await _filter.OnActionExecutionAsync(executing, () =>
        {
            reachedAction = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), controller));
        });

        return (executing.Result, reachedAction);
    }

    [TestCase(ReturnRequestStatus.Pending, 0)]
    [TestCase(ReturnRequestStatus.Received, 0)]
    [TestCase(ReturnRequestStatus.ReturnAuthorized, 0)]
    [TestCase(ReturnRequestStatus.ItemsRepaired, 0)]
    [TestCase(ReturnRequestStatus.ItemsRefunded, 0)]
    [TestCase(ReturnRequestStatus.Pending, 1)]
    [TestCase(ReturnRequestStatus.Received, 1)]
    [TestCase(ReturnRequestStatus.ReturnAuthorized, 2)]
    [TestCase(ReturnRequestStatus.ItemsRepaired, 1)]
    [TestCase(ReturnRequestStatus.ItemsRefunded, 1)]
    [TestCase(ReturnRequestStatus.RequestRejected, 1)]
    [TestCase(ReturnRequestStatus.Cancelled, 1)]
    public async Task A_return_that_counts_for_something_is_not_deleted(ReturnRequestStatus status, int putBack)
    {
        GivenReturn(status, putBack);

        var (result, reachedAction) = await PostAsync(typeof(ReturnRequestController), nameof(ReturnRequestController.Delete));

        reachedAction.Should().BeFalse();
        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be(nameof(ReturnRequestController.Edit));
        redirect.ControllerName.Should().Be("ReturnRequest");
        redirect.RouteValues!["id"].Should().Be(ReturnId);
        _notificationService.Verify(service => service.ErrorNotification(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<int>()), Times.Once);
    }

    [TestCase(ReturnRequestStatus.RequestRejected)]
    [TestCase(ReturnRequestStatus.Cancelled)]
    public async Task A_rejected_or_cancelled_return_that_put_nothing_back_is_deleted(ReturnRequestStatus status)
    {
        GivenReturn(status, 0);

        var (result, reachedAction) = await PostAsync(typeof(ReturnRequestController), nameof(ReturnRequestController.Delete));

        reachedAction.Should().BeTrue();
        result.Should().BeNull();
        _notificationService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task The_delete_reached_through_CWs_returns_controller_is_guarded_too()
    {
        GivenReturn(ReturnRequestStatus.ReturnAuthorized, 2);

        var (_, reachedAction) = await PostAsync(typeof(ReturnsController), nameof(ReturnRequestController.Delete));

        reachedAction.Should().BeFalse();
    }

    [Test]
    public async Task A_return_that_does_not_exist_is_left_to_nop()
    {
        var (_, reachedAction) = await PostAsync(typeof(ReturnRequestController), nameof(ReturnRequestController.Delete));

        reachedAction.Should().BeTrue();
    }

    [Test]
    public async Task A_post_without_an_id_is_left_to_nop()
    {
        var (_, reachedAction) = await PostAsync(typeof(ReturnRequestController), nameof(ReturnRequestController.Delete), new());

        reachedAction.Should().BeTrue();
        _returnRequestService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Other_actions_and_other_controllers_are_not_checked()
    {
        GivenReturn(ReturnRequestStatus.ReturnAuthorized, 2);

        (await PostAsync(typeof(ReturnRequestController), nameof(ReturnRequestController.ReturnRequestReasonDelete))).reachedAction.Should().BeTrue();
        (await PostAsync(typeof(OrderController), nameof(OrderController.Delete))).reachedAction.Should().BeTrue();
        _returnRequestService.VerifyNoOtherCalls();
    }

    /// <summary>
    /// The filter reads the return's id from the argument nop calls "id"
    /// </summary>
    [Test]
    public void Nops_delete_still_takes_the_id_the_filter_reads()
    {
        var delete = typeof(ReturnRequestController).GetMethods().Single(method => method.Name == nameof(ReturnRequestController.Delete));

        delete.GetParameters().Should().ContainSingle(parameter => parameter.Name == "id" && parameter.ParameterType == typeof(int));
    }
}
