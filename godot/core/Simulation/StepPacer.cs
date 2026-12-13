namespace Everest.Simulation;

/// <summary>
/// Turns real time into whole steps, which is what makes the game real-time: a slow PC at 30
/// frames a second and a fast one at 144 take the same steps a second. The game and the room
/// server each tell it how much real time went by, because the core never reads a clock
/// (docs/conventions.md → Time and chance).
/// </summary>
/// <param name="maxSteps">The most one call gives, so a game back from a long stall doesn't freeze.</param>
public sealed class StepPacer(int maxSteps)
{
    /// <summary>Steps owed, a fraction of one once <see cref="Due"/> has taken the whole ones.</summary>
    private double _behind;

    /// <summary>How many steps to take now that <paramref name="realSeconds"/> more have gone by. A
    /// clock that ran back counts as no time.</summary>
    public int Due(double realSeconds)
    {
        _behind += Math.Max(realSeconds, 0) * SimulationClock.StepsPerSecond;
        var steps = Math.Floor(_behind);
        _behind -= steps;
        return (int)Math.Min(steps, maxSteps);
    }

    /// <summary>How far the next step has come, from 0 up to 1: the picture draws between two steps.</summary>
    public double Progress => _behind;
}
