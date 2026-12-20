using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Agents.Testing;
using Everest.Physics;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Agents.Testing.GuidedClimb;

namespace Everest.Agents.Tests;

/// <summary>What sherpa.story.test.ts's stories share: Anna, a client, and Pemba, her Sherpa, on the
/// flat or at a crevasse's long ladder.</summary>
internal static class Guided
{
    /// <summary>The camp the flat's climbs are bound for: its last ten metres.</summary>
    public static readonly SherpaStretch Arrival = new(90, 100);

    /// <summary>Flat to a crevasse 8 m wide and 30 m deep, from x = 20 to 28, and flat beyond to x = 60: its
    /// near lip is 20 m along the ground, its far one 88, and the ground ends at 120.</summary>
    public static readonly IReadOnlyList<Pair> Wide = [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)];

    public static readonly LadderLayout Ladder = new("long", 20, 88);

    /// <summary>A rope fixed along it, from 4 m before it to 4 m past it, a metre slack.</summary>
    public static readonly RopeLayout AlongIt = new("fixed", 16, 92, 17);

    public static GameAction Clip(string climber, Cowstail cowstail) => new Clip(climber, cowstail);

    /// <summary>Anna, a client at 10 m, and Pemba, her Sherpa, at 14, on a hundred metres of flat ground.</summary>
    public static GuidedClimb Flat() =>
        new(
            TestMountain.Flat.Layout([new ClimberLayout("anna", 10), new ClimberLayout("pemba", 14)]),
            new SherpaStart("pemba", ["anna"], Arrival));

    /// <summary>Anna at <paramref name="anna"/> and Pemba at <paramref name="pemba"/>, both short of the wide
    /// crevasse's ladder, and the ladder as <paramref name="ladder"/> lays it.</summary>
    public static GuidedClimb AtTheCrevasse(double anna, double pemba, LadderLayout? ladder = null, SlopeSettings? settings = null) =>
        new(
            new SlopeLayout(
                Wide,
                new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
                [AlongIt],
                [ladder ?? Ladder],
                [new ClimberLayout("anna", anna), new ClimberLayout("pemba", pemba)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(110, 120)),
            settings: settings ?? TestMountain.Calm);

    /// <summary>Anna walks right at half a stride, clipping both cowstails to the rope once it's in reach.</summary>
    public static void AnnaCrosses(GuidedClimb climb)
    {
        climb.Physics.Stride("anna", 0.5);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Until(() => climb.Physics.RopeWithin("anna") is not null, Steps(30));
        climb.Play(1, [Clip("anna", Cowstail.Second), Clip("anna", Cowstail.First), new Jumar("anna", true)]);
    }

    /// <summary>A ladder that breaks under Anna's step past its fifth metre, nearer Pemba's end than hers,
    /// and the numbers that break it at once.</summary>
    public static readonly LadderLayout Breaking = Ladder with { Breaks = 5, Trainees = ["anna"] };

    public static readonly SlopeSettings Creaking = TestMountain.Calm with { LadderBreak = new LadderBreakSettings(1, 600, 0) };
}

public class ASherpaLeadsHisClientTests
{
    [Fact]
    public void WaitsForHisClientToSetOffThenWalksAheadOfThem3To6MAtTheirPace()
    {
        var climb = Guided.Flat();
        climb.Play(Steps(2));
        var before = (Along: climb.Along("pemba"), climb.Sherpa.View.Doing);
        // Anna goes at half his pace: he walks on, waits, walks on.
        climb.Physics.Stride("anna", 0.5);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        var gaps = new List<double>();
        for (var second = 0; second < 40; second += 1)
        {
            climb.Play(Steps(1));
            gaps.Add(climb.Along("pemba") - climb.Along("anna"));
        }

        Expect.Close(14, before.Along, 6);
        Assert.Equal(SherpaDoing.Waiting, before.Doing);
        Assert.True(gaps.Min() >= 2.5);
        Assert.True(gaps.Max() <= 6.1);
        Assert.True(climb.Along("anna") > 25);
    }

    [Fact]
    public void WaitsForAClientWhoStopsButNeverInAHazardsZonePastIt()
    {
        var climb = new GuidedClimb(
            TestMountain.Flat.Layout([new ClimberLayout("anna", 10), new ClimberLayout("pemba", 14)]),
            new SherpaStart("pemba", ["anna"], Guided.Arrival),
            new HazardStart(HazardWeather.Clear, [new HazardZone("seracs", HazardKind.Serac, 16, 30)]));
        climb.Play(Steps(2), [Walk("anna", Direction.Right)]);
        climb.Play(Steps(30), [Walk("anna", Direction.Stop)]);
        var pemba = climb.Physics.Climber("pemba");

        Expect.Close(12, climb.Along("anna"), 0);
        Assert.False(pemba.Moving);
        Assert.True(climb.Along("pemba") > 30);
        Assert.True(climb.Along("pemba") < 31);
        Assert.Equal((SherpaDoing.Waiting, "anna"), (climb.Sherpa.View.Doing, climb.Sherpa.View.Client));
    }

