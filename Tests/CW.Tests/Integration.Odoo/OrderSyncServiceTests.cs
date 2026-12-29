using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.Integration.Odoo;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The order send through the addon's import, against a fake Odoo: what each kind of order sends (its destinations,
/// their kind, the lines' branch), what holds it, what Odoo's answers do to it (refused, failed, taken), and that an
/// order Odoo took is never sent again. Store 5 is Odoo store 2; branch 1 is Odoo contact 26, and the address the
/// branch sync maintains for it is 15.
/// </summary>
[TestFixture]
public class OrderSyncServiceTests
{
    #region Utilities

    private const int OrderId = 5;
    private const int MaintainedAddressId = 15;

    private List<OdooOrderSend> _sends = null!;
    private List<OrderItem> _items = null!;
    private List<OrderShipping> _shippings = null!;
    private Dictionary<int, PackNameOrderItem> _snapshots = null!;
    private Dictionary<int, Address> _addresses = null!;
    private Order _order = null!;
    private Mock<IOdooApiService> _odoo = null!;
    private Mock<ICWOrderService> _cwOrders = null!;
    private Mock<IOrderApprovalService> _approvals = null!;
    private Mock<IExchangeService> _exchanges = null!;
    private Mock<IOdooLogService> _log = null!;
    private OdooSettings _settings = null!;
    private readonly OdooApiKeyProtector _protector = new(new EphemeralDataProtectionProvider());
    private OdooImportPayload? _sent;
    private string _statusAnswer = null!;
    private Exception? _importError;
    private OrderSyncService _service = null!;
    private Mock<IOdooShipmentService> _shipments = null!;
    private OdooShipmentRecordResult _recordResult = null!;
    private Mock<IOdooStoreMapService> _storeMap = null!;
    private Dictionary<int, int> _storeLookup = null!;
    private Mock<ILocker> _locker = null!;
    private bool _lockFree;
    private HashSet<string> _takenLocks = null!;

    private static string Answer(int? contractVersion = null, bool found = true) => JsonSerializer.Serialize(new
    {
        order_number = "1042",
        found,
        contract_version = contractVersion,
        branches = found ? new[] { new { branch_id = 26, sale_order = "S00231", state = "sale", delivery_status = "pending", destination = "D1" } } : Array.Empty<object>(),
        invoices = Array.Empty<object>()
    });

    [SetUp]
    public void SetUp()
    {
        _sends = new List<OdooOrderSend>();
        _sent = null;
        _importError = null;
        _statusAnswer = Answer(contractVersion: 2, found: false);
        _settings = new OdooSettings { OdooUrl = "https://odoo.test", ApiKeyProtected = _protector.Protect("key") };

        _order = new Order
        {
            Id = OrderId, CustomOrderNumber = "1042", StoreId = 5, CustomerId = 9, OrderStatus = OrderStatus.Processing,
            PaymentStatus = PaymentStatus.Paid, ShippingAddressId = 101, OrderShippingExclTax = 10m, ShippingMethod = "Standard"
        };
        _items = new List<OrderItem> { new() { Id = 50, OrderId = OrderId, ProductId = 3, Quantity = 2, PriceExclTax = 60m } };
        _shippings = new List<OrderShipping>();
        _snapshots = new Dictionary<int, PackNameOrderItem>();
        _addresses = new Dictionary<int, Address>
        {
            [MaintainedAddressId] = new() { Id = MaintainedAddressId, Address1 = "10 Junior Campus Rd", City = "Sydney", ZipPostalCode = "2000", CountryId = 13 },
            [101] = new() { Id = 101, Address1 = "10 Junior Campus Rd", City = "Sydney", ZipPostalCode = "2000", CountryId = 13 },
            [102] = new() { Id = 102, FirstName = "James", LastName = "Pan", Address1 = "14 Hill St", City = "Springfield", ZipPostalCode = "4000", CountryId = 13 }
        };

        var sendRepository = new Mock<IRepository<OdooOrderSend>>();
        sendRepository.Setup(repository => repository.Table).Returns(() => _sends.AsQueryable());
        sendRepository.Setup(repository => repository.InsertAsync(It.IsAny<OdooOrderSend>(), It.IsAny<bool>()))
            .Returns((OdooOrderSend send, bool _) =>
            {
                send.Id = _sends.Count + 1;
                _sends.Add(send);
                return Task.CompletedTask;
            });

        var orderRepository = new Mock<IRepository<Order>>();
        orderRepository.Setup(repository => repository.Table).Returns(() => new[] { _order }.AsQueryable());

        var orders = new Mock<IOrderService>();
        orders.Setup(service => service.GetOrderByIdAsync(OrderId)).ReturnsAsync(() => _order);
        orders.Setup(service => service.GetOrderItemsAsync(OrderId, null, null, 0)).ReturnsAsync(() => _items);

        var products = new Mock<IProductService>();
        products.Setup(service => service.GetProductByIdAsync(3)).ReturnsAsync(new Product { Id = 3, Name = "Polo", ManufacturerPartNumber = "ODOO_77" });

        var genericAttributes = new Mock<IGenericAttributeService>();
        genericAttributes.Setup(service => service.GetAttributeAsync<int>(It.IsAny<Product>(), OdooConstants.ProductVariantIdAttribute, 0, 0))
            .ReturnsAsync(812);
        genericAttributes.Setup(service => service.GetAttributeAsync<int>(It.IsAny<Branch>(), OdooConstants.BranchAddressIdAttribute, 0, 0))
            .ReturnsAsync(MaintainedAddressId);

        var branch = new Branch { Id = 1, Name = "Junior Campus", CardCode = "26" };
        var branches = new Mock<IBranchService>();
        branches.Setup(service => service.GetBranchByCustomerIdAsync(9)).ReturnsAsync(branch);
        branches.Setup(service => service.GetBranchByIdAsync(1)).ReturnsAsync(branch);

        var addresses = new Mock<IAddressService>();
        addresses.Setup(service => service.GetAddressByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => _addresses.TryGetValue(id, out var address) ? address : null);

        var countries = new Mock<ICountryService>();
        countries.Setup(service => service.GetCountryByIdAsync(13)).ReturnsAsync(new Country { Id = 13, TwoLetterIsoCode = "au" });

        _cwOrders = new Mock<ICWOrderService>();
        _cwOrders.Setup(service => service.IsPackNameOrderAsync(OrderId)).ReturnsAsync(() => _shippings.Count > 0);
        _cwOrders.Setup(service => service.GetOrderShippingAsync(OrderId)).ReturnsAsync(() => _shippings);
        _cwOrders.Setup(service => service.GetPackNameOrderItemAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => _snapshots.TryGetValue(id, out var snapshot) ? snapshot : null);

        _exchanges = new Mock<IExchangeService>();
        _exchanges.Setup(service => service.GetReturnRequestItemsForOrderItemsAsync(It.IsAny<int[]>())).ReturnsAsync(new List<ReturnRequestItem>());

        _approvals = new Mock<IOrderApprovalService>();

        _storeMap = new Mock<IOdooStoreMapService>();
        _storeMap.Setup(service => service.GetNopStoreIdLookupAsync()).ReturnsAsync(() => _storeLookup);
        _storeLookup = new Dictionary<int, int> { [2] = 5 };

        _odoo = new Mock<IOdooApiService>();
        _odoo.Setup(api => api.GetOrderStatusAsync(2, It.IsAny<string>())).ReturnsAsync(() => _statusAnswer);
        _odoo.Setup(api => api.ImportOrderAsync(It.IsAny<OdooImportPayload>()))
            .Returns((OdooImportPayload payload) =>
            {
                _sent = payload;
                return _importError != null ? Task.FromException<string>(_importError) : Task.FromResult(Answer());
            });

        _shipments = new Mock<IOdooShipmentService>();
        _shipments.Setup(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()))
            .ReturnsAsync(() => _recordResult);
        _recordResult = new OdooShipmentRecordResult();

