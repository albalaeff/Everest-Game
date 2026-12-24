using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>The wall of prayer wheels. The shader turns them: a wheel is written to only when a hand sets it going.</summary>
internal sealed partial class Precinct
{
    private sealed class Row
    {
        internal required Transform3D Place;
        internal required float[] X;
        internal required MultiMesh[] Seen;
        internal required Wheel[] Wheels;
        internal bool Going;
    }

    private struct Wheel
    {
        internal float Angle, Speed, Since, Letters;
    }

    private readonly Row?[] _rows = new Row?[BoudhaPlan.Sides];
    internal const float RunDown = 5.5f, Fastest = 7.5f, HandHigh = (BoudhaPlan.Sill + BoudhaPlan.Lintel) / 2;
    /// <summary>A wheel was set turning: where, and how fast, for the sound.</summary>
    internal event Action<Vector3, float>? Turned;

    private void Wall()
    {
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            float a = i * Tau / BoudhaPlan.Sides;
            var place = new Transform3D(new Basis(Vector3.Up, a), Way(a) * BoudhaPlan.Wall);
            Put(i == BoudhaPlan.North ? "SideGate" : "Side", place, 24, 85, 700);
            float b = a + PI / BoudhaPlan.Sides;
            Put("Pier", new(new Basis(Vector3.Up, b), Way(b) * 47.84f), 26, 90, 700);

            var x = BoudhaPlan.Wheels(i);
            var spots = new List<Transform3D>();
            var wheels = new Wheel[x.Length];
            for (int j = 0; j < x.Length; j++)
            {
                spots.Add(new(Basis.Identity, new(x[j], HandHigh, -BoudhaPlan.Hung)));
                wheels[j] = new() { Angle = Roll(0, Tau), Letters = j % 2 };
            }
            var side = new Node3D { Name = "Wheels" + i, Transform = place };
            _root.AddChild(side);
            var seen = Many(side, "Wheel", spots, j => new(wheels[j].Angle, 0, 0, wheels[j].Letters), 15, 42, 130);
            foreach (var child in side.GetChildren())
                if (child is MultiMeshInstance3D { VisibilityRangeBegin: > 0 } far) far.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _rows[i] = new() { Place = place, X = x, Seen = seen, Wheels = wheels };
        }
    }

    private float Now(in Wheel w) => w.Angle + w.Speed * RunDown * (1 - Exp(-Max(0, _seconds - w.Since) / RunDown));
    private float Speed(in Wheel w) => w.Speed * Exp(-Max(0, _seconds - w.Since) / RunDown);

    /// <summary>The wheel nearest a point in the city, and how far in front of the wall's face the point is.</summary>
    internal (int Side, int Wheel, float Off, float Along)? Nearest(Vector3 at)
    {
        var p = at - Centre;
        int side = (int)Round(Atan2(p.X, p.Z) / (Tau / BoudhaPlan.Sides));
        side = (side + BoudhaPlan.Sides) % BoudhaPlan.Sides;
        if (_rows[side] is not { } row) return null;
        var here = row.Place.AffineInverse() * p;
        int best = 0;
        for (int i = 1; i < row.X.Length; i++)
            if (Abs(row.X[i] - here.X) < Abs(row.X[best] - here.X)) best = i;
        return (side, best, here.Z, here.X - row.X[best]);
    }

    /// <summary>The front of a wheel, where a hand would lie on it.</summary>
    internal Vector3 Front(int side, int wheel)
    {
        var row = _rows[side]!;
        return Centre + row.Place * new Vector3(row.X[wheel], HandHigh, -BoudhaPlan.Hung + BoudhaPlan.WheelRadius);
    }

    /// <summary>A hand passes a wheel at so many metres a second. It only ever turns clockwise seen from above.</summary>
    internal void Push(int side, int wheel, float hand)
    {
        var row = _rows[side]!;
        ref var w = ref row.Wheels[wheel];
        float going = -Speed(w), pushed = Min(Fastest, Max(going, hand / BoudhaPlan.WheelRadius * .85f) + .25f);
        w = new() { Angle = Now(w) % Tau, Speed = -pushed, Since = _seconds, Letters = w.Letters };
        foreach (var many in row.Seen) many.SetInstanceCustomData(wheel, new(w.Angle, w.Speed, w.Since, w.Letters));
        row.Going = true;
        if (pushed > going + 1) Turned?.Invoke(Front(side, wheel), pushed);
    }

    /// <summary>A pilgrim's hand: whichever wheel is within reach of a point by the wall is set going.</summary>
    internal void Brush(Vector3 at, float speed)
    {
        if (Nearest(at) is not { } w || w.Off > 1.6f || Abs(w.Along) > .2f) return;
        if (-Speed(_rows[w.Side]!.Wheels[w.Wheel]) < speed / BoudhaPlan.WheelRadius * .5f) Push(w.Side, w.Wheel, speed);
    }

    // A single-precision clock loses the small steps after some hours: once a wheel stands still, its past is forgotten.
    private void Settle()
    {
        foreach (var row in _rows)
        {
            if (row is not { Going: true }) continue;
            row.Going = false;
            for (int i = 0; i < row.Wheels.Length; i++)
            {
                ref var w = ref row.Wheels[i];
                if (w.Speed == 0) continue;
                if (_seconds - w.Since < RunDown * 7) { row.Going = true; continue; }
                w = new() { Angle = Now(w) % Tau, Letters = w.Letters };
                foreach (var many in row.Seen) many.SetInstanceCustomData(i, new(w.Angle, 0, 0, w.Letters));
            }
        }
    }
}
