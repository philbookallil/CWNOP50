using Nop.Plugin.Integration.Odoo.Models.Responses;
#pragma warning disable CS8632

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Contract for all Odoo JSON-2 API operations (Odoo 19 and later; the client runs Odoo 20).
/// </summary>
public interface IOdooApiService
{
    /// <summary>
    /// Tests the saved connection (URL, database and API key from the settings) by:
    ///   1. Calling /web/version to retrieve server version info (unauthenticated).
    ///   2. Calling /json/2/res.users/context_get to verify the API key resolves to a real user.
    ///   3. Counting published products available in the database.
    /// A saved key this server cannot read fails the test with that message.
    /// </summary>
    /// <returns>A <see cref="OdooConnectionResult"/> containing version, user, and product count.</returns>
    Task<OdooConnectionResult> TestConnectionAsync();

    /// <summary>
    /// Checks what the saved API user may do, which of the fields the plugin names exist, and that the configured
    /// product codes find a product. Read-only: nothing is created or changed in Odoo. It covers the rights on each
    /// model, not the record rules that may hide single records.
    /// </summary>
    Task<IList<OdooAccessCheck>> CheckAccessAsync();

    /// <summary>
    /// Whether an Odoo model has a field the API user can see (<c>fields_get</c>). Read-only.
    /// </summary>
    /// <param name="model">The Odoo model, e.g. <c>res.partner</c>.</param>
    /// <param name="field">The field's technical name.</param>
    Task<bool> HasFieldAsync(string model, string field);

    /// <summary>
    /// The Odoo product attributes the companies name as their print-name attribute
    /// (<c>res.company.cp_print_name_attribute_id</c>); empty when Odoo has no such field. Read-only.
    /// </summary>
    Task<IList<int>> GetPrintNameAttributeIdsAsync();

    /// <summary>
    /// Fetches a page of active, sellable product templates, read product by product: a product Odoo
    /// returns in an unexpected shape is reported in the page's errors instead of failing the page.
    /// </summary>
    Task<OdooRecordPage<OdooProductResponse>> FetchProductsAsync(int limit = 100, int offset = 0);

    /// <summary>
    /// The active taxes the API user can read (<c>account.tax</c>), with their rate and whether a product's price
    /// already includes them. Read-only.
    /// </summary>
    Task<List<OdooTaxResponse>> GetTaxesAsync();

    /// <summary>
    /// Fetches every active variant (<c>product.product</c>) of a product template, however many there are. Read-only.
    /// </summary>
    /// <param name="productId">The id of the Odoo template</param>
    /// <returns>The variants, in the order of their ids</returns>
    Task<List<ProductVariantResponse>> GetProductVariantsAsync(int productId);
    Task<List<ProductTemplateAttributeLineResponse>> GetProductTemplateAttributeLinesAsync(int productId);
    Task<List<ProductTemplateAttributeValueResponse>> GetProductTemplateAttributeValuesAsync(int productId);
    Task<List<ProductAttributeResponse>> GetProductAttributesAsync(int productTemplateId = 0);

    // ── Partner / Branch endpoints ───────────────────────────────────────────

    /// <summary>
    /// Fetches all Odoo stores (estore.store), including their linked companies and departments.
    /// </summary>
    /// <returns>List of Odoo store records.</returns>
    Task<List<OdooStoreResponse>> FetchStoresAsync();

    /// <summary>
    /// Fetches all Odoo departments (estore.department), including archived ones and their parent store.
    /// </summary>
    /// <returns>List of Odoo department records.</returns>
    Task<List<OdooDepartmentResponse>> FetchDepartmentsAsync();

    /// <summary>
    /// Fetches a page of archived product templates (id + default_code only), read product by product.
    /// </summary>
    Task<OdooRecordPage<OdooProductResponse>> FetchArchivedProductsAsync(int limit, int offset);

    /// <summary>
    /// Retrieves all child partners of a given parent company that have type = "delivery".
    /// These map to nopCommerce Branches, except the ones the eStore marked as its own delivery addresses.
    /// </summary>
    /// <param name="parentPartnerId">The Odoo res.partner ID of the parent company.</param>
    /// <param name="readAddressType">Whether to read the eStore address type (<see cref="OdooPartnerResponse.AddressType"/>):
    /// only when <see cref="HasFieldAsync"/> found the field, since Odoo refuses a request naming a field it does not have.</param>
    /// <returns>The delivery addresses, read one by one: one Odoo returned in an unexpected shape is in the errors, not thrown.</returns>
    Task<OdooRecordPage<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType);

    /// <summary>
    /// Retrieves the given res.partner records (including archived ones), e.g. a store's companies,
    /// which map to nopCommerce head-office Branches.
    /// </summary>
    /// <param name="partnerIds">The Odoo res.partner IDs.</param>
    /// <returns>The partners that exist, read one by one: one Odoo returned in an unexpected shape is in the errors, not
    /// thrown. Ids that no longer exist in Odoo are in neither list.</returns>
    Task<OdooRecordPage<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds);

    // ── Order endpoints ──────────────────────────────────────────────────────

    /// <summary>
    /// The product.product id of the active product with the given internal reference (default_code), or null.
    /// </summary>
    Task<int?> GetProductVariantIdByCodeAsync(string defaultCode);

    /// <summary>
    /// Sends a nop order to the addon (<c>estore.store/estore_import_order</c>). Odoo checks every line first and makes
    /// all of its sales orders or none; sending the same order number again makes nothing and answers the status.
    /// </summary>
    /// <param name="payload">The order.</param>
    /// <returns>Odoo's answer, the order's status, as Odoo sent it (JSON).</returns>
    /// <exception cref="OdooApiException">Odoo answered with an error; <see cref="OdooApiException.HttpStatus"/> says
    /// which.</exception>
    Task<string> ImportOrderAsync(OdooImportPayload payload);

    /// <summary>
    /// Reads a nop order's status from the addon (<c>estore.store/estore_order_status</c>). Read-only.
    /// </summary>
    /// <param name="storeId">The Odoo store.</param>
    /// <param name="orderNumber">The nop order number.</param>
    /// <returns>Odoo's answer as it sent it (JSON); <c>found</c> is false for an order Odoo does not have.</returns>
    Task<string> GetOrderStatusAsync(int storeId, string orderNumber);
}

/// <summary>
/// One line of the access check.
/// </summary>
/// <param name="Name">What was checked: an Odoo model or a configured product.</param>
/// <param name="Ok">Whether everything needed is there.</param>
/// <param name="Detail">What is allowed, or what is missing.</param>
public record OdooAccessCheck(string Name, bool Ok, string Detail);

/// <summary>
/// Result returned from a connection test.
/// </summary>
public record OdooConnectionResult(
    bool Success,
    string? OdooVersion,
    string? LoggedInUser,
    int? ProductCount,
    string? ErrorMessage
);
