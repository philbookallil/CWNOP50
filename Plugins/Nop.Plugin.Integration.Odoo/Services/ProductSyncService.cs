using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Seo;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Media;
using Nop.Services.Seo;
using Nop.Services.Stores;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Nop.Data;

namespace Nop.Plugin.Integration.Odoo.Services;

public class ProductSyncService : IProductSyncService
{
    #region Fields

    private readonly IProductService _productService;
    private readonly IPictureService _pictureService;
    private readonly IProductAttributeService _productAttributeService;
    private readonly ICategoryService _categoryService;
    private readonly IUrlRecordService _urlRecordService;
    private readonly IStoreMappingService _storeMappingService;
    private readonly IOdooLogService _odooLog;
    private readonly ISpecificationAttributeService _specificationAttributeService;
    private readonly IOdooApiService _odooApiService;
    private readonly IOdooStoreMapService _storeMapService;
    private readonly IMultiStoreService _multiStoreService;
    private readonly IAclOverrideService _aclService;
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IRepository<Product> _productRepository;
    private readonly IProductAttributeParser _productAttributeParser;
    private readonly IOdooProductTaxService _productTaxService;
    private readonly IOrderableCombinationService _orderableCombinationService;
    private readonly OdooSettings _settings;

    /// <summary>
    /// Prefix of the Odoo link kept in <c>ManufacturerPartNumber</c>: <c>ODOO_{template id}</c> on a product,
    /// <c>ODOO_{product.product id}</c> on a combination. It is the match key, ahead of SKU.
    /// </summary>
    private const string OdooLinkPrefix = OdooConstants.OdooLinkPrefix;

    /// <summary>Per-run lookup of Odoo link (<c>ODOO_{template id}</c>) → nop product id, loaded once.</summary>
    private Dictionary<string, int> _productIdByOdooLink = new();

    /// <summary>Per-run lookup of Odoo departments by id (for product→department ACL).</summary>
    private Dictionary<int, OdooDepartmentResponse> _odooDeptById = new();

    /// <summary>
    /// Per-run lookup of Odoo store id → nop store id, loaded once so resolving a product's stores
    /// does not query the mapping table per store per product.
    /// </summary>
    private Dictionary<int, int> _nopStoreIdByOdooStoreId = new();

    /// <summary>
    /// The ids of the active Odoo stores, loaded at the start of each run.
    /// </summary>
    private HashSet<int> _activeOdooStoreIds = new();

    /// <summary>
    /// What gives each product its tax, read from Odoo and nop at the start of each run.
    /// </summary>
    private OdooProductTaxRules _taxRules;

    /// <summary>
    /// The products of the run that have no sales tax in Odoo, for the line that names them in the log.
    /// </summary>
    private readonly List<string> _untaxedProductNames = new();

    /// <summary>
    /// The product attribute that carries Odoo's print name (<see cref="OdooSettings.PrintNameProductAttributeId"/>),
    /// checked at the start of each run; 0 when print names are not synced.
    /// </summary>
    private int _printNameAttributeId;

    /// <summary>
    /// The product attribute of the "add a name" checkbox of an optional print name
    /// (<see cref="OdooSettings.PrintNameChoiceProductAttributeId"/>), checked at the start of each run; 0 when an
    /// optional print name is a plain text box.
    /// </summary>
    private int _printNameChoiceAttributeId;

    /// <summary>
    /// The Odoo attributes the companies name as their print-name attribute, loaded at the start of each run while a
    /// print-name attribute is set: the attribute step makes no specification from them for a product with a print name.
    /// </summary>
    private readonly HashSet<int> _odooPrintNameAttributeIds = new();

    /// <summary>
    /// The nop specification attributes made from those Odoo attributes: the print-name step removes a product's rows
    /// of them where the product has a print name.
    /// </summary>
    private readonly HashSet<int> _printNameSpecificationAttributeIds = new();

    /// <summary>Per-run cache: Odoo department id → resolved nop department (null = unresolved).</summary>
    private readonly Dictionary<int, Department> _nopDepartmentCache = new();

    /// <summary>
    /// Generic-attribute key storing the product's last synced Odoo change marker
    /// (<c>estore_sync_revision|write_date|tax|variants</c>, see <see cref="GetSyncMarker"/>).
    /// </summary>
    private const string OdooProductSyncMarkerAttribute = "Odoo.ProductSyncMarker";

    /// <summary>
    /// The marker of a product whose sync has started and not finished: it matches no product, so the next run syncs it again.
    /// </summary>
    private const string UnfinishedSyncMarker = "unfinished";

    /// <summary>
    /// Generic-attribute key storing what the sync knows of a product's main image, see <see cref="MainImageRecord"/>.
    /// </summary>
    private const string OdooMainImageAttribute = "Odoo.MainImageFingerprint";

    /// <summary>
    /// Generic-attribute key storing which nop category the sync gave a product, see <see cref="CategoryRecord"/>.
    /// </summary>
    private const string OdooCategoryAttribute = "Odoo.Category";

    #endregion

    #region Ctor
    public ProductSyncService(
        IProductService productService,
        IStoreMappingService storeMappingService,
        IOdooLogService odooLogService,
        IProductAttributeService productAttributeService,
        IPictureService pictureService,
        ICategoryService categoryService,
        IUrlRecordService urlRecordService,
        ISpecificationAttributeService specificationAttributeService,
        IOdooApiService odooApiService,
        IOdooStoreMapService storeMapService,
        IMultiStoreService multiStoreService,
        IAclOverrideService aclService,
        IGenericAttributeService genericAttributeService,
        IRepository<Product> productRepository,
        IProductAttributeParser productAttributeParser,
        IOdooProductTaxService productTaxService,
        IOrderableCombinationService orderableCombinationService,
        OdooSettings settings)
    {
        _productService = productService;
        _storeMappingService = storeMappingService;
        _odooLog = odooLogService;
        _productAttributeService = productAttributeService;
        _pictureService = pictureService;
        _categoryService = categoryService;
        _urlRecordService = urlRecordService;
        _specificationAttributeService = specificationAttributeService;
        _odooApiService = odooApiService;
        _storeMapService = storeMapService;
        _multiStoreService = multiStoreService;
        _aclService = aclService;
        _genericAttributeService = genericAttributeService;
        _productRepository = productRepository;
        _productAttributeParser = productAttributeParser;
        _productTaxService = productTaxService;
        _orderableCombinationService = orderableCombinationService;
        _settings = settings;
    }
    #endregion

    #region Utilities

    #region Product sync

    /// <summary>
    /// Unpublishes NOP products whose Odoo template is archived. Never soft-deletes: a deleted
    /// product is invisible to <c>GetProductBySkuAsync</c>, so reactivating it in Odoo would create a
    /// duplicate. The stored sync marker is cleared so a reactivated product is fully re-synced.
    /// Adds to <paramref name="tally"/>: Updated when unpublished, Skipped when already unpublished or
    /// failed. Archived templates that are not in NOP are not counted.
    /// </summary>
    private async Task UnpublishArchivedProductsAsync(int logEventId, SyncTally tally)
    {
        const int pageSize = 200;
        var offset = 0;
        var unpublished = 0;

        while (true)
        {
            var archived = await _odooApiService.FetchArchivedProductsAsync(pageSize, offset);
            if (archived.Count == 0)
                break;

            await LogUnreadableProductsAsync(logEventId, archived, tally);

            foreach (var odooProduct in archived.Records)
            {
                var outcome = SyncOutcome.Skipped;
                var counted = false;
                try
                {
                    var sku = GetOdooSku(odooProduct);
                    var (product, _) = await FindExistingProductAsync(odooProduct);
                    if (product == null)
                        continue;

                    counted = true;

                    // Force a full re-sync if the product is reactivated in Odoo later.
                    await _genericAttributeService.SaveAttributeAsync<string>(product, OdooProductSyncMarkerAttribute, null);

                    if (!product.Published)
                        continue;

                    product.Published = false;
                    await _productService.UpdateProductAsync(product);
                    unpublished++;

                    await _odooLog.InformationAsync(
                        $"Unpublished product '{product.Name}' (SKU {sku}, ID {product.Id}) — archived in Odoo.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                    outcome = SyncOutcome.Updated;
                }
                catch (Exception ex)
                {
                    counted = true;
                    await _odooLog.ErrorAsync($"Error unpublishing archived Odoo product {odooProduct.Id}: {ex.Message}",
                        logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id);
                }
                finally
                {
                    if (counted)
                        tally.Add(outcome);
                }
            }

            if (archived.Count < pageSize)
                break;

            offset += pageSize;
        }

        if (unpublished > 0)
            await _odooLog.InformationAsync($"Unpublished {unpublished} product(s) archived in Odoo.",
                logEventId, entityType: "ProductSync");
    }

    /// <summary>
    /// Logs each product on <paramref name="page"/> that Odoo returned in a shape the plugin cannot
    /// read, and counts it as Skipped — the rest of the page has already been synced without it.
    /// </summary>
    private async Task LogUnreadableProductsAsync(int logEventId, OdooRecordPage<OdooProductResponse> page, SyncTally tally)
    {
        foreach (var error in page.Errors)
        {
            var product = error.OdooId is { } id ? $"Odoo product {id}" : "An Odoo product (id unreadable)";
            await _odooLog.ErrorAsync(
                $"{product} could not be read and was skipped: {error.Message}",
                logEventId, entityType: "Product", odooEntityId: error.OdooId);

            tally.Add(SyncOutcome.Skipped);
        }
    }

    /// <summary>
    /// The NOP SKU for an Odoo template: its default_code, else its Odoo id.
    /// </summary>
    private static string GetOdooSku(OdooProductResponse odooProduct) =>
        !string.IsNullOrWhiteSpace(odooProduct.DefaultCode) ? odooProduct.DefaultCode : odooProduct.Id.ToString();

    /// <summary>
    /// The Odoo link kept in <c>ManufacturerPartNumber</c>: <c>ODOO_{id}</c> (template id on a product,
    /// product.product id on a combination).
    /// </summary>
    private static string OdooLink(int odooId) => OdooLinkPrefix + odooId;

    /// <summary>
    /// Loads every non-deleted product carrying an Odoo link, as link → product id, in one query.
    /// If two products carry the same link, the older one wins.
    /// </summary>
    private async Task<Dictionary<string, int>> LoadOdooLinkedProductsAsync()
    {
        var linked = await _productRepository.Table
            .Where(p => !p.Deleted && p.ManufacturerPartNumber != null && p.ManufacturerPartNumber.StartsWith(OdooLinkPrefix))
            .Select(p => new { p.Id, p.ManufacturerPartNumber })
            .ToListAsync();

        return linked
            .GroupBy(p => p.ManufacturerPartNumber, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Min(p => p.Id), StringComparer.Ordinal);
    }

    /// <summary>
    /// Finds the NOP product for an Odoo template: by its Odoo link first, else by SKU — but never a
    /// product already linked to a different template (two templates sharing a code stay two products).
    /// </summary>
    /// <returns>The product, or null; and, when the SKU match was refused, the other template's link.</returns>
    private async Task<(Product Product, string SkuTakenBy)> FindExistingProductAsync(OdooProductResponse odooProduct)
    {
        var link = OdooLink(odooProduct.Id);

        if (_productIdByOdooLink.TryGetValue(link, out var linkedId))
        {
            var linked = await _productService.GetProductByIdAsync(linkedId);
            if (linked is { Deleted: false })
                return (linked, null);
        }

        var bySku = await _productService.GetProductBySkuAsync(GetOdooSku(odooProduct));
        if (bySku == null)
            return (null, null);

        var otherLink = bySku.ManufacturerPartNumber;
        if (!string.IsNullOrEmpty(otherLink)
            && otherLink.StartsWith(OdooLinkPrefix, StringComparison.Ordinal)
            && !string.Equals(otherLink, link, StringComparison.Ordinal))
            return (null, otherLink);

        return (bySku, null);
    }

    /// <summary>
    /// Whether a product is on at least one active Odoo store, which is what publishes it.
    /// </summary>
    internal static bool IsOnActiveStore(IEnumerable<int> productStoreIds, ICollection<int> activeStoreIds) =>
        productStoreIds?.Any(activeStoreIds.Contains) ?? false;

    /// <summary>
    /// Whether a product synced from Odoo is shipped: every product but a service. Its weight does not decide it: Odoo's
    /// products often have none, and the eStore's shipping methods do not charge by weight.
    /// </summary>
    /// <param name="odooType">The template's <c>type</c>: <c>consu</c> (goods), <c>service</c> or <c>combo</c>; null when not read</param>
    internal static bool IsShipped(string odooType) =>
        !string.Equals(odooType, "service", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Unpublishes a product that is on no active Odoo store, and clears its sync marker so that it is fully synced
    /// again when it is put back on one or its store is reactivated. A product not in NOP yet is not created.
    /// </summary>
    private async Task<SyncOutcome> UnpublishProductOnNoStoreAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        if (product == null)
            return SyncOutcome.Skipped;

        await _genericAttributeService.SaveAttributeAsync<string>(product, OdooProductSyncMarkerAttribute, null);
        if (!product.Published)
            return SyncOutcome.Skipped;

        product.Published = false;
        await _productService.UpdateProductAsync(product);
        await _odooLog.InformationAsync(
            $"Unpublished product '{product.Name}' (ID {product.Id}): it is on no active Odoo store.",
            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

        return SyncOutcome.Updated;
    }

    /// <summary>
    /// Synchronizes an Odoo product with the local product database, updating or creating records as needed.
    /// </summary>
    /// <param name="odooProduct">The Odoo product data to synchronize.</param>
    /// <returns>What happened to the product, for the run's totals.</returns>
    private async Task<SyncOutcome> SyncOdooProductAsync(int logEventId, OdooProductResponse odooProduct)
    {
        try
        {
            if (odooProduct == null)
            {
                await _odooLog.WarningAsync("Cannot sync product - OdooProductResponse is null", logEventId, entityType: "Product");
                return SyncOutcome.Skipped;
            }

            if (string.IsNullOrWhiteSpace(odooProduct.DisplayName) && string.IsNullOrWhiteSpace(odooProduct.Name))
            {
                await _odooLog.WarningAsync($"Skipped product (ID: {odooProduct.Id}) - Product name is required.", logEventId,
                    entityType: "Product", odooEntityId: odooProduct.Id);
                return SyncOutcome.Skipped;
            }

            var odooSku = GetOdooSku(odooProduct);

            // Find the product by its Odoo link first, then by SKU
            var (existingProduct, skuTakenBy) = await FindExistingProductAsync(odooProduct);
            if (skuTakenBy != null)
                await _odooLog.WarningAsync(
                    $"SKU {odooSku} is already used by a product linked to another Odoo template ({skuTakenBy}); creating a separate product for Odoo template {odooProduct.Id}.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);

            // A product is published while it is on an active store; on none, nobody may see it.
            if (!IsOnActiveStore(odooProduct.StoreIds, _activeOdooStoreIds))
                return await UnpublishProductOnNoStoreAsync(logEventId, existingProduct, odooProduct);

            // No price is written without knowing its tax: the product stays as it is, and is tried again on every run
            var (tax, taxProblem) = _taxRules.Resolve(odooProduct.TaxesId, odooProduct.Type);
            if (taxProblem != null)
            {
                await _odooLog.ErrorAsync($"Product '{odooProduct.Name}' (SKU {odooSku}) not synced: {taxProblem}",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct?.Id);
                return SyncOutcome.Skipped;
            }

            if (tax.Rate == 0m)
                _untaxedProductNames.Add(odooProduct.Name);

            if (existingProduct != null)
            {
                // Incremental: skip only when the revision, the write_date, the tax and the variants all match the last sync.
                var storedMarker = await _genericAttributeService.GetAttributeAsync<string>(existingProduct, OdooProductSyncMarkerAttribute);
                var currentMarker = GetSyncMarker(odooProduct, tax);
                // A product Odoo gives to departments and nop shows to everyone is never unchanged, whatever its marker says
                var openToEveryone = odooProduct.DepartmentIds is { Count: > 0 } && !existingProduct.SubjectToAcl;
                if (!openToEveryone && !string.IsNullOrEmpty(storedMarker) && string.Equals(storedMarker, currentMarker, StringComparison.Ordinal))
                {
                    // A product synced before the variant id was recorded gets it without a full resync.
                    await SaveSingleVariantIdAsync(existingProduct, odooProduct);

                    // The print-name attribute also follows the plugin's setting, which can change while the product
                    // does not. This path runs it on every sync, so a failure (logged) is simply tried again.
                    var printName = await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax);

                    // A category renamed in Odoo does not touch its products there. A failure (logged) is tried again on every run
                    var category = await IsCategoryUpToDateAsync(existingProduct, odooProduct)
                        ? (Succeeded: true, Changed: false)
                        : await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct);

                    // Odoo decides what is published, what is shipped (its product type) and what is taxed, so a product
                    // changed in NOP follows Odoo again without a full resync.
                    var shipped = IsShipped(odooProduct.Type);
                    var taxChanged = tax.ApplyTo(existingProduct);
                    if (!existingProduct.Published || existingProduct.IsShipEnabled != shipped || taxChanged)
                    {
                        var changes = new List<string>();
                        if (taxChanged)
                            changes.Add(tax.Rate == 0m ? "marked as tax exempt: it has no sales tax in Odoo" : "given its tax category again");
                        if (!existingProduct.Published)
                            changes.Add("published again: it is on an active Odoo store");
                        if (existingProduct.IsShipEnabled != shipped)
                            changes.Add(shipped ? "marked as shipped" : "marked as not shipped: it is a service in Odoo");

                        existingProduct.Published = true;
                        existingProduct.IsShipEnabled = shipped;
                        await _productService.UpdateProductAsync(existingProduct);
                        await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), {string.Join("; ", changes)}.",
                            logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }

                    if (printName.Changed || category.Changed)
                    {
                        // A category step that stopped halfway has logged its own error
                        var broughtUpToDate = new List<string>();
                        if (printName.Changed)
                            broughtUpToDate.Add("print name attribute");
                        if (category is { Succeeded: true, Changed: true })
                            broughtUpToDate.Add("category");

                        if (broughtUpToDate.Count > 0)
                            await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}), its {string.Join(" and ", broughtUpToDate)} brought up to date.",
                                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                        return SyncOutcome.Updated;
                    }

                    await _odooLog.InformationAsync($"Product SKU {odooSku} unchanged ({currentMarker}). Skipped.",
                        logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                    return SyncOutcome.Skipped;
                }

                await _odooLog.InformationAsync($"Product with SKU {odooSku} already exists (ID: {existingProduct.Id}). Updating.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: existingProduct.Id);
                // No marker that can match until every step is done: a sync that stops halfway is done again on the next run,
                // even when the tax settings are by then the ones the old marker was saved with. The old marker is overwritten,
                // not deleted: outside a web request nop keeps the product's attributes as first read, so a marker saved after
                // a delete in the same run would update a row that is gone
                if (!string.IsNullOrEmpty(storedMarker))
                    await _genericAttributeService.SaveAttributeAsync(existingProduct, OdooProductSyncMarkerAttribute, UnfinishedSyncMarker);
                await UpdateExistingProduct(logEventId, existingProduct, odooProduct, tax);
                var urlSynced = await EnsureUrlAsync(logEventId, existingProduct, existingProduct.Name);
                await SaveSingleVariantIdAsync(existingProduct, odooProduct);
                var mainImage = await CheckMainImageOnUpdateAsync(logEventId, existingProduct, odooProduct);
                var attributesSynced = await SyncAttributesAndVariants(logEventId, existingProduct, odooProduct, tax, mainImage);
                var printNameSynced = (await SyncPrintNameAttributeAsync(logEventId, existingProduct, odooProduct, tax)).Succeeded;
                var categorySynced = (await SyncProductCategoryAsync(logEventId, existingProduct, odooProduct)).Succeeded;
                await SyncVisibilityAndMarkSyncedAsync(logEventId, existingProduct, odooProduct, tax,
                    urlSynced && mainImage != null && attributesSynced && printNameSynced && categorySynced);

                return SyncOutcome.Updated;
            }

            // Create new product
            var product = MapOdooToNopProduct(odooProduct, odooSku, tax);
            await _productService.InsertProductAsync(product);
            _productIdByOdooLink[product.ManufacturerPartNumber] = product.Id;

            var urlCreated = await EnsureUrlAsync(logEventId, product, product.Name);
            await _odooLog.InformationAsync($"Product created: {product.Name} (SKU: {product.Sku}, ID: {product.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            // Sync main image
            var createdMainImage = new MainImageRecord { LastSeen = GetImageFingerprint(odooProduct.Image1920) };
            var imageCreated = await SyncProductMainImageAsync(logEventId, product, odooProduct, createdMainImage);
            await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, createdMainImage.ToString());
            await SaveSingleVariantIdAsync(product, odooProduct);

            // Sync attributes and variants, then the print-name attribute
            var attributesCreated = await SyncAttributesAndVariants(logEventId, product, odooProduct, tax, imageCreated ? createdMainImage : null);
            var printNameCreated = (await SyncPrintNameAttributeAsync(logEventId, product, odooProduct, tax)).Succeeded;

            // Sync category
            var categoryCreated = (await SyncProductCategoryAsync(logEventId, product, odooProduct)).Succeeded;

            // Sync store mapping (estore_ids) and department ACL (estore_department_ids)
            await SyncVisibilityAndMarkSyncedAsync(logEventId, product, odooProduct, tax,
                urlCreated && imageCreated && attributesCreated && printNameCreated && categoryCreated);

            return SyncOutcome.Created;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"Error during product sync for product {odooProduct?.Id}_{odooProduct?.Name}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct?.Id);
            return SyncOutcome.Skipped;
        }
    }

