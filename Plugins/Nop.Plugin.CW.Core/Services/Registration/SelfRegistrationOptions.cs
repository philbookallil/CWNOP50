using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Domain.Subsidies;

namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// What the registration form of a store offers. The form and the check of a posted form both read it, so what is
/// required is always what was shown.
/// </summary>
public class SelfRegistrationOptions
{
    /// <summary>The store's active branches; none means the store offers no CW field</summary>
    public IList<Branch> Branches { get; init; } = [];

    /// <summary>How the department is asked for; Hidden when the store has no active department to offer</summary>
    public RegistrationFieldMode Department { get; init; }

    /// <summary>The store's active departments, when the department is asked for</summary>
    public IList<Department> Departments { get; init; } = [];

    /// <summary>How the subsidy is offered; Hidden when none of the listed subsidies is active</summary>
    public RegistrationFieldMode Subsidy { get; init; }

    /// <summary>The listed subsidies that are active, when the subsidy is offered</summary>
    public IList<Subsidy> Subsidies { get; init; } = [];

    /// <summary>Whether the form shows CW's section at all</summary>
    public bool IsOffered => Branches.Count > 0;
}
