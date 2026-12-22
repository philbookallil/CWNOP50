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
}
