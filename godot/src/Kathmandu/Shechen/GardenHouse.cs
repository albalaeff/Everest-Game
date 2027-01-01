using Godot;

namespace Everest.Kathmandu.Shechen;

/// <summary>Closed west garden building. The portico and balcony occupy the
/// last 1.2 m of the 14 × 11 m plot. Local +Z faces the lower garden.</summary>
internal sealed class GardenHouse
{
    private static readonly Color Ochre = new("e9bf75"), Lime = new("f0e4cb"), Red = new("923629"),
        Sal = new("542f26"), Shadow = new("332322"), Clay = new("bd5640"), Cap = new("9b4236");
    private readonly StreetMesh _mesh;
    private readonly Vector3 _centre;
    private readonly float _yaw;
    private readonly Basis _axes;

    internal GardenHouse(StreetMesh mesh, RainCover roofs, Vector3 centre, float yaw)
    {
        (_mesh, _centre, _yaw, _axes) = (mesh, centre, yaw, new Basis(Vector3.Up, yaw));
        float saved = mesh.Sill;
        mesh.Sill = centre.Y;
        var core = At(0, 4.5f, -.6f);
        var walls = new Vector3(14, 9.9f, 9.8f);
        mesh.Box(core, walls, Ochre, yaw, Finish.Stucco, 0, true);
        mesh.Occlude(core, walls, yaw);
        Box(0, .16f, -.6f, 14.13f, .72f, 9.93f, new("a1755d"), Finish.Stone);
        for (int floor = 0; floor < 3; floor++)
        {
            float y = 1.79f + floor * 3.1f;
            Box(0, y + 1.42f, -.6f, 14.17f, .2f, 9.97f, Lime);
            Box(0, y + 1.29f, -.6f, 14.11f, .08f, 9.91f, Red);
            if (floor > 0) Casement(0, y, 4.3f, 0, 5);
            foreach (int s in new[] { -1, 1 })
            {
                Casement(4.94f * s, y, 4.3f, 0, 3);
                Casement(4.7f * s, y, -5.5f, Mathf.Pi, 3);
                for (int bay = -1; bay <= 1; bay++)
                    Casement(7 * s, y, -.6f + bay * 3.2f, s * Mathf.Pi / 2, bay == 0 ? 2 : 3);
            }
            Casement(0, y, -5.5f, Mathf.Pi, 4);
        }

        // A single tiled mesh for both roofs and the low three-sided porch.
        using var tile = new SurfaceTool();
        tile.Begin(Mesh.PrimitiveType.Triangles);
        Portico(tile);
        Balcony();
        Hip(tile, new(0, 9.55f, 0), 7.74f, 6.24f, 1.62f);
        foreach (float x in new[] { -6.77f, -2.89f, 2.89f, 6.77f })
        {
            Box(x, 9.24f, 5.17f, .19f, .19f, 1.91f, Sal);
            _mesh.Beam(At(x, 8.03f, 4.26f), At(x, 9.24f, 5.68f), .14f, Red, 1);
        }
        // The smaller roof sits back, away from the garden elevation.
        Box(-1.45f, 10.85f, -1.05f, 5.6f, 2.1f, 3.6f, Ochre, Finish.Stucco, 0);
        foreach (int s in new[] { -1, 1 })
        {
            float z = -1.05f + s * 1.84f;
            Box(-1.45f, 11.46f, z, 4.95f, .6f, .13f, Shadow);
            for (int i = -3; i <= 3; i++)
                Box(-1.45f + i * .68f, 11.46f, z + s * .075f, .59f, .46f, .08f, StreetMesh.Glass, Finish.Glass);
        }
        Hip(tile, new(-1.45f, 11.96f, -1.05f), 3.22f, 2.22f, .78f);
        mesh.Add(tile.Commit(), centre, Vector3.One, Clay, _axes, Finish.Paint, 0);
        roofs.Add(At(0, 9.55f, 0), _axes, 15.48f, 12.48f);
        roofs.Add(At(-1.45f, 11.96f, -1.05f), _axes, 6.44f, 4.44f);
        mesh.Sill = saved;
    }

    private Vector3 At(float x, float y, float z) => _centre + _axes * new Vector3(x, y, z);

    private void Box(float x, float y, float z, float w, float h, float d, Color paint,
        Finish kind = Finish.Paint, int range = 1, bool solid = false) =>
        _mesh.Box(At(x, y, z), new(w, h, d), paint, _yaw, kind, range, solid);

    private void Casement(float x, float y, float z, float turn, int count)
    {
        var origin = At(x, y, z);
        var frame = new Basis(Vector3.Up, _yaw + turn);
        void Part(float u, float v, float outwards, float w, float h, float depth, Color c,
            Finish kind = Finish.Paint, int range = 1) =>
            _mesh.Box(origin + frame * new Vector3(u, v, outwards), new(w, h, depth), c, _yaw + turn, kind, range);
        float width = .78f * count + .11f;
        Part(0, 0, .043f, width, 1.96f, .14f, Shadow);
        for (int i = 0; i < count; i++)
        {
            float at = (i - (count - 1) * .5f) * .78f;
            var tint = (i + count) % 3 == 0 ? new Color("8297a4") : new Color("b4b4a7");
            Part(at, -.22f, .13f, .69f, 1.31f, .056f, tint, Finish.Window);
            Part(at, .7f, .13f, .69f, .37f, .056f, StreetMesh.Glass, Finish.Window);
        }
        Part(0, .475f, .151f, width, .089f, .099f, Sal, range: 2);
        Part(0, -1, .09f, width + .26f, .14f, .35f, Lime);
        Part(0, .999f, .131f, width + .35f, .176f, .39f, Red);
        Part(0, 1.12f, .165f, width + .49f, .083f, .51f, Sal);
    }

