using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Security;
using Nop.Core.Domain.Shipping;
using Nop.Core.Domain.Tax;
using Nop.Plugin.CW.Core.Services.Orders;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Payments;
using Nop.Services.Shipping;
using Nop.Services.Shipping.Pickup;
using Nop.Services.Stores;
using Nop.Services.Tax;
using Nop.Web.Factories;
using Nop.Web.Models.Checkout;
using Nop.Web.Models.Common;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// nop's checkout models; where the order goes only to the customer's branch, without another address to choose
/// </summary>
public class CheckoutOverrideModelFactory : CheckoutModelFactory
{
    #region Fields

    /// <summary>
    /// The key of the branch's name in the custom properties of the delivery address model
    /// </summary>
    public const string BranchNameProperty = "CW.BranchName";

    protected readonly BranchDeliveryContext _branchDeliveryContext;

    #endregion

    #region Ctor

    public CheckoutOverrideModelFactory(AddressSettings addressSettings,
        CaptchaSettings captchaSettings,
        CommonSettings commonSettings,
        IAddressModelFactory addressModelFactory,
        IAddressService addressService,
        ICountryService countryService,
        ICurrencyService currencyService,
        ICustomerService customerService,
        IDateTimeHelper dateTimeHelper,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IOrderProcessingService orderProcessingService,
        IOrderTotalCalculationService orderTotalCalculationService,
        IPaymentPluginManager paymentPluginManager,
        IPaymentService paymentService,
        IPickupPluginManager pickupPluginManager,
        IPriceFormatter priceFormatter,
        IRewardPointService rewardPointService,
        IShippingPluginManager shippingPluginManager,
        IShippingService shippingService,
        IShoppingCartService shoppingCartService,
        IStateProvinceService stateProvinceService,
        IStoreContext storeContext,
        IStoreMappingService storeMappingService,
        ITaxService taxService,
        IWorkContext workContext,
        OrderSettings orderSettings,
        PaymentSettings paymentSettings,
        RewardPointsSettings rewardPointsSettings,
        ShippingSettings shippingSettings,
        TaxSettings taxSettings,
        BranchDeliveryContext branchDeliveryContext) : base(addressSettings,
            captchaSettings,
            commonSettings,
            addressModelFactory,
            addressService,
            countryService,
            currencyService,
            customerService,
            dateTimeHelper,
            genericAttributeService,
            localizationService,
            orderProcessingService,
            orderTotalCalculationService,
            paymentPluginManager,
            paymentService,
            pickupPluginManager,
            priceFormatter,
            rewardPointService,
            shippingPluginManager,
            shippingService,
            shoppingCartService,
            stateProvinceService,
            storeContext,
            storeMappingService,
            taxService,
            workContext,
            orderSettings,
            paymentSettings,
            rewardPointsSettings,
            shippingSettings,
            taxSettings)
    {
        _branchDeliveryContext = branchDeliveryContext;
    }

    #endregion

    #region Methods

    /// <summary>
    /// nop's billing address model, without "ship to the same address" when the order goes to the branch
    /// </summary>
    /// <param name="model">Billing address model</param>
    /// <param name="cart">Cart</param>
    /// <param name="selectedCountryId">Selected country identifier</param>
    /// <param name="prePopulateNewAddressWithCustomerFields">Pre populate new address with customer fields</param>
    /// <param name="overrideAttributesXml">Override attributes xml</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task PrepareBillingAddressModelAsync(CheckoutBillingAddressModel model, IList<ShoppingCartItem> cart,
        int? selectedCountryId = null,
        bool prePopulateNewAddressWithCustomerFields = false,
        string overrideAttributesXml = "")
    {
        await base.PrepareBillingAddressModelAsync(model, cart, selectedCountryId, prePopulateNewAddressWithCustomerFields, overrideAttributesXml);

        if (_branchDeliveryContext.Delivery is not { } delivery)
            return;

        model.ShipToSameAddressAllowed = false;
        model.ShipToSameAddress = false;

        //the customer did not type the branch's address, so what it lacks for billing is not theirs to correct
        foreach (var address in model.InvalidExistingAddresses.Where(address => address.Id == delivery.Address.Id).ToList())
            model.InvalidExistingAddresses.Remove(address);
    }

    /// <summary>
    /// nop's delivery address model; the branch's address is the only one when the order goes there
    /// </summary>
    /// <param name="model">Shipping address model</param>
    /// <param name="cart">Cart</param>
    /// <param name="selectedCountryId">Selected country identifier</param>
    /// <param name="prePopulateNewAddressWithCustomerFields">Pre populate new address with customer fields</param>
    /// <param name="overrideAttributesXml">Override attributes xml</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task PrepareShippingAddressModelAsync(CheckoutShippingAddressModel model, IList<ShoppingCartItem> cart,
        int? selectedCountryId = null, bool prePopulateNewAddressWithCustomerFields = false, string overrideAttributesXml = "")
    {
        await base.PrepareShippingAddressModelAsync(model, cart, selectedCountryId, prePopulateNewAddressWithCustomerFields, overrideAttributesXml);

        if (_branchDeliveryContext.Delivery is not { } delivery)
            return;

        var address = new AddressModel();
        await _addressModelFactory.PrepareAddressModelAsync(address,
            address: delivery.Address,
            excludeProperties: false,
            addressSettings: _addressSettings);

        model.ExistingAddresses = [address];
        model.InvalidExistingAddresses.Clear();
        model.CustomProperties[BranchNameProperty] = delivery.BranchName;
    }

    #endregion
}