    [Fact]
    public void FallsInBehindAClientWhoGoesAheadOfHim()
    {
        var climb = Guided.Flat();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(2));
        // Pemba tires: he walks at half her pace, and she overtakes him.
        climb.Physics.Stride("pemba", 0.5);
        climb.Play(Steps(30));
        var behind = climb.Along("anna") - climb.Along("pemba");

        Assert.True(behind > 0);
        Assert.Equal(SherpaDoing.Following, climb.Sherpa.View.Doing);
    }

    [Fact]
    public void GoesPastAClientWhoWentAheadOfHimAndStandsStillAWhileAndLeadsAgain197()
    {
        var climb = Guided.Flat();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(2));
        climb.Physics.Stride("pemba", 0.5);
        climb.Play(Steps(30));
        var following = climb.Sherpa.View.Doing;
        climb.Physics.Stride("pemba", 1);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var waited = climb.Until(() => climb.Sherpa.View.Doing == SherpaDoing.Passing, Steps(20));
        var stood = climb.Physics.Climber("anna").Moving;
        var passed = climb.Until(() => climb.Along("pemba") > climb.Along("anna"), Steps(20));
        climb.Play(Steps(5));

        Assert.Equal(SherpaDoing.Following, following);
        Assert.True(waited);
        Assert.False(stood);
        Assert.True(passed);
        Assert.True(climb.Along("pemba") - climb.Along("anna") >= 3);
        Assert.Equal(SherpaDoing.Leading, climb.Sherpa.View.Doing);
    }

    [Fact]
    public void StopsInTheCampTheClimbIsBoundFor()
    {
        var climb = Guided.Flat();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(120));

        Assert.True(climb.Along("pemba") >= Guided.Arrival.From);
        Assert.True(climb.Along("pemba") < Guided.Arrival.To);
        Assert.False(climb.Physics.Climber("pemba").Moving);
    }
}

public class ASherpaAtALadderTests
{
    [Fact]
    public void CrossesFirstClippedInAndHoldsItsLineTautFromTheFarEndUntilHisClientIsOver()
    {
        var climb = Guided.AtTheCrevasse(12, 17);
        Guided.AnnaCrosses(climb);
        var crossed = climb.Until(() => climb.Along("pemba") >= 88 && !climb.Physics.Climber("pemba").Moving, Steps(40));
        var holding = (View: climb.Sherpa.View, Pemba: climb.Physics.Climber("pemba"));
        var annaOn = climb.Until(() => climb.Physics.Climber("anna").Ladder == "long", Steps(40));
        var whileShe = climb.Sherpa.View;
        climb.Until(() => climb.Along("anna") >= 88 && climb.Physics.Climber("anna").Ladder is null, Steps(60));
        climb.Play(Steps(3));

        Assert.True(crossed);
        Assert.Equal((SherpaDoing.Holding, "long", "anna"), (holding.View.Doing, holding.View.Ladder, holding.View.Client));
        Assert.Equal((true, "fixed", "fixed"), (holding.Pemba.HaulHeld, holding.Pemba.First, holding.Pemba.Second));
        Assert.True(annaOn);
        Assert.Equal((SherpaDoing.Holding, "long"), (whileShe.Doing, whileShe.Ladder));
        Assert.False(climb.Physics.Climber("pemba").HaulHeld);
        Assert.True(climb.Along("pemba") > 88.5);
    }

