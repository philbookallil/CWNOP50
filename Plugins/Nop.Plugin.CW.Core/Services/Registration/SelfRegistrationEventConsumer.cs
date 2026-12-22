using Nop.Core.Domain.Customers;
using Nop.Services.Events;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// Applies the registration form's branch, department and subsidy once nop has registered the customer. The manager's
/// Add packname form and the packname import publish the same event; only the storefront form leaves a choice in the
/// context, so only it is acted on. nop's publisher logs an exception here and lets the registration finish: the
/// customer is then registered without a branch.
/// </summary>
public class SelfRegistrationEventConsumer : IConsumer<CustomerRegisteredEvent>
{
    #region Fields

    protected readonly ISelfRegistrationService _selfRegistrationService;
    protected readonly SelfRegistrationContext _selfRegistrationContext;

    #endregion

    #region Ctor

    public SelfRegistrationEventConsumer(ISelfRegistrationService selfRegistrationService,
        SelfRegistrationContext selfRegistrationContext)
    {
        _selfRegistrationService = selfRegistrationService;
        _selfRegistrationContext = selfRegistrationContext;
    }

    #endregion

    #region Methods

    public async Task HandleEventAsync(CustomerRegisteredEvent eventMessage)
    {
        var choice = _selfRegistrationContext.Choice;

        if (choice == null)
            return;

        //applied once, to the customer this request registers
        _selfRegistrationContext.Choice = null;

        await _selfRegistrationService.ApplyAsync(eventMessage.Customer, choice);
    }

    #endregion
}
