using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.BusinessLogic;

/// <summary>
/// Lets a member of staff act as the customer of a return to finish its exchange, on this store or on the customer's own
/// </summary>
public interface ICustomersLogic
{
    /// <summary>
    /// Starts acting as the customer of a return: at once when the return belongs to the current store, else through a
    /// link to the return's store
    /// </summary>
    /// <param name="returnRequest">Return request</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the link to follow; null when the session has started on the current store
    /// </returns>
    /// <exception cref="Nop.Core.NopException">The session is refused; the message is for the member of staff</exception>
    Task<string> ImpersonateForReturnAsync(ReturnRequest returnRequest);

    /// <summary>
    /// Starts the session a link stands for: signs its owner in on the current store and makes them act as the customer
    /// </summary>
    /// <param name="token">The token from the link</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    /// <exception cref="Nop.Core.NopException">The link is refused; the message is for the member of staff</exception>
    Task ImpersonateByTokenAsync(string token);

    /// <summary>
    /// Ends what a link left behind once nop has finished the session: the sign-in on the store it opened, and its record
    /// </summary>
    /// <param name="owner">The member of staff</param>
    /// <param name="customer">The customer they acted as</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the address of the return they came from; null when no link opened the session
    /// </returns>
    Task<string> FinishImpersonationAsync(Customer owner, Customer customer);
}