namespace Nop.Plugin.CW.Core.Domain.Settings;

/// <summary>
/// How the storefront registration form shows one of CW's optional fields
/// </summary>
public enum RegistrationFieldMode
{
    /// <summary>Not on the form</summary>
    Hidden = 0,

    /// <summary>On the form; may be left empty</summary>
    Optional = 1,

    /// <summary>On the form; must be filled in</summary>
    Required = 2
}
