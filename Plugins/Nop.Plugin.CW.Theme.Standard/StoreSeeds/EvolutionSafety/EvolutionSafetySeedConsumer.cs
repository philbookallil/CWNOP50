using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Services.Events;
using Nop.Services.Logging;

namespace Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;

/// <summary>
/// Tries the Evolution Safety seed when the site starts (the store already exists), and when a store is created or
/// renamed while the site runs. The seed itself does nothing once it has run.
/// </summary>
public class EvolutionSafetySeedConsumer :
    IConsumer<AppStartedEvent>,
    IConsumer<EntityInsertedEvent<Store>>,
    IConsumer<EntityUpdatedEvent<Store>>
{
    #region Fields

    protected readonly IEvolutionSafetySeed _seed;
    protected readonly ILogger _logger;

    #endregion

    #region Ctor

    public EvolutionSafetySeedConsumer(IEvolutionSafetySeed seed, ILogger logger)
    {
        _seed = seed;
        _logger = logger;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Runs the seed and logs any failure instead of throwing it: nop rethrows an exception from an AppStartedEvent
    /// consumer and the site then fails to start. With no marker written, the next start tries again.
    /// </summary>
    protected virtual async Task TryApplyAsync()
    {
        try
        {
            await _seed.TryApplyAsync();
        }
        catch (Exception exception)
        {
            await _logger.ErrorAsync("Evolution Safety style could not be applied; it will be tried again at the next start.", exception);
        }
    }

    #endregion

    #region Methods

    public Task HandleEventAsync(AppStartedEvent eventMessage) => TryApplyAsync();

    public Task HandleEventAsync(EntityInsertedEvent<Store> eventMessage) => TryApplyAsync();

    public Task HandleEventAsync(EntityUpdatedEvent<Store> eventMessage) => TryApplyAsync();

    #endregion
}
