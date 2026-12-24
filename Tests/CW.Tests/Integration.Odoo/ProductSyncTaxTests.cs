using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Tax;
using Nop.Data;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Catalog;
using Nop.Services.Common;
using Nop.Services.Media;
using Nop.Services.Seo;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Whole product sync runs against a fake Odoo: every price of a product is converted with its tax, a product synced
/// before is converted though nothing moved in Odoo, and a product whose tax nop does not match is left alone.
/// </summary>
[TestFixture]
public class ProductSyncTaxTests
{
    #region Utilities

    private const string MarkerKey = "Odoo.ProductSyncMarker";

    private List<Product> _products = null!;
    private List<ProductAttributeValue> _values = null!;
    private List<ProductAttributeCombination> _combinations = null!;
    private Dictionary<string, object?> _attributes = null!;
    private List<string> _errors = null!;
    private List<string> _information = null!;
    private OdooProductResponse _jacket = null!;
    private List<ProductVariantResponse> _variants = null!;
    private List<ProductAttributeMapping> _mappings = null!;
    private OdooSettings _settings = null!;
    private decimal _nopRate;
    private bool _nopPricesIncludeTax;
    private bool _combinationsFail;
    private int _productUpdates;

    [SetUp]
    public void SetUp()
    {
        _products = new();
        _values = new();
        _combinations = new();
        _attributes = new();
        _errors = new();
        _information = new();
        _variants = [new ProductVariantResponse { Id = 420, Active = true, LstPrice = 96.52, ProductTemplateAttributeValueIds = [92] }];
        _mappings = [new ProductAttributeMapping { Id = 200, ProductId = 1052, ProductAttributeId = 100, AttributeControlType = AttributeControlType.DropdownList }];
        _settings = new OdooSettings();
        _nopPricesIncludeTax = true;
        _combinationsFail = false;
        _nopRate = 10m;
        _productUpdates = 0;
        _jacket = new OdooProductResponse
        {
            Id = 42, Name = "Summit Jacket", DisplayName = "Summit Jacket", Active = true, SaleOk = true, Type = "consu",
            ListPrice = 91.52, CompareListPrice = 120, TaxesId = [1], StoreIds = [2], DepartmentIds = [],
            SyncRevision = 17, WriteDate = "2026-11-30 01:50:16",
            AttributeLineIds = [5], ProductVariantCount = 1, ProductVariantIds = [420]
        };
    }

    /// <summary>A product as an earlier version synced it: Odoo's prices unchanged, no tax category, a marker without tax</summary>
    private Product SyncedBefore()
    {
        var product = new Product
        {
            Id = 1052, Name = "Summit Jacket", Sku = "ODOO_42", ManufacturerPartNumber = "ODOO_42", Published = true, IsShipEnabled = true,
            Price = 91.52m, OldPrice = 120m
        };
        _products.Add(product);
        _values.Add(new ProductAttributeValue { Id = 300, ProductAttributeMappingId = 200, Name = "XXL", PriceAdjustment = 5m });
        _combinations.Add(new ProductAttributeCombination { Id = 400, ProductId = 1052, ManufacturerPartNumber = "ODOO_420", OverriddenPrice = 96.52m });
        _attributes[MarkerKey] = "17|2026-11-30 01:50:16";

        return product;
    }

