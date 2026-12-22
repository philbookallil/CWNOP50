using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Attributes;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of a whole order
/// </summary>
/// <remarks>
/// The number is an ordinary checkout attribute, chosen in the store's settings: nop asks for it, checks it and shows it
/// on the order, the e-mails and the invoice. This service adds what nop does not have: the pre-fill from the packname,
/// leaving it for the approver, and writing it on an order already placed.
/// </remarks>
public class OrderPONumberService : IOrderPONumberService
{
    #region Fields

    protected readonly IAttributeParser<CheckoutAttribute, CheckoutAttributeValue> _checkoutAttributeParser;
    protected readonly IAttributeService<CheckoutAttribute, CheckoutAttributeValue> _checkoutAttributeService;
    protected readonly ICWFeatureService _cwFeatureService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPackNameService _packNameService;
    protected readonly IRepository<PackNameCartItem> _packNameCartItemRepository;
    protected readonly ISettingService _settingService;
    protected readonly IStaticCacheManager _staticCacheManager;
    protected readonly IStoreMappingService _storeMappingService;
    protected readonly Lazy<IOrderApprovalRuleService> _orderApprovalRuleService;

    #endregion

    #region Ctor

    public OrderPONumberService(IAttributeParser<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeParser,
        IAttributeService<CheckoutAttribute, CheckoutAttributeValue> checkoutAttributeService,
        ICWFeatureService cwFeatureService,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IPackNameService packNameService,
        IRepository<PackNameCartItem> packNameCartItemRepository,
        ISettingService settingService,
        IStaticCacheManager staticCacheManager,
        IStoreMappingService storeMappingService,
        Lazy<IOrderApprovalRuleService> orderApprovalRuleService)
    {
        _checkoutAttributeParser = checkoutAttributeParser;
        _checkoutAttributeService = checkoutAttributeService;
        _cwFeatureService = cwFeatureService;
        _genericAttributeService = genericAttributeService;
        _localizationService = localizationService;
        _packNameService = packNameService;
        _packNameCartItemRepository = packNameCartItemRepository;
        _settingService = settingService;
        _staticCacheManager = staticCacheManager;
        _storeMappingService = storeMappingService;
        _orderApprovalRuleService = orderApprovalRuleService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The number checkout attributes hold; null when none
    /// </summary>
    /// <param name="checkoutAttributesXml">The checkout attributes</param>
    /// <param name="attribute">The PO number's attribute</param>
    protected virtual string ReadPONumber(string checkoutAttributesXml, CheckoutAttribute attribute)
        => _checkoutAttributeParser.ParseValues(checkoutAttributesXml, attribute.Id)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    /// <summary>
    /// Checkout attributes with another number, or without one. The old value is taken out first: nop's parser adds a
    /// second value to an attribute that already has one.
    /// </summary>
    /// <param name="checkoutAttributesXml">The checkout attributes</param>
    /// <param name="attribute">The PO number's attribute</param>
    /// <param name="poNumber">The number; null or empty for none</param>
    protected virtual string WritePONumber(string checkoutAttributesXml, CheckoutAttribute attribute, string poNumber)
    {
        checkoutAttributesXml = _checkoutAttributeParser.RemoveAttribute(checkoutAttributesXml, attribute.Id);

        return string.IsNullOrEmpty(poNumber)
            ? checkoutAttributesXml
            : _checkoutAttributeParser.AddAttribute(checkoutAttributesXml, attribute, poNumber);
    }

    /// <summary>
    /// The PO number of the one packname a cart is for; null when the cart is for several or for none, or the store does
    /// not show the packname's PO number
    /// </summary>
    /// <param name="cart">The cart shown</param>
    /// <param name="storeId">Store identifier</param>
    protected virtual async Task<string> GetPackNamePONumberAsync(IList<ShoppingCartItem> cart, int storeId)
    {
        if (cart.Count == 0 || !await _cwFeatureService.IsEnabledAsync(CWFeature.PackName, storeId))
            return null;

        if (!(await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).POEntryEnabled)
            return null;

        var itemIds = cart.Select(item => item.Id).ToArray();
        var mappings = await _packNameCartItemRepository.Table
            .Where(mapping => itemIds.Contains(mapping.ShoppingCartItemId))
            .Select(mapping => new { mapping.ShoppingCartItemId, mapping.PackNameId })
            .ToListAsync();

        var packNameIds = mappings.Select(mapping => mapping.PackNameId).Distinct().ToList();

        //a line that is for no packname counts as somebody else
        if (packNameIds.Count != 1 || mappings.Select(mapping => mapping.ShoppingCartItemId).Distinct().Count() != itemIds.Distinct().Count())
            return null;

        return OrderPONumberHelper.Normalize((await _packNameService.GetPackNameByIdAsync(packNameIds[0]))?.POEntry);
    }

    #endregion

    #region Methods

    #region Attribute

    public virtual async Task<IList<CheckoutAttribute>> GetUsableAttributesAsync(int storeId)
        => (await _checkoutAttributeService.GetAllAttributesAsync(_staticCacheManager, _storeMappingService, storeId, false))
            .Where(OrderPONumberHelper.IsUsable)
            .ToList();

    public virtual async Task<CheckoutAttribute> GetAttributeAsync(int storeId)
    {
        var attributeId = (await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).OrderPONumberAttributeId;

        return attributeId <= 0
            ? null
            : (await GetUsableAttributesAsync(storeId)).FirstOrDefault(attribute => attribute.Id == attributeId);
    }

    #endregion

    #region Checkout

    public virtual async Task<bool> CanLeaveForApproverAsync(int customerId, int storeId)
        => (await _settingService.LoadSettingAsync<MultiStoreSettings>(storeId)).OrderPONumberByApprover
            && await _orderApprovalRuleService.Value.CustomerHasRuleAsync(customerId, storeId);

    public virtual async Task PrefillAsync(Customer customer, int storeId, IList<ShoppingCartItem> cart)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(cart);

        var attribute = await GetAttributeAsync(storeId);

        if (attribute == null)
            return;

        var checkoutAttributesXml = await _genericAttributeService.GetAttributeAsync<string>(customer, NopCustomerDefaults.CheckoutAttributes, storeId);
        var lastPrefill = await _genericAttributeService.GetAttributeAsync<string>(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, storeId);

        var (change, poNumber) = OrderPONumberHelper.DecidePrefill(ReadPONumber(checkoutAttributesXml, attribute),
            lastPrefill, await GetPackNamePONumberAsync(cart, storeId));

        if (!change)
            return;

        await _genericAttributeService.SaveAttributeAsync(customer, NopCustomerDefaults.CheckoutAttributes,
            WritePONumber(checkoutAttributesXml, attribute, poNumber), storeId);
        await _genericAttributeService.SaveAttributeAsync(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, poNumber, storeId);
    }

