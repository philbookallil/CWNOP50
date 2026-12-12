using Microsoft.AspNetCore.DataProtection;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Default implementation of <see cref="IOdooApiKeyProtector"/>: ASP.NET Core Data Protection, whose key ring nop keeps
/// outside the database (<c>App_Data/DataProtectionKeys</c> unless configured otherwise).
/// </summary>
/// <remarks>
/// Stored format: <c>dp1:</c> + Data Protection ciphertext. The prefix says how a value was written, so a plain key
/// is never mistaken for a protected one. A value is readable only where the same key ring is available and the site
/// runs from the same folder: nop sets no Data Protection application name, so the content root path tells
/// applications apart. Anywhere else the key has to be entered again.
/// </remarks>
public class OdooApiKeyProtector : IOdooApiKeyProtector
{
    #region Fields

    /// <summary>Data Protection purpose: changing it makes every stored key unreadable.</summary>
    public const string DataProtectionPurpose = "Nop.Plugin.Integration.Odoo.ApiKey.v1";

    /// <summary>Prefix of every stored value.</summary>
    public const string CurrentFormatPrefix = "dp1:";

    /// <summary>What an admin and the log are told when a stored key cannot be read here.</summary>
    public const string UnreadableMessage =
        "The saved Odoo API key cannot be read on this server (it was saved on another server or in another site folder, " +
        "or this server's data protection keys changed). Enter it again on the Odoo settings page.";

    protected readonly IDataProtector _dataProtector;

    #endregion

    #region Ctor

    public OdooApiKeyProtector(IDataProtectionProvider dataProtectionProvider)
    {
        _dataProtector = dataProtectionProvider.CreateProtector(DataProtectionPurpose);
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public string Protect(string apiKey)
    {
        if (string.IsNullOrEmpty(apiKey))
            return string.Empty;

        return CurrentFormatPrefix + _dataProtector.Protect(apiKey);
    }

    /// <inheritdoc />
    public bool TryUnprotect(string stored, out string apiKey)
    {
        apiKey = string.Empty;

        if (string.IsNullOrEmpty(stored))
            return true;

        if (!stored.StartsWith(CurrentFormatPrefix, StringComparison.Ordinal))
            return false;

        try
        {
            apiKey = _dataProtector.Unprotect(stored[CurrentFormatPrefix.Length..]);
            return true;
        }
        catch
        {
            //a value from another key ring or folder, or a damaged one
            return false;
        }
    }

    /// <inheritdoc />
    public bool CanRead(string stored) => !string.IsNullOrEmpty(stored) && TryUnprotect(stored, out _);

    #endregion
}
