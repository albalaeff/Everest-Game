using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>What footing.story.test.ts's stories share: the seeds, the wide crevasse and its ladder,
/// and the numbers.</summary>
internal static class Footing
{
    /// <summary>The seeds each story's climbers set off on, one climb a seed.</summary>
    public static readonly int[] Seeds = [.. Enumerable.Range(1, 20)];

    /// <summary>Flat to a crevasse 8 m wide and 30 m deep, from x = 20 to 28, and flat beyond: its
    /// near lip is 20 m along the ground, its far one 88.</summary>
    public static readonly Pair[] Wide = [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)];

    public static readonly LadderLayout LongLadder = new("long", 20, 88);

    /// <summary>A rope fixed along it, from 4 m before it to 4 m past it, a metre slack.</summary>
    public static readonly RopeLayout AlongIt = new("fixed", 16, 92, 17);

    /// <summary>The slippery mountain with no slip on a ladder's bounce: the bounce alone, to
    /// watch.</summary>
    public static readonly SlopeSettings StillRungs = TestMountain.Slippery with
    {
        Footing = TestMountain.Slippery.Footing with
        {
            Bounce = TestMountain.Slippery.Footing.Bounce with { Slip = 0 },
        },
    };

    /// <summary>Every step on a ladder slips, and a landing faster than 12 m/s kills.</summary>
    public static readonly SlopeSettings IcyRungs = TestMountain.IcyLadders with { LethalLanding = 12 };

    /// <summary>Standing still on the front points, on blue ice past 30°, slips about twice a second
    /// at a sure-footedness of 1; on a ladder, five times a second for each unit of its bounce past
    /// 2.5, more than a crossing at a steady pace sets the long ladder going on its own, about 2,
    /// with steps that never slip (#197).</summary>
    public static readonly SlopeSettings HardStances = StillRungs with
    {
        Footing = StillRungs.Footing with
        {
            Still = new StillSettings(Steepness: 30, FrontPoints: 2, Bounce: 5, BounceFrom: 2.5),
        },
    };

    /// <summary>The wide crevasse with these climbers on it, its long ladder and the rope along
    /// it.</summary>
    public static SlopeLayout OverTheWideCrevasse(IReadOnlyList<ClimberLayout> climbers) =>
        new(Wide, new SectionAltitude(TestMountain.Foot, TestMountain.Foot), [AlongIt], [LongLadder], climbers);

    /// <summary>Whether a climber has slipped yet: falling, or a fall behind them.</summary>
    public static bool Slipped(Climb climb, string id)
    {
        var climber = climb.Physics.Climber(id);
        return climber.Falling || climber.Falls.Count > 0;
    }

    /// <summary>A steady climber walking onto a stretch of blue ice 40 m long, on
    /// <paramref name="seed"/>.</summary>
    public static Climb OnIceFor(int seed)
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 5)], [], [], null, [new Stretch(5, 45)]);
        var climb = new Climb(TestMountain.Slippery, layout, seed);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        return climb;
    }
}

