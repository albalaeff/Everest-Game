using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

/// <summary>Surfaces, in the order house.gdshader reads them. A given surface is chosen by the
/// placed piece, not by its shape.</summary>
internal enum Skin
{
    Plaster, Brick, Facing, Concrete, Ceramic, Stone, Roof, Sheet, Timber, Lattice, Carved, Glass, Enamel, Cloth,
    Leaf, Roller, Room, Lamp, Window, Floor, Board, Blade, Lime, Notice, Weathered, Bark, TreeLeaf, Given = 30, Shell = 31
}

/// <summary>Where part of a shape takes its colour: the piece's two tints, or a fixed one in the shader's table.</summary>
internal enum Dye { First, Second, White, Iron, Cement, Wood, Steel, Rust, Clay, Green, Pink, Dark, Brass, Blue, Cream, Red }

/// <summary>A stretch of one axis. Each end is a fraction of the placed size plus metres which never stretch,
/// so one window shape fits every opening with the same bars.</summary>
internal readonly record struct Span(float A, float Low, float B, float High)
{
    internal static Span Full(float inset = 0) => new(-.5f, inset, .5f, -inset);
    internal static Span At(float anchor, float low, float high) => new(anchor, low, anchor, high);
    internal static Span Of(float low, float high) => new(0, low, 0, high);
    internal static Span Between(float a, float b, float gap = 0) => new(a, gap, b, -gap);
}

/// <summary>Hand-modelled geometry in unit space with metre offsets, for one MultiMesh.</summary>
internal sealed class Shape(float width = 1, float height = 1, float depth = 1)
{
    [Flags]
    internal enum Faces { Front = 1, Back = 2, Right = 4, Left = 8, Top = 16, Bottom = 32, Open = 29, All = 63 }

    internal readonly record struct Point(Vector3 Anchor, Vector3 Offset)
    {
        internal static Point Metres(float x, float y, float z) => new(Vector3.Zero, new(x, y, z));
    }

    // The usual size, only to work out the normals of sloping faces.
    private readonly Vector3 _usual = new(width, height, depth);
    private readonly List<Vector3> _anchors = [], _normals = [];
    private readonly List<Vector2> _panes = [], _kinds = [];
    private readonly List<float> _offsets = [];
    private readonly List<int> _index = [], _afar = [];
    internal Skin Skin = Skin.Enamel;
    internal Dye Dye = Dye.First;
    internal float Shade = 1;
    /// <summary>Which of the two models the next pieces belong to: the one in front of you, the one down the street, or both.</summary>
    internal bool Close = true, Far = true;
    /// <summary>Whether the far model leaves out enough to be worth a batch of its own.</summary>
    internal bool Halved => _afar.Count * 5 < _index.Count * 4;
    internal int Triangles => _index.Count / 3;

    internal Shape Use(Skin skin, Dye dye, float shade = 1)
    {
        (Skin, Dye, Shade) = (skin, dye, shade);
        return this;
    }

    /// <summary>Pieces too small to see across a street.</summary>
    internal Shape Small(bool small = true)
    {
        Far = !small;
        return this;
    }

    private Vector3 Real(Point p) => p.Anchor * _usual + p.Offset;

    private int Vertex(Point p, Vector3 normal, Vector2 pane)
    {
        _anchors.Add(p.Anchor);
        _normals.Add(normal);
        _panes.Add(pane);
        _kinds.Add(new((int)Skin + 32 * (int)Dye, Shade));
        _offsets.AddRange([p.Offset.X, p.Offset.Y, p.Offset.Z]);
        return _anchors.Count - 1;
    }

    // Corners run anticlockwise seen from the lit side. Godot's front faces are clockwise.
    private void Face(int a, int b, int c)
    {
        if (Close) _index.AddRange([a, c, b]);
        if (Far) _afar.AddRange([a, c, b]);
    }