    [Fact]
    public void GoesToTheLipOfALadderThatsDownHoldsItsRopeThereHaulsItBackUpWithHisClientAndCrossesFirst228()
    {
        // The ladder broke as the climb began, and hangs from its far end.
        var start = Guided.AtTheCrevasse(12, 17).Expedition.Save();
        var physics = JsonNode.Parse(start.Rules[SlopePhysics.RuleName].GetRawText())!.AsObject();
        physics["ladders"] = JsonSerializer.SerializeToNode<LadderLayout[]>(
            [Guided.Ladder with { Breaks = 2, Broke = 0, Free = LadderEnd.Start }],
            JsonState.Options);
        var rules = new Dictionary<string, JsonElement>(start.Rules)
        {
            [SlopePhysics.RuleName] = JsonState.Parse(physics.ToJsonString()),
        };
        var climb = new GuidedClimb(start with { Rules = rules });
        climb.Physics.Stride("anna", 0.5);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        // Anna stops 2 m short of its lip, within the haul's reach of it.
        climb.Until(() => climb.Along("anna") >= 18, Steps(30));
        climb.Play(Steps(4), [Walk("anna", Direction.Stop)]);
        var alone = (Along: climb.Along("pemba"), View: climb.Sherpa.View);
        var pemba = climb.Physics.Climber("pemba");
        climb.Play(Steps(10));
        var stillDown = climb.Physics.LadderCondition("long");
        climb.Play(1, [new Haul("anna", true)]);
        var set = climb.Until(() => climb.Physics.LadderCondition("long") == LadderCondition.Whole, Steps(30));
        climb.Play(1, [new Haul("anna", false), Walk("anna", Direction.Right)]);
        climb.Play(Steps(25));

        Assert.True(alone.Along > 19);
        Assert.True(alone.Along <= 20);
        Assert.Equal(SherpaDoing.Raising, alone.View.Doing);
        Assert.Equal(((string?)null, false, true), (pemba.Ladder, pemba.Falling, pemba.HaulHeld));
        // Alone, he can't lift it.
        Assert.Equal(LadderCondition.Broken, stillDown);
        Assert.True(set);
        // Across, he holds its line for Anna.
        Expect.Close(88, climb.Along("pemba"), 6);
        Assert.Equal((SherpaDoing.Holding, "long"), (climb.Sherpa.View.Doing, climb.Sherpa.View.Ladder));
    }
}

public class ASherpaAndAClientOnTheRopeTests
{
    [Fact]
    public void HaulsOutAClientHangingUnderALadderThatBrokeNearHisEndThenRestsWithThem()
    {
        // The ladder breaks under Anna's step past its fifth metre, nearer Pemba's end than hers.
        var climb = Guided.AtTheCrevasse(12, 17, Guided.Breaking, Guided.Creaking);
        Guided.AnnaCrosses(climb);
        var broke = climb.Until(() => climb.Physics.Climber("anna").Hanging, Steps(80));
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var hauling = climb.Until(() => climb.Physics.Climber("pemba").Hauling, Steps(20));
        var rescue = climb.Sherpa.View;
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(120));
        climb.Play(Steps(3));
        var resting = (View: climb.Sherpa.View, Pemba: climb.Physics.Climber("pemba"));
        climb.Play(Steps(7));

        Assert.True(broke);
        Assert.True(hauling);
        Assert.Equal((SherpaDoing.Rescuing, "anna"), (rescue.Doing, rescue.Client));
        Assert.True(out_);
        var fall = climb.Physics.Climber("anna").Falls[^1];
        Assert.Equal((true, true), (fall.Broke, fall.Pulled));
        Assert.Equal((SherpaDoing.Resting, "anna"), (resting.View.Doing, resting.View.Client));
        Assert.True(resting.View.RestLeft > 0);
        Assert.False(resting.Pemba.Moving);
        // A mountain minute later, the rest is over: he leads on.
        Assert.NotEqual(SherpaDoing.Resting, climb.Sherpa.View.Doing);
    }
}

public class ASherpaHaulingFromWhereHeCanStand239Tests
{
    [Fact]
    public void ComesBackToTheLipOfALadderThatBrokeNearHisEndStopsShortOfItAndHaulsHisClientOutFromThere()
    {
        // Pemba 3.5 m past the far lip, as when he leads; the ladder breaks under Anna's step past
        // its fifth metre, nearer his end than hers.
        var climb = Guided.AtTheCrevasse(12, 91.5, Guided.Breaking, Guided.Creaking);
        Guided.AnnaCrosses(climb);
        var broke = climb.Until(() => climb.Physics.Climber("anna").Hanging, Steps(80));
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var hauling = climb.Until(() => climb.Physics.Climber("pemba").Hauling, Steps(40));
        var from = climb.Along("pemba");
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(120));

