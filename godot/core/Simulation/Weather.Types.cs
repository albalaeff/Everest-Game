namespace Everest.Simulation;

// The weather's types that other parts of the core read it by, ported ahead of the rule (#399):
// the sky turning, and the weather of the hour. The piece that ports `weather.ts` adds the rest
// here (its days, spells and numbers), and the rule in Weather.cs, which is an ISky, an
// ITurningSky (SnowSoftness.cs) and an IOutdoors (Body/Body.Types.cs).

/// <summary>The sky turning from one weather to the next: how far it has turned, 0 to 1. Steady,
/// it's the weather of the hour both ways, all the way turned.</summary>
public sealed record SkyTurn(HazardWeather From, HazardWeather To, double Share);

/// <summary>The weather of the hour, as the hazards and the jolts read it each step:
/// <c>Weather</c>'s.</summary>
public interface ISky
{
    HazardWeather Now { get; }
}
