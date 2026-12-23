using Godot;
using System;
using System.Collections.Generic;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>Individual civic landmarks and two walled residences. The same oriented
/// parcels reserve the skyline, the approach, and the ground for each building.
/// All locations and scaled proportions are game choices. See docs/kathmandu-civic.md.</summary>
internal sealed partial class Civic
{
    internal static readonly Vector3 Dharahara = P(-370, 130), Singha = P(-45, 112),
        Lazimpat = P(-265, -315), Baluwatar = P(-49, -318);

    // Positive local Z looks out towards the adjacent road.
    private readonly record struct Site(Vector3 Origin, Vector3 Front, int Half, int Rear, int End)
    {
        internal readonly float Yaw = Mathf.Atan2(Front.X, Front.Z);
        internal readonly Vector3 Out = Front.Normalized();
        internal readonly Vector3 Along = Vector3.Up.Cross(Front).Normalized();
        internal Vector3 Point(float x, float y, float z) => Origin + Along * x + Vector3.Up * y + Out * z;
        // The usual margin covers the half-diagonal of an adjacent shop and its eaves, for a test of its middle.
        internal bool Covers(Vector3 p, float margin)
        {
            var delta = p - Origin;
            float depth = delta.Dot(Out);
            return Math.Abs(delta.Dot(Along)) < Half + margin && depth > -Rear - margin && depth < End + margin;
        }
    }

    private static readonly Site[] Sites =
    [
        new(Dharahara, Vector3.Right, 10, 10, 10),
        new(Dharahara + P(-20, -5), Vector3.Right, 6, 6, 6),
        new(Singha, P(-245, -173), 27, 10, 42),
        new(Lazimpat, P(-132, -7), 14, 12, 12),
        new(Baluwatar, P(112, -155), 10, 12, 12)
    ];

    internal static bool Reserved(Vector3 p, float margin = 11)
    {
        foreach (var site in Sites)
            if (site.Covers(p, margin)) return true;
        // Keep the tower's east door visible from the bend south of New Road.
        return p.X > Dharahara.X && p.X < -340 && Math.Abs(p.Z - Dharahara.Z) < 14;
    }

    internal static bool ClearOfStreets()
    {
        // A 2 m grid including the edges. Allow another half diagonal (1.42 m)
        // beyond the 2.5 m kerb zone for the space between probes.
        foreach (var site in Sites)
            for (int x = -site.Half; x <= site.Half; x += 2)
                for (int z = -site.Rear; z <= site.End; z += 2)
                {
                    var p = site.Point(x, 0, z);
                    foreach (var road in Roads)
                        if (road.Distance(p) < road.Width / 2 + 3.92f) return false;
                }
        return true;
    }

    private readonly StreetMesh _m;
    private readonly RoadGrade _grade;
    private readonly Node3D _root;
    private readonly Site _site;
    private static readonly Color Lime = new("f2ede1"), Chalk = new("fff9ed"), Ash = new("b8ad9e"),
        Dressed = new("928374"), Bottle = new("20433e"), Iron = new("343b40"), Amber = new("ffd999");

    private Civic(StreetMesh mesh, RoadGrade grade, Node3D root, Site site)
    {
        _m = mesh;
        _grade = grade;
        _root = root;
        _site = site;
    }

    internal static void Build(StreetMesh mesh, RoadGrade grade, List<Vector3> plots, Node3D root)
    {
        float offset = mesh.Offset, sill = mesh.Sill;
        mesh.Sill = 0;
        foreach (var site in Sites)
        {
            // Terrain planting consumes the same 9.6 m plot discs as ordinary houses.
            for (int x = 4 - site.Half; x <= site.Half + 4; x += 10)
                for (int z = 4 - site.Rear; z <= site.End + 4; z += 10)
                    plots.Add(site.Point(x, 0, z));
            var art = new Civic(mesh, grade, root, site);
            if (site.Origin == Dharahara) art.Tower();
            else if (site.Origin == Singha) art.Palace();
            else if (site.Origin == Lazimpat) art.GardenHouse();
            else if (site.Origin == Baluwatar) art.Duplex();
            else art.Memorial();
        }
        mesh.Level(offset);
        mesh.Sill = sill;
    }

    private Vector3 At(float x, float y, float z) => _site.Point(x, y, z);

    // Use the local high spot for the plinth. The stone skirt extends into
    // the low side without adding a floating second walking surface.
    private float SetGrade(int halfWidth, int rear, int front)
    {
        float high = float.MinValue, low = float.MaxValue;
        for (int x = -halfWidth; x <= halfWidth; x++)
            for (int z = rear; z <= front; z++)
            {
                var h = _grade.Height(At(x, 0, z));
                high = Math.Max(high, h);
                low = Math.Min(low, h);
            }
        _m.Level(high);
        return high - low + .3f;
    }

    private void Block(float x, float y, float z, float w, float h, float d, Color paint,
        int range = 1, Finish kind = Finish.Paint, bool solid = false)
    {
        _m.Box(At(x, y, z), new(w, h, d), paint, _site.Yaw, kind, range, solid);
        if (solid && range == 0 && h > 5)
            _m.Occlude(At(x, y, z), new(w, h, d), _site.Yaw);
    }

    private void Column(float x, float y, float z, float height, float diameter)
    {
        void Ring(float offset, float scale, float thickness, Color paint) =>
            _m.Drum(At(x, y + offset, z), diameter * scale, thickness, paint);
        Ring(height * .5f, 1, height, Chalk);
        foreach (var end in new[] { 0, 1 })
        {
            float top = height * end, s = 1 - 2 * end;
            Block(x, y + top + s * .105f, z, diameter * 1.48f, .21f, diameter * 1.48f, Lime);
            Ring(top + s * .24f, 1.38f, .11f, Chalk);
            Ring(top + s * .34f, 1.15f, .1f, Ash);
            Ring(top + s * .405f, 1.22f, .04f, Lime);
        }
    }

    private readonly BoxMesh _voussoir = new();
    private void Arc(Vector3 centre, Vector3 right, float radius, float width, float depth, Color paint, int range)
    {
        var before = centre + right * radius;
        var face = right.Cross(Vector3.Up);
        for (int i = 1; i <= 16; i++)
        {
            float a = i * Mathf.Pi / 16;
            var point = centre + (right * Mathf.Cos(a) + Vector3.Up * Mathf.Sin(a)) * radius;
            // Orient along the intrados even at the near-vertical springing.
            var x = (before - point).Normalized();
            var frame = new Basis(x, face.Cross(x), face);
            var length = before.DistanceTo(point) * (1 + width / (2 * radius));
            _m.Add(_voussoir, (before + point) / 2, new(length, width, depth), paint, frame, Finish.Paint, range);
            before = point;
        }
    }
}
