using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Xunit;

namespace Everest.Tests.IceTools;

public class FrontPointsTests
{
    private static GaitFrame Up(double metres, GaitMode mode = GaitMode.Ice) => new(metres, 1.0 / 60, mode, _ => 0, Standing: 1);

    [Fact]
    public void Up_a_face_each_boot_is_kicked_in_where_the_gait_puts_it_down()
    {
        var gait = new ClimberGait();
        var points = new FrontPoints();
        var kicks = new int[2];
        // Onto the face, then up it in steps of every size the physics makes, past the stride's wrap.
        foreach (var metres in new[] { 0.0, 0.004, 0.011, 0.02, 0.003, 0.017, 0.009 }.SelectMany(step => Enumerable.Repeat(step, 40)))
        {
            var stance = gait.Next(Up(metres));
            var kicked = points.Kicked(GaitMode.Ice, stance.Phase);
            Assert.Equal(gait.Landed, kicked);
            foreach (var foot in kicked)
            {
                kicks[foot]++;
            }
        }
        // 2.56 m at 0.22 m a step: each boot in five or six times.
        Assert.InRange(kicks[0], 5, 6);
        Assert.InRange(kicks[1], 5, 6);
    }

    [Fact]
    public void Nothing_is_kicked_off_the_ice_coming_down_a_face_or_on_the_first_frame_on_it()
    {
        var points = new FrontPoints();
        Assert.Empty(points.Kicked(GaitMode.Ground, 0.95));
        // The phase it came onto the face with is no step.
        Assert.Empty(points.Kicked(GaitMode.Ice, 0.02));
        Assert.Empty(points.Kicked(GaitMode.Ice, 0.4));
        Assert.Equal([1], points.Kicked(GaitMode.Ice, 0.55));
        // Back down a little: nothing.
        Assert.Empty(points.Kicked(GaitMode.Ice, 0.5));
        Assert.Empty(points.Kicked(GaitMode.Ice, 0.98));
        // Over the stride's wrap.
        Assert.Equal([0], points.Kicked(GaitMode.Ice, 0.03));
        Assert.Empty(points.Kicked(GaitMode.Ground, 0.4));
        Assert.Empty(points.Kicked(GaitMode.Ice, 0.6));
    }

    [Fact]
    public void A_boots_sole_is_under_its_ankle_and_the_heading_is_the_way_the_figure_faces()
    {
        var gait = new ClimberGait();
        var stance = gait.Next(Up(0));
        foreach (var heading in new[] { 0.0, 0.7, -2.4, Math.PI })
        {
            var pose = new FigurePose();
            pose.Place(3, 10, -40, heading);
            pose.Pose(stance);
            for (var foot = 0; foot < 2; foot++)
            {
                var (sole, facing) = FrontPoints.Boot(pose, foot);
                Assert.Equal(0, Math.Sin(facing - heading), 9);
                Assert.True(Math.Cos(facing - heading) > 0);
                // Near the ground under the figure, a hand's width to its side and near its middle.
                Assert.InRange(sole.Y, 9.9, 10.25);
                var local = new V3(sole.X - 3, 0, sole.Z + 40);
                var right = new V3(Math.Cos(heading), 0, -Math.Sin(heading));
                Assert.InRange(local.Dot(right) * (foot == 0 ? -1 : 1), 0.03, 0.3);
                Assert.InRange(local.Length, 0.03, 0.45);
            }
        }
    }
}
