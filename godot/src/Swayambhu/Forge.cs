using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>What a surface is made of. Each has a material of its own (Finishes).</summary>
internal enum Stuff { Paving, Hewn, Masonry, Lime, Dome, Gilt, Openwork, Brick, Wood, Iron, Steel, Tile, Paint, Cloth, Earth, Bark, Face, Leaf, Road, Chir, Pipal }

/// <summary>A band of the gilt picture (tools/boudha/paint.py): its top, its foot, and how many metres the picture's width covers.</summary>
internal readonly record struct Band(float Top, float Foot, float Span)
{
    internal static readonly Band Sheet = new(0, 512, 4.4f), Bead = new(512, 640, 5.6f), Petal = new(640, 768, 5.6f), Lace = new(768, 960, 5.6f),
        Fringe = new(960, 1216, 5.05f), Plain = new(1728, 1856, 3), Rope = new(1856, 2048, 4);
}

/// <summary>Puts the temple together from simple shapes. What it makes is drawn by material and by block of ground, and
/// whatever is solid also stops a walker and carries a monkey: one shape for all three.</summary>
internal sealed class Forge(Node3D root, Func<Stuff, Material> finish)
{
    private const float Block = 24;

    private sealed class Pile
    {
        internal readonly List<Vector3> Points = [], Normals = [];
        internal readonly List<Vector2> At = [];
        internal readonly List<Color> Tints = [];
        internal readonly List<int> Index = [];
    }

    private Dictionary<(Stuff, int, int, int), Pile> _piles = [];
    private readonly Dictionary<(int, int), List<Vector3>> _solid = [];
    private readonly Stack<(Transform3D, bool, int, Color)> _kept = [];

    /// <summary>Where the next shapes go.</summary>
    internal Transform3D Place { get; set; } = Transform3D.Identity;
    /// <summary>Whether the next shapes can be walked into and climbed on.</summary>
    internal bool Solid { get; set; } = true;
    /// <summary>How far off the next shapes can be seen, in metres; nought is for ever.</summary>
    internal int Reach { get; set; }
    /// <summary>The next shapes' colour, times the material's own. Alpha is how open to the sky they are.</summary>
    internal Color Tint { get; set; } = Colors.White;
    internal int Triangles { get; private set; }
    /// <summary>All that is solid, three corners a triangle, once it is finished.</summary>
    internal readonly List<System.Numerics.Vector3> Hard = [];

    /// <summary>Does something in a place of its own, and comes back.</summary>
    internal void In(Transform3D place, Action build)
    {
        _kept.Push((Place, Solid, Reach, Tint));
        Place *= place;
        build();
        (Place, Solid, Reach, Tint) = _kept.Pop();
    }

    internal void With(Action build, bool? solid = null, int? reach = null, Color? tint = null)
    {
        _kept.Push((Place, Solid, Reach, Tint));
        (Solid, Reach, Tint) = (solid ?? Solid, reach ?? Reach, tint ?? Tint);
        build();
        (Place, Solid, Reach, Tint) = _kept.Pop();
    }

    internal static Transform3D At(float x, float y, float z, float yaw = 0) => new(new Basis(Vector3.Up, yaw), new(x, y, z));

    /// <summary>Two directions along a surface: level, and up it. The shaders work out the same two from the normal.</summary>
    internal static (Vector3 Along, Vector3 Rise) Grain(Vector3 normal)
    {
        var along = Abs(normal.Y) > .98f ? Vector3.Right : Vector3.Up.Cross(normal).Normalized();
        return (along, normal.Cross(along));
    }

    private Pile For(Stuff stuff, Vector3 at)
    {
        float block = stuff == Stuff.Earth ? Block * 3 : Block;
        var key = (stuff, Mathf.FloorToInt(at.X / block), Mathf.FloorToInt(at.Z / block), Reach);
        if (!_piles.TryGetValue(key, out var pile)) _piles[key] = pile = new();
        return pile;
    }

