using System;
using System.Linq;
using Everest.Climbing;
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
    private const string Line = "first-crevasse";
    // The historical manual catch crossed this part of the intact ladder (#557/#558).
    private const double SlipAt = 36.82;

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

    public bool Stage()
    {
        if (!_climb.Underway || _climb.Assisted || _climb.Immortal ||
            _climb.God.State.Speed != 1 || !_level.IsVisibleInTree())
        {
            return false;
        }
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

    public bool Slip()
    {
        if (_slipped || !OnTarget())
        {
            return false;
        }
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
        if (frame?.Eyes is { } eyes && camera.Current && camera.GlobalTransform.IsFinite())
        {
            mismatch = at.DistanceTo(new Vector3((float)eyes.X, (float)eyes.Y, (float)eyes.Z));
            _terrain.Around(frame.Pose.OnBone(ClimberRig.Pelvis, 0, 0, 0));
            ice = _terrain.Depth(new V3(at.X, at.Y, at.Z), out _);
            limbs = double.PositiveInfinity;
            foreach (var point in FallingBody.Points.AsSpan(10, 8))
            {
                var joint = frame.Pose.OnBone(point.Bone, point.At.X, point.At.Y, point.At.Z);
                limbs = Math.Min(limbs, _terrain.Depth(joint, out _) - point.Radius);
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
            ["first_chord"] = ropes is { Count: 2 } ? Chord(ropes[0]) : 0,
            ["second_chord"] = ropes is { Count: 2 } ? Chord(ropes[1]) : 0,
            ["yaw"] = _climb.Look.Yaw,
        };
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
