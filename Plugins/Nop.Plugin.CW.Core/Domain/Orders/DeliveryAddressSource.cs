namespace Nop.Plugin.CW.Core.Domain.Orders;

/// <summary>
/// Where the delivery address of a packname order's destination was chosen from at checkout
/// </summary>
/// <remarks>
/// Stored as an int on the destination row, so a value keeps its number once rows carry it.
/// </remarks>
public enum DeliveryAddressSource
{
    /// <summary>
    /// Not recorded: a destination saved before the source was kept, or one with no delivery address
    /// </summary>
    None = 0,

    /// <summary>
    /// An address of the branch of the packname's list
    /// </summary>
    Branch = 1,

    /// <summary>
    /// One of the packname's own addresses
    /// </summary>
    PackName = 2,

    /// <summary>
    /// An address of the customer account the packname is linked to
    /// </summary>
    PackNameCustomer = 3
}
