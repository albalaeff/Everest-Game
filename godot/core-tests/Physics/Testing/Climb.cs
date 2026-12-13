using System.Text.Json;
using Everest.Simulation;

namespace Everest.Physics.Testing;

/// <summary>
/// A climb for the physics' tests: the slope physics played through <see cref="Simulation.Expedition"/>,
/// on a seed, and the actions a test sends it. Only tests use it.
/// </summary>
public sealed class Climb
{
    private readonly ISoftness _softness;

    /// <summary>A climb from a layout's start, its snow as soft as <paramref name="softness"/> says,
    /// or frozen hard.</summary>
    public Climb(SlopeSettings settings, SlopeLayout start, double seed = 1, ISoftness? softness = null)
    {
        _softness = softness ?? Snowpack.Frozen;
        Physics = new SlopePhysics(settings, _softness);
        Expedition = Simulation.Expedition.Start(TestMountain.Scenario(seed, start), [Physics]);
    }

    /// <summary>A climb on from a save.</summary>
    public Climb(SlopeSettings settings, ExpeditionSave start, ISoftness? softness = null)
    {
        _softness = softness ?? Snowpack.Frozen;
        Physics = new SlopePhysics(settings, _softness);
        Expedition = Simulation.Expedition.Resume(start, [Physics]);
    }

    public SlopePhysics Physics { get; }

    public Expedition Expedition { get; }

    public static GameAction Walk(string climber, Direction direction) => new Walk(climber, direction);

    public static GameAction Clip(string climber, Cowstail cowstail) => new Clip(climber, cowstail);

    public static GameAction Unclip(string climber, Cowstail cowstail) => new Unclip(climber, cowstail);

    public static GameAction Jumar(string climber, bool held) => new Jumar(climber, held);

    public static double Distance(Point from, Point to) =>
        Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));

    /// <summary>The climb's save as it's stored and sent: through JSON and back.</summary>
    public ExpeditionSave ThroughJson() =>
        JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(Expedition.Save()), JsonState.Options)!;

    /// <summary>The same climb from here on, on other numbers: a gust, say, that makes every step a
    /// slip.</summary>
    public Climb Under(SlopeSettings settings) => new(settings, Expedition.Save(), _softness);

    /// <summary>Plays <paramref name="steps"/> steps, with <paramref name="actions"/> in the
    /// first.</summary>
    public void Play(int steps, IReadOnlyList<GameAction>? actions = null)
    {
        Expedition.Advance(actions ?? []);
        for (var step = 1; step < steps; step += 1)
        {
            Expedition.Advance();
        }
    }

    /// <summary>One step of walking, then still: one chance to slip.</summary>
    public void Step(string climber, Direction direction, IReadOnlyList<GameAction>? first = null)
    {
        Play(1, [.. first ?? [], Walk(climber, direction)]);
        Play(1, [Walk(climber, Direction.Stop)]);
    }
}