/// <summary>
/// Slips by chance (#208): each metre of blue ice, of a ladder and of steep snow has a chance of
/// slipping, by the ground, a ladder's bounce and how sure-footed the climber is, the careful the
/// surest; standing still never slips, and nothing refills. Clipped, the rope holds a slip, and the
/// climber climbs back up it; unclipped, the crevasse kills them. The chance is the expedition's:
/// the same seed slips the same.
/// </summary>
public class BlueIceASteadyStepSlipsOnItNowAndThenACarefulOneSeldomAndSnowNeverTests
{
    /// <summary>Flat ground with blue ice from 5 m to 45 m along it, a climber walking onto it on
    /// <paramref name="seed"/>, as sure-footed as <paramref name="sureness"/>.</summary>
    private static Climb OnIce(double sureness, int seed = 1)
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 5)], [], [], null, [new Stretch(5, 45)]);
        var climb = new Climb(TestMountain.Slippery, layout, seed);
        climb.Physics.Sureness("anna", sureness);
        climb.Play(1, [Walk("anna", Direction.Right)]);
        return climb;
    }

    /// <summary>Of the seeds' climbers as sure-footed as <paramref name="sureness"/>, how many slip
    /// in their first 15 m.</summary>
    private static int SlipsIn15m(double sureness) =>
        Footing.Seeds.Count(seed =>
        {
            var climb = OnIce(sureness, seed);
            while (!Footing.Slipped(climb, "anna") && climb.Physics.Along("anna") < 20)
            {
                climb.Play(1);
            }
            return Footing.Slipped(climb, "anna");
        });

    [Fact]
    public void SlipsMostSteadyClimbersWithin15mOfItAndFewCarefulOnes()
    {
        // A fifth a metre at a steady pace: 95 in a hundred slip; a hundredth twenty times as sure: 14.
        Assert.True(SlipsIn15m(1) >= Footing.Seeds.Length - 4);
        Assert.True(SlipsIn15m(20) <= 6);
    }

    [Fact]
    public void SlidesAClimberWhoSlipsOnTheFlatNoFurtherThanAMetreOrSo()
    {
        var climb = OnIce(1);
        while (!Footing.Slipped(climb, "anna"))
        {
            climb.Play(1);
        }
        var slippedAt = climb.Physics.Climber("anna").X;
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        climb.Play(Steps(5));
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Falling);
        Assert.False(anna.Dead);
        Assert.True(anna.X - slippedAt < 1.5);
    }

    [Fact]
    public void SaysHowLikelyEachMetreOfAStepIsToSlipAndThatStandingStillIsSafe()
    {
        var careful = OnIce(4);
        careful.Play(Steps(0.5));
        var walking = careful.Physics.Climber("anna");
        careful.Play(1, [Walk("anna", Direction.Stop)]);

        Expect.Close(0.2 / 4, walking.SlipChance, 9);
        Assert.Equal(0, careful.Physics.Climber("anna").SlipChance);
    }

    [Fact]
    public void NeverSlipsOnTheSnowBesideIt()
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 50)]);
        var climb = new Climb(TestMountain.Slippery, layout);
        climb.Play(Steps(20), [Walk("anna", Direction.Right)]);

        var anna = climb.Physics.Climber("anna");
        Assert.Equal(0, anna.SlipChance);
        Assert.Empty(anna.Falls);
    }
}

public class ASlipOnARampOfIceDownToACrevassesLipTests
{
    /// <summary>Flat to 10 m, then a ramp of blue ice down to a crevasse's lip at 20 m, 2 m lower,
    /// its 3 m wide mouth 30 m deep, and flat beyond: the ramp is 10.2 m long, from 10 to 20.2 m
    /// along, and the far lip is 83.2 m along. A rope runs across it from 5 m along to 7 m past the
    /// far lip, 2 m slack.</summary>
    private static readonly Pair[] Ramp = [new(0, 0), new(10, 0), new(20, -2), new(20, -32), new(23, -32), new(23, -2), new(50, -2)];

    private static readonly RopeLayout Rope = new("fixed", 5, 90.2, 27);

