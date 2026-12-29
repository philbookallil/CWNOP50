namespace Nop.Plugin.CW.Core.Domain.Settings;

/// <summary>
/// The word a store reads for what its employees are given to spend. The code, the settings and the stored texts always
/// say subsidy; the word is changed when a text is shown.
/// </summary>
public enum SubsidyWording
{
    /// <summary>Subsidy, as the texts are written</summary>
    Subsidy = 0,

    /// <summary>Allowance</summary>
    Allowance = 1
}
