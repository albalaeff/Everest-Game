using Godot;

namespace Everest.Kathmandu;

/// <summary>The 4×4's front right door: Hero.glb's own part with its pane and mirror, and the lining that
/// Cabin.glb keeps apart for it. Hands take it at three places, all in the frame of the shut door.</summary>
internal sealed class DriverDoor
{
    /// <summary>How far it swings where there is room, and the least a person gets through.</summary>
    internal const float Wide = .89f, Narrow = .56f;
    /// <summary>From the pin to the latch.</summary>
    internal const float Reach = 1.27f;
    /// <summary>The upright its hinges turn about, on the chassis.</summary>
    internal static readonly Vector3 Pin = new(.978f, 0, -.937f);
    private static readonly Vector3 Handle = new(1.014f, .315f, .165f);
    private static readonly Vector3 Lever = new(.797f, .297f, -.315f);
    private static readonly Vector3 Loop = new(.782f, .285f, -.07f);
    private static readonly Vector3 Skin = new(.986f, .345f, .262f);

    private readonly Node3D _hinge = new() { Name = "DriverDoor", Position = Pin };
    private readonly Node3D _inside = new() { Visible = false };

    /// <summary>How far open it stands, in radians.</summary>
    internal float Angle { get; private set; }

    internal DriverDoor(Node3D car, ExpeditionBody body)
    {
        car.AddChild(_hinge);
        body.Hang(_hinge, "Door", ExpeditionBody.Road - Pin);
        body.Hang(_hinge, "DoorGlass", ExpeditionBody.Road - Pin, body.Panes);
        _hinge.AddChild(_inside);
    }

    /// <summary>Something of the cabin that goes with the door, given where it is while that is shut.</summary>
    internal MeshInstance3D Line(Mesh mesh) => Model.Part(_hinge, mesh, -Pin);

    /// <summary>The live glass of its mirror, there for the driver's own eyes only.</summary>
    internal void Reflect(Mesh glass, Vector3 at) =>
        Model.Part(_inside, glass, at - Pin).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

    internal void ShowMirror(bool show) => _inside.Visible = show;

    internal void Set(float angle)
    {
        if (angle == Angle) return;
        Angle = angle;
        _hinge.Basis = new Basis(Vector3.Up, angle);
    }

    /// <summary>A place of the shut door on the chassis once it stands open so far.</summary>
    internal static Transform3D Pose(float angle)
    {
        var swing = new Basis(Vector3.Up, angle);
        return new(swing, Pin - swing * Pin);
    }

    /// <summary>The door's leaf as a box on the chassis, for looking what stands in its way.</summary>
    internal static Transform3D Leaf(float angle) => Pose(angle) * new Transform3D(Basis.Identity, new(.96f, .42f, -.29f));
    internal static readonly Vector3 LeafSize = new(.11f, 1.16f, 1.22f);

    // Fingers run along a palm's X and close towards its Y, round a bar on its Z.
    /// <summary>Hooked under the outer handle from below. The wrist turns less than the door does.</summary>
    internal Traveller.Contact Outer(Transform3D car, float weight) => Hand(car, Handle,
        new Basis(Vector3.Up, -.45f * Angle) * new Basis(Vector3.Back, -.45f)
        * new Basis(Vector3.Left, Vector3.Up, Vector3.Forward), weight, 1);

    /// <summary>Behind the small lever inside that lets the latch go.</summary>
    internal Traveller.Contact Release(Transform3D car, float weight) => Hand(car, Lever,
        new Basis(Vector3.Up, .35f) * new Basis(Vector3.Right, Vector3.Down, Vector3.Forward), weight, .8f);

    /// <summary>Round the loop on the lining, from above.</summary>
    internal Traveller.Contact Pull(Transform3D car, float weight) => Hand(car, Loop,
        new Basis(Vector3.Up, -.5f * Angle) * new Basis(Vector3.Back, -.3f)
        * new Basis(Vector3.Right, Vector3.Down, Vector3.Forward), weight, 1);

    /// <summary>The flat of the hand on the paint behind the handle, to push it shut.</summary>
    internal Traveller.Contact Push(Transform3D car, float weight) => Hand(car, Skin,
        new Basis(Vector3.Forward, Vector3.Left, Vector3.Up), weight, .12f);

    private Traveller.Contact Hand(Transform3D car, Vector3 at, Basis palm, float weight, float curl)
    {
        var pose = car * Pose(Angle);
        return new(pose * at, pose.Basis * palm, weight, curl);
    }
}
