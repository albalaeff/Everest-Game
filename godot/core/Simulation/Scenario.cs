using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>
/// An expedition before it starts (docs/conventions.md → Time and chance): plain data, the same
/// form in a content file, a save and a message.
/// </summary>
/// <param name="Seed">A whole number that every draw of chance follows from. The game picks a new
/// one for each new expedition, so no two are alike; an old one comes back only to replay.</param>
/// <param name="Climbers">Who climbs, players and NPCs alike. This order settles whose actions go
/// first in a step.</param>
/// <param name="Start">Each rule's start state, by its name, in the form of its save. Conditions
/// set in advance, such as harsh weather, go here, and hold on every seed.</param>
/// <param name="Npcs">The climbers an agent steers (#212), a Sherpa: never a player's seat. None if
/// it's left out, as in the saves from before them.</param>
public sealed record Scenario(
    double Seed,
    IReadOnlyList<string> Climbers,
    IReadOnlyDictionary<string, JsonElement> Start,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Npcs = null)
{
    /// <summary>This scenario with <paramref name="rule"/>'s start state replaced by <paramref name="state"/>.</summary>
    public Scenario With(string rule, JsonElement state) =>
        this with { Start = new Dictionary<string, JsonElement>(Start) { [rule] = state } };
}
