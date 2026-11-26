namespace Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;

/// <summary>
/// Applies the Evolution Safety look (<see cref="EvolutionSafetyStyle"/>) once per database to the store of that name
/// </summary>
public interface IEvolutionSafetySeed
{
    /// <summary>
    /// Applies the look if it has not been applied yet, both theme plugins are installed and exactly one store has the
    /// name; otherwise does nothing. Overwrites the store's own values, then records that it has run.
    /// </summary>
    /// <returns>The id of the store the look was applied to, or null when nothing was done</returns>
    Task<int?> TryApplyAsync();
}
