namespace Nop.Plugin.CW.Core.Domain.Customers;

public static class ExtendedCustomerAttributeNames
{
    public static string ImpersonationOriginStore = "ImpersonationOriginStore";
    public static string ImpersonationToken = "CW_ImpersonationToken";

    /// <summary>
    /// The packname created switched off for the customer while their account was not active; it is switched on, and the
    /// attribute removed, the first time the account is seen active
    /// </summary>
    public static string PackNameAwaitsAccount = "CW_PackNameAwaitsAccount";

    /// <summary>
    /// The PO number the checkout filled in last from the packname ordered for, by store: it tells a number the customer
    /// typed from one that follows the packname. Removed with the checkout attributes once the order is placed
    /// </summary>
    public static string OrderPONumberPrefill = "CW_OrderPONumberPrefill";
}
