using Everest.Core;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

/// <summary>A climber's walk wherever they go on the glacier (<see cref="Footpath"/>, free movement,
/// #338), on the Icefall's own route, its ground off the trail as flat as the line beside it.</summary>
public class FootpathTests
{
    private const double Frame = 1.0 / 60;

    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    private static Route Line => Icefall.Value;

    /// <summary>Where a climber so far along the ground and so far to the right of the trail stands:
    /// beside the line, as high as it is there.</summary>
    private static V3 Stands(double along, double side)
    {
        var at = Line.At(Line.DistanceAt(along));
        return new V3(at.X + side, at.Y, at.Z);
    }

    private static (Footpath Path, OnRoute Route) Walker()
    {
        var walking = new Walking(Line, Footfalls.Gait.Player);
        var onRoute = new OnRoute(Line, walking);
        return (new Footpath(Line, onRoute, Footfalls.Gait.Player, 0.03, Stands), onRoute);
    }

    /// <summary>A frame of a climber <paramref name="distance"/> metres along the route's line and
    /// <paramref name="side"/> to the right of it, on their feet: the body as the path poses it.</summary>
    private static (Affine Root, Stance Stance) Frame_(Footpath path, double distance, double side, double pace = 0.8)
    {
        path.Follow(distance, Line.At(distance).Along, side, onLine: false, Frame);
        return path.Pose(pace, 0, 0, Frame);
    }

    [Fact]
    public void OnTheTrailsMiddleItIsTheRoutesOwnWalk()
    {
        var (path, _) = Walker();
        var walking = new Walking(Line, Footfalls.Gait.Player);
        var same = new OnRoute(Line, walking);
        for (var distance = 18.0; distance < 20; distance += 1.0 / 60)
        {
            var (root, stance) = Frame_(path, distance, 0);
            var (wanted, how) = same.Next(distance, 0.8, 0, 0, Frame);
            Assert.False(path.Off);
            Assert.Equal(how, stance);
            Assert.True(root.Origin.DistanceTo(wanted.Origin) < 1e-12);
        }
    }

    [Theory]
    [InlineData(20.0, 4.0)]
    [InlineData(150.0, 125.0)]
    public void SteppedAsideItWalksATrackOfItsOwnWhoseFirstStretchIsTheRoutesLineAndItsPrints(double at, double from)
    {
        var (path, _) = Walker();
        var distance = at - 2;
        for (; distance < at; distance += 1.0 / 60)
        {
            Frame_(path, distance, 0);
        }
        for (var side = 0.0; side < 1; side += 1.0 / 60)
        {
            Frame_(path, distance, side);
        }
        Assert.True(path.Off);
        var route = Footfalls.Walk(Line, from, at - 0.5, Footfalls.Gait.Player).ToList();
        var track = path.Steps(from, at - 0.5).ToList();
        Assert.True(route.Count > 10, $"{route.Count}");
        Assert.Equal(route.Count, track.Count);
        foreach (var (a, b) in route.Zip(track))
        {
            Assert.True(Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z) < 1e-9, $"{a} {b}");
            Assert.Equal(a.Left, b.Left);
        }
    }

    [Fact]
    public void WalkingStraightAcrossItStepsAcrossOnTheGroundAndHeadsTheWayItGoes()
    {
        var (path, _) = Walker();
        const double distance = 20;
        var along = Line.At(distance).Along;
        Frame_(path, distance, 0);
        var walked = path.Walked;
        for (var side = 0.0; side <= 3; side += 1.0 / 60)
        {
            var (root, _) = Frame_(path, distance, side);
            // Stood where they are, once the body has come off the route's walk onto its own.
            if (side > 0.5)
            {
                Assert.True(root.Origin.DistanceTo(Stands(along, side)) < 1e-6, $"{side}: {root.Origin} {Stands(along, side)}");
            }
        }
        Assert.True(path.Off);
        Assert.Equal(3, path.Walked - walked, 1);
        // Across to the right, +x: a yaw of a quarter turn to the right.
        Assert.Equal(-Math.PI / 2, path.LineHeading, 2);
        Assert.Equal(GaitMode.Ground, path.Mode);
        // The steps it takes go across the glacier, one boot then the other.
        var steps = path.Steps(path.OnTrack - 2, path.OnTrack).ToList();
        Assert.True(steps.Count >= 3, $"{steps.Count}");
        Assert.True(steps.Zip(steps.Skip(1)).All(pair => pair.Second.X > pair.First.X && pair.Second.Left != pair.First.Left));
    }

    [Fact]
    public void BackOnTheTrailsMiddleItWalksTheRoutesWalkAgainOnceTheyStandStill()
    {
        var (path, _) = Walker();
        const double distance = 20;
        for (var side = 0.0; side <= 1; side += 1.0 / 60)
        {
            Frame_(path, distance, side);
        }
        for (var side = 1.0; side >= 0; side -= 1.0 / 60)
        {
            Frame_(path, distance, side);
        }
        Frame_(path, distance, 0);
        Assert.True(path.Off);
        for (var frame = 0; frame < 30; frame++)
        {
            Frame_(path, distance, 0, pace: 0);
        }
        Assert.False(path.Off);
    }

    [Fact]
    public void ALadderOrAFaceNearAlongTheRouteTakesThemBackOntoItsWalkAtTheMiddle()
    {
        var (path, _) = Walker();
        const double distance = 34.3;
        for (var side = 0.0; side <= 1; side += 1.0 / 60)
        {
            Frame_(path, distance, side);
        }
        Assert.True(path.Off);
        Frame_(path, distance, 0);
        Assert.False(path.Off);
        // And on a ladder, a face or the rope wherever they are.
        Frame_(path, distance, 0.5);
        Assert.True(path.Off);
        path.Follow(distance, Line.At(distance).Along, 0.5, onLine: true, Frame);
        Assert.False(path.Off);
    }

    [Fact]
    public void PutSomewhereItLetsItsTrackGoAndStandsThemThereAtOnce()
    {
        var (path, _) = Walker();
        for (var side = 0.0; side <= 1; side += 1.0 / 60)
        {
            Frame_(path, 20, side);
        }
        Assert.True(path.Off);
        var (root, _) = Frame_(path, 120, 2);
        Assert.True(path.Jumped);
        Assert.True(path.Off);
        Assert.True(root.Origin.DistanceTo(Stands(Line.At(120).Along, 2)) < 1e-6);
    }

    [Fact]
    public void ItGoesOverAMomentFromTheTrackToTheRoutesWalk()
    {
        var (path, _) = Walker();
        for (var side = 0.0; side <= 1; side += 1.0 / 60)
        {
            Frame_(path, 34.3, side);
        }
        var (before, _) = Frame_(path, 34.3, 0.5);
        var (after, _) = Frame_(path, 34.3, 0);
        Assert.False(path.Off);
        // A frame on, the body has gone only a little of the way to where the route's walk has it.
        Assert.True(after.Origin.DistanceTo(before.Origin) < 0.1, $"{after.Origin.DistanceTo(before.Origin)}");
    }
}
