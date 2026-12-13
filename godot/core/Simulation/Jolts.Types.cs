namespace Everest.Simulation;

// The jolts' types that other parts of the core meet them by, ported ahead of the rule (#399):
// the ground they see. The piece that ports `jolts.ts` adds the rest here (their kinds, numbers,
// zones and jolts), and the rule in Jolts.cs.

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
