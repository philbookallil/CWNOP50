using AwesomeAssertions;
using CW.Tests.Core.Services.Localization;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Messages;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Domain.Approvals;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Subsidies.DTOs;
using Nop.Plugin.CW.Core.Services.Messages;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Messages;

/// <summary>
/// Every CW e-mail speaks the word of the store of its order or customer, whichever store's address it is sent from
/// </summary>
[TestFixture]
public class SubsidyWordingEmailTests
{
    private readonly Customer _customer = new() { Id = 5, Email = "ann@example.test", FirstName = "Ann" };
    private readonly OrderItem _orderItem = new() { Id = 60, OrderId = 50 };
    private readonly ReturnRequest _returnRequest = new() { Id = 70, CustomerId = 5, OrderItemId = 60 };
    private SubsidyWordingFixture _fixture = null!;
    private Order _order = null!;
    private List<QueuedEmail> _queued = null!;

    private T Sender<T>() where T : class
    {
        _queued = [];

        var stores = new Mock<IStoreService>();
        stores.Setup(service => service.GetStoreByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => new Store { Id = id, Url = "https://shop.example/" });

        var languages = new Mock<ILanguageService>();
        languages.Setup(service => service.GetLanguageByIdAsync(It.IsAny<int>())).ReturnsAsync(new Language { Id = 1, Published = true });
        languages.Setup(service => service.GetAllLanguagesAsync(It.IsAny<bool>(), It.IsAny<int>())).ReturnsAsync(new List<Language> { new() { Id = 1, Published = true } });

        var template = new MessageTemplate { Id = 1, IsActive = true, EmailAccountId = 1, Subject = "Your subsidy", Body = "A subsidy" };
        var templates = new Mock<IMessageTemplateService>();
        templates.Setup(service => service.GetMessageTemplatesByNameAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(new List<MessageTemplate> { template });

        var emailAccounts = new Mock<IEmailAccountService>();
        emailAccounts.Setup(service => service.GetEmailAccountByIdAsync(It.IsAny<int>())).ReturnsAsync(new EmailAccount { Id = 1, Email = "shop@example.test" });

        var orders = new Mock<IOrderService>();
        orders.Setup(service => service.GetOrderByIdAsync(50)).ReturnsAsync(() => _order);
        orders.Setup(service => service.GetOrderItemByIdAsync(60)).ReturnsAsync(_orderItem);

        var customers = new Mock<ICustomerService>();
        customers.Setup(service => service.GetCustomerByIdAsync(5)).ReturnsAsync(_customer);

        var addresses = new Mock<IAddressService>();
        addresses.Setup(service => service.GetAddressByIdAsync(It.IsAny<int>())).ReturnsAsync(new Address { Email = "ann@example.test" });

        var tokenizer = new Mock<ITokenizer>();
        tokenizer.Setup(service => service.Replace(It.IsAny<string>(), It.IsAny<IEnumerable<Token>>(), It.IsAny<bool>())).Returns((string text, IEnumerable<Token> _, bool _) => text);

        var queue = new Mock<IQueuedEmailService>();
        queue.Setup(service => service.InsertQueuedEmailAsync(It.IsAny<QueuedEmail>())).Callback((QueuedEmail email) => _queued.Add(email)).Returns(Task.CompletedTask);

        var sender = TestObject.Create<T>();

        foreach (var (name, service) in new (string, object)[]
        {
            ("_storeService", stores.Object), ("_languageService", languages.Object), ("_messageTemplateService", templates.Object),
            ("_emailAccountService", emailAccounts.Object), ("_orderService", orders.Object), ("_customerService", customers.Object),
            ("_addressService", addresses.Object), ("_tokenizer", tokenizer.Object), ("_queuedEmailService", queue.Object),
            ("_localizationService", _fixture.Localization()), ("_currencySettings", new CurrencySettings()),
            ("_emailAccountSettings", new EmailAccountSettings { DefaultEmailAccountId = 1 })
        })
            TestObject.Set(sender, name, service, optional: true);

        SubsidyWordingFixture.FillWithMocks(sender);

        return sender;
    }

    private static readonly string[] Emails =
    [
        "Registration", "Expiry reminder", "Return received", "Return approved, order placed", "Return approved, payment due",
        "Return approved, credit", "Return rejected", "Approver request", "Approval to the customer"
    ];

    private async Task SendAsync(string email)
    {
        var storeId = _order.StoreId;

        await (email switch
        {
            "Registration" => Sender<PackNameWorkflowMessageService>().SendCustomerRegisteredByManagerMessageAsync(_customer, new PackName { Id = 9, Name = "Ann" }, "Harbour", [], storeId, 1),
            "Expiry reminder" => Sender<PackNameWorkflowMessageService>().SendSubsidyExpiryReminderAsync(_customer, "Reminder", [new SubsidyExpiryReminderItem { DaysLeft = 3 }], storeId),
            "Return received" => Sender<ExchangeWorkflowMessageService>().SendReturnRequestReceivedNotificationAsync(_returnRequest, _orderItem, 1),
            "Return approved, order placed" => Sender<ExchangeWorkflowMessageService>().SendReturnRequestApprovedExceptedCustomerNotificationAsync(_returnRequest, _order, _orderItem),
            "Return approved, payment due" => Sender<ExchangeWorkflowMessageService>().SendReturnRequestApprovedPaymentCustomerNotificationAsync(_returnRequest, _orderItem, 10),
            "Return approved, credit" => Sender<ExchangeWorkflowMessageService>().SendReturnRequestCreditCustomerNotificationAsync(_returnRequest, _orderItem, 10, true),
            "Return rejected" => Sender<ExchangeWorkflowMessageService>().SendReturnRequestRejectedCustomerNotificationAsync(_returnRequest, _orderItem, "Worn"),
            "Approver request" => Sender<OrderApprovalWorkflowMessageService>().SendApproverRequestAsync(_order, new OrderApproval(), new OrderApprovalRequest { ApproverEmail = "boss@example.test", ApproverName = "Boss" }, "token", false),
            _ => Sender<OrderApprovalWorkflowMessageService>().SendCustomerNotificationAsync(_order, new OrderApproval(), "Approved", "Boss")
        });
    }

    [Test]
    public async Task The_e_mail_speaks_the_word_of_its_own_store([ValueSource(nameof(Emails))] string email, [Values] bool allowanceStore)
    {
        var (own, other) = allowanceStore
            ? (SubsidyWordingFixture.AllowanceStoreId, SubsidyWordingFixture.SubsidyStoreId)
            : (SubsidyWordingFixture.SubsidyStoreId, SubsidyWordingFixture.AllowanceStoreId);

        _fixture = new SubsidyWordingFixture { CurrentStoreId = other };
        _order = new Order { Id = 50, StoreId = own, CustomerId = 5, CustomerLanguageId = 1 };

        await SendAsync(email);

        var queued = _queued.Should().ContainSingle().Which;
        queued.Subject.Should().Be(allowanceStore ? "Your allowance" : "Your subsidy");
        queued.Body.Should().Be(allowanceStore ? "An allowance" : "A subsidy");
    }

    [Test]
    public async Task The_return_confirmation_speaks_the_word_of_the_order_s_store()
    {
        _fixture = new SubsidyWordingFixture { CurrentStoreId = SubsidyWordingFixture.SubsidyStoreId };
        _order = new Order { Id = 50, StoreId = SubsidyWordingFixture.AllowanceStoreId, CustomerId = 5, CustomerLanguageId = 1 };

        (await Sender<ExchangeMessageService>().GetExchangesReturnReceiptMessageAsync(_returnRequest)).Should().Be("An allowance");
    }
}