    /// <summary>A hurried climber walking down the ramp, clipped or not.</summary>
    private static Climb ToTheLip(bool clipped)
    {
        var layout = new SlopeLayout(
            Ramp,
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot - 2),
            [Rope],
            [],
            [new ClimberLayout("anna", 11)],
            Ice: [new Stretch(10, 20.2)]);
        var climb = new Climb(TestMountain.Slippery, layout);
        climb.Physics.Sureness("anna", 0.5);
        climb.Play(1, [.. clipped ? [Clip("anna", Cowstail.Second)] : Array.Empty<GameAction>(), Walk("anna", Direction.Right)]);
        return climb;
    }

    [Fact]
    public void SlidesTheClimberWhoIsntClippedOverTheLipAndTheLandingAtItsFootKillsThem()
    {
        var climb = ToTheLip(false);
        climb.Play(Steps(15));
        var anna = climb.Physics.Climber("anna");

        Assert.True(anna.Dead);
        Expect.Close(-32, anna.Y, 6);
        Assert.Single(anna.Falls);
        Assert.True(anna.Falls[0].Impact > TestMountain.Slippery.LethalLanding);
        Assert.False(anna.Falls[0].Held);
    }

    [Fact]
    public void HoldsTheClippedOneOnTheRopeUnderTheLipAndUpTheyClimbOnTheJumarBackWhereTheySlipped()
    {
        var climb = ToTheLip(true);
        climb.Play(Steps(8));
        var hanging = climb.Physics.Climber("anna");
        climb.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        climb.Play(Steps(40));
        var back = climb.Physics.Climber("anna");

        Assert.True(hanging.Falling);
        Assert.True(hanging.Hanging);
        Assert.False(hanging.Dead);
        Assert.Equal("fixed", hanging.Second);
        Assert.True(hanging.Y < -3);
        Assert.True(hanging.Y > -12);
        Assert.False(back.Falling);
        Assert.False(back.Hanging);
        Assert.False(back.Dead);
        Assert.True(back.X > 10);
        Assert.True(back.X < 20);
        Assert.Single(back.Falls);
        Assert.True(back.Falls[0].Held);
    }

    [Fact]
    public void LeavesTheClippedOneHangingWhileNothingPointsUp()
    {
        var climb = ToTheLip(true);
        climb.Play(Steps(8));
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        climb.Play(Steps(20));

        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.Falling);
        Assert.True(anna.Hanging);
    }
}

public class ALongLadderAcrossACrevasseBouncesUnderTheStepsOnItTests
{
    /// <summary>Climbers at the ladder's near end on <paramref name="seed"/>, as sure-footed as
    /// <paramref name="sureness"/>, walking right onto it on these settings.</summary>
    private static Climb OnTheLadder(SlopeSettings settings, int seed, params double[] sureness)
    {
        var ids = sureness.Select((_, index) => $"climber-{index}").ToArray();
        var climb = new Climb(settings, Footing.OverTheWideCrevasse([.. ids.Select(id => new ClimberLayout(id, 20))]), seed);
        for (var index = 0; index < ids.Length; index += 1)
        {
            climb.Physics.Sureness(ids[index], sureness[index]);
        }
        climb.Play(1, [.. ids.Select(id => Clip(id, Cowstail.Second)), .. ids.Select(id => Walk(id, Direction.Right))]);
        return climb;
    }

    /// <summary>Of the seeds' climbers as sure-footed as <paramref name="sureness"/>, how many slip
    /// crossing it.</summary>
    private static int SlipsAcross(double sureness) =>
        Footing.Seeds.Count(seed =>
        {
            var climb = OnTheLadder(TestMountain.Slippery, seed, sureness);
            climb.Play(Steps(20));
            return Footing.Slipped(climb, "climber-0");
        });

    [Fact]
    public void SlipsMostHurriedClimbersBeforeTheFarEndAndFewCarefulOnes()
    {
        // 8 m at 0.5 m/s: the bounce builds to about 2, a fifth a metre at a steady pace.
        Assert.True(SlipsAcross(0.5) >= Footing.Seeds.Length - 2);
        Assert.True(SlipsAcross(10) <= 7);
    }

