using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Data;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Media;

namespace Nop.Plugin.CW.Core.Services.Catalog;

/// <summary>
/// nop's product attribute parser, finding a line's combination without the checkboxes no combination is made of
/// </summary>
public class ProductAttributeParserOverride : ProductAttributeParser
{
    #region Ctor

    public ProductAttributeParserOverride(ICurrencyService currencyService,
        IDownloadService downloadService,
        ILocalizationService localizationService,
        IProductAttributeService productAttributeService,
        IRepository<ProductAttributeValue> productAttributeValueRepository,
        IWorkContext workContext) : base(currencyService,
            downloadService,
            localizationService,
            productAttributeService,
            productAttributeValueRepository,
            workContext)
    {
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The options of a line that are in none of the product's combinations
    /// </summary>
    /// <param name="selectedMappingIds">The mapping ids of the line's options</param>
    /// <param name="combinationMappingIds">The mapping ids of each of the product's combinations</param>
    /// <returns>The line's mapping ids that no combination has</returns>
    internal static ISet<int> FindOptionsOutsideCombinations(IEnumerable<int> selectedMappingIds, IEnumerable<IEnumerable<int>> combinationMappingIds)
    {
        ArgumentNullException.ThrowIfNull(selectedMappingIds);
        ArgumentNullException.ThrowIfNull(combinationMappingIds);

        var inCombinations = combinationMappingIds.SelectMany(mappingIds => mappingIds).ToHashSet();

        return selectedMappingIds.Where(mappingId => !inCombinations.Contains(mappingId)).ToHashSet();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Finds a line's combination as nop does, leaving out the checkboxes that are in none of the product's combinations
    /// </summary>
    /// <remarks>
    /// nop matches a combination only when the line has exactly the combination's options, so a checkbox that no
    /// combination is made of (an "add a name" checkbox beside the size and colour of a variant) makes every line that
    /// ticks it match no combination: the line would lose the combination's price, SKU, stock and picture, and the Odoo
    /// variant it is for. Leaving such checkboxes out finds the combination the rest of the line selects. Only
    /// checkboxes: a dropdown, radio list or colour that no combination has yet is a new variant dimension, and nop's
    /// admin (generate combinations, add a combination) relies on it matching nothing. A product without combinations
    /// finds none, as in nop. Applied only when non-combinable options are ignored (nop's default); a caller comparing
    /// every option gets nop's answer. The price of a checkbox left out is added to the combination's price by the cart
    /// (ShoppingCartOverrideService.GetUnitPriceAsync).
    /// </remarks>
    /// <param name="product">Product</param>
    /// <param name="attributesXml">The line's attributes in XML format</param>
    /// <param name="ignoreNonCombinableAttributes">Whether non-combinable attributes are ignored</param>
    /// <returns>A task that represents the asynchronous operation; the task result is the combination, or null</returns>
    public override async Task<ProductAttributeCombination> FindProductAttributeCombinationAsync(Product product,
        string attributesXml, bool ignoreNonCombinableAttributes = true)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (!ignoreNonCombinableAttributes || string.IsNullOrEmpty(attributesXml))
            return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);

        // A line that ticks no checkbox is nop's question as it is
        var checkboxes = (await ParseProductAttributeMappingsAsync(attributesXml))
            .Where(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes)
            .ToList();
        if (checkboxes.Count == 0)
            return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);

        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);
        if (combinations.Count == 0)
            return null;

        var outside = FindOptionsOutsideCombinations(checkboxes.Select(mapping => mapping.Id),
            combinations.Select(combination => ParseAttributeIds(combination.AttributesXml)));

        foreach (var mapping in checkboxes.Where(mapping => outside.Contains(mapping.Id)))
            attributesXml = RemoveProductAttribute(attributesXml, mapping);

        return await base.FindProductAttributeCombinationAsync(product, attributesXml, ignoreNonCombinableAttributes);
    }

    #endregion
}
