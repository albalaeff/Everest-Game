using System;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;

namespace Everest.Core.IceTools;

/// <summary>The player's empty hand beside a single ice axe. The gait's raised wrist is for
/// climbing with tools in both fists. Here the open fingers trail up the face, then let go
/// as the lip comes past the shoulder. This hand never carries weight in the simulation.</summary>
public sealed class IceBrace(OwnHands hands)
{
    private const double Rest = 0.95;
    private const double ReachSeconds = 0.25;
    private const double OpenGrip = 0.78;
    private const double Raised = 1.62; // ClimberGait.OnTheIce
    private const double Clearance = 0.00025; // just clear of the face at mesh precision

    private static readonly V3 HandMargin = new(0.10, 0, 0);

    private int _side = -1;
    private double _time;
    private V3 _from;
    private FaceEnds? _ends;
    private Icefall? _icefall;
    private BraceFace? _face;
    private V3 _normal;
    private bool _supported;
    private double _touch;
    private Hold _hold;
    private bool _atLip;

    public bool Active => _side >= 0;

    public void Reach(FigureFrame frame, int side, double lipY, Icefall? icefall, FaceEnds ends)
    {
        if (icefall != _icefall || _ends != ends)
        {
            _icefall = icefall;
            _ends = ends;
            _face = icefall is null ? null : BraceFace.Find(icefall, ends);
        }
        Reach(frame, side, lipY, _face);
    }

    internal void Reach(FigureFrame frame, int side, double lipY, BraceFace? face)
    {
        _face = face;
        var root = frame.Pose.Root;
        var stance = frame.Stance;
        var sign = side == 0 ? -1 : 1;
        var high = lipY - root.Origin.Y;
        _atLip = high < 0.5;
        var shoulder = frame.Pose.Rig.Places[side == 0 ? ClimberRig.UpperArmL : ClimberRig.UpperArmR];
        var letGo = HandTool.Smooth((1.5 - high) / 0.45);
        var wrist = new V3(sign * 0.25, Math.Min(shoulder.Y + 0.14, high - 0.18), 0);
        // Aim just below the fingers. A lost surface eases back to rest from the
        // last posed wrist, including when the same hand finds the face again.
        var aim = root.Point(wrist + V3.Up * 0.09);
        var hit = face?.At(aim);
        // Let go before the curled fingers can cross a lateral boundary.
        var supported = hit is { } wall && Math.Abs(aim.Z - wall.Z) < ClimberRig.UpperArm + ClimberRig.Forearm &&
            face?.At(aim - HandMargin) is not null && face?.At(aim + HandMargin) is not null;
        if (side != _side || supported != _supported)
        {
            _from = frame.Pose.HandFrame(side).Origin;
            _side = side;
            _supported = supported;
            _time = 0;
        }
        _time += frame.Seconds;
        var reach = HandTool.Smooth(_time / ReachSeconds);
        if (supported && hit is { } surface && face is { } patch)
        {
            _normal = surface.Normal;
            // Ropework reads this approach before claiming a hand. Leave that
            // reference on the route and fit the glove only after the hooks.
            wrist = wrist with { Z = (patch.CentreZ + 0.13 - aim.Z) / root.Az.Z };
        }
        else
        {
            letGo = 1;
        }
        var rest = new V3(sign * 0.29, Rest, -0.045);
        _hold = new Hold(_from.Lerp(wrist.Lerp(rest, letGo), reach), new V3(sign * 0.1, -0.8, 0));
        frame.Stance = stance with { Wrists = stance.Wrists.With(side, _hold) };
        frame.Grips = frame.Grips.With(side, OpenGrip * (1 - letGo));
        _touch = reach * (1 - letGo);
    }

