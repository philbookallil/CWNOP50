namespace Nop.Plugin.CW.Core.Domain.Exchanges;

/// <summary>
/// The choice a text option of a product applies under: the option it depends on (such as an "add a name" checkbox)
/// and the values that option must hold for the text option to show
/// </summary>
/// <param name="ChoiceMappingId">The mapping of the option the text option depends on</param>
/// <param name="ValueIds">The values it must hold, as the text option's condition names them</param>
public record TextOptionChoice(int ChoiceMappingId, IList<int> ValueIds);
