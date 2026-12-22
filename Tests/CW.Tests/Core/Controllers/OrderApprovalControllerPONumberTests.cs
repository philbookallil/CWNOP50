using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nop.Plugin.CW.Core.Controllers;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Models.Approvals;
using Nop.Plugin.CW.Core.Services.Approvals;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// The PO number box of the approver's page after an accept.
/// </summary>
[TestFixture]
public class OrderApprovalControllerPONumberTests
{
    private static async Task<OrderApprovalReviewModel> AcceptAsync(string? typed, bool canEnter)
    {
        var service = new Mock<IOrderApprovalService>();
        service.Setup(mock => mock.AcceptByTokenAsync("token", typed!)).ReturnsAsync(OrderApprovalResult.PONumberInvalid);

        var factory = new Mock<IOrderApprovalModelFactory>();
        factory.Setup(mock => mock.PrepareReviewModelAsync("token", OrderApprovalResult.PONumberInvalid))
            .ReturnsAsync(new OrderApprovalReviewModel { CanEnterPONumber = canEnter, PONumber = "1" });

        var controller = new OrderApprovalController(factory.Object, service.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        return (OrderApprovalReviewModel)((ViewResult)await controller.Accept("token", typed!)).Model!;
    }

    [TestCase("22", true, "22")]
    [TestCase(null, true, "1")]
    [TestCase("22", false, "1")]
    public async Task What_was_typed_stays_in_the_box(string? typed, bool canEnter, string shown)
        => (await AcceptAsync(typed, canEnter)).PONumber.Should().Be(shown);
}
