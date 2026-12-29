using System.Globalization;
using System.Text.Json;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Orders;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <inheritdoc />
/// <remarks>
/// One <c>estore_import_order</c> per nop order: Odoo checks every line and makes all of the order's sales orders or
/// none, one per (branch, destination). Sending the same order number again makes nothing and answers the status, so
/// a send whose answer was lost is simply sent again. What was tried and Odoo's last status are kept in
/// <see cref="OdooOrderSend"/>, one row per order.
/// </remarks>
public class OrderSyncService : IOrderSyncService
{
    #region Fields

    /// <summary>The most orders one scheduled run sends, and the most statuses it reads.</summary>
    protected const int ScheduledBatchSize = 50;

    /// <summary>
    /// How long a scheduled run starts new work: nop's task request gives up after 100 seconds, and the run must end
    /// before it does.
    /// </summary>
    protected static readonly TimeSpan ScheduledRunBudget = TimeSpan.FromSeconds(60);

    /// <summary>An order number no order has, to ask Odoo which contract version it answers by.</summary>
    protected const string ContractCheckOrderNumber = "NOP-CONTRACT-CHECK";

    /// <summary>What a sent row says while its Odoo store is unknown.</summary>
    protected const string UnmappedStoreMessage = "The order's store is not linked to an Odoo store, and the row does not say which Odoo store took the order; the status is read again in 6 hours.";

    /// <summary>How long the read of one order's status holds its lock.</summary>
    protected static readonly TimeSpan StatusReadLockTime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long the scheduled delivered step starts new work. It runs before the send, whose budget is
    /// <see cref="ScheduledRunBudget"/>; together they end before nop's task request gives up.
    /// </summary>
    protected static readonly TimeSpan DeliveredRunBudget = TimeSpan.FromSeconds(20);

    protected static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    protected readonly IAddressService _addressService;
    protected readonly IBranchService _branchService;
    protected readonly ICountryService _countryService;
    protected readonly ICustomerService _customerService;
    protected readonly ICWOrderService _cwOrderService;
    protected readonly IExchangeService _exchangeService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IOdooApiService _odooApiService;
    protected readonly IOdooApiKeyProtector _apiKeyProtector;
    protected readonly IOdooLogService _odooLog;
    protected readonly IOdooShipmentService _odooShipmentService;
    protected readonly IOdooStoreMapService _storeMapService;
    protected readonly ILocker _locker;
    protected readonly IOrderApprovalService _orderApprovalService;
    protected readonly IOrderService _orderService;
    protected readonly IProductAttributeParser _productAttributeParser;
    protected readonly IProductService _productService;
    protected readonly IRepository<OdooOrderSend> _sendRepository;
    protected readonly IRepository<Order> _orderRepository;
    protected readonly IStateProvinceService _stateProvinceService;
    protected readonly ISubsidyWordingService _subsidyWordingService;
    protected readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OrderSyncService(
        IAddressService addressService,
        IBranchService branchService,
        ICountryService countryService,
        ICustomerService customerService,
        ICWOrderService cwOrderService,
        IExchangeService exchangeService,
        IGenericAttributeService genericAttributeService,
        IOdooApiService odooApiService,
        IOdooApiKeyProtector apiKeyProtector,
        IOdooLogService odooLog,
        IOdooShipmentService odooShipmentService,
        IOdooStoreMapService storeMapService,
        ILocker locker,
        IOrderApprovalService orderApprovalService,
        IOrderService orderService,
        IProductAttributeParser productAttributeParser,
        IProductService productService,
        IRepository<OdooOrderSend> sendRepository,
        IRepository<Order> orderRepository,
        IStateProvinceService stateProvinceService,
        ISubsidyWordingService subsidyWordingService,
        OdooSettings settings)
    {
        _addressService = addressService;
        _branchService = branchService;
        _countryService = countryService;
        _customerService = customerService;
        _cwOrderService = cwOrderService;
        _exchangeService = exchangeService;
        _genericAttributeService = genericAttributeService;
        _odooApiService = odooApiService;
        _apiKeyProtector = apiKeyProtector;
        _odooLog = odooLog;
        _odooShipmentService = odooShipmentService;
        _storeMapService = storeMapService;
        _locker = locker;
        _orderApprovalService = orderApprovalService;
        _orderService = orderService;
        _productAttributeParser = productAttributeParser;
        _productService = productService;
        _sendRepository = sendRepository;
        _orderRepository = orderRepository;
        _stateProvinceService = stateProvinceService;
        _subsidyWordingService = subsidyWordingService;
        _settings = settings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// What one run looks up once and reuses for every order.
    /// </summary>
    protected sealed class SendRun
    {
        /// <summary>Whether the scheduled task runs it, rather than an admin from the Orders page.</summary>
        public bool Scheduled { get; init; }

        /// <summary>The Odoo store of each nop store.</summary>
        public Dictionary<int, int> OdooStoreByNopStore { get; init; } = new();

        /// <summary>Whether Odoo's contract version has been asked this run.</summary>
        public bool ContractChecked { get; set; }

        /// <summary>The contract version Odoo answers by; null when it does not say.</summary>
        public int? ContractVersion { get; set; }

        /// <summary>Whether the exchange-fee product has been looked up this run.</summary>
        public bool FeeProductChecked { get; set; }

        /// <summary>The Odoo exchange-fee product; null when none is set or found.</summary>
        public int? FeeProductId { get; set; }

        /// <summary>The Odoo contact of each branch, or why it has none.</summary>
        public Dictionary<int, (int? ContactId, string Reason)> ContactByBranch { get; } = new();

        /// <summary>The address the branch sync maintains, per branch (0 when none).</summary>
        public Dictionary<int, int> MaintainedAddressByBranch { get; } = new();
    }

    /// <summary>
    /// An order turned into what Odoo takes, and why it cannot go yet.
    /// </summary>
    protected sealed class BuiltOrder
    {
        public OdooImportPayload Payload { get; init; }

        public List<string> HoldReasons { get; } = new();

        /// <summary>Whether every destination is the branch itself (kind A): such an order needs no contract version.</summary>
        public bool OnlyBranchDestinations => Payload.Destinations.Count > 0
            && Payload.Destinations.All(destination => destination.Kind == OdooOrderPayloadRules.KindBranch);
    }

    #region Lookups

    /// <summary>
    /// The Odoo id in an <c>ODOO_{id}</c> link, or null.
    /// </summary>
    protected static int? ParseOdooLink(string link) =>
        link != null
        && link.StartsWith(OdooConstants.OdooLinkPrefix, StringComparison.Ordinal)
        && int.TryParse(link[OdooConstants.OdooLinkPrefix.Length..], out var id) ? id : null;

    /// <summary>
    /// The Odoo variant an order item is for: its combination's link, else the product's single variant.
    /// Null when the product did not come from Odoo or the variant is unknown.
    /// </summary>
    protected async Task<int?> ResolveVariantIdAsync(Product product, string attributesXml)
    {
        if (ParseOdooLink(product.ManufacturerPartNumber) is null)
            return null;

        if (!string.IsNullOrEmpty(attributesXml))
        {
            var combination = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
            if (ParseOdooLink(combination?.ManufacturerPartNumber) is int variantId)
                return variantId;
        }

        var singleVariantId = await _genericAttributeService.GetAttributeAsync<int>(product, OdooConstants.ProductVariantIdAttribute);

        return singleVariantId > 0 ? singleVariantId : null;
    }

    /// <summary>
    /// A branch's Odoo contact: its card code, which the branch sync sets to the contact's id.
    /// </summary>
    protected async Task<(int? ContactId, string Reason)> ResolveBranchContactAsync(SendRun run, Branch branch)
    {
        if (run.ContactByBranch.TryGetValue(branch.Id, out var known))
            return known;

        (int? ContactId, string Reason) result = int.TryParse(branch.CardCode, out var contactId) && contactId > 0
            ? (contactId, null)
            : (null, $"Branch '{branch.Name}' is not linked to an Odoo contact: its card code is not an Odoo id.");
        run.ContactByBranch[branch.Id] = result;

        return result;
    }

    /// <summary>
    /// The address the branch sync keeps in step with the branch's Odoo contact; 0 when none is recorded.
    /// </summary>
    protected async Task<int> GetMaintainedAddressIdAsync(SendRun run, Branch branch)
    {
        if (run.MaintainedAddressByBranch.TryGetValue(branch.Id, out var known))
            return known;

        var addressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);
        run.MaintainedAddressByBranch[branch.Id] = addressId;

        return addressId;
    }

