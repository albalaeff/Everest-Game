using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>A straight row of prayer wheels in a wall, drawn together. The shader turns them: a wheel is written to only
/// when a hand sets it going, and it runs down by itself.</summary>
internal sealed class WheelRow
{
    /// <summary>The modelled wheel's radius, the seconds its speed takes to fall to a third, and the fastest it goes.</summary>
    internal const float Radius = .135f, RunDown = 5.5f, Fastest = 7.5f;

    private struct Wheel
    {
        internal float Angle, Speed, Since, Letters;
    }

    private readonly Kit _kit;
    private readonly Node3D _node;
    private readonly MultiMesh[] _seen;
    private readonly Wheel[] _wheels;
    private readonly float _high, _hung, _radius;
    private bool _going;

    /// <summary>Where its wheels hang, along x.</summary>
    internal readonly float[] X;
    /// <summary>A wheel was set turning: where in the world, and how fast, for the sound.</summary>
    internal Action<Vector3, float>? Turned;

    /// <summary>Place has x along the wall and z out of its face, towards whoever turns the wheels. They hang so high, and
    /// so far behind the face.</summary>
    internal WheelRow(Kit kit, Node3D under, Transform3D place, float[] x, float high, float hung, float size = 1)
    {
        (_kit, X, _high, _hung, _radius) = (kit, x, high, hung, Radius * size);
        var spots = new List<Transform3D>();
        _wheels = new Wheel[x.Length];
        for (int j = 0; j < x.Length; j++)
        {
            spots.Add(new(Basis.FromScale(Vector3.One * size), new(x[j], high, -hung)));
            _wheels[j] = new() { Angle = kit.Roll(0, Tau), Letters = j % 2 };
        }
        _node = new Node3D { Name = "Wheels" + under.GetChildCount(), Transform = place };
        under.AddChild(_node);
        _seen = kit.Many(_node, "Wheel", spots, j => new(_wheels[j].Angle, 0, 0, _wheels[j].Letters), 15, 42, 130);
        foreach (var child in _node.GetChildren())
            if (child is MultiMeshInstance3D { VisibilityRangeBegin: > 0 } far) far.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// <summary>How fast a wheel still turns so many seconds after it was let go, and how far it has come since.</summary>
    internal static float Left(float speed, float since) => speed * Exp(-since / RunDown);
    internal static float Gone(float speed, float since) => speed * RunDown * (1 - Exp(-since / RunDown));

    private float Now(in Wheel w) => w.Angle + Gone(w.Speed, Max(0, _kit.Seconds - w.Since));
    private float Speed(in Wheel w) => Left(w.Speed, Max(0, _kit.Seconds - w.Since));

    /// <summary>The wheel nearest a place along the row, and how far to its side the place is.</summary>
    internal (int Wheel, float Off) Nearest(float x)
    {
        int best = 0;
        for (int i = 1; i < X.Length; i++)
            if (Abs(X[i] - x) < Abs(X[best] - x)) best = i;
        return (best, x - X[best]);
    }

    /// <summary>Where a palm's middle lies there, out from the wall's face: on the wheel, or on what is beside it, which
    /// stands out by so much. It gives a little between two wheels, and needs a hand's breadth to go in.</summary>
    internal float Skin(float x, float beside = .012f)
    {
        float off = Abs(Nearest(x).Off), rim = Min(off, .06f);
        return Mathf.Lerp(beside, -_hung + Sqrt(_radius * _radius - rim * rim), 1 - Mathf.SmoothStep(.13f, .22f, off));
    }

    /// <summary>A hand passes a wheel at so many metres a second. It only ever turns clockwise seen from above.</summary>
    internal void Push(int wheel, float hand)
    {
        ref var w = ref _wheels[wheel];
        float going = -Speed(w), pushed = Min(Fastest, Max(going, hand / _radius * .85f) + .25f);
        w = new() { Angle = Now(w) % Tau, Speed = -pushed, Since = _kit.Seconds, Letters = w.Letters };
        foreach (var many in _seen) many.SetInstanceCustomData(wheel, new(w.Angle, w.Speed, w.Since, w.Letters));
        _going = true;
        if (pushed > going + 1) Turned?.Invoke(_node.GlobalTransform * new Vector3(X[wheel], _high, _radius - _hung), pushed);
    }

    /// <summary>A hand passes, but a wheel that already turns well is left to turn.</summary>
    internal void Brush(int wheel, float hand)
    {
        if (-Speed(_wheels[wheel]) < hand / _radius * .5f) Push(wheel, hand);
    }

    /// <summary>A hand has moved along the row, clockwise: every wheel it passed is set going.</summary>
    internal void Sweep(float from, float to, float hand)
    {
        for (int i = 0; i < X.Length; i++) if (X[i] < from && X[i] >= to) Push(i, hand);
    }

    /// <summary>Call it now and then. A single-precision clock loses the small steps after some hours: once a wheel stands
    /// still, its past is forgotten.</summary>
    internal void Settle()
    {
        if (!_going) return;
        _going = false;
        for (int i = 0; i < _wheels.Length; i++)
        {
            ref var w = ref _wheels[i];
            if (w.Speed == 0) continue;
            if (_kit.Seconds - w.Since < RunDown * 7) { _going = true; continue; }
            w = new() { Angle = Now(w) % Tau, Letters = w.Letters };
            foreach (var many in _seen) many.SetInstanceCustomData(i, new(w.Angle, 0, 0, w.Letters));
        }
    }
}
