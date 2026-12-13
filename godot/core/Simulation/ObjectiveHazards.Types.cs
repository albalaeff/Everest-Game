namespace Everest.Simulation;

// The objective hazards' types that other parts of the core meet them by, ported ahead of the
// rule (#399): the weather they feel, their numbers, and the ground they see. The piece that ports
// `objective-hazards.ts` adds the rest here (its zones, warnings and strikes), and the rule in
// ObjectiveHazards.cs.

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
