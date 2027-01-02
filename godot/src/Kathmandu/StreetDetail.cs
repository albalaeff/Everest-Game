using Godot;
using System;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>Survey references inform the distribution, not the position of individual objects.
/// This random stream must never consume the building or traffic generators.</summary>
internal static class StreetDetail
{
    // Match NewarCourt.At in the existing angled gap behind the two blocks. The rim
    // and both building lines stay on their pad, with a pair of shallow inner steps.
    internal static readonly Vector3 Axis = Ason.DirectionTo(Durbar);
    internal static readonly Vector3 Across = Axis.Cross(Vector3.Up);
    internal static readonly Vector3 Centre = Ason + Axis * 28.7f + Across * 17.8f;
    internal static Vector2 Yard(Vector3 p) => new((p - Centre).Dot(Axis), (p - Centre).Dot(Across));
    internal static float Inset(Vector2 q) => Min(5.48f - Abs(q.X), 3.78f - Abs(q.Y));
    // Market sound follows the covered opening from the kerb. The last
    // stretch falls away around the dogleg, behind the row of houses.
    internal static float MarketGain(Vector3 listener)
    {
        var q = Yard(listener);
        if (Abs(q.X) > 10 || Abs(q.Y) > 13) return 1;
        float tunnel = (1 - Mathf.SmoothStep(1.15f, 2.1f, Abs(q.X + 7.36f)))
            * Mathf.SmoothStep(-12.2f, -4.2f, q.Y) * (1 - Mathf.SmoothStep(3.8f, 6.2f, q.Y));
        return 1 - .79f * Max(.72f * tunnel, Mathf.SmoothStep(-4, 0, Inset(q)));
    }

    internal static float Drop(Vector2 q)
    {
        float s = Inset(q);
        if (s <= 0) return 0;
        // A deeper tread on the entrance side is a ramp for wheeled loads.
        float steps = .064f * (Mathf.SmoothStep(0,.22f,s) + Mathf.SmoothStep(.53f,.75f,s));
        float ramp = .128f * Mathf.SmoothStep(0,1.35f,s);
        return float.Lerp(steps, ramp, (1-Mathf.SmoothStep(.65f,1.24f,Abs(q.Y)))*Mathf.SmoothStep(2,3,-q.X));
    }

    internal static void Scatter(StreetMesh mesh, RoadGrade grade)
    {
        var rng = new Random(87209);
        float Pick(float min, float max) => float.Lerp(min, max, rng.NextSingle());
        var leaves = new Color[] { new("786132"), new("ad823e"), new("6d652a"), new("a87545") };
        var waste = new Color[] { new("beae90"), new("c7c0ad"), new("9b5146"), new("778f94") };
        var stone = new Color[] { new("a48a78"), new("8d8377"), new("655e51"), new("ae6a4e") };
        foreach (var r in RoadSurface.Strips)
        {
            for (float y = Pick(17, 37); y < r.Length - 16; y += Pick(13, 37))
            {
                int side = rng.Next(2) == 0 ? 1 : -1;
                var origin = r.Road.A + r.Along * y + r.Side * (side * (r.Edge - .36f));
                if (RoadSurface.Protected(origin) || RoadSurface.Precinct(origin) || origin.DistanceTo(Stupa) < 82 ||
                    origin.DistanceTo(Durbar) < 62 || origin.DistanceTo(P(477,-113)) < 60 ||
                    origin.DistanceTo(P(-55,412)) < 46 || origin.DistanceTo(P(-703,-154)) < 53 ||
                    Roads.Exists(s => s != r.Road && s.Distance(origin) < s.Width / 2 + 3)) continue;
                bool rubble = r.Kind is GroundKind.Gravel or GroundKind.Dirt || rng.Next(7) == 0;
                bool market = origin.DistanceTo(Ason) < 88;
                bool paper = !rubble && rng.Next(5) == 0;
                bool dung = rubble && !market && r.Kind == GroundKind.Dirt && rng.Next(8) == 0;
                int count = dung ? 3 : paper ? 2 : rng.Next(4, 12);
                for (int i = 0; i < count; i++)
                {
                    var p = origin + r.Along * Pick(-1.3f,1.3f) * (dung ? .06f : 1)
                        + r.Side * Pick(-.26f,.26f) * (dung ? .26f : 1);
                    p.Y = grade.Height(p);
                    float size = Pick(.045f,.13f);
                    if (dung || market && !rubble && !paper)
                    {
                        mesh.Ball(p + Vector3.Up * .007f, dung ? new(.082f,.048f,.059f) : new(.034f,.015f,.024f),
                            dung ? new Color("564335") : new Color(i%2==0 ? "dd8223" : "b53827"), 3);
                        continue;
                    }
                    var palette = rubble ? stone : paper ? waste : leaves;
                    var tint = palette[rng.Next(palette.Length)];
                    float h = rubble ? size * Pick(.23f,.58f) : .007f;
                    var pose = new Basis(Vector3.Up,Pick(-PI,PI)) * new Basis(Vector3.Right,Pick(-.22f,.22f));
                    mesh.Add(Chip, p + Vector3.Up * (.31f*h), new(size,h,size*(paper ? .77f : .52f)),
                        tint,pose,Finish.Paint,3);
                }
            }
        }
    }

    private static readonly Mesh Chip = new BoxMesh();
}
