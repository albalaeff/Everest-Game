using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Core.Kathmandu.ShechenPlan;
using static Everest.Kathmandu.Shechen.Site;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Reserve the walk after the seed-dependent districts are complete. Do not add
    // a motor road, reroll the shops or repurpose either gompa on the square.
    private void ShechenLane()
    {
        var rows = new List<Lot>();
        for (int i = 1; i <= Approach.Length - 3; i++)
        {
            var a = World(Approach[i-1]);
            var b = World(Approach[i]);
            var along = a.DirectionTo(b);
            float length = a.DistanceTo(b);
            var mid = (a + b) / 2;
            Clear(new(mid.X, mid.Z, HalfWidth(i) + 1.25f, length / 2 + 1.35f,
                Mathf.Atan2(along.X, along.Z), 0));
            for (float t = 0; t < length; t += 6) _plots.Add(a + along * t);
        }

        // Reface the two sides independently, leaving real gaps at corners and at
        // street crossings. Only the compound has a straight, paired frontage.
        for (int i = 1; i <= Approach.Length - 3; i++)
        {
            var a = World(Approach[i-1]);
            var b = World(Approach[i]);
            var along = a.DirectionTo(b);
            float length = a.DistanceTo(b);
            int count = Math.Max(1, Mathf.RoundToInt(length / 7.1f));
            foreach (int side in new[] { -1, 1 })
            {
                _block++;
                var face = along.Cross(Vector3.Up) * side;
                float yaw = Mathf.Atan2(face.X, face.Z);
                for (int n = 0; n < count; n++)
                {
                    float w = length / count - .12f;
                    if (w < 4.8f) continue;
                    var front = a.Lerp(b, (n + .5f) / count) - face * (HalfWidth(i) + .72f);
                    if (front.Z > -497 || front.X < 450) continue;
                    float depth = 6.3f + ((i * 7 + n + side) % 4) * .61f;
                    var centre = front - face * (depth / 2);
                    var lot = new Lot(centre.X, centre.Z, w / 2, depth / 2, yaw, _block);
                    if (rows.Exists(other => Lots.Gap(lot,other) < .03f) ||
                        _trees.Exists(p => Lots.Outside(lot, p.X, p.Z) < .75f)) continue;
                    bool clear = true;
                    for (int j = 1; j < Approach.Length; j++)
                    {
                        var start = World(Approach[j-1]);
                        var end = World(Approach[j]);
                        var mid = (start + end) / 2;
                        if (Lots.Gap(lot, new(mid.X, mid.Z, HalfWidth(j) + .52f,
                            start.DistanceTo(end) / 2, Mathf.Atan2(end.X-start.X, end.Z-start.Z), 0)) < 0)
                            clear = false;
                    }
                    if (!clear) continue;
                    // The back boundary of the lower garden closes this view.
                    if (Local(new(centre.X - Streets.Stupa.X, centre.Z - Streets.Stupa.Z)) is { X: < 17, Y: < 79 }) continue;
                    Clear(lot with { HalfWidth = w / 2 + .15f, HalfDepth = depth / 2 + .15f });
                    rows.Add(lot);
                    var design = CityArchitecture.Plan(District.Boudha, (int)front.X, (int)front.Z, w);
                    var half = along * (w / 2);
                    front.Y = centre.Y = _m.Sill = Math.Max(Grade.Height(front), Math.Max(Grade.Height(front - half), Grade.Height(front + half)));
                    Footing(centre, w, depth, yaw);
                    var kit = new HouseKit(_parts, _m, design, front, w, depth, yaw, false);
                    if ((n + i + side) % 4 == 0) kit.Signs = [Trade(front, new Random(design.Detail))];
                    Lay(kit);
                    _plots.Add(centre);
                }
            }
        }
        _m.Sill = 0;
    }
}
