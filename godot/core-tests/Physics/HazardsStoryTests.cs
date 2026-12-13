using System.Text.Json;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>The clock, the hazards and the physics, in the game's order, on the story's numbers
/// (hazards.story.test.ts).</summary>
internal sealed class Icefall
{
    /// <summary>The story's own numbers, not the game's: a mountain hour in six minutes of play, and
    /// a serac that goes about once in half an hour under it before dawn, five times as often at
    /// 14:00.</summary>
    public const double Compression = 10;

    public static readonly HazardOdds SeracOdds = new(Rate: 2, Warmth: 5, Snow: 1, Wind: 1, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0);

    public static readonly HazardSettings Settings = new(
        new Dictionary<HazardKind, HazardOdds>
        {
            [HazardKind.Serac] = SeracOdds,
            [HazardKind.Avalanche] = SeracOdds,
            [HazardKind.Crevasse] = SeracOdds,
            [HazardKind.Cornice] = SeracOdds,
        },
        new WarmthHours(From: 6, Peak: 14, Until: 20),
        new SunShares(Cloud: 0.5, Snow: 0),
        new HazardTraining(Crack: 5));

    /// <summary>A serac that cracks on the first step anyone is under it, and comes down ten
    /// mountain seconds later: a second of play, half a metre up a 40° slope.</summary>
    public static readonly HazardSettings Cracking = Settings with
    {
        Kinds = new Dictionary<HazardKind, HazardOdds>(Settings.Kinds)
        {
            [HazardKind.Serac] = SeracOdds with { Rate = 100_000, Warmth = 1, Warning = 10 },
        },
    };

    /// <summary>A rope up the 40° slope of <see cref="TestMountain.Slope"/>, from 10 m up it to
    /// 30 m up, a metre slack, and a serac above the middle of it.</summary>
    public static readonly RopeLayout Fixed = new("fixed", TestMountain.UpTheSlope(10), TestMountain.UpTheSlope(30), 21);

    public static readonly HazardZone Serac = new("serac", HazardKind.Serac, TestMountain.UpTheSlope(15), TestMountain.UpTheSlope(25));

    public static readonly Point Lower = TestMountain.Slope.Terrain.Point(Fixed.From);

    public Icefall(Scenario scenario, HazardSettings? settings = null)
    {
        Hazards = new ObjectiveHazards(settings ?? Settings, Clock, Physics);
        Expedition = Expedition.Start(scenario, Rules);
    }

    public MountainClock Clock { get; } = new(Compression);

    public SlopePhysics Physics { get; } = new(TestMountain.Calm);

    public ObjectiveHazards Hazards { get; }

    public Expedition Expedition { get; }

    public static Scenario ScenarioOf(double seed, string time, SlopeLayout layout) =>
        new(
            seed,
            [.. layout.Climbers.Select(climber => climber.Id)],
            new Dictionary<string, JsonElement>
            {
                [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", time)),
                [ObjectiveHazards.RuleName] = ObjectiveHazards.StartState(new HazardStart(HazardWeather.Clear, [Serac])),
                [SlopePhysics.RuleName] = SlopePhysics.StartState(layout),
            });

    public IReadOnlyList<IRule> Rules => [Clock, Hazards, Physics];

    public void Play(int steps, IReadOnlyList<GameAction>? actions = null)
    {
        Expedition.Advance(actions ?? []);
        for (var step = 1; step < steps; step += 1)
        {
            Expedition.Advance();
        }
    }

    /// <summary>The debrief: the same climb played again from the save, with no screen.</summary>
    public Icefall Debrief()
    {
        var save = Expedition.Save();
        var again = new Icefall(save.Scenario);
        new HeadlessRunner(again.Expedition, new ActionLog(save.Actions)).Play(save.Step);
        return again;
    }
}

public class TwoClimbersRestUnderASeracInTheAfternoonOneClippedToTheRopeTests
{
    private static readonly Icefall Played = Play();

