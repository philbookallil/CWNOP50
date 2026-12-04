using System.Text.Json;
using System.Text.Json.Serialization;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Dashboard.Domain;
using Nop.Services.Common;

namespace Nop.Plugin.CW.Dashboard.Services.Preferences;

/// <inheritdoc />
public class DashboardPreferenceService : IDashboardPreferenceService
{
    #region Fields

    private static readonly JsonSerializerOptions _options = new() { Converters = { new JsonStringEnumConverter() } };

    protected readonly IGenericAttributeService _genericAttributeService;
    protected readonly IWorkContext _workContext;

    #endregion

    #region Ctor

    public DashboardPreferenceService(IGenericAttributeService genericAttributeService, IWorkContext workContext)
    {
        _genericAttributeService = genericAttributeService;
        _workContext = workContext;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The stored choices: known sections and defined states only; nothing for a value that cannot be read.
    /// </summary>
    internal static Dictionary<string, DashboardUserSectionState> Read(string value)
    {
        var states = new Dictionary<string, DashboardUserSectionState>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(value))
            return states;

        try
        {
            var stored = JsonSerializer.Deserialize<Dictionary<string, DashboardUserSectionState>>(value, _options) ?? new();
            foreach (var (name, state) in stored)
            {
                var known = DashboardSectionNames.Defaults.FirstOrDefault(row => row.SystemName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (known != null && Enum.IsDefined(state))
                    states[known.SystemName] = state;
            }
        }
        catch (JsonException)
        {
            states.Clear();
        }

        return states;
    }

    internal static string Write(IDictionary<string, DashboardUserSectionState> states) =>
        JsonSerializer.Serialize(states, _options);

    protected virtual async Task<(Customer Customer, Dictionary<string, DashboardUserSectionState> States)> LoadAsync()
    {
        var customer = await _workContext.GetCurrentCustomerAsync();
        var value = await _genericAttributeService.GetAttributeAsync<string>(customer, DashboardDefaults.SectionStatesAttribute);

        return (customer, Read(value));
    }

    protected virtual Task StoreAsync(Customer customer, IDictionary<string, DashboardUserSectionState> states) =>
        _genericAttributeService.SaveAttributeAsync(customer, DashboardDefaults.SectionStatesAttribute,
            states.Count == 0 ? null : Write(states));

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<IDictionary<string, DashboardUserSectionState>> GetSectionStatesAsync() =>
        (await LoadAsync()).States;

    /// <inheritdoc />
    public virtual async Task<bool> SaveSectionStateAsync(string systemName, DashboardUserSectionState state)
    {
        var known = DashboardSectionNames.Defaults.FirstOrDefault(row => row.SystemName.Equals(systemName, StringComparison.OrdinalIgnoreCase));
        if (known == null || !Enum.IsDefined(state))
            return false;

        var (customer, states) = await LoadAsync();
        if (states.TryGetValue(known.SystemName, out var current) && current == state)
            return true;

        states[known.SystemName] = state;
        await StoreAsync(customer, states);

        return true;
    }

    /// <inheritdoc />
    public virtual async Task ShowHiddenSectionsAsync()
    {
        var (customer, states) = await LoadAsync();
        var hidden = states.Where(pair => pair.Value == DashboardUserSectionState.Hidden).Select(pair => pair.Key).ToList();
        if (hidden.Count == 0)
            return;

        foreach (var name in hidden)
            states.Remove(name);

        await StoreAsync(customer, states);
    }

    #endregion
}
