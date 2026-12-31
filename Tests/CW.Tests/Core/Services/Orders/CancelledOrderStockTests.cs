using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Catalog;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// The units a cancelled or deleted order puts back in stock: never the ones a return of it already put back
/// </summary>
[TestFixture]
public class CancelledOrderStockTests
{
    private List<OrderItem> _items = null!;
    private List<ReturnRequest> _returns = null!;
    private Dictionary<int, int> _putBack = null!;
    private OrderProcessingOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _items = [new OrderItem { Id = 100, OrderId = 10, ProductId = 1, Quantity = 10, AttributesXml = "<M/>" }];
        _returns = [];
        _putBack = [];

        var orderService = new Mock<IOrderService>();
        orderService.Setup(service => service.GetOrderItemsAsync(10, null, null, 0)).ReturnsAsync(() => _items);

        var productService = new Mock<IProductService>();
        productService.Setup(service => service.GetProductByIdAsync(It.Is<int>(id => id < 9))).ReturnsAsync((int id) => new Product { Id = id });
        productService.Setup(service => service.AdjustInventoryAsync(It.IsAny<Product>(), It.IsAny<int>(), "<M/>", "cancelled"))
            .Callback((Product product, int quantity, string _, string _) => _putBack.Add(product.Id, quantity))
            .Returns(Task.CompletedTask);

        var returnRequestService = new Mock<IReturnRequestService>();
        returnRequestService.Setup(service => service.SearchReturnRequestsAsync(0, 0, It.IsAny<int>(), "", null, null, null, 0, int.MaxValue, false))
            .ReturnsAsync((int _, int _, int orderItemId, string _, ReturnRequestStatus? _, DateTime? _, DateTime? _, int _, int _, bool _) =>
                new PagedList<ReturnRequest>(_returns.Where(request => request.OrderItemId == orderItemId).ToList(), 0, int.MaxValue));

        _service = TestObject.Create<OrderProcessingOverrideService>();
        TestObject.Set(_service, "_orderService", orderService.Object);
        TestObject.Set(_service, "_productService", productService.Object);
        TestObject.Set(_service, "_returnRequestService", returnRequestService.Object);
    }

    private Task CancelAsync() => TestObject.InvokeAsync(_service, "ReturnOrderStockAsync", new Order { Id = 10 }, "cancelled");

    private void Returned(int quantity, int backInStock, ReturnRequestStatus status = ReturnRequestStatus.ReturnAuthorized, int orderItemId = 100) =>
        _returns.Add(new ReturnRequest { OrderItemId = orderItemId, Quantity = quantity, ReturnedQuantity = backInStock, ReturnRequestStatus = status });

    [Test]
    public async Task An_order_without_returns_goes_back_whole()
    {
        await CancelAsync();

        _putBack.Should().Equal(new Dictionary<int, int> { [1] = 10 });
    }

    [Test]
    public async Task Units_a_return_put_back_are_not_put_back_again()
    {
        Returned(2, 2);
        Returned(1, 1);

        await CancelAsync();

        _putBack.Should().Equal(new Dictionary<int, int> { [1] = 7 });
    }

    [Test]
    public async Task A_return_that_put_nothing_back_changes_nothing()
    {
        Returned(2, 0);

        await CancelAsync();

        _putBack.Should().Equal(new Dictionary<int, int> { [1] = 10 });
    }

    [TestCase(ReturnRequestStatus.Received)]
    [TestCase(ReturnRequestStatus.RequestRejected)]
    public async Task Units_in_stock_count_whatever_the_status_of_the_return(ReturnRequestStatus status)
    {
        Returned(3, 3, status);

        await CancelAsync();

        _putBack.Should().Equal(new Dictionary<int, int> { [1] = 7 });
    }

    [TestCase(10)]
    [TestCase(12)]
    public async Task Nothing_goes_back_when_everything_is_back_already(int backInStock)
    {
        Returned(10, backInStock);

        await CancelAsync();

        _putBack.Should().BeEmpty();
    }

    [Test]
    public async Task Each_item_counts_its_own_returns_and_a_product_that_is_gone_is_passed_over()
    {
        _items.Add(new OrderItem { Id = 101, OrderId = 10, ProductId = 2, Quantity = 4, AttributesXml = "<M/>" });
        _items.Insert(0, new OrderItem { Id = 99, OrderId = 10, ProductId = 9, Quantity = 5, AttributesXml = "<M/>" });
        Returned(3, 3, orderItemId: 101);

        await CancelAsync();

        _putBack.Should().Equal(new Dictionary<int, int> { [1] = 10, [2] = 1 });
    }
}
