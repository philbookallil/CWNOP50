namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// What happened to a PO number entered by the approver
/// </summary>
public enum OrderPONumberResult
{
    /// <summary>
    /// The order keeps what it had: nothing new was entered, or the store does not let the approver enter it
    /// </summary>
    Unchanged = 0,

    /// <summary>
    /// The order has the new number; it is still to be saved
    /// </summary>
    Changed = 10,

    /// <summary>
    /// The order must have a number and has none
    /// </summary>
    Required = 20,

    /// <summary>
    /// The number is shorter or longer than the checkout attribute allows
    /// </summary>
    Invalid = 30
}
