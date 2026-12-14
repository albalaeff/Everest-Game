using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Simulation;
using Everest.Tests.Level;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>An avalanche's powder cloud (<see cref="PowderCloud"/>), off Nuptse's slope in the Cwm.</summary>
public class PowderCloudTests
{
    private static readonly HazardZone Slope = HazardsPlace.Hazards.Zones.Single(zone => zone.Kind == HazardKind.Avalanche);

    private static readonly V3 Trail = HazardTowers.World(HazardsPlace.Trail, HazardsPlace.Physics.Terrain, (Slope.From + Slope.To) / 2);

    private static PowderCloud Cloud(double approach = 0.45)
    {
        var shape = TodaysIcefall.Place.Shape;
        var across = PowderCloud.Wall(Slope.Id, Trail, shape.Beyond);
        return new PowderCloud(Trail, across, shape.Beyond, approach, 615);
    }

    [Fact]
    public void ItComesDownNuptsesWallOnTheRightOfTheCwmFromHighUpIt()
    {
        var cloud = Cloud();

        Assert.Equal("nuptse-slope", Slope.Id);
        // Up the Cwm is −z, so its right is +x.
        Assert.True(cloud.Foot.X > Trail.X + 20, $"its wall's foot at x {cloud.Foot.X:F0}, the trail at {Trail.X:F0}");
        Assert.True(cloud.Path[0].Y > Trail.Y + 150, $"it comes from {cloud.Path[0].Y - Trail.Y:F0} m over the trail");
        Assert.Equal(cloud.ToTrail + PowderCloud.Runout, cloud.Length, 6);
        // From the crest of the wall it looked over: nothing on its way down is higher than where it began.
        Assert.All(cloud.Path, point => Assert.True(point.Y <= cloud.Path[0].Y + 1e-9));
    }

    [Fact]
    public void ANamedSlopesWallIsItsOwnAndAnyOtherTheOneThatRisesHigher()
    {
        // A valley whose left wall (−x) rises higher than its right.
        static double Walls(double x, double z) => x < 0 ? -x * 0.8 : x * 0.3;

        Assert.Equal(new V3(1, 0, 0), PowderCloud.Wall("nuptse-slope", V3.Zero, Walls));
        Assert.Equal(new V3(-1, 0, 0), PowderCloud.Wall("west-shoulder-slope", V3.Zero, (x, _) => x));
        Assert.Equal(new V3(-1, 0, 0), PowderCloud.Wall("somewhere", V3.Zero, Walls));
        Assert.Equal(new V3(1, 0, 0), PowderCloud.Wall("somewhere", V3.Zero, (x, _) => x));
    }

    [Fact]
    public void ItsFrontReachesTheTrailAsTheHazardComesDownAndRollsOnSlowing()
    {
        var cloud = Cloud(0.45);

        Assert.Equal(cloud.ToTrail, cloud.Front(0.45), 9);
        Assert.Equal(0.45, cloud.Born(cloud.ToTrail), 9);
        Assert.True(cloud.Front(0) < cloud.ToTrail - 15);
        Assert.True(cloud.Front(3) < cloud.ToTrail + PowderCloud.Runout);
        Assert.True(cloud.Front(1) - cloud.Front(0.45) > cloud.Front(3) - cloud.Front(2.45));
        var trail = cloud.Point(cloud.ToTrail);
        Assert.True(Math.Abs(trail.X - Trail.X) < 3 && Math.Abs(trail.Z - Trail.Z) < 3);
    }

    [Fact]
    public void ItsPowderBoilsUpBehindItAllTheWayUpTheWallAndHangsHalfAMinute()
    {
        var cloud = Cloud();

        Assert.Contains(cloud.Puffs, puff => puff.Born < 0);
        Assert.Contains(cloud.Puffs, puff => puff.Born > 0.45);
        Assert.InRange(cloud.Settles, 20, 60);
        Assert.True(cloud.Shake(0.45) > cloud.Shake(10));
        // At its warning the cloud is already up the wall, at the trail when it comes down.
        Assert.Contains(cloud.Puffs, puff => puff.At(0.45) is { } at && Math.Abs(at.At.X - Trail.X) < 6 && Math.Abs(at.At.Z - Trail.Z) < 6);
    }
}
