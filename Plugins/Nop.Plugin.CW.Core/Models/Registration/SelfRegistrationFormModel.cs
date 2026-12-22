using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// Holds CW's fields under one name, so the form posts them as CWRegistration.* beside nop's own fields and a field
/// error is shown under the right field
/// </summary>
public record SelfRegistrationFormModel : BaseNopModel
{
    public SelfRegistrationModel CWRegistration { get; set; } = new();
}