    /// <param name="both">Seen from behind as well.</param>
    /// <param name="free">How far the wind moves the edge from a to b of a cloth. The edge from c to d is held.</param>
    internal void Quad(Point a, Point b, Point c, Point d, bool both = false, Vector3? normal = null, float free = 1)
    {
        Vector3 A = Real(a), B = Real(b), C = Real(c), D = Real(d);
        var n = normal ?? (C - A).Cross(D - B).Normalized();
        int i = Vertex(a, n, new(0, free));
        Vertex(b, n, new(1, free));
        Vertex(c, n, new(1, 0));
        Vertex(d, n, new(0, 0));
        Face(i, i + 1, i + 2);
        Face(i, i + 2, i + 3);
        // The back of a cloth goes where its front goes.
        if (both) Quad(b, a, d, c, false, -n, Skin == Skin.Cloth ? -free : free);
    }

    // A rounded shoulder, shallow fold and a recurved tip. The underside shares
    // the upper side's veins and wind weights. Use one wide kite across the block.
    internal void Blade(Vector3 at, Vector3 tip, Vector3 across, bool narrow)
    {
        var normal = (tip * _usual).Cross(across * _usual).Normalized();
        var sag = Vector3.Down * (tip * _usual).Length() * (narrow ? .19f : .14f) / _usual;
        var fold = normal * (across * _usual).Length() * .24f / _usual;
        var sideNormal = (across * _usual).Normalized();
        for (int face = -1; face <= 1; face += 2)
        {
            int V(float t, float side)
            {
                var pt = at + tip * t + across * side + sag * t * t - fold * Abs(side);
                var n = (normal + sideNormal * (.38f * side)).Normalized() * face;
                return Vertex(new Point(pt, Vector3.Zero), n, new(.5f + .5f * side, t));
            }
            int root = V(0, 0), end = V(1, 0);
            for (int j = -1; j <= 1; j += 2)
            {
                int mid = V(.49f, j);
                if (j == face) Face(root, end, mid); else Face(root, mid, end);
                if (!Close) continue;
                int a = V(.17f, j * (narrow ? .54f : .72f));
                int b = V(.78f, j * (narrow ? .52f : .81f));
                if (j == face) { Face(root, mid, a); Face(mid, end, b); }
                else { Face(root, a, mid); Face(mid, b, end); }
            }
        }
    }

    internal void Triangle(Point a, Point b, Point c, float free = 1)
    {
        var n = (Real(b) - Real(a)).Cross(Real(c) - Real(a)).Normalized();
        int i = Vertex(a, n, new(0, free));
        Vertex(b, n, new(1, free));
        Vertex(c, n, new(.5f, 0));
        Face(i, i + 1, i + 2);
    }