    [Fact]
    public void BouncesTwiceAsHardUnderTwoAtOnceAndAStepOnItIsAboutTwiceAsLikelyToSlip()
    {
        var one = OnTheLadder(Footing.StillRungs, 1, 1);
        var two = OnTheLadder(Footing.StillRungs, 1, 1, 1);
        one.Play(Steps(4));
        two.Play(Steps(4));

        Expect.Close(2 * one.Physics.LadderBounce("long"), two.Physics.LadderBounce("long"), 6);
        // On the slippery mountain from here, each unit of the bounce adds a tenth to a metre's
        // chance.
        var chances = new[] { one, two }.Select(climb =>
        {
            var slippery = climb.Under(TestMountain.Slippery);
            slippery.Play(1);
            return slippery.Physics.Climber("climber-0").SlipChance;
        }).ToArray();
        var (alone, together) = (chances[0], chances[1]);
        Assert.True(alone > 0.1);
        Assert.True(together / alone > 1.8);
        Assert.True(together / alone < 2);
    }

    [Fact]
    public void BouncesHalfAsHardWhileSomeoneHoldsItsLineTautFromItsFarEndWithNobodyToHaul()
    {
        static Climb Crossing(bool held)
        {
            var climb = new Climb(
                Footing.StillRungs,
                Footing.OverTheWideCrevasse([new ClimberLayout("climber-0", 20), new ClimberLayout("pemba", 88)]),
                1);
            climb.Play(1, [Clip("climber-0", Cowstail.Second), Walk("climber-0", Direction.Right), Haul("pemba", held)]);
            climb.Play(Steps(4));
            return climb;
        }
        var free = Crossing(false);
        var held = Crossing(true);

        Assert.True(free.Physics.LadderBounce("long") > 1);
        Expect.Close(Footing.StillRungs.Footing.Bounce.Held * free.Physics.LadderBounce("long"), held.Physics.LadderBounce("long"), 6);
        var pemba = held.Physics.Climber("pemba");
        Assert.True(pemba.HaulHeld);
        Assert.False(pemba.Hauling);
    }

    [Fact]
    public void SettlesOnceNobodyStepsOnIt()
    {
        var climb = OnTheLadder(Footing.StillRungs, 1, 1);
        climb.Play(Steps(4));
        var bouncing = climb.Physics.LadderBounce("long");
        climb.Play(1, [Walk("climber-0", Direction.Stop)]);
        climb.Play(Steps(10));

        Assert.True(bouncing > 1);
        Assert.Equal(0, climb.Physics.LadderBounce("long"));
    }

    [Fact]
    public void KillsTheClimberWhoSlipsOffItUnclippedAndHangsTheClippedOneUnderItToClimbBackToItsEnd()
    {
        var unclipped = new Climb(Footing.IcyRungs, Footing.OverTheWideCrevasse([new ClimberLayout("anna", 20)]));
        unclipped.Play(Steps(20), [Walk("anna", Direction.Right)]);
        var clipped = OnTheLadder(Footing.IcyRungs, 1, 1);
        clipped.Play(Steps(8));
        var hanging = clipped.Physics.Climber("climber-0");
        clipped.Play(1, [Clip("climber-0", Cowstail.First), Walk("climber-0", Direction.Up)]);
        clipped.Play(Steps(30));
        var back = clipped.Physics.Climber("climber-0");

        var anna = unclipped.Physics.Climber("anna");
        Assert.True(anna.Dead);
        Assert.Equal(-30, anna.Y);
        Assert.True(hanging.Falling);
        Assert.True(hanging.Hanging);
        Assert.False(hanging.Dead);
        // Against the crevasse's wall under the ladder's end, they go up the ice to the lip it
        // stands on.
        Assert.False(back.Falling);
        Assert.Null(back.Ladder);
        Assert.False(back.Dead);
        Assert.Equal(20, back.X);
        Assert.Equal(0, back.Y);
        Assert.True(back.Falls[0].Held);
    }
}