    /// <summary>The wrist turns as the elbow bends. Refine the empty hand's depth from the
    /// nearest point of the actual open glove. Skip any hold taken over by a later hook.</summary>
    public void Touch(FigureFrame frame)
    {
        if (_touch <= 0 || frame.Stance.Wrists[_side] != _hold || _face is not { } face)
        {
            return;
        }
        var pose = frame.Pose;
        var touch = _touch;
        if (touch == 1 && frame.Receiving is { Elbow: { } elbow } target && _hold.Elbow is { } from)
        {
            // Finish bracing first. Allow 370 ms to cross, and wait for the shaft
            // to descend from shoulder height by 25 cm even on a slower lift.
            var lift = Math.Min((_time - ReachSeconds) / 0.37, (1.57 - target.At.Y) / 0.25);
            if (lift > 0)
            {
                // Pass on the body side of the shaft, then come in one glove width
                // above the occupied grip. Only the next pick changes hands.
                var across = HandTool.Smooth(lift);
                var backOff = 0.015 + 0.115 * HandTool.Smooth((1.28 - lift) / 0.48);
                var beside = target.At + new V3(0, 0.09, backOff);
                var at = _hold.At.Lerp(beside, across) + new V3(0, 0, 0.38 * across * across * (1 - across));
                var receiving = new Hold(at, from.Lerp(elbow, across));
                frame.Stance = frame.Stance with { Wrists = frame.Stance.Wrists.With(_side, receiving) };
                pose.Again(frame.Stance, frame.Grips);
                touch *= 1 - across;
            }
        }
        var glove = hands.Open[_side];
        var points = glove.Glove[Geometry.Position].Data;
        var back = pose.Root.Inverse().Direction(new V3(0, 0, 1));
        // Three fitting passes, with at most two extra outward corrections for
        // the fast elbow turn on entry and release.
        for (var pass = 0; pass < 5; pass++)
        {
            var world = pose.Root * pose.HandFrame(_side) * glove.Fit;
            // The tangent selects a support vertex. Its depth must come from the
            // finite triangle under that vertex, even when it crosses a cell edge.
            var x = _normal.Dot(world.Ax);
            var y = _normal.Dot(world.Ay);
            var z = _normal.Dot(world.Az);
            var nearest = double.PositiveInfinity;
            var index = 0;
            for (var i = 0; i < points.Length; i += 3)
            {
                var depth = x * points[i] + y * points[i + 1] + z * points[i + 2];
                if (depth < nearest)
                {
                    nearest = depth;
                    index = i;
                }
            }
            var tip = world.Point(new V3(points[index], points[index + 1], points[index + 2]));
            if (face.At(tip) is not { } hit)
            {
                break;
            }
            _normal = hit.Normal;
            var off = hit.Z + Clearance - tip.Z;
            if (Math.Abs(off) < 0.0001 || (pass >= 3 && off < 0))
            {
                break;
            }
            // Pull clear immediately. Only move toward the face as the fingers reach it.
            off *= 0.7 * (off < 0 ? touch : 1);
            var wrists = frame.Stance.Wrists;
            var wrist = wrists[_side];
            var moved = wrist with { At = wrist.At + back * off };
            frame.Stance = frame.Stance with { Wrists = wrists.With(_side, moved) };
            pose.Again(frame.Stance, frame.Grips);
        }
    }

    /// <summary>On the first steps over the lip the gait still blends from its high wrist.
    /// Return from the lowered hand instead. Any other hand task takes over immediately.</summary>
    public void Leave(FigureFrame frame, bool ontoGround)
    {
        _touch = 0;
        if (_side < 0)
        {
            return;
        }
        var wrists = frame.Stance.Wrists;
        var returning = wrists[_side].At;
        if (ontoGround && _atLip && frame.Mode is (GaitMode.Ground or GaitMode.Ice) && returning.Y > Rest)
        {
            var blend = HandTool.Smooth((Raised - returning.Y) / (Raised - Rest));
            var lowered = _hold.At.Lerp(returning, blend) with { Y = Rest };
            frame.Stance = frame.Stance with { Wrists = wrists.With(_side, new Hold(lowered)) };
            frame.Grips = frame.Grips.With(_side, 0);
            return;
        }
        _side = -1;
    }
}

/// <summary>Only the corridor rows of this ascent. Vertical triangles have zero area
/// in a ground height query, so intersect them in XY, using GroundPiece's diagonal.</summary>
internal readonly record struct BraceFace(Sheet Sheet, int First, int Last)
{
    public double CentreZ => Sheet.Positions[3 * (First * Sheet.Columns + Sheet.Columns / 2) + 2];

    public static BraceFace? Find(Icefall icefall, FaceEnds ends)
    {
        var rows = icefall.Shape.Rows;
        var first = 0;
        while (first < rows.Count && rows[first].Along < ends.Foot - 1e-6)
        {
            first++;
        }
        var last = first;
        while (last + 1 < rows.Count && rows[last + 1].Along <= ends.Top + 1e-6)
        {
            last++;
        }
        return last > first ? new BraceFace(icefall.Ground.Drawn.Sheets[0], first, last) : null;
    }

    public (double Z, V3 Normal)? At(V3 point)
    {
        var p = Sheet.Positions;
        var width = Sheet.Columns;
        V3 Vertex(int i) => new(p[3 * i], p[3 * i + 1], p[3 * i + 2]);
        (double Z, V3 Normal)? front = null;
        void Test(V3 a, V3 b, V3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var normal = ab.Cross(ac);
            if (normal.Z <= 1e-9)
            {
                return;
            }
            var ap = point - a;
            var u = ap.X * ac.Y - ap.Y * ac.X;
            var v = ab.X * ap.Y - ab.Y * ap.X;
            if (u >= -1e-12 && v >= -1e-12 && u + v <= normal.Z + 1e-12)
            {
                var z = a.Z + (ab.Z * u + ac.Z * v) / normal.Z;
                if (front is null || z > front.Value.Z)
                {
                    front = (z, normal);
                }
            }
        }
        for (var row = First; row < Last; row++)
        {
            for (var i = row * width; i < (row + 1) * width - 1; i++)
            {
                var j = i + width;
                if (point.X < Math.Min(p[3 * i], p[3 * j]))
                {
                    break;
                }
                if (point.X <= Math.Max(p[3 * (i + 1)], p[3 * (j + 1)]))
                {
                    Test(Vertex(i), Vertex(i + 1), Vertex(j));
                    Test(Vertex(j), Vertex(i + 1), Vertex(j + 1));
                }
            }
        }
        return front;
    }
}
