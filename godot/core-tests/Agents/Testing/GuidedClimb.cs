using System.Text.Json;
using Everest.Physics;
using Everest.Physics.Testing;
using Everest.Simulation;

namespace Everest.Agents.Testing;

/// <summary>
/// A guided climb for the agents' tests: a Sherpa among the slope physics, the hazards and the
/// mountain's clock, played through <see cref="Simulation.Expedition"/> on a seed, on a test mountain's
/// ground and numbers, and the actions a test sends his clients. Its numbers are made up, and it isn't
/// game code: only tests use it.
/// </summary>
public sealed class GuidedClimb
{
    /// <summary>The Sherpa leads 3 to 6 m ahead, waits for a client 10 m behind, follows 2 to 3 m back,
    /// goes past one ahead who has stood half a mountain minute, rests a mountain minute with a
    /// client he pulled out, hauls from 3 m, and kneels within 1.5 m of a casualty (#241).</summary>
    public static readonly SherpaSettings Numbers = new(
        Lead: new SherpaReach(3, 6),
        Wait: 10,
        Behind: new SherpaReach(2, 3),
        Rest: 60,
        Pass: 30,
        Reach: 3,
        Aid: 1.5);

    /// <summary>No hazard goes of itself; a staged one cracks for a minute of the mountain's: six seconds
    /// of play.</summary>
    public static readonly HazardSettings Quiet = QuietHazards();

    /// <summary>A step is half a mountain second.</summary>
    public const double Compression = 10;

    /// <summary>A climb from a layout's start with its hazards, none unless it says, and a Sherpa.</summary>
    public GuidedClimb(SlopeLayout layout, SherpaStart sherpa, HazardStart? hazards = null, SlopeSettings? settings = null, double seed = 1, HazardSettings? odds = null)
    {
        (Physics, Clock, Hazards, Sherpa) = Rules(settings, odds);
        var start = new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "03:00")),
            [Agents.Sherpa.RuleName] = Agents.Sherpa.StartState(sherpa),
            [ObjectiveHazards.RuleName] = ObjectiveHazards.StartState(hazards ?? new HazardStart(HazardWeather.Clear, [])),
            [SlopePhysics.RuleName] = SlopePhysics.StartState(layout),
        };
        Expedition = Expedition.Start(
            new Scenario(seed, [.. layout.Climbers.Select(climber => climber.Id)], start, [sherpa.Climber]),
            [Clock, Sherpa, Hazards, Physics]);
    }

    /// <summary>A climb on from a save, on the test mountain's calm numbers unless it says otherwise.</summary>
    public GuidedClimb(ExpeditionSave start, SlopeSettings? settings = null)
    {
        (Physics, Clock, Hazards, Sherpa) = Rules(settings);
        Expedition = Expedition.Resume(start, [Clock, Sherpa, Hazards, Physics]);
    }

    public SlopePhysics Physics { get; }

    public ObjectiveHazards Hazards { get; }

    public MountainClock Clock { get; }

    public Sherpa Sherpa { get; }

    public Expedition Expedition { get; }

    public static GameAction Walk(string climber, Direction direction) => new Walk(climber, direction);

    /// <summary>The steps in <paramref name="seconds"/>.</summary>
    public static int Steps(double seconds) => (int)(seconds * SimulationClock.StepsPerSecond);

    /// <summary>How far along the ground a climber is.</summary>
    public double Along(string id) => Physics.Along(id);

    /// <summary>Plays <paramref name="steps"/> steps, with <paramref name="actions"/> in the first.</summary>
    public void Play(int steps, IReadOnlyList<GameAction>? actions = null)
    {
        Expedition.Advance(actions ?? []);
        for (var step = 1; step < steps; step += 1)
        {
            Expedition.Advance();
        }
    }

    /// <summary>Plays up to <paramref name="steps"/> steps until <paramref name="done"/> says so: whether
    /// it did.</summary>
    public bool Until(Func<bool> done, int steps)
    {
        for (var step = 0; step < steps && !done(); step += 1)
        {
            Expedition.Advance();
        }
        return done();
    }

    /// <summary>The climb's save as it's stored and sent: through JSON and back.</summary>
    public ExpeditionSave ThroughJson() =>
        JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(Expedition.Save()), JsonState.Options)!;

    private static (SlopePhysics, MountainClock, ObjectiveHazards, Sherpa) Rules(SlopeSettings? settings, HazardSettings? odds = null)
    {
        var physics = new SlopePhysics(settings ?? TestMountain.Calm);
        var clock = new MountainClock(Compression);
        var hazards = new ObjectiveHazards(odds ?? Quiet, clock, physics);
        return (physics, clock, hazards, new Sherpa(Numbers, physics, hazards, clock));
    }

    private static HazardSettings QuietHazards()
    {
        var odds = new HazardOdds(Rate: 0, Warmth: 1, Snow: 1, Wind: 1, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0);
        return new HazardSettings(
            new Dictionary<HazardKind, HazardOdds>
            {
                [HazardKind.Serac] = odds,
                [HazardKind.Avalanche] = odds,
                [HazardKind.Crevasse] = odds,
                [HazardKind.Cornice] = odds,
            },
            new WarmthHours(From: 6, Peak: 14, Until: 20),
            new SunShares(Cloud: 1, Snow: 1),
            new HazardTraining(Crack: 60));
    }
}