    /// <summary>A triangle with a normal at each corner. Which way round the corners come doesn't matter.</summary>
    internal void Tri(Stuff stuff, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc, Color ta, Color tb, Color tc)
    {
        var face = (b - a).Cross(c - a);
        if (face.LengthSquared() < 1e-12f) return;
        if (face.Dot(na + nb + nc) > 0) (b, c, nb, nc, ub, uc, tb, tc) = (c, b, nc, nb, uc, ub, tc, tb);
        var (a0, b0, c0) = (a, b, c);
        (a, b, c) = (Place * a, Place * b, Place * c);
        var pile = For(stuff, a);
        int n = pile.Points.Count;
        pile.Points.AddRange([a, b, c]);
        // A squeezed shape's normals lean the other way than its points, and a pole of a ball may have none of its own.
        var turn = Place.Basis.Inverse().Transposed();
        var flat = (turn * -(b0 - a0).Cross(c0 - a0)).Normalized();
        Vector3 Out(Vector3 n) => (turn * n) is var o && o.LengthSquared() > 1e-10f && o.IsFinite() ? o.Normalized() : flat;
        pile.Normals.AddRange([Out(na), Out(nb), Out(nc)]);
        pile.At.AddRange([ua, ub, uc]);
        pile.Tints.AddRange([ta * Tint, tb * Tint, tc * Tint]);
        pile.Index.AddRange([n, n + 1, n + 2]);
        Triangles++;
        if (!(a + b + c).IsFinite()) throw new Exception("NaN");
        if (Solid) Hull(a, b, c, true);
    }

    /// <summary>A triangle that stops walkers and is never seen.</summary>
    internal void Hull(Vector3 a, Vector3 b, Vector3 c, bool placed = false)
    {
        if (!placed) (a, b, c) = (Place * a, Place * b, Place * c);
        var key = (Mathf.FloorToInt(a.X / Block), Mathf.FloorToInt(a.Z / Block));
        if (!_solid.TryGetValue(key, out var list)) _solid[key] = list = [];
        list.AddRange([a, b, c]);
    }

    /// <summary>A flat face with four corners in order. Its picture is laid in metres, level and upright.</summary>
    internal void Quad(Stuff stuff, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float foot = 1, Band? band = null)
    {
        var n = (b - a).Cross(c - a);
        if (n.LengthSquared() < 1e-10f) n = (c - a).Cross(d - a);
        n = n.Normalized();
        if (n.Dot(facing) < 0) n = -n;
        var (along, rise) = Grain(n);
        Vector2 Lay(Vector3 p)
        {
            var w = band is null ? Place * p : p;
            var (al, ri) = band is null ? Grain((Place.Basis * n).Normalized()) : (along, rise);
            return new(w.Dot(al), -w.Dot(ri));
        }
        Vector2 ua = Lay(a), ub = Lay(b), uc = Lay(c), ud = Lay(d);
        if (band is { } g)
        {
            float low = Min(Min(ua.Y, ub.Y), Min(uc.Y, ud.Y)), high = Max(Max(ua.Y, ub.Y), Max(uc.Y, ud.Y));
            Vector2 On(Vector2 v) => new(v.X / g.Span, (g.Top + 3 + (g.Foot - g.Top - 6) * (v.Y - low) / Max(1e-4f, high - low)) / 2048);
            (ua, ub, uc, ud) = (On(ua), On(ub), On(uc), On(ud));
        }
        // The lower corners lie in more shade.
        Color dark = new(1, 1, 1, foot), white = Colors.White;
        float mid = (a.Y + b.Y + c.Y + d.Y) / 4;
        Color Shade(Vector3 p) => foot < 1 && p.Y < mid ? dark : white;
        Tri(stuff, a, b, c, n, n, n, ua, ub, uc, Shade(a), Shade(b), Shade(c));
        Tri(stuff, a, c, d, n, n, n, ua, uc, ud, Shade(a), Shade(c), Shade(d));
    }

