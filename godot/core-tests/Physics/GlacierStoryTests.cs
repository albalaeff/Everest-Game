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
    /// <paramref name="across"/> metres a metre to the right (falling to the left) and
    /// <paramref name="along"/> a metre up the valley; and a tower standing from 3 m to 5 m to the
    /// right of the trail, between 8 m and 12 m along the valley, if asked.</summary>
    private sealed class TestGlacier(double across = 0, double along = 0, bool tower = false) : IGlacier
    {
        private const double Edge = Slope.Trail;

        public double Height(Point at, double side)
        {
            var off = Math.Max(Math.Abs(side) - Edge, 0) * Math.Sign(side);
            var beyond = Math.Abs(side) > Edge ? at.X * along : 0;
            return at.Y + off * across + beyond;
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
}
