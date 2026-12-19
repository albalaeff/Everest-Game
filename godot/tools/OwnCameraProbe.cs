using System;
using System.Linq;
using Everest.Climbers;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Everest.Simulation;
using Everest.Walking;
using Godot;
using Shadow = Godot.GeometryInstance3D.ShadowCastingSetting;

// Opt-in scene check. Observe the last figure hook without changing the pose or camera.
public partial class OwnCameraProbe : Node, IFigureHook
{
    private Climb _climb = null!;
    private Walker _walker = null!;
    private FigureFrame? _frame;

    public int Order => int.MaxValue;

    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        _walker = GetNode<Walker>("../Walker");
        AddToGroup(IFigureHook.Group);
    }

    public void Posing(FigureFrame frame) { }

    public void Posed(FigureFrame frame)
    {
        if (frame.Who == FigureOf.Own)
        {
            _frame = frame;
        }
    }

    public void Knock()
    {
        _climb.Physics.Knock(_climb.Player, _climb.Expedition.Step);
        Turn();
    }

    public void Enter()
    {
        _climb.God.Teleport(_climb.Mountain.Route.Tents.Camps[0].Doors[0]);
        _climb.Send(new TentDoorway(_climb.Player, Going.In));
    }

    public void Leave() => _climb.Send(new TentDoorway(_climb.Player, Going.Out));

    // Past the former 1.45 rad cutoff, with the head angled down.
    public void Turn() => _climb.Look.Face((_climb.BodyHeading ?? _climb.Look.Yaw) + 1.85, -1.1);

    public string Sample()
    {
        var frame = _frame;
        _frame = null;
        var camera = _walker.Camera;
        var body = _climb.Physics.Climber(_climb.Player);
        if (frame is null || _walker.Still || !camera.Current || !camera.GlobalTransform.IsFinite()
            || _climb.Immortal || body.Dead || body.Down)
        {
            return "invalid pose or camera";
        }
        var own = GetNode<Node3D>("../Climbers/Own");
        var parts = own.GetChildren().OfType<MeshInstance3D>().Where(m => m.IsVisibleInTree()).ToArray();
        // The visible sculpt (including boots) and clothing share one whole-body shadow caster.
        if (parts.Count(m => m.CastShadow == Shadow.Off) != 2
            || parts.Count(m => m.CastShadow == Shadow.ShadowsOnly) != 1)
        {
            return "missing body, garments or shadow";
        }
        var gear = GetNode<Node3D>("../Ropework/Own");
        if (gear.IsVisibleInTree() != (_climb.Passing?.Body is null))
        {
            return "rope gear missing outside or visible in tent";
        }
        var gloves = own.GetNode<Node3D>("Gloves");
        foreach (var side in new[] { "Left", "Right" })
        {
            var hands = new[] { gloves.GetNode<Node3D>("Open" + side), gloves.GetNode<Node3D>("Closed" + side),
                gear.GetNode<Node3D>("glove-" + side.ToLowerInvariant()) };
            if (hands.Count(hand => hand.IsVisibleInTree()) != 1)
            {
                return $"missing or duplicate {side} glove";
            }
        }
        if (frame.Eyes is { } eyes)
        {
            var expected = new Vector3((float)eyes.X, (float)eyes.Y, (float)eyes.Z);
            if (camera.GlobalPosition.DistanceTo(expected) > 0.0001f)
            {
                return "camera left falling head";
            }
            return body.Falling ? "fall" : "rising";
        }
        if (body.Falling)
        {
            return "no fall eyes";
        }
        var passage = _climb.Passing?.Passage ?? Passage.Outside;
        if (passage == Passage.ComingOut && SleeveAtCamera(camera))
        {
            return "garment in front of the near plane on tent exit";
        }
        return passage.ToString();
    }

    // Sample the worn garment in the box from the eye to the 16:9 near plane.
    // The headless viewport itself is square. Use the same view as the rendered smoke.
    private bool SleeveAtCamera(Camera3D camera)
    {
        var figure = GetNode<Figure>("../Climbers/Own");
        var cloth = GetNode<Climbers>("../Climbers").Kit!.GarmentGeometry;
        var bones = Enumerable.Range(0, ClimberRig.Count).Select(figure.Pose.Skin).ToArray();
        var points = cloth[Geometry.Position];
        var indices = cloth[Geometry.Bones];
        var weights = cloth[Geometry.Weights];
        var view = camera.GlobalTransform.AffineInverse() * figure.GlobalTransform;
        var halfHeight = camera.Near * Math.Tan(camera.Fov * Math.PI / 360);
        for (var p = 0; p < points.Count; p++)
        {
            var v = V3.Zero;
            for (var i = 0; i < 4; i++)
            {
                v += bones[(int)indices[p, i]].Point(points.Vector(p)) * weights[p, i];
            }
            var eye = view * new Vector3((float)v.X, (float)v.Y, (float)v.Z);
            if (eye.Z <= 0 && eye.Z >= -camera.Near && Math.Abs(eye.Y) <= halfHeight
                && Math.Abs(eye.X) <= halfHeight * 16 / 9)
            {
                return true;
            }
        }
        return false;
    }
}
