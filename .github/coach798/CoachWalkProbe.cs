using System;
using System.Collections.Generic;
using System.Reflection;
using Everest.Climbing;
using Everest.Coaching;
using Everest.Core.Coach;
using Everest.Interface;
using Everest.Walking;
using Godot;

// Only included in the Windows review checkout. Read the real HUD after each draw.
public partial class CoachWalkProbe : Node
{
    private static T Field<T>(object source, string key) =>
        (T)source.GetType().GetField(key, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(source)!;

    private int _phase, _step, _edges, _rings, _changes, _walk;
    private double _yaw, _from;
    private bool? _edge;
    private float _worst;
    private int _captions;
    private ulong _time;

    private Vector3 _before;
    public override void _Ready() => ProcessPriority = 1;
    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is { } view) _before = view.GlobalPosition;
    }

    public string Observe(int frame)
    {
        try { return Read(frame); }
        catch (Exception error) { GD.Print(error); return "failed"; }
    }

    private string Read(int frame)
    {
        var climb = GetNode<Climb>("../Climb");
        var hud = GetNode<WalkHud>("../Hud");
        var coach = Field<ClimbCoach>(hud, "_coach");
        var world = Field<CoachedClimb>(coach, "_world");
        var state = Field<Coach>(coach, "_coach");
        var marks = Field<IReadOnlyList<MarkView>>(coach, "_marked");
        var camera = GetViewport().GetCamera3D();
        var body = world.Player();
        var now = Time.GetTicksUsec();
        var elapsed = (now - _time) / 1000.0;
        _time = now;
        if (camera == null || !hud.Visible || !hud.Hud.IsVisibleInTree() || !climb.Underway ||
            climb.Assisted || body.Dead || body.Falling || Engine.TimeScale != 1)
            throw new InvalidOperationException("Expected an active manual climb and visible live HUD at 1x");
        if (_phase == 0)
        {
            if (frame == 0) _yaw = climb.Look.AimYaw;
            if (frame % 5 == 0) GD.Print($"COACH approach {climb.Along:F3} tip={coach.Tip} reach={world.RopeWithin()}");
            if (climb.Along < 19.45 || world.RopeWithin() != "approach")
            {
                if (climb.Along > 21) throw new InvalidOperationException("Missed the approach rope");
                climb.Driven = (1, 0);
                return "";
            }
            climb.Driven = (0, 0);
            if (coach.Tip != CoachTip.Clip || marks.Count == 0) return "";
            _from = climb.Along;
            _phase = 1;
        }
        // Compare with the actual laid-out subtitle plate after drawing, including the next E hint.
        var sub = Field<VBoxContainer>(hud.Hud, "_subtitle");
        if (marks.Count == 1 && sub.GetChildCount() > 0 && sub.GetChild(0) is Control plate && plate.IsVisibleInTree() && plate.Size.Y > 0)
        {
            float room = plate.GetGlobalRect().Position.Y - marks[0].At.Y;
            _captions++;
            GD.Print($"COACH clearance frame={frame} room={room:F2} key={marks[0].Key}");
            if (room < 20) throw new InvalidOperationException("Insufficient clearance for the ring, arrowhead or key");
        }
        if (_phase == 3)
        {
            if (frame % 3 == 0) GD.Print($"COACH check key second={body.Second} first={body.First} tip={coach.Tip} count={marks.Count} next={(marks.Count > 0 ? marks[0].Key : "-")}");
            if (frame > 150) throw new InvalidOperationException("R did not change the live cue");
            if (body.Second != "approach") return "";
            if (marks.Count == 0 || marks[0].Key != "E" || body.First != null) return "";
            if (_captions == 0) throw new InvalidOperationException("Subtitle overlap not exercised");
            GD.Print($"COACH PASS R clipped {body.Second}, E next. Rings={_rings} edges={_edges} transitions={_changes} moving={_walk} error={_worst:F4}px start={_from:F3} end={climb.Along:F3}");
            return "done";
        }
        var targets = CoachCard.Marks(state, world, hud.Hud.Words.Coach);
        if (marks.Count != 1 || targets.Count != 1 || marks[0].Key != "R" ||
            marks[0].Name != targets[0].Words || coach.Tip != CoachTip.Clip || body.Second != null)
            throw new InvalidOperationException($"Missing live carabiner cue at {climb.Along:F3}, tip={coach.Tip}");
        var mark = marks[0];
        var point = climb.Trail.Place(targets[0].At, targets[0].Side);
        var at = new Vector3((float)point.X, (float)point.Y, (float)point.Z);
        var before = camera.UnprojectPosition(at + (camera.GlobalPosition - _before));
        var screen = GetViewport().GetVisibleRect();
        var centre = screen.GetCenter();
        var raw = camera.UnprojectPosition(at);
        var ray = (raw - centre) / screen.Size;
        bool edge = mark.Toward.HasValue;
        bool change = _edge.HasValue && _edge != edge;
        if (change) _changes++;
        _edge = edge;
        if (edge) _edges++; else _rings++;
        // Independent normalized ray vs. the four safe-area planes. Top and bottom are asymmetric.
        float scale = Mathf.Max(1, Mathf.Max(Mathf.Abs(ray.X) / .30f, ray.Y / .18f));
        scale = Mathf.Max(scale, -ray.Y / .32f);
        var expected = centre + (raw - centre) / scale;
        float drift = mark.At.DistanceTo(expected);
        _worst = Mathf.Max(_worst, drift);
        GD.Print($"COACH draw={frame} ms={elapsed:F2} along={climb.Along:F3} view={climb.Look.Yaw:F3},{climb.Look.Pitch:F3} target={raw} previous={before} mark={mark.At} arrow={edge} error={drift:F4} key={mark.Key}");
        if (camera.IsPositionBehind(at) || !float.IsFinite(drift) || drift > .3f ||
            (mark.Toward is { } arrow && arrow.Dot((raw - centre).Normalized()) < .999f))
            throw new InvalidOperationException("Marker deviated from its target");
        if (_phase == 1)
        {
            // Use the ordinary smoothed first-person look. Start level, look down, pan and return.
            double t = ++_step / 64.0;
            double yaw = _yaw + .88 * Math.Sin(t * Math.Tau);
            double pitch = -.08 - 1.30 * Math.Sin(t * Math.PI) - .68 * Math.Max(0, (t - .80) / .20);
            climb.Look.Turn(yaw - climb.Look.AimYaw, pitch - climb.Look.AimPitch);
            if (_step >= 64)
            {
                _phase = 2;
                climb.Driven = (1, 0);
            }
        }
        else
        {
            ++_walk;
            if (climb.Along > 20.65)
            {
                climb.Driven = (0, 0);
                if (_from >= 20 || _walk < 2 || _changes < 2 || _rings < 2 || _edges < 2)
                    throw new InvalidOperationException("No complete animated crossing of rope start and marker inset");
                _phase = 3;
                return "clip";
            }
        }
        return (change || _step == 1) ? "transition" : "sample";
    }
}
