using System;
using Everest.Core.Climbers;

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

    private int _side = -1;
    private double _time;
    private V3 _from;
    private double _wall;
    private double _touch;
    private Hold _hold;
    private bool _atLip;

    public bool Active => _side >= 0;

    public void Reach(FigureFrame frame, int side, double lipY, double wallZ)
    {
        if (side != _side)
        {
            _from = frame.Pose.HandFrame(side).Origin;
            _side = side;
            _time = 0;
        }
        var root = frame.Pose.Root;
        var stance = frame.Stance;
        var sign = side == 0 ? -1 : 1;
        var high = lipY - root.Origin.Y;
        _atLip = high < 0.5;
        var shoulder = frame.Pose.Rig.Places[side == 0 ? ClimberRig.UpperArmL : ClimberRig.UpperArmR];
        var letGo = HandTool.Smooth((1.5 - high) / 0.45);
        _time += frame.Seconds;
        var reach = HandTool.Smooth(_time / ReachSeconds);
        var wrist = new V3(sign * 0.25, Math.Min(shoulder.Y + 0.14, high - 0.18), 0);
        _wall = wallZ;
        wrist = wrist with { Z = (_wall + 0.13 - root.Point(wrist).Z) / root.Az.Z };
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
        if (_touch <= 0 || frame.Stance.Wrists[_side] != _hold)
        {
            return;
        }
        var pose = frame.Pose;
        var glove = hands.Open[_side];
        var points = glove.Glove[Geometry.Position];
        var back = pose.Root.Inverse().Direction(new V3(0, 0, 1));
        for (var pass = 0; pass < 3; pass++)
        {
            var world = pose.Root * pose.HandFrame(_side) * glove.Fit;
            var z = new V3(world.Ax.Z, world.Ay.Z, world.Az.Z);
            var nearest = double.PositiveInfinity;
            for (var i = 0; i < points.Count; i++)
            {
                nearest = Math.Min(nearest, z.Dot(points.Vector(i)));
            }
            // Pull clear immediately. Only move toward the face as the fingers reach it.
            var off = _wall + Clearance - (world.Origin.Z + nearest);
            if (Math.Abs(off) < 0.0001)
            {
                break;
            }
            off *= 0.7 * (off < 0 ? _touch : 1);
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
