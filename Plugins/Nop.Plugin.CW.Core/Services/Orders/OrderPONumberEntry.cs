namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The PO number of an order as its approver sees it
/// </summary>
/// <param name="Name">The checkout attribute's name, in the current language</param>
/// <param name="PONumber">The number the order has; null when none</param>
/// <param name="CanEnter">Whether the approver can enter or correct it</param>
/// <param name="Required">Whether the order must have a number</param>
/// <param name="MaxLength">The longest number that can be entered</param>
public record OrderPONumberEntry(string Name, string PONumber, bool CanEnter, bool Required, int MaxLength);