public class FallsThroughTheAirTests
{
    [Fact]
    public void LetsAClimberWhoDropsAFewMetresOffAWallLiveAndKillsOneWhoDrops30()
    {
        // A climber on the wall's top, steered off its edge onto a drop of 10 m, then of 30.
        static SlopeLayout Drop(double height) =>
            new(
                [new(0, 0), new(20, 0), new(20, -height), new(40, -height)],
                new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
                [],
                [],
                [new ClimberLayout("anna", 19)]);
        static ClimberView Landed(double height)
        {
            var climb = new Climb(TestMountain.Slippery, Drop(height));
            climb.Play(Steps(10), [Walk("anna", Direction.Right)]);
            return climb.Physics.Climber("anna");
        }

        // Walking down a wall is a fall; from 3 m the landing is 7.7 m/s, from 30 m 24 m/s.
        var low = Landed(3);
        Assert.False(low.Dead);
        Assert.False(low.Falling);
        Assert.True(Landed(30).Dead);
    }
}

/// <summary>
/// Standing still isn't safe everywhere (#197): where a stance is hard, on blue ice steeper than a
/// flat foot holds on and on a ladder that bounces hard, a climber standing still slips now and
/// then too; on gentler ice, on a ladder swaying from their own crossing, and anywhere else,
/// standing never slips.
/// </summary>
public class WhereStandingStillIsntSafeTests
{
    /// <summary>Anna standing still on blue ice on <paramref name="mountain"/>,
    /// <paramref name="along"/> it, for 10 s.</summary>
    private static Climb Standing(TestMountain mountain, double along, int seed)
    {
        var layout = mountain.Layout([new ClimberLayout("anna", along)], [], [], null, [new Stretch(0, 200)]);
        var climb = new Climb(Footing.HardStances, layout, seed);
        climb.Play(Steps(10));
        return climb;
    }

    [Fact]
    public void SlipsAClimberStandingOnBlueIceSteeperThanAFlatFootHoldsOnAndNeverOnGentleIce()
    {
        var steep = Footing.Seeds.Where(seed => Footing.Slipped(Standing(TestMountain.Slope, 60, seed), "anna")).ToArray();
        var gentle = Footing.Seeds.Where(seed => Footing.Slipped(Standing(TestMountain.Gentle, 30, seed), "anna")).ToArray();
        var flat = Standing(TestMountain.Flat, 30, 1);

        Assert.Equal(Footing.Seeds, steep);
        Assert.Empty(gentle);
        var anna = flat.Physics.Climber("anna");
        Assert.False(anna.Falling);
        Assert.Equal(0, anna.StillChance);
    }

    [Fact]
    public void NeverSlipsAClimberStandingOnTheFlatAtACrevassesLipOrAtAWallsFootTheIceUnderTheirFeetIsFlat()
    {
        // The crevasse's near lip is 20 m along the ground and its far lip 83; the wall's foot 20.
        foreach (var (mountain, along) in new[] { (TestMountain.Crevasse, 20.0), (TestMountain.Crevasse, 83.0), (TestMountain.Wall, 20.0) })
        {
            var slips = Footing.Seeds.Where(seed => Footing.Slipped(Standing(mountain, along, seed), "anna")).ToArray();
            var stood = Standing(mountain, along, 1).Physics.Climber("anna");

            Assert.Empty(slips);
            Assert.False(stood.Falling);
            Assert.Equal(0, stood.StillChance);
        }
    }