    internal Shape Box(Span x, Span y, Span z, Faces sides = Faces.All)
    {
        Point P(int i, int j, int k) => new(
            new(i == 0 ? x.A : x.B, j == 0 ? y.A : y.B, k == 0 ? z.A : z.B),
            new(i == 0 ? x.Low : x.High, j == 0 ? y.Low : y.High, k == 0 ? z.Low : z.High));
        if (sides.HasFlag(Faces.Front)) Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), false, Vector3.Back);
        if (sides.HasFlag(Faces.Back)) Quad(P(1, 0, 0), P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), false, Vector3.Forward);
        if (sides.HasFlag(Faces.Right)) Quad(P(1, 0, 1), P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), false, Vector3.Right);
        if (sides.HasFlag(Faces.Left)) Quad(P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), false, Vector3.Left);
        if (sides.HasFlag(Faces.Top)) Quad(P(0, 1, 1), P(1, 1, 1), P(1, 1, 0), P(0, 1, 0), false, Vector3.Up);
        if (sides.HasFlag(Faces.Bottom)) Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), false, Vector3.Down);
        return this;
    }

    /// <summary>A bar whose narrow sides are lost down the street: only its front and back are kept there.</summary>
    internal Shape Bar(Span x, Span y, Span z, Faces sides)
    {
        var (close, far) = (Close, Far);
        Far = false;
        Box(x, y, z, sides);
        (Close, Far) = (false, far);
        if (far) Box(x, y, z, Faces.Front | Faces.Back);
        (Close, Far) = (close, far);
        return this;
    }

    /// <summary>A bar between two points, square in section.</summary>
    internal void Rod(Point a, Point b, float w, float h = 0, bool ends = false)
    {
        if (h == 0) h = w;
        var axis = (Real(b) - Real(a)).Normalized();
        var across = (Abs(axis.Y) > .97f ? Vector3.Back : Vector3.Up).Cross(axis).Normalized();
        var up = axis.Cross(across);
        Point P(Point end, float x, float y) => end with { Offset = end.Offset + across * (x * w / 2) + up * (y * h / 2) };
        Quad(P(a, -1, 1), P(a, 1, 1), P(b, 1, 1), P(b, -1, 1));
        Quad(P(a, 1, -1), P(a, -1, -1), P(b, -1, -1), P(b, 1, -1));
        Quad(P(a, 1, 1), P(a, 1, -1), P(b, 1, -1), P(b, 1, 1));
        Quad(P(a, -1, -1), P(a, -1, 1), P(b, -1, 1), P(b, -1, -1));
        if (!ends) return;
        Quad(P(b, -1, 1), P(b, 1, 1), P(b, 1, -1), P(b, -1, -1));
        Quad(P(a, 1, 1), P(a, -1, 1), P(a, -1, -1), P(a, 1, -1));
    }

    /// <summary>Hanging cloth, seen from both sides and lit as one smooth surface. Its points go from left to right, row over row from its foot.</summary>
    internal void Drape(int across, int up, Func<float, float, Point> at)
    {
        foreach (int side in new[] { 1, -1 })
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= across; i++)
                {
                    float x = (float)i / across, y = (float)j / up, dx = .5f / across, dy = .5f / up;
                    var n = (Real(at(x + dx, y)) - Real(at(x - dx, y))).Cross(Real(at(x, y + dy)) - Real(at(x, y - dy))).Normalized();
                    int k = Vertex(at(x, y), n * side, new(x, 1 - y));
                    if (i == 0 || j == 0) continue;
                    int left = k - 1, under = k - across - 1;
                    if (side > 0) { Face(under - 1, under, k); Face(under - 1, k, left); }
                    else { Face(under, under - 1, left); Face(under, left, k); }
                }
    }

    /// <summary>A section run along x, listed as (out, up) from its foot to its top. The ends are closed.</summary>
    internal void Moulding(Span x, float anchor, params ReadOnlySpan<(float Z, float Y)> section)
    {
        Point P(int side, float z, float y) => new(new(side == 0 ? x.A : x.B, anchor, 0), new(side == 0 ? x.Low : x.High, y, z));
        for (int i = 1; i < section.Length; i++)
        {
            var (z0, y0) = section[i - 1];
            var (z1, y1) = section[i];
            Quad(P(0, z0, y0), P(1, z0, y0), P(1, z1, y1), P(0, z1, y1));
            foreach (int end in new[] { 0, 1 })
            {
                Point back0 = P(end, 0, y0), back1 = P(end, 0, y1), a = P(end, z0, y0), b = P(end, z1, y1);
                if (end == 1) Quad(a, back0, back1, b, false, Vector3.Right);
                else Quad(back0, a, b, back1, false, Vector3.Left);
            }
        }
    }

    /// <summary>A turned form. Rings are (radius, anchor, height). Stretched forms scale with the piece.</summary>
    internal void Turn(Vector3 anchor, Vector3 offset, int sides, bool stretch, params ReadOnlySpan<(float Radius, float Anchor, float Height)> rings)
    {
        for (int r = 0; r < rings.Length; r++)
        {
            var (radius, fraction, height) = rings[r];
            var before = rings[Math.Max(0, r - 1)];
            var after = rings[Math.Min(rings.Length - 1, r + 1)];
            float High((float Radius, float Anchor, float Height) ring) => ring.Anchor * _usual.Y + ring.Height;
            float spread = stretch ? _usual.X : 1;
            var slope = new Vector2(High(after) - High(before), (before.Radius - after.Radius) * spread);
            slope = slope.LengthSquared() < 1e-8f ? new(0, 1) : slope.Normalized();
            for (int i = 0; i <= sides; i++)
            {
                float a = Tau * i / sides;
                var way = new Vector3(Sin(a), 0, Cos(a));
                var ring = way * radius;
                var p = new Point(anchor + Vector3.Up * fraction + (stretch ? ring : Vector3.Zero),
                    offset + Vector3.Up * height + (stretch ? Vector3.Zero : ring));
                int k = Vertex(p, way * slope.X + Vector3.Up * slope.Y, new((float)i / sides, 1 - (float)r / (rings.Length - 1)));
                if (r == 0 || i == 0) continue;
                Face(k - sides - 2, k - sides - 1, k);
                Face(k - sides - 2, k, k - 1);
            }
        }
    }

    /// <summary>Loose leaves or petals inside an ellipsoid, thicker towards its skin.</summary>
    internal void Foliage(Random random, Vector3 centre, Vector3 reach, int count, float leaf, bool stretch = false)
    {
        float R() => random.NextSingle() * 2 - 1;
        for (int i = 0; i < count; i++)
        {
            // From afar a third of the leaves, each larger, make the same mass.
            bool small = i % 3 != 0;
            var way = new Vector3(R(), R(), R()).Normalized();
            var at = centre + way * reach * (.55f + .5f * random.NextSingle());
            var tip = (way + new Vector3(R(), R() - .4f, R()) * .8f).Normalized() * leaf * (.7f + .5f * random.NextSingle());
            var across = tip.Cross(new Vector3(R(), 1, R())).Normalized() * tip.Length() * .42f;
            // Light a clump like one rounded mass, not as single leaves.
            var n = (way + Vector3.Up * .5f).Normalized();
            Point P(Vector3 p) => stretch ? new(p, Vector3.Zero) : new(Vector3.Zero, p);
            (Close, Far) = (true, false);
            Quad(P(at - tip), P(at + across), P(at + tip), P(at - across), true, n);
            (Close, Far) = (false, !small);
            if (!small) Quad(P(at - tip * 1.6f), P(at + across * 1.8f), P(at + tip * 1.6f), P(at - across * 1.8f), true, n);
        }
        (Close, Far) = (true, true);
    }

    /// <summary>The triangles of the near model as they are drawn, anticlockwise from the lit side.</summary>
    internal List<(Vector3[] Corners, Vector3[] Metres)> Outline()
    {
        var faces = new List<(Vector3[], Vector3[])>();
        for (int i = 0; i < _index.Count; i += 3)
        {
            int[] at = [_index[i], _index[i + 2], _index[i + 1]];
            faces.Add(([.. at.Select(v => _anchors[v])], [.. at.Select(v => new Vector3(_offsets[3 * v], _offsets[3 * v + 1], _offsets[3 * v + 2]))]));
        }
        return faces;
    }

    internal ArrayMesh Commit(bool afar = false)
    {
        // Keep only the vertices this model uses.
        var index = afar ? _afar : _index;
        var place = new int[_anchors.Count];
        Array.Fill(place, -1);
        var kept = new List<int>();
        var order = new int[index.Count];
        for (int i = 0; i < order.Length; i++)
        {
            int v = index[i];
            if (place[v] < 0) { place[v] = kept.Count; kept.Add(v); }
            order[i] = place[v];
        }
        T[] Take<T>(List<T> all) => [.. kept.Select(v => all[v])];
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Take(_anchors);
        arrays[(int)Mesh.ArrayType.Normal] = Take(_normals);
        arrays[(int)Mesh.ArrayType.TexUV] = Take(_panes);
        arrays[(int)Mesh.ArrayType.TexUV2] = Take(_kinds);
        arrays[(int)Mesh.ArrayType.Custom0] = kept.SelectMany(v => new[] { _offsets[3 * v], _offsets[3 * v + 1], _offsets[3 * v + 2] }).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = order;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null,
            (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        // The shader moves each vertex by its metres. Leave the culling box room for them.
        var box = new Aabb(_anchors[0], Vector3.Zero);
        foreach (var p in _anchors) box = box.Expand(p);
        for (int i = 0; i < _anchors.Count; i++)
            box = box.Expand(_anchors[i] + new Vector3(_offsets[3 * i], _offsets[3 * i + 1], _offsets[3 * i + 2]));
        mesh.CustomAabb = box;
        return mesh;
    }
}
