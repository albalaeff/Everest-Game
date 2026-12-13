using Everest.Simulation;

namespace Everest.Physics.Testing;

/// <summary>What the physics' story tests share beyond <see cref="Climb"/> (#415). Only tests use
/// it.</summary>
public static class Story
{
    /// <summary>The steps in <paramref name="seconds"/>.</summary>
    public static int Steps(double seconds) => (int)JsMath.Round(seconds * SimulationClock.StepsPerSecond);

    /// <summary>A walk across the glacier, its <paramref name="share"/> of the walk, as far as
    /// <paramref name="to"/> (#338).</summary>
    public static GameAction Across(string climber, double share, double to) => new Across(climber, share, to);

    public static GameAction Haul(string climber, bool held) => new Haul(climber, held);

    /// <summary>A swing of <paramref name="tool"/> at a point, with no hand named unless
    /// <paramref name="hand"/> says.</summary>
    public static GameAction Swing(string climber, double x, double y, ToolKind tool = ToolKind.IceAxe, Hand? hand = null) =>
        new Tool(climber, tool, x, y, hand);
}
