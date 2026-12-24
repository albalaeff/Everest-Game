using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Finds where the handcarts can call: a stall with room for crates at one end of it, and by it a stretch of
/// lane where a cart can stand with people and wheels getting past.</summary>
internal sealed partial class Crowd
{
    // Room for two stacks at one end of a stall, that nobody stands in. Asks the physics, so on the main thread.
    private List<Stop> Corners(PhysicsDirectSpaceState3D space, Vector3[] stands)
    {
        var found = new List<Stop>();
        using var box = new BoxShape3D { Size = new(1.2f, .7f, .42f) };
        using var query = new PhysicsShapeQueryParameters3D { Shape = box, CollisionMask = 1 };
        foreach (var (frame, wide, fruit) in _tole.Takers.Append((StreetLife.Tray, .67f, true)))
        {
            var close = stands.Where(p => Flat(p - frame.Origin).LengthSquared() < 25).ToArray();
            foreach (int side in new[] { 1, -1 })
                foreach (float back in new[] { .22f, .05f, -.12f, .38f })
                {
                    float near = side * (wide / 2 + .4f), far = near + side * .6f;
                    Vector3 At(float x, float z) => frame * new Vector3(x, 0, z);
                    var middle = At((near + far) / 2, back);
                    middle.Y = _grade.Height(middle);
                    query.Transform = new(frame.Basis, middle + Vector3.Up * .42f);
                    if (space.IntersectShape(query, 1).Count > 0) continue;
                    bool Shut(Vector3 p) => Plan.Solids.Any(o => new Basis(Vector3.Up, -o.Yaw) * Flat(p - o.Centre) is var d && Abs(d.X) < o.Half.X + .02f && Abs(d.Z) < o.Half.Y + .02f);
                    if (Enumerable.Range(0, 15).Any(i => Shut(At(near + (far - near) * .5f + (i % 5 - 2) * .29f, back + (i / 5 - 1) * .19f)))) continue;
                    Vector3 one = At(near, back + Station.Before), two = At(far, back + Station.Before);
                    if (!_ways!.Free(one) || !_ways.Free(two)) continue;
                    if (close.Any(p => Flat(p - one).Length() < .5f || Flat(p - two).Length() < .5f || Flat(p - At(near, back)).Length() < .5f || Flat(p - At(far, back)).Length() < .5f)) continue;
                    var into = frame.Basis * Vector3.Forward;
                    Vector3 full = At(near, back), spare = At(far, back);
                    found.Add(new Stop { Full = full with { Y = _grade.Height(full) }, Spare = spare with { Y = _grade.Height(spare) }, Yaw = Heading(into), Fruit = fruit, Miras = frame == StreetLife.Tray });
                    goto next;
                }
            next:;
        }
        return found;
    }

    // The nearest place to such a corner where the whole cart has room, he can get round it, and others past.
    private static bool Draws(Ways ways, Stop stop, Vector3[] stands)
    {
        var from = stop.Full - Ahead(stop.Yaw) * Station.Before;
        var close = stands.Where(p => Flat(p - from).LengthSquared() < 64).ToArray();
        bool Open(Vector3 p, float clear) => ways.Free(p) && !close.Any(o => Flat(o - p).LengthSquared() < clear * clear);
        float best = 1e9f;
        for (float r = 1.5f; r < 4.6f; r += .25f)
            for (float a = -1.5f; a < 1.51f; a += .125f)
            {
                var bay = from - Ahead(stop.Yaw + a) * r;
                if (!Open(bay, .8f)) continue;
                for (int k = 0; k < 12; k++)
                {
                    var axis = Ahead(k * PI / 12);
                    float side = Flat(from - bay).Dot(Left(axis)) > 0 ? 1 : -1;
                    Vector3 At(float x, float z) => bay + Left(axis) * x + axis * z;
                    float across = Flat(from - bay).Dot(Left(axis)) * side, along = Abs(Flat(from - bay).Dot(axis));
                    if (across < 1.25f) continue;
                    // Not far to carry, square to the stall, and out of the middle of the way.
                    float want = Abs(r - 2.1f) + along * .5f + (1 - Abs(axis.Dot(Ahead(stop.Yaw + PI / 2)))) * 1.5f;
                    if (want >= best) continue;
                    bool good = true;
                    // The shafts may point either way, so both ends need the room for them.
                    for (float z = -2.6f; good && z < 2.61f; z += .4f)
                    {
                        good = Open(At(0, z), .7f) && Open(At(side * .8f, z), .45f) && Open(At(-side * .45f, z), .6f);
                        // Room for others to get by on the far side.
                        good = good && Open(At(-side * 1.05f, z), .4f) && Open(At(-side * 1.5f, z), .4f);
                    }
                    for (float z = 2.8f; good && z < 4.6f; z += .4f) good = ways.Free(At(0, z), .4f) && ways.Free(At(0, -z), .4f);
                    if (!good) continue;
                    (best, stop.Bay, stop.Axis) = (want, bay, axis);
                }
            }
        return best < 1e8f;
    }

    /// <summary>For the checks: every place a cart calls at, in metres from the middle of the square.</summary>
    internal IEnumerable<(Vector3 Full, Vector3 Bay, Vector3 Axis, float Yaw, bool Fruit)> Bays => _stops.Select(s => (s.Full - Ason, s.Bay - Ason, s.Axis, s.Yaw, s.Fruit));
}
