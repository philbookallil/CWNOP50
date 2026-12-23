using Nop.Core.Domain.Common;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Where an order without a packname goes in a store that delivers those only to the customer's branch
/// </summary>
/// <param name="Address">The customer's own copy of the branch's address</param>
/// <param name="BranchName">The branch's name</param>
public record BranchDelivery(Address Address, string BranchName);
