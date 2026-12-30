using System.Xml.Linq;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Seo;
using Nop.Core.Domain.Tax;
using Nop.Data;
using Nop.Plugin.CW.Core.Services.Catalog;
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
/// Runs the product sync against a fake Odoo and a nop kept in lists: one product, the Summit Jacket, with one variant.
/// A test changes what Odoo answers or makes a nop service fail, and runs it as often as it needs.
/// </summary>
public abstract class ProductSyncRunTestsBase
{
    protected const string MarkerKey = "Odoo.ProductSyncMarker";

    protected List<Product> _products = null!;
    protected List<ProductAttributeValue> _values = null!;
    protected List<ProductAttributeCombination> _combinations = null!;
    protected Dictionary<string, object?> _attributes = null!;
    protected List<string> _errors = null!;
    protected List<string> _information = null!;
    protected OdooProductResponse _jacket = null!;
    protected List<ProductVariantResponse> _variants = null!;
    protected List<ProductAttributeMapping> _mappings = null!;
    protected OdooSettings _settings = null!;
    protected decimal _nopRate;
    protected bool _nopPricesIncludeTax;
    protected bool _combinationsFail;
    protected int _productUpdates;
    protected List<string> _warnings = null!;
    protected List<ProductPicture> _pictures = null!;
    protected List<Category> _categories = null!;
    protected List<ProductCategory> _productCategories = null!;
    protected bool _picturesFail;
    protected bool _imageUnreadable;
    protected bool _categoriesFail;
    protected bool _categoryRemovalsFail;
    protected bool _productPicturesFail;
    protected bool _urlsFail;
    protected bool _variantsFail;
    protected List<(byte[] Image, bool Validate)> _savedImages = null!;
    protected Dictionary<string, string> _urls = null!;
    protected List<ProductTemplateAttributeValueResponse> _options = null!;
    protected List<ProductAttributeCombinationPicture> _combinationPictures = null!;
    protected List<ProductAttributeValuePicture> _valuePictures = null!;
    protected List<string> _pictureNames = null!;
    protected bool _combinationPicturesFail;
    protected int _failingCombinationId;
    protected bool _mainPictureFails;
    protected bool _valuePicturesFail;
    protected List<OdooDepartmentResponse> _odooDepartments = null!;
    protected Dictionary<int, int> _nopStoreIds = null!;
    protected IMultiStoreService _multiStores = null!;
    protected IStoreMappingService _storeMappings = null!;
    protected IAclOverrideService _acl = null!;
    protected bool _savedSubjectToAcl;
    protected bool _hidingFails;

    /// <summary>What nop makes of an image it has checked, such as a smaller copy</summary>
    protected static readonly byte[] CheckedImage = [9, 9];