    /// <summary>A box by its middle and size. Foot is how open its lower edge is. Skip names faces left out: x X y Y z Z, capitals the far ones.</summary>
    internal void Box(Stuff stuff, Vector3 at, Vector3 size, string skip = "", float foot = 1, Band? band = null)
    {
        var h = size / 2;
        Vector3 P(float x, float y, float z) => at + new Vector3(x * h.X, y * h.Y, z * h.Z);
        if (!skip.Contains('X')) Quad(stuff, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.Right, foot, band);
        if (!skip.Contains('x')) Quad(stuff, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), Vector3.Left, foot, band);
        if (!skip.Contains('Z')) Quad(stuff, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.Back, foot, band);
        if (!skip.Contains('z')) Quad(stuff, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.Forward, foot, band);
        if (!skip.Contains('Y')) Quad(stuff, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.Up, 1, band);
        if (!skip.Contains('y')) Quad(stuff, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.Down, .5f, band);
    }

    /// <summary>A box standing on y with its upper edges cut back a little, as stone is dressed.</summary>
    internal void Stone(Stuff stuff, Vector3 foot, Vector3 size, float cut = .02f, float open = .6f)
    {
        float x = size.X / 2, z = size.Z / 2, y = size.Y;
        Vector3 L(float sx, float sz) => foot + new Vector3(sx * x, 0, sz * z);
        Vector3 M(float sx, float sz) => foot + new Vector3(sx * x, y - cut, sz * z);
        Vector3 T(float sx, float sz) => foot + new Vector3(sx * (x - cut), y, sz * (z - cut));
        foreach (var (ax, az, bx, bz, n) in new[] { (-1, 1, 1, 1, Vector3.Back), (1, 1, 1, -1, Vector3.Right), (1, -1, -1, -1, Vector3.Forward), (-1, -1, -1, 1, Vector3.Left) })
        {
            Quad(stuff, L(ax, az), L(bx, bz), M(bx, bz), M(ax, az), n, open);
            Quad(stuff, M(ax, az), M(bx, bz), T(bx, bz), T(ax, az), n + Vector3.Up);
        }
        Quad(stuff, T(-1, 1), T(1, 1), T(1, -1), T(-1, -1), Vector3.Up);
    }

    /// <summary>Turns a line of radius and height round the upright. Edges sharper than 40 degrees stay sharp.</summary>
    internal void Turn(Stuff stuff, Vector3 at, ReadOnlySpan<Vector2> line, int sides = 24, float from = 0, float to = Tau, Band? band = null, Func<float, float, float>? open = null, float tall = 0)
    {
        int n = line.Length;
        var slope = new Vector2[n - 1];
        for (int i = 0; i + 1 < n; i++)
        {
            var d = (line[i + 1] - line[i]).Normalized();
            slope[i] = new(d.Y, -d.X);
        }
        float v = 0;
        for (int i = 0; i + 1 < n; i++)
        {
            float step = line[i].DistanceTo(line[i + 1]);
            if (step < 1e-5f) continue;
            var low = i > 0 && slope[i].Dot(slope[i - 1]) > .77f ? (slope[i] + slope[i - 1]).Normalized() : slope[i];
            var high = i + 2 < n && slope[i].Dot(slope[i + 1]) > .77f ? (slope[i] + slope[i + 1]).Normalized() : slope[i];
            float wide = Max(line[i].X, line[i + 1].X), va = v, vb = v + step;
            if (band is { } g)
            {
                float all = tall > 0 ? tall : step;
                va = (g.Foot - 3 - (g.Foot - g.Top - 6) * Min(1, v / all)) / 2048;
                vb = (g.Foot - 3 - (g.Foot - g.Top - 6) * Min(1, (v + step) / all)) / 2048;
                wide = Max(1, Round(wide * (to - from) / g.Span * 8)) / 8 / (to - from);
            }
            else (va, vb) = (-va, -vb);
            for (int j = 0; j < sides; j++)
            {
                float a = from + (to - from) * j / sides, b = from + (to - from) * (j + 1) / sides;
                Vector3 On(float t, Vector2 p) => at + new Vector3(Sin(t) * p.X, p.Y, Cos(t) * p.X);
                Vector3 Out(float t, Vector2 q) => new(Sin(t) * q.X, q.Y, Cos(t) * q.X);
                Color Lit(float t, Vector2 p) => open is null ? Colors.White : new(1, 1, 1, open(t, p.Y));
                Vector3 p0 = On(a, line[i]), p1 = On(b, line[i]), p2 = On(b, line[i + 1]), p3 = On(a, line[i + 1]);
                Vector2 u0 = new(a * wide, va), u1 = new(b * wide, va), u2 = new(b * wide, vb), u3 = new(a * wide, vb);
                Tri(stuff, p0, p1, p2, Out(a, low), Out(b, low), Out(b, high), u0, u1, u2, Lit(a, line[i]), Lit(b, line[i]), Lit(b, line[i + 1]));
                Tri(stuff, p0, p2, p3, Out(a, low), Out(b, high), Out(a, high), u0, u2, u3, Lit(a, line[i]), Lit(b, line[i + 1]), Lit(a, line[i + 1]));
            }
            v += step;
        }
    }

    /// <summary>A ball, or an egg.</summary>
    internal void Ball(Stuff stuff, Vector3 at, float radius, float high = 0, int sides = 12, Band? band = null)
    {
        high = high == 0 ? radius : high;
        int n = Math.Max(4, sides / 2);
        Span<Vector2> line = stackalloc Vector2[n + 1];
        for (int i = 0; i <= n; i++) line[i] = new(Max(1e-4f, Sin(PI * i / n)) * radius, -Cos(PI * i / n) * high);
        Turn(stuff, at, line, sides, band: band, tall: PI * high);
    }

    /// <summary>A round bar along a line of points.</summary>
    internal void Tube(Stuff stuff, IReadOnlyList<Vector3> path, float radius, int sides = 8, float end = 0, Band? band = null)
    {
        end = end == 0 ? radius : end;
        var away = Vector3.Up;
        float v = 0;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            var way = (path[i + 1] - path[i]).Normalized();
            var before = i > 0 ? ((path[i] - path[i - 1]).Normalized() + way).Normalized() : way;
            var after = i + 2 < path.Count ? ((path[i + 2] - path[i + 1]).Normalized() + way).Normalized() : way;
            if (Abs(before.Dot(away)) > .95f) away = Abs(way.Y) > .9f ? Vector3.Right : Vector3.Up;
            float r0 = Mathf.Lerp(radius, end, (float)i / (path.Count - 1)), r1 = Mathf.Lerp(radius, end, (i + 1f) / (path.Count - 1)), step = path[i].DistanceTo(path[i + 1]);
            (Vector3 X, Vector3 Y) Frame(Vector3 z)
            {
                var y = away.Slide(z).Normalized();
                return (y.Cross(z), y);
            }
            var (x0, y0) = Frame(before);
            var (x1, y1) = Frame(after);
            for (int j = 0; j < sides; j++)
            {
                float a = Tau * j / sides, b = Tau * (j + 1) / sides;
                Vector3 na = x0 * Sin(a) + y0 * Cos(a), nb = x0 * Sin(b) + y0 * Cos(b), nc = x1 * Sin(b) + y1 * Cos(b), nd = x1 * Sin(a) + y1 * Cos(a);
                Vector2 U(float t, float w) => band is { } g ? new(w / g.Span, (g.Top + 4 + (g.Foot - g.Top - 8) * t / Tau) / 2048) : new(t * radius, w);
                Vector3 p0 = path[i] + na * r0, p1 = path[i] + nb * r0, p2 = path[i + 1] + nc * r1, p3 = path[i + 1] + nd * r1;
                Tri(stuff, p0, p1, p2, na, nb, nc, U(a, v), U(b, v), U(b, v + step), Colors.White, Colors.White, Colors.White);
                Tri(stuff, p0, p2, p3, na, nc, nd, U(a, v), U(b, v + step), U(a, v + step), Colors.White, Colors.White, Colors.White);
            }
            v += step;
        }
    }

    /// <summary>A straight beam between two points, upright in its height.</summary>
    internal void Beam(Stuff stuff, Vector3 a, Vector3 b, float wide, float high, Band? band = null)
    {
        var way = (b - a).Normalized();
        var x = Abs(way.Y) > .98f ? Vector3.Right : way.Cross(Vector3.Up).Normalized();
        var y = x.Cross(way).Normalized();
        In(new(new Basis(x, y, x.Cross(y)), (a + b) / 2), () => Box(stuff, Vector3.Zero, new(wide, high, a.DistanceTo(b)), band: band));
    }

    /// <summary>A flat floor or lid with any outline.</summary>
    internal void Sheet(Stuff stuff, ReadOnlySpan<Vector2> outline, float y, bool up = true, float open = 1)
    {
        var points = outline.ToArray();
        var index = Geometry2D.TriangulatePolygon(points);
        var n = up ? Vector3.Up : Vector3.Down;
        var tint = new Color(1, 1, 1, open);
        for (int i = 0; i < index.Length; i += 3)
        {
            Vector3 P(int k) => new(points[index[k]].X, y, points[index[k]].Y);
            Vector2 U(int k) => new((Place * P(k)).X, (Place * P(k)).Z);
            Tri(stuff, P(i), P(i + 1), P(i + 2), n, n, n, U(i), U(i + 1), U(i + 2), tint, tint, tint);
        }
    }

    /// <summary>Walls round an outline.</summary>
    internal void Walls(Stuff stuff, ReadOnlySpan<Vector2> outline, float low, float high, float foot = .6f, Band? band = null, float lean = 0)
    {
        var middle = Vector2.Zero;
        foreach (var p in outline) middle += p / outline.Length;
        float turn = 0;
        for (int i = 0; i < outline.Length; i++) turn += outline[i].Cross(outline[(i + 1) % outline.Length]);
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length], d = (b - a).Normalized(), n = turn > 0 ? new(d.Y, -d.X) : new(-d.Y, d.X);
            Vector2 a1 = a + (middle - a) * lean, b1 = b + (middle - b) * lean;
            Quad(stuff, new(a.X, low, a.Y), new(b.X, low, b.Y), new(b1.X, high, b1.Y), new(a1.X, high, a1.Y), new(n.X, 0, n.Y), foot, band);
        }
    }

    /// <summary>Makes a thing once, to be put in many places: its meshes, one a material and reach. It is not solid.</summary>
    internal List<(Mesh Mesh, int Reach)> Once(Action build)
    {
        var (piles, solid, place) = (_piles, Solid, Place);
        (_piles, Solid, Place) = ([], false, Transform3D.Identity);
        build();
        var merged = new Dictionary<(Stuff, int), Pile>();
        foreach (var ((stuff, _, _, reach), pile) in _piles)
        {
            if (!merged.TryGetValue((stuff, reach), out var into)) { merged[(stuff, reach)] = pile; continue; }
            int n = into.Points.Count;
            into.Points.AddRange(pile.Points);
            into.Normals.AddRange(pile.Normals);
            into.At.AddRange(pile.At);
            into.Tints.AddRange(pile.Tints);
            foreach (int i in pile.Index) into.Index.Add(i + n);
        }
        var made = new List<(Mesh, int)>();
        foreach (var ((stuff, reach), pile) in merged) made.Add((Make(stuff, pile), reach));
        (_piles, Solid, Place) = (piles, solid, place);
        return made;
    }

    /// <summary>Puts a thing made once in many places, by block of ground. From is how near it is no longer drawn, where a finer one takes over.</summary>
    internal void Many(List<(Mesh Mesh, int Reach)> thing, IEnumerable<Transform3D> places, int reach = 0, bool shadow = true, int from = 0)
    {
        var blocks = new Dictionary<(int, int), List<Transform3D>>();
        foreach (var p in places)
        {
            var key = (Mathf.FloorToInt(p.Origin.X / Block), Mathf.FloorToInt(p.Origin.Z / Block));
            if (!blocks.TryGetValue(key, out var list)) blocks[key] = list = [];
            list.Add(p);
        }
        foreach (var list in blocks.Values)
            foreach (var (mesh, own) in thing)
            {
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = list.Count };
                for (int i = 0; i < list.Count; i++) many.SetInstanceTransform(i, list[i]);
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = "Many" + root.GetChildCount(), Multimesh = many, VisibilityRangeEnd = own > 0 ? own : reach, VisibilityRangeEndMargin = own > 0 || reach > 0 ? 2 : 0, VisibilityRangeBegin = from, VisibilityRangeBeginMargin = from > 0 ? 2 : 0,
                    CastShadow = shadow && own is 0 or > 40 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
            }
    }

    private ArrayMesh Make(Stuff stuff, Pile pile)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pile.Points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = pile.Normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = pile.At.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = pile.Tints.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = pile.Index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, finish(stuff));
        return mesh;
    }

    /// <summary>Hands everything over to the engine.</summary>
    internal void Finish()
    {
        foreach (var ((stuff, x, z, reach), pile) in _piles)
            root.AddChild(new MeshInstance3D
            {
                Name = $"{stuff}{x}_{z}_{reach}", Mesh = Make(stuff, pile), VisibilityRangeEnd = reach, VisibilityRangeEndMargin = reach > 0 ? 2 : 0,
                CastShadow = reach is 0 or > 40 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        foreach (var ((x, z), faces) in _solid)
        {
            var body = new StaticBody3D { Name = $"Solid{x}_{z}", CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = true } });
            root.AddChild(body);
            foreach (var v in faces) Hard.Add(new(v.X, v.Y, v.Z));
        }
        _piles.Clear();
        _solid.Clear();
    }
}
