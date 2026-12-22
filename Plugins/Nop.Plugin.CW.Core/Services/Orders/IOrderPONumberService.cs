using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of a whole order, kept in one of nop's checkout attributes
/// </summary>
public interface IOrderPONumberService
{
    #region Attribute

    /// <summary>
    /// Gets the checkout attributes a store can use for the PO number
    /// </summary>
    /// <param name="storeId">Store identifier; 0 for the attributes of every store</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the attributes, in their display order
    /// </returns>
    Task<IList<CheckoutAttribute>> GetUsableAttributesAsync(int storeId);

    /// <summary>
    /// Gets the checkout attribute that holds the PO number of a store's orders
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the attribute; null when the store uses none
    /// </returns>
    Task<CheckoutAttribute> GetAttributeAsync(int storeId);

    #endregion

    #region Checkout

    /// <summary>
    /// Whether a customer can leave a required number for the approver: the store lets the approver enter it, and a branch
    /// or department approval rule covers the customer
    /// </summary>
    /// <param name="customerId">The customer placing the order</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains true when they can
    /// </returns>
    Task<bool> CanLeaveForApproverAsync(int customerId, int storeId);

    /// <summary>
    /// Fills in the number of a cart from the one packname it is for. What the customer typed is kept.
    /// </summary>
    /// <param name="customer">The customer placing the order</param>
    /// <param name="storeId">Store identifier</param>
    /// <param name="cart">The cart shown</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task PrefillAsync(Customer customer, int storeId, IList<ShoppingCartItem> cart);

    /// <summary>
    /// Forgets what was filled in, once the cart's checkout attributes are cleared
    /// </summary>
    /// <param name="customer">The customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    Task ForgetPrefillAsync(Customer customer, int storeId);

    #endregion

    #region Orders

    /// <summary>
    /// Gets the PO number of an order
    /// </summary>
    /// <param name="order">The order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the number; null when the order has none or its store uses none
    /// </returns>
    Task<string> GetOrderPONumberAsync(Order order);

    /// <summary>
    /// Puts the PO number of an order in the checkout attributes of the order that replaces its items; takes a number out
    /// when the original has none
    /// </summary>
    /// <param name="originalOrder">The order the items were returned from</param>
    /// <param name="checkoutAttributesXml">The replacement order's checkout attributes</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the checkout attributes; as given when the store uses no PO number
    /// </returns>
    Task<string> CopyOrderPONumberAsync(Order originalOrder, string checkoutAttributesXml);

    #endregion

    #region Approver

    /// <summary>
    /// Gets the PO number of an order as its approver sees it
    /// </summary>
    /// <param name="order">The order</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the entry; null when the order's store uses no PO number
    /// </returns>
    Task<OrderPONumberEntry> GetApproverEntryAsync(Order order);

    /// <summary>
    /// Puts the number an approver entered on an order. The order is changed, not saved. An empty entry keeps the number
    /// the order has.
    /// </summary>
    /// <param name="order">The order</param>
    /// <param name="poNumber">The number entered</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains what happened
    /// </returns>
    Task<OrderPONumberResult> SetByApproverAsync(Order order, string poNumber);

    #endregion
}