    #endregion

    #region Product Store Mapping Sync

    /// <summary>
    /// Applies the product's store visibility and department ACL, then records it as synced — but
    /// only when both resolved completely and every step before them completed: the web address, the main image, the attributes and
    /// variants, the print name and the category (<paramref name="earlierStepsSynced"/>). Otherwise no matching marker is
    /// saved, so it is re-processed on the next run (it stays restricted meanwhile; both visibility steps fail closed).
    /// </summary>
    private async Task SyncVisibilityAndMarkSyncedAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        OdooProductTax tax, bool earlierStepsSynced)
    {
        var storesResolved = await SyncProductStoreMappingAsync(logEventId, product, odooProduct);
        var departmentsResolved = await SyncProductDepartmentsAsync(logEventId, product, odooProduct);

        if (storesResolved && departmentsResolved && earlierStepsSynced)
            await SaveProductSyncMarkerAsync(product, odooProduct, tax);
    }

    /// <summary>
    /// Maps the product to nopCommerce store(s) from Odoo's <c>estore_ids</c> (m2m → estore.store).
    /// Each Odoo store id is resolved to a nop store id via <see cref="IOdooStoreMapService"/>, then
    /// <see cref="IStoreMappingService.SaveStoreMappingsAsync{TEntity}"/> sets <c>LimitedToStores</c>,
    /// inserts new mappings, and removes stale ones. A product on no Odoo
    /// store never gets here: it is unpublished instead.
    ///
    /// Fails closed: when some Odoo stores do not resolve, the product is limited to the ones that
    /// did — to none if none did — and is never opened up by the failure.
    /// </summary>
    /// <returns>True when every Odoo store resolved; false otherwise, and then the product must not be
    /// recorded as synced so it is retried on the next run.</returns>
    private async Task<bool> SyncProductStoreMappingAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        try
        {
            var odooStoreIds = odooProduct.StoreIds ?? new List<int>();
            var matchedStoreIds = new List<int>();

            foreach (var odooStoreId in odooStoreIds)
            {
                if (_nopStoreIdByOdooStoreId.TryGetValue(odooStoreId, out var nopStoreId))
                    matchedStoreIds.Add(nopStoreId);
                else
                    await _odooLog.WarningAsync(
                        $"_____Odoo store {odooStoreId} for product {odooProduct.Id} is not mapped (run store sync first)",
                        logEventId, entityType: "StoreMapping", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            }

            await _storeMappingService.SaveStoreMappingsAsync(nopProduct, matchedStoreIds);

            // SaveStoreMappingsAsync clears LimitedToStores for an empty list. That is right when Odoo
            // lists no stores, and exposes the product everywhere when Odoo lists stores none of which
            // resolved — so restrict it to no store instead.
            if (odooStoreIds.Count > 0 && matchedStoreIds.Count == 0 && !nopProduct.LimitedToStores)
            {
                nopProduct.LimitedToStores = true;
                await _productService.UpdateProductAsync(nopProduct);
            }

            var unresolved = odooStoreIds.Count - matchedStoreIds.Count;
            if (unresolved > 0)
                await _odooLog.WarningAsync(
                    $"_____{unresolved} of {odooStoreIds.Count} Odoo store(s) for product '{nopProduct.Name}' (ID: {nopProduct.Id}) did not resolve — limited to " +
                    (matchedStoreIds.Any() ? $"store(s) {string.Join(", ", matchedStoreIds)}" : "no store (hidden)") + " until they do; retried next sync.",
                    logEventId, entityType: "StoreMapping", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            else if (matchedStoreIds.Any())
                await _odooLog.InformationAsync(
                    $"_____Store mapping applied for product '{nopProduct.Name}' (ID: {nopProduct.Id}): limited to store(s) {string.Join(", ", matchedStoreIds)}",
                    logEventId, entityType: "StoreMapping", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            else
                await _odooLog.InformationAsync(
                    $"_____Product '{nopProduct.Name}' (ID: {nopProduct.Id}) has no store limitation (visible in all stores).",
                    logEventId, entityType: "StoreMapping", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);

            return unresolved == 0;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing store mapping for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "StoreMapping", odooEntityId: odooProduct.Id);
            return false;
        }
    }

    /// <summary>
    /// Maps the product to CW.Core department(s) from Odoo's <c>estore_department_ids</c> (m2m →
    /// estore.department). Each Odoo department id is resolved to a nop department id, then CW.Core's
    /// <see cref="IAclOverrideService.SaveAclDepartmentAsync{TEntity}"/> sets <c>SubjectToAcl</c>,
    /// inserts new department ACL records, and removes stale ones. An empty Odoo list clears the
    /// department ACL (product not department-restricted).
    ///
    /// Fails closed: when some Odoo departments do not resolve, or CW.Core refuses them, the product is restricted to
    /// the ones it got — to nobody if it got none — and is never opened up by the failure.
    /// </summary>
    /// <returns>True when the product got every Odoo department; false otherwise, and then the product must not
    /// be recorded as synced so it is retried on the next run.</returns>
    private async Task<bool> SyncProductDepartmentsAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        try
        {
            var odooDeptIds = odooProduct.DepartmentIds ?? new List<int>();
            var departments = new List<Department>();

            foreach (var odooDeptId in odooDeptIds)
            {
                // Logs its own warning when the department cannot be resolved.
                var department = await ResolveNopDepartmentAsync(logEventId, odooDeptId, odooProduct.Id);
                if (department != null)
                    departments.Add(department);
            }

            await _aclService.SaveAclDepartmentAsync(nopProduct, departments.Select(department => department.Id).ToList());

            // SaveAclDepartmentAsync leaves out, without saying so, a department that is inactive (unless the product had it
            // already) or of a store the product is not on. The access records say which ones the product really got.
            var records = odooDeptIds.Count > 0 ? await _aclService.GetAclRecordsAsync(nopProduct) : [];
            var roleIds = records.Select(record => record.CustomerRoleId).ToHashSet();
            var given = departments.Where(department => department.CustomerRoleId is int roleId && roleIds.Contains(roleId)).ToList();
            var refused = departments.Where(department => !given.Contains(department)).ToList();

            // SaveAclDepartmentAsync clears SubjectToAcl when no department is left (unless other roles remain).
            // That is right when Odoo lists no departments, and shows the product to every customer when
            // Odoo lists departments and it got none of them — so keep it subject to ACL with no dept roles.
            if (odooDeptIds.Count > 0 && given.Count == 0 && !nopProduct.SubjectToAcl)
            {
                nopProduct.SubjectToAcl = true;
                await _productService.UpdateProductAsync(nopProduct);
            }

            var givenIds = string.Join(", ", given.Select(department => department.Id));
            var missing = odooDeptIds.Count - given.Count;
            if (missing > 0)
            {
                var refusedNames = string.Join(", ", refused.Select(department =>
                    $"'{department.Name}' (ID: {department.Id}, store {department.StoreId}, {(department.Active ? "active" : "inactive")})"));

                await _odooLog.WarningAsync(
                    $"_____{missing} of {odooDeptIds.Count} Odoo department(s) for product '{nopProduct.Name}' (ID: {nopProduct.Id}) could not be given to it — restricted to " +
                    (given.Any() ? $"department(s) {givenIds}" : records.Any() ? "its other customer roles" : "no department (hidden)") + " until they can; retried next sync." +
                    (refused.Any() ? $" Refused, because it is inactive, belongs to a store the product is not on, or has no customer role: {refusedNames}." : string.Empty),
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            }
            else if (given.Any())
                await _odooLog.InformationAsync(
                    $"_____Department ACL applied for product '{nopProduct.Name}' (ID: {nopProduct.Id}): department(s) {givenIds}",
                    logEventId, entityType: "Department", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);

            return missing == 0;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing department ACL for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Department", odooEntityId: odooProduct.Id);
            return false;
        }
    }

    /// <summary>
    /// Resolves an Odoo department id to a nop department: look up the Odoo department (id → store,
    /// name), resolve its nop store via the store mapping, then find the CW.Core department by
    /// (StoreId, Name). Cached per sync run. Returns null if it cannot be resolved.
    /// </summary>
    private async Task<Department> ResolveNopDepartmentAsync(int logEventId, int odooDeptId, int odooProductId)
    {
        if (_nopDepartmentCache.TryGetValue(odooDeptId, out var cached))
            return cached;

        Department resolved = null;

        if (_odooDeptById.TryGetValue(odooDeptId, out var odooDept) && odooDept.Store != null)
        {
            var name = (odooDept.Name ?? odooDept.DisplayName)?.Trim();

            if (_nopStoreIdByOdooStoreId.TryGetValue(odooDept.Store.Id, out var nopStoreId)
                && !string.IsNullOrWhiteSpace(name))
                resolved = await _multiStoreService.GetDepartmentByStoreAndNameAsync(nopStoreId, name);
        }

        if (resolved == null)
            await _odooLog.WarningAsync(
                $"_____Odoo department {odooDeptId} for product {odooProductId} could not be resolved to a nop department (run department sync first) — skipped",
                logEventId, entityType: "Department", odooEntityId: odooDeptId);

        _nopDepartmentCache[odooDeptId] = resolved;
        return resolved;
    }

    /// <summary>
    /// The change marker for an Odoo template: <c>estore_sync_revision|write_date|tax|variants</c>. What bumps the
    /// revision is configured in Odoo and not guaranteed to cover every edit; write_date is maintained
    /// by the ORM on every write, so the pair only matches when neither has moved. A tax's rate, whether prices
    /// include it, and nop's own tax settings change without touching the product, so the tax is part of the marker.
    /// Archiving a variant, or restoring one, does not touch the template either: the variants it has now are part of it too.
    /// </summary>
    internal static string GetSyncMarker(OdooProductResponse odooProduct, OdooProductTax tax)
    {
        // Odoo lists only the variants that are not archived. Their number and a short hash: a product can have hundreds
        var variantIds = (odooProduct.ProductVariantIds ?? []).Order().ToList();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(',', variantIds))))[..12];

        return $"{odooProduct.SyncRevision}|{odooProduct.WriteDate}|{tax.Marker}|{variantIds.Count} variants {hash}";
    }

    /// <summary>
    /// Records the product's change marker as a generic attribute, so an unchanged product can be
    /// skipped on the next sync.
    /// </summary>
    private Task SaveProductSyncMarkerAsync(Product product, OdooProductResponse odooProduct, OdooProductTax tax) =>
        _genericAttributeService.SaveAttributeAsync(product, OdooProductSyncMarkerAttribute, GetSyncMarker(odooProduct, tax));

    /// <summary>
    /// Records the Odoo variant of a template with exactly one variant, which an order line needs: such a
    /// product has no combination to carry it. Zero when the template has several variants, whose
    /// combinations carry their own. Written only when it changed.
    /// </summary>
    private async Task SaveSingleVariantIdAsync(Product product, OdooProductResponse odooProduct)
    {
        var variantId = odooProduct.ProductVariantIds?.Count == 1 ? odooProduct.ProductVariantIds[0] : 0;
        var stored = await _genericAttributeService.GetAttributeAsync<int>(product, OdooConstants.ProductVariantIdAttribute);

        if (stored != variantId)
            await _genericAttributeService.SaveAttributeAsync(product, OdooConstants.ProductVariantIdAttribute, variantId);
    }

    #endregion

    #region Product Category Sync

    /// <summary>
    /// Which nop category the sync gave a product, stored with the product. An admin can put the product in more categories, and
    /// nop does not say who added which, so this tells the one to take away when Odoo moves the product.
    /// </summary>
    /// <param name="NopCategoryId">The nop category; 0 when the product has none in Odoo</param>
    /// <param name="OdooName">The name of the category in Odoo; empty when it has none, or when a step has to be tried again</param>
    private sealed record CategoryRecord(int NopCategoryId, string OdooName)
    {
        /// <summary>Reads the stored text; an empty record when nothing is stored, or nothing that can be read</summary>
        public static CategoryRecord Parse(string stored)
        {
            // The name comes last because it can hold any character
            var parts = (stored ?? string.Empty).Split('|', 2);

            return parts.Length == 2 && int.TryParse(parts[0], out var categoryId)
                ? new CategoryRecord(categoryId, parts[1])
                : new CategoryRecord(0, string.Empty);
        }

        /// <summary>The text to store</summary>
        public override string ToString() => $"{NopCategoryId}|{OdooName}";
    }

    /// <summary>
    /// Reads which nop category the sync gave a product.
    /// </summary>
    private async Task<CategoryRecord> GetCategoryRecordAsync(Product product) =>
        CategoryRecord.Parse(await _genericAttributeService.GetAttributeAsync<string>(product, OdooCategoryAttribute));

    /// <summary>
    /// Whether the sync already gave the product the category it has in Odoo, by the category's name, or already knows that it
    /// has none. False also for a product with a category in Odoo that was synced before the category was recorded.
    /// </summary>
    private async Task<bool> IsCategoryUpToDateAsync(Product product, OdooProductResponse odooProduct)
    {
        var record = await GetCategoryRecordAsync(product);
        var odooName = odooProduct.CategId?.Name?.Trim() ?? string.Empty;

        // A record of a category without its name is one to try again, also when the product now has no category in Odoo
        return string.Equals(record.OdooName, odooName, StringComparison.Ordinal) && (record.NopCategoryId > 0) == (odooName.Length > 0);
    }

    /// <summary>
    /// Puts the product in the nop category with the name of its Odoo category (<c>categ_id</c>), created when there is none, and
    /// takes it out of the one the sync gave it before. Categories an admin added stay. The new category is added before the
    /// old one is taken away, so a failure never leaves the product without either.
    /// </summary>
    /// <returns>Whether the step completed (false: the error is logged, and the product must not be recorded as synced, so that
    /// the next run tries again), and whether it changed the product's categories. A category without a name in Odoo counts as
    /// completed: trying again would not change that.</returns>
    private async Task<(bool Succeeded, bool Changed)> SyncProductCategoryAsync(int logEventId, Product nopProduct, OdooProductResponse odooProduct)
    {
        var changed = false;

        try
        {
            var record = await GetCategoryRecordAsync(nopProduct);

            if (odooProduct.CategId == null)
            {
                await _odooLog.InformationAsync(
                    $"_____No category assigned for Odoo product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.Id);

                if (record.NopCategoryId > 0)
                {
                    changed = await RemoveFromCategoryAsync(logEventId, nopProduct, record.NopCategoryId, odooProduct.Id);
                    await SaveCategoryRecordAsync(nopProduct, new CategoryRecord(0, string.Empty));
                }

                return (true, changed);
            }

            var odooCategoryName = odooProduct.CategId.Name?.Trim();
            if (string.IsNullOrWhiteSpace(odooCategoryName))
            {
                await _odooLog.WarningAsync(
                    $"_____Odoo category ID {odooProduct.CategId.Id} has no name — skipping category sync for product {odooProduct.Id}",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id);
                return (true, false);
            }

            var nopCategory = await FindOrCreateCategoryAsync(logEventId, odooProduct.CategId, record.NopCategoryId);
            var urlSaved = await EnsureUrlAsync(logEventId, nopCategory, nopCategory.Name);

            var existingMappings = await _categoryService.GetProductCategoriesByProductIdAsync(nopProduct.Id, showHidden: true);
            if (existingMappings.Any(pc => pc.CategoryId == nopCategory.Id))
            {
                await _odooLog.InformationAsync(
                    $"_____Product {nopProduct.Id} is already mapped to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
            }
            else
            {
                await _categoryService.InsertProductCategoryAsync(new ProductCategory
                {
                    ProductId = nopProduct.Id,
                    CategoryId = nopCategory.Id,
                    IsFeaturedProduct = false,
                    DisplayOrder = 0
                });
                changed = true;

                await _odooLog.InformationAsync(
                    $"_____Mapped product {nopProduct.Name} (ID: {nopProduct.Id}) to category '{nopCategory.Name}' (ID: {nopCategory.Id})",
                    logEventId, entityType: "Category", odooEntityId: odooProduct.CategId.Id, nopEntityId: nopCategory.Id);
            }

            if (record.NopCategoryId > 0 && record.NopCategoryId != nopCategory.Id)
                changed |= await RemoveFromCategoryAsync(logEventId, nopProduct, record.NopCategoryId, odooProduct.Id);

            // Without the name the record is never up to date, so an unchanged product tries the web address again too
            await SaveCategoryRecordAsync(nopProduct, new CategoryRecord(nopCategory.Id, urlSaved ? odooCategoryName : string.Empty));

            return (urlSaved, changed);
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync(
                $"_____Error syncing category for product {odooProduct.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Category", odooEntityId: odooProduct.CategId?.Id);

            return (false, changed);
        }
    }

    /// <summary>
    /// Takes a product out of a category the sync gave it. The category itself stays, even when it has no product left.
    /// </summary>
    /// <returns>Whether the product was in it: an admin can have taken it out already.</returns>
    private async Task<bool> RemoveFromCategoryAsync(int logEventId, Product product, int categoryId, int odooProductId)
    {
        var mappings = (await _categoryService.GetProductCategoriesByProductIdAsync(product.Id, showHidden: true))
            .Where(pc => pc.CategoryId == categoryId)
            .ToList();

        foreach (var mapping in mappings)
            await _categoryService.DeleteProductCategoryAsync(mapping);

        if (mappings.Count == 0)
            return false;

        var category = await _categoryService.GetCategoryByIdAsync(categoryId);
        await _odooLog.InformationAsync(
            $"_____Removed product {product.Name} (ID: {product.Id}) from category '{category?.Name}' (ID: {categoryId}): it is no longer its category in Odoo",
            logEventId, entityType: "Category", odooEntityId: odooProductId, nopEntityId: categoryId);

        return true;
    }

    /// <summary>
    /// Records which nop category the sync gave a product. Written only when it changed.
    /// </summary>
    private async Task SaveCategoryRecordAsync(Product product, CategoryRecord record)
    {
        if (await GetCategoryRecordAsync(product) != record)
            await _genericAttributeService.SaveAttributeAsync(product, OdooCategoryAttribute, record.ToString());
    }

    /// <summary>
    /// Gives a product or a category its web address when it has none: a new one, and one that an earlier run created but
    /// stopped before giving it its address.
    /// </summary>
    /// <returns>False when the address could not be saved (logged): the product must then not be recorded as synced.</returns>
    private async Task<bool> EnsureUrlAsync<T>(int logEventId, T entity, string name) where T : BaseEntity, ISlugSupported
    {
        try
        {
            if (string.IsNullOrEmpty(await _urlRecordService.GetSeNameAsync(entity, 0)))
            {
                var seName = await _urlRecordService.ValidateSeNameAsync(entity, string.Empty, name, ensureNotEmpty: true);
                await _urlRecordService.SaveSlugAsync(entity, seName, 0);
            }

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"_____The web address of '{name}' could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: typeof(T).Name, nopEntityId: entity.Id);

            return false;
        }
    }

    /// <summary>
    /// Finds an existing nopCommerce <see cref="Category"/> by name, or creates a new one. Of several with the same name it takes
    /// the one the sync gave the product before (<paramref name="recordedCategoryId"/>), else the first nop lists.
    /// </summary>
    private async Task<Category> FindOrCreateCategoryAsync(int logEventId, Many2One odooCategory, int recordedCategoryId)
    {
        var categoryName = odooCategory.Name.Trim();

        // nop answers every category whose name contains the text ("Cell phones" for "Phones"): take the one that is the same
        var existingCategory = (await _categoryService.GetAllCategoriesAsync(categoryName: categoryName, showHidden: true))
            .Where(category => string.Equals(category.Name?.Trim(), categoryName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(category => category.Id == recordedCategoryId)
            .FirstOrDefault();

        if (existingCategory != null)
            return existingCategory;

        // Create new category
        var nopCategory = new Category
        {
            Name = categoryName,
            Description = $"Synced from Odoo. Original category ID: {odooCategory.Id}",
            Published = true,
            Deleted = false,
            AllowCustomersToSelectPageSize = true,
            PageSize = 6,
            PageSizeOptions = "6, 3, 9",
            DisplayOrder = 0,
            CreatedOnUtc = DateTime.UtcNow,
            UpdatedOnUtc = DateTime.UtcNow
        };

        await _categoryService.InsertCategoryAsync(nopCategory);

        await _odooLog.InformationAsync(
            $"_____Created Category: '{nopCategory.Name}' (ID: {nopCategory.Id})",
            logEventId, entityType: "Category", odooEntityId: odooCategory.Id, nopEntityId: nopCategory.Id);

        return nopCategory;
    }

    #endregion

    #region Product mapping

    private Product MapOdooToNopProduct(OdooProductResponse odooProduct, string odooSku, OdooProductTax tax)
    {
        var product = new Product
        {
            Name = (odooProduct.DisplayName?.Trim() ?? odooProduct.Name ?? "Unknown Product"),
            Sku = odooSku,
            Price = odooProduct.ListPrice > 0 ? tax.ToNopPrice(odooProduct.ListPrice) : decimal.Zero,
            OldPrice = odooProduct.CompareListPrice > 0 ? tax.ToNopPrice(odooProduct.CompareListPrice) : 0m,
            ShortDescription = !string.IsNullOrWhiteSpace(odooProduct.DescriptionSale)
                ? odooProduct.DescriptionSale : string.Empty,
            FullDescription = !string.IsNullOrWhiteSpace(odooProduct.Description)
                ? odooProduct.Description
                : !string.IsNullOrWhiteSpace(odooProduct.DescriptionEcommerce)
                    ? odooProduct.DescriptionEcommerce
                    : odooProduct.WebsiteDescription ?? string.Empty,
            // Only a product on an active store gets this far
            Published = true,
            Deleted = !odooProduct.Active,
            VisibleIndividually = true,
            ProductType = ProductType.SimpleProduct,
            AdminComment = $"Synced from Odoo. Original ID: {odooProduct.Id}, DefaultCode: {odooProduct.DefaultCode}",
            DisableBuyButton = !odooProduct.SaleOk,
            DisableWishlistButton = !odooProduct.SaleOk,
            Weight = (decimal)odooProduct.Weight,
            Gtin = !string.IsNullOrWhiteSpace(odooProduct.Barcode) ? odooProduct.Barcode : string.Empty,
            ManufacturerPartNumber = OdooLink(odooProduct.Id),
            AllowCustomerReviews = true,
            IsShipEnabled = IsShipped(odooProduct.Type),
            OrderMinimumQuantity = 1,
            OrderMaximumQuantity = 10000,
            MarkAsNew = true,
            CreatedOnUtc = ParseOdooDateTime(odooProduct.CreateDate),
            UpdatedOnUtc = ParseOdooDateTime(odooProduct.WriteDate),

            // Created restricted: the store and department steps then open it exactly as far as Odoo
            // says, so a failure in between can never leave a new product visible everywhere.
            LimitedToStores = true,
            SubjectToAcl = odooProduct.DepartmentIds?.Count > 0,
        };
        product.MarkAsNewStartDateTimeUtc = product.CreatedOnUtc;
        product.MarkAsNewEndDateTimeUtc = product.CreatedOnUtc.AddMonths(1);
        tax.ApplyTo(product);

        return product;
    }

    private async Task UpdateExistingProduct(int logEventId, Product product, OdooProductResponse odooProduct, OdooProductTax tax)
    {
        // Keep the Odoo link and code current: re-links a product matched by SKU, restores a link
        // cleared or edited in NOP, and follows a default_code change made in Odoo.
        product.ManufacturerPartNumber = OdooLink(odooProduct.Id);
        product.Sku = GetOdooSku(odooProduct);
        _productIdByOdooLink[product.ManufacturerPartNumber] = product.Id;

        product.Name = odooProduct.DisplayName?.Trim() ?? odooProduct.Name ?? product.Name;
        product.Price = odooProduct.ListPrice > 0 ? tax.ToNopPrice(odooProduct.ListPrice) : product.Price;
        product.OldPrice = odooProduct.CompareListPrice > 0 ? tax.ToNopPrice(odooProduct.CompareListPrice) : product.OldPrice;
        tax.ApplyTo(product);
        product.ShortDescription = !string.IsNullOrWhiteSpace(odooProduct.DescriptionSale)
            ? odooProduct.DescriptionSale : product.ShortDescription;
        product.FullDescription = !string.IsNullOrWhiteSpace(odooProduct.WebsiteDescription)
            ? odooProduct.WebsiteDescription : product.FullDescription;
        // Only a product on an active store gets this far
        product.Published = true;
        product.Deleted = !odooProduct.Active;
        product.DisableBuyButton = !odooProduct.SaleOk;
        product.DisableWishlistButton = !odooProduct.SaleOk;
        product.Weight = (decimal)odooProduct.Weight;
        product.IsShipEnabled = IsShipped(odooProduct.Type);
        product.UpdatedOnUtc = ParseOdooDateTime(odooProduct.WriteDate);

        await _productService.UpdateProductAsync(product);
        await _odooLog.InformationAsync($"Product updated: {product.Name} (ID: {product.Id})",
            logEventId, entityType: "Product", nopEntityId: product.Id);
    }

    #endregion

    #region Attribute and variant sync

    /// <summary>
    /// Orchestrates attribute creation, variant sync and the variants' pictures for a product.
    /// 
    /// Odoo structure:
    ///   product.template → has attribute_line_ids (ProductTemplateAttributeLine)
    ///     each line → links one attribute (e.g. "Color") with specific values for this product
    ///   product.template.attribute.value → the actual values (e.g. "Red", "Blue") per template
    ///   product.product (variants) → each has product_template_attribute_value_ids
    ///
    /// nopCommerce structure:
    ///   ProductAttribute → global attribute definition (e.g. "Color")
    ///   ProductAttributeMapping → links attribute to a specific product
    ///   ProductAttributeValue → values under a mapping (e.g. "Red", "Blue")
    ///   ProductAttributeCombination → a specific variant with AttributesXml
    /// </summary>
    /// <param name="mainImage">What is known of the product's main image; null when it could not be saved: the variants' pictures
    /// then wait for the next run, because the first picture in the gallery is the product's main one</param>
    /// <returns>False when the step failed as a whole, for one of the variants or for their pictures (the error is logged); the product
    /// must then not be recorded as synced, or the next run would skip it as unchanged and what failed would never be
    /// created, or would keep a price from before the product's tax was known.</returns>
    private async Task<bool> SyncAttributesAndVariants(int logEventId, Product nopProduct, OdooProductResponse odooProduct, OdooProductTax tax,
        MainImageRecord mainImage)
    {
        if (odooProduct.ProductVariantCount <= 0 && (odooProduct.AttributeLineIds == null || !odooProduct.AttributeLineIds.Any()))
        {
            await _odooLog.InformationAsync($"_____No attributes or variants for product {nopProduct.Name}",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: nopProduct.Id);
            return await RetireMissingVariantsAsync(logEventId, nopProduct, [], odooOptionIds: []);
        }

        try
        {
            // Step 1: Fetch Odoo attribute data
            var attributeLines = await _odooApiService.GetProductTemplateAttributeLinesAsync(odooProduct.Id);
            var templateAttrValues = await _odooApiService.GetProductTemplateAttributeValuesAsync(odooProduct.Id);
            var odooAttributes = await _odooApiService.GetProductAttributesAsync(odooProduct.Id);

            if (!attributeLines.Any())
            {
                await _odooLog.InformationAsync($"_____No attribute lines found for product {odooProduct.Id}",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id);
                return await RetireMissingVariantsAsync(logEventId, nopProduct, [], odooOptionIds: []);
            }

            // Step 2: Create/find nopCommerce attributes and mappings
            // Maps: Odoo attribute ID → nopCommerce ProductAttributeMapping ID
            var attributeMappingLookup = new Dictionary<int, int>();
            // Maps: Odoo ProductTemplateAttributeValue ID → nopCommerce ProductAttributeValue ID
            var attrValueLookup = new Dictionary<int, int>();

            foreach (var line in attributeLines)
            {
                var odooAttr = odooAttributes.FirstOrDefault(a => a.Id == line.Attribute.Id);

                if (odooAttr == null)
                {
                    await _odooLog.WarningAsync($"_____Odoo attribute {line.Attribute.Id} ({line.Attribute.Name}) not found in fetched attributes",
                        logEventId, entityType: "Attribute", odooEntityId: line.Attribute.Id);
                    continue;
                }

                // Where the product has the print name text box (estore_print_name), Odoo's print-name attribute is that box
                if (_odooPrintNameAttributeIds.Contains(odooAttr.Id)
                    && !odooAttr.CreateVariant.Contains("always", StringComparison.OrdinalIgnoreCase)
                    && ParsePrintNameRequirement(odooProduct.PrintName) is PrintNameRequirement.Optional or PrintNameRequirement.Required)
                    continue;

                // Find or create the global ProductAttribute in nopCommerce
                var nopAttributes = await FindOrCreateProductAttributeAsync(logEventId, odooAttr);
                var nopAttribute = nopAttributes.pa;
                var nopSpecificationAttribute = nopAttributes.sa;
                if (nopAttribute != null)
                {
                    // Find or create the ProductAttributeMapping for this product
                    var nopMapping = await FindOrCreateAttributeMappingAsync(logEventId, nopProduct.Id, nopAttribute.Id, odooAttr);

                    attributeMappingLookup[odooAttr.Id] = nopMapping.Id;

                    // Create ProductAttributeValues for each template attribute value on this line
                    var lineValues = templateAttrValues
                        .Where(v => v.Attribute.Id == odooAttr.Id)
                        .ToList();

                    foreach (var odooValue in lineValues)
                    {
                        var nopValue = await FindOrCreateAttributeValueAsync(nopMapping.Id, odooValue, tax);
                        attrValueLookup[odooValue.Id] = nopValue.Id;
                    }
                }

                if (nopSpecificationAttribute != null)
                {

                    var lineValues = templateAttrValues
                        .Where(v => v.Attribute.Id == odooAttr.Id)
                        .ToList();
                    var odooValues = string.Empty;
                    var attrType = (int)SpecificationAttributeType.CustomText;
                    var optionValueId = 0;
                    if (lineValues.Count > 1)
                    {
                        attrType = (int)SpecificationAttributeType.Option;
                    }
                    foreach (var odooValue in lineValues)
                    {
                        var valueName = odooValue.Name ?? odooValue.DisplayName ?? "Unknown";
                        odooValues = odooValues + " " + valueName;
                        var optionValue = await FindOrCreateSpecAttributeValueAsync(nopSpecificationAttribute.Id, valueName);
                        optionValueId = optionValue.Id;
                    }
                    var psa = new ProductSpecificationAttribute
                    {
                        ProductId = nopProduct.Id,
                        AttributeTypeId = attrType,
                        SpecificationAttributeOptionId = optionValueId,
                        CustomValue = odooValues,
                        AllowFiltering = false,
                        ShowOnProductPage = true,
                        DisplayOrder = nopSpecificationAttribute.DisplayOrder
                    };
                    // Replace the product's row for this attribute instead of adding another on every update
                    foreach (var existing in await _specificationAttributeService.GetProductSpecificationAttributesAsync(nopProduct.Id))
                    {
                        var option = await _specificationAttributeService.GetSpecificationAttributeOptionByIdAsync(existing.SpecificationAttributeOptionId);
                        if (option?.SpecificationAttributeId == nopSpecificationAttribute.Id)
                            await _specificationAttributeService.DeleteProductSpecificationAttributeAsync(existing);
                    }

                    await _specificationAttributeService.InsertProductSpecificationAttributeAsync(psa);

                }
            }

            // Step 3: Sync variants as ProductAttributeCombinations
            if (odooProduct.ProductVariantCount > 0)
            {
                var variants = await _odooApiService.GetProductVariantsAsync(odooProduct.Id);
                var variantsSynced = await SyncProductVariantsAsync(logEventId, nopProduct, variants, templateAttrValues, attributeMappingLookup, attrValueLookup, tax);

                // Step 4: Give the variants their pictures
                return mainImage != null
                    && await SyncVariantPicturesAsync(logEventId, nopProduct, odooProduct, mainImage, variants, templateAttrValues, attrValueLookup)
                    && variantsSynced;
            }

            return await RetireMissingVariantsAsync(logEventId, nopProduct, [], attributeMappingLookup.Values);
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"_____Error syncing attributes/variants for product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id);
            return false;
        }
    }

    /// <summary>
    /// Finds an existing nopCommerce ProductAttribute by name, or creates a new one.
    /// </summary>
    private async Task<(ProductAttribute pa, SpecificationAttribute sa)> FindOrCreateProductAttributeAsync(int logEventId, ProductAttributeResponse odooAttr)
    {
        var attrName = odooAttr.Name ?? odooAttr.DisplayName ?? "Unknown";

        ProductAttribute pa = null;
        SpecificationAttribute sa = null;

        var createVariant = odooAttr.CreateVariant.Contains("always", StringComparison.OrdinalIgnoreCase);
        var hasCombinations = odooAttr.AttributeLineIds.Count > 0;
        var visibility = odooAttr.Visibility.Contains("visible", StringComparison.OrdinalIgnoreCase);

        if (createVariant && hasCombinations && visibility)
        {
            // Search existing attributes by name
            var existingAttributes = await _productAttributeService.GetAllProductAttributesAsync(name: attrName, pageSize: 1);
            if (existingAttributes.Any())
                pa = existingAttributes.First();

            if (pa == null)
            {
                // Create new
                var nopAttribute = new ProductAttribute
                {
                    Name = attrName,
                    Description = $"Synced from Odoo. Original ID: {odooAttr.Id}",
                };

                await _productAttributeService.InsertProductAttributeAsync(nopAttribute);
                await _odooLog.InformationAsync($"_____Created ProductAttribute: {nopAttribute.Name} (ID: {nopAttribute.Id})",
                    logEventId, entityType: "Attribute", odooEntityId: odooAttr.Id, nopEntityId: nopAttribute.Id);
                pa = nopAttribute;

            }
        }
        else
        {
            if (!createVariant)
            {
                // Search existing attributes by name
                var existingSAttributes = await _specificationAttributeService.GetSpecificationAttributesByNameAsync(name: attrName, pageSize: 1);
                if (existingSAttributes.Any())
                    sa = existingSAttributes.First();

                if (sa == null)
                {
                    // Create new
                    var nopSAttribute = new SpecificationAttribute
                    {
                        Name = attrName,
                        //Description = $"Synced from Odoo. Original ID: {odooAttr.Id}",
                    };

                    await _specificationAttributeService.InsertSpecificationAttributeAsync(nopSAttribute);
                    await _odooLog.InformationAsync($"_____Created ProductAttribute: {nopSAttribute.Name} (ID: {nopSAttribute.Id})",
                        logEventId, entityType: "Attribute", odooEntityId: odooAttr.Id, nopEntityId: nopSAttribute.Id);
                    sa = nopSAttribute;
                }
            }
        }
        return (pa, sa);
    }

    /// <summary>
    /// Finds an existing mapping of an attribute to a product, or creates one.
    /// </summary>
    private async Task<ProductAttributeMapping> FindOrCreateAttributeMappingAsync(int logEventId,
        int productId, int productAttributeId, ProductAttributeResponse odooAttr)
    {
        var existingMappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(productId);
        var existing = existingMappings.FirstOrDefault(m => m.ProductAttributeId == productAttributeId);
        if (existing != null)
            return existing;

        // Determine control type based on Odoo display_type
        var controlType = odooAttr.DisplayType switch
        {
            "color" => AttributeControlType.ColorSquares,
            "radio" => AttributeControlType.RadioList,
            "select" => AttributeControlType.DropdownList,
            "pills" => AttributeControlType.RadioList,
            _ => AttributeControlType.DropdownList
        };

        var mapping = new ProductAttributeMapping
        {
            ProductId = productId,
            ProductAttributeId = productAttributeId,
            AttributeControlType = controlType,
            IsRequired = !string.IsNullOrEmpty(odooAttr.CreateVariant) && odooAttr.CreateVariant.Contains("always", StringComparison.OrdinalIgnoreCase), //Validate which Attributes are required or not
            DisplayOrder = odooAttr.Sequence,
        };
        await _productAttributeService.InsertProductAttributeMappingAsync(mapping);
        await _odooLog.InformationAsync($"_____Created ProductAttributeMapping: attribute {productAttributeId} → product {productId} (ID: {mapping.Id})",
            logEventId, entityType: "AttributeMapping", nopEntityId: mapping.Id);
        return mapping;
    }

    /// <summary>
    /// Finds an existing attribute value under a mapping, or creates one. Its price adjustment is the extra Odoo
    /// charges for the value, so an existing value follows it too.
    /// </summary>
    private async Task<ProductAttributeValue> FindOrCreateAttributeValueAsync(
        int mappingId, ProductTemplateAttributeValueResponse odooValue, OdooProductTax tax)
    {
        var valueName = odooValue.Name ?? odooValue.DisplayName ?? "Unknown";
        var priceAdjustment = tax.ToNopPrice(odooValue.PriceExtra);

        var existingValues = await _productAttributeService.GetProductAttributeValuesAsync(mappingId);
        var existing = existingValues.FirstOrDefault(v =>
            string.Equals(v.Name, valueName, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            if (existing.PriceAdjustment != priceAdjustment || existing.PriceAdjustmentUsePercentage)
            {
                existing.PriceAdjustment = priceAdjustment;
                existing.PriceAdjustmentUsePercentage = false;
                await _productAttributeService.UpdateProductAttributeValueAsync(existing);
            }

            return existing;
        }

        var nopValue = new ProductAttributeValue
        {
            ProductAttributeMappingId = mappingId,
            Name = valueName,
            ColorSquaresRgb = !string.IsNullOrWhiteSpace(odooValue.HtmlColor) ? odooValue.HtmlColor : null,
            PriceAdjustment = priceAdjustment,
            WeightAdjustment = 0,
            IsPreSelected = false,
            DisplayOrder = 0,
            AttributeValueType = AttributeValueType.Simple,
        };
        await _productAttributeService.InsertProductAttributeValueAsync(nopValue);
        return nopValue;
    }

    /// <summary>
    /// Finds an existing attribute value under a mapping, or creates one.
    /// </summary>
    private async Task<SpecificationAttributeOption> FindOrCreateSpecAttributeValueAsync(
        int mappingId, string valueName)
    {
        var existingValues = await _specificationAttributeService.GetSpecificationAttributeOptionsBySpecificationAttributeAsync(mappingId);
        var existing = existingValues.FirstOrDefault(v =>
            string.Equals(v.Name, valueName, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
            return existing;

        var nopValue = new SpecificationAttributeOption
        {
            SpecificationAttributeId = mappingId,
            Name = valueName,
            DisplayOrder = 0,
        };
        await _specificationAttributeService.InsertSpecificationAttributeOptionAsync(nopValue);
        return nopValue;
    }

    #endregion

    #region Print name sync

    /// <summary>
    /// What Odoo's <c>estore_print_name</c> asks of a product. Empty (Odoo sends <c>false</c>) is none; a value this
    /// code does not know is null, which the caller logs and treats as none.
    /// </summary>
    internal static PrintNameRequirement? ParsePrintNameRequirement(string value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            null or "" or "none" => PrintNameRequirement.None,
            "optional" => PrintNameRequirement.Optional,
            "required" => PrintNameRequirement.Required,
            _ => null
        };

    /// <summary>
    /// Reads which Odoo attributes the companies name as their print-name attribute, and finds the specification
    /// attributes made from them (by exact name, as the attribute step names them). A failure is logged and leaves both
    /// sets empty, so the run syncs attributes as before.
    /// </summary>
    private async Task LoadOdooPrintNameAttributesAsync(int logEventId)
    {
        try
        {
            var odooAttributeIds = await _odooApiService.GetPrintNameAttributeIdsAsync();
            if (odooAttributeIds.Count == 0)
                return;

            var odooAttributes = (await _odooApiService.GetProductAttributesAsync())
                .Where(attribute => odooAttributeIds.Contains(attribute.Id))
                .ToList();

            foreach (var odooAttribute in odooAttributes)
            {
                _odooPrintNameAttributeIds.Add(odooAttribute.Id);

                var name = odooAttribute.Name ?? odooAttribute.DisplayName ?? "Unknown";
                // The name search matches any name containing it; only the attribute of exactly this name is the print name's
                var specificationAttribute = (await _specificationAttributeService.GetSpecificationAttributesByNameAsync(name: name))
                    .FirstOrDefault(attribute => string.Equals(attribute.Name, name, StringComparison.OrdinalIgnoreCase));
                if (specificationAttribute != null)
                    _printNameSpecificationAttributeIds.Add(specificationAttribute.Id);

                await _odooLog.InformationAsync(
                    $"Odoo's print name attribute '{name}' (ID {odooAttribute.Id}) is synced as the print name text box, not as a specification.",
                    logEventId, entityType: "ProductSync", odooEntityId: odooAttribute.Id);
            }
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync(
                $"Could not read Odoo's print name attribute ({ex.Message}). Its values are synced as a specification in this run.",
                logEventId, entityType: "ProductSync");
            _odooPrintNameAttributeIds.Clear();
            _printNameSpecificationAttributeIds.Clear();
        }
    }

    /// <summary>
    /// Removes the product's rows of the specification attributes made from Odoo's print-name attribute, which the
    /// print name text box replaces.
    /// </summary>
    /// <returns>Whether a row was removed.</returns>
    private async Task<bool> RemovePrintNameSpecificationsAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        if (_printNameSpecificationAttributeIds.Count == 0)
            return false;

        var removed = false;
        foreach (var productSpecification in await _specificationAttributeService.GetProductSpecificationAttributesAsync(product.Id))
        {
            var option = await _specificationAttributeService.GetSpecificationAttributeOptionByIdAsync(productSpecification.SpecificationAttributeOptionId);
            if (option == null || !_printNameSpecificationAttributeIds.Contains(option.SpecificationAttributeId))
                continue;

            await _specificationAttributeService.DeleteProductSpecificationAttributeAsync(productSpecification);
            removed = true;
        }

        if (removed)
            await _odooLog.InformationAsync(
                $"_____Removed the print name specification from product '{product.Name}' (ID: {product.Id}): the print name text box replaces it.",
                logEventId, entityType: "ProductSpecification", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

        return removed;
    }

    /// <summary>
    /// How a nop product shows a print name for what Odoo asks of it
    /// </summary>
    /// <param name="requirement">What Odoo's <c>estore_print_name</c> asks; null (a value this code does not know) is none</param>
    /// <param name="hasChoiceAttribute">Whether an "add a name" attribute is set (<see cref="OdooSettings.PrintNameChoiceProductAttributeId"/>)</param>
    /// <returns>Whether the product has the print name text box; whether the text box is required (with the checkbox:
    /// once the checkbox is ticked); and whether the product has the "add a name" checkbox</returns>
    internal static (bool TextBox, bool TextRequired, bool Choice) GetPrintNameShape(PrintNameRequirement? requirement, bool hasChoiceAttribute) =>
        requirement switch
        {
            PrintNameRequirement.Required => (true, true, false),
            PrintNameRequirement.Optional when hasChoiceAttribute => (true, true, true),
            PrintNameRequirement.Optional => (true, false, false),
            _ => (false, false, false)
        };

    /// <summary>
    /// The value of Odoo's print-name attribute on a product template (such as "Add Name"), which carries the extra Odoo
    /// charges for the name in its <c>price_extra</c>. Only an active one: Odoo keeps the values of a removed line or
    /// value, deactivated (<c>ptav_active</c> false), with their old price.
    /// </summary>
    /// <param name="templateValues">The template's attribute values</param>
    /// <param name="printNameAttributeIds">The Odoo attributes the companies name as their print-name attribute</param>
    /// <returns>The active value with the lowest id when there are several; null when the template has none</returns>
    internal static ProductTemplateAttributeValueResponse FindPrintNameValue(IEnumerable<ProductTemplateAttributeValueResponse> templateValues,
        ICollection<int> printNameAttributeIds) =>
        templateValues?
            .Where(value => value.PtavActive && value.Attribute != null && printNameAttributeIds.Contains(value.Attribute.Id))
            .OrderBy(value => value.Id)
            .FirstOrDefault();

    /// <summary>
    /// Makes the product's "add a name" checkbox match Odoo: one value, named and priced as the value of Odoo's
    /// print-name attribute on the template. Creates the checkbox when the product has none, where the text box is.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="odooProduct">The Odoo template</param>
    /// <param name="choice">The product's checkbox mapping; null when it has none</param>
    /// <param name="text">The product's print name text box; null when it has none</param>
    /// <param name="mappings">The product's mappings, as read before this step</param>
    /// <param name="tax">The product's tax, for the checkbox's price</param>
    /// <returns>The checkbox, its value, and whether anything changed. A null checkbox when the template has no value
    /// of Odoo's print-name attribute (logged; nothing is changed and the product is retried)</returns>
    private async Task<(ProductAttributeMapping Choice, ProductAttributeValue Value, bool Changed)> SyncPrintNameChoiceAsync(int logEventId,
        Product product, OdooProductResponse odooProduct, ProductAttributeMapping choice, ProductAttributeMapping text,
        IList<ProductAttributeMapping> mappings, OdooProductTax tax)
    {
        var odooValue = FindPrintNameValue(await _odooApiService.GetProductTemplateAttributeValuesAsync(odooProduct.Id), _odooPrintNameAttributeIds);
        if (odooValue == null)
        {
            await _odooLog.WarningAsync(
                $"_____Product '{product.Name}' (ID: {product.Id}) has an optional print name in Odoo, but no value of Odoo's print name attribute to price it. Its print name is left as it is.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (null, null, false);
        }

        var changed = false;

        if (choice == null)
        {
            choice = new ProductAttributeMapping
            {
                ProductId = product.Id,
                ProductAttributeId = _printNameChoiceAttributeId,
                AttributeControlType = AttributeControlType.Checkboxes,
                IsRequired = false,
                // Where the text box is (the text box moves after it), else after the attributes the product already has
                DisplayOrder = text?.DisplayOrder ?? (mappings.Count == 0 ? 0 : mappings.Max(m => m.DisplayOrder) + 1)
            };
            await _productAttributeService.InsertProductAttributeMappingAsync(choice);
            await _odooLog.InformationAsync(
                $"_____Added the \"add a name\" checkbox to product '{product.Name}' (ID: {product.Id}).",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            changed = true;
        }

        var name = odooValue.Name ?? odooValue.DisplayName ?? "Add Name";
        var price = tax.ToNopPrice(odooValue.PriceExtra);

        // The checkbox has exactly one value: the one the customer ticks to add a name
        var values = (await _productAttributeService.GetProductAttributeValuesAsync(choice.Id)).ToList();
        var value = values.FirstOrDefault();
        foreach (var extraValue in values.Skip(1))
        {
            await _productAttributeService.DeleteProductAttributeValueAsync(extraValue);
            changed = true;
        }

        if (value == null)
        {
            value = new ProductAttributeValue
            {
                ProductAttributeMappingId = choice.Id,
                Name = name,
                PriceAdjustment = price,
                AttributeValueType = AttributeValueType.Simple,
                IsPreSelected = false,
                DisplayOrder = 0
            };
            await _productAttributeService.InsertProductAttributeValueAsync(value);
            changed = true;
        }
        else if (value.Name != name || value.PriceAdjustment != price || value.PriceAdjustmentUsePercentage || value.IsPreSelected)
        {
            value.Name = name;
            value.PriceAdjustment = price;
            value.PriceAdjustmentUsePercentage = false;
            value.IsPreSelected = false;
            await _productAttributeService.UpdateProductAttributeValueAsync(value);
            await _odooLog.InformationAsync(
                $"_____The \"add a name\" checkbox of product '{product.Name}' (ID: {product.Id}) is now '{name}', {price:0.00} extra.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            changed = true;
        }

        return (choice, value, changed);
    }

    /// <summary>
    /// Makes the product's print name match Odoo's <c>estore_print_name</c> (<see cref="GetPrintNameShape"/>): none
    /// removes the text box and the "add a name" checkbox; required keeps a required text box; optional keeps a text box
    /// the customer may fill in or, while an "add a name" attribute is set, a checkbox priced at the extra Odoo charges
    /// for the name and a text box that shows, and must be filled in, only when the checkbox is ticked. A text box takes
    /// no values, so it is in no combination; the checkbox takes a value but is in no combination either, and CW.Core's
    /// catalogue finds a line's combination without it and adds its price to the combination's. Mappings of other
    /// attributes are not touched, nor a print name mapping that is not a text box, nor a checkbox mapping that is not
    /// a checkbox. Where Odoo asks for a print name, also removes the product's specification made from Odoo's own
    /// print-name attribute, which the text box replaces. Does nothing while no print-name attribute is set.
    /// </summary>
    /// <returns>Whether the step completed (false: the error is logged, and the product must not be recorded as
    /// synced), and whether it changed the product's mappings or specifications.</returns>
    private async Task<(bool Succeeded, bool Changed)> SyncPrintNameAttributeAsync(int logEventId, Product product,
        OdooProductResponse odooProduct, OdooProductTax tax)
    {
        if (_printNameAttributeId <= 0)
            return (true, false);

        try
        {
            var requirement = ParsePrintNameRequirement(odooProduct.PrintName);
            if (requirement == null)
                await _odooLog.WarningAsync(
                    $"_____Odoo print name '{odooProduct.PrintName}' of product '{product.Name}' (ID: {product.Id}) is not none, optional or required; treated as none.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            // The text box replaces the specification only where Odoo asks for a print name
            var specificationRemoved = requirement is PrintNameRequirement.Optional or PrintNameRequirement.Required
                && await RemovePrintNameSpecificationsAsync(logEventId, product, odooProduct);

            var mappings = await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(product.Id);
            var text = mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameAttributeId);
            var choice = _printNameChoiceAttributeId > 0
                ? mappings.FirstOrDefault(m => m.ProductAttributeId == _printNameChoiceAttributeId)
                : null;

            if (text != null && text.AttributeControlType != AttributeControlType.TextBox)
            {
                await _odooLog.WarningAsync(
                    $"_____The print name attribute of product '{product.Name}' (ID: {product.Id}) is a {text.AttributeControlType}, not a text box. Left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, specificationRemoved);
            }

            if (choice != null && choice.AttributeControlType != AttributeControlType.Checkboxes)
            {
                await _odooLog.WarningAsync(
                    $"_____The \"add a name\" attribute of product '{product.Name}' (ID: {product.Id}) is a {choice.AttributeControlType}, not checkboxes. Its print name is left as it is.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, specificationRemoved);
            }

            var shape = GetPrintNameShape(requirement, _printNameChoiceAttributeId > 0);
            var changed = specificationRemoved;

            // A checkbox goes where there is no optional print name to price, and where the "add a name" attribute is
            // now another one or None. The one that showed the text box is found through the text box's condition,
            // because the setting may no longer name its attribute.
            var checkboxIds = text == null || string.IsNullOrEmpty(text.ConditionAttributeXml)
                ? new HashSet<int>()
                : (await _productAttributeParser.ParseProductAttributeMappingsAsync(text.ConditionAttributeXml))
                    .Select(mapping => mapping.Id)
                    .ToHashSet();
            if (choice != null)
                checkboxIds.Add(choice.Id);

            foreach (var stale in mappings.Where(mapping => mapping.AttributeControlType == AttributeControlType.Checkboxes
                         && checkboxIds.Contains(mapping.Id) && (!shape.Choice || mapping.Id != choice?.Id)).ToList())
            {
                await _productAttributeService.DeleteProductAttributeMappingAsync(stale);
                await _odooLog.InformationAsync(shape.Choice
                        ? $"_____Removed the \"add a name\" checkbox of another attribute from product '{product.Name}' (ID: {product.Id}): the \"add a name\" attribute has changed."
                        : $"_____Removed the \"add a name\" checkbox from product '{product.Name}' (ID: {product.Id}): its print name is not optional in Odoo, or no \"add a name\" attribute is set.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                if (stale.Id == choice?.Id)
                    choice = null;
                changed = true;
            }

            if (!shape.TextBox)
            {
                if (text == null)
                    return (true, changed);

                await _productAttributeService.DeleteProductAttributeMappingAsync(text);
                await _odooLog.InformationAsync(
                    $"_____Removed the print name attribute from product '{product.Name}' (ID: {product.Id}): it has no print name in Odoo.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            // With the checkbox, the text box applies only while the checkbox's value is ticked
            string conditionXml = null;
            if (shape.Choice)
            {
                var (syncedChoice, choiceValue, choiceChanged) = await SyncPrintNameChoiceAsync(logEventId, product, odooProduct, choice, text, mappings, tax);
                if (syncedChoice == null)
                    return (false, changed);

                choice = syncedChoice;
                changed |= choiceChanged;
                conditionXml = _productAttributeParser.AddProductAttribute(string.Empty, choice, choiceValue.Id.ToString());
            }

            var requiredText = shape.Choice ? "shown by the \"add a name\" checkbox" : shape.TextRequired ? "required" : "optional";

            if (text == null)
            {
                var lastOrder = mappings.Count == 0 ? -1 : mappings.Max(m => m.DisplayOrder);
                text = new ProductAttributeMapping
                {
                    ProductId = product.Id,
                    ProductAttributeId = _printNameAttributeId,
                    AttributeControlType = AttributeControlType.TextBox,
                    IsRequired = shape.TextRequired,
                    ConditionAttributeXml = conditionXml,
                    // After the attributes the product already has, the checkbox included
                    DisplayOrder = Math.Max(lastOrder, choice?.DisplayOrder ?? lastOrder) + 1
                };
                await _productAttributeService.InsertProductAttributeMappingAsync(text);
                await _odooLog.InformationAsync(
                    $"_____Added the print name attribute to product '{product.Name}' (ID: {product.Id}), {requiredText}.",
                    logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
                return (true, true);
            }

            // The text box follows the checkbox that shows it
            var displayOrder = choice != null && text.DisplayOrder <= choice.DisplayOrder ? choice.DisplayOrder + 1 : text.DisplayOrder;

            if (text.IsRequired == shape.TextRequired
                && string.Equals(text.ConditionAttributeXml ?? string.Empty, conditionXml ?? string.Empty, StringComparison.Ordinal)
                && text.DisplayOrder == displayOrder)
                return (true, changed);

            text.IsRequired = shape.TextRequired;
            text.ConditionAttributeXml = conditionXml;
            text.DisplayOrder = displayOrder;
            await _productAttributeService.UpdateProductAttributeMappingAsync(text);
            await _odooLog.InformationAsync(
                $"_____The print name of product '{product.Name}' (ID: {product.Id}) is now {requiredText}.",
                logEventId, entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (true, true);
        }
        catch (Exception ex)
        {
            await _odooLog.ErrorAsync($"_____Error syncing the print name attribute of product {odooProduct.Id}: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "AttributeMapping", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            return (false, false);
        }
    }

    #endregion

    #region Variant sync

    /// <summary>
    /// Creates or updates a combination for each Odoo variant, and stops the sale of the ones Odoo did not return.
    /// </summary>
    /// <returns>False when a variant could not be saved or cannot be ordered, so that the product is synced again on the next run.
    /// A variant whose attributes have no match in nop does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductVariantsAsync(int logEventId,
        Product parentProduct,
        List<ProductVariantResponse> variants,
        List<ProductTemplateAttributeValueResponse> templateAttrValues,
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup,
        OdooProductTax tax)
    {
        var synced = 0;
        var failed = 0;
        var allSaved = true;
        var returnedIds = new HashSet<int>();

        // The product's combinations, loaded once; copied because the service may return a cached list.
        var existingCombinations = (await _productAttributeService.GetAllProductAttributeCombinationsAsync(parentProduct.Id)).ToList();
        var options = await GetOptionsToChooseAsync(parentProduct.Id);

        foreach (var variant in variants)
        {
            try
            {
                if (!variant.Active)
                {
                    await _odooLog.InformationAsync($"_____Skipping inactive variant {variant.Id}",
                        logEventId, entityType: "Variant", odooEntityId: variant.Id);
                    continue;
                }

                var variantSku = GenerateVariantSku(variant, parentProduct.Sku);

                // Build AttributesXml from variant's attribute value IDs
                var isNew = !existingCombinations.Any(combination => IsCombinationOf(combination, variant));
                var attributesXml = await BuildAttributesXmlAsync(logEventId,
                    variant, templateAttrValues, attributeMappingLookup, attrValueLookup, logUnknownOptions: isNew);

                // Check if the combination already exists
                var existingCombination = await FindExistingCombinationAsync(
                    existingCombinations.Where(combination => !returnedIds.Contains(combination.Id)).ToList(), variant, attributesXml, options);
                if (existingCombination != null)
                {
                    // Update existing combination
                    returnedIds.Add(existingCombination.Id);
                    UpdateExistingCombination(existingCombination, variant, tax);
                    await _productAttributeService.UpdateProductAttributeCombinationAsync(existingCombination);
                    synced++;
                    continue;
                }
                if (string.IsNullOrEmpty(attributesXml) && variant.ProductTemplateAttributeValueIds?.Any() == true)
                {
                    await _odooLog.WarningAsync($"_____Could not build AttributesXml for variant {variant.Id} - skipping",
                        logEventId, entityType: "Variant", odooEntityId: variant.Id);
                    failed++;
                    continue;
                }

                var combination = new ProductAttributeCombination
                {
                    ProductId = parentProduct.Id,
                    AttributesXml = attributesXml,
                    Sku = !string.IsNullOrWhiteSpace(variant.DefaultCode) ? variant.DefaultCode : variantSku,
                    StockQuantity = (int)variant.QuantityAvailable,
                    AllowOutOfStockOrders = true,
                    ManufacturerPartNumber = OdooLink(variant.Id),
                    Gtin = !string.IsNullOrWhiteSpace(variant.Barcode) ? variant.Barcode : string.Empty,
                    OverriddenPrice = variant.LstPrice > 0 ? tax.ToNopPrice(variant.LstPrice) : null,
                    MinStockQuantity = 0,
                    NotifyAdminForQuantityBelow = 1,
                };

                await _productAttributeService.InsertProductAttributeCombinationAsync(combination);
                existingCombinations.Add(combination);
                returnedIds.Add(combination.Id);
                await _odooLog.InformationAsync($"_____Created variant combination: {variant.DisplayName} (SKU: {combination.Sku})",
                    logEventId, entityType: "Variant", odooEntityId: variant.Id, nopEntityId: combination.Id);

                synced++;
            }
            catch (Exception ex)
            {
                await _odooLog.WarningAsync($"_____Failed to sync variant {variant.Id}: {ex.Message}",
                    logEventId, fullMessage: ex.ToString(), entityType: "Variant", odooEntityId: variant.Id);
                failed++;
                allSaved = false;
            }
        }

        var allCanBeOrdered = await RetireMissingVariantsAsync(logEventId, parentProduct, returnedIds, attributeMappingLookup.Values);

        await _odooLog.InformationAsync($"_____Variant sync for {parentProduct.Name}: {synced} synced, {failed} failed",
            logEventId, entityType: "Product", nopEntityId: parentProduct.Id);

        return allSaved && allCanBeOrdered;
    }

    /// <summary>
    /// The options a customer chooses a variant by. A checkbox is not one: a line finds its combination without the ones no
    /// combination is made of.
    /// </summary>
    private async Task<List<ProductAttributeMapping>> GetOptionsToChooseAsync(int productId) =>
        (await _productAttributeService.GetProductAttributeMappingsByProductIdAsync(productId))
            .Where(mapping => mapping.ShouldHaveValues() && !mapping.IsNonCombinable() && mapping.AttributeControlType != AttributeControlType.Checkboxes)
            .ToList();

    /// <summary>
    /// Stops the sale of the choices Odoo did not return, such as an archived size. Their combinations stay, so that the orders
    /// and returns that have them still read correctly, but they can no longer be ordered and have no price of their own.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="returnedIds">The combinations of the variants Odoo returned</param>
    /// <param name="odooOptionIds">The product's options in nop that it has in Odoo</param>
    /// <returns>False when a variant cannot be ordered because nop has an option that Odoo does not have, or hides (logged). The
    /// product must then not be recorded as synced: an administrator deletes the option in nop, which Odoo does not notice, and
    /// the next run finishes the work.</returns>
    private async Task<bool> RetireMissingVariantsAsync(int logEventId, Product product, HashSet<int> returnedIds, ICollection<int> odooOptionIds)
    {
        var combinations = await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id);

        // A product with no combination from Odoo is sold as nop sells it: its options, if it has any, are nop's own
        var hasOdooVariants = combinations.Any(combination => IsLinkedToAnotherVariant(combination, link: null));
        var orderable = combinations.Where(combination => returnedIds.Contains(combination.Id)).ToList();

        if (await _orderableCombinationService.SetOrderableCombinationsAsync(product, hasOdooVariants ? returnedIds : null) && hasOdooVariants)
        {
            // A variant whose options changed has its earlier combination too: that one is not named, because the variant is still sold
            var retired = combinations
                .Where(combination => !returnedIds.Contains(combination.Id)
                    && orderable.All(sold => sold.ManufacturerPartNumber != combination.ManufacturerPartNumber))
                .Select(combination => combination.Sku)
                .ToList();
            await _odooLog.InformationAsync(
                $"_____{returnedIds.Count} variant(s) of {product.Name} can be ordered" + (retired.Count > 0 ? $"; not in Odoo, so no longer: {string.Join(", ", retired)}." : "."),
                logEventId, entityType: "Product", nopEntityId: product.Id);
        }

        await ClearPricesOfMissingVariantsAsync(logEventId, product, returnedIds);

        if (!hasOdooVariants)
            return true;

        // A choice with an option its variant does not have matches no combination. A variant without options is the product
        // itself, whatever is chosen, unless another combination has the option
        var options = await GetOptionsToChooseAsync(product.Id);
        var unknownOptions = options
            .Where(option => !odooOptionIds.Contains(option.Id) && (orderable.Count == 0 || orderable.Any(combination => !HasOption(combination, option)
                && (options.Any(other => HasOption(combination, other)) || combinations.Any(other => HasOption(other, option))))))
            .ToList();
        if (unknownOptions.Count == 0)
            return true;

        var names = new List<string>();
        foreach (var option in unknownOptions)
            names.Add((await _productAttributeService.GetProductAttributeByIdAsync(option.ProductAttributeId))?.Name);

        var affected = orderable.Count(combination => unknownOptions.Any(option => !HasOption(combination, option)));
        await _odooLog.WarningAsync(
            $"_____{product.Name}: {(orderable.Count == 0 ? "it" : $"{affected} of its {orderable.Count} variant(s)")} cannot be ordered with {string.Join(", ", names)}, which the product does not have, or hides, in Odoo. Delete that option, and the combinations that use it, on the product's page in nop. The next sync does the rest.",
            logEventId, entityType: "Product", nopEntityId: product.Id);

        return false;
    }

    /// <summary>
    /// Whether a combination is made of an option.
    /// </summary>
    private bool HasOption(ProductAttributeCombination combination, ProductAttributeMapping option) =>
        _productAttributeParser.ParseValues(combination.AttributesXml, option.Id).Any();

    /// <summary>
    /// Clears the own price of the combinations made from Odoo variants that Odoo did not return, such as an archived
    /// size. Nothing updates that price any more, so it could be in another tax basis than the product. Without it nop
    /// charges the product's price plus the extras of its options, which is how Odoo prices a variant too.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="returnedIds">The combinations of the variants Odoo returned</param>
    private async Task ClearPricesOfMissingVariantsAsync(int logEventId, Product product, HashSet<int> returnedIds)
    {
        var missing = (await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id))
            .Where(combination => combination.OverriddenPrice.HasValue
                && !returnedIds.Contains(combination.Id)
                && IsLinkedToAnotherVariant(combination, link: null))
            .ToList();

        foreach (var combination in missing)
        {
            combination.OverriddenPrice = null;
            await _productAttributeService.UpdateProductAttributeCombinationAsync(combination);
        }

        if (missing.Count > 0)
            await _odooLog.InformationAsync(
                $"_____{missing.Count} earlier combination(s) of {product.Name} ({string.Join(", ", missing.Select(c => c.Sku))}): their own price was removed.",
                logEventId, entityType: "Product", nopEntityId: product.Id);
    }

    /// <summary>
    /// Finds the combination to sell an Odoo variant (product.product) with: one with the variant's options, or one of the
    /// variant's own that has them and more. Of several, the first that has every option the product page asks for.
    /// </summary>
    /// <remarks>
    /// nop finds a line's combination by its options and takes the first. So the options count before the Odoo link: a size
    /// deleted in Odoo and created again takes over the combination of the old one. The options of a combination never change,
    /// because the lines, orders and returns that have it are found by them. A variant with new options in Odoo (a fit added to a
    /// shirt, a size renamed) gets a new combination, and the one it had stays with its link: an order not sent yet finds the
    /// variant by it. An option that Odoo no longer has, and nop still asks for, is why one with more options serves too.
    /// </remarks>
    /// <param name="combinations">The product's combinations that no variant of this run has yet</param>
    /// <param name="variant">The Odoo variant</param>
    /// <param name="attributesXml">The variant's options in nop</param>
    /// <param name="options">The options the customer chooses a variant by</param>
    private async Task<ProductAttributeCombination> FindExistingCombinationAsync(IList<ProductAttributeCombination> combinations,
        ProductVariantResponse variant, string attributesXml, IList<ProductAttributeMapping> options)
    {
        var variantOptions = await _productAttributeParser.ParseProductAttributeMappingsAsync(attributesXml);
        var candidates = new List<ProductAttributeCombination>();

        foreach (var combination in combinations)
        {
            var hasVariantOptions = variantOptions.All(option => _productAttributeParser.ParseValues(attributesXml, option.Id).ToHashSet()
                .SetEquals(_productAttributeParser.ParseValues(combination.AttributesXml, option.Id)));

            if (hasVariantOptions && (IsCombinationOf(combination, variant)
                || (variantOptions.Count > 0 && !options.Any(option => variantOptions.All(own => own.Id != option.Id) && HasOption(combination, option)))))
                candidates.Add(combination);
        }

        return candidates.FirstOrDefault(combination => options.Where(option => option.IsRequired).All(option => HasOption(combination, option)))
            ?? candidates.FirstOrDefault();
    }

    /// <summary>
    /// Whether a combination was made for an Odoo variant: by its Odoo link <c>ODOO_{id}</c>, or the link the original sync wrote
    /// (<c>{parentSku}_ODOOVAR_{id}_{code}</c>), so its combinations are adopted rather than duplicated; else by the variant's
    /// code, on a combination not linked to another variant.
    /// </summary>
    private static bool IsCombinationOf(ProductAttributeCombination combination, ProductVariantResponse variant)
    {
        var link = OdooLink(variant.Id);

        return string.Equals(combination.ManufacturerPartNumber, link, StringComparison.Ordinal)
            || combination.ManufacturerPartNumber?.Contains($"_ODOOVAR_{variant.Id}_", StringComparison.Ordinal) == true
            || (!string.IsNullOrWhiteSpace(variant.DefaultCode)
                && string.Equals(combination.Sku, variant.DefaultCode, StringComparison.Ordinal)
                && !IsLinkedToAnotherVariant(combination, link));
    }

    /// <summary>
    /// True when the combination already carries an Odoo link (current or legacy form) for a different variant.
    /// </summary>
    private static bool IsLinkedToAnotherVariant(ProductAttributeCombination combination, string link)
    {
        var mpn = combination.ManufacturerPartNumber;
        return !string.IsNullOrEmpty(mpn)
            && (mpn.StartsWith(OdooLinkPrefix, StringComparison.Ordinal) || mpn.Contains("_ODOOVAR_", StringComparison.Ordinal))
            && !string.Equals(mpn, link, StringComparison.Ordinal);
    }

    private void UpdateExistingCombination(ProductAttributeCombination combination, ProductVariantResponse variant, OdooProductTax tax)
    {
        // Keep the Odoo link and code current (also converts a legacy link to the ODOO_{id} form).
        combination.ManufacturerPartNumber = OdooLink(variant.Id);
        if (!string.IsNullOrWhiteSpace(variant.DefaultCode))
            combination.Sku = variant.DefaultCode;

        combination.StockQuantity = (int)variant.QuantityAvailable;
        combination.Gtin = !string.IsNullOrWhiteSpace(variant.Barcode) ? variant.Barcode : combination.Gtin;
        combination.OverriddenPrice = variant.LstPrice > 0 ? tax.ToNopPrice(variant.LstPrice) : combination.OverriddenPrice;
    }

    /// <summary>
    /// Builds the AttributesXml string that nopCommerce uses to identify a specific variant combination.
    /// 
    /// nopCommerce format:
    ///   <Attributes>
    ///     <ProductAttribute ID="{mappingId}">
    ///       <ProductAttributeValue><Value>{valueId}</Value></ProductAttributeValue>
    ///     </ProductAttribute>
    ///   </Attributes>
    ///
    /// The mapping: variant.ProductTemplateAttributeValueIds contains Odoo PTAV IDs.
    /// Each PTAV has an Attribute (e.g. Color) and a value name (e.g. Red).
    /// We look up the corresponding nopCommerce mapping ID and value ID. An option nop does not have, such as one hidden in
    /// Odoo, is left out, and logged when the variant is new.
    /// </summary>
    private async Task<string> BuildAttributesXmlAsync(int logEventId,
        ProductVariantResponse variant,
        List<ProductTemplateAttributeValueResponse> templateAttrValues,
        Dictionary<int, int> attributeMappingLookup,
        Dictionary<int, int> attrValueLookup,
        bool logUnknownOptions)
    {
        var ptavIds = variant.ProductTemplateAttributeValueIds;
        if (ptavIds == null || !ptavIds.Any())
            return string.Empty;

        var root = new XElement("Attributes");

        // Group by attribute to create one ProductAttribute element per attribute
        var grouped = new Dictionary<int, List<int>>(); // nopMappingId → list of nopValueIds

        foreach (var ptavId in ptavIds)
        {
            if (!attrValueLookup.TryGetValue(ptavId, out var nopValueId))
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____No nopCommerce value mapping for Odoo PTAV {ptavId}",
                        logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
            }

            // Find which attribute this PTAV belongs to
            var ptav = templateAttrValues.FirstOrDefault(v => v.Id == ptavId);
            if (ptav == null)
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____PTAV {ptavId} not found in template attribute values",
                        logEventId, entityType: "AttributeValue", odooEntityId: ptavId);
                continue;
            }

            var odooAttrId = ptav.Attribute.Id;
            if (!attributeMappingLookup.TryGetValue(odooAttrId, out var nopMappingId))
            {
                if (logUnknownOptions)
                    await _odooLog.WarningAsync($"_____No nopCommerce mapping for Odoo attribute {odooAttrId}",
                        logEventId, entityType: "Attribute", odooEntityId: odooAttrId);
                continue;
            }

            if (!grouped.ContainsKey(nopMappingId))
                grouped[nopMappingId] = new List<int>();

            grouped[nopMappingId].Add(nopValueId);
        }

        foreach (var (mappingId, valueIds) in grouped)
        {
            var attrElement = new XElement("ProductAttribute",
                new XAttribute("ID", mappingId.ToString()));

            foreach (var valueId in valueIds)
            {
                attrElement.Add(new XElement("ProductAttributeValue",
                    new XElement("Value", valueId.ToString())));
            }

            root.Add(attrElement);
        }

        return root.ToString(SaveOptions.DisableFormatting);
    }

    #endregion

    #region Image sync

    /// <summary>
    /// What the sync knows of a product's main image, stored with the product: the image last seen in Odoo, and which nop
    /// picture shows each main image Odoo has had. nop owns the pictures after the first one, so the gallery alone does not tell
    /// which of them came from Odoo's main image.
    /// </summary>
    private sealed class MainImageRecord
    {
        /// <summary>The fingerprint of the main image Odoo had when the product was last synced</summary>
        public string LastSeen { get; set; }

        /// <summary>The nop picture of each main image, by its fingerprint; 0 for an image that has none</summary>
        public Dictionary<string, int> Pictures { get; } = new();

        /// <summary>Reads the stored text; null when nothing is stored</summary>
        public static MainImageRecord Parse(string stored)
        {
            if (string.IsNullOrEmpty(stored))
                return null;

            var parts = stored.Split('|');
            var record = new MainImageRecord { LastSeen = parts[0] };
            foreach (var picture in parts.Skip(1).Select(part => part.Split(':')))
                record.Pictures[picture[0]] = int.Parse(picture[1]);

            return record;
        }

        /// <summary>The text to store</summary>
        public override string ToString() =>
            string.Join('|', Pictures.Select(picture => $"{picture.Key}:{picture.Value}").Prepend(LastSeen));
    }

    /// <summary>
    /// A variant of a nop product and the pictures it shows.
    /// </summary>
    private sealed class VariantPictures
    {
        public int CombinationId { get; init; }

        /// <summary>The variant in Odoo; null when it is not active there, or was added in nop</summary>
        public ProductVariantResponse Variant { get; init; }

        /// <summary>The fingerprint of the image the variant shows in Odoo: its own, else the product's main one</summary>
        public string Image { get; init; }

        /// <summary>The variant's pictures that are in the product's gallery; nop shows the first</summary>
        public List<ProductAttributeCombinationPicture> Links { get; init; }

        /// <summary>The picture nop shows for the variant, this run's change included; 0 for none</summary>
        public int PictureId { get; set; }
    }

    /// <summary>What <see cref="GetImageFingerprint"/> answers for no image</summary>
    private const string NoImage = "none";

    /// <summary>
    /// A fingerprint of an Odoo image, stored so that the image can be recognised later without keeping it.
    /// </summary>
    private static string GetImageFingerprint(string base64Image) =>
        string.IsNullOrWhiteSpace(base64Image)
            ? NoImage
            : Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(base64Image)));

    /// <summary>
    /// Odoo sets a product's first image; after that NOP owns its images. On update: a product with
    /// no picture yet gets Odoo's image as its first one; otherwise a change to Odoo's main image is
    /// only reported as a warning (once per change) — NOP's pictures are never replaced.
    /// </summary>
    /// <returns>What is known of the main image; null when the step failed (logged): the product must then not be recorded as
    /// synced.</returns>
    private async Task<MainImageRecord> CheckMainImageOnUpdateAsync(int logEventId, Product product, OdooProductResponse odooProduct)
    {
        try
        {
            var imageSynced = true;
            var fingerprint = GetImageFingerprint(odooProduct.Image1920);
            var pictures = await _productService.GetProductPicturesByProductIdAsync(product.Id);

            // Nothing stored (product synced before this check existed): record a baseline, no warning.
            var mainImage = MainImageRecord.Parse(await _genericAttributeService.GetAttributeAsync<string>(product, OdooMainImageAttribute))
                ?? new MainImageRecord { LastSeen = fingerprint };

            // Synced when only the image last seen was stored: the product's first picture is that image
            if (mainImage.Pictures.Count == 0)
                mainImage.Pictures[mainImage.LastSeen] = pictures.FirstOrDefault()?.PictureId ?? 0;

            if (pictures.Count == 0)
                imageSynced = await SyncProductMainImageAsync(logEventId, product, odooProduct, mainImage);
            else if (!string.Equals(mainImage.LastSeen, fingerprint, StringComparison.Ordinal))
                await _odooLog.WarningAsync(
                    $"Odoo's main image for product '{product.Name}' (ID: {product.Id}) has changed since NOP last saw it. NOP keeps its own images — update the picture manually if the new one is wanted.",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            mainImage.LastSeen = fingerprint;
            await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, mainImage.ToString());

            return imageSynced ? mainImage : null;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____Could not check the main image for product {product.Id}, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", nopEntityId: product.Id);

            return null;
        }
    }

    /// <summary>
    /// Adds Odoo's main image to a product that has no picture, and notes in <paramref name="mainImage"/> which picture it is.
    /// </summary>
    /// <returns>False when the image could not be saved (logged): the product must then not be recorded as synced, so that
    /// the next run tries again. No image, or one nop cannot read, does not count: trying again would not change that.</returns>
    private async Task<bool> SyncProductMainImageAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        MainImageRecord mainImage)
    {
        var fingerprint = GetImageFingerprint(odooProduct.Image1920);
        if (fingerprint == NoImage)
        {
            mainImage.Pictures[fingerprint] = 0;
            return true;
        }

        try
        {
            var (image, mimeType) = await ReadImageAsync(logEventId, odooProduct.Image1920,
                $"Odoo's main image of product '{product.Name}'", "Product", odooProduct.Id, product.Id);
            if (image == null)
            {
                mainImage.Pictures[fingerprint] = 0;
                return true;
            }

            var picture = await InsertPictureAsync(image, mimeType, product.Name);
            await _productService.InsertProductPictureAsync(new ProductPicture
            {
                ProductId = product.Id,
                PictureId = picture.Id,
                DisplayOrder = 0
            });
            mainImage.Pictures[fingerprint] = picture.Id;
            await _odooLog.InformationAsync($"_____Synced main image for product {product.Name} (Picture ID: {picture.Id})",
                logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____The main image of product '{product.Name}' (ID: {product.Id}) could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return false;
        }
    }

    /// <summary>
    /// Gives every variant without a picture the one it has in Odoo. nop shows a variant's picture only when it is in the
    /// product's gallery, so each different image is added there once, after the pictures the product has, and the variants
    /// that share it are linked to the same one. A variant that has a picture keeps it: after the first one nop owns them. Only
    /// the main picture, which a variant shows while Odoo has no image of its own for it, makes way for that image.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="product">The nop product</param>
    /// <param name="odooProduct">The Odoo product, for its main image</param>
    /// <param name="mainImage">What is known of the product's main image</param>
    /// <param name="variants">The product's variants in Odoo</param>
    /// <param name="templateAttrValues">The product's options in Odoo</param>
    /// <param name="attrValueLookup">The nop option of each Odoo option</param>
    /// <returns>False when a picture could not be saved (logged): the product must then not be recorded as synced</returns>
    private async Task<bool> SyncVariantPicturesAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        MainImageRecord mainImage, List<ProductVariantResponse> variants, List<ProductTemplateAttributeValueResponse> templateAttrValues,
        Dictionary<int, int> attrValueLookup)
    {
        var mainFingerprint = GetImageFingerprint(odooProduct.Image1920);
        var activeVariants = variants.Where(variant => variant.Active).ToList();

        // They all look like the product: nop shows its first picture for a variant without one
        if (activeVariants.All(variant => string.IsNullOrWhiteSpace(variant.ImageVariant1920) || variant.ImageVariant1920 == odooProduct.Image1920))
            return true;

        try
        {
            var gallery = (await _productService.GetProductPicturesByProductIdAsync(product.Id)).ToList();
            var variantByLink = activeVariants.ToDictionary(variant => OdooLink(variant.Id));
            var shown = new List<VariantPictures>();
            foreach (var combination in await _productAttributeService.GetAllProductAttributeCombinationsAsync(product.Id))
            {
                var variant = variantByLink.GetValueOrDefault(combination.ManufacturerPartNumber ?? string.Empty);
                var links = (await _productAttributeService.GetProductAttributeCombinationPicturesAsync(combination.Id))
                    .Where(link => gallery.Any(picture => picture.PictureId == link.PictureId))
                    .ToList();
                shown.Add(new VariantPictures
                {
                    CombinationId = combination.Id,
                    Variant = variant,
                    Image = variant == null ? null
                        : string.IsNullOrWhiteSpace(variant.ImageVariant1920) ? mainFingerprint : GetImageFingerprint(variant.ImageVariant1920),
                    Links = links,
                    PictureId = links.FirstOrDefault()?.PictureId ?? 0
                });
            }

            // The picture of Odoo's main image. When that one was deleted in nop, the product's first picture took its place,
            // unless it is the picture of a variant with another image. A main image not seen before has no picture yet.
            var mainPictureId = mainImage.Pictures.GetValueOrDefault(mainFingerprint);
            if (mainImage.Pictures.ContainsKey(mainFingerprint) && gallery.All(picture => picture.PictureId != mainPictureId))
            {
                mainPictureId = gallery.FirstOrDefault()?.PictureId ?? 0;
                if (shown.Any(variant => variant.Image != mainFingerprint && variant.Links.Any(link => link.PictureId == mainPictureId)))
                    mainPictureId = 0;
            }

            foreach (var variantsOfImage in shown.Where(variant => variant.Variant != null).GroupBy(variant => variant.Image))
            {
                var isMainImage = variantsOfImage.Key == mainFingerprint;
                var toLink = variantsOfImage
                    .Where(variant => variant.PictureId == 0
                        || (!isMainImage && IsStandIn(mainImage, variant.Links.Select(link => link.PictureId).ToList(), variant.Image)))
                    .ToList();
                if (toLink.Count == 0)
                    continue;

                var pictureId = isMainImage ? mainPictureId : MostShown(variantsOfImage.Except(toLink));

                // An image that was the product's main one has its picture already
                if (pictureId == 0 && mainImage.Pictures.TryGetValue(variantsOfImage.Key, out var knownPictureId)
                    && gallery.Any(picture => picture.PictureId == knownPictureId))
                    pictureId = knownPictureId;

                var isNewPicture = pictureId == 0 && variantsOfImage.Key != NoImage;
                if (isNewPicture)
                    pictureId = await InsertVariantPictureAsync(logEventId, product, odooProduct,
                        variantsOfImage.Select(variant => variant.Variant).ToList(), isMainImage, templateAttrValues);

                // No image in Odoo, or one nop cannot read
                if (pictureId == 0)
                    continue;

                foreach (var variant in toLink)
                {
                    var link = new ProductAttributeCombinationPicture
                    {
                        Id = variant.Links.FirstOrDefault()?.Id ?? 0,
                        PictureId = pictureId,
                        ProductAttributeCombinationId = variant.CombinationId
                    };
                    if (link.Id == 0)
                        await _productAttributeService.InsertProductAttributeCombinationPictureAsync(link);
                    else
                        await _productAttributeService.UpdateProductAttributeCombinationPictureAsync(link);

                    variant.PictureId = pictureId;
                }

                // Into the gallery last: when a link above fails, the next run adds the image again, and a picture that is not in
                // the gallery is not shown
                if (isNewPicture)
                {
                    var productPicture = new ProductPicture
                    {
                        ProductId = product.Id,
                        PictureId = pictureId,
                        DisplayOrder = gallery.Count == 0 ? 0 : gallery.Max(picture => picture.DisplayOrder) + 1
                    };
                    await _productService.InsertProductPictureAsync(productPicture);
                    gallery.Add(productPicture);
                }

                if (isMainImage && mainImage.Pictures.GetValueOrDefault(mainFingerprint) != pictureId)
                {
                    mainImage.Pictures[mainFingerprint] = pictureId;
                    await _genericAttributeService.SaveAttributeAsync(product, OdooMainImageAttribute, mainImage.ToString());
                }

                await _odooLog.InformationAsync(
                    $"_____{toLink.Count} variant(s) of {product.Name} got {(isNewPicture ? "a new picture" : "a picture the product has")} (Picture ID: {pictureId})",
                    logEventId, entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);
            }

            await SyncOptionPicturesAsync(shown, mainImage, templateAttrValues, attrValueLookup, gallery);

            return true;
        }
        catch (Exception ex)
        {
            await _odooLog.WarningAsync($"_____The variants' pictures of product '{product.Name}' (ID: {product.Id}) could not be saved, tried again at the next sync: {ex.Message}",
                logEventId, fullMessage: ex.ToString(), entityType: "Product", odooEntityId: odooProduct.Id, nopEntityId: product.Id);

            return false;
        }
    }

    /// <summary>
    /// Whether a variant or an option shows the picture of a main image only because Odoo had no image of its own for it: that
    /// picture is the only one it has, and it holds another image than the one Odoo has now.
    /// </summary>
    private static bool IsStandIn(MainImageRecord mainImage, List<int> pictureIds, string image) =>
        pictureIds.Count == 1
        && mainImage.Pictures.ContainsValue(pictureIds[0])
        && mainImage.Pictures.GetValueOrDefault(image) != pictureIds[0];

    /// <summary>
    /// The picture most of the variants show, the lowest identifier on a draw; 0 when none of them has a picture.
    /// </summary>
    private static int MostShown(IEnumerable<VariantPictures> variants) =>
        variants
            .Where(variant => variant.PictureId != 0)
            .GroupBy(variant => variant.PictureId)
            .OrderByDescending(variantsOfPicture => variantsOfPicture.Count())
            .ThenBy(variantsOfPicture => variantsOfPicture.Key)
            .FirstOrDefault()?.Key ?? 0;

    /// <summary>
    /// Adds the image that some of a product's variants share to nop's pictures, named after the product and the options those
    /// variants have in common ("Staff Polo, White").
    /// </summary>
    /// <returns>The picture's identifier; 0 when nop cannot read the image (logged)</returns>
    private async Task<int> InsertVariantPictureAsync(int logEventId, Product product, OdooProductResponse odooProduct,
        List<ProductVariantResponse> variants, bool isMainImage, List<ProductTemplateAttributeValueResponse> templateAttrValues)
    {
        var commonOptions = templateAttrValues
            .Where(value => variants.All(variant => variant.ProductTemplateAttributeValueIds?.Contains(value.Id) == true))
            .Select(value => value.Name ?? value.DisplayName ?? "Unknown");
        var name = string.Join(", ", commonOptions.Prepend(product.Name));

        var (image, mimeType) = await ReadImageAsync(logEventId, isMainImage ? odooProduct.Image1920 : variants[0].ImageVariant1920,
            $"Odoo's image of '{name}'", "Product", odooProduct.Id, product.Id);

        return image == null ? 0 : (await InsertPictureAsync(image, mimeType, name)).Id;
    }

    /// <summary>
    /// Gives the values of the option that decides the picture, such as the colour, the picture their variants show, so that the
    /// picture also follows a customer who chose the colour and no size yet. An option decides it when each of its values has
    /// one image in Odoo and the images differ. A value keeps the picture it has, except a main one once Odoo has an image for it.
    /// </summary>
    /// <param name="shown">The product's variants and the pictures they show</param>
    /// <param name="mainImage">What is known of the product's main image</param>
    /// <param name="templateAttrValues">The product's options in Odoo</param>
    /// <param name="attrValueLookup">The nop option of each Odoo option</param>
    /// <param name="gallery">The product's gallery</param>
    private async Task SyncOptionPicturesAsync(List<VariantPictures> shown, MainImageRecord mainImage,
        List<ProductTemplateAttributeValueResponse> templateAttrValues, Dictionary<int, int> attrValueLookup, List<ProductPicture> gallery)
    {
        foreach (var option in templateAttrValues.GroupBy(value => value.Attribute.Id))
        {
            var variantsByValue = option
                .Select(value => (value.Id, Variants: shown
                    .Where(variant => variant.Variant?.ProductTemplateAttributeValueIds?.Contains(value.Id) == true)
                    .ToList()))
                .Where(value => value.Variants.Count > 0)
                .ToList();

            if (variantsByValue.Any(value => value.Variants.DistinctBy(variant => variant.Image).Count() > 1)
                || variantsByValue.DistinctBy(value => value.Variants[0].Image).Count() < 2)
                continue;

            foreach (var (odooValueId, variants) in variantsByValue)
            {
                var pictureId = MostShown(variants);
                if (pictureId == 0 || !attrValueLookup.TryGetValue(odooValueId, out var valueId))
                    continue;

                var links = (await _productAttributeService.GetProductAttributeValuePicturesAsync(valueId))
                    .Where(link => gallery.Any(picture => picture.PictureId == link.PictureId))
                    .ToList();
                if (links.Count > 0 && (links[0].PictureId == pictureId
                    || !IsStandIn(mainImage, links.Select(link => link.PictureId).ToList(), variants[0].Image)))
                    continue;

                var newLink = new ProductAttributeValuePicture
                {
                    Id = links.FirstOrDefault()?.Id ?? 0,
                    PictureId = pictureId,
                    ProductAttributeValueId = valueId
                };
                if (newLink.Id == 0)
                    await _productAttributeService.InsertProductAttributeValuePictureAsync(newLink);
                else
                    await _productAttributeService.UpdateProductAttributeValuePictureAsync(newLink);
            }
        }
    }

    /// <summary>
    /// The MIME type of an Odoo image, read from its leading bytes — Odoo stores whatever was
    /// uploaded (JPEG, PNG, WebP, GIF…). Falls back to JPEG for anything unrecognised.
    /// nop only re-encodes pictures larger than its maximum size, so a wrong type would otherwise
    /// leave e.g. WebP bytes labelled and served as JPEG.
    /// </summary>
    private static string GetImageMimeType(byte[] image)
    {
        static bool StartsWith(byte[] data, int offset, params byte[] signature) =>
            data.Length >= offset + signature.Length && data.AsSpan(offset, signature.Length).SequenceEqual(signature);

        if (StartsWith(image, 0, 0x89, 0x50, 0x4E, 0x47))
            return MimeTypes.ImagePng;
        if (StartsWith(image, 0, 0x47, 0x49, 0x46, 0x38))
            return MimeTypes.ImageGif;
        if (StartsWith(image, 0, 0x52, 0x49, 0x46, 0x46) && StartsWith(image, 8, 0x57, 0x45, 0x42, 0x50))
            return MimeTypes.ImageWebp;

        return MimeTypes.ImageJpeg;
    }

    /// <summary>
    /// Reads an Odoo image the way nop stores it: checked, and made smaller when it is above nop's maximum size. An image nop
    /// cannot read is logged here.
    /// </summary>
    /// <param name="logEventId">The run's log event</param>
    /// <param name="base64Image">The image as Odoo sends it</param>
    /// <param name="description">What the image is, to begin the log line with</param>
    /// <param name="entityType">The type of the log line</param>
    /// <param name="odooEntityId">The Odoo record the image belongs to</param>
    /// <param name="nopEntityId">The nop record it is for</param>
    /// <returns>The image and its MIME type; a null image when nop cannot read it, such as an SVG</returns>
    private async Task<(byte[] Image, string MimeType)> ReadImageAsync(int logEventId, string base64Image, string description,
        string entityType, int odooEntityId, int nopEntityId)
    {
        try
        {
            var image = Convert.FromBase64String(base64Image);
            var mimeType = GetImageMimeType(image);

            return (await _pictureService.ValidatePictureAsync(image, mimeType, description), mimeType);
        }
        catch (Exception ex) when (ex is FormatException or NopException)
        {
            await _odooLog.WarningAsync($"_____{description} is not an image nop can read (an SVG, for example), so it was not added.",
                logEventId, fullMessage: ex.ToString(), entityType: entityType, odooEntityId: odooEntityId, nopEntityId: nopEntityId);

            return (null, null);
        }
    }

    /// <summary>
    /// Adds an image read by <see cref="ReadImageAsync"/> to nop's pictures.
    /// </summary>
    /// <param name="image">The image</param>
    /// <param name="mimeType">Its MIME type</param>
    /// <param name="name">The name of what it shows: its file name, alternative text and title</param>
    /// <returns>The picture</returns>
    private async Task<Picture> InsertPictureAsync(byte[] image, string mimeType, string name) =>
        await _pictureService.InsertPictureAsync(image, mimeType, await _pictureService.GetPictureSeNameAsync(name),
            altAttribute: name, titleAttribute: name, isNew: true, validateBinary: false);

    #endregion

    #region SKU generation

    private string GenerateVariantSku(ProductVariantResponse variant, string parentProductSku)
    {

        var odooSku = !string.IsNullOrWhiteSpace(variant.DefaultCode) ? variant.DefaultCode : "NONE";

        return $"{parentProductSku}_ODOOVAR_{variant.Id}_{odooSku}";
    }

    #endregion

    #region Helpers

    private DateTime ParseOdooDateTime(string odooDateTimeString)
    {
        if (string.IsNullOrWhiteSpace(odooDateTimeString))
            return DateTime.UtcNow;

        if (DateTime.TryParse(odooDateTimeString, out var result))
            return DateTime.SpecifyKind(result, DateTimeKind.Utc);

        return DateTime.UtcNow;
    }

    #endregion

    #endregion

    #region Methods

    /// <inheritdoc/>
    public async Task<ProductSyncResult> SyncOdooProductsAsync(int logEventId)
    {
        // Reset per-run caches and preload the lookups used for every product: Odoo departments
        // (for department ACL) and the Odoo→nop store mapping (for store visibility).
        _nopDepartmentCache.Clear();
        var odooDepartments = await _odooApiService.FetchDepartmentsAsync();
        _odooDeptById = odooDepartments.ToDictionary(d => d.Id);
        _nopStoreIdByOdooStoreId = await _storeMapService.GetNopStoreIdLookupAsync();
        _activeOdooStoreIds = (await _odooApiService.FetchStoresAsync())
            .Where(store => store.Active)
            .Select(store => store.Id)
            .ToHashSet();
        _productIdByOdooLink = await LoadOdooLinkedProductsAsync();

        // Odoo's taxes and nop's tax settings: without them no price can be written, and the run stops here
        _taxRules = await _productTaxService.LoadRulesAsync(_nopStoreIdByOdooStoreId.Values.Distinct().ToList());
        await _odooLog.InformationAsync(_taxRules.Description, logEventId, entityType: "ProductSync");
        _untaxedProductNames.Clear();

        // The print-name attribute, checked once per run: one deleted from nop since it was chosen syncs nothing.
        _printNameAttributeId = _settings.PrintNameProductAttributeId;
        if (_printNameAttributeId > 0 && await _productAttributeService.GetProductAttributeByIdAsync(_printNameAttributeId) == null)
        {
            await _odooLog.WarningAsync(
                $"The print name attribute set on the Odoo Settings page (ID {_printNameAttributeId}) no longer exists in nop. Print names are not synced in this run.",
                logEventId, entityType: "ProductSync");
            _printNameAttributeId = 0;
        }

        // The "add a name" checkbox attribute, checked the same way; it is used only with a print-name attribute
        _printNameChoiceAttributeId = _printNameAttributeId > 0 ? _settings.PrintNameChoiceProductAttributeId : 0;
        if (_printNameChoiceAttributeId == _printNameAttributeId)
            _printNameChoiceAttributeId = 0;
        else if (_printNameChoiceAttributeId > 0 && await _productAttributeService.GetProductAttributeByIdAsync(_printNameChoiceAttributeId) == null)
        {
            await _odooLog.WarningAsync(
                $"The \"add a name\" attribute set on the Odoo Settings page (ID {_printNameChoiceAttributeId}) no longer exists in nop. Optional print names are synced as plain text boxes in this run.",
                logEventId, entityType: "ProductSync");
            _printNameChoiceAttributeId = 0;
        }

        // Odoo's own print-name attribute becomes the text box, not a specification as well
        _odooPrintNameAttributeIds.Clear();
        _printNameSpecificationAttributeIds.Clear();
        if (_printNameAttributeId > 0)
            await LoadOdooPrintNameAttributesAsync(logEventId);

        // Every Odoo template the run looks at is counted exactly once (see SyncTally).
        var tally = new SyncTally();

        const int pageSize = 25;

        // Page through the active, sellable templates until Odoo returns a short page.
        for (var offset = 0; ; offset += pageSize)
        {
            var page = await _odooApiService.FetchProductsAsync(pageSize, offset);

            foreach (var odooProduct in page.Records)
                tally.Add(await SyncOdooProductAsync(logEventId, odooProduct));

            await LogUnreadableProductsAsync(logEventId, page, tally);

            // Count, not Records.Count: an unreadable product must not look like the end of the data.
            if (page.Count < pageSize)
                break;
        }

        // Named in the log because a tax the API user may not read looks the same as no tax
        if (_untaxedProductNames.Count > 0)
            await _odooLog.InformationAsync(
                $"{_untaxedProductNames.Count} product(s) have no sales tax in Odoo and are sold without tax: {string.Join(", ", _untaxedProductNames.Take(50))}{(_untaxedProductNames.Count > 50 ? ", ..." : ".")}",
                logEventId, entityType: "ProductSync");

        if (tally.Created + tally.Updated + tally.Skipped == 0)
            await _odooLog.InformationAsync("No active, sellable products found in Odoo to sync.", logEventId, entityType: "ProductSync");

        // Archived templates are excluded from the fetch above, so unpublish them explicitly.
        await UnpublishArchivedProductsAsync(logEventId, tally);

        return new ProductSyncResult(tally.Created, tally.Updated, tally.Skipped);
    }

    #endregion
}
