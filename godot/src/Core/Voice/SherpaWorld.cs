using System.Collections.Generic;
using Everest.Agents;
using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Voice;

/// <summary>A climber as Pemba's voice sees them: off their feet, dead, on a ladder, their falls,
/// hanging on the rope, hauling, what they do for a casualty and whom they carry (today's
/// `ClimberView`, the parts of it the voice reads).</summary>
public sealed record VoiceClimber
{
    public bool Falling { get; init; }

    public bool Dead { get; init; }

    public string? Ladder { get; init; }

    public IReadOnlyList<Fall> Falls { get; init; } = [];

    public bool Hanging { get; init; }

    public bool Hauling { get; init; }

    public Helping? Helping { get; init; }

    public string? Carrying { get; init; }

    public static VoiceClimber Of(ClimberView view) => new()
    {
        Falling = view.Falling,
        Dead = view.Dead,
        Ladder = view.Ladder,
        Falls = view.Falls,
        Hanging = view.Hanging,
        Hauling = view.Hauling,
        Helping = view.Helping,
        Carrying = view.Carrying,
    };
}

/// <summary>
/// What Pemba's voice reads of the climb (today's `SherpaWorld`): his agent's view, his climber and
/// the player's, where they are, the part of the route the player is in, the hour, the coach's tip on
/// the screen, whose warnings are his cues too, the first aid a climber is due, and the sky.
/// </summary>
public interface ISherpaWorld
{
    SherpaView Sherpa { get; }

    VoiceClimber Pemba { get; }

    VoiceClimber Player { get; }

    /// <summary>How far along the ground the player is, and how far Pemba is.</summary>
    double Along { get; }

    double PembaAlong { get; }

    /// <summary>The part of the route the player is in, by its id in the section's file.</summary>
    string? Part { get; }

    /// <summary>Whether the player is in a serac's zone.</summary>
    bool UnderSeracs { get; }

    /// <summary>Whether first light has come: the peaks light up before the ice warms.</summary>
    bool FirstLight { get; }

    /// <summary>The time as the climb's clock writes it.</summary>
    string Clock { get; }

    /// <summary>The coach's tip on the screen now, or none.</summary>
    CoachTip? Tip { get; }

    /// <summary>The weather the sky is turning to, or the weather of the hour while it's steady.</summary>
    HazardWeather Sky { get; }

    /// <summary>The first aid a climber is due next, or none (#241).</summary>
    AidKind? AidDue(string climber);
}

/// <summary>A line he says: its cue, its text's name in content/sherpa.json, its words, and whether
/// it cuts in at once.</summary>
public sealed record SherpaLine(string Cue, string Name, string Words, bool Urgent);
