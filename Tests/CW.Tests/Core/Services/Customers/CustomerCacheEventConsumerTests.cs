using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Gdpr;
using Nop.Core.Events;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.Customers.Caching;
using Nop.Services.Events;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Customers;

/// <summary>
/// Both of nop's customer deletes, the ordinary one and the permanent one (GDPR), clear the staff count of the branches and
/// the customer's branch from the cache
/// </summary>
[TestFixture]
public class CustomerCacheEventConsumerTests
{
    private IEngine? _previousEngine;
    private Mock<IStaticCacheManager> _cache = null!;

    [SetUp]
    public void SetUp()
    {
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _previousEngine = EngineContext.Current;
        _cache = new Mock<IStaticCacheManager>();

        var engine = new Mock<IEngine>();
        engine.Setup(e => e.Resolve<IStaticCacheManager>(It.IsAny<IServiceScope>())).Returns(_cache.Object);
        engine.Setup(e => e.Resolve<IShortTermCacheManager>(It.IsAny<IServiceScope>())).Returns(new Mock<IShortTermCacheManager>().Object);
        EngineContext.Replace(engine.Object);
    }

    [TearDown]
    public void TearDown() => EngineContext.Replace(_previousEngine!);

    private void VerifyCleared(Times times)
    {
        _cache.Verify(cache => cache.RemoveByPrefixAsync(BranchServicesDefaults.BranchStaffCountPrefix, It.IsAny<object[]>()), times);
        _cache.Verify(cache => cache.RemoveAsync(It.Is<CacheKey>(key => key.Key == BranchServicesDefaults.BranchByCustomerIdCacheKey.Key),
            It.Is<object[]>(parameters => parameters.Length == 1 && (int)parameters[0] == 7)), times);
    }

    [Test]
    public async Task A_permanent_delete_clears_them()
    {
        var consumer = new CustomerCacheEventConsumer();

        consumer.Should().BeAssignableTo<IConsumer<CustomerPermanentlyDeleted>>();
        await ((IConsumer<CustomerPermanentlyDeleted>)(object)consumer).HandleEventAsync(new CustomerPermanentlyDeleted(7, "ann@cw.test"));

        VerifyCleared(Times.Once());
    }

    [Test]
    public async Task An_ordinary_delete_clears_them()
    {
        await new CustomerCacheEventConsumer().HandleEventAsync(new EntityDeletedEvent<Customer>(new Customer { Id = 7 }));

        VerifyCleared(Times.Once());
    }

    [Test]
    public async Task An_update_does_not()
    {
        await new CustomerCacheEventConsumer().HandleEventAsync(new EntityUpdatedEvent<Customer>(new Customer { Id = 7 }));

        VerifyCleared(Times.Never());
    }
}
