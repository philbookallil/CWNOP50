using AwesomeAssertions;
using Moq;
using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Approvals;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Messages;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Approvals;

/// <summary>
/// An order's PO number entered by who accepts it: checked before the decision, saved with a note, and never asked for
/// when the order is declined.
/// </summary>
[TestFixture]
public class OrderApprovalPONumberTests
{
    #region Fields

    private Order _order = null!;
    private OrderApproval _approval = null!;
    private OrderPONumberResult _entry;
    private string? _number;
    private List<string> _notes = null!;
    private List<string> _steps = null!;
    private bool _releaseFails;
    private List<OrderApprovalRequest> _requests = null!;
    private Mock<IOrderPONumberService> _poNumberService = null!;
    private OrderApprovalService _service = null!;

    #endregion

    #region Utilities

    private static Mock<IRepository<T>> Repository<T>(List<T> rows) where T : Nop.Core.BaseEntity
    {
        var repository = new Mock<IRepository<T>>();
        repository.Setup(mock => mock.Table).Returns(() => rows.AsQueryable());

        return repository;
    }

    [SetUp]
    public void SetUp()
    {
        _order = new Order { Id = 1, StoreId = 1, OrderStatus = OrderStatus.Pending };
        _approval = new OrderApproval { Id = 5, OrderId = 1, Status = OrderApprovalStatus.Pending };
        _entry = OrderPONumberResult.Unchanged;
        _number = null;
        _notes = [];
        _steps = [];
        _releaseFails = false;
        _requests = [];

        var locker = new Mock<ILocker>();
        locker.Setup(mock => mock.PerformActionWithLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<Func<Task>>()))
            .Returns(async (string _, TimeSpan _, Func<Task> action) =>
            {
                await action();
                return true;
            });

        var orderService = new Mock<IOrderService>();
        orderService.Setup(mock => mock.GetOrderByIdAsync(1)).ReturnsAsync(() => _order);
        orderService.Setup(mock => mock.UpdateOrderAsync(_order)).Callback(() => _steps.Add("saved")).Returns(Task.CompletedTask);
        orderService.Setup(mock => mock.InsertOrderNoteAsync(It.IsAny<OrderNote>())).Callback((OrderNote note) => _notes.Add(note.Note)).Returns(Task.CompletedTask);

        var processingService = new Mock<IOrderProcessingOverrideService>();
        processingService.Setup(mock => mock.ReleaseApprovedOrderAsync(_order)).Returns(() =>
        {
            if (_releaseFails)
                throw new InvalidOperationException();

            _steps.Add("released");
            return Task.CompletedTask;
        });
        processingService.Setup(mock => mock.ReOrderAsync(_order)).ReturnsAsync([]);