    private void Balcony()
    {
        // Recessed loggia beside the five-light centre bay.
        Box(-5.13f, 3.2f, 4.98f, 3.74f, .26f, 1.52f, Lime, solid: true);
        Box(-5.13f, 3.46f, 5.58f, 3.66f, .26f, .21f, Ochre);
        Box(-5.13f, 4.32f, 5.58f, 3.72f, .13f, .235f, Red);
        for (int i = 0; i <= 12; i++)
        {
            float x = -6.81f + .28f * i;
            Box(x, 3.92f, 5.58f, .116f, .72f, .13f, Lime, range: 2);
            Box(x, 3.81f, 5.58f, .18f, .22f, .18f, Lime, range: 2);
        }
        foreach (float x in new[] { -6.81f, -3.45f })
        {
            Box(x, 3.19f, 5.54f, .28f, 6.52f, .27f, Ochre, Finish.Stucco, solid: true);
            Box(x, 4.31f, 4.93f, .22f, .15f, 1.33f, Red);
            for (int j = 1; j < 4; j++)
                Box(x, 3.79f, 4.29f + j * .295f, .14f, .95f, .13f, Lime, range: 2);
        }
        Box(-5.13f, 6.35f, 4.98f, 3.8f, .24f, 1.58f, Lime);
        Box(-5.13f, 6.28f, 5.78f, 3.84f, .13f, .12f, Red);
    }

    private void Portico(SurfaceTool tile)
    {
        Box(0, .065f, 5.16f, 6.29f, .41f, 1.96f, new("927e74"), Finish.Stone, solid: true);
        Box(0, 1.58f, 4.37f, 4.17f, 2.67f, .2f, Shadow);
        for (int i = -2; i <= 2; i++)
        {
            Box(i * .79f, 1.89f, 4.48f, .698f, 1.77f, .067f, StreetMesh.Glass, Finish.Window);
            Box(i * .79f, .664f, 4.49f, .67f, .51f, .08f, Sal);
        }
        Box(0, 2.85f, 5.24f, 6.32f, .2f, 1.95f, Sal);
        var a = new Vector3(-3.21f, 2.95f, 6.25f);
        var b = new Vector3(-2.15f, 3.65f, 4.27f);
        static Vector3 Mirror(Vector3 p) => new(-p.X, p.Y, p.Z);
        Triangle(tile, a, Mirror(a), b);
        Triangle(tile, Mirror(a), Mirror(b), b);
        for (int i = 0; i <= 20; i++)
            Rib(a.Lerp(Mirror(a), i / 20f), b.Lerp(Mirror(b), i / 20f), i % 20 == 0 ? .086f : .032f);
        foreach (int s in new[] { -1, 1 })
        {
            float x = 2.81f * s;
            Box(x, 1.51f, 5.88f, .24f, 2.59f, .24f, Sal, solid: true);
            Box(x, .45f, 5.88f, .39f, .39f, .39f, new("766962"), Finish.Stone);
            Box(x, 2.68f, 5.88f, .66f, .18f, .34f, Red);
            var c = new Vector3(3.21f * s, 2.95f, 4.27f);
            if (s < 0) Triangle(tile, c, a, b);
            else Triangle(tile, Mirror(a), c, Mirror(b));
        }
    }

    private void Hip(SurfaceTool tile, Vector3 p, float x, float z, float rise)
    {
        Box(p.X, p.Y - .09f, p.Z, 2 * x, .19f, 2 * z, Sal, range: 0);
        Box(p.X, p.Y - .202f, p.Z, 2 * x - .16f, .071f, 2 * z - .16f, Red);
        var ridge = new Vector3(x - z, rise, 0);
        var left = new Vector3(-ridge.X, rise, 0);
        Rib(p + left, p + ridge, .156f);
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 a = new(-s * x, 0, s * z), b = new(s * x, 0, s * z), c = -a;
            var u = s > 0 ? left : ridge;
            var v = s > 0 ? ridge : left;
            Triangle(tile, p + a, p + b, p + u);
            Triangle(tile, p + b, p + v, p + u);
            Triangle(tile, p + b, p + c, p + v);
            Rib(p + a, p + u, .134f);
            Rib(p + b, p + v, .134f);
        }
    }

    private void Rib(Vector3 a, Vector3 b, float width)
    {
        var basePoint = _centre + Vector3.Up * (width * .22f);
        _mesh.Beam(basePoint + _axes * a, basePoint + _axes * b, width, Cap, width > .1f ? 0 : 2);
    }

    private static void Triangle(SurfaceTool tile, Vector3 a, Vector3 b, Vector3 c)
    {
        tile.SetNormal((b - a).Cross(c - a).Normalized());
        tile.AddVertex(a);
        tile.AddVertex(c);
        tile.AddVertex(b);
    }
}