    private Task<ProductSyncResult> RunAsync()
    {
        var odoo = new Mock<IOdooApiService>();
        odoo.Setup(o => o.FetchDepartmentsAsync()).ReturnsAsync([]);
        odoo.Setup(o => o.FetchStoresAsync()).ReturnsAsync([new OdooStoreResponse { Id = 2, Active = true }]);
        odoo.Setup(o => o.FetchProductsAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new OdooRecordPage<OdooProductResponse>([_jacket], []));
        odoo.Setup(o => o.FetchArchivedProductsAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new OdooRecordPage<OdooProductResponse>([], []));
        odoo.Setup(o => o.GetProductTemplateAttributeLinesAsync(42))
            .ReturnsAsync([new ProductTemplateAttributeLineResponse { Id = 5, Attribute = new Many2One { Id = 9, Name = "Size" } }]);
        odoo.Setup(o => o.GetProductTemplateAttributeValuesAsync(42))
            .ReturnsAsync(
            [
                new ProductTemplateAttributeValueResponse { Id = 92, Name = "XXL", PriceExtra = 5, PtavActive = true, Attribute = new Many2One { Id = 9, Name = "Size" } },
                new ProductTemplateAttributeValueResponse { Id = 97, Name = "Add Name", PriceExtra = 7.5, PtavActive = true, Attribute = new Many2One { Id = 11, Name = "Print name" } }
            ]);
        odoo.Setup(o => o.GetProductAttributesAsync(42))
            .ReturnsAsync([new ProductAttributeResponse { Id = 9, Name = "Size", CreateVariant = "always", DisplayType = "select", Visibility = "visible", AttributeLineIds = [5] }]);
        odoo.Setup(o => o.GetPrintNameAttributeIdsAsync()).ReturnsAsync([11]);
        odoo.Setup(o => o.GetProductAttributesAsync(0)).ReturnsAsync([new ProductAttributeResponse { Id = 11, Name = "Print name" }]);
        odoo.Setup(o => o.GetProductVariantsAsync(42, It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(() => _variants);

        var products = new Mock<IProductService>();
        products.Setup(p => p.GetProductByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => _products.FirstOrDefault(p => p.Id == id));
        products.Setup(p => p.InsertProductAsync(It.IsAny<Product>())).Callback<Product>(p => { p.Id = 1052; _products.Add(p); });
        products.Setup(p => p.UpdateProductAsync(It.IsAny<Product>())).Callback(() => _productUpdates++);

        var attributes = new Mock<IProductAttributeService>();
        attributes.Setup(a => a.GetAllProductAttributesAsync("Size", 0, It.IsAny<int>()))
            .ReturnsAsync(new Nop.Core.PagedList<ProductAttribute>([new ProductAttribute { Id = 100, Name = "Size" }], 0, 10));
        attributes.Setup(a => a.GetProductAttributeByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => new ProductAttribute { Id = id });
        attributes.Setup(a => a.GetProductAttributeMappingsByProductIdAsync(1052)).ReturnsAsync(() => _mappings.ToList());
        attributes.Setup(a => a.InsertProductAttributeMappingAsync(It.IsAny<ProductAttributeMapping>()))
            .Callback<ProductAttributeMapping>(m => { m.Id = 200 + _mappings.Count; _mappings.Add(m); });
        attributes.Setup(a => a.GetProductAttributeValuesAsync(It.IsAny<int>()))
            .ReturnsAsync((int mappingId) => _values.Where(v => v.ProductAttributeMappingId == mappingId).ToList());
        attributes.Setup(a => a.InsertProductAttributeValueAsync(It.IsAny<ProductAttributeValue>()))
            .Callback<ProductAttributeValue>(v => { v.Id = 300 + _values.Count; _values.Add(v); });
        attributes.Setup(a => a.UpdateProductAttributeCombinationAsync(It.IsAny<ProductAttributeCombination>()))
            .Returns(() => _combinationsFail ? Task.FromException(new InvalidOperationException("deadlock")) : Task.CompletedTask);
        attributes.Setup(a => a.GetAllProductAttributeCombinationsAsync(1052)).ReturnsAsync(() => _combinations.ToList());
        attributes.Setup(a => a.InsertProductAttributeCombinationAsync(It.IsAny<ProductAttributeCombination>()))
            .Callback<ProductAttributeCombination>(_combinations.Add);

        // nop's attributes as a background sync sees them: the rows of a product are read once per run, and rows the run
        // adds or deletes do not change that copy
        Dictionary<string, object?>? read = null;
        Dictionary<string, object?> Read() => read ??= new(_attributes);

        var generic = new Mock<IGenericAttributeService>();
        generic.Setup(g => g.GetAttributeAsync<string>(It.IsAny<Product>(), It.IsAny<string>(), 0, null!))
            .ReturnsAsync((Nop.Core.BaseEntity _, string key, int _, string _) => (string)Read().GetValueOrDefault(key)!);
        generic.Setup(g => g.SaveAttributeAsync(It.IsAny<Product>(), It.IsAny<string>(), It.IsAny<string>(), 0))
            .Callback((Nop.Core.BaseEntity _, string key, string? value, int _) =>
            {
                if (!Read().ContainsKey(key))
                {
                    if (!string.IsNullOrEmpty(value) && !_attributes.TryAdd(key, value))
                        throw new InvalidOperationException($"a second row for {key}");
                }
                else if (string.IsNullOrEmpty(value))
                    _attributes.Remove(key);
                else
                {
                    Read()[key] = value;
                    if (_attributes.ContainsKey(key))
                        _attributes[key] = value;
                }
            });

        var storeMap = new Mock<IOdooStoreMapService>();
        storeMap.Setup(s => s.GetNopStoreIdLookupAsync()).ReturnsAsync(new Dictionary<int, int> { [2] = 5 });

        var log = new Mock<IOdooLogService>();
        log.Setup(l => l.ErrorAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _errors.Add(message));

        log.Setup(l => l.InformationAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _information.Add(message));

        var repository = new Mock<IRepository<Product>>();
        repository.Setup(r => r.Table).Returns(() => _products.AsQueryable());

        var taxes = new Mock<IOdooProductTaxService>();
        taxes.Setup(t => t.LoadRulesAsync(new[] { 5 })).ReturnsAsync(() => new OdooProductTaxRules(
            [new OdooTaxResponse { Id = 1, Name = "10% GST", Amount = 10, AmountType = "percent" }], _nopPricesIncludeTax,
            new TaxCategory { Id = 6, Name = "GST" }, [_nopRate]));

        var parser = new Mock<IProductAttributeParser>();
        parser.Setup(p => p.AddProductAttribute(It.IsAny<string>(), It.IsAny<ProductAttributeMapping>(), It.IsAny<string>(), null)).Returns("<Attributes />");
        parser.Setup(p => p.ParseProductAttributeMappingsAsync(It.IsAny<string>())).ReturnsAsync([]);

        var specifications = new Mock<ISpecificationAttributeService>();
        specifications.Setup(s => s.GetSpecificationAttributesByNameAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new Nop.Core.PagedList<SpecificationAttribute>([], 0, 10));

        return new ProductSyncService(products.Object, Mock.Of<IStoreService>(), Mock.Of<IStoreMappingService>(), log.Object, attributes.Object,
            Mock.Of<IPictureService>(), Mock.Of<ICategoryService>(), Mock.Of<IUrlRecordService>(), specifications.Object, odoo.Object,
            storeMap.Object, Mock.Of<IMultiStoreService>(), Mock.Of<IAclOverrideService>(), generic.Object, repository.Object, parser.Object,
            taxes.Object, _settings).SyncOdooProductsAsync(1);
    }

    private void EveryPriceIncludesGst()
    {
        var product = _products.Should().ContainSingle().Subject;
        product.Price.Should().Be(100.672m);
        product.OldPrice.Should().Be(132m);
        product.TaxCategoryId.Should().Be(6);
        product.IsTaxExempt.Should().BeFalse();
        _values.Should().ContainSingle().Which.PriceAdjustment.Should().Be(5.5m);
        _combinations.Should().ContainSingle().Which.OverriddenPrice.Should().Be(106.172m);
        _attributes[MarkerKey].Should().Be("17|2026-11-30 01:50:16|tax 10% ex>inc category 6");
        _errors.Should().BeEmpty();
    }

    #endregion

    [Test]
    public async Task A_new_product_gets_every_price_with_its_tax()
    {
        (await RunAsync()).Should().Be(new ProductSyncResult(1, 0, 0));

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_product_synced_before_is_converted_once_though_odoo_did_not_change()
    {
        SyncedBefore();

        (await RunAsync()).Updated.Should().Be(1);
        EveryPriceIncludesGst();

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1), "nothing is left to convert");
        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_tax_category_changed_in_nop_is_put_back_without_a_full_sync()
    {
        var product = SyncedBefore();
        await RunAsync();
        product.TaxCategoryId = 1;

        (await RunAsync()).Updated.Should().Be(1);

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_product_nop_would_tax_at_another_rate_is_left_as_it_is()
    {
        var product = SyncedBefore();
        _nopRate = 0m;

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));

        product.Price.Should().Be(91.52m);
        product.TaxCategoryId.Should().Be(0);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);
        _attributes[MarkerKey].Should().Be("17|2026-11-30 01:50:16");
        _productUpdates.Should().Be(0);
        _errors.Should().ContainSingle().Which.Should().Contain("Summit Jacket").And.Contain("not synced").And.Contain("nop charges 0%");
    }