        _log = new Mock<IOdooLogService>();
        _log.Setup(log => log.CreateLogEventAsync(It.IsAny<string>(), It.IsAny<SyncEventType>()))
            .ReturnsAsync(new OdooLogEvent { Id = 77 });

        _lockFree = true;
        _takenLocks = new HashSet<string>();
        _locker = new Mock<ILocker>();
        _locker.Setup(locker => locker.PerformActionWithLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<Func<Task>>()))
            .Returns(async (string key, TimeSpan _, Func<Task> action) =>
            {
                if (!_lockFree || _takenLocks.Contains(key))
                    return false;

                await action();
                return true;
            });

        //store 5, the order's, reads allowance; any other store, and no store at all, reads subsidy
        var wording = new Mock<ISubsidyWordingService>();
        wording.Setup(service => service.ApplyAsync(It.IsAny<string>()))
            .ReturnsAsync((string text) => SubsidyWordingHelper.Apply(text, SubsidyWordingScope.CurrentStoreId == 5 ? SubsidyWording.Allowance : SubsidyWording.Subsidy));

        _service = new OrderSyncService(addresses.Object, branches.Object, countries.Object, new Mock<ICustomerService>().Object,
            _cwOrders.Object, _exchanges.Object, genericAttributes.Object, _odoo.Object, _protector, _log.Object, _shipments.Object,
            _storeMap.Object, _locker.Object, _approvals.Object, orders.Object, new Mock<IProductAttributeParser>().Object, products.Object,
            sendRepository.Object, orderRepository.Object, new Mock<IStateProvinceService>().Object, wording.Object, _settings);
    }

    private async Task<OdooOrderSend> SendAsync()
    {
        await _service.SendOrdersAsync(1, new[] { OrderId });

        return _sends.Single();
    }

    /// <summary>
    /// The orders a scheduled run at the given time would send
    /// </summary>
    private async Task<IList<int>> DueOrderIdsAsync(DateTime nowUtc)
    {
        var due = typeof(OrderSyncService).GetMethod("GetDueOrderIdsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        return await (Task<IList<int>>)due.Invoke(_service, [nowUtc])!;
    }

    /// <summary>
    /// Makes the order a packname order: one line per packname, each packname's shipping row with its source.
    /// </summary>
    private void PackNames(params (int PackNameId, string Name, int AddressId, DeliveryAddressSource Source, int SourceAddressId, decimal Shipping)[] packNames)
    {
        _items.Clear();
        foreach (var (packNameId, name, addressId, source, sourceAddressId, shipping) in packNames)
        {
            var itemId = 50 + packNameId;
            _items.Add(new OrderItem { Id = itemId, OrderId = OrderId, ProductId = 3, Quantity = 1, PriceExclTax = 30m });
            _snapshots[itemId] = new PackNameOrderItem { OrderItemId = itemId, PackNameId = packNameId, PackName = name, BranchId = 1, Department = "Science", POEntry = "PO-1" };
            _shippings.Add(new OrderShipping
            {
                OrderId = OrderId, PackNameId = packNameId, ShippingAddressId = addressId, ShippingMethod = "Standard",
                ShippingExclTax = shipping, DeliveryAddressSource = source, SourceAddressId = sourceAddressId
            });
        }
    }

    #endregion

    [Test]
    public async Task A_plain_order_to_its_branch_own_address_goes_as_kind_A_without_a_contract_version()
    {
        _statusAnswer = Answer(found: false);

        var send = await SendAsync();

        send.State.Should().Be(OdooOrderSendState.Sent);
        send.OdooOrderNames.Should().Be("S00231");
        send.NextStatusReadOnUtc.Should().NotBeNull();
        _sent!.StoreId.Should().Be(2);
        _sent.Destinations.Should().ContainSingle();
        _sent.Destinations[0].Kind.Should().Be("A");
        _sent.Destinations[0].Address.Should().BeNull();
        _sent.Destinations[0].Shipping!.Charge.Should().Be(10m);
        _sent.Lines.Should().ContainSingle();
        _sent.Lines[0].Should().BeEquivalentTo(new { LineId = (int?)50, ProductId = 812, Quantity = 2, BranchId = 26, Destination = "D101", UnitPrice = 30m });
    }

    [Test]
    public async Task A_plain_order_to_another_address_is_held_as_kind_E()
    {
        _order.ShippingAddressId = 102;

        var send = await SendAsync();

        send.State.Should().Be(OdooOrderSendState.Held);
        send.Message.Should().Contain("kind E");
        _sent.Should().BeNull();
    }

    [Test]
    public async Task A_pickup_needs_contract_version_2()
    {
        _order.PickupInStore = true;
        _statusAnswer = Answer(found: false);

        (await SendAsync()).Message.Should().Contain("contract version 2");
        _sent.Should().BeNull();

        _sends.Clear();
        _statusAnswer = Answer(contractVersion: 2, found: false);

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
        _sent!.Destinations[0].Should().BeEquivalentTo(new { Key = "P", Kind = "P" });
        _sent.Destinations[0].Shipping.Should().BeNull();
    }

    [Test]
    public async Task Packnames_sharing_an_address_and_a_method_share_one_destination_and_its_one_charge()
    {
        // The checkout rates the destination once and gives each packname's row its whole charge
        PackNames((28, "James Pan", 102, DeliveryAddressSource.PackName, 900, 9.95m),
            (29, "Brenda Lindgren", 102, DeliveryAddressSource.PackName, 900, 9.95m));

        await SendAsync();

        _sent!.Destinations.Should().ContainSingle();
        var destination = _sent.Destinations[0];
        destination.Should().BeEquivalentTo(new { Key = "D102", Kind = "C" }, options => options.ExcludingMissingMembers());
        destination.PackNames!.Select(packName => (packName.Ref, packName.Name))
            .Should().Equal(("PN-28", "James Pan"), ("PN-29", "Brenda Lindgren"));
        destination.Address!.Should().BeEquivalentTo(new { Name = "James Pan", Street = "14 Hill St", CountryCode = "AU" }, options => options.ExcludingMissingMembers());
        destination.Shipping!.Charge.Should().Be(9.95m, "the charge is the destination's, not one per packname");
        destination.Shipping.Method.Should().Be("Standard");
        _sent.Lines.Select(line => line.PackName).Should().Equal("James Pan", "Brenda Lindgren");
        _sent.Lines.Should().AllSatisfy(line =>
        {
            line.Destination.Should().Be("D102");
            line.BranchId.Should().Be(26);
            line.PoNumber.Should().Be("PO-1");
            line.Department.Should().Be("Science");
            line.UnitPrice.Should().Be(30m);
        });
    }

    [Test]
    public async Task Packnames_sending_to_one_address_by_two_methods_are_two_destinations()
    {
        PackNames((28, "James Pan", 102, DeliveryAddressSource.PackName, 900, 9.95m),
            (29, "Brenda Lindgren", 102, DeliveryAddressSource.PackName, 900, 15m));
        _shippings[1].ShippingMethod = "Express";

        await SendAsync();

        _sent!.Destinations.Select(destination => (destination.Key, destination.Shipping!.Method, destination.Shipping.Charge))
            .Should().Equal(("D102-1", "Standard", 9.95m), ("D102-2", "Express", 15m));
        _sent.Destinations.Select(destination => destination.PackNames!.Single().Ref).Should().Equal("PN-28", "PN-29");
        _sent.Lines.Select(line => line.Destination).Should().Equal("D102-1", "D102-2");
    }

    [Test]
    public async Task A_delivery_address_with_no_country_is_sent_for_Odoo_to_mark_as_to_check()
    {
        _addresses[102].CountryId = null;
        PackNames((28, "James Pan", 102, DeliveryAddressSource.PackName, 900, 5m));

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
        _sent!.Destinations[0].Address!.CountryCode.Should().BeNull();
        _sent.Destinations[0].Address!.Street.Should().Be("14 Hill St");
    }

    [Test]
    public async Task A_packname_at_the_branch_maintained_address_is_kind_A_and_the_others_need_version_2()
    {
        PackNames((28, "James Pan", 101, DeliveryAddressSource.Branch, MaintainedAddressId, 5m),
            (29, "Brenda Lindgren", 102, DeliveryAddressSource.Branch, 16, 5m));
        _statusAnswer = Answer(found: false);

        var send = await SendAsync();

        send.State.Should().Be(OdooOrderSendState.Held);
        send.Message.Should().Contain("contract version 2");

        _sends.Clear();
        _statusAnswer = Answer(contractVersion: 2, found: false);
        await SendAsync();

        _sent!.Destinations.Select(destination => (destination.Key, destination.Kind)).Should().Equal(("D101", "A"), ("D102", "B"));
        _sent.Destinations[0].PackNames!.Single().Ref.Should().BeNull("only kinds C and D carry the packname's ref");
    }

    [Test]
    public async Task A_destination_whose_address_source_is_not_recorded_is_held()
    {
        PackNames((28, "James Pan", 102, DeliveryAddressSource.None, 0, 5m));

        (await SendAsync()).Message.Should().Contain("not recorded");
        _sent.Should().BeNull();
    }

    [Test]
    public async Task An_order_held_for_approval_or_not_paid_is_held_and_not_sent()
    {
        _approvals.Setup(service => service.IsOrderHeldAsync(OrderId)).ReturnsAsync(true);
        (await SendAsync()).Message.Should().Contain("approval");

        _sends.Clear();
        _approvals.Setup(service => service.IsOrderHeldAsync(OrderId)).ReturnsAsync(false);
        _order.PaymentStatus = PaymentStatus.Pending;
        _order.PaymentMethodSystemName = "Payments.PayPalCommerce";
        (await SendAsync()).Message.Should().Contain("not paid");

        _sent.Should().BeNull();
    }

    [Test]
    public async Task An_unpaid_order_on_an_on_account_method_is_sent()
    {
        _order.PaymentStatus = PaymentStatus.Pending;
        _order.PaymentMethodSystemName = "Payments.CheckMoneyOrder";

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
    }

    [Test]
    public async Task A_4xx_answer_is_refused_and_a_5xx_or_no_answer_is_tried_again_later()
    {
        _importError = new OdooApiException("Line 50: product not on the store", 422);
        var send = await SendAsync();
        send.State.Should().Be(OdooOrderSendState.Refused);
        send.Message.Should().Be("Line 50: product not on the store");
        send.NextAttemptOnUtc.Should().BeNull();

        _importError = new OdooApiException("Server error", 500);
        send = await SendAsync();
        send.State.Should().Be(OdooOrderSendState.Failed);
        send.Attempts.Should().Be(2);
        send.NextAttemptOnUtc.Should().BeAfter(DateTime.UtcNow.AddMinutes(10));

        _importError = new HttpRequestException("No route to host");
        (await SendAsync()).State.Should().Be(OdooOrderSendState.Failed);
    }

    [Test]
    public async Task An_order_Odoo_took_is_never_sent_again()
    {
        await SendAsync();
        _sent = null;

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
        _sent.Should().BeNull();
        _odoo.Verify(api => api.ImportOrderAsync(It.IsAny<OdooImportPayload>()), Times.Once);
    }

    [Test]
    public async Task A_line_not_linked_to_an_Odoo_variant_holds_the_order()
    {
        _items[0].ProductId = 4;

        (await SendAsync()).Message.Should().Contain("not linked to an Odoo product variant");
    }

    [Test]
    public async Task A_status_read_of_an_order_Odoo_no_longer_has_leaves_the_resend_to_an_admin()
    {
        await SendAsync();
        _statusAnswer = Answer(found: false);

        var message = await _service.RefreshStatusAsync(OrderId);

        var send = _sends.Single();
        send.State.Should().Be(OdooOrderSendState.Refused, "an order Odoo deleted on purpose must not come back on its own");
        send.NextAttemptOnUtc.Should().BeNull();
        send.NextStatusReadOnUtc.Should().BeNull();
        message.Should().Contain("no longer has the order");
    }

    [Test]
    public async Task An_order_placed_moments_ago_or_without_its_number_waits()
    {
        _order.CreatedOnUtc = DateTime.UtcNow.AddMinutes(-1);
        (await SendAsync()).Message.Should().Contain("placed moments ago");

        _sends.Clear();
        _order.CreatedOnUtc = DateTime.UtcNow.AddHours(-1);
        _order.CustomOrderNumber = string.Empty;
        (await SendAsync()).Message.Should().Contain("placed moments ago");

        _sent.Should().BeNull();
    }

    [Test]
    public async Task An_order_held_for_its_placement_is_due_again_once_the_placement_has_had_its_time()
    {
        _order.CreatedOnUtc = DateTime.UtcNow.AddMinutes(-1);

        (await SendAsync()).NextAttemptOnUtc.Should().Be(_order.CreatedOnUtc + OdooOrderPayloadRules.PlacementSettle,
            "the scheduled task takes it on its first run after five minutes, not half an hour later");
    }

    [Test]
    public async Task An_old_order_without_its_number_is_checked_again_as_any_other_hold()
    {
        _order.CreatedOnUtc = DateTime.UtcNow.AddHours(-1);
        _order.CustomOrderNumber = string.Empty;

        (await SendAsync()).NextAttemptOnUtc.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(30), TimeSpan.FromMinutes(1),
            "its placement time has passed, so waiting for it would recheck the order on every run");
    }

    [Test]
    public async Task A_placement_hold_is_taken_by_the_first_scheduled_run_after_five_minutes()
    {
        _settings.SendOrdersFromUtc = DateTime.UtcNow.AddHours(-1);
        _order.CreatedOnUtc = DateTime.UtcNow.AddMinutes(-1);
        await SendAsync();

        var settled = _order.CreatedOnUtc + OdooOrderPayloadRules.PlacementSettle;

        (await DueOrderIdsAsync(settled.AddMinutes(-1))).Should().BeEmpty("its placement has not had its time");
        (await DueOrderIdsAsync(settled.AddSeconds(1))).Should().Equal(new[] { OrderId }, "the hold ended; it does not wait the half-hour back-off");
    }

    [Test]
    public async Task An_answer_that_cannot_be_read_still_counts_as_sent()
    {
        _odoo.Setup(api => api.ImportOrderAsync(It.IsAny<OdooImportPayload>()))
            .ReturnsAsync("Odoo took it <html>");

        var send = await SendAsync();

        send.State.Should().Be(OdooOrderSendState.Sent, "Odoo took the order; sending it again would change nothing");
        send.StatusJson.Should().Be("Odoo took it <html>");
        send.NextStatusReadOnUtc.Should().NotBeNull();
    }

    [Test]
    public async Task A_contract_version_sent_as_false_reads_as_none()
    {
        _order.PickupInStore = true;
        _statusAnswer = "{\"found\":false,\"contract_version\":false,\"branches\":[],\"invoices\":[]}";

        (await SendAsync()).Message.Should().Contain("contract version 2");
    }

    [Test]
    public async Task With_Odoo_takes_delivery_addresses_ticked_an_order_goes_without_asking_the_contract_version()
    {
        PackNames((28, "James Pan", 102, DeliveryAddressSource.PackName, 900, 5m));
        _settings.OdooTakesDestinations = true;
        _statusAnswer = Answer(found: false);

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Sent);
        _sent!.Destinations[0].Kind.Should().Be("C");
        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [TestCase(401)]
    [TestCase(404)]
    [TestCase(429)]
    public async Task A_key_set_up_or_rate_limit_answer_is_tried_again(int httpStatus)
    {
        _importError = new OdooApiException("Unauthorized", httpStatus);

        (await SendAsync()).State.Should().Be(OdooOrderSendState.Failed);
    }

    [Test]
    public async Task A_failed_lookup_while_building_is_a_failed_send_not_a_hold()
    {
        _exchanges.Setup(service => service.GetReturnRequestItemsForOrderItemsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ReturnRequestItem> { new() { ReturnedOrderItemId = 999 } });
        _exchanges.Setup(service => service.GetExchangeFeesAmountsAsync(It.IsAny<Order>(), null))
            .ReturnsAsync(new Dictionary<FeeType, decimal> { [FeeType.ReShippingFee] = 11m });
        _settings.ExchangeFeeProductCode = "FEE";
        _odoo.Setup(api => api.GetProductVariantIdByCodeAsync("FEE")).ThrowsAsync(new OdooApiException("Timed out"));

        var send = await SendAsync();

        send.State.Should().Be(OdooOrderSendState.Failed);
        send.Message.Should().Be("Timed out");
        send.NextAttemptOnUtc.Should().NotBeNull();
    }

    [Test]
    public async Task An_exchange_fee_goes_as_a_line_on_the_fee_product_without_a_line_id()
    {
        _exchanges.Setup(service => service.GetReturnRequestItemsForOrderItemsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ReturnRequestItem> { new() { ReturnedOrderItemId = 999 } });
        _exchanges.Setup(service => service.GetExchangeFeesAmountsAsync(It.IsAny<Order>(), null))
            .ReturnsAsync(new Dictionary<FeeType, decimal> { [FeeType.ReShippingFee] = 11m, [FeeType.RepackagingFee] = 0m });
        _settings.ExchangeFeeProductCode = "FEE";
        _odoo.Setup(api => api.GetProductVariantIdByCodeAsync("FEE")).ReturnsAsync(234);

        await SendAsync();

        _sent!.Lines.Should().HaveCount(2);
        _sent.Lines[1].Should().BeEquivalentTo(new { LineId = (int?)null, ProductId = 234, Quantity = 1, BranchId = 26, Destination = "D101", UnitPrice = 11m });
    }

    [Test]
    public async Task An_exchange_fee_with_no_fee_product_holds_the_order()
    {
        _exchanges.Setup(service => service.GetReturnRequestItemsForOrderItemsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ReturnRequestItem> { new() { ReturnedOrderItemId = 999 } });
        _exchanges.Setup(service => service.GetExchangeFeesAmountsAsync(It.IsAny<Order>(), null))
            .ReturnsAsync(new Dictionary<FeeType, decimal> { [FeeType.ReShippingFee] = 11m });

        (await SendAsync()).Message.Should().Contain("exchange-fee product");
    }

    [Test]
    public async Task The_note_carries_each_destination_shipping_charge()
    {
        await SendAsync();

        _sent!.Note.Should().Contain("nop order 1042").And.Contain("Shipping charged in nop for D101: 10.00 excl. tax (Standard).")
            .And.Contain("Paid in nop");
    }

    [TestCase(5, "Allowance")]
    [TestCase(6, "Subsidy")]
    public async Task The_note_says_what_subsidy_paid_in_the_word_of_the_order_s_store(int storeId, string word)
    {
        _order.StoreId = storeId;
        _order.PaymentMethodSystemName = "Subsidy";
        _storeLookup = new Dictionary<int, int> { [2] = storeId };
        _cwOrders.Setup(service => service.GetOrderSettlementAsync(OrderId))
            .ReturnsAsync(new OrderSettlement { OrderId = OrderId, SubsidyStockAmount = 120m, SubsidyShippingAmount = 11m });

        await SendAsync();

        _sent!.Note.Should().Contain($"{word} paid 120.00 of the goods (incl. tax).").And.Contain($"{word} paid 11.00 of the shipping (incl. tax).")
            .And.Contain($"Paid in nop ({word}).");
    }

    [Test]
    public async Task A_send_from_the_Orders_page_always_says_why_an_order_is_held()
    {
        _order.ShippingAddressId = 102;

        await SendAsync();
        await SendAsync();

        _log.Verify(log => log.WarningAsync(It.Is<string>(message => message.Contains("kind E")), 1, null, "Order", null, OrderId), Times.Exactly(2));
    }

    [Test]
    public async Task A_status_read_keeps_the_answer_and_what_it_says()
    {
        await SendAsync();
        _statusAnswer = Answer();

        await _service.RefreshStatusAsync(OrderId);

        var send = _sends.Single();
        send.StatusJson.Should().Be(_statusAnswer);
        send.Progress.Should().Be(OdooOrderProgress.InProgress);
        send.StatusReadOnUtc.Should().NotBeNull();
    }

    [Test]
    public async Task A_send_keeps_the_Odoo_store_that_took_the_order_and_never_records_deliveries()
    {
        var send = await SendAsync();

        send.OdooStoreId.Should().Be(2);
        send.NextStatusReadOnUtc.Should().BeAfter(DateTime.UtcNow.AddMinutes(20), "nothing in the answer was delivered");
        _shipments.Verify(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()), Times.Never);
    }

    [Test]
    public async Task A_send_whose_answer_holds_a_done_delivery_reads_again_at_once_to_record_it()
    {
        _odoo.Setup(api => api.ImportOrderAsync(It.IsAny<OdooImportPayload>())).ReturnsAsync(OdooStatusFixtures.Delivered5054);

        var send = await SendAsync();

        send.NextStatusReadOnUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1),
            "a send runs in the background queue, so the next scheduled read records the delivery");
        _shipments.Verify(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()), Times.Never);
    }

    [Test]
    public async Task A_status_read_counts_as_tried_before_Odoo_is_called_also_when_the_call_fails()
    {
        var send = await SendAsync();
        send.StatusTriedOnUtc = null;
        DateTime? triedWhenCalled = null;
        _odoo.Setup(api => api.GetOrderStatusAsync(2, It.IsAny<string>()))
            .Returns(() =>
            {
                triedWhenCalled = send.StatusTriedOnUtc;
                return Task.FromException<string>(new HttpRequestException("timed out"));
            });

        var message = await _service.RefreshStatusAsync(OrderId);

        triedWhenCalled.Should().NotBeNull("a read that times out must not turn every page open into a call");
        send.StatusTriedOnUtc.Should().NotBeNull();
        message.Should().Contain("could not be read");
        _shipments.Verify(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()), Times.Never);
    }

    [Test]
    public async Task A_status_read_asks_the_Odoo_store_that_took_the_order_whatever_the_store_is_linked_to_now()
    {
        await SendAsync();
        _storeLookup = new Dictionary<int, int> { [3] = 5 };
        _odoo.Setup(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>())).ReturnsAsync(() => Answer());

        await _service.RefreshStatusAsync(OrderId);

        _odoo.Verify(api => api.GetOrderStatusAsync(2, "1042"), Times.Once);
        _odoo.Verify(api => api.GetOrderStatusAsync(3, It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task A_row_sent_before_its_store_was_kept_reads_through_the_link_and_then_keeps_the_store()
    {
        var send = await SendAsync();
        send.OdooStoreId = null;
        _statusAnswer = Answer();

        await _service.RefreshStatusAsync(OrderId);

        send.OdooStoreId.Should().Be(2);
    }

    [Test]
    public async Task With_no_Odoo_store_the_read_waits_six_hours_never_stops_and_a_scheduled_run_warns_once()
    {
        var send = await SendAsync();
        send.OdooStoreId = null;
        send.NextStatusReadOnUtc = DateTime.UtcNow.AddMinutes(-1);
        _storeLookup = new Dictionary<int, int>();

        await _service.RunScheduledAsync();

        send.State.Should().Be(OdooOrderSendState.Sent);
        send.NextStatusReadOnUtc.Should().BeCloseTo(DateTime.UtcNow.AddHours(6), TimeSpan.FromMinutes(1));
        send.StatusTriedOnUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1),
            "a try with no store still counts, so opening the order does not read it again at once");

        send.NextStatusReadOnUtc = DateTime.UtcNow.AddMinutes(-1);
        await _service.RunScheduledAsync();

        send.NextStatusReadOnUtc.Should().NotBeNull("linking the store later must bring the reads back");
        _log.Verify(log => log.WarningAsync(It.Is<string>(message => message.Contains("not linked to an Odoo store")), 77, null, "Order", null, OrderId),
            Times.Once);
        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task A_found_status_records_the_deliveries_and_an_unreadable_one_does_not()
    {
        await SendAsync();
        _statusAnswer = Answer();

        await _service.RefreshStatusAsync(OrderId);
        _statusAnswer = "not JSON";
        await _service.RefreshStatusAsync(OrderId);

        _shipments.Verify(service => service.RecordDeliveriesAsync(_order, It.IsAny<OdooOrderStatusResponse>()), Times.Once);
    }

    [Test]
    public async Task A_read_that_finds_another_read_recording_the_order_leaves_the_recording_to_it()
    {
        await SendAsync();
        _statusAnswer = Answer();
        _recordResult.Warnings.Add("Line 9 is not an item of this order; left out.");
        _takenLocks.Add($"Odoo.OrderShipments.{OrderId}");

        var message = await _service.RefreshStatusAsync(OrderId);

        message.Should().StartWith("Status read");
        _sends.Single().StatusJson.Should().Be(_statusAnswer, "the status is kept whoever records");
        _shipments.Verify(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()), Times.Never);
        _log.Verify(log => log.CreateLogEventAsync(It.IsAny<string>(), It.IsAny<SyncEventType>()), Times.Never);
    }

    [Test]
    public async Task An_admin_read_logs_in_an_event_of_its_own_only_when_the_recording_has_something_to_say()
    {
        await SendAsync();
        _statusAnswer = Answer();

        await _service.RefreshStatusAsync(OrderId);
        _log.Verify(log => log.CreateLogEventAsync("Order status (admin)", It.IsAny<SyncEventType>()), Times.Never);

        _recordResult.Warnings.Add("Line 9 is not an item of this order; left out.");
        await _service.RefreshStatusAsync(OrderId);

        _log.Verify(log => log.CreateLogEventAsync("Order status (admin)", It.IsAny<SyncEventType>()), Times.Once);
        _log.Verify(log => log.WarningAsync("Line 9 is not an item of this order; left out.", 77, null, "Order", null, OrderId), Times.Once);
        _log.Verify(log => log.CompleteLogEventAsync(77, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()), Times.Once);
    }

    [Test]
    public async Task A_recording_that_throws_is_logged_and_the_status_is_still_kept()
    {
        await SendAsync();
        _statusAnswer = Answer();
        _shipments.Setup(service => service.RecordDeliveriesAsync(It.IsAny<Order>(), It.IsAny<OdooOrderStatusResponse>()))
            .ThrowsAsync(new InvalidOperationException("deadlock"));

        var message = await _service.RefreshStatusAsync(OrderId);

        message.Should().StartWith("Status read");
        _sends.Single().StatusJson.Should().Be(_statusAnswer);
        _log.Verify(log => log.ErrorAsync(It.Is<string>(error => error.Contains("deadlock")), 77, null, "Order", null, OrderId), Times.Once);
    }

    [Test]
    public async Task The_order_card_reads_a_stale_status_once_and_draws_a_fresh_one_as_kept()
    {
        var send = await SendAsync();
        _statusAnswer = Answer();

        send.StatusTriedOnUtc = DateTime.UtcNow.AddMinutes(-5);
        await _service.GetStatusCardAsync(OrderId, readIfStale: true);
        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);

        send.StatusTriedOnUtc = DateTime.UtcNow.AddMinutes(-20);
        var card = await _service.GetStatusCardAsync(OrderId, readIfStale: true);
        _odoo.Verify(api => api.GetOrderStatusAsync(2, "1042"), Times.Once);
        card.Should().BeSameAs(send);
        card.StatusTriedOnUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task The_order_card_never_reads_when_not_asked_unconfigured_with_an_unreadable_key_for_a_cancelled_order_or_while_another_read_holds_the_lock()
    {
        var send = await SendAsync();
        _statusAnswer = Answer();
        var stale = DateTime.UtcNow.AddHours(-1);

        send.StatusTriedOnUtc = stale;
        await _service.GetStatusCardAsync(OrderId, readIfStale: false);

        var key = _settings.ApiKeyProtected;
        _settings.ApiKeyProtected = string.Empty;
        await _service.GetStatusCardAsync(OrderId, readIfStale: true);
        _settings.ApiKeyProtected = key + "x";
        await _service.GetStatusCardAsync(OrderId, readIfStale: true);
        _settings.ApiKeyProtected = key;

        _order.OrderStatus = OrderStatus.Cancelled;
        await _service.GetStatusCardAsync(OrderId, readIfStale: true);
        _order.OrderStatus = OrderStatus.Processing;

        _lockFree = false;
        await _service.GetStatusCardAsync(OrderId, readIfStale: true);

        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        send.StatusTriedOnUtc.Should().Be(stale);
    }

    [Test]
    public async Task A_scheduled_run_with_a_key_this_server_cannot_read_logs_once_and_leaves_every_send_as_it_was()
    {
        var send = await SendAsync();
        var due = DateTime.UtcNow.AddMinutes(-1);
        send.NextStatusReadOnUtc = due;
        _settings.ApiKeyProtected += "x";
        _log.Invocations.Clear();

        await _service.RunScheduledAsync();

        _odoo.Verify(api => api.GetOrderStatusAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        send.State.Should().Be(OdooOrderSendState.Sent);
        send.NextStatusReadOnUtc.Should().Be(due, "the read must still be due once the key is entered again");
        _log.Verify(log => log.ErrorAsync(It.Is<string>(message => message.Contains(OdooApiKeyProtector.UnreadableMessage)), 77, null,
            "Order", null, null), Times.Once);
        _log.Verify(log => log.CompleteLogEventAsync(77, 0, 0, 0, 0), Times.Once);
    }

    [Test]
    public async Task A_scheduled_run_with_a_key_this_server_cannot_read_sends_no_due_order_and_records_nothing()
    {
        _settings.SendOrdersAutomatically = true;
        _settings.SendOrdersFromUtc = DateTime.UtcNow.AddHours(-1);
        _order.CreatedOnUtc = DateTime.UtcNow.AddMinutes(-30);
        (await DueOrderIdsAsync(DateTime.UtcNow)).Should().Equal(new[] { OrderId }, "the order is due");
        _settings.ApiKeyProtected += "x";

        await _service.RunScheduledAsync();

        _odoo.Verify(api => api.ImportOrderAsync(It.IsAny<OdooImportPayload>()), Times.Never);
        _sends.Should().BeEmpty("no send row is made to be failed and retried later");
        _log.Verify(log => log.ErrorAsync(It.Is<string>(message => message.StartsWith("1 order(s) not sent and 0 status read(s)")),
            77, null, "Order", null, null), Times.Once);
    }

    [Test]
    public async Task A_scheduled_run_with_nothing_to_do_leaves_no_trace_whatever_the_key()
    {
        _settings.ApiKeyProtected += "x";

        await _service.RunScheduledAsync();

        _log.Verify(log => log.CreateLogEventAsync(It.IsAny<string>(), It.IsAny<SyncEventType>()), Times.Never);
    }

    [Test]
    public async Task The_delivered_step_passes_the_days_and_runs_with_no_connection_or_an_unreadable_key()
    {
        _settings.MarkDeliveredAfterDays = 0;
        _settings.OdooUrl = string.Empty;
        _settings.ApiKeyProtected = "dp1:not-readable-here";
        _shipments.Setup(service => service.MarkDueShipmentsDeliveredAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .ReturnsAsync(new OdooShipmentRecordResult());

        await _service.MarkShipmentsDeliveredAsync();

        _shipments.Verify(service => service.MarkDueShipmentsDeliveredAsync(It.IsAny<DateTime>(), 0, 50,
            It.Is<DateTime>(stopAt => stopAt > DateTime.UtcNow && stopAt <= DateTime.UtcNow.AddSeconds(21))), Times.Once);
        _log.Verify(log => log.CreateLogEventAsync(It.IsAny<string>(), It.IsAny<SyncEventType>()), Times.Never,
            "a run with nothing to do leaves no trace");
    }

    [Test]
    public async Task The_delivered_step_logs_what_it_did_in_its_own_event()
    {
        var result = new OdooShipmentRecordResult { ShipmentsDelivered = 1 };
        result.Messages.Add("Order NOP-1, shipment #9 (Odoo delivery WH/OUT/1) marked delivered.");
        result.Errors.Add("Order NOP-2, shipment #10 could not be marked delivered");
        _shipments.Setup(service => service.MarkDueShipmentsDeliveredAsync(It.IsAny<DateTime>(), 3, It.IsAny<int>(), It.IsAny<DateTime>()))
            .ReturnsAsync(result);

        await _service.MarkShipmentsDeliveredAsync();

        _log.Verify(log => log.CreateLogEventAsync("Shipments delivered (scheduled)", SyncEventType.OrderSend), Times.Once);
        _log.Verify(log => log.InformationAsync(result.Messages[0], It.IsAny<int>(), null, "Shipment", null, null), Times.Once);
        _log.Verify(log => log.ErrorAsync(result.Errors[0], It.IsAny<int>(), null, "Shipment", null, null), Times.Once);
        _log.Verify(log => log.CompleteLogEventAsync(It.IsAny<int>(), 0, 1, 0, 2), Times.Once);
    }

    [Test]
    public async Task A_failed_read_of_the_due_shipments_is_logged_not_thrown()
    {
        _shipments.Setup(service => service.MarkDueShipmentsDeliveredAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .ThrowsAsync(new InvalidOperationException("database gone"));

        await _service.MarkShipmentsDeliveredAsync();

        _log.Verify(log => log.ErrorAsync(It.Is<string>(message => message.Contains("database gone")), It.IsAny<int>(), null, "Shipment", null, null), Times.Once);
    }
}