        Assert.True(broke);
        Assert.True(hauling);
        // He never steps onto the broken ladder: he hauls from the ground by its end.
        Assert.True(from > 88);
        Assert.True(from <= 89);
        Assert.True(out_);
        var fall = climb.Physics.Climber("anna").Falls[^1];
        Assert.Equal((true, true), (fall.Broke, fall.Pulled));
    }

    [Fact]
    public void HaulsOutAClientWhoSlippedOffTheMiddleOfALadderThatStandsFromItsEndOnHisSideAndTheyComeUpThere()
    {
        // Anna half way over the 8 m ladder, more than the haul's 3 m from both lips, Pemba across
        // it and holding its line; then its rungs ice over, and her next step slips.
        var calm = Guided.AtTheCrevasse(12, 17);
        Guided.AnnaCrosses(calm);
        var half = calm.Until(() => calm.Physics.Climber("anna").X >= 24, Steps(120));
        var icy = new GuidedClimb(calm.Expedition.Save(), TestMountain.IcyLadders);
        var slipped = icy.Until(() => icy.Physics.Climber("anna").Hanging, Steps(20));
        var at = icy.Physics.Climber("anna").X;
        icy.Play(1, [Walk("anna", Direction.Stop)]);
        var hauling = icy.Until(() => icy.Physics.Climber("pemba").Hauling, Steps(40));
        var out_ = icy.Until(() => !icy.Physics.Climber("anna").Falling, Steps(200));
        var anna = icy.Physics.Climber("anna");

        Assert.True(half);
        Assert.True(slipped);
        Assert.True(at > 23);
        Assert.True(at < 25);
        Assert.True(hauling);
        Assert.Null(icy.Physics.Climber("pemba").Ladder);
        Assert.True(out_);
        // Up at the far lip, by him, on the ground: not back on the rung.
        Assert.Equal(((string?)null, false), (anna.Ladder, anna.Dead));
        Expect.Close(28, anna.X, 1);
        Expect.Close(88, icy.Along("anna"), 1);
        var fall = anna.Falls[^1];
        Assert.Equal((true, true), (fall.Held, fall.Pulled));
    }
}

public class ASherpaOnALadderHisClientStepsOnto256Tests
{
    [Fact]
    public void HoldsTheHaulOnlyFromTheGroundOffTheRungsFirstThenHeHaulsOutTheClientWhoSlippedOffBehindHim()
    {
        // Anna right behind Pemba, at his pace: she steps onto the ladder while he's on it.
        var climb = Guided.AtTheCrevasse(15, 17);
        Guided.AnnaCrosses(climb);
        climb.Physics.Stride("anna", 1);
        var together = climb.Until(
            () => climb.Physics.Climber("anna").Ladder == "long" && climb.Physics.Climber("pemba").Ladder == "long",
            Steps(60));
        climb.Physics.Upset("anna", 0);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var onTheRungs = false;
        var hauling = climb.Until(
            () =>
            {
                var pemba = climb.Physics.Climber("pemba");
                onTheRungs |= pemba.Ladder is not null && pemba.HaulHeld;
                return pemba.Hauling;
            },
            Steps(80));
        var pemba = (View: climb.Physics.Climber("pemba"), Along: climb.Along("pemba"));
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(120));

        Assert.True(together);
        Assert.False(onTheRungs);
        Assert.True(hauling);
        // She hangs against the near wall, so he crossed back and hauls her from its lip.
        Assert.Equal(((string?)null, false), (pemba.View.Ladder, pemba.View.Falling));
        Assert.True(pemba.Along <= 20);
        Assert.True(out_);
        var fall = climb.Physics.Climber("anna").Falls[^1];
        Assert.Equal((true, true), (fall.Held, fall.Pulled));
        Expect.Close(20, climb.Along("anna"), 1);
    }
}