    /// <summary>
    /// The Odoo exchange-fee product, looked up once per run. A lookup that fails throws, and is asked again by the
    /// next order: a failure is never taken for "no such product".
    /// </summary>
    protected async Task<int?> GetFeeProductIdAsync(SendRun run)
    {
        if (!run.FeeProductChecked)
        {
            run.FeeProductId = string.IsNullOrWhiteSpace(_settings.ExchangeFeeProductCode)
                ? null
                : await _odooApiService.GetProductVariantIdByCodeAsync(_settings.ExchangeFeeProductCode.Trim());
            run.FeeProductChecked = true;
        }

        return run.FeeProductId;
    }

    /// <summary>
    /// The contract version Odoo answers by, asked once per run with an order number no order has. A failure to ask
    /// reads as no version: only orders to the branch itself go.
    /// </summary>
    protected async Task<int?> GetContractVersionAsync(SendRun run, int logEventId, int odooStoreId)
    {
        if (run.ContractChecked)
            return run.ContractVersion;

        run.ContractChecked = true;
        try
        {
            var status = JsonSerializer.Deserialize<OdooOrderStatusResponse>(
                await _odooApiService.GetOrderStatusAsync(odooStoreId, ContractCheckOrderNumber), JsonOptions);
            run.ContractVersion = status?.ContractVersion;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"Could not ask Odoo for its contract version: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Order");
        }

        if (run.ContractVersion is null)
            await _odooLog.InformationAsync("Odoo reports no contract version: only orders delivered to the branch itself are sent. "
                + "Once Odoo's eStore addon is 20.0.4.0.0 or later, tick \"Odoo takes delivery addresses\" on the Odoo Settings page.",
                logEventId, entityType: "Order");

