using System.Linq.Expressions;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.ComponentModel;
using Nop.Core.Configuration;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Stores;
using Nop.Core.Infrastructure;
using Nop.Data;
using Nop.Services.Localization;
using Nop.Services.Stores;

namespace CW.Tests.Core.Services.Directory;

/// <summary>
/// What nop's country and state services read: nop's own memory cache, the records, and their names in a language, which
/// the test can make wait as a read from the database does
/// </summary>
internal sealed class LocalizedListFixture
{
    /// <summary>
    /// The language whose names the test sets
    /// </summary>
    public const int Language = 2;

    public LocalizedListFixture()
    {
        //a CacheKey reads its default cache time from the app settings, which nop's start-up provides
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        Cache = new MemoryCacheManager(new AppSettings([new CacheConfig()]),
            new MemoryCache(new MemoryCacheOptions()),
            new CacheKeyManager(new ConcurrentTrie<byte>()));

        LocalizationMock = new Mock<ILocalizationService>();
        SetUpNames<Country>(country => country.Name);
        SetUpNames<StateProvince>(state => state.Name);

        CountryRepositoryMock = new Mock<IRepository<Country>>();
        CountryRepositoryMock.Setup(repository => repository.GetAllAsync(It.IsAny<Func<IQueryable<Country>, Task<IQueryable<Country>>>>(),
                It.IsAny<Func<ICacheKeyService, CacheKey>>(), It.IsAny<bool>()))
            .Returns(async (Func<IQueryable<Country>, Task<IQueryable<Country>>> query, Func<ICacheKeyService, CacheKey> _, bool _) =>
                (await query(Countries.AsQueryable())).ToList());

        StateRepositoryMock = new Mock<IRepository<StateProvince>>();
        StateRepositoryMock.Setup(repository => repository.Table).Returns(() => States.AsQueryable());

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(() => new Store { Id = StoreId });
        StoreContext = storeContext.Object;

        var storeMapping = new Mock<IStoreMappingService>();
        storeMapping.Setup(service => service.ApplyStoreMapping(It.IsAny<IQueryable<Country>>(), It.IsAny<int>()))
            .ReturnsAsync((IQueryable<Country> query, int storeId) => query.Where(country => !HiddenInStore.Contains(new(country.Id, storeId))));
        StoreMapping = storeMapping.Object;
    }

    public MemoryCacheManager Cache { get; }

    public Mock<ILocalizationService> LocalizationMock { get; }

    public Mock<IRepository<Country>> CountryRepositoryMock { get; }

    public Mock<IRepository<StateProvince>> StateRepositoryMock { get; }

    public IStoreContext StoreContext { get; }

    public IStoreMappingService StoreMapping { get; }

    public int StoreId { get; set; } = 1;

    public List<Country> Countries { get; } = [];

    public List<StateProvince> States { get; } = [];

    /// <summary>
    /// The countries a store does not have, by country and store id
    /// </summary>
    public HashSet<(int CountryId, int StoreId)> HiddenInStore { get; } = [];

    /// <summary>
    /// The names in <see cref="Language" />, by record id; a record without one is read by its own name
    /// </summary>
    public Dictionary<int, string> Names { get; } = [];

    /// <summary>
    /// The record ids whose name is not ready at once
    /// </summary>
    public HashSet<int> Waiting { get; } = [];

    /// <summary>
    /// Set, the waiting names are not ready until it completes; otherwise they take a moment
    /// </summary>
    public TaskCompletionSource? Gate { get; set; }

    private void SetUpNames<TEntity>(Func<TEntity, string> name) where TEntity : BaseEntity, ILocalizedEntity
    {
        LocalizationMock.Setup(service => service.GetLocalizedAsync(It.IsAny<TEntity>(), It.IsAny<Expression<Func<TEntity, string>>>(),
                It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .Returns(async (TEntity entity, Expression<Func<TEntity, string>> _, int? languageId, bool _, bool _) =>
            {
                if (Waiting.Contains(entity.Id))
                    await (Gate?.Task ?? Task.Delay(5));

                return languageId == Language && Names.TryGetValue(entity.Id, out var localized) ? localized : name(entity);
            });
    }
}
