using AwesomeAssertions;
using Moq;
using Nop.Core.Caching;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Orders;

/// <summary>
/// A customer who gets a packname with lines already in their cart: the packname checkout, which replaces nop's cart from
/// then on, shows only lines that belong to a packname, so those lines go to the new one
/// </summary>
[TestFixture]
public class AssignUnmappedCartItemsTests
{
    private static ShoppingCartItem Line(int id, int customerId = 7, int storeId = 1, ShoppingCartType type = ShoppingCartType.ShoppingCart) =>
        new() { Id = id, CustomerId = customerId, StoreId = storeId, ShoppingCartType = type };

    private static Mock<IRepository<TEntity>> Repository<TEntity>(params TEntity[] rows) where TEntity : Nop.Core.BaseEntity
    {
        var repository = new Mock<IRepository<TEntity>>();
        repository.Setup(repo => repo.Table).Returns(rows.AsQueryable());

        return repository;
    }

    [Test]
    public async Task Only_the_customers_own_unmapped_cart_lines_of_the_store_go_to_the_packname()
    {
        //line 3 is an exchange replacement waiting to be checked out: it goes too
        var lines = Repository(Line(1), Line(2), Line(3), Line(4, type: ShoppingCartType.Wishlist), Line(5, customerId: 8), Line(6, storeId: 2), Line(9));
        var mapped = Repository(new PackNameCartItem { ShoppingCartItemId = 2, PackNameId = 300 });
        var replacements = Repository(new ReturnRequestItem { Id = 1, ShoppingCartItemId = 3 });

        var assigned = new List<(int line, int packName)>();
        mapped.Setup(repo => repo.InsertAsync(It.IsAny<PackNameCartItem>(), It.IsAny<bool>()))
            .Callback<PackNameCartItem, bool>((item, _) => assigned.Add((item.ShoppingCartItemId, item.PackNameId)))
            .Returns(Task.CompletedTask);

        var service = TestObject.Create<ShoppingCartOverrideService>();
        TestObject.Set(service, "_sciRepository", lines.Object);
        TestObject.Set(service, "_packNameCartItemRepository", mapped.Object);
        TestObject.Set(service, "_returnRequestItemRepository", replacements.Object);
        TestObject.Set(service, "_shortTermCacheManager", new Mock<IShortTermCacheManager>().Object);

        await service.AssignUnmappedCartItemsAsync(new Customer { Id = 7 }, 400, 1);

        assigned.Should().Equal((1, 400), (3, 400), (9, 400));
    }
}
