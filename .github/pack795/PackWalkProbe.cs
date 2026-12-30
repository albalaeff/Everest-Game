using System;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Physics;
using Everest.Simulation;
using Everest.Walking;
using Godot;

// Windows observer, compiled only in this disposable checkout. Never alters a pose.
public partial class PackWalkProbe : Node, IFigureHook
{
    private Climb _c = null!;
    private Walker _w = null!;
    private FigureFrame? _f;
    private int _stage, _lane, _first, _flat, _neg, _pos, _stop;
    private double _side, _peak;
    private ulong _last;
    private bool _heavy;
    private readonly ClimberRig _plain = ClimberRig.Rest(), _tipped = ClimberRig.Rest();

    public int Order => int.MaxValue;
    public override void _Ready()
    {
        _c = GetNode<Climb>("../Climb");
        _w = GetNode<Walker>("../Walker");
        _heavy = OS.GetEnvironment("PACK_LOAD") == "heavy";
        AddToGroup(IFigureHook.Group);
    }
    public void Posing(FigureFrame frame) { }
    public void Posed(FigureFrame frame)
    {
        if (frame.Who == FigureOf.Own) _f = frame;
    }
    public string Observe(int frame)
    {
        try { return Read(frame); }
        catch (Exception e) { GD.Print(e); return "failed"; }
    }
    private void Next(int stage, int frame)
    {
        _stage = stage;
        _first = frame;
        _c.Driven = (0, 0);
    }
    // Choose two real shoulder lanes by their signed crossfall, independently of the rig.
    private double Lane(int sign)
    {
        var g = _c.Footing.Free ?? throw new InvalidOperationException("No open ground");
        double best = 0, lane = 0;
        for (int i = 15; i <= 37; ++i)
        {
            foreach (int d in new[] { -1, 1 })
            {
                double side = d * i * .1, score = 0;
                var p = _c.Physics.Terrain.Point(11.5);
                if (Math.Abs(g.Reach(p, 0, d, Math.Abs(side))) < Math.Abs(side) - .01) continue;
                for (int j = 0; j < 30; ++j)
                {
                    p = _c.Physics.Terrain.Point(11.6 + j * .13);
                    if (g.Reach(p, side, -1, .12) > side - .12 || g.Reach(p, side, 1, .12) < side + .12) continue;
                    var drop = g.Spot(p, side - .12).Y - g.Spot(p, side + .12).Y;
                    score += Math.Clamp(sign * drop, -.03, .03);
                }
                if (score > best) (best, lane) = (score, side);
            }
        }
        GD.Print($"PACK lane sign={sign} side={lane:F2} score={best:F4}");
        if (lane == 0) throw new InvalidOperationException("No lane with requested slope");
        return lane;
    }
    private string Read(int i)
    {
        var now = Time.GetTicksUsec();
        var ms = (now - _last) / 1000.0;
        _last = now;
        var player = _c.Player;
        var v = _c.Physics.Climber(player);
        var weight = _c.Rules.Packs.Pack(player).Weight;
        var cam = _w.Camera;
        var f = _f;
        _f = null;
        if (f == null || !cam.Current || !cam.GlobalTransform.IsFinite() || _w.Still ||
            _c.Immortal || _c.Assisted || !_c.Underway || Engine.TimeScale != 1 || v.Dead || v.Down || v.Falling)
            throw new InvalidOperationException("Need live first-person walking and normal clock");
        if (i - _first > 225) throw new InvalidOperationException($"Stalled in stage {_stage}");
        if (_stage == 0)
        {
            GD.Print($"PACK initial at={_c.Along:F3} weight={weight:F4} heavy={_heavy}");
            if (_heavy)
                foreach (var item in new[] { PackItem.IceTool, PackItem.Oxygen, PackItem.Oxygen, PackItem.Water })
                    _c.Send(new PackChange(player, item, PackMove.Take));
            Next(1, i);
            return "";
        }
        if (_stage == 1)
        {
            if (i - _first < 6) return "";
            GD.Print($"PACK route {_lane} weight={weight:F4}");
            if (Math.Abs(weight - (_heavy ? 11.641 : 2.701)) > .03) throw new InvalidOperationException("Unexpected load");
            _side = _lane == 0 ? 0 : Lane(_lane == 1 ? 1 : -1);
            _c.God.Teleport(11.5);
            Next(2, i);
            return "";
        }
        if (_stage == 2)
        {
            if (i - _first < 5) return "";
            if (Math.Abs(v.Side - _side) > .11)
            {
                _c.Driven = (0, Math.Sign(_side - v.Side));
                if (i % 12 == 0) GD.Print($"PACK reach along={_c.Along:F3} side={v.Side:F3} target={_side:F3}");
                return "";
            }
            Next(3, i);
            return "";
        }
        var g = _c.Footing.Free ?? throw new InvalidOperationException("Missing ground");
        var p = new Point(v.X, v.Y);
        var drop = g.Spot(p, v.Side - .12).Y - g.Spot(p, v.Side + .12).Y;
        var clear = g.Reach(p, v.Side, -1, .12) <= v.Side - .12 && g.Reach(p, v.Side, 1, .12) >= v.Side + .12;
        var lean = f.Stance.PackLean;
        var ax = f.Pose.Root.Ax.X;
        var a = _c.Along;
        _plain.Pose(f.Stance with { PackLean = 0 });
        _tipped.Pose(f.Stance);
        foreach (var k in new[] { ClimberRig.Pelvis, ClimberRig.FootL, ClimberRig.FootR })
            if (!_plain.Places[k].Equals(_tipped.Places[k])) throw new InvalidOperationException("Anchor changed");
        var dx = _tipped.Places[ClimberRig.Chest].X - _plain.Places[ClimberRig.Chest].X;
        var feet = f.Stance.Ankles;
        GD.Print($"PACK draw={i} ms={ms:F2} route={_lane} stage={_stage} along={a:F3} side={v.Side:F3} on={v.OnTrail} clear={clear} drop={drop:F5} pitch={_c.Look.Pitch:F3} ax={ax:F3} pace={f.Stance.Pace:F3} lean={lean:F6} chest={dx:F6} ankleY={feet.Left.Y:F4},{feet.Right.Y:F4}");
        if (!double.IsFinite(lean) || !double.IsFinite(dx) || Math.Abs(lean) > .1201 || (v.OnTrail && lean != 0))
            throw new InvalidOperationException("Lean invalid or moving on flat trail");
        if (_stage == 3)
        {
            double pitch = -.14 - 1.15 * Math.Clamp((a - 11.9) / .95, 0, 1);
            _c.Look.Turn(0, pitch - _c.Look.AimPitch);
            _c.Driven = (1, 0);
            if (a > 11.8 && a < 15.5 && f.Stance.Pace > .05)
            {
                if (v.OnTrail && _lane == 0) _flat++;
                if (!v.OnTrail && clear && Math.Abs(drop) > .005 && lean * ax * drop > 0 && lean * dx > 0)
                {
                    if (drop > 0) _pos++; else _neg++;
                    _peak = Math.Max(_peak, Math.Abs(lean));
                }
            }
            if (a >= 15.5)
            {
                Next(4, i);
                return "end";
            }
        }
        else if (i - _first > 5 && f.Stance.Pace < .02 && Math.Abs(lean) < .0005)
        {
            _stop++;
            _c.Look.Turn(0, -.14 - _c.Look.AimPitch);
            if (++_lane == 3)
            {
                GD.Print($"PACK result heavy={_heavy} kg={weight:F4} flat={_flat} positive={_pos} negative={_neg} stopped={_stop} peak={_peak:F6}");
                if (_flat < 3 || _pos < 2 || _neg < 2 || _stop != 3)
                    throw new InvalidOperationException("Incomplete measured crossings");
                return "done";
            }
            Next(1, i);
            return "rest";
        }
        return i % 12 == 0 ? "glance" : "sample";
    }
}