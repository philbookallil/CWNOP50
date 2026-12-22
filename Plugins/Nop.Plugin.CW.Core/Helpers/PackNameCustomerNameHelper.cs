using Nop.Core;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// The name of the packname created for a customer. The registration form checks it before the customer exists, and
/// provisioning gives it once they do, so both read it here. Pure: no database.
/// </summary>
public static class PackNameCustomerNameHelper
{
    /// <summary>
    /// The longest name and print name a packname can have; nop keeps longer ones
    /// </summary>
    public const int MaximumLength = 255;

    /// <summary>
    /// The customer's first and last name; their e-mail when they have neither, their username when they have no e-mail
    /// </summary>
    /// <param name="firstName">First name</param>
    /// <param name="lastName">Last name</param>
    /// <param name="email">E-mail</param>
    /// <param name="username">Username</param>
    /// <returns>The packname's name; empty when the customer has none of the four, cut to what a packname can hold</returns>
    public static string GetName(string firstName, string lastName, string email, string username)
    {
        var name = $"{firstName} {lastName}".Trim();

        if (string.IsNullOrEmpty(name))
            name = !string.IsNullOrEmpty(email) ? email : username ?? string.Empty;

        return CommonHelper.EnsureMaximumLength(name, MaximumLength);
    }
}
