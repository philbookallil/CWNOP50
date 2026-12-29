using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Localization;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Core.Domain.BulkOrder;
using Nop.Plugin.CW.Core.Services.BulkOrder;
using Nop.Plugin.CW.Core.Services.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Services.BulkOrder;

/// <summary>
/// The bulk-ordering grid of a product with a list of the combinations that can be ordered: navy and white in S and L
/// </summary>
[TestFixture]
public class BulkOrderGridOrderableTests
{
    private const int Navy = 21, White = 22, Small = 11, Large = 12;

    //stock is not tracked, so nop itself sells any choice
    private static readonly Product Product = new() { Id = 50, ProductType = ProductType.SimpleProduct, ManageInventoryMethod = ManageInventoryMethod.DontManageStock };

    private HashSet<int>? _orderableIds;
    private BulkOrderSkeleton? _cached;
    private BulkOrderGridBuilder _builder = null!;

    [SetUp]
    public void SetUp()
    {
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _orderableIds = null;
        _cached = null;

        var attributes = new Mock<IProductAttributeService>();
        attributes.Setup(a => a.GetProductAttributeMappingsByProductIdAsync(50)).ReturnsAsync(
        [
            new ProductAttributeMapping { Id = 1, ProductId = 50, IsRequired = true, AttributeControlType = AttributeControlType.DropdownList },
            new ProductAttributeMapping { Id = 2, ProductId = 50, IsRequired = true, AttributeControlType = AttributeControlType.DropdownList }
        ]);
        attributes.Setup(a => a.GetProductAttributeValuesAsync(1)).ReturnsAsync([new ProductAttributeValue { Id = Small }, new ProductAttributeValue { Id = Large }]);
        attributes.Setup(a => a.GetProductAttributeValuesAsync(2)).ReturnsAsync([new ProductAttributeValue { Id = Navy }, new ProductAttributeValue { Id = White }]);
        attributes.Setup(a => a.GetAllProductAttributeCombinationsAsync(50)).ReturnsAsync(
            [Combination(100, Small, Navy), Combination(101, Large, Navy), Combination(102, Small, White), Combination(103, Large, White)]);

        var cache = new Mock<IStaticCacheManager>();
        cache.Setup(c => c.GetAsync(It.IsAny<CacheKey>(), It.IsAny<Func<Task<BulkOrderSkeleton>>>()))
            .Returns(async (CacheKey _, Func<Task<BulkOrderSkeleton>> acquire) => _cached ??= await acquire());

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(w => w.GetWorkingLanguageAsync()).ReturnsAsync(new Language { Id = 1 });

        var orderable = new Mock<IOrderableCombinationService>();
        orderable.Setup(o => o.GetOrderableCombinationIdsAsync(Product)).ReturnsAsync(() => _orderableIds!);

        _builder = new BulkOrderGridBuilder(Mock.Of<ILocalizationService>(), orderable.Object, attributes.Object, cache.Object, workContext.Object);
    }

    private static ProductAttributeCombination Combination(int id, int size, int colour) => new()
    {
        Id = id,
        AttributesXml = "<Attributes>" + Option(1, size) + Option(2, colour) + "</Attributes>"
    };

    private static string Option(int mappingId, int valueId) =>
        $"<ProductAttribute ID=\"{mappingId}\"><ProductAttributeValue><Value>{valueId}</Value></ProductAttributeValue></ProductAttribute>";

    private Task<BulkOrderGrid> BuildAsync() => _builder.BuildAsync(Product, new Dictionary<int, IList<int>>(), [], 0, false);

    private static int[] Orderable(BulkOrderGrid grid) =>
        [.. grid.Rows.SelectMany(row => row.Cells).Where(cell => cell.Exists).Select(cell => cell.ProductAttributeCombinationId).Order()];

    [Test]
    public async Task Without_a_list_every_choice_has_a_box()
    {
        Orderable(await BuildAsync()).Should().Equal(100, 101, 102, 103);
    }

    [Test]
    public async Task A_choice_that_cannot_be_ordered_has_no_box()
    {
        _orderableIds = [100, 101, 102];
        var grid = await BuildAsync();

        Orderable(grid).Should().Equal(100, 101, 102);
        grid.Rows.SelectMany(row => row.Cells).Should().HaveCount(4, "large in white is shown as a dash");
    }

    [Test]
    public async Task A_size_that_cannot_be_ordered_in_any_colour_is_not_shown()
    {
        _orderableIds = [100, 102];
        var grid = await BuildAsync();

        Orderable(grid).Should().Equal(100, 102);
        grid.Rows.SelectMany(row => row.Cells).Should().HaveCount(2);
    }

    [Test]
    public async Task The_list_is_followed_at_once_although_the_grid_is_cached()
    {
        Orderable(await BuildAsync()).Should().HaveCount(4);

        _orderableIds = [103];
        Orderable(await BuildAsync()).Should().Equal(103);
    }

    [Test]
    public async Task When_nothing_can_be_ordered_the_grid_says_so()
    {
        _orderableIds = [];
        var grid = await BuildAsync();

        grid.UnsupportedReason.Should().Be(BulkOrderUnsupportedReason.None);
        grid.Rows.Should().BeEmpty();
        grid.HasCombinations.Should().BeFalse("no other choice would help the customer");
    }
}