    public virtual async Task ForgetPrefillAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        await _genericAttributeService.SaveAttributeAsync<string>(customer, ExtendedCustomerAttributeNames.OrderPONumberPrefill, null, storeId);
    }

    #endregion

    #region Orders

    public virtual async Task<string> GetOrderPONumberAsync(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        return attribute == null ? null : ReadPONumber(order.CheckoutAttributesXml, attribute);
    }

    public virtual async Task<string> CopyOrderPONumberAsync(Order originalOrder, string checkoutAttributesXml)
    {
        ArgumentNullException.ThrowIfNull(originalOrder);

        var attribute = await GetAttributeAsync(originalOrder.StoreId);

        return attribute == null
            ? checkoutAttributesXml
            : WritePONumber(checkoutAttributesXml, attribute, ReadPONumber(originalOrder.CheckoutAttributesXml, attribute));
    }

    #endregion

    #region Approver

    public virtual async Task<OrderPONumberEntry> GetApproverEntryAsync(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        if (attribute == null)
            return null;

        return new OrderPONumberEntry(await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name),
            ReadPONumber(order.CheckoutAttributesXml, attribute),
            (await _settingService.LoadSettingAsync<MultiStoreSettings>(order.StoreId)).OrderPONumberByApprover,
            attribute.IsRequired,
            OrderPONumberHelper.GetMaxLength(attribute));
    }

    public virtual async Task<OrderPONumberResult> SetByApproverAsync(Order order, string poNumber)
    {
        ArgumentNullException.ThrowIfNull(order);

        var attribute = await GetAttributeAsync(order.StoreId);

        if (attribute == null || !(await _settingService.LoadSettingAsync<MultiStoreSettings>(order.StoreId)).OrderPONumberByApprover)
            return OrderPONumberResult.Unchanged;

        var current = ReadPONumber(order.CheckoutAttributesXml, attribute);
        var entered = OrderPONumberHelper.Normalize(poNumber);

        if (entered == null)
            return attribute.IsRequired && current == null ? OrderPONumberResult.Required : OrderPONumberResult.Unchanged;

        if (entered == current)
            return OrderPONumberResult.Unchanged;

        if (!OrderPONumberHelper.HasValidLength(attribute, entered))
            return OrderPONumberResult.Invalid;

        var attributeName = await _localizationService.GetLocalizedAsync(attribute, entity => entity.Name, order.CustomerLanguageId);

        order.CheckoutAttributesXml = WritePONumber(order.CheckoutAttributesXml, attribute, entered);
        order.CheckoutAttributeDescription = OrderPONumberHelper.ReplaceDescriptionRow(order.CheckoutAttributeDescription, attributeName, current, entered);

        return OrderPONumberResult.Changed;
    }

    #endregion

    #endregion
}