    private static Icefall Play()
    {
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", TestMountain.UpTheSlope(20)), new ClimberLayout("boris", TestMountain.UpTheSlope(22))],
            [Icefall.Fixed]);
        var icefall = new Icefall(Icefall.ScenarioOf(3, "14:00", layout));
        icefall.Play(1, [Clip("anna", Cowstail.Second)]);
        while (icefall.Hazards.Strikes.Count == 0 && icefall.Expedition.Seconds < 600)
        {
            icefall.Play(1);
        }
        icefall.Play(400);
        return icefall;
    }

    [Fact]
    public void TheSeracComesDownOnBothOfThem()
    {
        var strike = Assert.Single(Played.Hazards.Strikes);
        Assert.Equal("serac", strike.Zone);
        Assert.Equal(["anna", "boris"], strike.Climbers);
    }

    [Fact]
    public void TheRopeHoldsTheOneClippedToItAtItsAnchorBelow()
    {
        var anna = Played.Physics.Climber("anna");

        Assert.Single(anna.Falls);
        Assert.True(Distance(new Point(anna.X, anna.Y), Icefall.Lower) <= 0.5 + TestMountain.Settings.Cowstail + 0.01);
    }

    [Fact]
    public void TheOtherFallsToTheFootOfTheSlope()
    {
        var boris = Played.Physics.Climber("boris");

        Assert.Single(boris.Falls);
        Assert.False(boris.Falling);
        Expect.Close(0, boris.Y, 6);
    }

    [Fact]
    public void TheDebriefReplaysItExactlyFromTheSave()
    {
        var again = Played.Debrief();

        Expect.SameJson(Played.Hazards.Strikes, again.Hazards.Strikes);
        Expect.SameJson(Played.Expedition.Save(), again.Expedition.Save());
    }
}

public class TheSeracCracksOverTwoClimbersAndTheOneNearItsEdgeWalksClearTests
{
    private static readonly (Icefall Icefall, HazardKind? Warned) Played = Play();

    private static (Icefall, HazardKind?) Play()
    {
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", TestMountain.UpTheSlope(24.8)), new ClimberLayout("boris", TestMountain.UpTheSlope(20))]);
        var icefall = new Icefall(Icefall.ScenarioOf(1, "14:00", layout), Icefall.Cracking);
        icefall.Play(1);
        var warned = icefall.Hazards.WarningAt(icefall.Physics.Along("anna"));
        icefall.Play(25, [Walk("anna", Direction.Right)]);
        return (icefall, warned);
    }

    [Fact]
    public void TheCrackWarnsWhoeverIsUnderIt()
    {
        Assert.Equal(HazardKind.Serac, Played.Warned);
    }

    [Fact]
    public void TheIceComesDownOnTheOneWhoStayedAndSparesTheOneWhoGotClear()
    {
        var icefall = Played.Icefall;
        var strike = Assert.Single(icefall.Hazards.Strikes);
        Assert.Equal("serac", strike.Zone);
        Assert.Equal(["boris"], strike.Climbers);
        var anna = icefall.Physics.Climber("anna");
        Assert.False(anna.Falling);
        Assert.Empty(anna.Falls);
        Assert.True(icefall.Physics.Climber("boris").Falling);
    }
}

public class CrossingUnderTheSeracBeforeDawnIsSaferThanInTheAfternoonTests
{
    /// <summary>Of 60 expeditions, how many lose a climber's footing to the serac as they walk up
    /// through it from below, starting at <paramref name="time"/>.</summary>
    private static int Caught(string time)
    {
        var layout = TestMountain.Slope.Layout([new ClimberLayout("anna", TestMountain.UpTheSlope(12))]);
        var caught = 0;
        for (var seed = 1; seed <= 60; seed += 1)
        {
            var icefall = new Icefall(Icefall.ScenarioOf(seed, time, layout));
            icefall.Play(800, [Walk("anna", Direction.Right)]);
            caught += icefall.Hazards.Strikes.Count > 0 ? 1 : 0;
        }
        return caught;
    }

    [Fact]
    public void FarFewerAreCaughtAt0400ThanAt1400OnTheSameSeeds()
    {
        var dawn = Caught("04:00");
        var afternoon = Caught("14:00");

        Assert.True(dawn > 0);
        Assert.True(afternoon > 2 * dawn);
    }
}
