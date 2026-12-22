using Godot;
using System;
using System.Collections.Generic;

namespace Everest.Kathmandu;

/// <summary>Original Jagannath-inspired exterior on the northwest Durbar plinth.
/// One side and its right corner are instanced around the centre. All dimensions
/// are artistic approximations inside the existing 15 m square. No physics here.</summary>
internal sealed partial class DurbarShrine
{
    // Proportion and craft references only. No photographic data is embedded.
    // https://ntb.gov.np/kathmandu-durbar-square
    // https://whc.unesco.org/en/list/121
    // Safalphotos, https://commons.wikimedia.org/wiki/File:Jagannath_Temple_and_Pratap_Stambha,_Kathmandu_Durbar_Square,_Nepal.jpg
    // Shadow Ayush, https://commons.wikimedia.org/wiki/File:Jagannath_Temple,_Kathmandu_Durbar_Square4.jpg
    private enum Surface { Timber, Masonry, Stone, Tile, Brass, Cloth }
    private static readonly Color Sal = new("653a28"), Dark = new("3b211c"), Cut = new("925739"),
        Brick = new("ae5741"), Clay = new("ac6244"), Slab = new("ac9983"), Bronze = new("b48242"),
        Gilt = new("edb853"), Fringe = new("b22d29"), Recess = new("271a18");
    private readonly Batch _body = new(), _trim = new(), _fine = new();

    internal static void Build(Node3D root, Vector3 centre, ShaderMaterial street)
    {
        var art = new DurbarShrine();
        art.Platform();
        art.Walls();
        art.Roof(Vector3.Up * 5.26f, 7.04f, 1.94f, 2.46f, false);
        art.Roof(Vector3.Up * 9.02f, 4.36f, .22f, 1.94f, false);
        art.Corner();
        // Just one quadrant of the central finial per instance.
        art._body.Turn(new(0, 10.91f, 0), Gilt, 1, true,
            (.49f, 0), (.51f, .09f), (.39f, .14f), (.19f, .62f), (.24f, .7f),
            (.15f, .79f), (.21f, .9f), (.16f, 1.04f), (.09f, 1.1f), (.12f, 1.2f), (.01f, 1.52f));
        var material = Material(street);
        art._body.Place(root, centre, material, "DurbarShrine", 0);
        art._trim.Place(root, centre, material, "DurbarJoinery", 62);
        art._fine.Place(root, centre, material, "DurbarRelief", 33);
    }

