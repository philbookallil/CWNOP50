namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// Carries the registration form's CW fields through one request: the filter reads and checks them before nop's
/// Register action runs, the form drawn again after a refusal shows what was posted, and the event consumer applies the
/// checked choice once nop has registered the customer. Scoped: one per request.
/// </summary>
public class SelfRegistrationContext
{
    /// <summary>What the form posted, checked or not; null outside a post of the registration form</summary>
    public SelfRegistrationChoice Posted { get; set; }

    /// <summary>The checked choice to apply; null when there is nothing to apply</summary>
    public SelfRegistrationChoice Choice { get; set; }
}