    [Fact]
    public void SlipsAClimberStandingOnALadderWhileAnotherHurriesOntoItAndNeverOneStandingOnItAlone()
    {
        // Anna 2 m onto the long ladder, standing, and Ben, if he comes, hurrying onto it behind
        // her, both clipped to the rope along it.
        static Climb OnIt(bool ben, int seed)
        {
            ClimberLayout[] climbers = ben ? [new("anna", 20), new("ben", 18)] : [new("anna", 20)];
            var climb = new Climb(Footing.HardStances, Footing.OverTheWideCrevasse(climbers), seed);
            climb.Play(1, [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
            climb.Play(Steps(4) - 1);
            climb.Play(Steps(4), [Walk("anna", Direction.Stop)]);
            if (ben)
            {
                climb.Physics.Stride("ben", 2);
                climb.Play(Steps(6), [Clip("ben", Cowstail.Second), Walk("ben", Direction.Right)]);
            }
            else
            {
                climb.Play(Steps(6));
            }
            return climb;
        }
        var alone = Footing.Seeds.Where(seed => Footing.Slipped(OnIt(false, seed), "anna")).ToArray();
        var bounced = Footing.Seeds.Where(seed => Footing.Slipped(OnIt(true, seed), "anna")).ToArray();

        Assert.Empty(alone);
        Assert.True(bounced.Length >= Footing.Seeds.Length - 4);
    }
}

/// <summary>
/// A climber passing another on a rope they share (#197), as Sherpas pass their clients: the one
/// passed, standing aside, is jolted where a slip can happen, on blue ice, a ladder or steep snow,
/// and never on the flat snow; braced, standing still, it's less likely than on the move. Clipped,
/// the rope holds them.
/// </summary>
public class PassingOnASharedRopeTests
{
    /// <summary>Every passing on blue ice slips the one passed, and never on snow.</summary>
    private static readonly SlopeSettings Passing = TestMountain.Calm with
    {
        Footing = TestMountain.Calm.Footing with { Passing = new PassingSettings(Near: 1, Slip: TestMountain.Sure) },
    };

    /// <summary>Anna standing at 10 m and Ben walking past her from 8, both clipped to a rope along
    /// the flat, on blue ice or not.</summary>
    private static Climb Passed(bool ice)
    {
        var rope = new RopeLayout("fixed", 2, 40, 38.5);
        var layout = TestMountain.Flat.Layout(
            [new ClimberLayout("anna", 10), new ClimberLayout("ben", 8)],
            [rope],
            [],
            null,
            ice ? [new Stretch(0, 50)] : []);
        var climb = new Climb(Passing, layout);
        climb.Play(1, [Clip("anna", Cowstail.Second), Clip("ben", Cowstail.Second)]);
        climb.Play(Steps(5), [Walk("ben", Direction.Right)]);
        return climb;
    }

    [Fact]
    public void SlipsTheClimberPassedOnBlueIceWhomTheRopeHoldsAndNeverOnSnow()
    {
        var onIce = Passed(true).Physics;
        var onSnow = Passed(false).Physics;

        Assert.Equal(1, onIce.Climber("anna").Falls.Count + (onIce.Climber("anna").Falling ? 1 : 0));
        Assert.False(onIce.Climber("anna").Dead);
        Assert.Empty(onIce.Climber("ben").Falls);
        Assert.False(onSnow.Climber("anna").Falling);
        Assert.Empty(onSnow.Climber("anna").Falls);
        Assert.True(onSnow.Climber("ben").X > 10);
    }

    [Fact]
    public void TakesLessOfAJoltsChanceFromOneBracedStandingStillThanFromOneOnTheMove()
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 10)], [], [], null, [new Stretch(0, 50)]);
        var climb = new Climb(TestMountain.Calm, layout);
        climb.Play(1);
        var braced = climb.Physics.Unsteadiness("anna");
        climb.Play(1, [Walk("anna", Direction.Right)]);
        var moving = climb.Physics.Unsteadiness("anna");
        climb.Physics.Sureness("anna", 2);
        var sure = climb.Physics.Unsteadiness("anna");

        Assert.Equal(TestMountain.Calm.Footing.Braced, braced);
        Assert.Equal(1, moving);
        Assert.Equal(0.5, sure);
    }

    [Fact]
    public void SaysWhoIsComingPastAClimberOnTheirRopeBehindThemAndSteppingTheirWayAndNobodyOnceTheyreBy()
    {
        var rope = new RopeLayout("fixed", 2, 40, 38.5);
        var layout = TestMountain.Flat.Layout(
            [new ClimberLayout("anna", 10), new ClimberLayout("ben", 8), new ClimberLayout("cleo", 5)],
            [rope]);
        var climb = new Climb(TestMountain.Calm, layout);
        climb.Play(1, [Clip("anna", Cowstail.Second), Clip("ben", Cowstail.Second)]);
        climb.Play(Steps(1), [Walk("ben", Direction.Right), Walk("cleo", Direction.Right)]);
        var coming = climb.Physics.PasserOf("anna", 3);
        climb.Play(Steps(3));
        var gone = climb.Physics.PasserOf("anna", 3);

        // Cleo walks on no rope of Anna's; Ben is past her after 3 s.
        Assert.Equal("ben", coming);
        Assert.Null(gone);
    }

    [Fact]
    public void JoltsNobodyOffTheirFeetWhereNothingSlipsNorAnyoneAlreadyFalling()
    {
        var climb = new Climb(TestMountain.Calm, TestMountain.Flat.Layout([new ClimberLayout("anna", 10)]));
        climb.Play(1);

        Assert.Equal(0, climb.Physics.Unsteadiness("anna"));
    }
}

