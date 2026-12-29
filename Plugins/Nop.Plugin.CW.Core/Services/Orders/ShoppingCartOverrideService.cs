using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Orders.Views;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Plugin.CW.Core.Services.Subsidies;
using Nop.Services.Attributes;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Security;
using Nop.Services.Seo;
using Nop.Services.Shipping;
using Nop.Services.Shipping.Date;
using Nop.Services.Stores;
using System.Net;

namespace Nop.Plugin.CW.Core.Services.Orders;

public class ShoppingCartOverrideService : ShoppingCartService, IShoppingCartOverrideService
{
    #region Fields

    protected readonly ISettingService _settingService;
    protected readonly IPackNameService _packNameService;
    protected readonly IRepository<GenericAttribute> _genericAttributeRepository;
    protected readonly IPackNameContext _packNameContext;
    protected readonly IRepository<PackNameCartItem> _packNameCartItemRepository;
    protected readonly IBranchService _branchService;
    protected readonly IRepository<PackNameShoppingCartItem> _packNameShoppingCartItemRepository;
    protected readonly IPackNameShippingAssignmentService _shippingAssignmentService;
    protected readonly ISubsidyCreditService _subsidyCreditService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IRepository<ReturnRequestItem> _returnRequestItemRepository;
    protected readonly IRepository<ReturnRequest> _returnRequestRepository;
    protected readonly ISubsidyOrderingService _subsidyOrderingService;
    protected readonly Lazy<ISubsidyAllocationService> _subsidyAllocationService;
    protected readonly Lazy<IExchangeService> _exchangeService;
    protected readonly IOrderPONumberService _orderPONumberService;
    protected readonly IBranchDeliveryService _branchDeliveryService;
    protected readonly IOrderableCombinationService _orderableCombinationService;

    #endregion

    #region Ctor

    public ShoppingCartOverrideService(CatalogSettings catalogSettings,
    IAclService aclService,
    IAttributeParser<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeParser,
    IAttributeService<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeService,
    ICurrencyService currencyService,
    ICustomerService customerService,
    IDateRangeService dateRangeService,
    IDateTimeHelper dateTimeHelper,
    IEventPublisher eventPublisher,
    IGenericAttributeService genericAttributeService,
    IGiftCardService giftCardService,
    IHttpContextAccessor httpContextAccessor,
    ILocalizationService localizationService,
    IPermissionService permissionService,
    IPriceCalculationService priceCalculationService,
    IPriceFormatter priceFormatter,
    IProductAttributeParser productAttributeParser,
    IProductAttributeService productAttributeService,
    IProductService productService,
    IRepository<ShoppingCartItem> sciRepository,
    IShippingService shippingService,
    IShortTermCacheManager shortTermCacheManager,
    IStaticCacheManager staticCacheManager,
    IStoreContext storeContext,
    IStoreService storeService,
    IStoreMappingService storeMappingService,
    IUrlRecordService urlRecordService,
    IWorkContext workContext,
    LinkGenerator linkGenerator,
    OrderSettings orderSettings,
    ShoppingCartSettings shoppingCartSettings,
    ISettingService settingService,
    IPackNameService packNameService,
    IRepository<GenericAttribute> genericAttributeRepository,
    IPackNameContext packNameContext,
    IRepository<PackNameCartItem> packNameCartItemRepository,
    IBranchService branchService,
    IRepository<PackNameShoppingCartItem> packShoppingCartItemRepository,
    IPackNameShippingAssignmentService shippingAssignmentService,
    ISubsidyCreditService subsidyCreditService,
    ICWFeatureService cwFeatureService,
    IRepository<ReturnRequestItem> returnRequestItemRepository,
    IRepository<ReturnRequest> returnRequestRepository,
    ISubsidyOrderingService subsidyOrderingService,
    Lazy<ISubsidyAllocationService> subsidyAllocationService,
    Lazy<IExchangeService> exchangeService,
    IOrderPONumberService orderPONumberService,
    IBranchDeliveryService branchDeliveryService,
    IOrderableCombinationService orderableCombinationService) : base(catalogSettings,
        aclService,
        checkoutAttributeParser,
        checkoutAttributeService,
        currencyService,
        customerService,
        dateRangeService,
        dateTimeHelper,
        eventPublisher,
        genericAttributeService,
        giftCardService,
        httpContextAccessor,
        localizationService,
        permissionService,
        priceCalculationService,
        priceFormatter,
        productAttributeParser,
        productAttributeService,
        productService,
        sciRepository,
        shippingService,
        shortTermCacheManager,
        staticCacheManager,
        storeContext,
        storeService,
        storeMappingService,
        urlRecordService,
        workContext,
        linkGenerator,
        orderSettings,
        shoppingCartSettings)
    {
        _settingService = settingService;
        _packNameService = packNameService;
        _genericAttributeRepository = genericAttributeRepository;
        _packNameContext = packNameContext;
        _packNameCartItemRepository = packNameCartItemRepository;
        _branchService = branchService;
        _packNameShoppingCartItemRepository = packShoppingCartItemRepository;
        _shippingAssignmentService = shippingAssignmentService;
        _subsidyCreditService = subsidyCreditService;
        _cwFeatureService = cwFeatureService;
        _returnRequestItemRepository = returnRequestItemRepository;
        _returnRequestRepository = returnRequestRepository;
        _subsidyOrderingService = subsidyOrderingService;
        _subsidyAllocationService = subsidyAllocationService;
        _exchangeService = exchangeService;
        _orderPONumberService = orderPONumberService;
        _branchDeliveryService = branchDeliveryService;
        _orderableCombinationService = orderableCombinationService;
    }

    #endregion

    #region Utilities

    protected async Task ClearSelectedShippingAddressesByStoreId(int storeId)
    {
        // Get all the customers associated with the store, only those can have addresses to clear
        var customers = await _packNameService.GetCustomersFromStoreIdAsync(storeId);

        foreach (var customer in customers)
        {
            var packNameIdsInCart = await GetPackNameIdsInShoppingCartAsync(customer.Id);
            var assignments = await _shippingAssignmentService.LoadAsync(customer, storeId);

            if (assignments.IsEmpty)
                continue;

            var packNamesToRemove = assignments.All.Keys
                .Where(id => !packNameIdsInCart.Contains(id))
                .ToList();

            if (!packNamesToRemove.Any())
                continue;

            foreach (var packNameId in packNamesToRemove)
                assignments.ClearPackName(packNameId);

            await _shippingAssignmentService.SaveAsync(customer, storeId, assignments);
        }
    }

    protected async Task<List<int>> GetPackNameIdsInShoppingCartAsync(int customerId)
    {
        var query = from pnci in _packNameCartItemRepository.Table
                    join sci in _sciRepository.Table on pnci.ShoppingCartItemId equals sci.Id
                    where sci.CustomerId == customerId && sci.ShoppingCartTypeId == (int)ShoppingCartType.ShoppingCart
                    select pnci.PackNameId;

        return await query.Distinct().ToListAsync();
    }

    protected async Task<IList<GenericAttribute>> GetGenericAttributesForEntityStartsWithAsync(int entityId, string keyGroup, string keyPrefix)
    {
        var query = from ga in _genericAttributeRepository.Table
                    where ga.EntityId == entityId &&
                          ga.KeyGroup == keyGroup &&
                          ga.Key.StartsWith(keyPrefix)
                    select ga;

        return await query.ToListAsync();
    }

    /// <summary>
    /// The quantity a cart item may not go below, or null when it is not part of an approved return.
    /// </summary>
    /// <remarks>
    /// A returned item is the cart-side half of an approved exchange: it has a floor but no ceiling. It may
    /// be increased — buying more of the same product is ordinary shopping, and mixed carts are expressly
    /// allowed — but never reduced, because the return was approved for an exact
    /// quantity and its fee was priced over that.
    /// <para>
    /// This lives in the service because there are two carts. CW's packname cart guards itself in
    /// PackNameCheckoutController, but nop's own ShoppingCartController.UpdateCart calls straight through
    /// to here, and its view draws both the remove control and the quantity box for a returned item —
    /// nop's model carries DisableRemoval and no nop view reads it.
    /// </para>
    /// </remarks>
    protected virtual async Task<int?> GetReturnedCartItemFloorAsync(int shoppingCartItemId)
    {
        if (shoppingCartItemId <= 0)
            return null;

        var query = from returnedItem in _returnRequestItemRepository.Table
                    join request in _returnRequestRepository.Table on returnedItem.ReturnRequestId equals request.Id
                    where returnedItem.ShoppingCartItemId == shoppingCartItemId
                    select request.Quantity;

        var quantities = await query.ToListAsync();

        //Null means "not a returned item" and zero means "a returned item whose floor we could not read".
        //They are not the same and must not collapse: the second has to fail closed.
        return quantities.Count == 0 ? null : quantities.Sum();
    }

