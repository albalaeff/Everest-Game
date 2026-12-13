using Everest.Replays;
using Everest.Simulation;

namespace Everest.Physics.Testing;

/// <summary>
/// What the same-digit checks share (#408). The particle, the rope, the ladder, the rescue line and
/// the injuries have no tests of their own today: the slope's physics' tests cover them (#414). So
/// their checks play steps of today's game, the same steps in TypeScript and here, and hold what
/// they do to what today's game did, to the last digit: the digests (<see cref="ReplayDigest"/>,
/// the same in both games) of a trace of plain data, a block of entries at a time, so a check says
/// which block first works out otherwise. The digests were recorded once, by playing the same steps
/// in today's TypeScript (<c>src/physics</c>, with the replays' <c>ReplayDigest</c>).
/// </summary>
public static class Recorded
{
    /// <summary>Gravity, in m/s², as the test mountain has it.</summary>
    public const double Gravity = 9.8;

    /// <summary>The snow's friction, as the test mountain has it.</summary>
    public const double Friction = 0.4;

    /// <summary>A step of the clock, in seconds: <c>SimulationClock.STEP_SECONDS</c>.</summary>
    public const double Step = 1.0 / 20;

    /// <summary>A sub-step of a fall, in seconds: the slope's ten a step.</summary>
    public const double Substep = Step / 10;

    /// <summary>The digest of <paramref name="value"/>'s JSON, as today's game takes it.</summary>
    public static string Digest(object value) => ReplayDigest.Of(JsonState.From(value));

    /// <summary>The digests of <paramref name="trace"/>, <paramref name="size"/> entries at a time.</summary>
    public static string[] Blocks(IReadOnlyList<object> trace, int size)
    {
        var digests = new List<string>();
        for (var start = 0; start < trace.Count; start += size)
        {
            digests.Add(Digest(trace.Skip(start).Take(size).ToArray()));
        }
        return [.. digests];
    }
}