public class ASherpaAtAWallsLadderWhoseRopeBeginsWhereTheLastOneEnds305Tests
{
    /// <summary><see cref="TestMountain.Wall"/>'s wall, 10 m, a ladder up it, and three ropes in a line,
    /// each starting where the last ends: along the flat to the ladder's foot, 20 m along the ground, the
    /// ladder's own to its top, 30 m along it, and on along the ledge. Anna at <paramref name="anna"/>,
    /// Pemba at <paramref name="pemba"/>.</summary>
    private static GuidedClimb AtTheWall(double anna, double pemba) =>
        new(
            TestMountain.Wall.Layout(
                [new ClimberLayout("anna", anna), new ClimberLayout("pemba", pemba)],
                [new RopeLayout("flat", 5, 20, 15.5), new RopeLayout("wall", 20, 30, 10.5), new RopeLayout("ledge", 30, 45, 15.5)],
                [new LadderLayout("ladder", 20, 30)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(50, 60)));

    /// <summary>Anna walks to 16 m and stops there; Pemba leads on up the ladder, and holds its line from
    /// its top. What his cowstails were on, each step he was on the ladder, in the order first seen.</summary>
    private static List<string?> PembaUp(GuidedClimb climb)
    {
        var on = new List<string?>();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Until(() => climb.Along("anna") >= 16, Steps(20));
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        climb.Until(
            () =>
            {
                var pemba = climb.Physics.Climber("pemba");
                if (pemba.Ladder is not null)
                {
                    foreach (var rope in new[] { pemba.First, pemba.Second }.Where(rope => !on.Contains(rope)))
                    {
                        on.Add(rope);
                    }
                }
                return climb.Sherpa.View.Doing == SherpaDoing.Holding;
            },
            Steps(120));
        return on;
    }

    [Fact]
    public void MovesHisCowstailsOntoTheLaddersRopeAtItsFootBeforeHeStepsOnAndClimbsAllOfItOnThatRope()
    {
        var climb = AtTheWall(10, 14);
        var on = PembaUp(climb);
        var pemba = climb.Physics.Climber("pemba");

        Assert.Equal((SherpaDoing.Holding, "ladder"), (climb.Sherpa.View.Doing, climb.Sherpa.View.Ladder));
        Assert.Equal((20.0, 10.0, (string?)null, false), (pemba.X, pemba.Y, pemba.Ladder, pemba.Falling));
        Assert.Equal(["wall"], on);
        Assert.Empty(pemba.Falls);
    }

    [Fact]
    public void PullsAtNothingWhenHisClientSlipsOffTheLadderOnTheRopeBelowItWhichHisEndDoesntHoldSheLandsAtItsFootAndHeComesDownToHer()
    {
        var climb = AtTheWall(10, 14);
        PembaUp(climb);
        // She goes on to the foot on the rope along the flat, and up the ladder without changing
        // ropes, as far as that rope lets her; there her foot slips.
        climb.Play(1,
        [
            Guided.Clip("anna", Cowstail.Second),
            Guided.Clip("anna", Cowstail.First),
            new Jumar("anna", true),
            Walk("anna", Direction.Right),
        ]);
        climb.Until(() => climb.Physics.Climber("anna").X >= 20, Steps(20));
        climb.Play(1, [Walk("anna", Direction.Up)]);
        var stopped = climb.Until(() => climb.Physics.Climber("anna").HeldBack == HeldBack.Rope, Steps(40));
        var stood = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var hauled = false;
        var out_ = climb.Until(
            () =>
            {
                hauled |= climb.Physics.Climber("pemba").Hauling;
                return !climb.Physics.Climber("anna").Falling;
            },
            Steps(10));
        var anna = climb.Physics.Climber("anna");
        var down = climb.Until(() => climb.Along("pemba") <= 21, Steps(60));

        Assert.True(stopped);
        Assert.Equal(("ladder", "flat", "flat"), (stood.Ladder, stood.First, stood.Second));
        Assert.True(stood.Y > 1);
        Assert.True(out_);
        Assert.False(hauled);
        Assert.Equal((20.0, 0.0, (string?)null, false), (anna.X, anna.Y, anna.Ladder, anna.Dead));
        Assert.True(Assert.Single(anna.Falls).Held);
        Assert.True(down);
    }
}

public class ASherpaAndAClientHangingOnAStepOfIce305Tests
{
    private static GuidedClimb ThreeMetresUpTheWall(
        HazardStart? hazards = null, HazardSettings? odds = null, int seed = 1)
    {
        // The wall, 10 m of ice with no ladder, its rope from a metre before its foot to a metre past
        // its lip; Anna at its foot on two tools, Pemba 2 m past its lip, where he waits for her.
        var climb = new GuidedClimb(
            TestMountain.Wall.Layout(
                [new ClimberLayout("anna", 20, Gear: new Gear(true, 2)), new ClimberLayout("pemba", 32)],
                [new RopeLayout("fixed", 19, 31, 12.3)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(50, 60)),
            hazards, seed: seed, odds: odds);
        climb.Play(Steps(5));
        climb.Play(1, [Guided.Clip("anna", Cowstail.First), Guided.Clip("anna", Cowstail.Second), new Jumar("anna", true)]);
        // Six picks, each 1.9 m over her feet, take her 3 m up.
        for (var pick = 0; pick < 6; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            climb.Play(Steps(1.5), [new Tool("anna", ToolKind.IceAxe, 20, y + 1.9), Walk("anna", Direction.Up)]);
        }
        return climb;
    }

    [Fact]
    public void GoesToItsLipAndHaulsHerUpItFromThereHoweverFarBelowItSheHangs()
    {
        var climb = ThreeMetresUpTheWall();
        var climbing = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);
        climb.Play(Steps(2), [Walk("anna", Direction.Stop)]);
        var hung = climb.Physics.Climber("anna");
        var hauling = climb.Until(() => climb.Physics.Climber("pemba").Hauling, Steps(20));
        var from = climb.Along("pemba");
        var rescue = climb.Sherpa.View;
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(60));
        var anna = climb.Physics.Climber("anna");

