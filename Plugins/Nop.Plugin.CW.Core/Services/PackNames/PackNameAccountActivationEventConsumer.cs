using Nop.Core.Domain.Customers;
using Nop.Core.Events;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Events;
using Nop.Services.Localization;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Core.Services.PackNames;

/// <summary>
/// Switches on the packname created switched off for a customer whose account was not active, once the account is: an
/// administrator approved the registration or ticked Active on the customer page, or the customer followed the e-mail
/// validation link
/// </summary>
/// <remarks>
/// nop publishes its activated event only for the e-mail link and an external sign-in, never when an administrator
/// activates the account, so every update of a customer is read. The customer's generic attribute names the packname
/// that waits. The wait ends when the packname is switched on, by this consumer or by anyone while the account still
/// waits, or when the account is active and the packname can no longer be switched on; a packname switched off after
/// that stays off. The attribute is removed only after the packname is saved, so a save that fails is tried again at
/// the customer's next update.
/// </remarks>
public class PackNameAccountActivationEventConsumer : IConsumer<EntityUpdatedEvent<Customer>>,
    IConsumer<EntityUpdatedEvent<PackName>>
{
    #region Fields

    protected readonly ICustomerActivityService _customerActivityService;
    protected readonly ICustomerService _customerService;
    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IPackNameService _packNameService;

    #endregion

    #region Ctor

    public PackNameAccountActivationEventConsumer(ICustomerActivityService customerActivityService,
        ICustomerService customerService,
        IGenericAttributeService genericAttributeService,
        ILocalizationService localizationService,
        IPackNameService packNameService)
    {
        _customerActivityService = customerActivityService;
        _customerService = customerService;
        _genericAttributeService = genericAttributeService;
        _localizationService = localizationService;
        _packNameService = packNameService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Ends the customer's wait
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    protected virtual async Task EndWaitAsync(Customer customer)
    {
        await _genericAttributeService.SaveAttributeAsync<int?>(customer, ExtendedCustomerAttributeNames.PackNameAwaitsAccount, null);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Handles a customer being updated: an account seen active switches on the packname that waits for it
    /// </summary>
    /// <param name="eventMessage">The event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task HandleEventAsync(EntityUpdatedEvent<Customer> eventMessage)
    {
        var customer = eventMessage.Entity;

        //nop's permanent delete saves the customer as deleted, and an account still waiting leaves its packname off
        if (customer == null || !customer.Active || customer.Deleted)
            return;

        var packNameId = await _genericAttributeService.GetAttributeAsync<int>(customer, ExtendedCustomerAttributeNames.PackNameAwaitsAccount);

        if (packNameId == 0)
            return;

        var packName = await _packNameService.GetPackNameByIdAsync(packNameId);

        //while the account waited the packname may have been deleted or linked to someone else
        if (packName != null && !packName.Deleted && packName.CustomerId == customer.Id && !packName.Active)
        {
            packName.Active = true;
            await _packNameService.UpdatePackNameAsync(packName);

            //logged against the customer: on the e-mail link the visitor is a guest
            await _customerActivityService.InsertActivityAsync(customer, "EditPackName",
                string.Format(await _localizationService.GetResourceAsync("Plugins.CW.Core.ActivityLog.EditPackName"), packName.Name), packName);
        }

        await EndWaitAsync(customer);
    }

    /// <summary>
    /// Handles a packname being updated: a waiting packname switched on, by anyone, waits no more
    /// </summary>
    /// <param name="eventMessage">The event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task HandleEventAsync(EntityUpdatedEvent<PackName> eventMessage)
    {
        var packName = eventMessage.Entity;

        if (packName == null || !packName.Active || packName.Deleted || packName.CustomerId is not int customerId)
            return;

        var waitingId = await _genericAttributeService.GetAttributeAsync<Customer, int>(customerId, ExtendedCustomerAttributeNames.PackNameAwaitsAccount);

        if (waitingId != packName.Id)
            return;

        var customer = await _customerService.GetCustomerByIdAsync(customerId);

        if (customer != null)
            await EndWaitAsync(customer);
    }

    #endregion
}
