using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Tax;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Plugins;
using Nop.Services.Tax;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// What the product sync reads of Odoo's taxes and nop's tax settings before a run, and when it refuses to start.
/// </summary>
[TestFixture]
public class OdooProductTaxServiceTests
{
    #region Utilities

    /// <summary>What nop charges, as the scope of the sync knows it</summary>
    private sealed class NopTax
    {
        public Dictionary<int, TaxRateResult> Rates { get; } = new()
        {
            [0] = new() { TaxRate = 10 }, [3] = new() { TaxRate = 10 }, [4] = new() { TaxRate = 10 }
        };

        public List<TaxRateRequest> Requests { get; } = new();
    }

    /// <summary>A tax plugin that takes its settings from the container that builds it</summary>
    private sealed class TaxPlugin(NopTax nopTax) : BasePlugin, ITaxProvider
    {
        public Task<TaxRateResult> GetTaxRateAsync(TaxRateRequest taxRateRequest)
        {
            nopTax.Requests.Add(taxRateRequest);
            return Task.FromResult(nopTax.Rates[taxRateRequest.CurrentStoreId]);
        }

        public Task<TaxTotalResult> GetTaxTotalAsync(TaxTotalRequest taxTotalRequest) => throw new NotSupportedException();
    }

    private sealed class OtherTaxPlugin : BasePlugin, ITaxProvider
    {
        public Task<TaxRateResult> GetTaxRateAsync(TaxRateRequest taxRateRequest) => Task.FromResult(new TaxRateResult { TaxRate = 99 });

        public Task<TaxTotalResult> GetTaxTotalAsync(TaxTotalRequest taxTotalRequest) => throw new NotSupportedException();
    }

    private Mock<IOdooApiService> _odoo = null!;
    private List<PluginDescriptor> _plugins = null!;
    private Dictionary<int, TaxSettings> _taxSettings = null!;
    private NopTax _nopTax = null!;
    private OdooSettings _settings = null!;

    [SetUp]
    public void SetUp()
    {
        _odoo = new Mock<IOdooApiService>();
        _odoo.Setup(o => o.GetTaxesAsync()).ReturnsAsync([new OdooTaxResponse { Id = 1, Name = "10% GST", Amount = 10, AmountType = "percent" }]);
        _taxSettings = new() { [0] = Settings(true), [3] = Settings(true), [4] = Settings(true) };
        _nopTax = new NopTax();
        _settings = new OdooSettings { ProductTaxCategoryId = 6 };
        _plugins =
        [
            new PluginDescriptor { SystemName = "Tax.Other", PluginType = typeof(OtherTaxPlugin) },
            new PluginDescriptor { SystemName = "Tax.Active", PluginType = typeof(TaxPlugin) }
        ];
    }

    private static TaxSettings Settings(bool pricesIncludeTax) =>
        new() { PricesIncludeTax = pricesIncludeTax, DefaultTaxAddressId = 20, ActiveTaxProviderSystemName = "Tax.Active" };

    private Task<OdooProductTaxRules> LoadAsync(params int[] storeIds)
    {
        var settingService = new Mock<ISettingService>();
        settingService.Setup(s => s.LoadSettingAsync<TaxSettings>(It.IsAny<int>())).ReturnsAsync((int storeId) => _taxSettings[storeId]);
        var categories = new Mock<ITaxCategoryService>();
        categories.Setup(c => c.GetTaxCategoryByIdAsync(6)).ReturnsAsync(new TaxCategory { Id = 6, Name = "GST" });
        var addresses = new Mock<IAddressService>();
        addresses.Setup(a => a.GetAddressByIdAsync(20)).ReturnsAsync(new Address { Id = 20 });

        var plugins = new Mock<IPluginService>();
        plugins.Setup(p => p.GetPluginDescriptorsAsync<ITaxProvider>(LoadPluginsMode.InstalledOnly, null, It.IsAny<int>(), null, "", null, null))
            .ReturnsAsync(_plugins);
        var scope = new ServiceCollection().AddSingleton(_nopTax).BuildServiceProvider();

        return new OdooProductTaxService(addresses.Object, _odoo.Object, plugins.Object, scope, settingService.Object, categories.Object, _settings)
            .LoadRulesAsync(storeIds);
    }

    #endregion

    [Test]
    public async Task The_rate_of_the_chosen_category_is_asked_for_each_linked_store()
    {
        var rules = await LoadAsync(3, 4);

        rules.Resolve([1]).Tax.Should().Be(new OdooProductTax(10m, false, true, 6));
        _nopTax.Requests.Select(r => (r.CurrentStoreId, r.TaxCategoryId, r.Address.Id)).Should().BeEquivalentTo([(3, 6, 20), (4, 6, 20)]);
        rules.Description.Should().Contain("including tax").And.Contain("'GST' (10%)");
    }

    [Test]
    public async Task With_no_linked_store_the_settings_of_all_stores_answer()
    {
        (await LoadAsync()).Resolve([1]).Problem.Should().BeNull();
        _nopTax.Requests.Should().ContainSingle(r => r.CurrentStoreId == 0);
    }

    [Test]
    public async Task One_store_with_another_rate_is_a_problem()
    {
        _nopTax.Rates[4] = new() { TaxRate = 0 };

        (await LoadAsync(3, 4)).Resolve([1]).Problem.Should().Contain("nop charges 10% / 0%");
    }

    [Test]
    public async Task Stores_that_differ_in_prices_include_tax_stop_the_run()
    {
        _taxSettings[4] = Settings(false);

        await FluentActions.Awaiting(() => LoadAsync(3, 4)).Should().ThrowAsync<NopException>().WithMessage("*Prices include tax*");
    }

    [Test]
    public async Task Taxes_that_cannot_be_read_stop_the_run_with_odoos_words()
    {
        _odoo.Setup(o => o.GetTaxesAsync()).ThrowsAsync(new OdooApiException("You are not allowed to access 'Tax'"));

        await FluentActions.Awaiting(() => LoadAsync(3)).Should().ThrowAsync<OdooApiException>()
            .WithMessage("*account.tax*no product was synced*not allowed*");
    }

    [TestCase(0)]
    [TestCase(7, Description = "a category deleted since it was chosen")]
    public async Task Without_a_category_taxed_products_are_a_problem_and_nop_is_not_asked(int categoryId)
    {
        _settings.ProductTaxCategoryId = categoryId;

        var rules = await LoadAsync(3);

        rules.Resolve([1]).Problem.Should().Contain("no nop tax category");
        rules.Description.Should().Contain("No nop tax category");
        _nopTax.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task A_provider_error_or_no_provider_is_said()
    {
        _nopTax.Rates[3] = new() { Errors = { "Address is not set" } };
        (await LoadAsync(3)).Resolve([1]).Problem.Should().Contain("Address is not set").And.Contain("default tax address");

        _plugins.Clear();
        (await LoadAsync(3)).Resolve([1]).Problem.Should().Contain("no tax provider is installed");
    }

    [Test]
    public async Task With_no_active_provider_the_first_installed_answers_as_in_nop()
    {
        _taxSettings[3].ActiveTaxProviderSystemName = "Tax.Removed";

        (await LoadAsync(3)).Resolve([1]).Problem.Should().Contain("nop charges 99%");
    }
}
