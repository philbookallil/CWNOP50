using Nop.Core.Domain.Catalog;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// The combinations of a product that can be ordered, for a product whose variants are kept by another system
/// </summary>
/// <remarks>
/// nop sells every choice of a product's options, also one that no combination has, unless its stock is tracked per
/// combination. Stock cannot say that a variant is no longer sold: a cancelled order or a return puts units back, and the
/// variant would be on sale again. A product without a list is sold as nop sells it.
/// </remarks>
public interface IOrderableCombinationService
{
    /// <summary>
    /// Gets the combinations of a product that can be ordered
    /// </summary>
    /// <param name="product">Product</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the combination identifiers; null when the product has no list
    /// </returns>
    Task<IReadOnlySet<int>> GetOrderableCombinationIdsAsync(Product product);

    /// <summary>
    /// Sets the combinations of a product that can be ordered; every other choice of its options no longer can
    /// </summary>
    /// <param name="product">Product</param>
    /// <param name="combinationIds">Combination identifiers, empty when no choice can be ordered; null to remove the list</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains whether the list changed
    /// </returns>
    Task<bool> SetOrderableCombinationsAsync(Product product, IEnumerable<int> combinationIds);

    /// <summary>
    /// Whether a complete choice of a product's options can be ordered
    /// </summary>
    /// <param name="product">Product</param>
    /// <param name="attributesXml">The options chosen, in XML format</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains whether it can be ordered
    /// </returns>
    Task<bool> CanBeOrderedAsync(Product product, string attributesXml);
}
