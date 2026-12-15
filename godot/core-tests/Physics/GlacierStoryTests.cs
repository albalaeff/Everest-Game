using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// The glacier's own ground as the physics' (#338): once the game hands it in, the physics itself
/// stops every climber off the trail where its towers, tents and steep steps are, walks them at the
/// pace and effort its slope costs the way they go, and slips them by it. Without one, as on every
/// mountain before it, nothing changes (the other stories).
/// </summary>
public class GlacierStoryTests
{
    private static readonly SlopeSettings Calm = OffTheTrail.Calm;

    /// <summary>A glacier of the tests: the line's height on the trail, off it rising
    /// <paramref name="across"/> metres a metre to the right (falling to the left, or rising that way
    /// too in a <paramref name="valley"/>) and <paramref name="along"/> a metre up the valley; a tower
    /// standing from 3 m to 5 m to the right of the trail, between 8 m and 12 m along the valley, if
    /// asked; and past 4 m to the right, the ground <paramref name="drop"/> metres lower, and flat.</summary>
    private sealed class TestGlacier(double across = 0, double along = 0, bool tower = false, bool valley = false, double drop = 0)
        : IGlacier
    {
        private const double Edge = Slope.Trail;

        /// <summary>Where the ground drops, metres to the right of the trail's middle.</summary>
        public const double Lip = 4;

        public double Height(Point at, double side)
        {
            var off = Math.Max(Math.Abs(side) - Edge, 0) * (valley ? 1 : Math.Sign(side));
            if (drop > 0)
            {
                // Below the lip, the ground is flat.
                off = Math.Min(off, Lip - Edge);
            }
            var beyond = Math.Abs(side) > Edge ? at.X * along : 0;
            return at.Y + off * across + beyond - (side > Lip ? drop : 0);
        }

        public double Reach(Point at, double side, int way, double horizon)
        {
            var most = side + way * horizon;
            if (tower && way > 0 && In(at.X) && side <= 3 && most > 3)
            {
                return 3;
            }
            return most;
        }

        public bool ClearAlong(Point from, Point to, double side) => !(tower && side > 3 && side < 5 && In(to.X));

        public bool Free(Point at, double side) => !(tower && side > 3 && side < 5 && In(at.X));

        private static bool In(double x) => x >= 8 && x <= 12;
    }

    private static Climb OnTheFlat(double along, IGlacier? glacier, SlopeSettings? settings = null)
    {
        var climb = new Climb(settings ?? Calm, OffTheTrail.OnTheFlat(along));
        climb.Physics.Glacier = glacier;
        return climb;
    }

    [Fact]
    public void ATowerInTheWayStopsTheWalkAcrossWhereItStandsAndTheWalkGoesOnPastIt()
    {
        var climb = OnTheFlat(10, new TestGlacier(tower: true));
        climb.Play(Steps(4), [Across("anna", 1, 8)]);
        var atTheTower = climb.Physics.Climber("anna");

        Expect.Close(3, atTheTower.Side, 9);
        Assert.Equal(1, atTheTower.Across);
        Assert.False(atTheTower.Moving);

        // On along the valley and across, slanting, past it: the walk across goes on.
        climb.Play(Steps(6), [Walk("anna", Direction.Right), Across("anna", 0.6, 8)]);
        var past = climb.Physics.Climber("anna");
        Assert.True(past.X > 12, $"{past.X}");
        Assert.True(past.Side > 3, $"{past.Side}");
    }

