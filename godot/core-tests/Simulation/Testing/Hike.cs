using Everest.Simulation;

namespace Everest.Simulation.Testing;

/// <summary>A hike on the test ridge: the clock, the body and the ridge, in that order, played
/// through <see cref="Simulation.Expedition"/>, on the ridge's made-up body numbers or on the
/// game's. Only tests use it.</summary>
public sealed class Hike
{
    /// <summary>A hike from a scenario's start, in the <paramref name="cold"/> if it's given (#272).</summary>
    public Hike(Scenario start, BodyNumbers? numbers = null, ColdSense? cold = null)
    {
        Body = new Body(numbers ?? TestRidge.Numbers, Clock, Ridge, Ridge, cold);
        Expedition = Expedition.Start(start, [Clock, Body, Ridge]);
    }

    /// <summary>A hike on from a save, in the <paramref name="cold"/> if it's given (#272).</summary>
    public Hike(ExpeditionSave start, BodyNumbers? numbers = null, ColdSense? cold = null)
    {
        Body = new Body(numbers ?? TestRidge.Numbers, Clock, Ridge, Ridge, cold);
        Expedition = Expedition.Resume(start, [Clock, Body, Ridge]);
    }

    public MountainClock Clock { get; } = new(TestRidge.Compression);

    public TestRidge Ridge { get; } = new();

    public Body Body { get; }

    public Expedition Expedition { get; }

    /// <summary>A hike with these climbers on a ridge that rises <paramref name="climbing"/> metres a
    /// second of play.</summary>
    public static Hike On(IReadOnlyList<RidgeStart> climbers, double climbing = 0, BodyNumbers? numbers = null, ColdSense? cold = null) =>
        new(TestRidge.Scenario(1, climbers, climbing), numbers, cold);

    /// <summary>Plays <paramref name="hours"/> of the mountain's time, a second of play each, with
    /// <paramref name="actions"/> in the first step.</summary>
    public void Hours(double hours, IReadOnlyList<GameAction>? actions = null)
    {
        Expedition.Advance(actions ?? []);
        for (var step = 1; step < hours * SimulationClock.StepsPerSecond; step += 1)
        {
            Expedition.Advance();
        }
    }

    public double Stride(string id) => Ridge.Climber(id).Stride;
}
