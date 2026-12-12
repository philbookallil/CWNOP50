namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Protects the Odoo API key for storage in <see cref="Domain.OdooSettings.ApiKeyProtected"/>, and reads it back.
/// </summary>
public interface IOdooApiKeyProtector
{
    /// <summary>
    /// The value to store for a key. An empty key stays empty.
    /// </summary>
    /// <param name="apiKey">The key as Odoo issued it</param>
    string Protect(string apiKey);

    /// <summary>
    /// Reads a stored value back. Never throws.
    /// </summary>
    /// <param name="stored">The stored value</param>
    /// <param name="apiKey">The key; empty when nothing is stored or the value cannot be read</param>
    /// <returns>False when a value is stored that this server cannot read; true otherwise, including when nothing is
    /// stored</returns>
    bool TryUnprotect(string stored, out string apiKey);

    /// <summary>
    /// Whether a key is stored and this server can read it: the test of a usable key before calling Odoo.
    /// </summary>
    /// <param name="stored">The stored value</param>
    bool CanRead(string stored);
}