        Expect.Close(3, climbing.Y, 6);
        Assert.True(hung.Hanging);
        // More than the haul's 3 m below the lip.
        Assert.True(hung.Y < 3);
        Assert.True(hauling);
        // On the ledge at its lip, never down it: a lip's reach short of where she comes up.
        Assert.True(from > 30);
        Assert.True(from < 30.7);
        var pemba = climb.Physics.Climber("pemba");
        Assert.Equal((false, false), (pemba.Lowering, pemba.OnIce));
        Assert.Equal((SherpaDoing.Rescuing, "anna"), (rescue.Doing, rescue.Client));
        Assert.True(out_);
        Assert.Equal((20.0, 10.0, false, false), (anna.X, anna.Y, anna.OnIce, anna.Dead));
        var fall = Assert.Single(anna.Falls);
        Assert.Equal((true, true), (fall.Held, fall.Pulled));
        Assert.Equal(["pemba"], fall.PulledBy!);
    }

    [Theory]
    [InlineData(30.0625, 33, true)]
    [InlineData(33, 36, false)]
    public void ANewHaulWaitsOnlyIfTheCrackingSeracIsInTheWay(double from, double to, bool across)
    {
        // The lip is at 30 m. He braces just short of it, so even ice falling just past the
        // lip can catch him. In the other case he and the lip are on the same safe side.
        // The last pick brings Anna into the lead, 2.9 m above the foot of the wall.
        var collapse = new HazardEvent("collapse", HazardKind.Serac, from, to, from - 22.9, ["anna"]);
        var climb = ThreeMetresUpTheWall(new HazardStart(HazardWeather.Clear, [], [collapse]));
        Assert.Single(climb.Hazards.Warnings);
        Assert.Equal(SherpaDoing.Retreating, climb.Sherpa.View.Doing);
        climb.Physics.Upset("anna", climb.Expedition.Step);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        Assert.True(climb.Until(() => climb.Physics.Climber("anna").Hanging, Steps(1)));
        climb = new GuidedClimb(climb.ThroughJson());
        Assert.True(climb.Until(() => climb.Physics.Climber("pemba").Hauling || climb.Hazards.Strikes.Count > 0, Steps(8)));
        Assert.Equal(!across, climb.Physics.Climber("pemba").Hauling);
        Assert.True(climb.Until(() => climb.Hazards.Strikes.Count > 0, Steps(8)));
        var strike = Assert.Single(climb.Hazards.Strikes);
        Assert.DoesNotContain("pemba", strike.Climbers);
        if (across)
        {
            Assert.True(climb.Along("pemba") > to);
            Assert.True(climb.Physics.Climber("anna").Hanging);
            climb.Play(1);
            Assert.Equal(SherpaDoing.Rescuing, climb.Sherpa.View.Doing);
        }
        Assert.True(climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(60)));
        var fall = Assert.Single(climb.Physics.Climber("anna").Falls);
        Assert.True(fall.Held);
        Assert.Equal(["pemba"], fall.PulledBy!);
    }

    [Fact]
    public void StaysOutsideANaturallyCrackingZoneUntilTheStrikeAndThenHauls()
    {
        // On this seed the tower cracks on the first step, with Pemba beneath it. He
        // clears its far edge while Anna climbs. The zone has no training event or lead.
        var zone = new HazardZone("tower", HazardKind.Serac, 30.0625, 33);
        var kinds = new Dictionary<HazardKind, HazardOdds>(Quiet.Kinds)
        {
            [zone.Kind] = Quiet.Kinds[zone.Kind] with { Rate = 1, Warning = 180 },
        };
        var climb = ThreeMetresUpTheWall(new HazardStart(HazardWeather.Clear, [zone]), Quiet with { Kinds = kinds }, seed: 3038);
        Assert.Equal(0, Assert.Single(climb.Hazards.Warnings).Began);
        Assert.InRange(climb.Along("pemba") - zone.To, double.Epsilon, 0.1);
        Slip(climb);
        ClearUntilImpact(climb, zone);
    }

    [Theory]
    [InlineData(HazardKind.Avalanche, 35, 38)]
    [InlineData(HazardKind.Serac, 30.9, 31.2)]
    public void AnEarlierWarningDoesNotMaskTheIceOverHim(HazardKind kind, double from, double to)
    {
        var first = new HazardEvent("first", kind, from, to, from - 22.8, ["anna"]);
        var ice = new HazardEvent("ice", HazardKind.Serac, 30.0625, 33, 30.0625 - 22.9, ["anna"]);
        var climb = ThreeMetresUpTheWall(new HazardStart(HazardWeather.Clear, [], [first, ice]));
        Assert.Equal(["first", "ice"], climb.Hazards.Warnings.Select(warning => warning.Zone));
        Slip(climb);
        ClearUntilImpact(climb, ice);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeedsTheCrackAtTheSlipOrOnTheWayBeforeHeStartsPulling(bool approaching)
    {
        var climb = ThreeMetresUpTheWall();
        var ice = new HazardEvent("ice", HazardKind.Serac, 30.0625, 33, 0);
        if (!approaching)
        {
            climb.Hazards.StageEvent(ice);
        }
        Slip(climb);
        if (approaching)
        {
            Assert.True(climb.Until(() => climb.Sherpa.View.Doing == SherpaDoing.Rescuing, Steps(1)));
            climb.Hazards.StageEvent(ice);
            climb.Play(1);
            Assert.Equal(SherpaDoing.Rescuing, climb.Sherpa.View.Doing);
        }
        Assert.Single(climb.Hazards.Warnings);
        Assert.False(climb.Physics.Climber("pemba").Hauling);
        ClearUntilImpact(climb, ice);
    }

    private static void Slip(GuidedClimb climb)
    {
        climb.Physics.Upset("anna", climb.Expedition.Step);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        Assert.True(climb.Until(() => climb.Physics.Climber("anna").Hanging, Steps(1)));
    }

    private static void ClearUntilImpact(GuidedClimb climb, HazardZone ice)
    {
        var left = climb.Along("pemba") > ice.To;
        var warning = Assert.Single(climb.Hazards.Warnings, warning => warning.Zone == ice.Id);
        while (climb.Expedition.Step <= warning.Comes)
        {
            climb.Play(1);
            if (left)
            {
                Assert.True(climb.Along("pemba") > ice.To);
            }
            left |= climb.Along("pemba") > ice.To;
            Assert.False(climb.Physics.Climber("pemba").Hauling);
        }
        var strike = Assert.Single(climb.Hazards.Strikes, strike => strike.Zone == ice.Id);
        Assert.Equal(ice is HazardEvent, strike.Training == true);
        Assert.DoesNotContain("pemba", strike.Climbers);
        Assert.True(climb.Physics.Climber("anna").Hanging);
        Assert.True(climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(60)));
        var fall = Assert.Single(climb.Physics.Climber("anna").Falls);
        Assert.True(fall.Held);
        Assert.Equal(["pemba"], fall.PulledBy!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DoesNotDropAnOngoingHaulOrEscapeTheStrikeByHoldingIt(bool resume)
    {
        var climb = ThreeMetresUpTheWall();
        climb.Physics.Upset("anna", climb.Expedition.Step);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        Assert.True(climb.Until(() => climb.Physics.Climber("pemba").Hauling, Steps(20)));

        // This time he was already pulling when the crack sounded.
        climb.Hazards.StageEvent(new HazardEvent("collapse", HazardKind.Serac, 30, 33, 0));
        climb.Play(Steps(1));
        if (resume)
        {
            climb = new GuidedClimb(climb.ThroughJson());
        }
        climb.Play(Steps(4));
        Assert.True(climb.Physics.Climber("pemba").Hauling);
        Assert.True(climb.Until(() => climb.Hazards.Strikes.Count > 0, Steps(2)));
        Assert.Contains("pemba", Assert.Single(climb.Hazards.Strikes).Climbers);
    }

    [Fact]
    public void ComesDownTheStepToItsFootForOneWhoHangsLowOnItBetweenTwoRopesTheOneBelowLettingHerNoHigherAndHelpsHerDown()
    {
        // The wall of ice, a rope along the flat that ends at its foot and one up it from there to
        // its lip; Anna a metre short of it on two tools, Pemba 2 m past its lip.
        var climb = new GuidedClimb(
            TestMountain.Wall.Layout(
                [new ClimberLayout("anna", 19, Gear: new Gear(true, 2)), new ClimberLayout("pemba", 32)],
                [new RopeLayout("below", 10, 20, 10.5), new RopeLayout("fixed", 20, 30, 10.2)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(50, 60)));
        climb.Play(Steps(5));
        // Her second cowstail on the rope along the flat, her jumar on the step's at its foot; five
        // picks, each 1.9 m over her feet, take her as far up as the rope below lets her, under 2 m.
        climb.Play(Steps(2), [Guided.Clip("anna", Cowstail.Second), new Jumar("anna", true), Walk("anna", Direction.Right)]);
        climb.Play(1, [Guided.Clip("anna", Cowstail.First)]);
        for (var pick = 0; pick < 5; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            climb.Play(Steps(1.5), [new Tool("anna", ToolKind.IceAxe, 20, y + 1.9), Walk("anna", Direction.Up)]);
        }
        var climbing = climb.Physics.Climber("anna");
        // There her feet slip, and she does nothing.
        climb.Physics.Upset("anna", 0);
        climb.Play(Steps(2), [Walk("anna", Direction.Stop)]);
        var hung = climb.Physics.Climber("anna");
        var lowered = false;
        var hauling = climb.Until(
            () =>
            {
                var pemba = climb.Physics.Climber("pemba");
                lowered |= pemba.Lowering;
                return pemba.Hauling;
            },
            Steps(60));
        var from = climb.Along("pemba");
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Falling, Steps(20));
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((true, "fixed", "below"), (climbing.OnIce, climbing.First, climbing.Second));
        Assert.Equal(HeldBack.Rope, climbing.HeldBack);
        Assert.Equal((true, "fixed", "below"), (hung.Hanging, hung.First, hung.Second));
        Assert.True(hung.Y > 0.3);
        Assert.True(lowered);
        Assert.True(hauling);
        Assert.True(Math.Abs(from - 20) < 0.4);
        Assert.True(out_);
        Assert.Equal((20.0, 0.0, false, false), (anna.X, anna.Y, anna.OnIce, anna.Dead));
        var fall = Assert.Single(anna.Falls);
        Assert.Equal((true, true), (fall.Held, fall.Pulled));
        Assert.Equal(["pemba"], fall.PulledBy!);
    }
}

public class ASherpaUnderAHazardTests
{
    [Fact]
    public void BacksOffOutFromUnderASeracCrackingOverHimAsHisClientNearsIt()
    {
        var climb = new GuidedClimb(
            TestMountain.Flat.Layout([new ClimberLayout("anna", 10), new ClimberLayout("pemba", 14)]),
            new SherpaStart("pemba", ["anna"], Guided.Arrival),
            new HazardStart(
                HazardWeather.Clear,
                [new HazardZone("seracs", HazardKind.Serac, 15, 40)],
                [new HazardEvent("collapse", HazardKind.Serac, 20, 28, 3, ["anna"])]));
        climb.Physics.Stride("anna", 0.5);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        var cracking = climb.Until(() => climb.Hazards.Warnings.Count > 0, Steps(60));
        var when = climb.Along("pemba");
        climb.Play(Steps(1));
        var doing = climb.Sherpa.View.Doing;
        climb.Play(Steps(5), [Walk("anna", Direction.Stop)]);

        Assert.True(cracking);
        Assert.True(when > 20);
        Assert.Equal(SherpaDoing.Retreating, doing);
        var strike = Assert.Single(climb.Hazards.Strikes);
        Assert.Equal(("collapse", (bool?)true), (strike.Zone, strike.Training));
        Assert.DoesNotContain("pemba", strike.Climbers);
    }
}

public class ASherpaInASaveTests
{
    [Fact]
    public void GoesOnFromASaveThroughJsonAsIfItHadNeverStopped()
    {
        var climb = Guided.Flat();
        climb.Physics.Stride("anna", 0.5);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(9));
        var resumed = new GuidedClimb(climb.ThroughJson());
        climb.Play(Steps(10));
        resumed.Play(Steps(10));

        Expect.SameJson(climb.Expedition.Save(), resumed.Expedition.Save());
    }
}

