using System.Text.Json;
using System.Text.Json.Serialization;
using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Services;

/// <summary>
/// Reads and writes <see cref="Settings.DashboardSettings.Sections"/>.
/// </summary>
internal static class DashboardSectionSettingsSerializer
{
    private static readonly JsonSerializerOptions _options = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// The stored rows merged onto <see cref="DashboardSectionNames.Defaults"/>: every known section once, in page
    /// order. A section missing from the stored value takes its default; a stored section no longer known is
    /// dropped; a value that cannot be read gives the defaults.
    /// </summary>
    /// <param name="value">The stored JSON</param>
    public static IList<DashboardSectionSetting> Read(string value)
    {
        var stored = new Dictionary<string, DashboardSectionSetting>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(value))
        {
            try
            {
                foreach (var row in JsonSerializer.Deserialize<List<DashboardSectionSetting>>(value, _options) ?? new())
                {
                    if (!string.IsNullOrEmpty(row?.SystemName) && Enum.IsDefined(row.DefaultState))
                        stored[row.SystemName] = row;
                }
            }
            catch (JsonException)
            {
                stored.Clear();
            }
        }

        return DashboardSectionNames.Defaults
            .Select(def => stored.TryGetValue(def.SystemName, out var row)
                ? row with { SystemName = def.SystemName }
                : def)
            .ToList();
    }

    /// <summary>
    /// The rows as stored JSON.
    /// </summary>
    /// <param name="rows">The rows</param>
    public static string Write(IEnumerable<DashboardSectionSetting> rows) =>
        JsonSerializer.Serialize(rows, _options);
}
