using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>All the ledges, roofs, walls' tops and boughs with a drop in front of them that a monkey can reach and fits on.</summary>
public sealed class Seats
{
    private const float Cell = 6;
    private readonly Dictionary<(int, int), List<Seat>> _grid = [];
    public int Count { get; private set; }

    public Seats(Ground ground, Solids solids)
    {
        var near = new List<Seat>();
        foreach (var patch in ground.Patches)
            foreach (var link in patch.Links)
            {
                Vector3 a = link.Knots[0].At, b = link.Knots[^1].At;
                // Each way is there twice, up and down: the upper end is taken from the way down or up alike.
                bool down = a.Y > b.Y;
                Vector3 top = down ? a : b, low = down ? b : a;
                float high = top.Y - low.Y;
                if (high < .38f) continue;
                var outward = Turns.Flat(low - top, Vector3.UnitY);
                if (outward.LengthSquared() < .01f) continue;
                outward = Vector3.Normalize(outward);
                foreach (float back in (ReadOnlySpan<float>)[.24f, .14f, 0])
                {
                    if (!solids.Find(top - outward * back, Vector3.UnitY, .2f, .25f, out var at, out var normal) || normal.Y < .86f) continue;
                    if (solids.Ray(at + Vector3.UnitY * .04f, Vector3.UnitY, .62f, out _, out _) || solids.Ray(at + Vector3.UnitY * .3f, -outward, .14f, out _, out _)) continue;
                    int on = ground.Find(at, out _, .3f, .3f);
                    if (on >= 0) Keep(new(at, MathF.Atan2(-outward.X, -outward.Z), high, on));
                    break;
                }
            }

        void Keep(Seat seat)
        {
            Around(seat.At, .5f, near);
            if (near.Count > 0) return;
            var key = Key(seat.At);
            if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = [];
            list.Add(seat);
            Count++;
        }
    }

    private static (int, int) Key(Vector3 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Z / Cell));

    public void Around(Vector3 p, float reach, List<Seat> into)
    {
        into.Clear();
        var (x0, z0) = Key(p - new Vector3(reach));
        var (x1, z1) = Key(p + new Vector3(reach));
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (_grid.TryGetValue((x, z), out var list))
                    foreach (var s in list)
                        if (Vector3.DistanceSquared(s.At, p) < reach * reach) into.Add(s);
    }
}