public class ASherpaPutSomewhereElseByTheGodMode245Tests
{
    [Fact]
    public void TakesTheClimbAfreshFromWhereHesPutAndLeadsHisClientOnFromThere()
    {
        var climb = Guided.Flat();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(2));
        // Pemba tires, she overtakes him, and he follows her.
        climb.Physics.Stride("pemba", 0.5);
        climb.Play(Steps(30));
        var following = climb.Sherpa.View.Doing;

        climb.Physics.Stride("pemba", 1);
        climb.Physics.Stand("anna", 50, false);
        climb.Physics.Stand("pemba", 50, false);
        climb.Sherpa.Afresh();
        var afresh = climb.Sherpa.View;
        climb.Play(Steps(10));
        var ahead = climb.Along("pemba") - climb.Along("anna");

        Assert.Equal(SherpaDoing.Following, following);
        Assert.Equal(new SherpaView("pemba", SherpaDoing.Waiting, null, null, null), afresh);
        Assert.Equal(50, climb.Along("anna"));
        Assert.True(ahead >= 2.5);
        Assert.True(ahead <= 6.1);
    }

    [Fact]
    public void GoesOnFromASaveOfHimTakenAfreshAsIfHedStartedThere()
    {
        var climb = Guided.Flat();
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Play(Steps(5));
        climb.Physics.Stand("pemba", 60, true);
        climb.Sherpa.Afresh();
        var resumed = new GuidedClimb(climb.ThroughJson());
        climb.Play(Steps(10));
        resumed.Play(Steps(10));

        Expect.SameJson(climb.Expedition.Save(), resumed.Expedition.Save());
    }
}
