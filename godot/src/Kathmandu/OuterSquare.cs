using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>Two separate structures on the south of the square. Work in a local
/// elevation, X along the wall and positive Z towards the viewer. See the dated
/// studies, access choices and proportions in docs/kathmandu-outer-views.md.</summary>
internal sealed partial class OuterSquare(StreetMesh mesh, Vector3 centre, float yaw)
{
    private static readonly Color Sal = new("653b27"), Dark = new("40251e"), Edge = new("976045"),
        Shadow = new("24191a"), Stone = new("afa08b"), Slate = new("796e65"), Brick = new("cd7658"),
        Clay = new("ba7453"), Red = new("b53226"), Brass = new("d6a652");
    private static readonly int[] Both = [-1, 1];

    internal static void Build(StreetMesh mesh)
    {
        var pavilion = Durbar + P(-21, 19.5f);
        var house = Durbar + P(22, 20.5f);
        new OuterSquare(mesh, pavilion, 0).Kasthamandap();
        new OuterSquare(mesh, house, 0).KumariGhar();
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2;
            new OuterSquare(mesh, pavilion, angle).Colonnade();
            var wing = new OuterSquare(mesh, house, angle);
            wing.StreetFace(i == 2);
            wing.CourtFace(i == 0);
        }
    }

    private Vector3 At(float x, float y, float z) => centre + new Vector3(x, y, z).Rotated(Vector3.Up, yaw);

    private void Block(float x, float y, float z, float w, float h, float d, Color paint,
        int range = 1, Finish finish = Finish.Paint, bool solid = false) =>
        mesh.Box(At(x, y, z), new(w, h, d), paint, yaw, finish, range, solid);

    private void Strut(float x, float y, float z, float rise, float run, float size)
    {
        var a = At(x, y, z);
        var b = At(x, y + rise, z + run);
        mesh.Beam(a, b, size, Dark, 0, size * 1.24f);
        mesh.Beam(a.Lerp(b, .19f), a.Lerp(b, .72f), size * 1.17f, Sal, 1, size * 1.46f);
        foreach (float t in new[] { .12f, .72f })
            mesh.Beam(a.Lerp(b, t), a.Lerp(b, t + .074f), size * 1.48f, Edge, 1);
    }

    // One instanced side per pitch. The inward run at Kumari Ghar leaves the court
    // open to the sky. Each upper course laps the lower one, with a projecting lip.
    private void Roof(float eave, float ridge, float height, float rise, Color tile)
    {
        using var backing = new SurfaceTool();
        using var skin = new SurfaceTool();
        using var soffit = new SurfaceTool();
        using var fringe = new SurfaceTool();
        foreach (var tool in new[] { backing, skin, soffit, fringe }) tool.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (eave < ridge) (b, d) = (d, b);
            tool.SetNormal((b - a).Cross(d - a).Normalized());
            tool.AddVertex(a);
            tool.AddVertex(d);
            tool.AddVertex(b);
            tool.AddVertex(b);
            tool.AddVertex(d);
            tool.AddVertex(c);
        }
        Vector3 Point(float across, float t)
        {
            float radius = Mathf.Lerp(eave, ridge, t);
            float sweep = .14f * Mathf.Pow(Mathf.Abs(across), 8) * (1 - t);
            return new(across * radius, t * (.82f + .18f * t) * rise + sweep, radius);
        }

        // A continuous deck closes the gaps between tiles. Only the deck and
        // its underside follow the silhouette out beyond street detail range.
        const int strips = 4;
        var inset = Vector3.Up * .027f;
        for (int row = 0; row < strips; row++)
        {
            float t = (float)row / strips, next = (row + 1f) / strips;
            for (int i = -8; i < 8; i++)
            {
                float u = i / 8f, v = (i + 1) / 8f;
                Quad(backing, Point(u, t) - inset, Point(v, t) - inset, Point(v, next) - inset, Point(u, next) - inset);
                var drop = Vector3.Up * .155f;
                var a = Point(u, t) - drop;
                var b = Point(v, t) - drop;
                Quad(soffit, a, Point(u, next) - drop, Point(v, next) - drop, b);
                if (row != 0) continue;
                Quad(soffit, a, b, b + drop, a + drop);
                if (eave < ridge) continue;
                var hem = new Vector3(0, -.16f, .027f);
                Quad(fringe, a + hem, b + hem, b, a);
            }
        }

        int courses = Mathf.CeilToInt(Mathf.Abs(eave - ridge) / .265f);
        for (int row = 0; row < courses; row++)
        {
            float t = (float)row / courses, next = (row + 1f) / courses;
            float radius = Mathf.Lerp(eave, ridge, t);
            int tiles = Mathf.Max(8, Mathf.RoundToInt(radius * 8));
            // Stagger the height of the exposed noses in each course.
            for (int j = 0; j < tiles; j++)
            {
                float u = 2f * j / tiles - 1, v = 2f * (j + 1) / tiles - 1;
                float lip = (j + row) % 3 == 0 ? .045f : .039f;
                var a = Point(u, t) + Vector3.Up * lip;
                var b = Point(v, t) + Vector3.Up * lip;
                Quad(skin, a, b, Point(v, next), Point(u, next));
                Quad(skin, a, Point(u, t) - Vector3.Up * .007f, Point(v, t) - Vector3.Up * .007f, b);
            }
        }

        var deck = backing.Commit();
        var roof = skin.Commit();
        var underside = soffit.Commit();
        var valance = eave > ridge ? fringe.Commit() : null;
        var origin = centre + Vector3.Up * height;
        for (int i = 0; i < 4; i++)
        {
            var frame = new Basis(Vector3.Up, i * Mathf.Pi / 2);
            mesh.Add(deck, origin, Vector3.One, tile, frame, Finish.Tile, 0);
            mesh.Add(roof, origin, Vector3.One, tile, frame, Finish.Tile, 1);
            mesh.Add(underside, origin, Vector3.One, Sal, frame, Finish.Paint, 0);
            if (valance != null) mesh.Add(valance, origin, Vector3.One, Red, frame, Finish.Fabric, 1);
            // A capped hip climbs away from a slightly kicked-up eave end.
            Vector3 Hip(float t) => origin + frame * Point(1, t) + Vector3.Up * .067f;
            for (int j = 0; j < 5; j++) mesh.Beam(Hip(j / 5f), Hip((j + 1) / 5f), .19f, Edge, 0);
            if (eave > ridge)
                mesh.Beam(Hip(.075f), Hip(0) + Vector3.Up * .16f, .17f, Edge, 0);
        }
    }
}
