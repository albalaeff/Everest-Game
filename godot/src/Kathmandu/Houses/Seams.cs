using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu.Houses;

/// <summary>Finds surfaces that fight for the same pixels: two faces that look the same way, lie in one plane and overlap where you can
/// see them. The depth buffer can't tell which is in front, so they flicker as you move. Debug builds only (EVEREST_KTM_SEAMS).</summary>
internal sealed class Seams
{
    /// <summary>A flat convex face as it stands in the city, and what it belongs to. Faces with one look are painted alike, so they can't be seen to fight.</summary>
    internal readonly record struct Face(string Name, int Piece, int Look, Vector3[] Corners, Vector3 Normal)
    {
        internal Vector3 Low { get; init; }
        internal Vector3 High { get; init; }
    }

    private const float Cell = 6;
    // Slivers of one kind may add up to so many square metres over the whole city.
    private const float Passed = 1.5f;
    private readonly record struct Solid(int Piece, Transform3D Into, Vector3 Half);
    private readonly Dictionary<Vector3I, List<Face>> _faces = [];
    private readonly Dictionary<Vector3I, List<Solid>> _solids = [];
    private readonly Dictionary<(string, string), (int Count, float Area, float Gap, float Most, Vector3 Where, Vector3 Way, Vector2 Size)> _found = [];
    private readonly HashSet<Vector2I>? _wanted;
    private readonly Func<Vector3, float> _ground;

    /// <param name="near">Only what stands within so many metres of these places, or everything.</param>
    /// <param name="ground">The level under a point. What lies below it doesn't show.</param>
    internal Seams(IEnumerable<Vector3>? near, float reach, Func<Vector3, float> ground)
    {
        _ground = ground;
        if (near == null) return;
        _wanted = [];
        int r = Mathf.CeilToInt(reach / Cell);
        foreach (var p in near)
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                    if (x * x + z * z <= r * r) _wanted.Add(new(Mathf.FloorToInt(p.X / Cell) + x, Mathf.FloorToInt(p.Z / Cell) + z));
    }

    /// <summary>Set to remember which lines of code place each piece.</summary>
    internal static bool Watching { get; } = OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_SEAMS") != "";
    private static readonly Dictionary<(nint, int), string> Lines = [];
    private static readonly string[] Through = ["Maker", "Add", "Put", "Block", "Box"];

    /// <summary>The code that is placing a piece: where it was called from, and that code's caller for a shared helper.</summary>
    internal static string? Maker()
    {
        if (!Watching) return null;
        var trace = new StackTrace(1, false);
        string made = "";
        for (int i = 0, told = 0; i < trace.FrameCount && told < 2; i++)
        {
            var frame = trace.GetFrame(i)!;
            var method = frame.GetMethod()!;
            if (Array.IndexOf(Through, method.Name) >= 0) continue;
            var key = (method.MethodHandle.Value, frame.GetILOffset());
            if (!Lines.TryGetValue(key, out string? line))
            {
                int start = method.Name.LastIndexOf("g__", StringComparison.Ordinal);
                Lines.Add(key, line = $"{(start < 0 ? method.Name : method.Name[(start + 3)..^4])}:{new StackFrame(i + 1, true).GetFileLineNumber()}");
            }
            made += told++ == 0 ? line : "<" + line;
        }
        return made;
    }

