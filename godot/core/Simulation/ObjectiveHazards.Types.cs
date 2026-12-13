using System.Text.Json.Serialization;

namespace Everest.Simulation;

// The objective hazards' types: those other parts of the core meet them by, ported ahead of the
// rule (#399): the weather they feel, their numbers, and the ground they see; and, with the rule in
// ObjectiveHazards.cs (#411), its zones, training events, warnings and strikes.

/// <summary>What can come down on a climber, or give way under them (spec.md → Simulation
/// systems).</summary>
public enum HazardKind
{
    Serac,
    Avalanche,
    Crevasse,
    Cornice,
}

/// <summary>The weather of the hour (#272): clear, cloud, falling snow, a strong wind, or a storm,
/// which is snow in a gale. The hazards and the jolts feel it as <c>Weather</c> tells them, and a
/// storm as snow and wind at once.</summary>
public enum HazardWeather
{
    Clear,
    Cloud,
    Snow,
    Wind,
    Storm,
}

/// <summary>How one kind of hazard goes: its numbers, handed in from the knowledge base.</summary>
/// <param name="Rate">How many times an hour it goes on a climber under it, in the cold of the night.</param>
/// <param name="Warmth">How many times the rate it is at the warmest hour of a sunny day.</param>
/// <param name="Snow">How many times the rate it is while snow falls.</param>
/// <param name="Wind">How many times the rate it is in a strong wind.</param>
/// <param name="Warning">How many of the mountain's seconds pass between the first sign of it
/// going, a crack or a roar, and its coming down: whoever gets clear in time is spared. 0 is no
/// warning.</param>
/// <param name="Fall">How long what comes down takes to fall to the route once it breaks off, in
/// seconds of play: life size, as the falls are, after its sign (#229). A serac's ice from its
/// height; 0 for what doesn't fall from above.</param>
/// <param name="Deadly">The chance it kills outright a climber it catches who isn't clipped to a
/// rope.</param>
/// <param name="DeadlyClipped">The same for one clipped to a rope, which holds them in the fall but
/// not under ice.</param>
public sealed record HazardOdds(
    double Rate,
    double Warmth,
    double Snow,
    double Wind,
    double Warning,
    double Fall,
    double Deadly,
    double DeadlyClipped);

/// <summary>The training events (#209): how many of the mountain's seconds a staged collapse
/// cracks and groans before it comes down, long enough to stop or back off.</summary>
public sealed record HazardTraining(double Crack);

/// <summary>The hazards' numbers (docs/conventions.md → Data, not literals).</summary>
/// <param name="Kinds">Each kind's odds: every kind has them.</param>
/// <param name="Warmth">The day's warmth, in hours of the day: it starts to warm the ice
/// <c>From</c>, is warmest at <c>Peak</c>, and is over <c>Until</c>.</param>
/// <param name="Sun">How much of the sun's warmth reaches the ice under cloud, and while snow
/// falls: a share.</param>
/// <param name="Training">The training events' numbers (#209).</param>
public sealed record HazardSettings(
    IReadOnlyDictionary<HazardKind, HazardOdds> Kinds,
    WarmthHours Warmth,
    SunShares Sun,
    HazardTraining Training);

/// <summary>
/// The ground as the hazards see it: who's on it, where along it, whether they're on a rope, and a
/// way to knock them off their feet or kill them. The slope physics is it in the game; the core
/// can't import the physics, so it knows only this (docs/conventions.md → Modules).
/// </summary>
public interface IHazardGround
{
    /// <summary>Every living climber on the ground, in the scenario's order.</summary>
    IReadOnlyList<string> Climbers { get; }

    /// <summary>How far along the ground a climber is, in metres: their feet, or their body in a
    /// fall.</summary>
    double Along(string climber);

    /// <summary>Whether a climber is clipped to a rope.</summary>
    bool Clipped(string climber);

    /// <summary>Knocks a climber off their feet on this step: a fall, which their rope holds if
    /// clipped.</summary>
    void Knock(string climber, int step);

    /// <summary>Kills a climber on this step: they fall, and never get up.</summary>
    void Kill(string climber, int step);
}

/// <summary>A stretch of the ground under a hazard, in metres along it, both ends in: a record, so
/// that saves keep it as plain data. A training event is one too (<see cref="HazardEvent"/>).</summary>
public record HazardZone(string Id, HazardKind Kind, double From, double To);

/// <summary>
/// A collapse staged for training (#209), as a flight simulator stages an engine failure: a stretch
/// of the ground a hazard comes down on once, cracking first when the first of its
/// <c>Trainees</c>, the players it's staged for (#212), or of anyone if none are named, comes
/// within <c>Lead</c> metres of it, from either side, or onto it. Not the real odds: the zones'
/// are. Its lead and trainees come after its stretch in its JSON, as in today's saves.
/// </summary>
public sealed record HazardEvent(
    string Id,
    HazardKind Kind,
    double From,
    double To,
    [property: JsonPropertyOrder(1)] double Lead,
    [property: JsonPropertyOrder(1)] IReadOnlyList<string>? Trainees = null) : HazardZone(Id, Kind, From, To);

/// <summary>What a scenario sets: the weather, the zones of its section, and its training
/// events.</summary>
public sealed record HazardStart(
    HazardWeather Weather,
    IReadOnlyList<HazardZone> Zones,
    IReadOnlyList<HazardEvent>? Events = null);

/// <summary>A zone that's going: it began to on the step <c>Began</c>, and comes down on the step
/// <c>Comes</c>; what falls from above breaks off on the step <c>Breaks</c> and falls till then
/// (#229), missing where nothing does, and from the saves of builds before.</summary>
public sealed record Warning(string Zone, HazardKind Kind, int Began, int? Breaks, int Comes);

/// <summary>A zone that came down: when, on the mountain's clock too, who was under it then, if
/// anyone, and who of them it killed; and whether it was a training event's (#209).</summary>
/// <param name="TimeOfDay">The mountain's seconds since midnight.</param>
/// <param name="Training">True for a training event's, and missing for any other, as today's saves
/// have it.</param>
public sealed record Strike(
    string Zone,
    HazardKind Kind,
    int Step,
    double TimeOfDay,
    IReadOnlyList<string> Climbers,
    IReadOnlyList<string> Killed,
    bool? Training = null);
