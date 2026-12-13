using Everest.Core;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class OnRouteTests
{
    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    private static (Walking Walking, OnRoute Body) Body()
    {
        var walking = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        return (walking, new OnRoute(Icefall.Value, walking));
    }

    [Fact]
    public void OnTheGroundItWalksOnItsPrints()
    {
        var (walking, body) = Body();
        var (root, stance) = body.Next(20, 0.8, 0.1, 0, 1.0 / 60);
        Assert.Equal(GaitMode.Ground, body.Mode);
        Assert.Equal(walking.At(20, 0.8, 0.1), stance);
        Assert.True(root.Origin.DistanceTo(walking.Root(20, 0.1).Origin) < 1e-12);
    }

    [Fact]
    public void ItClimbsTheLaddersAndTheFacesOfIce()
    {
        var (_, body) = Body();
        Assert.Equal(GaitMode.Upright, body.ModeAt(35));
        Assert.Equal(GaitMode.Across, body.ModeAt(41.5));
        Assert.Equal(GaitMode.Ice, body.ModeAt(65));
        Assert.Equal(GaitMode.Upright, body.ModeAt(103));
        Assert.Equal(GaitMode.Ground, body.ModeAt(37));
    }

    [Fact]
    public void UpAWallItFacesTheWallAndStandsBackOffIt()
    {
        var route = Icefall.Value;
        foreach (var (distance, back) in new[] { (35.0, OnRoute.OffTheLadder), (65.0, OnRoute.OffTheWall), (103.0, OnRoute.OffTheLadder) })
        {
            var (_, body) = Body();
            var (root, _) = body.Next(distance, 0, 0, 0, 1.0 / 60);
            var at = route.At(distance);
            var off = root.Origin - new V3(at.X, at.Y, at.Z);
            Assert.Equal(back, off.Length, 9);
            // Stood back from the wall it faces: off its back.
            var facing = root.Direction(new V3(0, 0, -1));
            Assert.True(off.Normalized().Dot(facing) < -0.999, $"at {distance} it stands {off} off, facing {facing}");
        }
    }

    [Fact]
    public void ItGoesOntoALadderAndOffItOverAMoment()
    {
        var (_, body) = Body();
        V3? before = null;
        for (var distance = 25.0; distance < 80; distance += 1.1 / 60)
        {
            var (root, stance) = body.Next(distance, 1, 0, 0, 1.0 / 60);
            var hips = root.Point(stance.Hips);
            if (before is { } was)
            {
                Assert.True(hips.DistanceTo(was) < 0.06, $"the hips jumped {hips.DistanceTo(was):F3} m at {distance:F2} ({body.Mode})");
            }
            before = hips;
        }
    }

    [Fact]
    public void PutSomewhereNewItIsThereAtOnce()
    {
        var (walking, body) = Body();
        body.Next(20, 1, 0, 0, 1.0 / 60);
        var (_, stance) = body.Next(35, 0, 0, 0, 1.0 / 60);
        Assert.Equal(GaitMode.Upright, body.Mode);
        var (_, back) = body.Next(20.01, 0, 0, 0, 1.0 / 60);
        Assert.NotEqual(stance, back);
        Assert.Equal(walking.At(20.01, 0), back);
    }
}
