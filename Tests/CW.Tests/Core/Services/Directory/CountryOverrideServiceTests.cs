using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Plugin.CW.Core.Services.Directory;
using Nop.Services.Directory;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Directory;

/// <summary>
/// The country list sorted by the names in a language, also when a name has to be read from the database first
/// </summary>
[TestFixture]
public class CountryOverrideServiceTests
{
    private LocalizedListFixture _data = null!;
    private CountryOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _data = new LocalizedListFixture();
        _service = new CountryOverrideService(_data.Cache, _data.LocalizationMock.Object, _data.CountryRepositoryMock.Object, _data.StoreContext, _data.StoreMapping);

        _data.Countries.AddRange([
            new Country { Id = 1, Name = "Austria", DisplayOrder = 100, Published = true, AllowsBilling = true },
            new Country { Id = 2, Name = "Germany", DisplayOrder = 100, Published = true, AllowsShipping = true },
            new Country { Id = 3, Name = "Spain", DisplayOrder = 100, Published = true, AllowsBilling = true, AllowsShipping = true },
            new Country { Id = 4, Name = "Australia", DisplayOrder = 1, Published = true, AllowsBilling = true, AllowsShipping = true },
            new Country { Id = 5, Name = "Atlantis", DisplayOrder = 100, Published = false }
        ]);

        _data.Names[1] = "Österreich";
        _data.Names[2] = "Deutschland";
        _data.Names[3] = "Spanien";
        _data.Names[4] = "Australien";
    }

    private CountryService NopService() => new(new LocalizedListFixture().Cache, _data.LocalizationMock.Object, _data.CountryRepositoryMock.Object, _data.StoreContext, _data.StoreMapping);

    private static IEnumerable<int> Ids(IEnumerable<Country> countries) => countries.Select(country => country.Id);

    [Test]
    public async Task A_list_is_sorted_by_display_order_then_by_the_name_in_the_language()
    {
        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 2, 1, 3);
    }

    [TestCase(new[] { 4 }, TestName = "A name that waits does not break the list: the first")]
    [TestCase(new[] { 1 }, TestName = "A name that waits does not break the list: one in the middle")]
    [TestCase(new[] { 1, 2, 3, 4 }, TestName = "A name that waits does not break the list: every one")]
    public async Task A_name_that_waits_does_not_break_the_list(int[] waiting)
    {
        _data.Waiting.UnionWith(waiting);

        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 2, 1, 3);
    }

    [Test]
    public async Task The_override_is_needed_while_nops_own_list_fails()
    {
        _data.Waiting.UnionWith([1, 2, 3, 4]);

        //no name is ready until the list has failed, or has shown that it waits for them
        _data.Gate = new TaskCompletionSource();
        var list = NopService().GetAllCountriesAsync(LocalizedListFixture.Language);
        await Task.WhenAny(list, Task.Delay(TimeSpan.FromSeconds(2)));
        _data.Gate.SetResult();

        try
        {
            await list;
        }
        catch (InvalidOperationException)
        {
            return;
        }

        Assert.Inconclusive("nop's country list no longer fails here. Once every server runs this .NET or nop release, CountryOverrideService and StateProvinceOverrideService can be removed.");
    }

    [Test]
    public async Task The_order_is_nops_when_every_name_is_ready([Values("en-AU", "de-DE", "es-ES")] string culture, [Values] bool showHidden)
    {
        var before = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            var random = new Random(7);
            string[] starts = ["Å", "a", "Z", "ñ", "N", "o", "Ö", "-", " ", "É", "e"];
            _data.Countries.Clear();
            _data.Names.Clear();
            for (var id = 1; id <= 250; id++)
            {
                _data.Countries.Add(new Country { Id = id, Name = $"Country {random.Next(1000)}", DisplayOrder = random.Next(3), Published = random.Next(5) > 0 });
                if (random.Next(4) > 0)
                    _data.Names[id] = $"{starts[random.Next(starts.Length)]}{random.Next(20)}";
            }

            var expected = Ids(await NopService().GetAllCountriesAsync(LocalizedListFixture.Language, showHidden)).ToList();

            Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language, showHidden)).Should().Equal(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Test]
    public void The_site_uses_both_lists()
    {
        var services = new ServiceCollection();
        new NopStartup().ConfigureServices(services, null!);

        services.Last(descriptor => descriptor.ServiceType == typeof(ICountryService)).ImplementationType.Should().Be<CountryOverrideService>();
        services.Last(descriptor => descriptor.ServiceType == typeof(IStateProvinceService)).ImplementationType.Should().Be<StateProvinceOverrideService>();
    }

    [Test]
    public async Task Without_a_language_the_list_is_nops_and_no_name_is_read()
    {
        Ids(await _service.GetAllCountriesAsync()).Should().Equal(4, 1, 2, 3);
        Ids(await _service.GetAllCountriesAsync(showHidden: true)).Should().Equal(4, 5, 1, 2, 3);

        _data.LocalizationMock.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task The_billing_and_shipping_lists_are_sorted_too()
    {
        _data.Waiting.UnionWith([1, 2, 3, 4]);

        Ids(await _service.GetAllCountriesForBillingAsync(LocalizedListFixture.Language)).Should().Equal(4, 1, 3);
        Ids(await _service.GetAllCountriesForShippingAsync(LocalizedListFixture.Language)).Should().Equal(4, 2, 3);
    }

    [Test]
    public async Task Each_store_gets_its_own_countries()
    {
        _data.HiddenInStore.Add((2, 1));

        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 1, 3);

        _data.StoreId = 2;
        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 2, 1, 3);
    }

    [Test]
    public async Task Each_language_and_the_hidden_countries_have_their_own_list()
    {
        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 2, 1, 3);
        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language, showHidden: true)).Should().Equal(4, 5, 2, 1, 3);
        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language + 1)).Should().Equal(4, 1, 2, 3);
    }

    [Test]
    public async Task The_sorted_list_is_cached_and_cleared_with_nops_country_lists()
    {
        await _service.GetAllCountriesAsync(LocalizedListFixture.Language);
        var reads = _data.LocalizationMock.Invocations.Count;

        await _service.GetAllCountriesAsync(LocalizedListFixture.Language);
        _data.LocalizationMock.Invocations.Should().HaveCount(reads, "the second list comes from the cache");

        _data.Countries.Add(new Country { Id = 6, Name = "Belgium", DisplayOrder = 100, Published = true });
        await _data.Cache.RemoveByPrefixAsync(NopEntityCacheDefaults<Country>.Prefix);

        Ids(await _service.GetAllCountriesAsync(LocalizedListFixture.Language)).Should().Equal(4, 6, 2, 1, 3);
    }
}
