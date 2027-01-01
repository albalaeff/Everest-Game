using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Surface types, in the order asan.gdshader reads them from UV2.x.</summary>
internal enum Stuff
{
    Timber, Brick, Plaster, Stone, Tile, Metal, Sheet, Cloth, Paint, Jute, Fruit, Glass, Shutter, Sign, Glow, Crate, Paper, Grain
}

/// <summary>Merges hand-modelled pieces into one mesh per 14 m cell and level of detail.
/// Every piece shares one material: a tint and shade per vertex, a surface type and its pattern.</summary>
internal sealed class Craft
{
    private const float Cell = 14;
    // Kept at every distance, to the end of a lane, and at arm's length.
    private static readonly float[] Reach = [0, 110, 55];

    private sealed class Part
    {
        internal readonly List<Vector3> Points = [], Normals = [];
        internal readonly List<Vector2> Uv = [], Kind = [];
        internal readonly List<Color> Paint = [];
        internal readonly List<int> Index = [];
    }

    private readonly Dictionary<(int, int, int), Part> _parts = [];
    private Part _part = null!;
    private int _level;
    private Transform3D _frame = Transform3D.Identity;
    internal readonly Random Random;
    internal int Triangles { get; private set; }

    internal Craft(int seed)
    {
        Random = new Random(seed);
        Place(Transform3D.Identity);
    }

    internal float R(float min, float max) => float.Lerp(min, max, Random.NextSingle());
    internal T Pick<T>(params T[] from) => from[Random.Next(from.Length)];

    /// <summary>How open to the sky the next pieces are, 0 to 1.</summary>
    internal float Shade = 1;

    // Re-evaluate the original curves and painted ribs at arm's length.
    // Keep the three lighter market meshes for the open streets and deeper layers.
    internal bool CloseProduce;

    internal int Level
    {
        get => _level;
        set
        {
            _level = value;
            Place(_frame);
        }
    }

    internal Transform3D Frame => _frame;

    /// <summary>Set the local axes for the next pieces. The origin also picks the cell.</summary>
    internal void Place(Transform3D frame)
    {
        _frame = frame;
        var key = ((int)Floor(frame.Origin.X / Cell), (int)Floor(frame.Origin.Z / Cell), _level);
        if (!_parts.TryGetValue(key, out _part!)) _parts.Add(key, _part = new Part());
    }

    internal void Place(Vector3 at, float yaw) => Place(new(new Basis(Vector3.Up, yaw), at));

    internal void Within(Transform3D local, Action build)
    {
        var frame = _frame;
        _frame = frame * local;
        build();
        _frame = frame;
    }

    internal void Within(Vector3 at, float yaw, Action build) => Within(new(new Basis(Vector3.Up, yaw), at), build);

    internal void Fine(Action build)
    {
        int level = _level;
        Level = 2;
        build();
        Level = level;
    }

    private int Vertex(Vector3 p, Vector3 n, Vector2 uv, Color tint, Stuff stuff, float aux)
    {
        _part.Points.Add(_frame * p);
        _part.Normals.Add((_frame.Basis * n).Normalized());
        _part.Uv.Add(uv);
        _part.Kind.Add(new((float)stuff, aux));
        tint.A = Shade;
        _part.Paint.Add(tint);
        return _part.Points.Count - 1;
    }

    // Corners run anticlockwise seen from the lit side. Godot's front faces are clockwise.
    private void Face(int a, int b, int c)
    {
        _part.Index.Add(a);
        _part.Index.Add(c);
        _part.Index.Add(b);
        Triangles++;
    }

    internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, Stuff stuff, float aux = 0, Rect2? map = null)
    {
        var n = (b - a).Cross(d - a);
        if (n.LengthSquared() < 1e-12f) n = (c - b).Cross(d - b);
        float w = a.DistanceTo(b), h = a.DistanceTo(d);
        // Read the texture upright: v runs down from the top edge.
        var r = map ?? new Rect2(0, 0, w, h);
        int i = Vertex(a, n, r.Position + new Vector2(0, r.Size.Y), tint, stuff, aux);
        Vertex(b, n, r.End, tint, stuff, aux);
        Vertex(c, n, r.Position + new Vector2(r.Size.X, 0), tint, stuff, aux);
        Vertex(d, n, r.Position, tint, stuff, aux);
        Face(i, i + 1, i + 2);
        Face(i, i + 2, i + 3);
    }

    internal void Box(float x, float y, float z, float w, float h, float d, Color tint, Stuff stuff = Stuff.Timber, float aux = 0) =>
        Box(new Transform3D(Basis.Identity, new(x, y, z)), new(w, h, d), tint, stuff, aux);

    /// <summary>A box around the local origin of <paramref name="at"/>. The pattern goes on its front only.</summary>
    internal void Box(Transform3D at, Vector3 size, Color tint, Stuff stuff = Stuff.Timber, float aux = 0)
    {
        var s = size / 2;
        Vector3 P(float x, float y, float z) => at * new Vector3(x * s.X, y * s.Y, z * s.Z);
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), tint, stuff, aux);
        Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), tint, stuff);
        Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), tint, stuff);
        Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), tint, stuff);
        Quad(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1), tint, stuff);
        Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), tint, stuff);
    }

    internal void Beam(Vector3 a, Vector3 b, float w, float h, Color tint, Stuff stuff = Stuff.Timber, float aux = 0)
    {
        var axis = (b - a).Normalized();
        var across = (Abs(axis.Y) > .97f ? Vector3.Back : Vector3.Up).Cross(axis).Normalized();
        // Length on local Y, so timber grain follows the member.
        Box(new Transform3D(new Basis(across, axis, across.Cross(axis)), (a + b) / 2), new(w, a.DistanceTo(b), h), tint, stuff, aux);
    }

    /// <summary>A turned form: rings of (radius, height) from the bottom up.</summary>
    internal void Turn(Vector3 at, int sides, Color tint, Stuff stuff, params ReadOnlySpan<(float Radius, float Height)> rings) =>
        Turn(new Transform3D(Basis.Identity, at), sides, tint, stuff, 0, rings);

    internal void Turn(Transform3D at, int sides, Color tint, Stuff stuff, float aux, params ReadOnlySpan<(float Radius, float Height)> rings)
    {
        int first = 0;
        float run = 0;
        for (int r = 0; r < rings.Length; r++)
        {
            var (radius, height) = rings[r];
            var before = rings[Math.Max(0, r - 1)];
            var after = rings[Math.Min(rings.Length - 1, r + 1)];
            var slope = new Vector2(after.Height - before.Height, before.Radius - after.Radius).Normalized();
            if (r > 0) run += new Vector2(radius - before.Radius, height - before.Height).Length();
            for (int i = 0; i <= sides; i++)
            {
                float a = Tau * i / sides;
                var way = new Vector3(Sin(a), 0, Cos(a));
                int k = Vertex(at * (way * radius + Vector3.Up * height), at.Basis * (way * slope.X + Vector3.Up * slope.Y),
                    new(Tau * i / sides * Max(.02f, rings[rings.Length / 2].Radius), -run), tint, stuff, aux);
                if (r == 0 && i == 0) first = k;
                if (r == 0 || i == 0) continue;
                Face(k - sides - 2, k - sides - 1, k);
                Face(k - sides - 2, k, k - 1);
            }
        }
        _ = first;
    }

    /// <summary>A lumpy ball: fruit, vegetables, dough, a sack's belly.</summary>
    internal void Blob(Transform3D at, Vector3 radii, int sides, int rings, float lumps, Color tint, Stuff stuff = Stuff.Fruit, float aux = 0)
    {
        float seed = R(0, 9);
        for (int r = 0; r <= rings; r++)
            for (int i = 0; i <= sides; i++)
            {
                float a = Tau * (i % sides) / sides, b = PI * r / rings;
                var way = new Vector3(Sin(b) * Sin(a), -Cos(b), Sin(b) * Cos(a));
                float bump = 1 + lumps * (Sin(way.X * 3.1f + seed) * Cos(way.Z * 3.7f - seed) + .5f * Sin(way.Y * 5 + seed * 3));
                var n = way / radii;
                int k = Vertex(at * (way * radii * bump), at.Basis * n, new(a * radii.X, b * radii.Y), tint, stuff, aux);
                if (r == 0 || i == 0) continue;
                if (r > 1) Face(k - sides - 2, k - sides - 1, k);
                if (r < rings) Face(k - sides - 2, k, k - 1);
                else if (r == 1) Face(k - sides - 2, k, k - 1);
            }
    }

    /// <summary>A curved sheet: cloth, tarps, roofs. (u, v) in 0..1, lit on the side that u × v points to.</summary>
    internal void Sheet(Func<float, float, Vector3> at, int nu, int nv, Vector2 metres, Color tint, Stuff stuff, float aux = 0,
        Func<float, float, float>? shade = null)
    {
        if (CloseProduce) (nu, nv) = (nu + 1, nv + 1);
        float keep = Shade;
        const float e = .004f;
        for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
            {
                float u = (float)i / nu, v = (float)j / nv;
                float u0 = Max(0, u - e), u1 = Min(1, u + e), v0 = Max(0, v - e), v1 = Min(1, v + e);
                var n = (at(u1, v) - at(u0, v)).Cross(at(u, v1) - at(u, v0));
                if (n.LengthSquared() < 1e-14f) n = Vector3.Up;
                if (shade != null) Shade = keep * shade(u, v);
                int k = Vertex(at(u, v), n, new(u * metres.X, (1 - v) * metres.Y), tint, stuff, aux);
                if (i == 0 || j == 0) continue;
                Face(k - nu - 2, k - nu - 1, k);
                Face(k - nu - 2, k, k - 1);
            }
        Shade = keep;
    }

    /// <summary>A closed form from a point for each angle and height: the seam and both poles shade smoothly.
    /// <paramref name="at"/> takes the angle and 0 to 1 from the bottom up, and so does <paramref name="paint"/>.</summary>
    internal void Form(int sides, int rings, Func<float, float, Vector3> at, Vector2 metres, Func<float, float, Color> paint, Stuff stuff = Stuff.Fruit, float aux = 0)
    {
        if (CloseProduce) (sides, rings) = (sides + sides / 5, rings + rings / 5);
        Rings(sides, rings, at, metres, paint, stuff, aux);
    }

    // Parametric forms can sample any height. A swept stem has one ring per
    // recorded cross-section, so only its circumference can be refined.
    private void Rings(int sides, int rings, Func<float, float, Vector3> at, Vector2 metres,
        Func<float, float, Color> paint, Stuff stuff, float aux)
    {
        var points = new Vector3[(rings + 1) * sides];
        var normals = new Vector3[points.Length];
        int Slot(int r, int i) => r * sides + i % sides;
        for (int r = 0; r <= rings; r++)
            for (int i = 0; i < sides; i++) points[Slot(r, i)] = at(Tau * i / sides, (float)r / rings);
        for (int r = 0; r < rings; r++)
            for (int i = 0; i < sides; i++)
            {
                int a = Slot(r, i), b = Slot(r, i + 1), c = Slot(r + 1, i + 1), d = Slot(r + 1, i);
                var n = (points[c] - points[a]).Cross(points[d] - points[b]);
                normals[a] += n; normals[b] += n; normals[c] += n; normals[d] += n;
            }
        foreach (int r in stackalloc[] { 0, rings })
        {
            // Rings drawn together to a point share one normal.
            if (points[Slot(r, 0)].DistanceSquaredTo(points[Slot(r, sides / 2)]) > 1e-9f) continue;
            var sum = Vector3.Zero;
            for (int i = 0; i < sides; i++) sum += normals[Slot(r, i)];
            for (int i = 0; i < sides; i++) normals[Slot(r, i)] = sum;
        }
        for (int r = 0; r <= rings; r++)
            for (int i = 0; i <= sides; i++)
            {
                float a = Tau * i / sides, t = (float)r / rings;
                int k = Vertex(points[Slot(r, i)], normals[Slot(r, i)], new((float)i / sides * metres.X, t * metres.Y), paint(i == sides ? 0 : a, t), stuff, aux);
                if (r == 0 || i == 0) continue;
                Face(k - sides - 2, k - sides - 1, k);
                Face(k - sides - 2, k, k - 1);
            }
    }

    /// <summary>A tapering limb along a line: roots, pods, bananas, stalks.</summary>
    internal void Horn(ReadOnlySpan<Vector3> line, ReadOnlySpan<float> radii, int sides, Func<float, float, Color> paint, Stuff stuff = Stuff.Fruit, float aux = 0)
    {
        if (CloseProduce) sides += Math.Max(2, sides / 3);
        int n = line.Length;
        var centre = line.ToArray();
        var size = radii.ToArray();
        var x = new Vector3[n];
        var y = new Vector3[n];
        float length = 0;
        for (int i = 0; i < n; i++)
        {
            var way = (centre[Math.Min(i + 1, n - 1)] - centre[Math.Max(0, i - 1)]).Normalized();
            var side = i == 0 ? (Abs(way.Y) > .9f ? Vector3.Back : Vector3.Up) : y[i - 1];
            x[i] = side.Cross(way).Normalized();
            y[i] = way.Cross(x[i]);
            if (i > 0) length += centre[i].DistanceTo(centre[i - 1]);
        }
        Rings(sides, n - 1, (a, t) =>
        {
            int i = (int)Round(t * (n - 1));
            return centre[i] + (x[i] * Sin(a) - y[i] * Cos(a)) * -size[i];
        }, new(Tau * size[n / 2], length), paint, stuff, aux);
    }

    /// <summary>One piece by itself, as a mesh to be drawn many times.</summary>
    internal static ArrayMesh Piece(int seed, Action<Craft> build)
    {
        var craft = new Craft(seed);
        build(craft);
        return Bake(craft._part, Vector3.Zero);
    }

    internal void Tube(ReadOnlySpan<Vector3> line, float radius, int sides, Color tint, Stuff stuff, float aux = 0)
    {
        float run = 0;
        for (int r = 0; r < line.Length; r++)
        {
            var way = (line[Math.Min(r + 1, line.Length - 1)] - line[Math.Max(0, r - 1)]).Normalized();
            var x = (Abs(way.Y) > .95f ? Vector3.Back : Vector3.Up).Cross(way).Normalized();
            var y = way.Cross(x);
            if (r > 0) run += line[r].DistanceTo(line[r - 1]);
            for (int i = 0; i <= sides; i++)
            {
                float a = Tau * i / sides;
                var n = x * Cos(a) + y * Sin(a);
                int k = Vertex(line[r] + n * radius, n, new(a * radius, run), tint, stuff, aux);
                if (r == 0 || i == 0) continue;
                Face(k - sides - 2, k - 1, k);
                Face(k - sides - 2, k, k - sides - 1);
            }
        }
    }

    /// <summary>A hanging line from a to b that sags by <paramref name="sag"/> metres.</summary>
    internal void Wire(Vector3 a, Vector3 b, float sag, float radius, Color tint, int steps = 9, int sides = 3)
    {
        Span<Vector3> line = stackalloc Vector3[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            line[i] = a.Lerp(b, t) + Vector3.Down * (4 * sag * t * (1 - t));
        }
        Tube(line, radius, sides, tint, Stuff.Paint);
    }

    /// <summary>Every triangle so far. The lists stay as they are after Commit, so another thread may read them.</summary>
    internal List<(List<Vector3> Points, List<int> Index, List<Vector2> Kind)> Drawn() => [.. _parts.Values.Select(p => (p.Points, p.Index, p.Kind))];

    private static ArrayMesh Bake(Part part, Vector3 centre)
    {
        var points = part.Points.ToArray();
        for (int i = 0; i < points.Length; i++) points[i] -= centre;
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = part.Normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = part.Uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = part.Kind.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = part.Paint.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = part.Index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    internal void Commit(Node3D root, ShaderMaterial material)
    {
        foreach (var ((x, z, level), part) in _parts)
        {
            if (part.Points.Count == 0) continue;
            // Centre each mesh on its own pieces, so its range is measured from there.
            var centre = Vector3.Zero;
            foreach (var p in part.Points) centre += p;
            centre /= part.Points.Count;
            root.AddChild(new MeshInstance3D
            {
                Name = $"Asan{level}_{x}_{z}",
                Mesh = Bake(part, centre),
                Position = centre,
                MaterialOverride = material,
                VisibilityRangeEnd = Reach[level],
                VisibilityRangeEndMargin = level > 0 ? 3 : 0,
                CastShadow = level == 2 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
            });
        }
        _parts.Clear();
    }
}
