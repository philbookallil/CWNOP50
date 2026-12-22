namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The check of a registration form's CW fields
/// </summary>
/// <param name="Errors">
/// The messages by field: the SelfRegistrationChoice property name, or an empty key for a message about the whole form
/// </param>
/// <param name="Choice">
/// The choice to apply, with the fields the store does not offer cleared; null when the store offers no field
/// </param>
public record SelfRegistrationValidation(IDictionary<string, string> Errors, SelfRegistrationChoice Choice);
