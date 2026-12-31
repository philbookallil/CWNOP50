using Nop.Core;
using Nop.Core.Domain;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Services.Authentication;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Security;
using Nop.Services.Stores;

namespace Nop.Plugin.CW.Core.BusinessLogic;

/// <summary>
/// Lets a member of staff act as the customer of a return to finish its exchange, on this store or on the customer's own
/// </summary>
/// <remarks>
/// <para>
/// The replacement waits in the cart of the return's store, and each store has its own web address, where a member of
/// staff signed in here is a visitor. So for another store they follow a link: it signs them in there and starts the
/// session. The link works once, for a few minutes, only on the store it was made for, and only while they may still
/// act as the customer.
/// </para>
/// <para>
/// nop keeps who somebody is acting as on the customer record, not in the browser: until they finish, the member of
/// staff is the customer on every store, the one they came from included.
/// </para>
/// </remarks>
public class CustomersLogic : ICustomersLogic
{
    #region Fields

    /// <summary>
    /// How long a link can be used: the browser follows it at once
    /// </summary>
    protected const int LINK_LIFETIME_MINUTES = 5;

    /// <summary>
    /// How long after its use a link can still bring its owner back: a session can end without being finished, and its
    /// record must not catch a later one
    /// </summary>
    protected const int WAY_BACK_HOURS = 24;

