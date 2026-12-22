using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class PalaceSquare
{
    // One surface per finish for all hips and the vaulted crown. Use metre
    // coordinates relative to the square, with the same weather as the street.
    private sealed class Sheet
    {
        private readonly SurfaceTool _tool = new();

        internal Sheet() => _tool.Begin(Mesh.PrimitiveType.Triangles);

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            _tool.SetNormal((b - a).Cross(c - a).Normalized());
            _tool.AddVertex(a);
            _tool.AddVertex(c);
            _tool.AddVertex(b);
            _tool.SetNormal((c - a).Cross(d - a).Normalized());
            _tool.AddVertex(a);
            _tool.AddVertex(d);
            _tool.AddVertex(c);
        }

        internal void Place(StreetMesh target, Color tint, Finish finish, int range = 0)
        {
            _tool.Index();
            target.Add(_tool.Commit(), Durbar, Vector3.One, tint, Basis.Identity, finish, range);
            _tool.Dispose();
        }
    }

    private readonly Sheet _clay = new(), _metal = new(), _soffit = new(), _tileEnds = new();

    private void FinishRoofs()
    {
        _clay.Place(mesh, Tile, Finish.Paint);
        _metal.Place(mesh, Copper, Finish.Paint);
        _soffit.Place(mesh, Sal, Finish.Paint);
        _tileEnds.Place(mesh, new("c27959"), Finish.Paint, 1);
    }

    private void Roof(float x, float z, float y, float halfX, float halfZ,
        float peakX, float peakZ, float rise, bool metal = false)
    {
        var centre = new Vector3(x, y, z);
        var skin = metal ? _metal : _clay;
        bool small = halfX < 1;
        float thickness = small ? .085f : .155f;
        float lift = metal ? .179f : small ? .058f : .12f;
        float inset = small ? .43f : .52f;
        mesh.Box(At(x, y - .052f, z), new(2 * Mathf.Lerp(halfX, peakX, inset) + .062f, .09f,
            2 * Mathf.Lerp(halfZ, peakZ, inset) + .062f), Sal, range: 0);
        for (int i = 0; i < 4; i++)
        {
            var normal = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Pi / 2);
            var tangent = Vector3.Up.Cross(normal);
            float width = i % 2 == 0 ? halfX : halfZ, depth = i % 2 == 0 ? halfZ : halfX;
            float top = i % 2 == 0 ? peakX : peakZ, back = i % 2 == 0 ? peakZ : peakX;
            // Each successive course steepens inland. All four edges share
            // exactly the same corner curve, including its upturned end.
            Vector3 Pitched(float u, float v)
            {
                float corner = Mathf.Max(0, (Mathf.Abs(u) - .84f) / .16f);
                float h = lift * corner * (1 - v) * (1 - v) + rise * v * (.73f + .27f * v);
                return centre + tangent * (u * Mathf.Lerp(width, top, v)) +
                    normal * Mathf.Lerp(depth, back, v) + Vector3.Up * h;
            }

            // Raised tile noses overlap the course below. Temple roofs instead
            // have broad metal sheets, exposed seams and darker folded edges.
            float[] across = [-1, -.84f, .84f, 1];
            int rows = small ? 3 : metal ? 4 : 15;
            for (int j = 0; j < rows; j++)
            {
                float a = (float)j / rows, b = (float)(j + 1) / rows;
                var lip = Vector3.Up * (metal ? 0 : small ? .013f : .033f);
                var down = Vector3.Down * thickness;
                for (int k = 1; k < across.Length; k++)
                {
                    float l = across[k - 1], r = across[k];
                    var p = Pitched(l, a);
                    var q = Pitched(r, a);
                    var s = Pitched(l, b);
                    var t = Pitched(r, b);
                    skin.Quad(p + lip, q + lip, t, s);
                    _soffit.Quad(q + down, p + down, s + down, t + down);
                    if (j == 0) _soffit.Quad(p + down, q + down, q + lip, p + lip);
                    else if (!metal) _clay.Quad(p, q, q + lip, p + lip);
                }
            }

            // Close the loft where the chamber meets the sloping soffit. This
            // collar stops inside the roof thickness even on the short hips.
            for (int k = 1; k < across.Length; k++)
            {
                var a = Pitched(across[k - 1], inset) - Vector3.Up * (.42f * thickness);
                var b = Pitched(across[k], inset) - Vector3.Up * (.42f * thickness);
                _soffit.Quad(a with { Y = y - .06f }, b with { Y = y - .06f }, b, a);
            }

            // Timber fascia, deep shadow line and continuous hip rolls.
            for (int k = 1; k < across.Length; k++)
            {
                var a = Durbar + Pitched(across[k - 1], 0);
                var b = Durbar + Pitched(across[k], 0);
                var drop = Vector3.Down * thickness;
                mesh.Beam(a + drop, b + drop, thickness * .9f, Sal, 0);
                if (metal) mesh.Beam(a, b, .067f, Ochre, 0);
            }
            int segments = small ? 2 : 5;
            for (int k = 0; k < segments; k++)
            {
                var a = Durbar + Pitched(1, (float)k / segments);
                var b = Durbar + Pitched(1, (float)(k + 1) / segments);
                mesh.Beam(a, b, small ? .082f : .136f, metal ? Ochre : Tile, 0);
            }
            if (small) continue;
            if (metal)
            {
                var corner = Durbar + Pitched(1, 0);
                mesh.Beam(corner, corner + (normal + tangent) * .108f + Vector3.Up * .19f, .072f, Ochre, 0);
                int sheets = Mathf.CeilToInt(width / .45f);
                for (int k = 1; k < sheets; k++)
                    for (int j = 0; j < rows; j++)
                    {
                        float u = 2f * k / sheets - 1;
                        mesh.Beam(Durbar + Pitched(u, (float)j / rows),
                            Durbar + Pitched(u, (float)(j + 1) / rows), .039f, new("9a986e"), 1);
                    }
            }
            else
            {
                int tiles = Mathf.RoundToInt(width / .087f);
                for (int k = 0; k < tiles; k++)
                {
                    var p = Pitched(2f * k / tiles - 1, 0);
                    var q = Pitched(2f * (k + .93f) / tiles - 1, 0);
                    var nose = normal * .044f - Vector3.Up * .034f;
                    var slope = Vector3.Up * .033f;
                    _tileEnds.Quad(p + nose, q + nose, q + slope, p + slope);
                }
            }
        }
        mesh.Box(At(x, y + rise, z), new(peakX * 2 + .05f, small ? .074f : .14f, peakZ * 2 + .05f),
            metal ? Copper : Tile, range: 0);
    }

    private void Barrel(float x, float z, float y)
    {
        // The arched end faces the court. Both the dark wooden tympanum
        // and the underside follow the vault and leave an overhang at each end.
        mesh.Box(At(x, y + .09f, z), new(3.35f, .27f, 3.92f), Sal, range: 0);
        Vector3 Point(float u, int i)
        {
            float angle = Mathf.Pi * i / 16;
            return new(x + u, y + .21f + 1.36f * Mathf.Sin(angle), z + 2.24f * Mathf.Cos(angle));
        }
        for (int i = 0; i < 16; i++)
        {
            var a = Point(-2.01f, i);
            var b = Point(2.01f, i);
            var c = Point(2.01f, i + 1);
            var d = Point(-2.01f, i + 1);
            _clay.Quad(a, b, c, d);
            var down = Vector3.Down * .132f;
            _soffit.Quad(b + down, a + down, d + down, c + down);
            foreach (int side in new[] { -1, 1 })
            {
                var left = Point(side * 1.63f, i);
                var right = Point(side * 1.63f, i + 1);
                var bottomLeft = left with { Y = y };
                var bottomRight = right with { Y = y };
                if (side < 0) _soffit.Quad(left, right, bottomRight, bottomLeft);
                else _soffit.Quad(right, left, bottomLeft, bottomRight);
                mesh.Beam(Durbar + Point(side * 2.01f, i), Durbar + Point(side * 2.01f, i + 1),
                    .17f, Cut, 0);
            }
        }
        mesh.Beam(Durbar + Point(-2.08f, 8), Durbar + Point(2.08f, 8), .18f, Tile, 0);
    }
}