    internal bool Wants(Vector3 p) => _wanted == null || _wanted.Contains(new(Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell)));

    private static IEnumerable<Vector3I> Cells(Vector3 low, Vector3 high)
    {
        Vector3I a = (Vector3I)(low / Cell).Floor(), b = (Vector3I)(high / Cell).Floor();
        for (int x = a.X; x <= b.X; x++)
            for (int y = a.Y; y <= b.Y; y++)
                for (int z = a.Z; z <= b.Z; z++) yield return new(x, y, z);
    }

    internal void Add(Face face)
    {
        Vector3 low = face.Corners[0], high = low;
        foreach (var p in face.Corners) (low, high) = (low.Min(p), high.Max(p));
        // Slivers cover less than a pixel.
        var size = high - low;
        if (size.X * size.Y + size.Y * size.Z + size.Z * size.X < .002f) return;
        face = face with { Low = low - Vector3.One * .005f, High = high + Vector3.One * .005f };
        foreach (var cell in Cells(low, high))
        {
            if (!_faces.TryGetValue(cell, out var list)) _faces.Add(cell, list = []);
            list.Add(face);
        }
    }

    /// <summary>A box that hides whatever is inside it.</summary>
    internal void Fill(int piece, Transform3D at)
    {
        var half = at.Basis.Scale / 2;
        var turn = at.Basis.Orthonormalized();
        var reach = turn.X.Abs() * half.X + turn.Y.Abs() * half.Y + turn.Z.Abs() * half.Z;
        foreach (var cell in Cells(at.Origin - reach, at.Origin + reach))
        {
            if (!_solids.TryGetValue(cell, out var list)) _solids.Add(cell, list = []);
            list.Add(new(piece, new Transform3D(turn, at.Origin).Inverse(), half));
        }
    }

    private static readonly Vector3[] Signs = [new(-1, -1, -1), new(1, -1, -1), new(1, 1, -1), new(-1, 1, -1), new(-1, -1, 1), new(1, -1, 1), new(1, 1, 1), new(-1, 1, 1)];
    private static readonly (int[] Corners, Vector3 Way)[] Sides =
        [([4, 5, 6, 7], Vector3.Back), ([1, 0, 3, 2], Vector3.Forward), ([5, 1, 2, 6], Vector3.Right), ([0, 4, 7, 3], Vector3.Left), ([7, 6, 2, 3], Vector3.Up), ([0, 1, 5, 4], Vector3.Down)];

    internal void Box(string name, int piece, int look, Transform3D at)
    {
        Fill(piece, at);
        if (!Wants(at.Origin)) return;
        foreach (var (corners, way) in Sides)
            Add(new(name, piece, look, [.. corners.Select(i => at * (Signs[i] / 2))], (at.Basis.Orthonormalized() * way).Normalized()));
    }

    /// <summary>Prints every kind of clash with the area it covers, and returns how many are big enough to notice.</summary>
    internal int Report(float gap, float minimumArea = Passed)
    {
        Parallel.ForEach(_faces, pair =>
        {
            var (cell, faces) = pair;
            var origin = (Vector3)cell * Cell;
            _solids.TryGetValue(cell, out var solids);
            foreach (var plane in faces.GroupBy(f => ((int)MathF.Round(f.Normal.X * 40 + .37f), (int)MathF.Round(f.Normal.Y * 40 + .37f), (int)MathF.Round(f.Normal.Z * 40 + .37f))))
            {
                var order = plane.Select(f => (Face: f, At: f.Normal.Dot(f.Corners[0] - origin))).OrderBy(f => f.At).ToArray();
                for (int i = 0; i < order.Length; i++)
                    for (int j = i + 1; j < order.Length && order[j].At - order[i].At <= gap; j++)
                        Compare(cell, origin, order[i].Face, order[j].Face, order[j].At - order[i].At, solids);
            }
        });
        foreach (var ((a, b), f) in _found.OrderByDescending(f => f.Value.Area).Take(200))
            GD.Print($"KTM SEAM {f.Area:F2} m2 in {f.Count}, up to {f.Size.X:F2} x {f.Size.Y:F2}, {f.Gap * 1000:F1} mm apart: {a} | {b} facing {f.Way.X:F1} {f.Way.Y:F1} {f.Way.Z:F1} at {f.Where.X:F2} {f.Where.Y:F2} {f.Where.Z:F2}");
        int clashes = _found.Count(f => f.Value.Area >= minimumArea);
        GD.Print($"KTM SEAMS COMPLETE faces={_faces.Values.Sum(f => f.Count)} failures={clashes}");
        return clashes;
    }

    private void Compare(Vector3I cell, Vector3 origin, Face a, Face b, float apart, List<Solid>? solids)
    {
        if (a.Piece == b.Piece || a.Low.X > b.High.X || a.Low.Y > b.High.Y || a.Low.Z > b.High.Z ||
            b.Low.X > a.High.X || b.Low.Y > a.High.Y || b.Low.Z > a.High.Z) return;
        if (a.Look == b.Look || a.Normal.Dot(b.Normal) < .9999f) return;
        var u = (Mathf.Abs(a.Normal.Y) > .9f ? Vector3.Right : Vector3.Up).Cross(a.Normal).Normalized();
        var v = a.Normal.Cross(u);
        Vector2 Flat(Vector3 p) => new(u.Dot(p - origin), v.Dot(p - origin));
        var shared = Clip([.. a.Corners.Select(Flat)], [.. b.Corners.Select(Flat)]);
        if (shared.Count < 3) return;
        float area = 0;
        Vector2 middle = Vector2.Zero, low = shared[0], high = low;
        for (int i = 0; i < shared.Count; i++)
        {
            area += shared[i].Cross(shared[(i + 1) % shared.Count]) / 2;
            middle += shared[i] / shared.Count;
            (low, high) = (low.Min(shared[i]), high.Max(shared[i]));
        }
        area = Mathf.Abs(area);
        if (area < .0004f) return;
        float height = a.Normal.Dot(b.Corners[0] - origin) + .004f;
        Vector3 Real(Vector2 p) => origin + u * p.X + v * p.Y + a.Normal * height;
        var where = Real(middle);
        // A clash that crosses into the next cell is counted in the one its middle is in.
        if ((Vector3I)(where / Cell).Floor() != cell || where.Y + (high.Y - low.Y) / 2 < _ground(where)) return;
        // Nobody looks up at what lies on the ground.
        if (a.Normal.Y < -.9f && where.Y < _ground(where) + .5f) return;
        bool seen = Open(where, solids);
        foreach (var p in shared) seen = seen || Open(Real(middle.Lerp(p, .8f)), solids);
        if (!seen) return;
        var key = string.CompareOrdinal(a.Name, b.Name) < 0 ? (a.Name, b.Name) : (b.Name, a.Name);
        lock (_found)
        {
            _found.TryGetValue(key, out var old);
            _found[key] = (old.Count + 1, old.Area + area, area > old.Most ? apart : old.Gap, Math.Max(area, old.Most), area > old.Most ? where : old.Where, area > old.Most ? a.Normal : old.Way, area > old.Most ? high - low : old.Size);
        }
    }

    private static bool Open(Vector3 p, List<Solid>? solids)
    {
        if (solids != null)
            foreach (var s in solids)
            {
                var q = (s.Into * p).Abs();
                if (q.X < s.Half.X && q.Y < s.Half.Y && q.Z < s.Half.Z) return false;
            }
        return true;
    }

    // The part two convex outlines share.
    private static List<Vector2> Clip(Vector2[] a, Vector2[] b)
    {
        float turn = 0;
        for (int i = 0; i < b.Length; i++) turn += b[i].Cross(b[(i + 1) % b.Length]);
        var shape = a.ToList();
        for (int i = 0; i < b.Length && shape.Count > 0; i++)
        {
            Vector2 p = b[i], along = b[(i + 1) % b.Length] - p;
            float Side(Vector2 q) => along.Cross(q - p) * MathF.Sign(turn);
            var next = new List<Vector2>();
            for (int k = 0; k < shape.Count; k++)
            {
                Vector2 q = shape[k], r = shape[(k + 1) % shape.Count];
                float s = Side(q), t = Side(r);
                if (s >= 0) next.Add(q);
                if (s > 0 && t < 0 || s < 0 && t > 0) next.Add(q.Lerp(r, s / (s - t)));
            }
            shape = next;
        }
        return shape;
    }
}
