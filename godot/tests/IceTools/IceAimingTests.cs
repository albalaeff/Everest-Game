using Everest.Content;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Core.Level;
using Everest.Simulation;
using Everest.Tests.Climb;
using Xunit;

namespace Everest.Tests.IceTools;

/// <summary>Where a click's swing goes on the Icefall's first face of ice (<see cref="IceAiming"/>),
/// and the body standing up for its tools (<see cref="ToolStance"/>).</summary>
public class IceAimingTests
{
    /// <summary>The first face's foot and lip, metres along the ground.</summary>
    private const double Foot = 84.25;
    private const double Lip = 88.875;

    private static (IceAiming Aiming, TestIcefall Icefall, Trail Trail, V3 Eyes) AtTheFoot()
    {
        var icefall = new TestIcefall();
        icefall.Physics.Stand(Section.Player, Foot - 0.3, clipped: true);
        var trail = new Trail(icefall.Physics.Terrain.Points[^1].X);
        var view = icefall.Physics.Climber(Section.Player);
        var feet = trail.Place(new Everest.Physics.Point(view.X, view.Y));
        return (new IceAiming(icefall.Physics, Section.Player), icefall, trail, new V3(feet.X, feet.Y + 1.62, feet.Z));
    }

    [Fact]
    public void At_a_faces_foot_the_pick_goes_up_the_face_as_high_as_the_look()
    {
        var (aiming, icefall, trail, eyes) = AtTheFoot();
        var face = icefall.Physics.Terrain.Point(Foot);
        var heading = trail.Heading(-eyes.Z);
        double? last = null;
        foreach (var pitch in new[] { -0.3, 0.0, 0.3, 0.6 })
        {
            var swing = aiming.Aim(Hand.Right, eyes, heading, pitch, 1, out var pick);
            Assert.NotNull(swing);
            Assert.Equal(ToolKind.IceAxe, swing.Value.Which);
            // On the face, a little into it past its foot's line, and higher the higher the look.
            Assert.Equal(face.X, swing.Value.X, 1);
            Assert.InRange(swing.Value.Y, face.Y + 0.9, face.Y + 2.7);
            Assert.True(last is null || swing.Value.Y >= last - 1e-9, $"higher at {pitch}: {swing.Value.Y} after {last}");
            last = swing.Value.Y;
            // To the right hand's side, out of the face towards the eyes.
            Assert.NotNull(pick);
            Assert.True(IceAiming.Rightward(trail, pick.Value.World, 1) > 0, $"to the right: {pick.Value.World}");
            Assert.True(pick.Value.Out.Z > 0.9, $"out of the face: {pick.Value.Out}");
        }
        // The left hand's to the left; turned away from the face, none.
        aiming.Aim(Hand.Left, eyes, heading, 0.3, 1, out var left);
        Assert.True(IceAiming.Rightward(trail, left!.Value.World, 1) < 0);
        Assert.Null(aiming.Aim(Hand.Right, eyes, heading + Math.PI, 0.3, 1, out _));
    }

    [Fact]
    public void With_the_feet_on_the_faces_line_and_the_eyes_leant_past_it_the_pick_still_goes_up_the_face()
    {
        var icefall = new TestIcefall();
        icefall.Physics.Stand(Section.Player, Foot, clipped: true);
        var trail = new Trail(icefall.Physics.Terrain.Points[^1].X);
        var view = icefall.Physics.Climber(Section.Player);
        var feet = trail.Place(new Everest.Physics.Point(view.X, view.Y));
        // The eyes a hand's breadth up the valley of the feet, over the face's foot.
        var eyes = new V3(feet.X, feet.Y + 1.62, feet.Z - 0.12);
        var aiming = new IceAiming(icefall.Physics, Section.Player);
        var heading = trail.Heading(-eyes.Z);
        var swing = aiming.Aim(Hand.Right, eyes, heading, 0.35, 1, out var pick);
        Assert.NotNull(swing);
        Assert.Equal(ToolKind.IceAxe, swing.Value.Which);
        Assert.InRange(swing.Value.Y, icefall.Physics.Terrain.Point(Foot).Y + 0.9, icefall.Physics.Terrain.Point(Foot).Y + 2.7);
        Assert.True(IceAiming.Rightward(trail, pick!.Value.World, 1) > 0);
        Assert.Null(aiming.Aim(Hand.Right, eyes, heading + Math.PI, 0.35, 1, out _));
    }

    [Fact]
    public void Looking_down_at_the_boots_on_the_feet_aims_the_crampons()
    {
        var (aiming, icefall, _, eyes) = AtTheFoot();
        var swing = aiming.Aim(Hand.Right, eyes, 0, -1.1, 1, out var pick);
        Assert.NotNull(swing);
        Assert.Equal(ToolKind.Crampons, swing.Value.Which);
        var view = icefall.Physics.Climber(Section.Player);
        Assert.Equal(view.X + 0.3, swing.Value.X, 9);
        Assert.Null(pick);
        Assert.True(Lip > Foot);
    }

    [Fact]
    public void A_body_stands_up_on_its_front_points_as_far_as_its_tools_take()
    {
        var hanging = ClimberGait.OnIce(0);
        var stance = new Stance(new V3(0, 0.93, 0.02), -0.2, 0, new Pair<V3>(new V3(-0.12, 0.2, -0.14), new V3(0.12, 0.2, -0.14)),
            new Pair<double>(0, 0), new Pair<Hold>(new V3(-0.24, 1.62, -0.3), new V3(0.24, 1.62, -0.3)), 0, 0, new Pair<V3>(V3.Zero, V3.Zero));
        // Nothing to hold, and nothing swinging: hanging back on straight arms, the wrists their own.
        Assert.Equal(0, ToolStance.Standing(0, new Pair<Hold?>(null, null)));
        // A tool right over the head: up on the front points; one at the chest, hanging back.
        var high = new Hold(new V3(0.2, 2.25, -0.35), null, null);
        var low = new Hold(ClimberRig.Shoulder(hanging.Hips, hanging.Lean, 1) + new V3(0, 0.1, -0.35), null, null);
        Assert.Equal(1, ToolStance.Standing(0, new Pair<Hold?>(null, high)));
        Assert.Equal(0, ToolStance.Standing(0, new Pair<Hold?>(null, low)));
        Assert.Equal(0.6, ToolStance.Standing(0.6, new Pair<Hold?>(null, low)), 9);
        var held = new ToolStance();
        // From standing, it sinks back onto the tools at its pace, and its right wrist goes to the tool.
        var posed = held.Held(stance, new Pair<Hold?>(null, low), GaitMode.Ice, 0, 0.1);
        Assert.Equal(0.8, held.Raised, 9);
        Assert.Equal(low.At, posed.Wrists.Right.At);
        Assert.Equal(stance.Wrists.Left.At, posed.Wrists.Left.At);
        for (var frame = 0; frame < 10; frame++)
        {
            posed = held.Held(stance, new Pair<Hold?>(null, low), GaitMode.Ice, 0, 0.1);
        }
        Assert.Equal(0, held.Raised);
        Assert.Equal(stance.Hips.Y + hanging.Hips.Y - 0.93, posed.Hips.Y, 9);
        Assert.Equal(-0.45, posed.Lean, 9);
        // Half a hand's hold: half way from where the wrist would be.
        var half = held.Held(stance, new Pair<Hold?>(low with { Share = 0.5 }, null), GaitMode.Ground, 0, 0.1);
        Assert.Equal(0, ((stance.Wrists.Left.At + low.At) * 0.5).DistanceTo(half.Wrists.Left.At), 9);
        Assert.Equal(1, held.Raised);
    }
}