    [Fact]
    public void NoWalkAlongGoesIntoATowerOffTheTrail()
    {
        var climb = OnTheFlat(5, new TestGlacier(tower: true));
        climb.Play(Steps(5), [Across("anna", 1, 4)]);
        Assert.Equal(4, climb.Physics.Climber("anna").Side);

        climb.Play(Steps(5), [Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");

        Assert.True(anna.X < 8, $"{anna.X}");
        Assert.True(anna.X > 7, $"{anna.X}");
    }

    [Fact]
    public void OffTheTrailTheWalkAcrossGoesAtThePaceTheGlaciersSlopeCostsUpItAndHarderThanOnTheLevel()
    {
        (double Metres, double Exertion) Across(IGlacier? glacier, double to)
        {
            var climb = OnTheFlat(10, glacier);
            climb.Play(Steps(2), [Story.Across("anna", Math.Sign(to), to)]);
            var from = climb.Physics.Climber("anna").Side;
            climb.Play(Steps(1));
            var anna = climb.Physics.Climber("anna");
            Assert.False(anna.OnTrail);
            return (Math.Abs(anna.Side - from), anna.Exertion);
        }

        var level = Across(null, 20);
        var flat = Across(new TestGlacier(), 20);
        var up = Across(new TestGlacier(across: 0.3), 20);

        Assert.Equal(level, flat);
        Assert.True(up.Metres < level.Metres * 0.8, $"{up.Metres} {level.Metres}");
        Assert.True(up.Exertion >= level.Exertion, $"{up.Exertion} {level.Exertion}");
    }

    [Fact]
    public void GroundTooSteepAcrossTheGlacierToWalkStopsThemAtTheTrailsEdge()
    {
        var climb = OnTheFlat(10, new TestGlacier(across: 3));
        climb.Play(Steps(5), [Across("anna", 1, 20)]);
        var anna = climb.Physics.Climber("anna");

        Assert.True(anna.Side < Slope.Trail + 0.3, $"{anna.Side}");
        Assert.False(anna.Moving);
    }

    [Fact]
    public void OffTheTrailTheWalkAlongGoesAtThePaceOfTheGlaciersSlopeAlongNotTheLines()
    {
        double Along(IGlacier? glacier)
        {
            var climb = OnTheFlat(10, glacier);
            climb.Play(Steps(4), [Across("anna", 1, 3)]);
            var from = climb.Physics.Climber("anna").X;
            climb.Play(Steps(2), [Walk("anna", Direction.Right)]);
            return climb.Physics.Climber("anna").X - from;
        }

        var level = Along(null);
        var up = Along(new TestGlacier(along: 0.3));

        Assert.True(up < level * 0.8, $"{up} {level}");
    }

    [Fact]
    public void OffTheTrailTheWalkSlipsByTheGlaciersSlopeAndOnTheTrailByTheLines()
    {
        // Firm snow: no slips up to 25°, more the steeper past it.
        var climb = OnTheFlat(10, new TestGlacier(across: 0.8), TestMountain.Firm);
        climb.Play(Steps(1), [Across("anna", 1, 20)]);
        var onTrail = climb.Physics.Climber("anna");
        climb.Play(Steps(2));
        var off = climb.Physics.Climber("anna");

        Assert.True(onTrail.OnTrail);
        Assert.Equal(0, onTrail.SlipChance);
        Assert.False(off.OnTrail);
        Assert.True(off.SlipChance > 0 || off.Falling, $"{off.SlipChance}");
    }

    [Fact]
    public void KnockedOffTheirFeetOffTheTrailTheySlideDownTheGlaciersSlopeAcrossItAndStandWhereItHoldsThem()
    {
        // A valley rising 0.8 m a metre either side of the trail (39°): steeper than the snow holds
        // a body on (22°). Knocked down off the trail, they slide down it across the glacier, onto the
        // trail's flat, as far as the snow lets them, and stand.
        var climb = OnTheFlat(10, new TestGlacier(across: 0.8, valley: true));
        climb.Play(Steps(20), [Across("anna", 1, 5)]);
        Expect.Close(5, climb.Physics.Climber("anna").Side, 9);

        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(Steps(0.5));
        var sliding = climb.Physics.Climber("anna");
        climb.Play(Steps(10));
        var stood = climb.Physics.Climber("anna");

        Assert.True(sliding.Falling);
        Assert.True(sliding.Side < 4.5, $"{sliding.Side}");
        Assert.True(sliding.Y > 0, $"on the glacier's ground, above the line: {sliding.Y}");
        Assert.False(stood.Falling);
        Assert.True(stood.OnTrail, $"{stood.Side}");
        Assert.Single(stood.Falls);
    }

    [Fact]
    public void WithoutTheGlaciersGroundAKnockOffTheTrailFallsOnTheRoutesLineAndKeepsTheirSide()
    {
        var climb = OnTheFlat(10, null);
        climb.Play(Steps(6), [Across("anna", 1, 5)]);
        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(Steps(10));
        var stood = climb.Physics.Climber("anna");

        Assert.False(stood.Falling);
        Expect.Close(5, stood.Side, 9);
    }

    [Fact]
    public void ATowerStopsASlideAcrossTheGlacierWhereItStands()
    {
        // Ground rising to the right off the trail: knocked down beside the tower, past it from the
        // trail, they slide toward the trail, into its side, and lie against it.
        var climb = OnTheFlat(15, new TestGlacier(across: 0.8, tower: true));
        climb.Play(Steps(30), [Across("anna", 1, 6.5)]);
        climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
        climb.Play(Steps(0.05), [Walk("anna", Direction.Stop)]);
        var beside = climb.Physics.Climber("anna");
        Expect.Close(6.5, beside.Side, 9);
        Assert.True(beside.X >= 10.5 && beside.X <= 11.5, $"{beside.X}");

        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(Steps(10));
        var after = climb.Physics.Climber("anna");

        Assert.False(after.Falling);
        Assert.True(after.X >= 8 && after.X <= 12, $"{after.X}");
        Assert.True(after.Side >= 5 - 1e-9 && after.Side < 5.2, $"{after.Side}");
    }

    [Fact]
    public void SlidingOffALipAcrossTheGlacierTheyFallToTheGroundBelowAndLandHard()
    {
        // Ground falling 0.5 m a metre to the right (27°, more than the snow holds), and 5 m lower
        // past 4 m: knocked down short of the lip, they slide over it and fall to the ground below.
        var settings = Calm with { LethalLanding = 100 };
        var climb = OnTheFlat(10, new TestGlacier(across: -0.5, drop: 5), settings);
        climb.Play(Steps(6), [Across("anna", 1, 3.5)]);
        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(Steps(10));
        var below = climb.Physics.Climber("anna");

        Assert.True(below.Side > TestGlacier.Lip, $"{below.Side}");
        Assert.False(below.Falling, $"{below.X} {below.Y} {below.Side}");
        var fall = Assert.Single(below.Falls);
        Assert.True(fall.Drop > 5, $"{fall.Drop}");
        Assert.True(fall.Impact > 8, $"{fall.Impact}");
    }

    [Fact]
    public void AFallAcrossTheGlacierGoesOnFromASaveAsItWouldHave()
    {
        var glacier = new TestGlacier(across: 0.8, valley: true);
        var climb = OnTheFlat(10, glacier);
        climb.Play(Steps(20), [Across("anna", 1, 5)]);
        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(Steps(0.4));
        Assert.True(climb.Physics.Climber("anna").Falling);

        var saved = climb.Under(Calm);
        saved.Physics.Glacier = glacier;
        climb.Play(Steps(3));
        saved.Play(Steps(3));

        var (went, goes) = (climb.Physics.Climber("anna"), saved.Physics.Climber("anna"));
        Assert.Equal((went.X, went.Y, went.Side, went.Falling), (goes.X, goes.Y, goes.Side, goes.Falling));
        Assert.Equal(went.Falls, goes.Falls);
        Assert.NotEqual(5, went.Side);
    }
}