/// <summary>
/// The rope's cost is in the handling, not the walking (#197): a climber walks as fast clipped as
/// unclipped, their technique's share of the speed in crampons and never past the fastest walk;
/// a clip takes the typical client's hands its seconds, standing, and the carabiner is on only
/// then, a novice's longer and a veteran's shorter, by their technique.
/// </summary>
public class ClippingTakesItsTimeTests
{
    /// <summary>A clip takes the typical client 1 s.</summary>
    private static readonly SlopeSettings Handled = TestMountain.Calm with { Clip = 1 };

    /// <summary>A climber of <paramref name="technique"/> at 10 m of the flat, a rope along it.</summary>
    private static Climb AtTheRope(double technique, SlopeSettings? settings = null)
    {
        var rope = new RopeLayout("fixed", 2, 90, 88.5);
        return new Climb(settings ?? Handled, TestMountain.Flat.Layout([new ClimberLayout("anna", 10, technique)], [rope]));
    }

    [Fact]
    public void PutsTheCarabinerOnTheRopeOnceTheClipsSecondIsUpAndTheClimberTakesNoStepMeanwhile()
    {
        var climb = AtTheRope(1);
        climb.Play(Steps(0.5), [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        var clipping = climb.Physics.Climber("anna");
        climb.Play(Steps(0.5) + 1);
        var clipped = climb.Physics.Climber("anna");

        Assert.Null(clipping.Second);
        Assert.Equal(Cowstail.Second, clipping.Clipping);
        Assert.Equal(10, clipping.X);
        Assert.Equal("fixed", clipped.Second);
        Assert.Null(clipped.Clipping);
    }

    [Fact]
    public void TakesANoviceTwiceAsLongAsTheTypicalClientAndAVeteranHalfAsLong()
    {
        static double ClippedAfter(double technique)
        {
            var climb = AtTheRope(technique);
            climb.Play(1, [Clip("anna", Cowstail.Second)]);
            var taken = 1;
            while (climb.Physics.Climber("anna").Second is null && taken < Steps(10))
            {
                climb.Play(1);
                taken += 1;
            }
            return (double)taken / SimulationClock.StepsPerSecond;
        }

        Expect.Close(2, ClippedAfter(0.5), 1);
        Expect.Close(1, ClippedAfter(1), 1);
        Expect.Close(0.5, ClippedAfter(2), 1);
    }

    [Fact]
    public void ClipsBothCowstailsInTurnWhenBothAreAskedForAtOnceAndDropsAClipLetGoOf()
    {
        var climb = AtTheRope(1);
        climb.Play(Steps(1) + 1, [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second)]);
        var first = climb.Physics.Climber("anna");
        climb.Play(Steps(1));
        var both = climb.Physics.Climber("anna");
        var dropped = AtTheRope(1);
        dropped.Play(Steps(0.5), [Clip("anna", Cowstail.Second)]);
        dropped.Play(Steps(1), [Unclip("anna", Cowstail.Second)]);

        Assert.Equal("fixed", first.First);
        Assert.Null(first.Second);
        Assert.Equal(Cowstail.Second, first.Clipping);
        Assert.Equal("fixed", both.First);
        Assert.Equal("fixed", both.Second);
        Assert.Null(both.Clipping);
        Assert.Null(dropped.Physics.Climber("anna").Second);
        Assert.Null(dropped.Physics.Climber("anna").Clipping);
    }

    [Fact]
    public void WalksAVeteranNoFasterClippedThanUnclippedAndNeverPastTheFastestWalk()
    {
        static double Walked(double technique, bool clipped)
        {
            var climb = AtTheRope(technique, TestMountain.Calm);
            climb.Play(1, clipped ? [Clip("anna", Cowstail.Second)] : []);
            climb.Play(Steps(5), [Walk("anna", Direction.Right)]);
            return climb.Physics.Climber("anna").X - 10;
        }

        // A whole stride walks the flat at the fastest walk, 1 m/s.
        Expect.Close(Walked(1.35, false), Walked(1.35, true), 6);
        Assert.True(Walked(1.35, true) <= 5 + 1e-6);
        Expect.Close(Walked(0.7, false), Walked(0.7, true), 6);
        Expect.Close(0.7 * Walked(1, false), Walked(0.7, false), 6);
    }
}

public class TheSameSeedSlipsTheSameAndASaveKeepsTheHangAndTheBounceTests
{
    [Fact]
    public void SlipsTheSameClimberAtTheSameStepsOnTheSameSeedAndAtOthersOnAnother()
    {
        static int[] Slips(int seed)
        {
            var climb = Footing.OnIceFor(seed);
            climb.Play(Steps(30));
            return [.. climb.Physics.Climber("anna").Falls.Select(fall => fall.Step)];
        }

        Assert.True(Slips(3).Length > 1);
        Assert.Equal(Slips(3), Slips(3));
        Assert.NotEqual(Slips(3), Slips(4));
    }

