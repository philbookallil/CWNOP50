using System.Linq.Expressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Moq;
using Nop.Core.Domain.Configuration;
using Nop.Core.Domain.Customers;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Configuration;
using Nop.Services.Logging;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The plugin update protects a key an earlier version stored in plain text and deletes the plain rows, of every store.
/// It runs while the site starts, so it never throws: when it cannot protect the key it leaves the rows and warns
/// </summary>
[TestFixture]
public class OdooApiKeyUpdateTests
{
    private List<Setting> _rows = null!;
    private OdooSettings _settings = null!;
    private Mock<ISettingService> _settingService = null!;
    private Mock<ILogger> _logger = null!;
    private OdooApiKeyProtector _protector = null!;
    private List<Setting> _deleted = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new List<Setting> { new("odoosettings.odoourl", "https://odoo.test") { Id = 1 } };
        _settings = new OdooSettings();
        _deleted = new List<Setting>();
        _protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());
        _logger = new Mock<ILogger>();

        _settingService = new Mock<ISettingService>();
        _settingService.Setup(service => service.GetAllSettingsAsync()).ReturnsAsync(() => _rows);
        _settingService.Setup(service => service.LoadSettingAsync<OdooSettings>(It.IsAny<int>())).ReturnsAsync(() => _settings);
        _settingService.Setup(service => service.DeleteSettingsAsync(It.IsAny<IList<Setting>>()))
            .Callback((IList<Setting> rows) => _deleted.AddRange(rows))
            .Returns(Task.CompletedTask);
    }

    private void VerifySaved(Times times) =>
        _settingService.Verify(service => service.SaveSettingAsync(It.IsAny<OdooSettings>(),
            It.IsAny<Expression<Func<OdooSettings, string>>>(), 0, true), times);

    [Test]
    public async Task A_plain_key_is_protected_and_every_plain_row_deleted_whatever_its_store()
    {
        _rows.Add(new Setting("odoosettings.apikey", " plain-key ", 0) { Id = 2 });
        _rows.Add(new Setting("OdooSettings.ApiKey", "other-store-key", 3) { Id = 3 });

        await OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        VerifySaved(Times.Once());
        _protector.TryUnprotect(_settings.ApiKeyProtected, out var key).Should().BeTrue();
        key.Should().Be("plain-key");
        _deleted.Select(row => row.Id).Should().BeEquivalentTo(new[] { 2, 3 });
    }

    [Test]
    public async Task A_key_already_protected_is_kept_and_the_plain_row_still_deleted()
    {
        _settings.ApiKeyProtected = _protector.Protect("newer-key");
        _rows.Add(new Setting("odoosettings.apikey", "older-key", 0) { Id = 2 });

        await OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        VerifySaved(Times.Never());
        _protector.TryUnprotect(_settings.ApiKeyProtected, out var key).Should().BeTrue();
        key.Should().Be("newer-key");
        _deleted.Select(row => row.Id).Should().BeEquivalentTo(new[] { 2 });
    }

    [Test]
    public async Task A_protected_key_this_server_cannot_read_is_replaced_by_the_plain_one()
    {
        _settings.ApiKeyProtected = "dp1:from-a-lost-key-ring";
        _rows.Add(new Setting("odoosettings.apikey", "plain-key", 0) { Id = 2 });

        await OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        VerifySaved(Times.Once());
        _protector.TryUnprotect(_settings.ApiKeyProtected, out var key).Should().BeTrue();
        key.Should().Be("plain-key");
        _deleted.Select(row => row.Id).Should().BeEquivalentTo(new[] { 2 });
    }

    [Test]
    public async Task An_empty_plain_row_saves_nothing_and_is_deleted()
    {
        _rows.Add(new Setting("odoosettings.apikey", string.Empty, 0) { Id = 2 });

        await OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        VerifySaved(Times.Never());
        _settings.ApiKeyProtected.Should().BeEmpty();
        _deleted.Select(row => row.Id).Should().BeEquivalentTo(new[] { 2 });
    }

    [Test]
    public async Task A_warning_that_cannot_be_written_does_not_throw_either()
    {
        _rows.Add(new Setting("odoosettings.apikey", "plain-key", 0) { Id = 2 });
        _settingService.Setup(service => service.LoadSettingAsync<OdooSettings>(It.IsAny<int>()))
            .ThrowsAsync(new InvalidOperationException("database down"));
        _logger.Setup(logger => logger.WarningAsync(It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<Customer>()))
            .ThrowsAsync(new InvalidOperationException("database down"));

        var act = () => OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        await act.Should().NotThrowAsync();
        _deleted.Should().BeEmpty();
    }

    [Test]
    public async Task With_no_plain_row_nothing_is_saved_or_deleted()
    {
        await OdooPlainApiKey.ProtectAsync(_settingService.Object, _protector, _logger.Object);

        VerifySaved(Times.Never());
        _settingService.Verify(service => service.DeleteSettingsAsync(It.IsAny<IList<Setting>>()), Times.Never);
    }

    [Test]
    public async Task A_key_that_cannot_be_protected_leaves_the_row_and_warns_without_throwing()
    {
        _rows.Add(new Setting("odoosettings.apikey", "plain-key", 0) { Id = 2 });
        var failing = new Mock<IOdooApiKeyProtector>();
        failing.Setup(protector => protector.Protect(It.IsAny<string>())).Throws(new InvalidOperationException("no key ring"));

        var act = () => OdooPlainApiKey.ProtectAsync(_settingService.Object, failing.Object, _logger.Object);

        await act.Should().NotThrowAsync();
        VerifySaved(Times.Never());
        _deleted.Should().BeEmpty();
        _logger.Verify(logger => logger.WarningAsync(It.Is<string>(message => message.Contains("no key ring")),
            It.IsAny<Exception>(), It.IsAny<Customer>()), Times.Once);
    }

    [Test]
    public async Task The_rows_are_deleted_on_their_own_when_a_key_is_saved_or_the_plugin_uninstalled()
    {
        _rows.Add(new Setting("odoosettings.apikey", "plain-key", 0) { Id = 2 });
        _rows.Add(new Setting("odoosettings.apikeyprotected", "dp1:x", 0) { Id = 4 });

        await OdooPlainApiKey.DeleteRowsAsync(_settingService.Object);

        _deleted.Select(row => row.Id).Should().BeEquivalentTo(new[] { 2 }, "the protected key's row is another setting");
    }
}
