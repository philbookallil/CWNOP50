using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Models.Registration;

/// <summary>
/// A subsidy the registration form offers
/// </summary>
public record SelfRegistrationSubsidyModel : BaseNopEntityModel
{
    public string Name { get; set; }

    public string Description { get; set; }
}
