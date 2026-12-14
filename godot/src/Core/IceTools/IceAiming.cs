using System;
using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.IceTools;

/// <summary>Where a swing goes where the player looks: the tool and the point of the physics' plane
/// it's put at; the point of the world it's aimed at; and the way out of the ice there, in the world, a
/// length of 1.</summary>
public readonly record struct IcePick(Aimed Swing, V3 World, V3 Out, double Along);

/// <summary>
/// The tool the player's hand goes to where they look, and the point of the physics' plane it goes to
/// (#344, today's <c>IcefallScene.aim</c>): looking down at their boots, on their feet, the crampons,
/// at the ice under their toes; otherwise the ice axe, into the ground where their look meets it
/// within an arm's reach with a tool (<see cref="IceAim"/>), or over the lip of the face at hand where
/// the look goes over it, as a pick is planted to top out; none where the look meets nothing so near.
/// On a face of ice or at its foot, the pick goes as high up it as they look (<see cref="IceReach"/>,
/// #372), to the swinging hand's side of them. Whether the pick goes in there, and how it bites, is
/// the physics' to say. The eyes are the player's own body's, in the world; the look a yaw (0 up the
/// valley, growing to the left) and a pitch (up from level).
/// </summary>
public sealed class IceAiming
{
    /// <summary>Where the crampons go looking down at the boots, ahead of them and down, metres; how
    /// far down the look must be for that; how far over a face's lip a pick is planted to top out; and
    /// how square to a face the look must be, as the cosine of its turn from it, to pick it.</summary>
    private const double Ahead = 0.3;
    private const double Feet = -0.9;
    private const double OverLip = IceReach.OverLip;
    private const double Facing = 0.45;

    private readonly SlopePhysics _physics;
    private readonly string _player;
    private readonly IceAim _aim;
    private readonly IceReach _reach;

    public IceAiming(SlopePhysics physics, string player)
    {
        _physics = physics;
        _player = player;
        _aim = new IceAim(new TerrainGround(physics.Terrain));
        _reach = new IceReach(new PhysicsIce(physics, player));
    }

    /// <summary>
    /// The swing a click of <paramref name="hand"/>'s makes, looking <paramref name="yaw"/> and
    /// <paramref name="pitch"/> from <paramref name="eyes"/>, the body facing <paramref name="way"/>
    /// along the route (1 up it): the crampons at the ice under the toes looking down at them on the
    /// feet, else the ice axe where the look meets the ice; none where it meets nothing so near.
    /// </summary>
    public Aimed? Aim(Hand? hand, V3 eyes, double yaw, double pitch, int way, out IcePick? pick)
    {
        pick = null;
        var view = _physics.Climber(_player);
        if (!view.OnIce && pitch < Feet)
        {
            return new Aimed(ToolKind.Crampons, view.X + way * Ahead, view.Y - 2 * Ahead);
        }
        pick = PickAt(hand, eyes, yaw, pitch, way);
        return pick?.Swing;
    }

    /// <summary>Where the look meets the ice within reach, the swing a click makes there and the point
    /// of the world it's aimed at; none where it meets nothing so near. On a face of ice or at its foot,
    /// the pick goes as high up it as they look, to <paramref name="hand"/>'s side of them, or the side
    /// of the hand that's free to swing next.</summary>
    public IcePick? PickAt(Hand? hand, V3 eyes, double yaw, double pitch, int way)
    {
        var along = _physics.Along(_player);
        var eye = new Point(-eyes.Z, eyes.Y);
        var view = _physics.Climber(_player);
        var face = _physics.Face(along);
        if (face is not null && (view.OnIce || _physics.IceWall(_player) == IceWallEnd.Foot))
        {
            // The hand that swings next is the one not holding the pick they hang from.
            var next = hand ?? (view.PickHands.Count > 0 && view.PickHands[0] == Hand.Right ? Hand.Left : Hand.Right);
            return UpTheFace(face, view.Y, eyes, yaw, pitch, next, way);
        }
        var level = Math.Cos(pitch);
        // The look's direction in the world, a metre long, and its shadow on the physics' plane.
        var toward = new V3(-Math.Sin(yaw) * level, Math.Sin(pitch), -Math.Cos(yaw) * level);
        var look = new Point(Math.Cos(yaw) * level, Math.Sin(pitch));
        if (_aim.Gaze(along, eye, look) is { } hit)
        {
            return new IcePick(new Aimed(ToolKind.IceAxe, hit.X, hit.Y), eyes + toward * hit.Distance, OutAt(hit.Along, eye), hit.Along);
        }
        if (face is null || !_aim.Over(eye, look, _physics.Terrain.Point(face.Top)))
        {
            return null;
        }
        var past = face.Top + Math.Sign(face.Top - face.Foot) * OverLip;
        var beyond = _physics.Terrain.Point(past);
        // Over the lip, as far to the side as the look is where it passes over the pick's place.
        var across = Math.Abs(look.X) < 1e-9 ? 0 : Math.Max((beyond.X - eye.X) / look.X, 0);
        return new IcePick(new Aimed(ToolKind.IceAxe, beyond.X, beyond.Y), eyes + toward * across, OutAt(past, eye), past);
    }

