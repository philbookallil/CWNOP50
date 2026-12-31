using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Exchanges;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Returns;
using Nop.Services.Catalog;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Messages;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// A return of an order that is cancelled or deleted can be closed, but gives nothing more back
/// </summary>
[TestFixture]
public class ReturnOfCancelledOrderTests
{
    private const string Refusal = "Plugins.CW.Core.Admin.Returns.OrderCancelled";

    private Order _order = null!;
    private ReturnRequest _return = null!;
    private Mock<IExchangesLogic> _exchangesLogic = null!;
    private Mock<INotificationService> _notifications = null!;
    private Mock<IProductService> _productService = null!;
    private Mock<IReturnRequestService> _returnRequestService = null!;
    private ReturnsController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _order = new Order { Id = 10, OrderStatus = OrderStatus.Cancelled };
        _return = new ReturnRequest { Id = 5, OrderItemId = 100, Quantity = 3, ReturnedQuantity = 1, ReturnRequestStatus = ReturnRequestStatus.Pending };

        var orderService = new Mock<IOrderService>();
        orderService.Setup(service => service.GetOrderItemByIdAsync(100)).ReturnsAsync(new OrderItem { Id = 100, OrderId = 10, ProductId = 1 });
        orderService.Setup(service => service.GetOrderByIdAsync(10)).ReturnsAsync(() => _order);

        _returnRequestService = new Mock<IReturnRequestService>();
        _returnRequestService.Setup(service => service.GetReturnRequestByIdAsync(5)).ReturnsAsync(() => _return);

        _exchangesLogic = new Mock<IExchangesLogic>();
        _exchangesLogic.Setup(logic => logic.ExecuteApprovedLineAsync(It.IsAny<ReturnRequest>(), It.IsAny<int>())).ReturnsAsync(new ReturnRequestWorkflowResult());

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(service => service.GetReturnRequestItemAsync(5)).ReturnsAsync(new ReturnRequestItem { ReturnRequestId = 5 });

        _productService = new Mock<IProductService>();
        _productService.Setup(service => service.GetProductByIdAsync(1)).ReturnsAsync(new Product { Id = 1 });

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        _notifications = new Mock<INotificationService>();

        _controller = TestObject.Create<ReturnsController>();
        TestObject.Set(_controller, "_orderService", orderService.Object);
        TestObject.Set(_controller, "_returnRequestService", _returnRequestService.Object);
        TestObject.Set(_controller, "_exchangesLogic", _exchangesLogic.Object);
        TestObject.Set(_controller, "_exchangeService", exchangeService.Object);
        TestObject.Set(_controller, "_productService", _productService.Object);
        TestObject.Set(_controller, "_localizationService", localization.Object);
        TestObject.Set(_controller, "_notificationService", _notifications.Object);
        TestObject.Set(_controller, "_customerActivityService", Mock.Of<ICustomerActivityService>());
        TestObject.Set(_controller, "_workContext", Mock.Of<IWorkContext>());
        TestObject.Set(_controller, "_logger", Mock.Of<ILogger>());
        TestObject.Set(_controller, "_returnCaseService", Mock.Of<IReturnCaseService>());
        TestObject.Set(_controller, "_returnResolutionLogic", Mock.Of<IReturnResolutionLogic>());
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
    }

    private Task SaveAsync(ReturnRequestStatus status, int returnedQuantity = 1) =>
        _controller.EditExchangeRequest(new CWReturnRequestModel
        {
            Id = 5,
            OriginalRequestStatusId = (int)_return.ReturnRequestStatus,
            ReturnRequestStatusId = (int)status,
            ReturnedQuantity = returnedQuantity
        }, continueEditing: true);

    private void ShouldBeRefused()
    {
        _notifications.Verify(service => service.ErrorNotification(Refusal, It.IsAny<bool>()), Times.Once);
        _returnRequestService.Verify(service => service.UpdateReturnRequestAsync(It.IsAny<ReturnRequest>()), Times.Never);
        _exchangesLogic.Verify(logic => logic.ExecuteApprovedLineAsync(It.IsAny<ReturnRequest>(), It.IsAny<int>()), Times.Never);
        _productService.Verify(service => service.AdjustInventoryAsync(It.IsAny<Product>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _return.ReturnRequestStatus.Should().Be(ReturnRequestStatus.Pending);
    }

    private void ShouldBeSaved(ReturnRequestStatus status)
    {
        _notifications.Verify(service => service.ErrorNotification(It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
        _returnRequestService.Verify(service => service.UpdateReturnRequestAsync(_return), Times.Once);
        _return.ReturnRequestStatus.Should().Be(status);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task It_cannot_be_approved(bool deleted)
    {
        if (deleted)
            _order = new Order { Id = 10, OrderStatus = OrderStatus.Processing, Deleted = true };

        await SaveAsync(ReturnRequestStatus.ReturnAuthorized);

        ShouldBeRefused();
    }

    [Test]
    public async Task It_cannot_put_more_units_back_in_stock()
    {
        await SaveAsync(ReturnRequestStatus.Received, returnedQuantity: 2);

        ShouldBeRefused();
    }

    [TestCase(ReturnRequestStatus.RequestRejected)]
    [TestCase(ReturnRequestStatus.Cancelled)]
    [TestCase(ReturnRequestStatus.Pending)]
    public async Task It_can_be_closed_or_annotated(ReturnRequestStatus status)
    {
        await SaveAsync(status);

        ShouldBeSaved(status);
    }

    [Test]
    public async Task A_return_of_a_live_order_is_approved_as_before()
    {
        _order.OrderStatus = OrderStatus.Complete;

        await SaveAsync(ReturnRequestStatus.ReturnAuthorized, returnedQuantity: 3);

        ShouldBeSaved(ReturnRequestStatus.ReturnAuthorized);
        _productService.Verify(service => service.AdjustInventoryAsync(It.IsAny<Product>(), 2, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }
}
