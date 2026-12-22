namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// What a person registering on the storefront picked in CW's fields
/// </summary>
/// <param name="BranchId">The branch; 0 when none was picked</param>
/// <param name="DepartmentId">The department; 0 when none was picked</param>
/// <param name="SubsidyId">The subsidy; 0 when none was picked</param>
public record SelfRegistrationChoice(int BranchId, int DepartmentId, int SubsidyId);