    [Test]
    public async Task A_new_product_nop_would_tax_at_another_rate_is_not_created()
    {
        _nopRate = 0m;

        (await RunAsync()).Created.Should().Be(0);

        _products.Should().BeEmpty();
    }

    [Test]
    public async Task A_product_on_no_active_store_is_unpublished_whatever_its_tax()
    {
        var product = SyncedBefore();
        _nopRate = 0m;
        _jacket.StoreIds = [];

        (await RunAsync()).Updated.Should().Be(1);

        product.Published.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Test]
    public async Task A_product_without_tax_in_odoo_keeps_its_prices_and_is_exempt()
    {
        _jacket.TaxesId = [];

        await RunAsync();

        var product = _products.Should().ContainSingle().Subject;
        product.Price.Should().Be(91.52m);
        product.IsTaxExempt.Should().BeTrue();
        product.TaxCategoryId.Should().Be(0);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);
        _information.Should().Contain(line => line.Contains("no sales tax in Odoo") && line.Contains("Summit Jacket"));
    }

    [Test]
    public async Task A_product_with_a_variant_that_could_not_be_saved_is_synced_again()
    {
        SyncedBefore();
        _combinationsFail = true;
        await RunAsync();
        _attributes.GetValueOrDefault(MarkerKey).Should().Be("unfinished");
        _combinations[0].OverriddenPrice = 96.52m;

        _combinationsFail = false;
        (await RunAsync()).Updated.Should().Be(1);

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_sync_that_failed_between_two_changes_of_the_tax_settings_is_done_again()
    {
        SyncedBefore();
        await RunAsync();

        _nopPricesIncludeTax = false;
        _combinationsFail = true;
        await RunAsync();
        _products[0].Price.Should().Be(91.52m);

        _nopPricesIncludeTax = true;
        _combinationsFail = false;
        await RunAsync();

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task Prices_follow_the_nop_setting_both_ways()
    {
        SyncedBefore();
        await RunAsync();

        _nopPricesIncludeTax = false;
        await RunAsync();
        _products[0].Price.Should().Be(91.52m);
        _values[0].PriceAdjustment.Should().Be(5m);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);

        _nopPricesIncludeTax = true;
        await RunAsync();
        EveryPriceIncludesGst();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_variant_no_longer_in_odoo_loses_its_own_price(bool hasLines)
    {
        SyncedBefore();
        _combinations.Add(new ProductAttributeCombination { Id = 401, ProductId = 1052, ManufacturerPartNumber = "ODOO_421", Sku = "S", OverriddenPrice = 91.52m });
        _combinations.Add(new ProductAttributeCombination { Id = 402, ProductId = 1052, Sku = "TYPED", OverriddenPrice = 50m });
        if (!hasLines)
        {
            _jacket.AttributeLineIds = [];
            _jacket.ProductVariantCount = 0;
        }

        await RunAsync();

        _combinations.Single(c => c.Id == 400).OverriddenPrice.Should().Be(hasLines ? 106.172m : null);
        _combinations.Single(c => c.Id == 401).OverriddenPrice.Should().BeNull();
        _combinations.Single(c => c.Id == 402).OverriddenPrice.Should().Be(50m, "it is not from Odoo");
    }

    [Test]
    public async Task A_combo_is_not_synced_as_a_product_without_tax()
    {
        _jacket.Type = "combo";
        _jacket.TaxesId = [];

        await RunAsync();

        _products.Should().BeEmpty();
        _errors.Should().ContainSingle().Which.Should().Contain("combo");
    }

    [Test]
    public async Task The_extra_of_a_print_name_follows_the_tax_also_on_a_product_that_did_not_change()
    {
        SyncedBefore();
        _settings.PrintNameProductAttributeId = 500;
        _settings.PrintNameChoiceProductAttributeId = 501;
        _jacket.PrintName = "optional";

        await RunAsync();
        var extra = _values.Single(v => v.Name == "Add Name");
        extra.PriceAdjustment.Should().Be(8.25m);

        extra.PriceAdjustment = 7.5m;
        (await RunAsync()).Updated.Should().Be(1);
        extra.PriceAdjustment.Should().Be(8.25m);
    }
}
