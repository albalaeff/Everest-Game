namespace Everest.Simulation;

// The jolts' types: the ground they see, which other parts of the core meet them by, ported ahead
// of the rule (#399); and, with the rule in Jolts.cs (#411), their kinds, numbers, zones, warnings
// and jolts.

/// <summary>
/// The ground as the jolts see it: who's on it, where, whether they stand on a ladder, how a jolt
/// would unbalance them, and a way to slip them. The slope physics is it in the game; the core
/// can't import the physics, so it knows only this (docs/conventions.md → Modules).
/// </summary>
public interface IJoltGround
{
    /// <summary>Every living climber on the ground, in the scenario's order.</summary>
    IReadOnlyList<string> Climbers { get; }

    /// <summary>How far along the ground a climber is, in metres.</summary>
    double Along(string climber);

    /// <summary>Whether a climber stands on a ladder.</summary>
    bool OnALadder(string climber);

    /// <summary>The share of a jolt's chance that slips a climber now: nought where nothing
    /// slips.</summary>
    double Unsteadiness(string climber);

    /// <summary>Slips a climber on this step, from where they stand: their rope holds them if
    /// clipped.</summary>
    void Upset(string climber, int step);
}

/// <summary>What jolts a climber off balance, which they can't prevent but can see coming (#197): a
/// gust of wind across the slope, and a lashed ladder twisting under whoever is on it.</summary>
public enum JoltKind
{
    Gust,
    Twist,
}

/// <summary>How one kind of jolt goes: its numbers, handed in from the knowledge base.</summary>
/// <param name="Rate">How many times an hour it comes on a stretch with someone on it, in the cold
/// of the night.</param>
/// <param name="Warmth">How many times the rate it is at the warmest hour of a sunny day.</param>
/// <param name="Snow">How many times the rate it is while snow falls.</param>
/// <param name="Wind">How many times the rate it is in a strong wind.</param>
/// <param name="Warning">How many of the mountain's seconds pass between its first sign, the snow
/// streaming or the creak and first sway, and its coming.</param>
/// <param name="Slip">The chance it slips a climber on the move where a slip can happen, at a
/// sure-footedness of 1: less one braced standing still, and nought where nothing slips
/// (<see cref="IJoltGround.Unsteadiness"/>).</param>
public sealed record JoltOdds(double Rate, double Warmth, double Snow, double Wind, double Warning, double Slip);

/// <summary>The jolts' numbers (docs/conventions.md → Data, not literals): each kind's, and the
/// day's warmth, which they share with the hazards.</summary>
/// <param name="Kinds">Each kind's odds: every kind has them.</param>
public sealed record JoltSettings(IReadOnlyDictionary<JoltKind, JoltOdds> Kinds, WarmthHours Warmth, SunShares Sun);

/// <summary>A stretch of the ground a jolt comes on, in metres along it, both ends in: the open
/// slope a gust blows over, or a lashed ladder's, from end to end, which twists under whoever is on
/// it. A record, so that saves keep it as plain data.</summary>
public sealed record JoltZone(string Id, JoltKind Kind, double From, double To);

/// <summary>What a scenario sets: the weather, and the stretches jolts come on.</summary>
public sealed record JoltStart(HazardWeather Weather, IReadOnlyList<JoltZone> Zones);

/// <summary>A zone's jolt on its way: its first sign came on the step <c>Began</c>, and it comes on
/// <c>Comes</c>.</summary>
public sealed record JoltWarning(string Zone, JoltKind Kind, int Began, int Comes);

/// <summary>A jolt that came: when, on the mountain's clock too, whom it caught, and whom of them
/// it slipped.</summary>
/// <param name="TimeOfDay">The mountain's seconds since midnight.</param>
public sealed record Jolt(
    string Zone,
    JoltKind Kind,
    int Step,
    double TimeOfDay,
    IReadOnlyList<string> Caught,
    IReadOnlyList<string> Slipped);