    /// <summary>A pick of <paramref name="hand"/>'s up the face of ice the player is on or at the foot
    /// of, as high up it as they look: to that hand's side of them, as far again to the side as they
    /// look, where their look, level, meets the face; none looking away from it, or with nowhere in
    /// their reach that a pick bites.</summary>
    private IcePick? UpTheFace(FaceEnds face, double feet, V3 eyes, double yaw, double pitch, Hand hand, int way)
    {
        if (_reach.Spot(new ReachedFace(face.Foot, face.Top), feet, pitch) is not { } spot)
        {
            return null;
        }
        var eye = new Point(-eyes.Z, eyes.Y);
        // The look's share up the physics' plane, level, and how far it goes to meet the face. The face
        // is ahead the way they climb it, though the eyes of a climber at its foot, leant in, may be a
        // little past its foot's line: the look must go that way.
        var ahead = Math.Cos(yaw);
        if (ahead * way < Facing)
        {
            return null;
        }
        var across = Math.Max((spot.At.X - eye.X) * way, 0) / Math.Abs(ahead);
        var side = (hand == Hand.Left ? -1 : 1) * ClimberTools.Aside * way;
        return new IcePick(
            new Aimed(ToolKind.IceAxe, spot.At.X, spot.At.Y),
            new V3(eyes.X - Math.Sin(yaw) * across + side, spot.At.Y, -spot.At.X),
            OutAt(spot.Along, eye),
            spot.Along);
    }

    /// <summary>The way out of the ice <paramref name="along"/> the ground, in the world, a length of 1:
    /// square to the line there, towards the eyes, <paramref name="eye"/> in the physics' plane.</summary>
    private V3 OutAt(double along, Point eye)
    {
        var terrain = _physics.Terrain;
        var before = terrain.Point(Math.Max(along - 0.05, 0));
        var after = terrain.Point(Math.Min(along + 0.05, terrain.Length));
        var at = terrain.Point(along);
        var (x, y) = (before.Y - after.Y, after.X - before.X);
        if (x * (eye.X - at.X) + y * (eye.Y - at.Y) < 0)
        {
            (x, y) = (-x, -y);
        }
        var length = Math.Sqrt(x * x + y * y);
        return length < 1e-9 ? new V3(0, 0, 1) : new V3(0, y / length, -x / length);
    }

    /// <summary>How far to a climber's right of the trail's middle a point of the world on the ice is,
    /// the ice's faces running straight across the trail as the world's <c>x</c> does, the climber's
    /// right <paramref name="right"/> along the world's <c>x</c> (1 facing up the valley).</summary>
    public static double Rightward(Trail trail, V3 world, int right) => (world.X - trail.Aside(-world.Z)) * right;

    /// <summary>What the reach reads of the physics for the player: the ground's line, and how an ice
    /// axe's pick swung now would bite.</summary>
    private sealed class PhysicsIce(SlopePhysics physics, string player) : IReachedIce
    {
        public Point Point(double along) => physics.Terrain.Point(along);

        public Bite? Bite(Point at) => physics.PickBite(player, new Swing(ToolKind.IceAxe, at.X, at.Y));
    }
}
