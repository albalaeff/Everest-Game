using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class OwnEyesTests
{
    [Theory]
    [InlineData(0, -1.25)]
    [InlineData(0.9, 0)]
    [InlineData(-1.1, 0.6)]
    public void LookingStraightDownLevelOrUpKeepsTheOriginalEyes(double yaw, double pitch)
    {
        var pose = new FigurePose();
        pose.Place(9, 28, -155, 1.3);
        pose.Pose(ClimberRig.RestStance with { Lean = 0.32 });
        Today.Near(pose.Eyes(yaw, pitch), pose.FirstPersonEyes(yaw, pitch), 1e-10, "unchanged look");
    }

    [Theory]
    [InlineData(GaitMode.Ground)]
    [InlineData(GaitMode.Across)]
    [InlineData(GaitMode.Upright)]
    [InlineData(GaitMode.Ice)]
    public void LookingDownEitherSideClearsTheWornJacket(GaitMode mode)
    {
        var pose = new FigurePose();
        var stance = new ClimberGait().Next(new GaitFrame(0, 1.0 / 30, mode, _ => 0));
        pose.Pose(stance);
        var cloth = GarmentModels.Parse(Today.Bytes("garments/garments.bin"));
        var bones = Enumerable.Range(0, ClimberRig.Count).Select(pose.Skin).ToArray();
        var points = cloth[Geometry.Position];
        var indices = cloth[Geometry.Bones];
        var weights = cloth[Geometry.Weights];
        var worn = new V3[points.Count];
        for (var point = 0; point < points.Count; point++)
        {
            for (var i = 0; i < 4; i++)
            {
                worn[point] += bones[(int)indices[point, i]].Point(points.Vector(point)) * weights[point, i];
            }
        }

        // Even a corner of the 30 mm near plane at vertical 70 degrees, 16:9, is under 53 mm away.
        foreach (var yaw in new[] { -1.1, -0.8, 0, 0.8, 1.1 })
        {
            var eye = pose.FirstPersonEyes(yaw, -1.25);
            var nearest = worn.Min(point => point.DistanceTo(eye));
            Assert.True(nearest > 0.053, $"{mode}, yaw {yaw}: {nearest * 1000:F1} mm to the garment");
        }
    }
}