    /// <summary>An image nop cannot read</summary>
    protected static readonly byte[] SvgImage = [0x3C, 0x73, 0x76, 0x67];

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
        _warnings = new();
        _pictures = new();
        _categories = new();
        _productCategories = new();
        _picturesFail = false;
        _imageUnreadable = false;
        _categoriesFail = false;
        _categoryRemovalsFail = false;
        _productPicturesFail = false;
        _urlsFail = false;
        _variantsFail = false;
        _savedImages = new();
        _urls = new();
        _combinationPictures = new();
        _valuePictures = new();
        _pictureNames = new();
        _combinationPicturesFail = false;
        _failingCombinationId = 0;
        _mainPictureFails = false;
        _valuePicturesFail = false;
        _odooDepartments = new();
        _nopStoreIds = new() { [2] = 5 };
        _multiStores = Mock.Of<IMultiStoreService>();
        _storeMappings = Mock.Of<IStoreMappingService>();
        _acl = Mock.Of<IAclOverrideService>();
        _savedSubjectToAcl = false;
        _hidingFails = false;
        _options =
        [
            new ProductTemplateAttributeValueResponse { Id = 92, Name = "XXL", PriceExtra = 5, PtavActive = true, Attribute = new Many2One { Id = 9, Name = "Size" } },
            new ProductTemplateAttributeValueResponse { Id = 97, Name = "Add Name", PriceExtra = 7.5, PtavActive = true, Attribute = new Many2One { Id = 11, Name = "Print name" } }
        ];
        _jacket = new OdooProductResponse
        {
            Id = 42, Name = "Summit Jacket", DisplayName = "Summit Jacket", Active = true, SaleOk = true, Type = "consu",
            ListPrice = 91.52, CompareListPrice = 120, TaxesId = [1], StoreIds = [2], DepartmentIds = [],
            SyncRevision = 17, WriteDate = "2026-11-30 01:50:16",
            AttributeLineIds = [5], ProductVariantCount = 1, ProductVariantIds = [420]
        };
    }

    /// <summary>A product as an earlier version synced it: Odoo's prices unchanged, no tax category, a marker without tax</summary>
    protected Product SyncedBefore()
    {
        var product = new Product
        {
            Id = 1052, Name = "Summit Jacket", Sku = "ODOO_42", ManufacturerPartNumber = "ODOO_42", Published = true, IsShipEnabled = true,
            Price = 91.52m, OldPrice = 120m
        };
        _products.Add(product);
        _values.Add(new ProductAttributeValue { Id = 300, ProductAttributeMappingId = 200, Name = "XXL", PriceAdjustment = 5m });
        _combinations.Add(new ProductAttributeCombination { Id = 400, ProductId = 1052, ManufacturerPartNumber = "ODOO_420", AttributesXml = Xml((200, 300)), OverriddenPrice = 96.52m });
        _attributes[MarkerKey] = "17|2026-11-30 01:50:16";

        return product;
    }

    /// <summary>The options of a combination, as nop and the sync write them: the mapping and the value chosen</summary>
    protected static string Xml(params (int Mapping, int Value)[] options) => "<Attributes>" + string.Concat(options.Select(o =>
        $"<ProductAttribute ID=\"{o.Mapping}\"><ProductAttributeValue><Value>{o.Value}</Value></ProductAttributeValue></ProductAttribute>")) + "</Attributes>";

    /// <summary>One product sync run over the lists above</summary>
    protected Task<ProductSyncResult> RunAsync()
    {
        var odoo = new Mock<IOdooApiService>();
        odoo.Setup(o => o.FetchDepartmentsAsync()).ReturnsAsync(() => _odooDepartments);
        odoo.Setup(o => o.FetchStoresAsync()).ReturnsAsync([new OdooStoreResponse { Id = 2, Active = true }]);
        odoo.Setup(o => o.FetchProductsAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new OdooRecordPage<OdooProductResponse>([_jacket], []));
        odoo.Setup(o => o.FetchArchivedProductsAsync(It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new OdooRecordPage<OdooProductResponse>([], []));
        odoo.Setup(o => o.GetProductTemplateAttributeLinesAsync(42))
            .ReturnsAsync(() => OptionsThatMakeVariants().Select(o => new ProductTemplateAttributeLineResponse { Attribute = o }).ToList());
        odoo.Setup(o => o.GetProductTemplateAttributeValuesAsync(42))
            .ReturnsAsync(() => _options);
        odoo.Setup(o => o.GetProductAttributesAsync(42))
            .ReturnsAsync(() => OptionsThatMakeVariants().Select(o => new ProductAttributeResponse
            {
                Id = o.Id, Name = o.Name, CreateVariant = "always", DisplayType = "select", Visibility = "visible", AttributeLineIds = [o.Id - 4]
            }).ToList());
        odoo.Setup(o => o.GetPrintNameAttributeIdsAsync()).ReturnsAsync([11]);
        odoo.Setup(o => o.GetProductAttributesAsync(0)).ReturnsAsync([new ProductAttributeResponse { Id = 11, Name = "Print name" }]);
        odoo.Setup(o => o.GetProductVariantsAsync(42)).Returns(() => _variantsFail
            ? Task.FromException<List<ProductVariantResponse>>(new OdooApiException("connection lost"))
            : Task.FromResult(_variants));

        var products = new Mock<IProductService>();
        products.Setup(p => p.GetProductByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => _products.FirstOrDefault(p => p.Id == id));
        products.Setup(p => p.InsertProductAsync(It.IsAny<Product>())).Callback<Product>(p => { p.Id = 1052; _products.Add(p); });
        products.Setup(p => p.UpdateProductAsync(It.IsAny<Product>())).Returns((Product product) =>
        {
            if (_hidingFails && product.SubjectToAcl)
                return Task.FromException(new InvalidOperationException("deadlock"));

            _productUpdates++;
            _savedSubjectToAcl = product.SubjectToAcl;
            return Task.CompletedTask;
        });

        products.Setup(p => p.GetProductPicturesByProductIdAsync(1052)).ReturnsAsync(() => _pictures.ToList());
        products.Setup(p => p.InsertProductPictureAsync(It.IsAny<ProductPicture>())).Returns((ProductPicture picture) =>
        {
            if (_productPicturesFail)
                return Task.FromException(new InvalidOperationException("deadlock"));

            _pictures.Add(picture);
            return Task.CompletedTask;
        });

        var pictures = new Mock<IPictureService>();
        pictures.Setup(p => p.ValidatePictureAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns((byte[] image, string _, string _) => _imageUnreadable || image.SequenceEqual(SvgImage)
                ? Task.FromException<byte[]>(new NopException("Cannot decode picture binary"))
                : Task.FromResult(CheckedImage));
        pictures.Setup(p => p.InsertPictureAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<bool>()))
            .Returns((byte[] image, string _, string _, string alt, string _, bool _, bool validate) =>
            {
                if (_picturesFail || (_mainPictureFails && alt == _jacket.Name))
                    return Task.FromException<Picture>(new IOException("the disk is full"));

                _savedImages.Add((image, validate));
                _pictureNames.Add(alt);
                return Task.FromResult(new Picture { Id = 70 + _savedImages.Count });
            });

        // nop's search answers every category whose name contains the text
        var categories = new Mock<ICategoryService>();
        categories.Setup(c => c.GetAllCategoriesAsync(It.IsAny<string>(), 0, 0, It.IsAny<int>(), true, null))
            .ReturnsAsync((string name, int _, int _, int size, bool _, bool? _) => new PagedList<Category>(
                _categories.Where(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList(), 0, size));
        categories.Setup(c => c.InsertCategoryAsync(It.IsAny<Category>())).Callback<Category>(c => { c.Id = 30 + _categories.Count; _categories.Add(c); });
        categories.Setup(c => c.GetProductCategoriesByProductIdAsync(1052, true)).ReturnsAsync(() => _productCategories.ToList());
        categories.Setup(c => c.InsertProductCategoryAsync(It.IsAny<ProductCategory>()))
            .Returns((ProductCategory mapping) =>
            {
                if (_categoriesFail)
                    return Task.FromException(new InvalidOperationException("deadlock"));

                _productCategories.Add(mapping);
                return Task.CompletedTask;
            });
        categories.Setup(c => c.DeleteProductCategoryAsync(It.IsAny<ProductCategory>()))
            .Returns((ProductCategory mapping) =>
            {
                if (_categoryRemovalsFail)
                    return Task.FromException(new InvalidOperationException("deadlock"));

                _productCategories.Remove(mapping);
                return Task.CompletedTask;
            });
        categories.Setup(c => c.GetCategoryByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => _categories.FirstOrDefault(c => c.Id == id)!);

        var urls = new Mock<IUrlRecordService>();
        SetUpUrls<Product>(urls);
        SetUpUrls<Category>(urls);

        var attributes = new Mock<IProductAttributeService>();
        attributes.Setup(a => a.GetAllProductAttributesAsync("Size", 0, It.IsAny<int>()))
            .ReturnsAsync(new PagedList<ProductAttribute>([new ProductAttribute { Id = 100, Name = "Size" }], 0, 10));
        attributes.Setup(a => a.GetAllProductAttributesAsync("Color", 0, It.IsAny<int>()))
            .ReturnsAsync(new PagedList<ProductAttribute>([new ProductAttribute { Id = 101, Name = "Color" }], 0, 10));
        attributes.Setup(a => a.GetProductAttributeByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => new ProductAttribute { Id = id, Name = id == 101 ? "Color" : "Size" });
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
            .Callback<ProductAttributeCombination>(c => { c.Id = 400 + _combinations.Count; _combinations.Add(c); });

        // nop answers only the pictures that are in the product's gallery, in the gallery's order
        IEnumerable<ProductPicture> Gallery() => _pictures.OrderBy(p => p.DisplayOrder).ThenBy(p => p.PictureId);
        bool Fails(ProductAttributeCombinationPicture picture) => _combinationPicturesFail || picture.ProductAttributeCombinationId == _failingCombinationId;
        attributes.Setup(a => a.GetProductAttributeCombinationPicturesAsync(It.IsAny<int>())).ReturnsAsync((int id) => Gallery()
            .SelectMany(g => _combinationPictures.Where(p => p.ProductAttributeCombinationId == id && p.PictureId == g.PictureId)).ToList());
        attributes.Setup(a => a.InsertProductAttributeCombinationPictureAsync(It.IsAny<ProductAttributeCombinationPicture>()))
            .Returns((ProductAttributeCombinationPicture picture) =>
            {
                if (Fails(picture))
                    return Task.FromException(new InvalidOperationException("deadlock"));

                picture.Id = 500 + _combinationPictures.Count;
                _combinationPictures.Add(picture);
                return Task.CompletedTask;
            });
        attributes.Setup(a => a.UpdateProductAttributeCombinationPictureAsync(It.IsAny<ProductAttributeCombinationPicture>()))
            .Returns((ProductAttributeCombinationPicture picture) =>
            {
                if (Fails(picture))
                    return Task.FromException(new InvalidOperationException("deadlock"));

                _combinationPictures[_combinationPictures.FindIndex(p => p.Id == picture.Id)] = picture;
                return Task.CompletedTask;
            });
        attributes.Setup(a => a.GetProductAttributeValuePicturesAsync(It.IsAny<int>())).ReturnsAsync((int id) => Gallery()
            .SelectMany(g => _valuePictures.Where(p => p.ProductAttributeValueId == id && p.PictureId == g.PictureId)).ToList());
        attributes.Setup(a => a.InsertProductAttributeValuePictureAsync(It.IsAny<ProductAttributeValuePicture>()))
            .Returns((ProductAttributeValuePicture picture) =>
            {
                if (_valuePicturesFail)
                    return Task.FromException(new InvalidOperationException("deadlock"));

                picture.Id = 600 + _valuePictures.Count;
                _valuePictures.Add(picture);
                return Task.CompletedTask;
            });
        attributes.Setup(a => a.UpdateProductAttributeValuePictureAsync(It.IsAny<ProductAttributeValuePicture>()))
            .Returns((ProductAttributeValuePicture picture) =>
            {
                if (_valuePicturesFail)
                    return Task.FromException(new InvalidOperationException("deadlock"));

                _valuePictures[_valuePictures.FindIndex(p => p.Id == picture.Id)] = picture;
                return Task.CompletedTask;
            });

        // nop's attributes as a background sync sees them: the rows of a product are read once per run, and rows the run
        // adds or deletes do not change that copy
        Dictionary<string, object?>? read = null;
        Dictionary<string, object?> Read() => read ??= new(_attributes);

        var generic = new Mock<IGenericAttributeService>();
        generic.Setup(g => g.GetAttributeAsync<string>(It.IsAny<Product>(), It.IsAny<string>(), 0, null!))
            .ReturnsAsync((BaseEntity _, string key, int _, string _) => (string)Read().GetValueOrDefault(key)!);
        generic.Setup(g => g.SaveAttributeAsync(It.IsAny<Product>(), It.IsAny<string>(), It.IsAny<string>(), 0))
            .Callback((BaseEntity _, string key, string? value, int _) =>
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
        storeMap.Setup(s => s.GetNopStoreIdLookupAsync()).ReturnsAsync(() => _nopStoreIds);

        var log = new Mock<IOdooLogService>();
        log.Setup(l => l.ErrorAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _errors.Add(message));

        log.Setup(l => l.InformationAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _information.Add(message));

        log.Setup(l => l.WarningAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _warnings.Add(message));

        var repository = new Mock<IRepository<Product>>();
        repository.Setup(r => r.Table).Returns(() => _products.AsQueryable());

        var taxes = new Mock<IOdooProductTaxService>();
        taxes.Setup(t => t.LoadRulesAsync(It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(_nopStoreIds.Values)))).ReturnsAsync(() => new OdooProductTaxRules(
            [new OdooTaxResponse { Id = 1, Name = "10% GST", Amount = 10, AmountType = "percent" }], _nopPricesIncludeTax,
            new TaxCategory { Id = 6, Name = "GST" }, [_nopRate]));

        var parser = new Mock<IProductAttributeParser>();
        parser.Setup(p => p.AddProductAttribute(It.IsAny<string>(), It.IsAny<ProductAttributeMapping>(), It.IsAny<string>(), null)).Returns("<Attributes />");
        static List<string> Values(string xml, int mappingId) => string.IsNullOrEmpty(xml) ? [] : XElement.Parse(xml).Elements()
            .Where(option => (int)option.Attribute("ID")! == mappingId).SelectMany(option => option.Descendants("Value").Select(value => value.Value)).ToList();
        parser.Setup(p => p.ParseProductAttributeMappingsAsync(It.IsAny<string>())).ReturnsAsync((string xml) => _mappings.Where(m => Values(xml, m.Id).Count > 0).ToList());
        parser.Setup(p => p.ParseValues(It.IsAny<string>(), It.IsAny<int>())).Returns((string xml, int mappingId) => Values(xml, mappingId));

        var specifications = new Mock<ISpecificationAttributeService>();
        specifications.Setup(s => s.GetSpecificationAttributesByNameAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new PagedList<SpecificationAttribute>([], 0, 10));

        return new ProductSyncService(products.Object, _storeMappings, log.Object, attributes.Object,
            pictures.Object, categories.Object, urls.Object, specifications.Object, odoo.Object,
            storeMap.Object, _multiStores, _acl, generic.Object, repository.Object, parser.Object,
            taxes.Object, new OrderableCombinationService(generic.Object, parser.Object, attributes.Object), _settings).SyncOdooProductsAsync(1);
    }

    /// <summary>The product's options, without the print name, which makes no variants</summary>
    private IEnumerable<Many2One> OptionsThatMakeVariants() =>
        _options.Select(o => o.Attribute).Where(o => o.Name != "Print name").DistinctBy(o => o.Id);

    private void SetUpUrls<T>(Mock<IUrlRecordService> urls) where T : BaseEntity, ISlugSupported
    {
        urls.Setup(u => u.GetSeNameAsync(It.IsAny<T>(), 0, It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync((T entity, int? _, bool _, bool _) => _urls.GetValueOrDefault($"{typeof(T).Name} {entity.Id}", string.Empty));
        urls.Setup(u => u.ValidateSeNameAsync(It.IsAny<T>(), string.Empty, It.IsAny<string>(), true))
            .ReturnsAsync((T _, string _, string name, bool _) => name.ToLowerInvariant().Replace(' ', '-'));
        urls.Setup(u => u.SaveSlugAsync(It.IsAny<T>(), It.IsAny<string>(), 0)).Returns((T entity, string slug, int _) =>
        {
            if (_urlsFail)
                return Task.FromException(new InvalidOperationException("deadlock"));

            _urls[$"{typeof(T).Name} {entity.Id}"] = slug;
            return Task.CompletedTask;
        });
    }
}