        return run.ContractVersion;
    }

    #endregion

    #region Building

    /// <summary>
    /// A delivery address as Odoo takes it: exactly as the order's copy holds it.
    /// </summary>
    protected async Task<OdooImportAddress> BuildAddressAsync(int? addressId, string key, ICollection<string> reasons)
    {
        if (addressId is not int id || await _addressService.GetAddressByIdAsync(id) is not Address address)
        {
            reasons.Add($"Destination {key} has no delivery address.");
            return null;
        }

        // An address with no country still goes: Odoo makes the delivery contact with what it gets and marks the order
        // "Address to check", which its status answer reports
        var country = address.CountryId is int countryId ? await _countryService.GetCountryByIdAsync(countryId) : null;

        var state = address.StateProvinceId is int stateId ? await _stateProvinceService.GetStateProvinceByIdAsync(stateId) : null;
        var name = string.Join(" ", new[] { address.FirstName, address.LastName }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));

        return new OdooImportAddress
        {
            Name = OdooOrderPayloadRules.Optional(name) ?? OdooOrderPayloadRules.Optional(address.Company),
            Company = OdooOrderPayloadRules.Optional(address.Company),
            Street = OdooOrderPayloadRules.Optional(address.Address1),
            Street2 = OdooOrderPayloadRules.Optional(address.Address2),
            City = OdooOrderPayloadRules.Optional(address.City),
            Zip = OdooOrderPayloadRules.Optional(address.ZipPostalCode),
            StateCode = OdooOrderPayloadRules.Optional(state?.Abbreviation),
            CountryCode = OdooOrderPayloadRules.Optional(country?.TwoLetterIsoCode)?.ToUpperInvariant(),
            Phone = OdooOrderPayloadRules.Optional(address.PhoneNumber),
            Email = OdooOrderPayloadRules.Optional(address.Email)
        };
    }

    /// <summary>
    /// The destinations of a packname order, and the destination of each packname. A destination is the packnames that
    /// chose the same delivery address and the same shipping method, as the checkout rates and charges them
    /// (<see cref="OdooOrderPayloadRules.PackNameDestinations"/>).
    /// </summary>
    protected async Task<Dictionary<int, string>> AddPackNameDestinationsAsync(SendRun run, Order order, BuiltOrder built,
        IReadOnlyDictionary<int, PackNameOrderItem> snapshots)
    {
        var destinationByPackName = new Dictionary<int, string>();
        var destinations = OdooOrderPayloadRules.PackNameDestinations(await _cwOrderService.GetOrderShippingAsync(order.Id));

        // Who each packname is, and its branch, as they were at placement
        var packNames = snapshots.Values.GroupBy(snapshot => snapshot.PackNameId).ToDictionary(group => group.Key, group => group.First());

        foreach (var destination in destinations)
        {
            var key = destination.Key;
            var rows = destination.Rows;
            foreach (var row in rows)
                destinationByPackName[row.PackNameId.Value] = key;

            if (rows[0].PickupInStore)
            {
                built.HoldReasons.Add($"Destination {key} is collected in store, which Odoo takes on plain orders only.");
                continue;
            }

            var kinds = new List<string>();
            foreach (var row in rows)
            {
                var maintained = packNames.TryGetValue(row.PackNameId.Value, out var snapshot)
                    && await _branchService.GetBranchByIdAsync(snapshot.BranchId) is Branch branch
                    ? await GetMaintainedAddressIdAsync(run, branch)
                    : 0;
                kinds.Add(OdooOrderPayloadRules.PackNameKind(row.DeliveryAddressSource, row.SourceAddressId, maintained));
            }

            if (kinds.Any(kind => kind == null))
            {
                built.HoldReasons.Add($"Where the address of destination {key} came from is not recorded.");
                continue;
            }

            if (kinds.Distinct().Count() > 1)
            {
                built.HoldReasons.Add($"The packnames of destination {key} chose its address from different places ({string.Join(", ", kinds.Distinct())}).");
                continue;
            }

            var kind = kinds[0];
            var withRef = kind is OdooOrderPayloadRules.KindPackName or OdooOrderPayloadRules.KindPackNameCustomer;

            built.Payload.Destinations.Add(new OdooImportDestination
            {
                Key = key,
                Kind = kind,
                PackNames = rows.Select(row => row.PackNameId.Value).Distinct()
                    .Where(packNames.ContainsKey)
                    .Select(packNameId => new OdooImportPackName
                    {
                        Ref = withRef ? $"PN-{packNameId}" : null,
                        Name = packNames[packNameId].PackName
                    })
                    .ToList(),
                Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(rows[0].ShippingAddressId, key, built.HoldReasons),
                Shipping = new OdooImportShipping
                {
                    Method = OdooOrderPayloadRules.Optional(rows[0].ShippingMethod),
                    Charge = OdooOrderPayloadRules.Money(destination.ChargeExclTax)
                }
            });
        }

        return destinationByPackName;
    }

    /// <summary>
    /// The one destination of a plain order: collected (P), its branch's own address (A), or another address (E), which
    /// Odoo does not take. The checkout offers only the first two (<see cref="OdooBranchDeliveryProvider"/>); an order
    /// placed before the store was linked, or whose address or branch has changed since, can still have another.
    /// </summary>
    protected async Task<string> AddPlainDestinationAsync(SendRun run, Order order, Branch branch, BuiltOrder built)
    {
        var key = OdooOrderPayloadRules.DestinationKey(order.PickupInStore, order.ShippingAddressId);

        if (order.PickupInStore)
        {
            built.Payload.Destinations.Add(new OdooImportDestination { Key = key, Kind = OdooOrderPayloadRules.KindPickup });
            return key;
        }

        var address = order.ShippingAddressId is int addressId ? await _addressService.GetAddressByIdAsync(addressId) : null;
        if (address == null)
        {
            built.HoldReasons.Add("The order has no shipping address.");
            return key;
        }

        var maintained = branch == null ? null : await _addressService.GetAddressByIdAsync(await GetMaintainedAddressIdAsync(run, branch));
        var kind = maintained != null && OdooOrderPayloadRules.SamePlace(address.Address1, maintained.Address1, address.Address2,
            maintained.Address2, address.City, maintained.City, address.ZipPostalCode, maintained.ZipPostalCode,
            address.CountryId, maintained.CountryId)
            ? OdooOrderPayloadRules.KindBranch
            : OdooOrderPayloadRules.KindCustomer;

        if (kind == OdooOrderPayloadRules.KindCustomer)
            built.HoldReasons.Add("The order goes to an address that is not its branch's (kind E), and Odoo takes an order without a packname only at the branch's address.");

        built.Payload.Destinations.Add(new OdooImportDestination
        {
            Key = key,
            Kind = kind,
            Address = kind == OdooOrderPayloadRules.KindBranch ? null : await BuildAddressAsync(address.Id, key, built.HoldReasons),
            Shipping = new OdooImportShipping
            {
                Method = OdooOrderPayloadRules.Optional(order.ShippingMethod),
                Charge = OdooOrderPayloadRules.Money(order.OrderShippingExclTax)
            }
        });

        return key;
    }

    /// <summary>
    /// The text of a line's print name: its value of the print name attribute; null when it has none.
    /// </summary>
    protected async Task<string> GetPrintNameAsync(string attributesXml)
    {
        if (_settings.PrintNameProductAttributeId <= 0 || string.IsNullOrEmpty(attributesXml))
            return null;

        var mapping = (await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml))
            .FirstOrDefault(mapping => mapping.ProductAttributeId == _settings.PrintNameProductAttributeId);

        return mapping == null ? null : OdooOrderPayloadRules.Optional(_productAttributeParser.ParseValues(attributesXml, mapping.Id).FirstOrDefault());
    }

    /// <summary>
    /// The note Odoo shows on the order's sales orders. Nothing in it is invoiced.
    /// </summary>
    /// <remarks>
    /// Each destination's shipping charge is also written here: an Odoo without the destinations contract ignores
    /// <c>destinations</c>, and with it the charge, so the note is then the only place it shows.
    /// </remarks>
    protected async Task<string> BuildNoteAsync(Order order, IList<string> originalOrderNumbers, IList<OdooImportDestination> destinations)
    {
        static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

        //the word the order's store uses for its subsidies, whether staff or the scheduled task sends the order
        using var subsidyWording = SubsidyWordingScope.Begin(order.StoreId);

        var lines = new List<string>
        {
            $"nop order {order.CustomOrderNumber}, placed {order.CreatedOnUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC."
        };

        if (await _customerService.GetCustomerByIdAsync(order.CustomerId) is { } customer)
        {
            var who = string.Join(", ", new[] { await _customerService.GetCustomerFullNameAsync(customer), customer.Email }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            if (who.Length > 0)
                lines.Add($"Placed by {who}.");
        }

        if (originalOrderNumbers.Count > 0)
            lines.Add($"Exchange replacement for order {string.Join(", ", originalOrderNumbers)}.");

        if (await _cwOrderService.GetOrderSettlementAsync(order.Id) is { } settlement)
        {
            if (settlement.SubsidyStockAmount > 0)
                lines.Add(await _subsidyWordingService.ApplyAsync($"Subsidy paid {Money(settlement.SubsidyStockAmount)} of the goods (incl. tax)."));
            if (settlement.SubsidyShippingAmount > 0)
                lines.Add(await _subsidyWordingService.ApplyAsync($"Subsidy paid {Money(settlement.SubsidyShippingAmount)} of the shipping (incl. tax)."));
            if (settlement.CreditNoteAmount > 0)
                lines.Add($"Store credit paid {Money(settlement.CreditNoteAmount)} (incl. tax).");
        }

        foreach (var destination in destinations.Where(destination => destination.Shipping != null))
            lines.Add($"Shipping charged in nop for {destination.Key}: {Money(destination.Shipping.Charge)} excl. tax"
                + (string.IsNullOrWhiteSpace(destination.Shipping.Method) ? "." : $" ({destination.Shipping.Method})."));

        if (order.OrderSubTotalDiscountExclTax > 0)
            lines.Add($"Subtotal discount {Money(order.OrderSubTotalDiscountExclTax)} (excl. tax).");

        if (order.OrderDiscount > 0)
            lines.Add($"Order discount {Money(order.OrderDiscount)}.");

        var method = string.IsNullOrWhiteSpace(order.PaymentMethodSystemName) ? string.Empty : $" ({await _subsidyWordingService.ApplyAsync(order.PaymentMethodSystemName)})";
        lines.Add(order.PaymentStatus == PaymentStatus.Paid ? $"Paid in nop{method}." : $"On account{method}.");

        return string.Join("\n", lines);
    }

    /// <summary>
    /// The order as Odoo takes it, and every reason it cannot go yet.
    /// </summary>
    protected async Task<BuiltOrder> BuildAsync(SendRun run, Order order)
    {
        var built = new BuiltOrder { Payload = new OdooImportPayload { OrderNumber = order.CustomOrderNumber } };

        if (run.OdooStoreByNopStore.TryGetValue(order.StoreId, out var odooStoreId))
            built.Payload.StoreId = odooStoreId;
        else
            built.HoldReasons.Add("The order's store is not linked to an Odoo store: run the store sync.");

        var items = await _orderService.GetOrderItemsAsync(order.Id);

        // Who each line is for, its branch and PO number, as they were at placement
        var snapshots = new Dictionary<int, PackNameOrderItem>();
        foreach (var item in items)
            if (await _cwOrderService.GetPackNameOrderItemAsync(item.Id) is { } snapshot)
                snapshots[item.Id] = snapshot;

        // A plain order goes to the ordering customer's own branch, not to the branch above it
        Branch customerBranch = null;
        Dictionary<int, string> destinationByPackName = null;
        string plainDestination = null;

        if (await _cwOrderService.IsPackNameOrderAsync(order.Id))
            destinationByPackName = await AddPackNameDestinationsAsync(run, order, built, snapshots);
        else
        {
            customerBranch = await _branchService.GetBranchByCustomerIdAsync(order.CustomerId);
            if (customerBranch == null)
                built.HoldReasons.Add("The customer is in no branch, so there is no Odoo branch to send the order to.");

            plainDestination = await AddPlainDestinationAsync(run, order, customerBranch, built);
        }

        foreach (var item in items)
        {
            var product = await _productService.GetProductByIdAsync(item.ProductId);
            var variantId = product == null ? null : await ResolveVariantIdAsync(product, item.AttributesXml);
            if (variantId == null)
                built.HoldReasons.Add($"'{product?.Name ?? $"Product {item.ProductId}"}' is not linked to an Odoo product variant.");

            snapshots.TryGetValue(item.Id, out var snapshot);

            string destination;
            Branch branch;
            if (destinationByPackName != null)
            {
                if (snapshot == null || !destinationByPackName.TryGetValue(snapshot.PackNameId, out destination))
                {
                    built.HoldReasons.Add($"Order line {item.Id} belongs to no packname destination.");
                    continue;
                }

                branch = await _branchService.GetBranchByIdAsync(snapshot.BranchId);
                if (branch == null)
                    built.HoldReasons.Add($"The branch of packname '{snapshot.PackName}' no longer exists.");
            }
            else
            {
                destination = plainDestination;
                branch = customerBranch;
            }

            int? contactId = null;
            if (branch != null)
            {
                var (id, reason) = await ResolveBranchContactAsync(run, branch);
                contactId = id;
                if (reason != null)
                    built.HoldReasons.Add(reason);
            }

            built.Payload.Lines.Add(new OdooImportLine
            {
                LineId = item.Id,
                ProductId = variantId ?? 0,
                Quantity = item.Quantity,
                BranchId = contactId ?? 0,
                Destination = destination,
                PackName = OdooOrderPayloadRules.Optional(snapshot?.PackName),
                Department = OdooOrderPayloadRules.Optional(snapshot?.Department),
                PrintName = await GetPrintNameAsync(item.AttributesXml),
                PoNumber = OdooOrderPayloadRules.Optional(snapshot?.POEntry),
                CostCentre = OdooOrderPayloadRules.Optional(snapshot?.CostCenter),
                UnitPrice = OdooOrderPayloadRules.UnitPrice(item.PriceExclTax, item.Quantity)
            });
        }

        if (items.Count == 0)
            built.HoldReasons.Add("The order has no lines.");

        // An exchange replacement: its fees go as lines on the exchange-fee product, with the first line's branch
        var returnItems = await _exchangeService.GetReturnRequestItemsForOrderItemsAsync(items.Select(item => item.Id).ToArray());
        var originalOrderNumbers = new List<string>();
        if (returnItems.Count > 0)
        {
            foreach (var returnedItemId in returnItems.Select(returnItem => returnItem.ReturnedOrderItemId).Distinct())
                if (await _orderService.GetOrderItemByIdAsync(returnedItemId) is { } returnedItem
                    && await _orderService.GetOrderByIdAsync(returnedItem.OrderId) is { } original
                    && !originalOrderNumbers.Contains(original.CustomOrderNumber))
                    originalOrderNumbers.Add(original.CustomOrderNumber);

            var first = built.Payload.Lines.FirstOrDefault();
            foreach (var (feeType, amount) in await _exchangeService.GetExchangeFeesAmountsAsync(order))
            {
                if (amount <= 0)
                    continue;

                if (await GetFeeProductIdAsync(run) is not int feeProductId)
                {
                    built.HoldReasons.Add("The order has exchange fees, but no exchange-fee product is set on the Odoo Settings page, or Odoo has no product with its code.");
                    break;
                }

                if (first != null)
                    built.Payload.Lines.Add(new OdooImportLine
                    {
                        ProductId = feeProductId,
                        Quantity = 1,
                        BranchId = first.BranchId,
                        Destination = first.Destination,
                        UnitPrice = OdooOrderPayloadRules.Money(amount)
                    });
            }
        }

        built.Payload.Note = await BuildNoteAsync(order, originalOrderNumbers, built.Payload.Destinations);

        return built;
    }

    #endregion

    #region Sending

    /// <summary>
    /// Saves a send row, inserting it the first time.
    /// </summary>
    protected async Task SaveSendAsync(OdooOrderSend send)
    {
        send.UpdatedOnUtc = DateTime.UtcNow;

        if (send.Id == 0)
            await _sendRepository.InsertAsync(send, false);
        else
            await _sendRepository.UpdateAsync(send, false);
    }

    /// <summary>
    /// Keeps a status answer on the row: the JSON as Odoo sent it, what it says, and when to read it next.
    /// </summary>
    protected static void ApplyStatus(OdooOrderSend send, OdooOrderStatusResponse status, string json, DateTime nowUtc)
    {
        var (progress, names) = OdooOrderPayloadRules.Summarise(status);

        send.StatusJson = json;
        send.StatusReadOnUtc = nowUtc;
        send.Progress = progress;
        send.OdooOrderNames = names.Length > 400 ? names[..400] : names;

        var done = progress is OdooOrderProgress.Invoiced or OdooOrderProgress.Cancelled;
        send.DoneOnUtc = done ? send.DoneOnUtc ?? nowUtc : null;
        send.NextStatusReadOnUtc = OdooOrderPayloadRules.NextStatusRead(progress, send.DoneOnUtc, nowUtc);
    }

    /// <summary>
    /// Keeps a status answer, or, when it cannot be read, keeps the JSON and reads it again later: an answer Odoo gave
    /// is never taken for a failed send.
    /// </summary>
    /// <returns>The answer; null when it could not be read.</returns>
    protected async Task<OdooOrderStatusResponse> TryApplyStatusAsync(int? logEventId, OdooOrderSend send, string json, DateTime nowUtc)
    {
        try
        {
            var status = OdooOrderStatusResponse.Parse(json) ?? throw new JsonException("The answer is empty.");
            ApplyStatus(send, status, json, nowUtc);
            return status;
        }
        catch (JsonException ex)
        {
            send.StatusJson = json;
            send.StatusReadOnUtc = nowUtc;
            send.NextStatusReadOnUtc = nowUtc.AddMinutes(30);

            if (logEventId is int eventId)
                await _odooLog.WarningAsync($"Order {send.NopOrderId}: Odoo's status answer could not be read: {ex.Message}",
                    eventId, fullMessage: json, entityType: "Order", nopEntityId: send.NopOrderId);

            return null;
        }
    }

    /// <summary>
    /// Holds an order with its reason, to be checked again later: when the hold ends, for a hold that ends at a known
    /// time, else on the held back-off (sooner while the hold is new). A scheduled run logs the reason only when it is
    /// new, so an order that stays held does not fill the log; a send from the Orders page always says why.
    /// </summary>
    /// <param name="endsOnUtc">When the hold ends, for a hold that ends at a known time; null for any other</param>
    protected async Task HoldAsync(SendRun run, int logEventId, Order order, OdooOrderSend send, string reason, DateTime? endsOnUtc = null)
    {
        var known = send.State == OdooOrderSendState.Held && send.Message == reason;
        var now = DateTime.UtcNow;

        send.State = OdooOrderSendState.Held;
        send.Message = reason;
        send.NextAttemptOnUtc = OdooOrderPayloadRules.HeldNextAttemptOnUtc(now, send.CreatedOnUtc, endsOnUtc);
        await SaveSendAsync(send);

        if (!known || !run.Scheduled)
            await _odooLog.WarningAsync($"Order {order.CustomOrderNumber} held: {reason}", logEventId, entityType: "Order", nopEntityId: order.Id);
    }

    /// <summary>
    /// Marks a send failed, to be tried again on the retry schedule.
    /// </summary>
    protected async Task FailAsync(int logEventId, Order order, OdooOrderSend send, Exception ex, DateTime nowUtc)
    {
        send.State = OdooOrderSendState.Failed;
        send.Message = ex.Message;
        send.NextAttemptOnUtc = nowUtc.Add(OdooOrderPayloadRules.RetryDelay(send.Attempts));
        await SaveSendAsync(send);

        await _odooLog.ErrorAsync($"Order {order.CustomOrderNumber} not sent, tried again later: {ex.Message}",
            logEventId, fullMessage: ex.ToString(), entityType: "Order", nopEntityId: order.Id);
    }

    /// <summary>
    /// Sends one order, unless Odoo already took it.
    /// </summary>
    /// <returns>Created when Odoo took it, Skipped otherwise.</returns>
    /// <remarks>Private: <see cref="SyncOutcome"/> is internal to the plugin.</remarks>
    private async Task<SyncOutcome> SendOrderAsync(SendRun run, int logEventId, Order order)
    {
        if (order.Deleted || order.OrderStatus == OrderStatus.Cancelled)
        {
            await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} is deleted or cancelled in nop; not sent.",
                logEventId, entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }

        var send = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == order.Id)
            ?? new OdooOrderSend { NopOrderId = order.Id, StoreId = order.StoreId, CreatedOnUtc = DateTime.UtcNow };

        if (send.State == OdooOrderSendState.Sent)
        {
            await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} is already in Odoo ({send.OdooOrderNames}).",
                logEventId, entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }

        // nop writes an order in steps with no transaction: its number, lines, snapshots and approval hold come after
        // the order row. An order caught part-way would go without them, and Odoo would then keep it as it was.
        if (!OdooOrderPayloadRules.IsPlacementDone(order.CustomOrderNumber, order.CreatedOnUtc, DateTime.UtcNow))
        {
            await HoldAsync(run, logEventId, order, send, "The order was placed moments ago; it can go once its placement has finished, five minutes after it was placed.",
                order.CreatedOnUtc + OdooOrderPayloadRules.PlacementSettle);
            return SyncOutcome.Skipped;
        }

        // The order is not placed for the warehouse while it waits for an approver
        if (await _orderApprovalService.IsOrderHeldAsync(order.Id))
        {
            await HoldAsync(run, logEventId, order, send, "The order is held for approval.");
            return SyncOutcome.Skipped;
        }

        if (order.PaymentStatus != PaymentStatus.Paid && !OdooOrderPayloadRules.IsListed(_settings.OnAccountPaymentMethods, order.PaymentMethodSystemName))
        {
            await HoldAsync(run, logEventId, order, send, "The order is not paid, and its payment method is not one of the on-account methods on the Odoo Settings page.");
            return SyncOutcome.Skipped;
        }

        BuiltOrder built;
        int? contractVersion = null;
        try
        {
            built = await BuildAsync(run, order);
            // Odoo is asked its contract version only when an admin has not said it takes destinations
            if (built.HoldReasons.Count == 0 && !built.OnlyBranchDestinations && !_settings.OdooTakesDestinations)
                contractVersion = await GetContractVersionAsync(run, logEventId, built.Payload.StoreId);
        }
        catch (Exception ex)
        {
            // A lookup in nop or Odoo failed: the order is tried again on the retry schedule, not every run
            send.Attempts++;
            send.LastAttemptOnUtc = DateTime.UtcNow;
            await FailAsync(logEventId, order, send, ex, DateTime.UtcNow);
            return SyncOutcome.Skipped;
        }

        if (built.HoldReasons.Count > 0)
        {
            await HoldAsync(run, logEventId, order, send, string.Join(" ", built.HoldReasons.Distinct()));
            return SyncOutcome.Skipped;
        }

        if (!built.OnlyBranchDestinations && !OdooOrderPayloadRules.TakesDestinations(_settings.OdooTakesDestinations, contractVersion))
        {
            await HoldAsync(run, logEventId, order, send,
                $"Odoo does not report contract version {OdooOrderPayloadRules.ContractVersionWithDestinations}, so only orders delivered to the branch itself are sent. "
                + "Once Odoo's eStore addon is 20.0.4.0.0 or later, tick \"Odoo takes delivery addresses\" on the Odoo Settings page.");
            return SyncOutcome.Skipped;
        }

        var now = DateTime.UtcNow;
        send.Attempts++;
        send.LastAttemptOnUtc = now;

        string json;
        try
        {
            json = await _odooApiService.ImportOrderAsync(built.Payload);
        }
        catch (OdooApiException ex) when (OdooOrderPayloadRules.IsRefusal(ex.HttpStatus))
        {
            send.State = OdooOrderSendState.Refused;
            send.Message = ex.Message;
            send.NextAttemptOnUtc = null;
            await SaveSendAsync(send);

            await _odooLog.ErrorAsync($"Order {order.CustomOrderNumber} refused by Odoo: {ex.Message}",
                logEventId, fullMessage: JsonSerializer.Serialize(built.Payload), entityType: "Order", nopEntityId: order.Id);
            return SyncOutcome.Skipped;
        }
        catch (Exception ex)
        {
            await FailAsync(logEventId, order, send, ex, now);
            return SyncOutcome.Skipped;
        }

        // Odoo took the order: it is sent, whatever its answer turns out to hold
        send.State = OdooOrderSendState.Sent;
        send.Message = null;
        send.NextAttemptOnUtc = null;
        send.SentOnUtc ??= now;
        send.OdooStoreId = built.Payload.StoreId;
        var status = await TryApplyStatusAsync(logEventId, send, json, now);

        // A send runs in the background queue, with no request for nop's shipment e-mails and consumers: an order
        // Odoo already delivered is recorded by the next scheduled read instead
        if (OdooOrderShipmentRules.HasDoneDelivery(status))
            send.NextStatusReadOnUtc = now;

        await SaveSendAsync(send);

        await _odooLog.InformationAsync($"Order {order.CustomOrderNumber} → Odoo {send.OdooOrderNames}.",
            logEventId, entityType: "Order", nopEntityId: order.Id);

        return SyncOutcome.Created;
    }

    /// <summary>
    /// Reads one sent order's status and keeps it. An order Odoo no longer has is not sent again on its own: it is
    /// refused, for an admin to send again from the Orders page if it should be there.
    /// </summary>
    /// <returns>Whether the status was read, what happened, and whether a scheduled run should log it (an order whose
    /// store is still not linked is logged only the first time).</returns>
    protected async Task<(bool Read, string Message, bool Log)> ReadStatusAsync(SendRun run, int? logEventId, OdooOrderSend send)
    {
        var now = DateTime.UtcNow;
        var order = await _orderService.GetOrderByIdAsync(send.NopOrderId);

        if (order == null)
        {
            send.NextStatusReadOnUtc = null;
            await SaveSendAsync(send);
            return (false, "The order no longer exists; its status is no longer read.", true);
        }

        // The Odoo store that took the order; rows sent before it was kept read through today's mapping
        int? odooStoreId = send.OdooStoreId
            ?? (run.OdooStoreByNopStore.TryGetValue(order.StoreId, out var mapped) ? mapped : null);

        // Stamped before Odoo is called, so a read that fails, times out or has no store to read through still counts
        // as a try (and opening the order does not read it again at once)
        send.StatusTriedOnUtc = now;

        if (odooStoreId is not int storeId)
        {
            var known = send.Message == UnmappedStoreMessage;
            send.Message = UnmappedStoreMessage;
            send.NextStatusReadOnUtc = now.Add(OdooOrderPayloadRules.UnmappedStoreRetry);
            await SaveSendAsync(send);
            return (false, UnmappedStoreMessage, !known);
        }

        await SaveSendAsync(send);

        string json;
        try
        {
            json = await _odooApiService.GetOrderStatusAsync(storeId, order.CustomOrderNumber);
        }
        catch (Exception ex)
        {
            send.NextStatusReadOnUtc = now.AddMinutes(30);
            await SaveSendAsync(send);
            return (false, $"The status could not be read: {ex.Message}", true);
        }

        var status = await TryApplyStatusAsync(logEventId, send, json, now);
        if (status == null)
        {
            await SaveSendAsync(send);
            return (false, "Odoo's status answer could not be read; it is read again later.", true);
        }

        if (!status.Found)
        {
            // Cancelled and deleted in Odoo on purpose; for a row sent before its store was kept, possibly the store
            // now pointing at another Odoo store
            send.State = OdooOrderSendState.Refused;
            send.Message = send.OdooStoreId != null
                ? "Odoo no longer has the order (deleted there). Send it again from the Orders page if it should be in Odoo."
                : "Odoo no longer has the order (deleted there, or the store is now linked to another Odoo store). Send it again from the Orders page if it should be in Odoo.";
            send.NextAttemptOnUtc = null;
            send.NextStatusReadOnUtc = null;
            await SaveSendAsync(send);
            return (false, send.Message, true);
        }

        send.OdooStoreId ??= storeId;
        send.Message = null;
        await SaveSendAsync(send);

        await RecordDeliveriesAsync(logEventId, order, status);

        return (true, $"Status read: {send.Progress} ({send.OdooOrderNames}).", true);
    }

    /// <summary>
    /// Records the status's done deliveries as nop shipments, and logs what happened once the recording's
    /// transactions are over. A read from an admin page has no log event: one is made only when there is something
    /// to log.
    /// </summary>
    protected async Task RecordDeliveriesAsync(int? logEventId, Order order, OdooOrderStatusResponse status)
    {
        OdooShipmentRecordResult result = null;
        try
        {
            // One recorder per order at a time, whoever reads (task, Refresh, card): what nop can still add is read
            // before the shipment is written, and on a database that reads committed snapshots two recorders would both
            // see the same units free. A reader that finds the lock taken records nothing; the holder records the same
            // deliveries and logs them
            if (!await _locker.PerformActionWithLockAsync(OdooOrderShipmentRules.LockKey(order.Id), OdooOrderShipmentRules.RecordLockTime,
                    async () => result = await _odooShipmentService.RecordDeliveriesAsync(order, status)))
                return;
        }
        catch (Exception ex)
        {
            result = new OdooShipmentRecordResult();
            result.Errors.Add($"Order {order.CustomOrderNumber}: Odoo's deliveries could not be recorded; they are tried again at the next read: {ex.Message}");
        }

        if (!result.HasAnythingToLog)
            return;

        var ownEvent = logEventId == null;
        var eventId = logEventId ?? (await _odooLog.CreateLogEventAsync("Order status (admin)", SyncEventType.OrderSend)).Id;

        try
        {
            foreach (var message in result.Messages)
                await _odooLog.InformationAsync(message, eventId, entityType: "Order", nopEntityId: order.Id);
            foreach (var warning in result.Warnings)
                await _odooLog.WarningAsync(warning, eventId, entityType: "Order", nopEntityId: order.Id);
            foreach (var error in result.Errors)
                await _odooLog.ErrorAsync(error, eventId, entityType: "Order", nopEntityId: order.Id);
        }
        finally
        {
            if (ownEvent)
                await _odooLog.CompleteLogEventAsync(eventId, totalCreated: result.ShipmentsMade,
                    totalSkipped: result.RecordedWithoutShipment,
                    totalProcessed: result.ShipmentsMade + result.RecordedWithoutShipment + result.Errors.Count);
        }
    }

    /// <summary>
    /// A run's lookups: the Odoo store of each nop store.
    /// </summary>
    protected async Task<SendRun> StartRunAsync(bool scheduled) => new()
    {
        Scheduled = scheduled,
        OdooStoreByNopStore = (await _storeMapService.GetNopStoreIdLookupAsync())
            .ToDictionary(pair => pair.Value, pair => pair.Key)
    };

    /// <summary>
    /// The orders a scheduled run sends, oldest first: placed since the automatic send's start and long enough ago for
    /// their placement to have finished, live, paid or on account. Orders never tried and failed sends that are due
    /// come first; held orders that are due fill what is left, so orders that stay held never crowd new ones out.
    /// </summary>
    protected async Task<IList<int>> GetDueOrderIdsAsync(DateTime nowUtc)
    {
        if (_settings.SendOrdersFromUtc is not DateTime fromUtc)
            return new List<int>();

        var placedBefore = nowUtc - OdooOrderPayloadRules.PlacementSettle;
        var held = (int)OdooOrderSendState.Held;
        var failed = (int)OdooOrderSendState.Failed;
        var paid = (int)PaymentStatus.Paid;
        var cancelled = (int)OrderStatus.Cancelled;
        var onAccount = (_settings.OnAccountPaymentMethods ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var sends = _sendRepository.Table;

        var mayGo = _orderRepository.Table
            .Where(order => !order.Deleted && order.OrderStatusId != cancelled
                && order.CreatedOnUtc >= fromUtc && order.CreatedOnUtc <= placedBefore
                && (order.PaymentStatusId == paid || onAccount.Contains(order.PaymentMethodSystemName)));

        var ids = await mayGo
            .Where(order => !sends.Any(send => send.NopOrderId == order.Id)
                || sends.Any(send => send.NopOrderId == order.Id && send.StateId == failed && send.NextAttemptOnUtc <= nowUtc))
            .OrderBy(order => order.CreatedOnUtc)
            .Select(order => order.Id)
            .Take(ScheduledBatchSize)
            .ToListAsync();

        if (ids.Count < ScheduledBatchSize)
            ids.AddRange(await mayGo
                .Where(order => sends.Any(send => send.NopOrderId == order.Id && send.StateId == held && send.NextAttemptOnUtc <= nowUtc))
                .OrderBy(order => order.CreatedOnUtc)
                .Select(order => order.Id)
                .Take(ScheduledBatchSize - ids.Count)
                .ToListAsync());

        return ids;
    }

    /// <summary>
    /// Sends the given orders. A scheduled run stops starting new ones when its time is up, so it finishes before
    /// nop's task request gives up on it; the orders left go on the next run.
    /// </summary>
    /// <remarks>Private: <see cref="SyncTally"/> is internal to the plugin.</remarks>
    private async Task<OrderSyncResult> SendOrdersAsync(SendRun run, int logEventId, IReadOnlyList<int> orderIds, DateTime? stopAtUtc)
    {
        var tally = new SyncTally();

        foreach (var orderId in (orderIds ?? Array.Empty<int>()).Distinct())
        {
            if (stopAtUtc is DateTime stop && DateTime.UtcNow >= stop)
                break;

            var outcome = SyncOutcome.Skipped;
            try
            {
                var order = await _orderService.GetOrderByIdAsync(orderId);
                if (order == null)
                    await _odooLog.WarningAsync($"Order {orderId} does not exist.", logEventId, entityType: "Order", nopEntityId: orderId);
                else
                    outcome = await SendOrderAsync(run, logEventId, order);
            }
            catch (Exception ex)
            {
                await _odooLog.ErrorAsync($"Order {orderId} could not be sent: {ex.Message}",
                    logEventId, fullMessage: ex.ToString(), entityType: "Order", nopEntityId: orderId);
            }
            finally
            {
                tally.Add(outcome);
            }
        }

        return new OrderSyncResult(tally.Created, tally.Updated, tally.Skipped);
    }

    #endregion

    #region Listing

    /// <summary>
    /// The orders the Orders page lists with these filters: every order not deleted, and a deleted one Odoo took
    /// and has not cancelled (it has to be cancelled there by hand).
    /// </summary>
    protected IQueryable<Order> FilterOrders(int storeId, DateTime? createdFromUtc, DateTime? createdToUtc,
        OdooOrderSyncFilter syncFilter, int paymentStatusId)
    {
        var held = (int)OdooOrderSendState.Held;
        var failed = (int)OdooOrderSendState.Failed;
        var refused = (int)OdooOrderSendState.Refused;
        var sent = (int)OdooOrderSendState.Sent;
        var cancelledInOdoo = (int)OdooOrderProgress.Cancelled;
        var orderCancelled = (int)OrderStatus.Cancelled;

        var sends = _sendRepository.Table;
        var query = _orderRepository.Table.Where(order => !order.Deleted
            || sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent && send.ProgressId != cancelledInOdoo));

        if (storeId > 0)
            query = query.Where(order => order.StoreId == storeId);
        if (createdFromUtc.HasValue)
            query = query.Where(order => order.CreatedOnUtc >= createdFromUtc.Value);
        if (createdToUtc.HasValue)
            query = query.Where(order => order.CreatedOnUtc < createdToUtc.Value);
        if (paymentStatusId > 0)
            query = query.Where(order => order.PaymentStatusId == paymentStatusId);

        // Not sent, sent and needs attention are about live orders; a cancelled or deleted order reads as "to
        // cancel in Odoo", "cancelled in Odoo" or "not sent (cancelled)", and only All lists the last two
        return syncFilter switch
        {
            OdooOrderSyncFilter.NotSent => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && !sends.Any(send => send.NopOrderId == order.Id)),
            OdooOrderSyncFilter.Sent => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent)),
            OdooOrderSyncFilter.NeedsAttention => query.Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && sends.Any(send => send.NopOrderId == order.Id && (send.StateId == held || send.StateId == failed || send.StateId == refused))),
            OdooOrderSyncFilter.ToCancel => query.Where(order => (order.Deleted || order.OrderStatusId == orderCancelled)
                && sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent && send.ProgressId != cancelledInOdoo)),
            _ => query
        };
    }

    #endregion

    #endregion

    #region Methods

    /// <inheritdoc />
    public async Task<IPagedList<Order>> SearchOrdersAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0,
        int pageIndex = 0, int pageSize = int.MaxValue)
    {
        return await FilterOrders(storeId, createdFromUtc, createdToUtc, syncFilter, paymentStatusId)
            .OrderByDescending(order => order.CreatedOnUtc)
            .ToPagedListAsync(pageIndex, pageSize);
    }

    /// <inheritdoc />
    public async Task<IList<int>> GetSendableOrderIdsAsync(int storeId = 0, DateTime? createdFromUtc = null, DateTime? createdToUtc = null,
        OdooOrderSyncFilter syncFilter = OdooOrderSyncFilter.All, int paymentStatusId = 0)
    {
        var sent = (int)OdooOrderSendState.Sent;
        var orderCancelled = (int)OrderStatus.Cancelled;
        var sends = _sendRepository.Table;

        return await FilterOrders(storeId, createdFromUtc, createdToUtc, syncFilter, paymentStatusId)
            .Where(order => !order.Deleted && order.OrderStatusId != orderCancelled
                && !sends.Any(send => send.NopOrderId == order.Id && send.StateId == sent))
            .OrderBy(order => order.CreatedOnUtc)
            .Select(order => order.Id)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<IList<OdooOrderSend>> GetSendsAsync(IList<int> orderIds)
    {
        if (orderIds == null || orderIds.Count == 0)
            return new List<OdooOrderSend>();

        return await _sendRepository.Table.Where(send => orderIds.Contains(send.NopOrderId)).ToListAsync();
    }

    /// <inheritdoc />
    public async Task<OrderSyncResult> SendOrdersAsync(int logEventId, IReadOnlyList<int> orderIds) =>
        await SendOrdersAsync(await StartRunAsync(scheduled: false), logEventId, orderIds, stopAtUtc: null);

    /// <inheritdoc />
    public async Task<string> RefreshStatusAsync(int orderId)
    {
        var send = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == orderId);
        if (send?.State != OdooOrderSendState.Sent)
            return "Odoo has not taken the order, so it has no status to read.";

        return (await ReadStatusAsync(await StartRunAsync(scheduled: false), null, send)).Message;
    }

    /// <inheritdoc />
    public async Task<OdooOrderSend> GetStatusCardAsync(int orderId, bool readIfStale)
    {
        var send = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == orderId);
        if (!readIfStale || send == null
            || string.IsNullOrWhiteSpace(_settings.OdooUrl) || !_apiKeyProtector.CanRead(_settings.ApiKeyProtected)
            || !OdooOrderPayloadRules.IsStatusStale(send.State, send.Progress, send.StatusTriedOnUtc, DateTime.UtcNow))
            return send;

        var order = await _orderService.GetOrderByIdAsync(orderId);
        if (order == null || order.Deleted || order.OrderStatus == OrderStatus.Cancelled)
            return send;

        // Pages opened together make one call: a request that finds the lock taken draws what is kept
        await _locker.PerformActionWithLockAsync($"Odoo.OrderStatus.{orderId}", StatusReadLockTime, async () =>
        {
            var fresh = await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == orderId);
            if (fresh != null && OdooOrderPayloadRules.IsStatusStale(fresh.State, fresh.Progress, fresh.StatusTriedOnUtc, DateTime.UtcNow))
                await ReadStatusAsync(await StartRunAsync(scheduled: false), null, fresh);
        });

        return await _sendRepository.Table.FirstOrDefaultAsync(row => row.NopOrderId == orderId);
    }

    /// <inheritdoc />
    public async Task RunScheduledAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.OdooUrl) || string.IsNullOrWhiteSpace(_settings.ApiKeyProtected))
            return;

        var now = DateTime.UtcNow;
        var sent = (int)OdooOrderSendState.Sent;

        var orderIds = _settings.SendOrdersAutomatically ? await GetDueOrderIdsAsync(now) : new List<int>();
        var dueReads = await _sendRepository.Table
            .Where(send => send.StateId == sent && send.NextStatusReadOnUtc != null && send.NextStatusReadOnUtc <= now)
            .OrderBy(send => send.NextStatusReadOnUtc)
            .Take(ScheduledBatchSize)
            .ToListAsync();

        // A run with nothing to do leaves no trace in the sync log
        if (orderIds.Count == 0 && dueReads.Count == 0)
            return;

        // A key this server cannot read would fail every due order and push back every due read, so they would still
        // be waiting after the key is entered again: say what is held up and touch nothing
        if (!_apiKeyProtector.CanRead(_settings.ApiKeyProtected))
        {
            var failedEvent = await _odooLog.CreateLogEventAsync("Order Send (scheduled)", SyncEventType.OrderSend);
            await _odooLog.ErrorAsync(
                $"{orderIds.Count} order(s) not sent and {dueReads.Count} status read(s) not made: {OdooApiKeyProtector.UnreadableMessage}",
                failedEvent.Id, entityType: "Order");
            await _odooLog.CompleteLogEventAsync(failedEvent.Id);
            return;
        }

        // Finish well before nop's task request gives up: what is left goes on the next run
        var stopAt = now.Add(ScheduledRunBudget);
        var logEvent = await _odooLog.CreateLogEventAsync("Order Send (scheduled)", SyncEventType.OrderSend);
        var run = await StartRunAsync(scheduled: true);
        var sendResult = new OrderSyncResult(0, 0, 0);
        int read = 0, notRead = 0;

        try
        {
            if (orderIds.Count > 0)
                sendResult = await SendOrdersAsync(run, logEvent.Id, orderIds.ToList(), stopAt);

            foreach (var send in dueReads)
            {
                if (DateTime.UtcNow >= stopAt)
                    break;

                var (ok, message, log) = await ReadStatusAsync(run, logEvent.Id, send);
                if (ok)
                    read++;
                else
                {
                    notRead++;
                    if (log)
                        await _odooLog.WarningAsync($"Order {send.NopOrderId}: {message}", logEvent.Id, entityType: "Order", nopEntityId: send.NopOrderId);
                }
            }
        }
        finally
        {
            await _odooLog.CompleteLogEventAsync(logEvent.Id, sendResult.Created, sendResult.Updated + read,
                sendResult.Skipped + notRead, sendResult.Processed + read + notRead);
        }
    }

    /// <inheritdoc />
    public async Task MarkShipmentsDeliveredAsync()
    {
        OdooShipmentRecordResult result;
        var days = OdooOrderShipmentRules.DeliveredAfterDays(_settings);

        try
        {
            var now = DateTime.UtcNow;
            result = await _odooShipmentService.MarkDueShipmentsDeliveredAsync(now, days, ScheduledBatchSize, now.Add(DeliveredRunBudget));
        }
        catch (Exception ex)
        {
            result = new OdooShipmentRecordResult();
            result.Errors.Add($"The shipments due to be marked delivered could not be read; they are tried again at the next run: {ex.Message}");
        }

        // A run with nothing to do leaves no trace in the sync log
        if (!result.HasAnythingToLog)
            return;

        var logEvent = await _odooLog.CreateLogEventAsync("Shipments delivered (scheduled)", SyncEventType.OrderSend);
        try
        {
            foreach (var message in result.Messages)
                await _odooLog.InformationAsync(message, logEvent.Id, entityType: "Shipment");
            foreach (var warning in result.Warnings)
                await _odooLog.WarningAsync(warning, logEvent.Id, entityType: "Shipment");
            foreach (var error in result.Errors)
                await _odooLog.ErrorAsync(error, logEvent.Id, entityType: "Shipment");
        }
        finally
        {
            await _odooLog.CompleteLogEventAsync(logEvent.Id, totalUpdated: result.ShipmentsDelivered,
                totalProcessed: result.ShipmentsDelivered + result.Errors.Count);
        }
    }

    #endregion
}
