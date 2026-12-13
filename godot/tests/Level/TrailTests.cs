using Everest.Core.Level;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The trail the route's line is bent into: today's `trail.test.ts`, and today's numbers.</summary>
public class TrailTests
{
    private readonly Trail _trail = new(280);

    [Fact]
    public void ItCarriesAPointOfThePhysicsPlaneUpTheValleyAtTheHeightThePhysicsGaveIt()
    {
        var spot = _trail.Place(new Point(120, 17.5));
        Assert.Equal(17.5, spot.Y);
        Assert.Equal(-120, spot.Z);
        Assert.Equal(_trail.Aside(120), spot.X, 12);
    }

    [Fact]
    public void ItLiesStraightAtTheCampsAndWindsBetweenThem()
    {
        Assert.Equal(0, _trail.Aside(0));
        Assert.Equal(0, _trail.Aside(280), 12);
        var swings = Enumerable.Range(0, 280).Select(x => Math.Abs(_trail.Aside(x)));
        Assert.True(swings.Max() > 3);
    }

    [Fact]
    public void ItNeverTurnsMoreThan25DegreesOffTheValleysLine()
    {
        for (var x = 0.0; x <= 280; x += 0.5)
        {
            Assert.True(Math.Abs(_trail.Drift(x)) < Math.Tan(25 * Math.PI / 180), $"at {x}");
        }
    }

    [Fact]
    public void ItPutsAPointToTheSideToTheClimbersRightGoingUp()
    {
        var centre = _trail.Place(new Point(60, 0));
        var right = _trail.Place(new Point(60, 0), 2);
        Assert.Equal(2, right.X - centre.X, 12);
        Assert.Equal(centre.Z, right.Z);
    }

    [Fact]
    public void ItHeadsUpTheValleyWhereItRunsStraightAndToTheSideItDriftsTo()
    {
        Assert.Equal(0, _trail.Heading(0), 2);
        const double x = 100;
        var heading = _trail.Heading(x);
        // A camera turned by the heading looks along (−sin, −cos): the trail's own way.
        Assert.Equal(_trail.Drift(x), -Math.Sin(heading) / Math.Cos(heading), 6);
    }

    [Fact]
    public void ThePrintMapFollowsTheTrailAndComesBackToTheWorld()
    {
        var (u, v) = _trail.ToMap(_trail.Aside(73) + 0.4, -73);
        Assert.Equal(0.4, u, 9);
        Assert.Equal(73, v, 9);
        var (x, z) = _trail.FromMap(u, v);
        Assert.Equal(_trail.Aside(73) + 0.4, x, 9);
        Assert.Equal(-73, z, 9);
    }

    /// <summary>Today's game's own numbers for the Icefall's span (281.25 m): the trail's centre, its drift and its heading.</summary>
    [Theory]
    [InlineData(0, 0, 0.00026523124393761885, -0.0002652312377181575)]
    [InlineData(17.25, -2.251166787585235, -0.32031148846571256, 0.30998547383848957)]
    [InlineData(60, -10.69250353422543, -0.037426119585425965, 0.037408659821545134)]
    [InlineData(120, 3.42597760019674, 0.4032350695157021, -0.3832921153232111)]
    [InlineData(200.5, 2.3896421887713353, -0.38273620711358003, 0.36553578848147894)]
    [InlineData(281.25, 0, 0.0018222310026046256, -0.0018222289856869417)]
    public void ItWindsAsTodaysGameWindsIt(double x, double aside, double drift, double heading)
    {
        var trail = new Trail(281.25);
        Assert.Equal(aside, trail.Aside(x), 12);
        Assert.Equal(drift, trail.Drift(x), 12);
        Assert.Equal(heading, trail.Heading(x), 12);
        var placed = trail.Place(new Point(60, 3.5), 2);
        Assert.Equal(-8.69250353422543, placed.X, 12);
        Assert.Equal(new Spot(placed.X, 3.5, -60), placed);
    }
}
