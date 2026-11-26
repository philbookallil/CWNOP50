using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Configuration;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;
using Nop.Plugin.CW.ThemeCore.Domain;
using Nop.Plugin.CW.ThemeCore.Services;
using Nop.Plugin.CW.ThemeCore.Services.Layout;
using Nop.Services.Configuration;
using Nop.Services.Logging;
using Nop.Services.Media;
using Nop.Services.Plugins;
using Nop.Core.Caching;
using Nop.Data;
using NUnit.Framework;

namespace CW.Tests.CW.Theme.Standard;

/// <summary>
/// The one-time Evolution Safety look: written once, only to the store of that name, never to another store or the
/// all-stores defaults, and never in a way that can stop the site from starting.
/// </summary>
[TestFixture]
public class EvolutionSafetySeedTests
{
    #region Fields

    private Mock<ICwThemeCssFileService> _cssFileService;
    private Mock<ILogger> _logger;
    private Mock<IPictureService> _pictureService;
    private Mock<IPluginService> _pluginService;
    private Mock<ISettingService> _settingService;
    private Mock<IRepository<Store>> _storeRepository;
    private Mock<IThemeLayoutService> _themeLayoutService;

    private const int LogoPictureId = 99;

    #endregion

    #region Utilities

    [SetUp]
    public void SetUp()
    {
        _cssFileService = new Mock<ICwThemeCssFileService>();
        _logger = new Mock<ILogger>();
        _pictureService = new Mock<IPictureService>();
        _pluginService = new Mock<IPluginService>();
        _settingService = new Mock<ISettingService>();
        _storeRepository = new Mock<IRepository<Store>>();
        _themeLayoutService = new Mock<IThemeLayoutService>();

        PluginsInstalled("CW.ThemeCore", "CW.Theme.Standard");
        _pictureService
            .Setup(service => service.InsertPictureAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync(new Picture { Id = LogoPictureId });
    }

    private void PluginsInstalled(params string[] systemNames)
    {
        _pluginService.Reset();
        foreach (var systemName in systemNames)
        {
            _pluginService
                .Setup(service => service.GetPluginDescriptorBySystemNameAsync<IPlugin>(systemName, LoadPluginsMode.InstalledOnly,
                    It.IsAny<Customer>(), It.IsAny<int>(), It.IsAny<string>()))
                .ReturnsAsync(new PluginDescriptor());
        }
    }

    private void Stores(params Store[] stores)
        => _storeRepository
            .Setup(repository => repository.GetAllAsync(It.IsAny<Func<IQueryable<Store>, IQueryable<Store>>>(),
                It.IsAny<Func<ICacheKeyService, CacheKey>>(), It.IsAny<bool>()))
            .ReturnsAsync(stores.ToList());

    private void MarkerExists()
        => _settingService
            .Setup(service => service.GetSettingAsync(EvolutionSafetyStyle.AppliedMarkerKey, 0, false))
            .ReturnsAsync(new Setting { Name = EvolutionSafetyStyle.AppliedMarkerKey, Value = "1" });

    private EvolutionSafetySeed Seed()
        => new(_cssFileService.Object, _logger.Object, _pictureService.Object, _pluginService.Object,
            _settingService.Object, _storeRepository.Object, _themeLayoutService.Object);

    /// <summary>Every SetSettingAsync call, as (key, value as text, store id)</summary>
    private List<(string Key, string Value, int StoreId)> SettingWrites()
        => _settingService.Invocations
            .Where(invocation => invocation.Method.Name == nameof(ISettingService.SetSettingAsync))
            .Select(invocation => ((string)invocation.Arguments[0], invocation.Arguments[1]?.ToString(), (int)invocation.Arguments[2]))
            .ToList();

    private void NothingWritten()
    {
        SettingWrites().Should().BeEmpty();
        _pictureService.Invocations.Should().BeEmpty();
        _themeLayoutService.Invocations.Should().BeEmpty();
        _cssFileService.Invocations.Should().BeEmpty();
    }

    #endregion

    #region Tests

    [Test]
    public async Task Once_the_marker_exists_nothing_is_looked_up_or_written()
    {
        MarkerExists();
        Stores(new Store { Id = 1, Name = "Evolution Safety" });

        (await Seed().TryApplyAsync()).Should().BeNull();

        _storeRepository.Invocations.Should().BeEmpty();
        NothingWritten();
    }

    [Test]
    public async Task Without_a_store_of_that_name_nothing_is_written_and_nothing_is_logged()
    {
        Stores(new Store { Id = 1, Name = "Your store name" }, new Store { Id = 6, Name = "Evolution Safety Pty Ltd" });

        (await Seed().TryApplyAsync()).Should().BeNull();

        NothingWritten();
        _logger.Invocations.Should().BeEmpty();
    }

    [Test]
    public async Task The_store_of_that_name_gets_every_value_as_its_own_and_the_marker_comes_last()
    {
        Stores(new Store { Id = 1, Name = "Your store name" }, new Store { Id = 7, Name = "  evolution SAFETY " });

        (await Seed().TryApplyAsync()).Should().Be(7);

        var writes = SettingWrites();
        writes.Should().Equal(
        [
            ("storeinformationsettings.defaultstoretheme", "CW.Standard", 7),
            ("cwthemesettings.primarycolor", "275cab", 7),
            ("cwthemesettings.primarytintcolor", "e9eff8", 7),
            ("cwthemesettings.darkcolor", "262627", 7),
            ("cwthemesettings.successcolor", "5bc236", 7),
            ("cwthemesettings.buttonradius", "5", 7),
            ("cwthemesettings.cornerradius", "16", 7),
            ("cwthemesettings.fontfamily", "poppins", 7),
            ("cwthemesettings.logopictureid", LogoPictureId.ToString(), 7),
            ("cwthemesettings.customcss", EvolutionSafetyStyle.CustomCss, 7),
            ("standardthemesettings.pagewidth", "Wide", 7),
            ("standardthemesettings.headerstyle", "Dark", 7),
            ("standardthemesettings.navbarstyle", "Brand", 7),
            ("standardthemesettings.footerstyle", "Dark", 7),
            ("standardthemesettings.homecategoriesband", "True", 7),
            ("standardthemesettings.quantitybox", "True", 7),
            ("catalogsettings.showskuoncatalogpages", "True", 7),
            ("catalogsettings.compareproductsenabled", "False", 7),
            ("taxsettings.displaytaxsuffix", "True", 7),
            (EvolutionSafetyStyle.AppliedMarkerKey, "7", 0)
        ]);

        _themeLayoutService.Verify(service => service.SetSelectedLayoutKeyAsync("CW.Standard", "catalog", "centred", true, 7), Times.Once);
        //a rename is seen at once: nop clears its store cache from a consumer of the same event, in no fixed order
        _storeRepository.Verify(repository => repository.GetAllAsync(It.IsAny<Func<IQueryable<Store>, IQueryable<Store>>>(),
            null, false), Times.Once);
        _cssFileService.Verify(service => service.GenerateAsync(7), Times.Once);
        _cssFileService.Verify(service => service.GenerateAsync(It.Is<int>(id => id != 7)), Times.Never);
        _settingService.Verify(service => service.ClearCacheAsync(), Times.Once);
        _pictureService.Verify(service => service.InsertPictureAsync(It.IsAny<byte[]>(), "image/png", "evolution-logo",
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Once);
    }

    [Test]
    public async Task Two_stores_of_that_name_are_never_guessed_between()
    {
        Stores(new Store { Id = 3, Name = "Evolution Safety" }, new Store { Id = 8, Name = "evolution safety" });

        (await Seed().TryApplyAsync()).Should().BeNull();

        NothingWritten();
        _logger.Verify(logger => logger.WarningAsync(It.Is<string>(message => message.Contains("ids 3, 8")),
            It.IsAny<Exception>(), It.IsAny<Customer>()), Times.Once);
    }

    [TestCase("CW.ThemeCore")]
    [TestCase("CW.Theme.Standard")]
    public async Task Nothing_is_written_until_both_theme_plugins_are_installed(string installedAlone)
    {
        PluginsInstalled(installedAlone);
        Stores(new Store { Id = 1, Name = "Evolution Safety" });

        (await Seed().TryApplyAsync()).Should().BeNull();

        NothingWritten();
    }

    [Test]
    public async Task A_failure_is_logged_not_thrown_and_leaves_no_marker()
    {
        Stores(new Store { Id = 1, Name = "Evolution Safety" });
        _themeLayoutService
            .Setup(service => service.SetSelectedLayoutKeyAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<int>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));

        var consumer = new EvolutionSafetySeedConsumer(Seed(), _logger.Object);
        var start = () => consumer.HandleEventAsync(new AppStartedEvent());

        await start.Should().NotThrowAsync();
        SettingWrites().Should().NotContain(write => write.Key == EvolutionSafetyStyle.AppliedMarkerKey);
        _logger.Verify(logger => logger.ErrorAsync(It.IsAny<string>(), It.IsAny<InvalidOperationException>(), It.IsAny<Customer>()), Times.Once);
    }

    [Test]
    public void The_logo_is_the_png_shipped()
    {
        var bytes = Convert.FromBase64String(EvolutionSafetyStyle.LogoBase64);

        bytes.Should().HaveCount(15189);
        bytes.Take(8).Should().Equal(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
    }

    [Test]
    public void The_custom_css_passes_the_sanitizer_untouched()
    {
        var result = new CwCssSanitizer().Sanitize(EvolutionSafetyStyle.CustomCss, CustomCssUrlPolicy.Allow);

        result.Warnings.Should().BeEmpty();
        result.Css.Should().Contain(".product-details-page .full-description { border: 1px solid #eee; padding: 35px 25px; margin: 0; }");
    }

    #endregion
}