    /// <summary>
    /// The packname a saved cart line belongs to, whose catalogue window the line is validated in.
    /// </summary>
    /// <remarks>
    /// A cart holds lines for several packnames, and each is validated again on the cart page and when the
    /// order is placed - in admin too, for an exchange. Its product has to be checked against what ITS packname
    /// may see, not the one selected right now (see PackNameCatalogScope). A line not yet saved is being added
    /// for a packname, and AddToCartAsync opens that packname's window itself.
    /// <para>
    /// The id alone is not proof of a cart row: nop validates detached items too, and an order being edited
    /// in admin is restored as items carrying the ORDER ITEM ids, which can equal some other customer's cart
    /// row. So the row must also be this customer's and hold this product.
    /// </para>
    /// </remarks>
    /// <param name="customer">Customer the line is validated for</param>
    /// <param name="product">Product on the line</param>
    /// <param name="shoppingCartItemId">Shopping cart item identifier; 0 for a line not yet saved</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the packname; null when the line has none
    /// </returns>
    protected virtual async Task<PackName> GetCartLinePackNameAsync(Customer customer, Product product, int shoppingCartItemId, int storeId)
    {
        if (customer == null || product == null || shoppingCartItemId <= 0)
            return null;

        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId))
            return null;

        //The packnames of the whole cart are read once per request: this runs for every line, several times
        //over, each time nop validates the cart. Adding a packname line drops the map.
        var cartLinePackNames = await _shortTermCacheManager.GetAsync(async () =>
            (await (from pnci in _packNameCartItemRepository.Table
                    join sci in _sciRepository.Table on pnci.ShoppingCartItemId equals sci.Id
                    where sci.CustomerId == customer.Id
                    select new { sci.Id, sci.ProductId, pnci.PackNameId })
                .ToListAsync())
            .ToDictionary(line => line.Id, line => (line.ProductId, line.PackNameId)),
            OrderServicesDefaults.CartLinePackNamesCacheKey, customer.Id);

        if (!cartLinePackNames.TryGetValue(shoppingCartItemId, out var line) || line.ProductId != product.Id)
            return null;

        return line.PackNameId > 0 ? await _packNameService.GetPackNameByIdAsync(line.PackNameId) : null;
    }

    /// <summary>
    /// The exchange type when the line being validated is an exchange replacement, or null for a purchase.
    /// </summary>
    /// <remarks>
    /// A replacement is judged differently in the line's catalogue window: the same product is always allowed,
    /// another one only if allocated, and a closed ordering period never blocks it - or a replacement approved after
    /// the period closed could never be checked out.
    /// </remarks>
    /// <param name="customerId">Identifier of the customer whose cart holds the line</param>
    /// <param name="shoppingCartItemId">Shopping cart item identifier; 0 for a line not yet saved</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the exchange type; null when the line is not a replacement
    /// </returns>
    protected virtual async Task<ExchangeType?> GetCartLineReplacementAsync(int customerId, int shoppingCartItemId)
    {
        if (ExchangeReplacementScope.IsActive)
            return ExchangeReplacementScope.Current.ExchangeType;

        //not gated by the Exchanges switch: a replacement already in a cart is work in progress and is checked out
        //whatever the switch says
        if (shoppingCartItemId <= 0)
            return null;

        var cartReturnRequestItems = await _exchangeService.Value.GetCartReturnRequestItemsAsync(customerId);

        return cartReturnRequestItems.TryGetValue(shoppingCartItemId, out var returnRequestItem) ? returnRequestItem.ExchangeType : null;
    }

    /// <summary>
    /// Whether the row being validated is an exchange replacement — either one being written right now, or
    /// one already sitting in the cart with its link recorded.
    /// </summary>
    /// <remarks>
    /// Ordered so ordinary shopping pays almost nothing: the scope is a field read and the id test rules out
    /// every not-yet-saved row. Only a saved row reaches the cart's return request items, which are read once per
    /// request. Not gated by the Exchanges switch: a replacement already in a cart is work in progress.
    /// </remarks>
    protected virtual async Task<bool> IsExchangeReplacementAsync(int customerId, int shoppingCartItemId)
    {
        if (ExchangeReplacementScope.IsActive)
            return true;

        if (shoppingCartItemId <= 0)
            return false;

        return (await _exchangeService.Value.GetCartReturnRequestItemsAsync(customerId)).ContainsKey(shoppingCartItemId);
    }

    /// <summary>
    /// Ids of the customer's cart lines that belong to a packname which cannot be ordered right now.
    /// </summary>
    /// <remarks>
    /// The packname cart view defines an orderable line: it leaves out lines whose packname, list, branch or
    /// store is deleted, and lines whose packname cannot order. So a line mapped to a packname but missing
    /// from the view is hidden. Unmapped lines are nop's own and stay. Exchange replacement lines are never
    /// hidden: the exchange has to be able to find its line whatever the packname's period.
    /// </remarks>
    protected virtual async Task<IList<int>> GetHiddenPackNameCartItemIdsAsync(Customer customer)
    {
        return await _shortTermCacheManager.GetAsync(async () =>
        {
            var query = from pnci in _packNameCartItemRepository.Table
                        join sci in _sciRepository.Table on pnci.ShoppingCartItemId equals sci.Id
                        where sci.CustomerId == customer.Id
                              && sci.ShoppingCartTypeId == (int)ShoppingCartType.ShoppingCart
                              && !_packNameShoppingCartItemRepository.Table.Any(view => view.Id == sci.Id)
                              && !_returnRequestItemRepository.Table.Any(item => item.ShoppingCartItemId == sci.Id)
                        select sci.Id;

            return await query.ToListAsync();
        }, OrderServicesDefaults.HiddenPackNameCartItemIdsCacheKey, customer);
    }

    /// <summary>
    /// The units of a product a packname's cart may still take under its allocated-quantity cap, or null when
    /// no cap applies.
    /// </summary>
    /// <remarks>
    /// What the rest of the cart already takes from the product's groups is read from the subsidy allocation
    /// of the packname's cart — the same allocation the subsidy bar and order placement use — so a product
    /// that sits in several groups is counted where the allocation actually places it. It runs without a
    /// money budget, because the cap counts units, and it runs only when the rule says a cap applies at all.
    /// </remarks>
    /// <param name="customer">Customer</param>
    /// <param name="packNameId">Packname identifier</param>
    /// <param name="productId">Product identifier</param>
    /// <param name="storeId">Store identifier</param>
    /// <param name="excludedShoppingCartItemId">A line left out of the cart because its quantity is being replaced; 0 for none</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the units left, or null when no cap applies</returns>
    protected virtual async Task<int?> GetSubsidyQuantityLeftAsync(Customer customer, int packNameId, int productId, int storeId, int excludedShoppingCartItemId = 0)
    {
        //The cart's warnings ask this once per line: the credit of every packname in the cart is read together the
        //first time, so the lines after it are answered from what this request has read.
        var cartPackNameIds = (await GetPackNameShoppingCartItemsAsync(customer, 0, storeId))
            .Select(item => item.PackNameId)
            .Append(packNameId)
            .Distinct()
            .ToList();

        await _subsidyCreditService.LoadPackNameCreditsAsync(cartPackNameIds);

        var packNameCredit = await _subsidyCreditService.GetPackNameSubsidyCreditAsync(packNameId);

        //Asked first with nothing in the cart: when no cap applies there is no allocation to run.
        if (SubsidyQuantityCapHelper.GetQuantityLeft(packNameCredit, productId, new Dictionary<(int, int), int>()) == null)
            return null;

        var packNameCart = (await GetPackNameShoppingCartItemsAsync(customer, packNameId, storeId))
            .Where(item => item.Id != excludedShoppingCartItemId)
            .ToList();

        var allocation = await _subsidyAllocationService.Value.AllocateAsync(new SubsidyAllocationRequest
        {
            Customer = customer,
            StoreId = storeId,
            Cart = packNameCart,
        });

        var cartUnits = allocation.Items
            .Where(item => item.ProductGroupId.HasValue)
            .GroupBy(item => (item.SubsidyId, item.ProductGroupId.Value))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity + item.QuantityTopup));

        return SubsidyQuantityCapHelper.GetQuantityLeft(packNameCredit, productId, cartUnits);
    }

    /// <summary>
    /// Takes out nop's messages about an empty order PO number when the customer may leave it for the approver: that it
    /// is required, and that it is too short. A number that was typed is checked as nop checks it.
    /// </summary>
    /// <param name="warnings">The cart's warnings</param>
    /// <param name="customerId">The customer the cart belongs to</param>
    /// <param name="checkoutAttributesXml">The checkout attributes checked</param>
    protected virtual async Task RemoveOrderPONumberWarningsAsync(IList<string> warnings, int customerId, string checkoutAttributesXml)
    {
        var storeId = (await _storeContext.GetCurrentStoreAsync()).Id;
        var attribute = await _orderPONumberService.GetAttributeAsync(storeId);

        if (attribute == null
            || _checkoutAttributeParser.ParseValues(checkoutAttributesXml, attribute.Id).Any(value => !string.IsNullOrWhiteSpace(value))
            || !await _orderPONumberService.CanLeaveForApproverAsync(customerId, storeId))
        {
            return;
        }

        var name = await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name);

        //the messages are written as nop writes them; one copy is taken out, so the same message of another attribute stays
        if (attribute.IsRequired)
        {
            var textPrompt = await _localizationService.GetLocalizedAsync(attribute, entity => entity.TextPrompt);

            warnings.Remove(!string.IsNullOrEmpty(textPrompt)
                ? textPrompt
                : string.Format(await _localizationService.GetResourceAsync("ShoppingCart.SelectAttribute"), name));
        }

        if (attribute.ValidationMinLength > 0)
            warnings.Remove(string.Format(await _localizationService.GetResourceAsync("ShoppingCart.TextboxMinimumLength"), name, attribute.ValidationMinLength.Value));
    }

    /// <summary>
    /// Whether a cart is made of saved cart lines. nop checks one other cart: the one it rebuilds in memory from a placed
    /// order's lines when an admin edits the order. Its lines carry the ids of order lines and no creation date
    /// </summary>
    /// <param name="cart">The cart's lines</param>
    /// <returns>True when every line was read from a cart</returns>
    protected static bool IsSavedCart(IList<ShoppingCartItem> cart) => cart.All(item => item.CreatedOnUtc != default);

    /// <summary>
    /// Whether a cart holds approved exchange replacements and nothing else. A replacement line can be raised above what
    /// was returned, or share its row with the same product bought; what is above the returned quantity is a purchase
    /// </summary>
    /// <param name="cart">The cart's lines</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when every line is a replacement within the returned quantity
    /// </returns>
    protected virtual async Task<bool> HasOnlyExchangeReplacementsAsync(IList<ShoppingCartItem> cart)
    {
        foreach (var item in cart)
        {
            if (await GetReturnedCartItemFloorAsync(item.Id) is not int returnedQuantity || item.Quantity > returnedQuantity)
                return false;
        }

        return true;
    }

    #endregion

    #region Overrides

    /// <summary>
    /// nop's unit price, plus the price of the options the line's combination is not made of
    /// </summary>
    /// <remarks>
    /// When the line's combination has its own price (a variant priced from Odoo), nop takes that price and ignores
    /// every option's price adjustment. That is right for the options the combination is made of, whose price it is,
    /// but a checkbox that no combination is made of (an "add a name" checkbox, which the combination is found without:
    /// ProductAttributeParserOverride) would then cost nothing. Its price adjustment is added to the combination's
    /// price; a percentage adjustment is a percentage of the combination's price. The amount added takes no discount:
    /// nop works out a combination price's discounts on that price alone.
    /// </remarks>
    /// <param name="product">Product</param>
    /// <param name="customer">Customer</param>
    /// <param name="store">Store</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="attributesXml">Product attributes (XML format)</param>
    /// <param name="customerEnteredPrice">Customer entered price (if specified)</param>
    /// <param name="rentalStartDate">Rental start date (null for not rental products)</param>
    /// <param name="rentalEndDate">Rental end date (null for not rental products)</param>
    /// <param name="includeDiscounts">A value indicating whether include discounts or not for price computation</param>
    /// <returns>A task that represents the asynchronous operation; the task result is the unit price (one item), the
    /// applied discount amount and the applied discounts</returns>
    public override async Task<(decimal unitPrice, decimal discountAmount, List<Discount> appliedDiscounts)> GetUnitPriceAsync(Product product,
        Customer customer,
        Store store,
        ShoppingCartType shoppingCartType,
        int quantity,
        string attributesXml,
        decimal customerEnteredPrice,
        DateTime? rentalStartDate, DateTime? rentalEndDate,
        bool includeDiscounts)
    {
        var (unitPrice, discountAmount, appliedDiscounts) = await base.GetUnitPriceAsync(product, customer, store, shoppingCartType,
            quantity, attributesXml, customerEnteredPrice, rentalStartDate, rentalEndDate, includeDiscounts);

        if (string.IsNullOrEmpty(attributesXml))
            return (unitPrice, discountAmount, appliedDiscounts);

        // Only a ticked checkbox can be outside the line's combination (ProductAttributeParserOverride)
        if (!(await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml))
                .Any(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes))
            return (unitPrice, discountAmount, appliedDiscounts);

        var combination = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
        if (combination?.OverriddenPrice is not decimal combinationPrice)
            return (unitPrice, discountAmount, appliedDiscounts);

        var combinationMappingIds = (await _productAttributeParser.ParseProductAttributeMappingsAsync(combination.AttributesXml))
            .Select(mapping => mapping.Id)
            .ToHashSet();

        var adjustment = decimal.Zero;
        foreach (var value in await _productAttributeParser.ParseProductAttributeValuesAsync(attributesXml))
            if (!combinationMappingIds.Contains(value.ProductAttributeMappingId))
                adjustment += await _priceCalculationService.GetProductAttributeValuePriceAdjustmentAsync(product, value, customer, store,
                    combinationPrice, quantity);

        if (adjustment == decimal.Zero)
            return (unitPrice, discountAmount, appliedDiscounts);

        unitPrice += adjustment;
        if (_shoppingCartSettings.RoundPricesDuringCalculation)
            unitPrice = await _priceCalculationService.RoundPriceAsync(unitPrice);

        return (unitPrice, discountAmount, appliedDiscounts);
    }

    /// <summary>
    /// The customer's cart as every screen should see it: nop's cart without the lines of packnames that
    /// cannot be ordered right now.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One definition of the cart. The header count, the flyout, the payment-method refreshes, nop's own
    /// validation at placement and every other nop caller read this method, while the packname checkout
    /// reads the packname cart view. Hiding here exactly the lines the view leaves out makes them agree.
    /// </para>
    /// <para>
    /// The rows returned are real ShoppingCartItem entities, never view rows, because nop updates and
    /// deletes what this method returns. A hidden line can still be removed: nop's update and delete load
    /// the row by id.
    /// </para>
    /// <para>
    /// nop's single-type overload forwards here, so every caller passes through this one. A null type list
    /// asks for every type (the cart, the wishlist and the stash); only shopping-cart lines are ever mapped
    /// to a packname, so a list without the shopping cart has nothing to hide. nop's vendor carts re-type lines
    /// between the cart and the stash through here too, so a hidden line is never re-typed; CW runs without
    /// vendor carts.
    /// </para>
    /// </remarks>
    public override async Task<IList<ShoppingCartItem>> GetShoppingCartAsync(Customer customer, List<int> shoppingCartTypes = null,
        int storeId = 0, int? productId = null, DateTime? createdFromUtc = null, DateTime? createdToUtc = null, int? customWishlistId = null)
    {
        var cart = await base.GetShoppingCartAsync(customer, shoppingCartTypes, storeId, productId, createdFromUtc, createdToUtc, customWishlistId);

        //Only shopping-cart lines are mapped to a packname, and an empty cart has nothing to hide.
        if (shoppingCartTypes?.Contains((int)ShoppingCartType.ShoppingCart) == false || cart.Count == 0)
            return cart;

        //With packnames switched off for the store every line is an ordinary nop line, checked out by nop, so
        //nothing packname-related may hide one.
        if (!await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId > 0 ? storeId : null))
            return cart;

        var hiddenIds = await GetHiddenPackNameCartItemIdsAsync(customer);

        if (hiddenIds.Count == 0)
            return cart;

        return cart.Where(item => !hiddenIds.Contains(item.Id)).ToList();
    }

    /// <summary>
    /// nop's reset; when it clears the checkout attributes, what was filled in for the order's PO number is forgotten
    /// with them, so the next cart is filled in again
    /// </summary>
    public override async Task ResetCheckoutDataAsync(Customer customer, int storeId,
        bool clearCouponCodes = false, bool clearCheckoutAttributes = false,
        bool clearRewardPoints = true, bool clearShippingMethod = true,
        bool clearPaymentMethod = true)
    {
        await base.ResetCheckoutDataAsync(customer, storeId, clearCouponCodes, clearCheckoutAttributes,
            clearRewardPoints, clearShippingMethod, clearPaymentMethod);

        if (clearCheckoutAttributes)
            await _orderPONumberService.ForgetPrefillAsync(customer, storeId);
    }

    /// <summary>
    /// nop's move of a visitor's cart at sign-in. It replaces the customer's checkout attributes with the visitor's, so
    /// what was filled in for the order's PO number is forgotten with them
    /// </summary>
    public override async Task MigrateShoppingCartAsync(Customer fromCustomer, Customer toCustomer, bool includeCouponCodes)
    {
        await base.MigrateShoppingCartAsync(fromCustomer, toCustomer, includeCouponCodes);

        if (fromCustomer.Id != toCustomer.Id)
            await _orderPONumberService.ForgetPrefillAsync(toCustomer, (await _storeContext.GetCurrentStoreAsync()).Id);
    }

    /// <summary>
    /// nop's whole-cart checks, with the line limit counted per packname, without asking for an order PO number the
    /// customer may leave for the approver, and with the reason a cart cannot be delivered to the customer's branch.
    /// </summary>
    /// <remarks>
    /// A packname cart is ordered as one basket per packname, and AddToCartAsync already applies
    /// MaximumShoppingCartItems to each packname's lines. nop counts the whole cart here, so a cart the add
    /// had accepted could not be checked out. Only that one message is re-asked; every other check is nop's.
    /// Lines with no packname count as a basket of their own; a cart with no packname lines keeps nop's rule.
    /// </remarks>
    public override async Task<IList<string>> GetShoppingCartWarningsAsync(IList<ShoppingCartItem> shoppingCart,
        string checkoutAttributesXml, bool validateCheckoutAttributes)
    {
        var warnings = await base.GetShoppingCartWarningsAsync(shoppingCart, checkoutAttributesXml, validateCheckoutAttributes);

        if (validateCheckoutAttributes && warnings.Count > 0 && shoppingCart.Count > 0)
            await RemoveOrderPONumberWarningsAsync(warnings, shoppingCart[0].CustomerId, checkoutAttributesXml);

        if (await GetBranchDeliveryWarningAsync(shoppingCart) is string branchDeliveryWarning)
            warnings.Add(branchDeliveryWarning);

        if (shoppingCart.Count <= _shoppingCartSettings.MaximumShoppingCartItems)
            return warnings;

        var itemIds = shoppingCart.Select(item => item.Id).Where(id => id > 0).ToList();

        var packNameIdByItemId = await _packNameCartItemRepository.Table
            .Where(pnci => itemIds.Contains(pnci.ShoppingCartItemId))
            .ToDictionaryAsync(pnci => pnci.ShoppingCartItemId, pnci => pnci.PackNameId);

        if (packNameIdByItemId.Count == 0)
            return warnings;

        var largestBasket = shoppingCart
            .GroupBy(item => packNameIdByItemId.TryGetValue(item.Id, out var packNameId) ? packNameId : 0)
            .Max(basket => basket.Count());

        if (largestBasket <= _shoppingCartSettings.MaximumShoppingCartItems)
        {
            var wholeCartMessage = string.Format(await _localizationService.GetResourceAsync("ShoppingCart.MaximumShoppingCartItems"),
                _shoppingCartSettings.MaximumShoppingCartItems);

            warnings.Remove(wholeCartMessage);
        }

        return warnings;
    }

    /// <summary>
    /// Add a product to shopping cart
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="product">Product</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="storeId">Store identifier</param>
    /// <param name="attributesXml">Attributes in XML format</param>
    /// <param name="customerEnteredPrice">The price enter by a customer</param>
    /// <param name="rentalStartDate">Rental start date</param>
    /// <param name="rentalEndDate">Rental end date</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="addRequiredProducts">Whether to add required products</param>
    /// <param name="wishlistId">Wishlist identifier; pass null if it's default wishlist</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the warnings
    /// </returns>
    public override async Task<IList<string>> AddToCartAsync(Customer customer, Product product,
        ShoppingCartType shoppingCartType, int storeId, string attributesXml = null,
        decimal customerEnteredPrice = decimal.Zero,
        DateTime? rentalStartDate = null, DateTime? rentalEndDate = null,
        int quantity = 1, bool addRequiredProducts = true, int? wishlistId = null)
    {
        ArgumentNullException.ThrowIfNull(customer);

        ArgumentNullException.ThrowIfNull(product);

        var currentPackName = await _packNameContext.GetCurrentPackNameAsync(customer);

        if (shoppingCartType != ShoppingCartType.ShoppingCart || currentPackName == null || currentPackName.Id == 0)
            return await base.AddToCartAsync(customer, product, shoppingCartType, storeId, attributesXml, customerEnteredPrice, rentalStartDate, rentalEndDate, quantity, addRequiredProducts, wishlistId);

        return await AddToCartAsync(customer, product, shoppingCartType, storeId, packNameId: currentPackName.Id, attributesXml, customerEnteredPrice, rentalStartDate, rentalEndDate, quantity, addRequiredProducts, wishlistId);
    }

    /// <summary>
    /// Standard warnings, with the catalogue's selling quantities not applied to an exchange replacement.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A minimum order quantity, a maximum, or a fixed set such as 2, 4, 6 govern what a customer may buy.
    /// A replacement is not a purchase — the customer already owns the item and may be swapping one of a
    /// pack of two — so those three checks have to stand aside.
    /// </para>
    /// <para>
    /// The exemption belongs to the ROW, not to the moment it was written. Exempting only while the
    /// approval runs lets the authorisation succeed and then strands the customer: nop revalidates every
    /// line when the order is placed (OrderProcessingService.PrepareAndValidateShoppingCartAndCheckoutAttributesAsync, and
    /// the packname placement's own copy of it) and throws on the same rule, with the returned goods already
    /// gone. So the scope covers creation, when there is no row id yet, and the recorded link covers every
    /// moment after.
    /// </para>
    /// <para>
    /// Every other check still runs, and runs at a quantity that is never LOWER than the real one. That
    /// matters more than it looks: nop skips its out-of-stock validation entirely once a min/max warning
    /// has fired, so simply deleting the three messages afterwards would let a replacement through with no
    /// stock check at all. Validating at the rule-satisfying quantity instead keeps stock, call-for-price,
    /// rental and the rest honest, and can only ever be stricter than the row being written.
    /// </para>
    /// The row itself keeps the REAL quantity — this changes what is validated, never what is stored.
    /// </remarks>
    protected override async Task<IList<string>> GetStandardWarningsAsync(Customer customer, ShoppingCartType shoppingCartType, Product product,
        string attributesXml, decimal customerEnteredPrice, int quantity, int shoppingCartItemId, int storeId)
    {
        //A saved line is checked against what its own packname may see.
        //Opened here, in the method whose callees must see it - not inside an awaited helper: what an async
        //method sets on an AsyncLocal is undone when it returns.
        var linePackName = await GetCartLinePackNameAsync(customer, product, shoppingCartItemId, storeId);
        var lineReplacement = linePackName == null ? null : await GetCartLineReplacementAsync(customer.Id, shoppingCartItemId);
        using var catalogScope = linePackName == null ? null : PackNameCatalogScope.Begin(linePackName, lineReplacement);

        if (product == null || quantity <= 0 || customer == null || !await IsExchangeReplacementAsync(customer.Id, shoppingCartItemId))
            return await base.GetStandardWarningsAsync(customer, shoppingCartType, product, attributesXml,
                customerEnteredPrice, quantity, shoppingCartItemId, storeId);

        var effectiveQuantity = quantity;

        //Lift to the minimum, then snap up to the nearest allowed value at or above it. Snapping UP rather
        //than to the nearest keeps the guarantee that nothing is validated more leniently than it is added.
        if (effectiveQuantity < product.OrderMinimumQuantity)
            effectiveQuantity = product.OrderMinimumQuantity;

        var allowedQuantities = _productService.ParseAllowedQuantities(product);

        if (allowedQuantities.Length > 0 && !allowedQuantities.Contains(effectiveQuantity))
        {
            var snapped = allowedQuantities.Where(allowed => allowed >= effectiveQuantity)
                .DefaultIfEmpty(allowedQuantities.Max())
                .Min();

            effectiveQuantity = snapped;
        }

        //A maximum below the replacement quantity would still warn, and should: it is the one quantity rule
        //that cannot be satisfied by asking for more.
        if (effectiveQuantity > product.OrderMaximumQuantity)
            effectiveQuantity = product.OrderMaximumQuantity;

        return await base.GetStandardWarningsAsync(customer, shoppingCartType, product, attributesXml,
            customerEnteredPrice, effectiveQuantity, shoppingCartItemId, storeId);
    }

    /// <summary>
    /// The warnings about a line's options, one more when they are complete and that choice cannot be ordered
    /// </summary>
    /// <remarks>
    /// Checked here and not with the stock, because only here is it known that no option is missing: a customer who chose
    /// no size yet is asked for the size and nothing else. nop asks without the options that make no combination when an
    /// administrator creates a combination, which is no order. An approved replacement in the cart stays valid: its line
    /// cannot be removed, so refusing it later would leave the customer with a cart that cannot be ordered. Units added to that
    /// line are not the replacement, and one that is being approved now can still be refused.
    /// </remarks>
    /// <param name="customer">Customer</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="product">Product</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="attributesXml">Attributes in XML format</param>
    /// <param name="ignoreNonCombinableAttributes">Whether non-combinable attributes are ignored</param>
    /// <param name="ignoreConditionMet">Whether the attributes' conditions are ignored</param>
    /// <param name="ignoreBundledProducts">Whether bundled products are ignored</param>
    /// <param name="shoppingCartItemId">Shopping cart item identifier; 0 for a new line</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the warnings
    /// </returns>
    public override async Task<IList<string>> GetShoppingCartItemAttributeWarningsAsync(Customer customer,
        ShoppingCartType shoppingCartType,
        Product product,
        int quantity = 1,
        string attributesXml = "",
        bool ignoreNonCombinableAttributes = false,
        bool ignoreConditionMet = false,
        bool ignoreBundledProducts = false,
        int shoppingCartItemId = 0)
    {
        var warnings = await base.GetShoppingCartItemAttributeWarningsAsync(customer, shoppingCartType, product, quantity, attributesXml,
            ignoreNonCombinableAttributes, ignoreConditionMet, ignoreBundledProducts, shoppingCartItemId);

        if (warnings.Any() || ignoreNonCombinableAttributes || shoppingCartType != ShoppingCartType.ShoppingCart
            || await _orderableCombinationService.CanBeOrderedAsync(product, attributesXml))
            return warnings;

        if (!ExchangeReplacementScope.IsActive && await IsExchangeReplacementAsync(customer.Id, shoppingCartItemId)
            && await GetReturnedCartItemFloorAsync(shoppingCartItemId) is int returnedQuantity && quantity <= returnedQuantity)
            return warnings;

        warnings.Add(await _localizationService.GetResourceAsync("Plugins.CW.Core.ShoppingCart.OptionsNotAvailable"));

        return warnings;
    }

    /// <summary>
    /// Required-product warnings, not applied to an exchange replacement.
    /// </summary>
    /// <remarks>
    /// A product that requires others is sold with them; a replacement is not a sale. The customer already has the
    /// required products from the original order, and an exchange swaps one item. Without this the approval cannot put
    /// the replacement in the cart (or place its order), and nop's own required-product rule would add products the
    /// customer never asked for. As with the selling quantities, the exemption follows the row: the scope while the
    /// replacement is added, the recorded link afterwards.
    /// </remarks>
    protected override async Task<IList<string>> GetRequiredProductWarningsAsync(Customer customer, ShoppingCartType shoppingCartType, Product product,
        int storeId, int quantity, bool addRequiredProducts, int shoppingCartItemId)
    {
        if (customer != null && await IsExchangeReplacementAsync(customer.Id, shoppingCartItemId))
            return new List<string>();

        return await base.GetRequiredProductWarningsAsync(customer, shoppingCartType, product, storeId, quantity, addRequiredProducts, shoppingCartItemId);
    }

    /// <summary>
    /// Delete shopping cart item
    /// </summary>
    /// <param name="shoppingCartItem">Shopping cart item</param>
    /// <param name="resetCheckoutData">A value indicating whether to reset checkout data</param>
    /// <param name="ensureOnlyActiveCheckoutAttributes">A value indicating whether to ensure that only active checkout attributes are attached to the current customer</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task DeleteShoppingCartItemAsync(ShoppingCartItem shoppingCartItem, bool resetCheckoutData = true,
        bool ensureOnlyActiveCheckoutAttributes = false)
    {
        ArgumentNullException.ThrowIfNull(shoppingCartItem);

        //Validate if there is a packnameCartItem and publish the event because it doesn't get fired since is removed in the DB because it is a foreign key
        var query = from item in _packNameCartItemRepository.Table
                    where item.ShoppingCartItemId == shoppingCartItem.Id
                    select item;
        var packNameCartItem = await query.FirstOrDefaultAsync();

        await base.DeleteShoppingCartItemAsync(shoppingCartItem, resetCheckoutData, ensureOnlyActiveCheckoutAttributes);

        if (packNameCartItem != null)
            await _eventPublisher.EntityDeletedAsync(packNameCartItem);
    }

    public override async Task<IList<string>> UpdateShoppingCartItemAsync(Customer customer,
        int shoppingCartItemId, string attributesXml,
        decimal customerEnteredPrice,
        DateTime? rentalStartDate = null, DateTime? rentalEndDate = null,
        int quantity = 1, bool resetCheckoutData = true)
    {
        //Returned items first. A removal is an update to zero, so this catches that too — which is the
        //whole reason the check cannot live only where the remove button is drawn.
        var returnedItemFloor = await GetReturnedCartItemFloorAsync(shoppingCartItemId);

        if (returnedItemFloor.HasValue && (returnedItemFloor.Value <= 0 || quantity < returnedItemFloor.Value))
        {
            return new List<string>
            {
                string.Format(
                    await _localizationService.GetResourceAsync("Plugins.CW.Core.ShoppingCart.CannotChangeReturnedItem"),
                    returnedItemFloor.Value)
            };
        }

        // For packname cart items, enforce the subsidy allocated-quantity restriction
        // before delegating to the base NOP update logic.
        // Note: quantity here is the FINAL desired quantity, not an increment, so the line itself is left out
        // of what the cart already takes and the whole new quantity is compared with what is left. Only a
        // raise is refused: a line already over what is left can still be brought down.
        if (await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy) && quantity > 0)
        {
            var packNameCartItem = await _packNameCartItemRepository.Table
                .Where(x => x.ShoppingCartItemId == shoppingCartItemId)
                .FirstOrDefaultAsync();

            if (packNameCartItem != null)
            {
                var sciItem = await _sciRepository.GetByIdAsync(shoppingCartItemId, cache => default);
                if (sciItem != null && sciItem.ShoppingCartType == ShoppingCartType.ShoppingCart)
                {
                    var quantityLeft = await GetSubsidyQuantityLeftAsync(customer, packNameCartItem.PackNameId, sciItem.ProductId, sciItem.StoreId, sciItem.Id);

                    if (quantityLeft.HasValue && quantity > sciItem.Quantity && quantity > quantityLeft.Value)
                    {
                        return new List<string>
                        {
                            string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Subsidy.ShoppingCart.SubsidyQtyExceeded"), quantityLeft.Value)
                        };
                    }
                }
            }
        }

        return await base.UpdateShoppingCartItemAsync(customer, shoppingCartItemId, attributesXml,
            customerEnteredPrice, rentalStartDate, rentalEndDate, quantity, resetCheckoutData);
    }
    #endregion

    #region Methods

    /// <summary>
    /// Gets the shopping cart items for a specific packName and store by customer. 
    /// </summary>
    /// <param name="customer">The customer for whom to retrieve shopping cart items.</param>
    /// <param name="packNameId">The ID of the packName for which to retrieve shopping cart items.</param>
    /// <param name="storeId">The ID of the store for which to retrieve shopping cart items.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task<IList<ShoppingCartItem>> GetPackNameCartAsync(Customer customer, int packNameId, int storeId = 0)
    {
        return await _shortTermCacheManager.GetAsync(async () =>
        {
            var query =
                from pnci in _packNameCartItemRepository.Table
                join sci in _sciRepository.Table on pnci.ShoppingCartItemId equals sci.Id
                where sci.CustomerId == customer.Id
                      && pnci.PackNameId == packNameId
                      && sci.ShoppingCartTypeId == (int)ShoppingCartType.ShoppingCart
                      && (storeId == 0 || sci.StoreId == storeId)
                select sci;

            return await query.ToListAsync();
        }, OrderServicesDefaults.PackNameCartCacheKey, customer, storeId, packNameId);
    }

    /// <summary>
    /// Gets the shopping cart items for a specific packName and store by customer. 
    /// </summary>
    /// <param name="customer">The customer for whom to retrieve shopping cart items.</param>
    /// <param name="packNameId">The ID of the packName for which to retrieve shopping cart items.</param>
    /// <param name="storeId">The ID of the store for which to retrieve shopping cart items.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task<IList<PackNameShoppingCartItem>> GetPackNameShoppingCartItemsAsync(Customer customer, int packNameId = 0, int storeId = 0)
    {
        if (customer == null)
            return new List<PackNameShoppingCartItem>();

        return await _shortTermCacheManager.GetAsync(async () =>
        {
            var query =
                from pnci in _packNameShoppingCartItemRepository.Table
                where pnci.CustomerId == customer.Id
                      && (packNameId == 0 || pnci.PackNameId == packNameId)
                      && pnci.ShoppingCartTypeId == (int)ShoppingCartType.ShoppingCart
                      && (storeId == 0 || pnci.StoreId == storeId)
                select pnci;

            return await query.ToListAsync();
        }, OrderServicesDefaults.PackNameShoppingCartItemsCacheKey, customer, storeId, packNameId);
    }

    /// <summary>
    /// Add a product to shopping cart for a packName
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="product">Product</param>
    /// <param name="shoppingCartType">Shopping cart type</param>
    /// <param name="storeId">Store identifier</param>
    /// <param name="packNameId">PackName identifier</param>
    /// <param name="attributesXml">Attributes in XML format</param>
    /// <param name="customerEnteredPrice">The price enter by a customer</param>
    /// <param name="rentalStartDate">Rental start date</param>
    /// <param name="rentalEndDate">Rental end date</param>
    /// <param name="quantity">Quantity</param>
    /// <param name="addRequiredProducts">Whether to add required products</param>
    /// <param name="wishlistId">Wishlist identifier; pass null if it's default wishlist</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the warnings
    /// </returns>
    public virtual async Task<IList<string>> AddToCartAsync(Customer customer, Product product,
        ShoppingCartType shoppingCartType, int storeId, int packNameId, string attributesXml = null,
        decimal customerEnteredPrice = decimal.Zero,
        DateTime? rentalStartDate = null, DateTime? rentalEndDate = null,
        int quantity = 1, bool addRequiredProducts = true, int? wishlistId = null)
    {
        ArgumentNullException.ThrowIfNull(customer);

        ArgumentNullException.ThrowIfNull(product);

        var warnings = new List<string>();

        var packName = await _packNameService.GetPackNameByIdAsync(packNameId);

        //Never an empty list for a line that was not added: every caller reads "no warnings" as success.
        if (packName == null || !packName.Active || packName.Deleted)
        {
            warnings.Add(await _localizationService.GetResourceAsync("Plugins.CW.Core.PackName.NotAvailableForOrdering"));
            return warnings;
        }

        //The line is for this packname, which need not be the one selected - a manager re-ordering for someone
        //else, an exchange approved in admin - so its product is checked against what this packname may see.
        using var catalogScope = PackNameCatalogScope.Begin(packName, ExchangeReplacementScope.Current?.ExchangeType);

        //A packname whose subsidy ordering period has closed cannot order. An exchange replacement is not an
        //order - the customer already owns the goods - so an exchange approved after the period closed still
        //writes its line.
        if (shoppingCartType == ShoppingCartType.ShoppingCart
            && !ExchangeReplacementScope.IsActive
            && !await _subsidyOrderingService.PackNameCanOrderAsync(packName.Id))
        {
            //cart warnings are shown as markup, so the packname's name (typed by the customer) is encoded
            warnings.Add(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.PackName.CannotOrder"), WebUtility.HtmlEncode(packName.Name)));
            return warnings;
        }

        //The cart view needs the packname's list to sit on a live branch, so a line for a packname without one
        //would be written and then hidden everywhere - a "success" that adds nothing the customer can see.
        if (shoppingCartType == ShoppingCartType.ShoppingCart
            && !ExchangeReplacementScope.IsActive
            && await _packNameService.GetBranchByPackNameIdAsync(packName.Id) == null)
        {
            warnings.Add(await _localizationService.GetResourceAsync("Plugins.CW.Core.PackName.NotAvailableForOrdering"));
            return warnings;
        }

        if (shoppingCartType == ShoppingCartType.ShoppingCart && !await _permissionService.AuthorizeAsync(StandardPermission.PublicStore.ENABLE_SHOPPING_CART, customer))
        {
            warnings.Add("Shopping cart is disabled");
            return warnings;
        }

        if (shoppingCartType == ShoppingCartType.Wishlist && !await _permissionService.AuthorizeAsync(StandardPermission.PublicStore.ENABLE_WISHLIST, customer))
        {
            warnings.Add("Wishlist is disabled");
            return warnings;
        }

        if (customer.IsSearchEngineAccount())
        {
            warnings.Add("Search engine can't add to cart");
            return warnings;
        }

        if (quantity <= 0)
        {
            warnings.Add(await _localizationService.GetResourceAsync("ShoppingCart.QuantityShouldPositive"));
            return warnings;
        }

        //reset checkout info
        await ResetCheckoutDataAsync(customer, storeId);
        if (_shoppingCartSettings.VendorEnabled)
            await SetShoppingCartVendorAsync(customer, null, storeId);

        //Only items for the packName being added/updated should be considered when checking if the cart already has the product, and when calculating required products, warnings, etc.
        var cart = await GetPackNameCartAsync(customer, packNameId, storeId);

        var shoppingCartItem = await FindShoppingCartItemInTheCartAsync(cart, shoppingCartType, product, attributesXml, customerEnteredPrice, rentalStartDate, rentalEndDate);

        //The allocated-quantity cap. The units already in this packname's cart, this product's line included,
        //are counted in what is left, so only the quantity being added is compared with it. An exchange
        //replacement is not a purchase: the returned units were given back to the allocation, and refusing
        //the replacement would roll the whole authorisation back.
        if (shoppingCartType == ShoppingCartType.ShoppingCart
            && !ExchangeReplacementScope.IsActive
            && await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy, storeId))
        {
            var quantityLeft = await GetSubsidyQuantityLeftAsync(customer, packNameId, product.Id, storeId);

            if (quantityLeft.HasValue && quantity > quantityLeft.Value)
            {
                warnings.Add(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Subsidy.ShoppingCart.SubsidyQtyExceeded"), quantityLeft.Value));
                return warnings;
            }
        }

        if (shoppingCartItem != null)
        {
            //update existing shopping cart item
            var newQuantity = shoppingCartItem.Quantity + quantity;

            await addRequiredProductsToCartAsync(newQuantity, wishlistId);

            if (warnings.Any())
                return warnings;

            warnings.AddRange(await GetShoppingCartItemWarningsAsync(customer, shoppingCartType, product,
                storeId, attributesXml,
                customerEnteredPrice, rentalStartDate, rentalEndDate,
                newQuantity, addRequiredProducts, shoppingCartItem.Id));

            if (warnings.Any())
                return warnings;

            shoppingCartItem.AttributesXml = attributesXml;
            shoppingCartItem.Quantity = newQuantity;
            shoppingCartItem.UpdatedOnUtc = DateTime.UtcNow;

            await _sciRepository.UpdateAsync(shoppingCartItem);

            return warnings;
        }

        //A new line for this packname. This overload writes it itself, so the row and its packname link are
        //written together. nop's AddToCartAsync would search the customer's WHOLE cart and could merge the
        //quantity into another packname's line, and the new row then had to be guessed by timestamp.
        warnings.AddRange(await GetShoppingCartItemWarningsAsync(customer, shoppingCartType, product,
            storeId, attributesXml, customerEnteredPrice,
            rentalStartDate, rentalEndDate,
            quantity, addRequiredProducts));

        if (warnings.Any())
            return warnings;

        await addRequiredProductsToCartAsync(wishlistId: wishlistId);

        if (warnings.Any())
            return warnings;

        //The line limit applies per packname: each packname's cart is ordered as its own basket.
        if (cart.Count >= _shoppingCartSettings.MaximumShoppingCartItems)
        {
            warnings.Add(string.Format(await _localizationService.GetResourceAsync("ShoppingCart.MaximumShoppingCartItems"), _shoppingCartSettings.MaximumShoppingCartItems));
            return warnings;
        }

        var now = DateTime.UtcNow;

        var newItem = new ShoppingCartItem
        {
            ShoppingCartType = shoppingCartType,
            StoreId = storeId,
            ProductId = product.Id,
            AttributesXml = attributesXml,
            CustomerEnteredPrice = customerEnteredPrice,
            Quantity = quantity,
            RentalStartDateUtc = rentalStartDate,
            RentalEndDateUtc = rentalEndDate,
            CreatedOnUtc = now,
            UpdatedOnUtc = now,
            CustomerId = customer.Id
        };

        await _sciRepository.InsertAsync(newItem);

        await _packNameCartItemRepository.InsertAsync(new PackNameCartItem
        {
            ShoppingCartItemId = newItem.Id,
            PackNameId = packName.Id
        });
        _shortTermCacheManager.RemoveByPrefix(OrderServicesDefaults.CartLinePackNamesPrefix);

        if (!customer.HasShoppingCartItems)
        {
            customer.HasShoppingCartItems = true;
            await _customerService.UpdateCustomerAsync(customer);
        }

        return warnings;

        async Task addRequiredProductsToCartAsync(int qty = 0, int? wishlistId = null)
        {
            if (!product.RequireOtherProducts)
                return;

            //get these required products
            var requiredProducts = await _productService.GetProductsByIdsAsync(_productService.ParseRequiredProductIds(product));
            if (!requiredProducts.Any())
                return;

            var finalRequiredProducts = requiredProducts.GroupBy(p => p.Id)
                .Select(g => new { Product = g.First(), Count = g.Count() });

            foreach (var requiredProduct in finalRequiredProducts)
            {
                var productsRequiringRequiredProduct = await GetProductsRequiringProductAsync(cart, requiredProduct.Product);

                //get the required quantity of the required product
                var requiredProductRequiredQuantity = (qty > 0 ? qty : quantity) +
                                                      cart.Where(ci => productsRequiringRequiredProduct.Any(p => p.Id == ci.ProductId))
                                                          .Where(item => item.Id != (shoppingCartItem?.Id ?? 0))
                                                          .Sum(item => item.Quantity);

                //whether required product is already in the cart in the required quantity
                var quantityToAdd = requiredProductRequiredQuantity * requiredProduct.Count - (cart.FirstOrDefault(item => item.ProductId == requiredProduct.Product.Id)?.Quantity ?? 0);
                if (quantityToAdd <= 0)
                    continue;

                if (addRequiredProducts && product.AutomaticallyAddRequiredProducts)
                {
                    //Into the SAME packname: without packNameId this went to whichever packname was the
                    //context, which is not the target when a manager re-orders for someone else.
                    var addToCartWarnings = await AddToCartAsync(customer, requiredProduct.Product, shoppingCartType, storeId,
                        packNameId: packNameId,
                        quantity: quantityToAdd, addRequiredProducts: requiredProduct.Product.AutomaticallyAddRequiredProducts, wishlistId: wishlistId);

                    if (addToCartWarnings.Any())
                    {
                        warnings.AddRange(addToCartWarnings);
                        return;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Clears the selected shipping addresses for the specified store.
    /// </summary>
    /// <remarks>This method removes all selected shipping addresses associated with the specified store. 
    /// If the storeId is zero, it clears selected shipping addresses for all stores that are not overriding the settings. 
    /// This is useful when you want to reset the selected shipping addresses for a specific store or for all stores in the case of a global setting change. 
    /// Note that this method does not delete the shipping addresses themselves, but rather disassociates them from being pre-selected for checkout for the specified store or stores.
    /// store.</remarks>
    /// <param name="storeId">The unique identifier of the store.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual async Task ClearSelectedShippingAddressesAsync(int storeId)
    {
        //If the storeId is zero, we need to clear selected addresses for all stores that are not overridding the settings
        if (storeId == 0)
        {
            var stores = await _storeService.GetAllStoresAsync();

            foreach (var store in stores)
            {
                var storeSettings = await _settingService.LoadSettingAsync<MultiStoreSettings>(store.Id);

                if (!await _settingService.SettingExistsAsync(storeSettings, x => x.DoNotPreSelectShippingAddress, store.Id))
                {
                    await ClearSelectedShippingAddressesByStoreId(store.Id);
                }
            }
        }
        else
        {
            await ClearSelectedShippingAddressesByStoreId(storeId);
        }
    }

    /// <summary>
    /// Determines whether the specified address is valid for checkout for the packname of the given branch
    /// </summary>
    /// <remarks>Read-only: nothing is cleared or saved here. A caller that gets <see langword="false"/> either
    /// refuses the address or picks another one.</remarks>
    /// <param name="branchId">The identifier of the branch associated with the address.</param>
    /// <param name="packNameId">The identifier of the pack name associated with the address.</param>
    /// <param name="addressId">The identifier of the address to validate.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if the address is valid for checkout; otherwise, <see langword="false"/>.</returns>
    public virtual async Task<bool> IsAddressValidForCheckoutAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings)
    {
        return await GetCheckoutAddressSourceAsync(branchId, packNameId, addressId, storeSettings) != DeliveryAddressSource.None;
    }

    /// <summary>
    /// Gets where an address offered at the packname checkout comes from
    /// </summary>
    /// <remarks>Read-only. The same checks, in the same order, as <see cref="IsAddressValidForCheckoutAsync"/>: an
    /// address of the branch first, then, with home delivery on, one of the packname's own addresses and then one of
    /// its customer's.</remarks>
    /// <param name="branchId">The identifier of the branch of the packname's list.</param>
    /// <param name="packNameId">The identifier of the packname.</param>
    /// <param name="addressId">The identifier of the address.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns>Where the address comes from, or <see cref="DeliveryAddressSource.None"/> when the checkout does not offer it
    /// to the packname.</returns>
    public virtual async Task<DeliveryAddressSource> GetCheckoutAddressSourceAsync(int branchId, int packNameId, int addressId, MultiStoreSettings storeSettings)
    {
        ArgumentNullException.ThrowIfNull(storeSettings);

        if (await _branchService.GetBranchAddressAsync(branchId, addressId) != null)
            return DeliveryAddressSource.Branch;

        if (!storeSettings.AllowHomeDelivery)
            return DeliveryAddressSource.None;

        if (await _packNameService.GetPackNameAddressAsync(packNameId, addressId) != null)
            return DeliveryAddressSource.PackName;

        var packNameCustomerId = (await _packNameService.GetPackNameByIdAsync(packNameId))?.CustomerId ?? 0;

        return packNameCustomerId > 0 && await _customerService.GetCustomerAddressAsync(packNameCustomerId, addressId) != null
            ? DeliveryAddressSource.PackNameCustomer
            : DeliveryAddressSource.None;
    }

    /// <summary>
    /// Determines whether a packName can add a new address based on the specified store settings.
    /// </summary>
    /// <param name="storeSettings">The store settings that define the rules for adding a new address.</param>
    /// <returns><see langword="true"/> if address addition is allowed based on the store settings;  otherwise, <see
    /// langword="false"/>.</returns>
    public virtual bool PackNameCanAddAddress(MultiStoreSettings storeSettings)
    {
        return storeSettings.AllowHomeDelivery && storeSettings.AllowCustomersToAddAddress;
    }

    /// <summary>
    /// Determines whether a packname has at least one address its orders can be shipped to.
    /// </summary>
    /// <remarks>
    /// The same sources the packname checkout offers and IsAddressValidForCheckoutAsync accepts: the addresses
    /// of the packname's branch and, with home delivery on, the packname's own addresses and its customer's.
    /// When there is none, the checkout has nothing to select and placing the order is refused.
    /// </remarks>
    /// <param name="branchId">The identifier of the branch of the packname's list.</param>
    /// <param name="packNameId">The identifier of the packname.</param>
    /// <param name="packNameCustomerId">The identifier of the packname's customer, or 0 when it has none.</param>
    /// <param name="storeSettings">The store settings that define the rules for address selection.</param>
    /// <returns><see langword="true"/> if at least one address can be used; otherwise, <see langword="false"/>.</returns>
    public virtual async Task<bool> PackNameHasShippingAddressAsync(int branchId, int packNameId, int packNameCustomerId, MultiStoreSettings storeSettings)
    {
        ArgumentNullException.ThrowIfNull(storeSettings);

        if (branchId > 0 && (await _branchService.GetAddressesByBranchIdAsync(branchId)).Any())
            return true;

        if (!storeSettings.AllowHomeDelivery)
            return false;

        if ((await _packNameService.GetAddressesByPackNameIdAsync(packNameId)).Any())
            return true;

        return packNameCustomerId > 0 && (await _customerService.GetAddressesByCustomerIdAsync(packNameCustomerId)).Any();
    }

    /// <summary>
    /// Why a cart for no packname cannot be ordered in a store that delivers such orders only to the customer's branch, or
    /// null when it can
    /// </summary>
    /// <remarks>
    /// nop asks for the cart's warnings on its cart page, when its checkout starts, when it places an order and before
    /// PayPal takes a payment, so the rule holds on all of them. A packname customer's cart with a packname line is left to
    /// the packname placement, which has its own delivery addresses. An exchange replacement is exempt: its customer has to
    /// be able to finish the exchange.
    /// </remarks>
    /// <param name="cart">The cart; its lines belong to one customer</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the message for the customer, or null when the cart can be ordered
    /// </returns>
    public virtual async Task<string> GetBranchDeliveryWarningAsync(IList<ShoppingCartItem> cart)
    {
        ArgumentNullException.ThrowIfNull(cart);

        var lines = cart.Where(item => item.ShoppingCartType == ShoppingCartType.ShoppingCart).ToList();

        if (lines.Count == 0 || !IsSavedCart(lines))
            return null;

        var store = await _storeContext.GetCurrentStoreAsync();

        if (!await _branchDeliveryService.IsLimitedAsync(store.Id))
            return null;

        if (await HasOnlyExchangeReplacementsAsync(lines))
            return null;

        var customer = await _customerService.GetCustomerByIdAsync(lines[0].CustomerId);

        if (await _customerService.IsGuestAsync(customer))
            return await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.SignInToOrder");

        var itemIds = lines.Select(item => item.Id).ToList();

        //lines of a packname the customer no longer has are not theirs to order, whatever their branch
        var canBeOrdered = await _cwFeatureService.IsEnabledAsync(CWFeature.PackName)
            && await _packNameCartItemRepository.Table.AnyAsync(pnci => itemIds.Contains(pnci.ShoppingCartItemId))
                ? await _packNameContext.GetCurrentPackNameAsync(customer) != null
                : await _branchDeliveryService.HasBranchAddressAsync(customer, store.Id);

        return canBeOrdered ? null : await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.AccountHasNoBranch");
    }

    /// <summary>
    /// Puts the lines of a customer's own cart that belong to no packname into a packname's cart
    /// </summary>
    /// <remarks>
    /// Called whenever a customer's packname is saved. The packname checkout replaces nop's cart for its customer, and it
    /// shows only lines that belong to a packname: a line added before, by the guest who has just registered for instance,
    /// would be counted in the header with no page left to order it or remove it. A replacement waiting to be checked out
    /// goes with them, or its exchange could never be finished; the exchange finds the line by its id, not by its packname.
    /// </remarks>
    /// <param name="customer">The customer whose cart it is</param>
    /// <param name="packNameId">Packname identifier</param>
    /// <param name="storeId">The store of the packname</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task AssignUnmappedCartItemsAsync(Customer customer, int packNameId, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var query = from sci in _sciRepository.Table
                    where sci.CustomerId == customer.Id
                          && sci.StoreId == storeId
                          && sci.ShoppingCartTypeId == (int)ShoppingCartType.ShoppingCart
                          && !_packNameCartItemRepository.Table.Any(pnci => pnci.ShoppingCartItemId == sci.Id)
                    select sci.Id;

        var cartItemIds = await query.ToListAsync();

        if (cartItemIds.Count == 0)
            return;

        foreach (var cartItemId in cartItemIds)
            await _packNameCartItemRepository.InsertAsync(new PackNameCartItem { ShoppingCartItemId = cartItemId, PackNameId = packNameId });

        //what this request has already read of the cart; a cart line event clears the same, and no line has changed here
        _shortTermCacheManager.Remove(PackNameServicesDefaults.CartCountsByCustomerCacheKey.Key, customer.Id);
        _shortTermCacheManager.Remove(OrderServicesDefaults.HiddenPackNameCartItemIdsCacheKey.Key, customer.Id);
        _shortTermCacheManager.RemoveByPrefix(OrderServicesDefaults.PackNameCartCacheKeyPrefix, customer.Id, storeId);
        _shortTermCacheManager.RemoveByPrefix(OrderServicesDefaults.PackNameShoppingCartItemsCacheKeyPrefix, customer.Id, storeId);
        _shortTermCacheManager.RemoveByPrefix(OrderServicesDefaults.CartLinePackNamesPrefix);
    }

    /// <summary>
    /// Removes every cart line that belongs to a packname, for every customer, and clears that packname's
    /// shipping assignment for each of them.
    /// </summary>
    /// <remarks>
    /// Called when a packname is deleted. Packnames are soft-deleted, so nothing in the database removes
    /// their lines, and the lines would stay in the cart with no screen able to show or place them.
    /// Exchange replacement lines are left alone: removing one would orphan its return request, and the
    /// exchange owns that line.
    /// </remarks>
    /// <param name="packNameId">Packname identifier</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public virtual async Task DeletePackNameCartItemsAsync(int packNameId)
    {
        if (packNameId <= 0)
            return;

        var query = from pnci in _packNameCartItemRepository.Table
                    join sci in _sciRepository.Table on pnci.ShoppingCartItemId equals sci.Id
                    where pnci.PackNameId == packNameId
                          && !_returnRequestItemRepository.Table.Any(item => item.ShoppingCartItemId == sci.Id)
                    select sci;

        var cartItems = await query.ToListAsync();

        foreach (var customerLines in cartItems.GroupBy(sci => sci.CustomerId))
        {
            foreach (var cartItem in customerLines)
                await DeleteShoppingCartItemAsync(cartItem, resetCheckoutData: false);

            var customer = await _customerService.GetCustomerByIdAsync(customerLines.Key);

            if (customer == null)
                continue;

            foreach (var storeId in customerLines.Select(sci => sci.StoreId).Distinct())
            {
                var assignments = await _shippingAssignmentService.LoadAsync(customer, storeId);

                if (assignments.IsEmpty)
                    continue;

                assignments.ClearPackName(packNameId);
                await _shippingAssignmentService.SaveAsync(customer, storeId, assignments);
            }
        }
    }

    public virtual async Task<IList<string>> GetSubsidyQuantityCapWarningsAsync(Customer customer, IList<PackNameShoppingCartItem> packNameCart)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(packNameCart);

        var warnings = new List<string>();

        if (packNameCart.Count == 0 || !await _cwFeatureService.IsEnabledAsync(CWFeature.Subsidy, packNameCart[0].StoreId))
            return warnings;

        foreach (var item in packNameCart)
        {
            //An exchange replacement is not a purchase: the returned units went back to the allocation.
            if (await IsExchangeReplacementAsync(customer.Id, item.Id))
                continue;

            //The line's own units are left out of the cart that is counted, so "left" is what this line may take.
            var quantityLeft = await GetSubsidyQuantityLeftAsync(customer, item.PackNameId, item.ProductId, item.StoreId, item.Id);

            if (!quantityLeft.HasValue || item.Quantity <= quantityLeft.Value)
                continue;

            var product = await _productService.GetProductByIdAsync(item.ProductId);

            warnings.Add(string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.Order.SubsidyQtyExceeded"),
                product?.Name ?? item.ProductId.ToString(), quantityLeft.Value));
        }

        return warnings;
    }

    #endregion
}