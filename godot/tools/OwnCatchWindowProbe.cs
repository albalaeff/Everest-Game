using System;
using System.Linq;
using System.Reflection;
using Everest.Climbing;
using Everest.Core.Climb;
using Everest.Climbers;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Ropework;
using Everest.Core.Ropes;
using Everest.Physics;
using Everest.Ropework;
using Everest.Simulation;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest;

public partial class OwnCatchWindowProbe : Node, IFigureHook
{
    private const double Seed = 3840161319;
    private static readonly MethodInfo? Restart = typeof(Climb).GetMethod("Restart", BindingFlags.Instance | BindingFlags.NonPublic);
    private const string Line = "first-crevasse";
    // The historical manual catch crossed this part of the intact ladder (#557/#558).
    private const double SlipAt = 36.82;

    private static readonly FieldInfo? SolverField = typeof(RopeGear).GetField("_fall", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? GroundField = typeof(RopeGear).GetField("_ground", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly string[] LimbNames =
        ["left elbow", "right elbow", "left wrist", "right wrist", "left knee", "right knee", "left ankle", "right ankle"];

    private Climb _climb = null!;
    private Walker _walker = null!;
    private Level _level = null!;
    private FallTerrain _terrain = null!;
    private FigureFrame? _frame;
    private bool _slipped;

    public int Order => int.MaxValue;

    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        _walker = GetNode<Walker>("../Walker");
        _level = GetNode<Level>("../Level");
        var icefall = _level.Icefall;
        _terrain = new FallTerrain(_climb.Physics.Terrain, _climb.Trail, icefall.Ground.Drawn.HeightAt,
            _climb.Physics.Ice, icefall.Shape.Rubble);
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

    public bool ReadyForReplay() => _frame is not null && GetNodeOrNull<RopeGear>("../Ropework/Own") is not null;

    public bool Stage()
    {
        if (!_climb.Underway || _climb.Assisted || _climb.Immortal ||
            _climb.God.State.Speed != 1 || !_level.IsVisibleInTree())
        {
            return false;
        }
        if (Restart is null || ClimbChoices.Load(Main.Saves) is not { } choices)
        {
            return false;
        }
        Restart.Invoke(_climb, [choices.Make(_climb.Mountain, Seed)]);
        if (_climb.Expedition.Scenario.Seed != Seed)
        {
            return false;
        }
        var icefall = _level.Icefall;
        _terrain = new FallTerrain(_climb.Physics.Terrain, _climb.Trail, icefall.Ground.Drawn.HeightAt,
            _climb.Physics.Ice, icefall.Shape.Rubble);
        _climb.God.Calm();
        _climb.God.Hour("08:00");
        var ladder = _climb.Mountain.Route.Layout.Ladders.Single(item => item.Id == Line);
        var at = _climb.God.Teleport(ladder.From);
        if (_climb.Sherpa is { } sherpa)
        {
            _climb.God.Teleport(ladder.To + 60, sherpa);
        }
        var body = _climb.Physics.Climber(_climb.Player);
        GD.Print($"CATCH STAGE seed={_climb.Expedition.Scenario.Seed} along={at:F3} x={body.X:F3} first={body.First} second={body.Second}");
        return body.First == Line && body.Second == Line &&
            _climb.Physics.LadderCondition(Line) == LadderCondition.Whole;
    }

    public int Step() => _climb.Expedition.Step;

    public Vector3 SideFocus()
    {
        if (_frame is not { } frame)
        {
            return _walker.Camera.GlobalPosition;
        }
        var chest = frame.Pose.OnBone(ClimberRig.Chest, 0, 0, 0);
        return new Vector3((float)chest.X, (float)chest.Y, (float)chest.Z);
    }

    public Vector3 SideOffset()
    {
        var body = _climb.Physics.Climber(_climb.Player);
        var drift = (float)_climb.Trail.Drift(body.X);
        return new Vector3(1, 0, drift).Normalized() * 2.4f + Vector3.Up * 0.3f;
    }

    public bool Slip()
    {
        if (_slipped || !OnTarget())
        {
            return false;
        }
        GD.Print($"CATCH SLIP step={_climb.Expedition.Step}");
        _slipped = true;
        _climb.God.Slip();
        return true;
    }

    public bool OnTarget()
    {
        var body = _climb.Physics.Climber(_climb.Player);
        return !body.Falling && body.Ladder == Line && body.X >= SlipAt &&
            body.First == Line && body.Second == Line &&
            _climb.Physics.LadderCondition(Line) == LadderCondition.Whole &&
            GetNodeOrNull<RopeGear>("../Ropework/Own")?.Ropes.Anchors() is [not null, not null];
    }

    public Godot.Collections.Dictionary Sample()
    {
        var body = _climb.Physics.Climber(_climb.Player);
        var camera = _walker.Camera;
        var at = camera.GlobalPosition;
        var frame = _frame;
        var gear = GetNodeOrNull<RopeGear>("../Ropework/Own");
        var both = gear?.Ropes.Anchors() is [not null, not null];
        double mismatch = -1, ice = -1, limbs = -1;
        string contact = "";
        if (frame?.Eyes is { } eyes && camera.Current && camera.GlobalTransform.IsFinite())
        {
            mismatch = at.DistanceTo(new Vector3((float)eyes.X, (float)eyes.Y, (float)eyes.Z));
            _terrain.Around(frame.Pose.OnBone(ClimberRig.Pelvis, 0, 0, 0));
            ice = _terrain.Depth(new V3(at.X, at.Y, at.Z), out _);
            limbs = double.PositiveInfinity;
            var firstLimb = FallingBody.At.Elbows.Left;
            var nearest = 0;
            V3 nearestJoint = default;
            for (var index = firstLimb; index < FallingBody.Points.Length; index++)
            {
                var point = FallingBody.Points[index];
                var joint = frame.Pose.OnBone(point.Bone, point.At.X, point.At.Y, point.At.Z);
                var clearance = _terrain.Depth(joint, out _) - point.Radius;
                if (clearance < limbs)
                {
                    limbs = clearance;
                    nearest = index;
                    nearestJoint = joint;
                }
            }
            if (body.Falling && gear is not null && limbs < -0.035 && nearest >= firstLimb)
            {
                contact = Contact(gear, nearest, LimbNames[nearest - firstLimb], nearestJoint, limbs);
            }
        }
        var ropes = gear?.Ropes.Ropes;
        return new Godot.Collections.Dictionary
        {
            ["x"] = body.X,
            ["y"] = body.Y,
            ["ladder"] = body.Ladder ?? "",
            ["side"] = body.Side,
            ["held"] = body.HeldBack?.ToString() ?? "",
            ["walk"] = body.Walking.ToString(),
            ["jumar"] = body.JumarHeld,
            ["falling"] = body.Falling,
            ["hanging"] = body.Hanging,
            ["both"] = both && body.First == Line && body.Second == Line,
            ["drawn"] = gear is not null && gear.IsVisibleInTree() && gear.Ropes.Shown,
            ["injured"] = body.Down || body.Dead || body.Hauled,
            ["step"] = _climb.Expedition.Step,
            ["eye"] = at,
            ["mismatch"] = mismatch,
            ["ice"] = double.IsFinite(ice) ? ice : -1,
            ["limbs"] = double.IsFinite(limbs) ? limbs : -1,
            ["contact"] = contact,
            ["first_chord"] = ropes is { Count: 2 } ? Chord(ropes[0]) : 0,
            ["second_chord"] = ropes is { Count: 2 } ? Chord(ropes[1]) : 0,
            ["yaw"] = _climb.Look.Yaw,
        };
    }

    private string Contact(RopeGear gear, int index, string name, V3 joint, double clearance)
    {
        if (SolverField?.GetValue(gear) is not ClimberFall fall ||
            GroundField?.GetValue(gear) is not IFallGround ground)
        {
            return "Visual solver unavailable";
        }
        // Read the same collision surface the live visual solver last used without resetting its lift.
        var particle = fall.Body.Point(index);
        var radius = FallingBody.Points[index].Radius;
        var posed = ground.Depth(joint, out _) - radius;
        var solved = ground.Depth(particle, out _) - radius;
        var drawn = _level.Icefall.Ground.Drawn.HeightAt(joint.X, joint.Z);
        var jointAt = new Vector3((float)joint.X, (float)joint.Y, (float)joint.Z);
        var cameraLocal = _walker.Camera.ToLocal(jointAt);
        return FormattableString.Invariant(
            $"joint={name} posed=({joint.X:F4},{joint.Y:F4},{joint.Z:F4}) solver=({particle.X:F4},{particle.Y:F4},{particle.Z:F4}) radius={radius:F4} probe={clearance:F4} live_pose={posed:F4} live_particle={solved:F4} drawn_vertical={joint.Y - drawn - radius:F4} camera=({cameraLocal.X:F4},{cameraLocal.Y:F4},{cameraLocal.Z:F4}) near={_walker.Camera.Near:F4}");
    }

    public bool Airborne()
    {
        var latest = _climb.Physics.Save().GetProperty("climbers").EnumerateArray()
            .Select(JsonState.To<ClimberSave>).Single(c => c.Id == _climb.Player).Falling;
        if (latest is null)
        {
            return false;
        }
        GD.Print($"CATCH PHYSICS drop={latest.Top - latest.Lowest:F4} speed={latest.Speed:F4} grounded={latest.Grounded} impact={latest.Impact ?? 0:F4} pulled={latest.Pulled ?? false}");
        return !latest.Grounded && (latest.Impact ?? 0) <= 1e-6 && latest.Pulled != true;
    }

    private static double Chord(SoftRope rope)
    {
        var span = rope.Point(0) - rope.Point(rope.Length);
        return Math.Sqrt(span.Dot(span));
    }
}