    [Fact]
    public void ResumesAClimberHangingUnderTheLadderAsTheyWereAndTheyClimbBackTheSame()
    {
        var climb = new Climb(Footing.IcyRungs, Footing.OverTheWideCrevasse([new ClimberLayout("anna", 20)]));
        climb.Play(1, [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        climb.Play(Steps(8));
        var hanging = climb.Physics.Climber("anna");
        var saved = climb.ThroughJson();
        var resumed = new Climb(Footing.IcyRungs, saved);

        climb.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        climb.Play(Steps(5));
        resumed.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        resumed.Play(Steps(5));

        Assert.True(hanging.Falling);
        Assert.True(hanging.Hanging);
        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Assert.Equal(climb.Physics.LadderBounce("long"), resumed.Physics.LadderBounce("long"));
    }

    [Fact]
    public void StartsOldSavesSafeAndSure()
    {
        var physics = new SlopePhysics(TestMountain.Slippery);
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 10)]);
        var expedition = Expedition.Start(TestMountain.Scenario(1, layout), [physics]);
        var save = expedition.Save();
        var rule = JsonNode.Parse(save.Rules[SlopePhysics.RuleName].GetRawText())!;
        foreach (var climber in rule["climbers"]!.AsArray())
        {
            var fields = climber!.AsObject();
            fields.Remove("slipChance");
            fields.Remove("sureness");
            fields["footing"] = 0.4;
        }
        var rules = new Dictionary<string, JsonElement>(save.Rules, StringComparer.Ordinal)
        {
            [SlopePhysics.RuleName] = JsonState.Parse(rule.ToJsonString()),
        };
        var resumed = new Climb(TestMountain.Slippery, save with { Rules = rules });

        Assert.Equal(0, resumed.Physics.Climber("anna").SlipChance);
        Assert.False(JsonState.From(resumed.Physics.Climber("anna")).TryGetProperty("footing", out _));
    }
}
