using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Http;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Exchanges;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Controllers;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Web.Framework.Mvc.Filters;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// The Impersonate button of a return and the page its link opens: where each sends the member of staff
/// </summary>
[TestFixture]
public class ImpersonationControllersTests
{
    private Mock<ICustomersLogic> _logic = null!;
    private Mock<INotificationService> _notifications = null!;

    [SetUp]
    public void SetUp()
    {
        _logic = new Mock<ICustomersLogic>();
        _notifications = new Mock<INotificationService>();
    }

    private void Told(string message) =>
        _notifications.Verify(service => service.ErrorNotification(message, It.IsAny<bool>(), It.IsAny<int>()), Times.Once);

    private Task<IActionResult> PressAsync(bool returnExists = true)
    {
        var returnRequestService = new Mock<IReturnRequestService>();
        if (returnExists)
            returnRequestService.Setup(service => service.GetReturnRequestByIdAsync(7)).ReturnsAsync(new ReturnRequest { Id = 7, StoreId = 2, CustomerId = 20 });

        var controller = TestObject.Create<ReturnsController>();
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.Url = Mock.Of<IUrlHelper>();
        TestObject.Set(controller, "_customersLogic", _logic.Object);
        TestObject.Set(controller, "_notificationService", _notifications.Object);
        TestObject.Set(controller, "_returnRequestService", returnRequestService.Object);

        return controller.ImpersonateForCompletion(new CWReturnRequestModel { Id = 7 });
    }

    [Test]
    public async Task A_return_of_this_store_opens_the_cart()
    {
        var redirect = (await PressAsync()).Should().BeOfType<RedirectToActionResult>().Subject;

        redirect.ActionName.Should().Be("Cart");
        redirect.ControllerName.Should().Be("ShoppingCart");
        redirect.RouteValues!["area"].Should().Be("");
    }

    [Test]
    public async Task A_return_of_another_store_follows_the_link()
    {
        _logic.Setup(logic => logic.ImpersonateForReturnAsync(It.Is<ReturnRequest>(request => request.Id == 7))).ReturnsAsync("https://two.example.com/impersonation/abc");

        (await PressAsync()).Should().BeOfType<RedirectResult>().Which.Url.Should().Be("https://two.example.com/impersonation/abc");
    }

    [Test]
    public async Task A_refusal_is_shown_on_the_return()
    {
        _logic.Setup(logic => logic.ImpersonateForReturnAsync(It.IsAny<ReturnRequest>())).ThrowsAsync(new NopException("no"));

        var redirect = (await PressAsync()).Should().BeOfType<RedirectToActionResult>().Subject;

        redirect.ActionName.Should().Be("Edit");
        redirect.RouteValues!["id"].Should().Be(7);
        Told("no");
    }

    [Test]
    public async Task A_return_that_does_not_exist_goes_to_the_list()
    {
        (await PressAsync(returnExists: false)).Should().BeOfType<RedirectToActionResult>().Which.ActionName.Should().Be("List");

        _logic.Verify(logic => logic.ImpersonateForReturnAsync(It.IsAny<ReturnRequest>()), Times.Never);
    }

    [Test]
    public async Task The_link_opens_the_cart()
    {
        var result = await new ImpersonationController(_logic.Object, _notifications.Object).Start("abc");

        result.Should().BeOfType<RedirectToRouteResult>().Which.RouteName.Should().Be(NopRouteNames.General.CART);
        _logic.Verify(logic => logic.ImpersonateByTokenAsync("abc"), Times.Once);
    }

    [Test]
    public async Task A_refused_link_shows_why_on_the_home_page()
    {
        _logic.Setup(logic => logic.ImpersonateByTokenAsync("abc")).ThrowsAsync(new NopException("no"));

        var result = await new ImpersonationController(_logic.Object, _notifications.Object).Start("abc");

        result.Should().BeOfType<RedirectToRouteResult>().Which.RouteName.Should().Be(NopRouteNames.General.HOMEPAGE);
        Told("no");
    }

    [Test]
    public void The_link_opens_on_a_private_or_closed_store_and_without_a_language_code()
    {
        var action = typeof(ImpersonationController).GetMethod(nameof(ImpersonationController.Start))!;

        action.GetCustomAttribute<CheckAccessPublicStoreAttribute>()!.IgnoreFilter.Should().BeTrue();
        action.GetCustomAttribute<CheckAccessClosedStoreAttribute>()!.IgnoreFilter.Should().BeTrue();
        action.GetCustomAttribute<CheckLanguageSeoCodeAttribute>()!.IgnoreFilter.Should().BeTrue();
        action.GetCustomAttribute<HttpGetAttribute>().Should().NotBeNull();
    }
}
