using System;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    // Invoked only by the hosted grade probe, after physics has registered the city.
    public bool CheckPavement()
    {
        var terrain = _valley.Terrain;
        foreach (var p in new[] { P(-731,-945), P(135,-1131), P(117,908), P(-614,949) })
            if (terrain.Sample(p.X, p.Z).Bank >= 0) throw new InvalidOperationException($"Dry tributary at {p}");

        var space = GetWorld3D().DirectSpaceState;
        float Support(Vector3 p)
        {
            var hit = RoadGrade.Contact(space, PhysicsRayQueryParameters3D.Create(
                p + Vector3.Up * 30, p - Vector3.Up * 30, 2));
            if (hit.Count == 0) throw new InvalidOperationException($"Missing pavement at {p}");
            float y = hit["position"].AsVector3().Y;
            if (Math.Abs(y - _valley.Grade.Height(p)) > .002f) throw new InvalidOperationException($"Contact mismatch at {p}");
            return y;
        }
        var pagoda = Thamel + P(-13,15);
        var deck = Support(pagoda);
        foreach (var corner in new[] { P(-3,-3), P(-3,3), P(3,-3), P(3,3) })
            if (Math.Abs(Support(pagoda + corner) - deck) > .002f)
                throw new InvalidOperationException("Uneven Thamel shrine pad");
        if (RoadSurface.At(P(-55,412)).Kind != GroundKind.Stone ||
            RoadSurface.At(P(-55,396)).Kind != GroundKind.Brick)
            throw new InvalidOperationException("Missing Patan paving");
        if (RoadSurface.At(Stupa + P(24,0)).Kind != GroundKind.Brick ||
            RoadSurface.At(Stupa + P(20,0)).Kind != GroundKind.Stone)
            throw new InvalidOperationException("Missing Boudha paving");
        var yard = StreetDetail.Centre;
        float drop = Support(yard + StreetDetail.Axis * 5.61f) - Support(yard);
        if (drop is < .119f or > .137f || RoadSurface.At(yard).Kind != GroundKind.Brick)
            throw new InvalidOperationException($"Court drop {drop}");

        int pits = 0, covers = 0, sampled = 0;
        var seen = new System.Collections.Generic.HashSet<GroundKind>();
        foreach (var r in RoadSurface.Strips)
        {
            var surface = RoadSurface.At(r.Road.A.Lerp(r.Road.B, .5f));
            seen.Add(surface.Kind);
            if (surface.Grip(1) >= surface.Grip(0)) throw new InvalidOperationException($"Wet grip {surface}");
            for (int i = 0; i <= r.Bay(r.Length); i++)
            {
                var (centre, type) = r.Stamp(i);
                if (type is not (0 or 1)) continue;
                var point = r.Road.A + r.Along * centre.Y + r.Side * centre.X;
                if (RoadSurface.Protected(point)) continue;
                float y = Support(point);
                float rise = y - .5f * (Support(point + r.Along) + Support(point - r.Along));
                if (type == 0 && rise < -.018f && RoadSurface.At(point).Depression > .018f) pits++;
                if (type == 1 && rise > .006f) covers++;
                sampled++;
            }
        }
        GD.Print($"KTM GROUND types={seen.Count} stamps={sampled} physical depressions={pits} raised covers={covers} court={drop:F3}m");
        return seen.Count >= 6 && pits >= 12 && covers >= 12 &&
            new RoadSurface(GroundKind.Stone).Grip(1) < new RoadSurface(GroundKind.Asphalt).Grip(1);
    }
}
