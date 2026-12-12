using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Services.Configuration;
using Nop.Services.Logging;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The setting that held the API key in plain text (<c>odoosettings.apikey</c>) before the key was protected: moving
/// its value into <see cref="OdooSettings.ApiKeyProtected"/>, and deleting it.
/// </summary>
internal static class OdooPlainApiKey
{
    /// <summary>The name of the plain-text setting row</summary>
    public const string SettingName = "odoosettings.apikey";

    /// <summary>
    /// Deletes every row of the plain-text setting, whatever its store.
    /// </summary>
    public static async Task DeleteRowsAsync(ISettingService settingService)
    {
        var rows = await FindRowsAsync(settingService);
        if (rows.Count > 0)
            await settingService.DeleteSettingsAsync(rows);
    }

    /// <summary>
    /// Protects a key still stored in plain text and deletes the plain rows. Run by every plugin update, which nop runs
    /// while the site starts and where an error stops the site from starting: so this never throws. When the key cannot
    /// be protected it logs a warning and leaves the rows, and saving a key on the settings page deletes them.
    /// </summary>
    public static async Task ProtectAsync(ISettingService settingService, IOdooApiKeyProtector apiKeyProtector, ILogger logger)
    {
        try
        {
            var rows = await FindRowsAsync(settingService);
            if (rows.Count == 0)
                return;

            var plainKey = rows.FirstOrDefault(row => row.StoreId == 0)?.Value?.Trim();
            var settings = await settingService.LoadSettingAsync<OdooSettings>();

            //a protected value this server cannot read is no better than none: the plain key replaces it
            if (!string.IsNullOrEmpty(plainKey) && !apiKeyProtector.CanRead(settings.ApiKeyProtected))
            {
                settings.ApiKeyProtected = apiKeyProtector.Protect(plainKey);
                await settingService.SaveSettingAsync(settings, s => s.ApiKeyProtected, storeId: 0);
            }

            await settingService.DeleteSettingsAsync(rows);
        }
        catch (Exception ex)
        {
            try
            {
                await logger.WarningAsync(
                    $"The Odoo API key may still be stored in plain text ({SettingName}): it could not be protected ({ex.Message}). Save the key again on the Odoo settings page.",
                    ex);
            }
            catch
            {
                //the log is in the same database: when that is what failed, the warning is lost rather than the site
            }
        }
    }

    private static async Task<IList<Nop.Core.Domain.Configuration.Setting>> FindRowsAsync(ISettingService settingService) =>
        (await settingService.GetAllSettingsAsync())
            .Where(setting => setting.Name.Equals(SettingName, StringComparison.InvariantCultureIgnoreCase))
            .ToList();
}