        _poNumberService = new Mock<IOrderPONumberService>();
        _poNumberService.Setup(mock => mock.GetOrderPONumberAsync(_order)).ReturnsAsync(() => _number!);
        _poNumberService.Setup(mock => mock.SetByApproverAsync(_order, It.IsAny<string>())).ReturnsAsync((Order _, string poNumber) =>
        {
            if (_entry == OrderPONumberResult.Changed)
                _number = poNumber;

            return _entry;
        });

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(mock => mock.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key)
            => OrderPONumberLocaleResources.Resources.GetValueOrDefault(key, key.EndsWith("DecidedBy.Admin") ? "{0}" : key));

        _service = TestObject.Create<OrderApprovalService>();
        TestObject.Set(_service, "_locker", locker.Object);
        TestObject.Set(_service, "_orderService", orderService.Object);
        TestObject.Set(_service, "_orderProcessingService", processingService.Object);
        TestObject.Set(_service, "_orderPONumberService", _poNumberService.Object);
        TestObject.Set(_service, "_localizationService", localizationService.Object);
        TestObject.Set(_service, "_messageService", Mock.Of<IOrderApprovalWorkflowMessageService>());
        TestObject.Set(_service, "_logger", Mock.Of<ILogger>());
        TestObject.Set(_service, "_requestRepository", Repository(_requests).Object);
        TestObject.Set(_service, "_approverRepository", Repository(new List<Approver> { new() { Id = 3, Name = "Bob", Email = "bob@example.com", Active = true } }).Object);

        var approvals = Repository(new List<OrderApproval> { _approval });
        approvals.Setup(mock => mock.GetByIdAsync(5, It.IsAny<Func<ICacheKeyService, CacheKey>>(), It.IsAny<bool>(), It.IsAny<bool>())).ReturnsAsync(_approval);
        TestObject.Set(_service, "_orderApprovalRepository", approvals.Object);
        TestObject.Set(_service, "_subsidyCreditService", Mock.Of<ISubsidyCreditService>());
    }

    private Task<OrderApprovalResult> ApproveAsync(string? poNumber)
        => _service.AcceptByAdminAsync(1, new Customer { Id = 9, Email = "ann@example.com" }, poNumber!);

    #endregion

    #region Tests

    [TestCase(OrderPONumberResult.Required, OrderApprovalResult.PONumberRequired)]
    [TestCase(OrderPONumberResult.Invalid, OrderApprovalResult.PONumberInvalid)]
    public async Task An_order_without_an_acceptable_number_keeps_waiting(OrderPONumberResult entry, OrderApprovalResult expected)
    {
        _entry = entry;

        (await ApproveAsync(null)).Should().Be(expected);

        _approval.Status.Should().Be(OrderApprovalStatus.Pending);
        _approval.DecidedOnUtc.Should().BeNull();
        _steps.Should().BeEmpty();
        _notes.Should().BeEmpty();
    }

    [Test]
    public async Task The_number_entered_is_saved_before_the_order_is_released_with_a_note_of_who_entered_it()
    {
        _entry = OrderPONumberResult.Changed;

        (await ApproveAsync("4500")).Should().Be(OrderApprovalResult.Done);

        _steps.Should().Equal("saved", "released");
        _notes[0].Should().StartWith("PO number 4500 entered by ").And.Contain("ann@example.com");
        _approval.Status.Should().Be(OrderApprovalStatus.Approved);
    }

    [Test]
    public async Task The_approver_enters_it_from_the_link_in_the_email()
    {
        var token = OrderApprovalTokenHelper.CreateToken();
        _requests.Add(new OrderApprovalRequest { Id = 8, OrderApprovalId = 5, ApproverId = 3, ApproverName = "Bob", ApproverEmail = "bob@example.com", TokenHash = OrderApprovalTokenHelper.HashToken(token) });
        _entry = OrderPONumberResult.Changed;

        (await _service.AcceptByTokenAsync(token, "4500")).Should().Be(OrderApprovalResult.Done);

        _number.Should().Be("4500");
        _notes[0].Should().Contain("bob@example.com");
    }

    [Test]
    public async Task A_corrected_number_leaves_both_in_the_note()
    {
        _entry = OrderPONumberResult.Changed;
        _number = "1";

        await ApproveAsync("2");

        _notes[0].Should().StartWith("PO number changed from 1 to 2 by ");
    }

    [Test]
    public async Task An_unchanged_number_is_neither_saved_nor_noted()
    {
        (await ApproveAsync(null)).Should().Be(OrderApprovalResult.Done);

        _steps.Should().Equal("released");
        _notes.Should().ContainSingle();
    }

    [Test]
    public async Task A_failed_release_keeps_the_number_and_the_order_waits_again()
    {
        _entry = OrderPONumberResult.Changed;
        _releaseFails = true;

        (await ApproveAsync("4500")).Should().Be(OrderApprovalResult.Failed);

        _number.Should().Be("4500");
        _steps.Should().Equal("saved");
        _approval.Status.Should().Be(OrderApprovalStatus.Pending);
    }

    [Test]
    public async Task Declining_never_asks_for_the_number()
    {
        _entry = OrderPONumberResult.Required;

        (await _service.DeclineByAdminAsync(1, new Customer { Id = 9, Email = "ann@example.com" }, "Too much")).Should().Be(OrderApprovalResult.Done);

        _poNumberService.Verify(mock => mock.SetByApproverAsync(It.IsAny<Order>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void Every_answer_has_a_text_on_the_admin_order_page()
    {
        var keys = OrderApprovalLocaleResources.Resources.Keys.Concat(OrderPONumberLocaleResources.Resources.Keys).ToHashSet();

        foreach (var result in Enum.GetValues<OrderApprovalResult>())
            keys.Should().Contain($"Plugins.CW.Core.Admin.OrderApproval.Result.{result}");
    }

    #endregion
}
