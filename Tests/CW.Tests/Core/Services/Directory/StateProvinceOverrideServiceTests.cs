using AwesomeAssertions;
using Nop.Core.Caching;
using Nop.Core.Domain.Directory;
using Nop.Plugin.CW.Core.Services.Directory;
using Nop.Services.Directory;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Directory;

/// <summary>
/// The state list of a country sorted by the names in a language, also when a name has to be read from the database first
/// </summary>
[TestFixture]
public class StateProvinceOverrideServiceTests
{
    private const int Country = 4;

    private LocalizedListFixture _data = null!;
    private StateProvinceOverrideService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _data = new LocalizedListFixture();
        _service = new StateProvinceOverrideService(_data.Cache, _data.LocalizationMock.Object, _data.StateRepositoryMock.Object);

        _data.States.AddRange([
            new StateProvince { Id = 1, CountryId = Country, Name = "New South Wales", DisplayOrder = 1, Published = true },
            new StateProvince { Id = 2, CountryId = Country, Name = "Tasmania", DisplayOrder = 1, Published = true },
            new StateProvince { Id = 3, CountryId = Country, Name = "Victoria", DisplayOrder = 0, Published = true },
            new StateProvince { Id = 4, CountryId = Country, Name = "Jervis Bay", DisplayOrder = 1, Published = false },
            new StateProvince { Id = 5, CountryId = 9, Name = "Alaska", DisplayOrder = 1, Published = true }
        ]);

        _data.Names[1] = "Nueva Gales del Sur";
        _data.Names[2] = "Isla de Tasmania";
    }

    private static IEnumerable<int> Ids(IEnumerable<StateProvince> states) => states.Select(state => state.Id);

    [Test]
    public async Task A_list_is_sorted_by_display_order_then_by_the_name_in_the_language([Values] bool namesWait)
    {
        if (namesWait)
            _data.Waiting.UnionWith([1, 2, 3, 4]);

        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language)).Should().Equal(3, 2, 1);
        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language, showHidden: true)).Should().Equal(3, 2, 4, 1);
    }

    [Test]
    public async Task The_order_is_nops_when_every_name_is_ready()
    {
        var nop = new StateProvinceService(new LocalizedListFixture().Cache, _data.LocalizationMock.Object, _data.StateRepositoryMock.Object);
        var expected = Ids(await nop.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language, showHidden: true)).ToList();

        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language, showHidden: true)).Should().Equal(expected);
    }

    [Test]
    public async Task Without_a_language_the_list_is_nops_and_no_name_is_read()
    {
        Ids(await _service.GetStateProvincesByCountryIdAsync(Country)).Should().Equal(3, 1, 2);

        _data.LocalizationMock.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task A_country_without_states_has_an_empty_list()
    {
        (await _service.GetStateProvincesByCountryIdAsync(77, LocalizedListFixture.Language)).Should().BeEmpty();
    }

    [Test]
    public async Task Each_country_and_language_has_its_own_list()
    {
        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language)).Should().Equal(3, 2, 1);
        Ids(await _service.GetStateProvincesByCountryIdAsync(9, LocalizedListFixture.Language)).Should().Equal(5);
        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language + 1)).Should().Equal(3, 1, 2);
    }

    [Test]
    public async Task The_sorted_list_is_cached_and_cleared_with_nops_state_lists()
    {
        await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language);
        var reads = _data.LocalizationMock.Invocations.Count;

        await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language);
        _data.LocalizationMock.Invocations.Should().HaveCount(reads, "the second list comes from the cache");

        _data.States.Add(new StateProvince { Id = 6, CountryId = Country, Name = "Canberra", DisplayOrder = 1, Published = true });
        await _data.Cache.RemoveByPrefixAsync(NopEntityCacheDefaults<StateProvince>.Prefix);

        Ids(await _service.GetStateProvincesByCountryIdAsync(Country, LocalizedListFixture.Language)).Should().Equal(3, 6, 2, 1);
    }
}
