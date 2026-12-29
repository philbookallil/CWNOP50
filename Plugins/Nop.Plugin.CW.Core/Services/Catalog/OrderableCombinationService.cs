using Nop.Core.Domain.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Common;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// The combinations of a product that can be ordered, kept in a generic attribute of the product
/// </summary>
public class OrderableCombinationService : IOrderableCombinationService
{
    #region Constants

    /// <summary>Generic attribute of a product: the identifiers of its combinations that can be ordered</summary>
    protected const string OrderableCombinationsAttribute = "CW.OrderableCombinations";

    /// <summary>The value of an empty list: without a row every choice can be ordered</summary>
    protected const string NoCombination = "none";

    #endregion

    #region Fields

    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IProductAttributeParser _productAttributeParser;
    protected readonly IProductAttributeService _productAttributeService;

    #endregion

    #region Ctor

    public OrderableCombinationService(IGenericAttributeService genericAttributeService,
        IProductAttributeParser productAttributeParser,
        IProductAttributeService productAttributeService)
    {
        _genericAttributeService = genericAttributeService;
        _productAttributeParser = productAttributeParser;
        _productAttributeService = productAttributeService;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<IReadOnlySet<int>> GetOrderableCombinationIdsAsync(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        var stored = await _genericAttributeService.GetAttributeAsync<string>(product, OrderableCombinationsAttribute);

        if (string.IsNullOrEmpty(stored))
            return null;

        return stored == NoCombination ? new HashSet<int>() : stored.Split(',').Select(int.Parse).ToHashSet();
    }

    /// <inheritdoc />
    public virtual async Task<bool> SetOrderableCombinationsAsync(Product product, IEnumerable<int> combinationIds)
    {
        var ids = combinationIds?.ToHashSet();
        var current = await GetOrderableCombinationIdsAsync(product);

        if (ids == null ? current == null : current != null && current.SetEquals(ids))
            return false;

        //nop deletes an attribute saved without a value
        var value = ids == null ? null : ids.Count == 0 ? NoCombination : string.Join(',', ids.Order());
        await _genericAttributeService.SaveAttributeAsync(product, OrderableCombinationsAttribute, value);

        return true;
    }

    /// <inheritdoc />
    public virtual async Task<bool> CanBeOrderedAsync(Product product, string attributesXml)
    {
        var orderableIds = await GetOrderableCombinationIdsAsync(product);
        if (orderableIds == null)
            return true;

        //a product without combinations has no variants to choose between
        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);
        if (combinations.Count == 0)
            return true;

        var chosen = await _productAttributeParser.FindProductAttributeCombinationAsync(product, attributesXml);
        if (chosen != null)
            return orderableIds.Contains(chosen.Id);

        //a combination without options is the product itself, and nop finds it for no choice
        foreach (var combination in combinations.Where(combination => orderableIds.Contains(combination.Id)))
            if ((await _productAttributeParser.ParseProductAttributeMappingsAsync(combination.AttributesXml)).Count == 0)
                return true;

        return false;
    }

    #endregion
}
