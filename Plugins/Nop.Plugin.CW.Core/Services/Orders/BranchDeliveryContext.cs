namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Carries the branch delivery of nop's checkout through one request: BranchDeliveryCheckoutFilter sets it, the checkout
/// models and the view lookup read it. Scoped: one per request.
/// </summary>
public class BranchDeliveryContext
{
    /// <summary>Where the order goes; null when the customer chooses the address</summary>
    public BranchDelivery Delivery { get; set; }
}
