using Nop.Core.Domain.Customers;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The branch, department and subsidy a person picks when registering on the storefront
/// </summary>
public interface ISelfRegistrationService
{
    /// <summary>
    /// Gets what the store's registration form offers
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the options; IsOffered is false when the store has no active branch
    /// </returns>
    Task<SelfRegistrationOptions> GetOptionsAsync(int storeId);

    /// <summary>
    /// Checks a posted choice against what the store's form offers, and the name of the packname it would create against
    /// the branch's list
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <param name="choice">What was posted; fields left out are 0</param>
    /// <param name="packNameName">The name the customer's packname would get</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the errors, and the choice to apply
    /// </returns>
    Task<SelfRegistrationValidation> ValidateAsync(int storeId, SelfRegistrationChoice choice, string packNameName);

    /// <summary>
    /// Applies a checked choice to a customer nop has just registered, in one transaction: the branch link, the packname
    /// the store gives branch customers, its department, and the subsidy
    /// </summary>
    /// <param name="customer">The registered customer</param>
    /// <param name="choice">The checked choice (SelfRegistrationValidation.Choice)</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task ApplyAsync(Customer customer, SelfRegistrationChoice choice);
}