    internal static ShaderMaterial Material(ShaderMaterial street)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/durbar_shrine.gdshader") };
        foreach (var name in new[] { "brick", "plaster", "grain" })
            material.SetShaderParameter(name, street.GetShaderParameter(name));
        return material;
    }

    private sealed class Batch
    {
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Vector2> _uv = [];
        private readonly List<Color> _paint = [];
        private readonly List<int> _indices = [];

        public void Place(Node3D root, Vector3 centre, ShaderMaterial material, string name, float range, float scale = 1, int copies = 4)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _paint.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = copies };
            for (int i = 0; i < copies; i++)
                batch.SetInstanceTransform(i, new(new Basis(Vector3.Up, i * Mathf.Pi / 2), Vector3.Zero));
            root.AddChild(new MultiMeshInstance3D
            {
                Name = name, Position = centre, Scale = Vector3.One * scale, Multimesh = batch, MaterialOverride = material,
                VisibilityRangeEnd = range, VisibilityRangeEndMargin = range > 0 ? 3 : 0,
                CastShadow = range == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        // Local UVs follow the long axis of each carved member. Tile and brick
        // bonds instead use common metre coordinates across neighbouring faces.
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color paint, Surface finish = Surface.Timber)
        {
            int k = _points.Count;
            var u = b - a;
            var v = d - a;
            var n = u.Cross(v).Normalized();
            paint.A = (int)finish / 8f;
            float w = u.Length(), h = v.Length();
            void Put(Vector3 p, float x, float y)
            {
                _points.Add(p);
                _normals.Add(n);
                _uv.Add(w > h ? new(y, x) : new(x, y));
                _paint.Add(paint);
            }
            Put(a, 0, 0); Put(b, w, 0); Put(c, w, h); Put(d, 0, h);
            _indices.Add(k); _indices.Add(k + 2); _indices.Add(k + 1);
            if (c != d) { _indices.Add(k); _indices.Add(k + 3); _indices.Add(k + 2); }
        }

        public void Box(Vector3 p, float w, float h, float d, Color paint, Surface finish = Surface.Timber) =>
            Block(p, Vector3.Right * (w / 2), Vector3.Up * (h / 2), Vector3.Back * (d / 2), paint, finish);

        private void Block(Vector3 p, Vector3 x, Vector3 y, Vector3 z, Color paint, Surface finish)
        {
            void Side(Vector3 a, Vector3 b, Vector3 offset) =>
                Face(p - a - b + offset, p + a - b + offset, p + a + b + offset, p - a + b + offset, paint, finish);
            Side(x, y, z); Side(-x, y, -z);
            Side(-z, y, x); Side(z, y, -x);
            Side(x, -z, y); Side(x, z, -y);
        }

        public void Beam(Vector3 a, Vector3 b, float w, float d, Color paint, Surface finish = Surface.Timber)
        {
            var axis = (b - a).Normalized();
            var cross = axis.Cross(Math.Abs(axis.X) > .97f ? Vector3.Up : Vector3.Right).Normalized();
            var across = axis.Cross(cross);
            Block((a + b) / 2, across * (w / 2), (b - a) / 2, cross * (d / 2), paint, finish);
        }

        public void Turn(Vector3 p, Color color, float scale, bool quadrant, params (float Radius, float Height)[] rings)
        {
            int segments = quadrant ? 6 : 10;
            for (int i = 0; i < segments; i++)
            {
                Vector3 Point(int j, int r)
                {
                    float a = j * (quadrant ? Mathf.Pi / 2 : Mathf.Tau) / segments;
                    var (radius, height) = rings[r];
                    return p + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius) * scale;
                }
                for (int r = 1; r < rings.Length; r++)
                    Face(Point(i, r - 1), Point(i + 1, r - 1), Point(i + 1, r), Point(i, r), color, Surface.Brass);
            }
        }
    }

    private void Platform()
    {
        // A brick retaining wall on each side of the stair, with individually
        // jointed coping stones. The first riser ends exactly at the contact line.
        const float stair = 1.24f;
        for (int level = 0; level < 3; level++)
        {
            float z = 7.5f - level * .78f, y = .05f + level * .48f;
            float inner = z - .78f;
            foreach (int side in new[] { -1, 1 })
            {
                // Return each course into the stair reveal. Adjacent quadrants
                // meet along a single edge.
                Vector3 up = Vector3.Up;
                void Course(float bottom, float top, Color paint, Surface finish)
                {
                    var start = new Vector3(side < 0 ? -z : stair, y + bottom, z);
                    var end = new Vector3(side < 0 ? -stair : z, y + bottom, z);
                    var height = up * (top - bottom);
                    _body.Face(start, end, end + height, start + height, paint, finish);
                    var a = new Vector3(side * stair, y + bottom, side < 0 ? z : inner);
                    var b = new Vector3(side * stair, y + bottom, side < 0 ? inner : z);
                    _body.Face(a, b, b + height, a + height, paint, finish);
                }
                Course(-.01f, .37f, Brick, Surface.Masonry);
                Course(.37f, .4f, Dark, Surface.Timber);
                void EndCap(float front, float back, float height)
                {
                    var a = new Vector3(side * stair, y + .4f, front);
                    var b = new Vector3(side * stair, y + .4f, back);
                    var c = b + up * .08f;
                    var d = a + up * height;
                    if (side < 0) _body.Face(a, b, c, d, Slab, Surface.Stone);
                    else _body.Face(b, a, d, c, Slab, Surface.Stone);
                }
                EndCap(z, z - .026f, .058f);
                EndCap(z - .026f, inner, .08f);
                const int joints = 7;
                for (int j = 0; j < joints; j++)
                {
                    float a = j / (float)joints, b = (j + 1f) / joints;
                    var shade = Slab.Darkened(.035f * ((j * 7 + level * 3 + side + 1) % 5));
                    float top = y + .48f;
                    Vector3 Edge(float t, float h, float depth) => new(side * float.Lerp(stair, depth, t), h, depth);
                    void Strip(float h, float depth, float next, float back)
                    {
                        float l = side < 0 ? b : a, r = side < 0 ? a : b;
                        _body.Face(Edge(l, h, depth), Edge(r, h, depth), Edge(r, next, back), Edge(l, next, back), shade, Surface.Stone);
                    }
                    Strip(top - .08f, z, top - .022f, z);
                    Strip(top - .022f, z, top, z - .026f);
                    Strip(top, z - .026f, top, inner);
                    if (j > 0)
                        _fine.Beam(Edge(a, top, z - .025f), Edge(a, top, inner), .009f, .008f, Dark);
                }
            }
        }
        // Three short flights. Ease each nosing down beneath the two worn tracks.
        for (int i = 0; i < 9; i++)
        {
            float z = 7.5f - i * .26f, y = .21f + i * .16f;
            for (int j = -6; j < 6; j++)
            {
                Vector3 P(int k, float down, float back)
                {
                    float wear = .019f * Mathf.Exp(-Mathf.Pow((Math.Abs(k) - 2.2f) / 1.5f, 2));
                    return new(stair * k / 6, y - down - wear, z - back);
                }
                var stone = Slab.Darkened(.065f + i % 3 * .04f);
                _body.Face(P(j, .18f, 0), P(j + 1, .18f, 0), P(j + 1, .028f, 0), P(j, .028f, 0), stone.Darkened(.19f), Surface.Stone);
                _body.Face(P(j, .028f, 0), P(j + 1, .028f, 0), P(j + 1, 0, .036f), P(j, 0, .036f), Slab, Surface.Stone);
                _body.Face(P(j, 0, .036f), P(j + 1, 0, .036f), P(j + 1, 0, .265f), P(j, 0, .265f), stone, Surface.Stone);
            }
        }
        _body.Face(new(-5.16f, 1.49f, 5.16f), new(5.16f, 1.49f, 5.16f), new(3.4f, 1.49f, 3.4f), new(-3.4f, 1.49f, 3.4f), Slab, Surface.Stone);
    }

    private void Walls()
    {
        // The masonry stands behind three framed, closed lattice panels.
        _body.Face(new(-3.52f, 1.48f, 3.52f), new(3.52f, 1.48f, 3.52f),
            new(3.52f, 6.73f, 3.52f), new(-3.52f, 6.73f, 3.52f), Brick, Surface.Masonry);
        Band(3.62f, 1.58f, .18f, Dark);
        Band(3.74f, 4.12f, .19f, Sal);
        Band(3.83f, 4.29f, .15f, Cut);
        Band(3.94f, 4.47f, .21f, Dark);
        for (int i = -15; i <= 15; i++)
            _trim.Box(new(i * .24f, 4.34f, 3.84f), .122f, .155f, .13f, Sal);
        for (int i = -1; i <= 1; i++) Panel(i * 1.66f, i == 0);
        for (int i = -3; i <= 3; i++) Strut(i * 1.1f, 3.75f, 4.15f, 6.14f, 5.41f, 1);
        Strut(3.54f, 3.54f, 4.1f, 6.04f, 5.49f, 1, true);

        _body.Face(new(-1.99f, 7.3f, 1.99f), new(1.99f, 7.3f, 1.99f),
            new(1.99f, 9.91f, 1.99f), new(-1.99f, 9.91f, 1.99f), Sal);
        Band(2.23f, 7.78f, .17f, Dark);
        Band(2.14f, 7.92f, .12f, Cut);
        Band(2.1f, 8.88f, .17f, Dark);
        for (int i = -1; i <= 1; i++)
        {
            _body.Box(new(i * 1.04f, 8.43f, 2), .9f, .87f, .09f, Recess);
            for (int k = -3; k <= 3; k++)
                _trim.Box(new(i * 1.04f + k * .115f, 8.43f, 2.073f), .05f, .87f, .065f, Cut);
        }
        for (int i = -2; i <= 2; i++) Strut(i * .91f, 2.12f, 7.94f, 3.77f, 9.05f, .78f);
        Strut(1.97f, 1.97f, 7.95f, 3.75f, 9.19f, .78f, true);
    }

    private void Band(float z, float y, float h, Color paint) =>
        _body.Box(new(0, y, z - .26f), z * 2 - .04f, h, .52f, paint);

    private void Panel(float x, bool centre)
    {
        float top = centre ? 3.77f : 3.54f;
        _body.Box(new(x, 2.79f, 3.54f), 1.62f, 2.5f, .11f, Dark);
        _body.Box(new(x, 2.68f, 3.61f), 1.19f, 2.04f, .055f, Recess);
        for (int s = -1; s <= 1; s += 2)
        {
            float post = x + s * .69f;
            _body.Box(new(post, 2.8f, 3.68f), .202f, 2.49f, .235f, Sal);
            _trim.Box(new(post + s * .075f, 2.82f, 3.81f), .046f, 2.45f, .05f, Cut);
            foreach (float y in new[] { 1.78f, 1.91f, 3.58f, 3.91f })
                _trim.Box(new(post, y, 3.7f), .27f, .079f, .27f, Cut);
            _trim.Box(new(x + s * .554f, 2.65f, 3.71f), .073f, 2.02f, .081f, Bronze);
            _trim.Box(new(x + s * .262f, 2.33f, 3.66f), .467f, 1.19f, .046f, Sal);
            for (int k = 0; k < 4; k++)
                _fine.Box(new(x + s * (.09f + k * .115f), 2.33f, 3.695f), .022f, 1.16f, .022f, Cut);
            for (int k = 0; k < 3; k++)
            {
                float y = 1.86f + k * .47f;
                _trim.Box(new(x + s * .26f, y, 3.71f), .5f, .057f, .054f, Dark);
                _fine.Box(new(x + s * .18f, y, 3.75f), .044f, .044f, .031f, Gilt, Surface.Brass);
            }
        }
        // Interlocking timber lattice clipped to the transom.
        for (int i = -6; i <= 6; i++)
            foreach (int side in new[] { -1, 1 })
            {
                float intercept = .124f * i;
                float a = Math.Max(-.316f, -.51f - intercept), b = Math.Min(.316f, .51f - intercept);
                Vector3 At(float t) => new(x + t + intercept, 3.281f + side * t, 3.67f + side * .018f);
                _trim.Beam(At(a), At(b), .033f, .031f, Cut);
            }
        _trim.Box(new(x, 2.94f, 3.735f), 1.136f, .076f, .083f, Sal);
        _body.Box(new(x, top, 3.755f), 1.59f, .14f, .25f, Sal);
        _trim.Box(new(x, top + .09f, 3.77f), 1.62f, .047f, .26f, Cut);
        for (int i = -6; i <= 6; i++)
            _fine.Box(new(x + i * .112f, top, 3.895f), .055f, .073f, .036f, Bronze, Surface.Brass);
        // Original floral relief above each panel.
        _trim.Box(new(x, top + .206f, 3.779f), .428f, .346f, .261f, Dark);
        _fine.Box(new(x, top + .206f, 3.918f), .093f, .093f, .049f, Gilt, Surface.Brass);
        for (int j = 0; j < 12; j++)
        {
            float angle = j * Mathf.Tau / 12;
            Vector3 At(float radius) => new(x + Mathf.Sin(angle) * radius, top + .205f + Mathf.Cos(angle) * radius, 3.927f);
            _fine.Beam(At(.045f), At(j % 2 == 0 ? .177f : .141f), .043f, .052f, j % 2 == 0 ? Bronze : Cut);
        }
    }

    private void Strut(float x, float z, float low, float end, float high, float scale, bool hip = false)
    {
        Vector3 a = new(x, low, z), b = new(hip ? end : x, high, end);
        _body.Beam(a, b, .214f * scale, .26f * scale, Sal);
        var normal = -(b - a).Normalized().Cross(hip ? new Vector3(1, 0, -1).Normalized() : Vector3.Right);
        var across = (b - a).Normalized().Cross(normal);
        Vector3 Front(float t, float offset = 0) => a.Lerp(b, t) + (normal * .142f + across * offset) * scale;
        foreach (float t in new[] { .12f, .23f, .72f, .85f })
            _trim.Beam(a.Lerp(b, t), a.Lerp(b, t + .046f), .318f * scale, .318f * scale, Cut);
        _trim.Beam(Front(.24f), Front(.73f), .077f * scale, .066f * scale, Cut);
        for (int j = 0; j < 3; j++)
        {
            float t = .25f + j * .147f;
            foreach (int s in new[] { -1, 1 })
            {
                var petal = Front(t + .067f, s * .127f);
                _fine.Beam(Front(t), petal, .049f * scale, .059f * scale, Cut);
                _fine.Beam(petal, Front(t + .142f), .041f * scale, .044f * scale, Bronze);
            }
        }
    }

    // A flared hip, including the soffit, projecting ridge, rafters and folded
    // cloth below the lip. The small corner shrine uses the same construction
    // with shorter tile runs and its own four faces.
    private void Roof(Vector3 origin, float outer, float inner, float rise, bool small, bool gilded = false)
    {
        float scale = small ? .37f : 1;
        int courses = small ? 3 : 15, spans = small ? 4 : 12;
        for (int face = 0; face < (small ? 4 : 1); face++)
        {
            var basis = new Basis(Vector3.Up, face * Mathf.Pi / 2);
            Vector3 At(float t, float x, float lift = 0)
            {
                float radius = float.Lerp(outer, inner, t);
                float y = rise * t * (.66f + .34f * t) + scale * .165f * Mathf.Pow(x, 6) * (1 - t);
                return origin + basis * new Vector3(x * radius, y + lift, radius);
            }
            for (int i = 0; i < spans; i++)
            {
                float a = -1 + i * 2f / spans, b = -1 + (i + 1) * 2f / spans;
                for (int j = 0; j < courses; j++)
                {
                    float lo = j / (float)courses, hi = (j + 1f) / courses;
                    _body.Face(At(lo, a), At(lo, b), At(hi, b), At(hi, a),
                        gilded ? Gilt : Clay, gilded ? Surface.Brass : Surface.Tile);
                    if (gilded) _trim.Beam(At(lo, a, .015f), At(hi, a, .015f), .047f, .06f, Bronze, Surface.Brass);
                    float thickness = -.148f * scale;
                    _body.Face(At(lo, b, thickness), At(lo, a, thickness), At(hi, a, thickness), At(hi, b, thickness), Dark);
                }
                _body.Face(At(0, a, -.157f * scale), At(0, b, -.157f * scale), At(0, b), At(0, a), Sal);
                if (!small)
                {
                    // Continuous purlin below the rafter ends, level with the strut heads.
                    _body.Beam(At(.17f, a, -.253f), At(.17f, b, -.253f), .168f, .184f, Sal);
                    _trim.Beam(At(0, a, -.166f), At(.46f, a, -.231f), .106f, .123f, Cut);
                    _trim.Beam(At(0, (a + b) / 2, -.166f), At(.46f, (a + b) / 2, -.231f), .086f, .106f, Sal);
                }
            }
            for (int j = 0; j < courses; j++)
                _body.Beam(At(j / (float)courses, 1, .034f * scale), At((j + 1f) / courses, 1, .034f * scale),
                    .19f * scale, .132f * scale, gilded ? Bronze : Clay.Lightened(.11f), gilded ? Surface.Brass : Surface.Tile);
            var corner = At(0, 1);
            _body.Beam(corner, corner + basis * new Vector3(.136f, .21f, .136f) * scale, .126f * scale, .14f * scale, Bronze, Surface.Brass);
            int folds = small ? 10 : 86;
            Vector3 Hem(int i, bool bottom)
            {
                float x = -1 + 2f * i / folds;
                float down = bottom ? -.35f - .055f * Mathf.Sin(i * .49f) : -.093f;
                return At(0, x, down * scale) + basis * Vector3.Back * (i % 2 == 0 ? .006f : .042f) * scale;
            }
            for (int i = 0; i < folds; i++)
            {
                var a = Hem(i, true);
                var b = Hem(i + 1, true);
                _body.Face(a, b, Hem(i + 1, false), Hem(i, false), Fringe, Surface.Cloth);
                if (!small)
                    _trim.Face(a - Vector3.Up * .024f, b - Vector3.Up * .024f, b, a, Slab, Surface.Cloth);
            }
            if (small) continue;
            for (int i = -3; i <= 3; i++)
            {
                var bell = At(0, i * .29f, -.62f - (i % 2 == 0 ? .045f : 0));
                _trim.Box(bell + Vector3.Up * .25f, .02f, .49f, .02f, Bronze, Surface.Brass);
                _trim.Turn(bell, Bronze, .87f, false, (.102f, 0), (.105f, .025f), (.072f, .055f), (.052f, .146f), (.01f, .177f));
                _fine.Box(bell - Vector3.Up * .034f, .028f, .092f, .028f, Gilt, Surface.Brass);
            }
        }
    }

    private void Corner()
    {
        Vector3 p = new(4.93f, 1.49f, 4.93f);
        _body.Box(p + Vector3.Up * .085f, 1.29f, .17f, 1.29f, Slab, Surface.Stone);
        _body.Box(p + Vector3.Up * .652f, 1.067f, 1.06f, 1.067f, Brick, Surface.Masonry);
        _body.Box(p + Vector3.Up * 1.12f, 1.21f, .138f, 1.21f, Sal);
        _body.Box(p + Vector3.Up * 1.707f, .61f, .68f, .61f, Sal);
        for (int i = 0; i < 4; i++)
        {
            var basis = new Basis(Vector3.Up, i * Mathf.Pi / 2);
            _trim.Box(p + basis * new Vector3(.493f, .65f, .493f), .137f, .93f, .137f, Cut);
            foreach (int side in new[] { -1, 1 })
                _trim.Beam(p + basis * new Vector3(side * .31f, .89f, .53f),
                    p + basis * new Vector3(side * .65f, 1.31f, .92f), .075f, .084f, Sal);
        }
        Roof(p + Vector3.Up * 1.34f, 1.067f, .25f, .385f, true);
        Roof(p + Vector3.Up * 2, .672f, .063f, .29f, true);
        _body.Turn(p + Vector3.Up * 2.26f, Bronze, 1, false, (.113f, 0), (.05f, .136f), (.072f, .177f), (.004f, .29f));
    }
}