    protected readonly IAuthenticationService _authenticationService;
    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ICustomerService _customerService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPermissionService _permissionService;
    protected readonly IRepository<ImpersonationToken> _impersonationTokenRepository;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;
    protected readonly IStoreService _storeService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public CustomersLogic(IAuthenticationService authenticationService,
        ICustomerActivityService customerActivityService,
        ICustomerService customerService,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IPermissionService permissionService,
        IRepository<ImpersonationToken> impersonationTokenRepository,
        ISettingService settingService,
        IStoreContext storeContext,
        IStoreService storeService,
        IWorkContext workContext)
    {
        _authenticationService = authenticationService;
        _customerActivityService = customerActivityService;
        _customerService = customerService;
        _genericAttributeService = genericAttributeService;
        _localizationService = localizationService;
        _permissionService = permissionService;
        _impersonationTokenRepository = impersonationTokenRepository;
        _settingService = settingService;
        _storeContext = storeContext;
        _storeService = storeService;
        _workContext = workContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The exception that refuses a session, with a message for the member of staff
    /// </summary>
    /// <param name="resourceKey">Locale resource key of the message</param>
    protected virtual async Task<NopException> RefusalAsync(string resourceKey)
    {
        return new NopException(await _localizationService.GetResourceAsync(resourceKey));
    }

    /// <summary>
    /// Refuses a session nop would refuse (no permission, no such customer, an account that is not active, or somebody
    /// who is not an administrator acting as one) and one on a store that is closed to the customer
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they want to act as</param>
    /// <param name="storeId">Identifier of the store the session is for</param>
    protected virtual async Task EnsureCanImpersonateAsync(Customer owner, Customer customer, int storeId)
    {
        if (!await _permissionService.AuthorizeAsync(StandardPermission.Customers.CUSTOMERS_IMPERSONATION, owner))
            throw await RefusalAsync("Admin.AccessDenied.Description");

        if (customer == null || customer.Deleted)
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.CustomerNotFound");

        if (!customer.Active)
            throw await RefusalAsync("Admin.Customers.Customers.Impersonate.Inactive");

        if (!await _customerService.IsAdminAsync(owner) && await _customerService.IsAdminAsync(customer))
            throw await RefusalAsync("Admin.Customers.Customers.NonAdminNotImpersonateAsAdminError");

        //a closed store shows the customer one page only, without the link that finishes the session
        if ((await _settingService.LoadSettingAsync<StoreInformationSettings>(storeId)).StoreClosed
            && !await _permissionService.AuthorizeAsync(StandardPermission.PublicStore.ACCESS_CLOSED_STORE, customer))
        {
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.StoreClosed");
        }
    }

    /// <summary>
    /// Starts the session, as nop's own Impersonate button does. It takes effect on the next request
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they act as</param>
    protected virtual async Task StartImpersonationAsync(Customer owner, Customer customer)
    {
        //the owner is named on the log: when a link starts the session, the current customer is still a visitor
        await _customerActivityService.InsertActivityAsync(owner, "Impersonation.Started",
            string.Format(await _localizationService.GetResourceAsync("ActivityLog.Impersonation.Started.StoreOwner"), customer.Email, customer.Id), customer);
        await _customerActivityService.InsertActivityAsync(customer, "Impersonation.Started",
            string.Format(await _localizationService.GetResourceAsync("ActivityLog.Impersonation.Started.Customer"), owner.Email, owner.Id), owner);

        //ensure login is not required
        customer.RequireReLogin = false;
        await _customerService.UpdateCustomerAsync(customer);

        await _genericAttributeService.SaveAttributeAsync<int?>(owner, NopCustomerDefaults.ImpersonatedCustomerIdAttribute, customer.Id);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Starts acting as the customer of a return: at once when the return belongs to the current store, else through a
    /// link to the return's store
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the link to follow; null when the session has started on the current store
    /// </returns>
    /// <exception cref="NopException">The session is refused; the message is for the member of staff</exception>
    public virtual async Task<string> ImpersonateForReturnAsync(ReturnRequest returnRequest)
    {
        //somebody who already acts as an administrator would hand that administrator's sign-in to the link
        if (_workContext.OriginalCustomerIfImpersonated != null)
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.SessionOpen");

        var owner = await _workContext.GetCurrentCustomerAsync();
        var customer = await _customerService.GetCustomerByIdAsync(returnRequest.CustomerId);

        await EnsureCanImpersonateAsync(owner, customer, returnRequest.StoreId);

        //whatever an earlier link left behind belongs to a session that is over
        await _impersonationTokenRepository.DeleteAsync(record => record.OwnerId == owner.Id);

        var currentStore = await _storeContext.GetCurrentStoreAsync();

        if (currentStore.Id == returnRequest.StoreId)
        {
            await StartImpersonationAsync(owner, customer);

            return null;
        }

        var store = await _storeService.GetStoreByIdAsync(returnRequest.StoreId);

        if (string.IsNullOrWhiteSpace(store?.Url))
            throw await RefusalAsync("Plugins.CW.Core.Admin.Returns.Impersonate.StoreNotFound");

        var token = OrderApprovalTokenHelper.CreateToken();

        await _impersonationTokenRepository.InsertAsync(new ImpersonationToken
        {
            TokenHash = OrderApprovalTokenHelper.HashToken(token),
            OwnerId = owner.Id,
            CustomerId = customer.Id,
            StoreId = store.Id,
            OriginStoreId = currentStore.Id,
            ReturnRequestId = returnRequest.Id,
            CreatedOnUtc = DateTime.UtcNow
        });

        return $"{store.GetUrl()}{CWCoreDefaults.ImpersonationPath}/{token}";
    }

    /// <summary>
    /// Starts the session a link stands for: signs its owner in on the current store and makes them act as the customer
    /// </summary>
    /// <param name="token">The token from the link</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    /// <exception cref="NopException">The link is refused; the message is for the member of staff</exception>
    public virtual async Task ImpersonateByTokenAsync(string token)
    {
        var hash = OrderApprovalTokenHelper.HashToken(token);
        var store = await _storeContext.GetCurrentStoreAsync();

        var record = string.IsNullOrEmpty(hash)
            ? null
            : (await _impersonationTokenRepository.GetAllAsync(query => query.Where(item => item.TokenHash == hash))).FirstOrDefault();

        if (record == null
            || record.UsedOnUtc.HasValue
            || record.StoreId != store.Id
            || record.CreatedOnUtc.AddMinutes(LINK_LIFETIME_MINUTES) < DateTime.UtcNow)
        {
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");
        }

        //spent before anything else: a link that is refused below cannot be tried again, and of two requests at once only
        //one deletes the record
        if (await _impersonationTokenRepository.DeleteAsync(item => item.Id == record.Id) == 0)
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");

        var owner = await _customerService.GetCustomerByIdAsync(record.OwnerId);

        if (owner == null || owner.Deleted || !owner.Active || owner.RequireReLogin)
            throw await RefusalAsync("Plugins.CW.Core.Impersonation.LinkNotValid");

        var customer = await _customerService.GetCustomerByIdAsync(record.CustomerId);

        await EnsureCanImpersonateAsync(owner, customer, store.Id);

        //for this browser session only, whoever was signed in on this store before
        await _authenticationService.SignInAsync(owner, false);

        //kept again, as used, for the way back
        await _impersonationTokenRepository.InsertAsync(new ImpersonationToken
        {
            TokenHash = record.TokenHash,
            OwnerId = owner.Id,
            CustomerId = customer.Id,
            StoreId = record.StoreId,
            OriginStoreId = record.OriginStoreId,
            ReturnRequestId = record.ReturnRequestId,
            CreatedOnUtc = record.CreatedOnUtc,
            UsedOnUtc = DateTime.UtcNow
        });

        await StartImpersonationAsync(owner, customer);
    }

    /// <summary>
    /// Ends what a link left behind once nop has finished the session: the sign-in on the store it opened, and its record
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they acted as</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address of the return they came from; null when no link opened the session
    /// </returns>
    public virtual async Task<string> FinishImpersonationAsync(Customer owner, Customer customer)
    {
        var usedSinceUtc = DateTime.UtcNow.AddHours(-WAY_BACK_HOURS);

        var record = (await _impersonationTokenRepository.GetAllAsync(query => query
            .Where(item => item.OwnerId == owner.Id && item.CustomerId == customer.Id && item.UsedOnUtc >= usedSinceUtc)
            .OrderByDescending(item => item.Id))).FirstOrDefault();

        if (record == null)
            return null;

        await _impersonationTokenRepository.DeleteAsync(record);

        //the session can be finished on any store; only the one the link opened has a sign-in to end. It ends even when
        //the member of staff was signed in there before, so that no link leaves an administrator signed in behind it
        var store = await _storeContext.GetCurrentStoreAsync();

        if (record.StoreId == store.Id)
            await _authenticationService.SignOutAsync();

        var originStore = await _storeService.GetStoreByIdAsync(record.OriginStoreId);

        return string.IsNullOrWhiteSpace(originStore?.Url)
            ? null
            : $"{originStore.GetUrl()}Admin/ReturnRequest/Edit/{record.ReturnRequestId}";
    }

    #endregion
}