using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Ropes;

namespace Everest.Core.Kit;

/// <summary>A point of an outline, in its own plane.</summary>
public readonly record struct Flat(double X, double Y);

/// <summary>
/// An outline drawn with lines, arcs and curves, and the holes cut in it: three.js's <c>Shape</c>
/// and <c>Path</c> as the rope's hardware draws its cast parts (#453), point for point, as
/// <see cref="Extrusion"/> casts it.
/// </summary>
public sealed class Outline
{
    private readonly List<Piece> _pieces = [];
    private Flat _current;

    /// <summary>The holes cut in it.</summary>
    public List<Outline> Holes { get; } = [];

    public Outline MoveTo(double x, double y)
    {
        _current = new Flat(x, y);
        return this;
    }

    public Outline LineTo(double x, double y)
    {
        _pieces.Add(new Line(_current, new Flat(x, y)));
        _current = new Flat(x, y);
        return this;
    }

    public Outline QuadraticCurveTo(double controlX, double controlY, double x, double y)
    {
        _pieces.Add(new Quadratic(_current, new Flat(controlX, controlY), new Flat(x, y)));
        _current = new Flat(x, y);
        return this;
    }

    /// <summary>An arc round (<paramref name="x"/>, <paramref name="y"/>) from one angle to
    /// another, a line to its start first if the outline has begun elsewhere.</summary>
    public Outline AbsArc(double x, double y, double radius, double start, double end, bool clockwise)
    {
        var arc = new Arc(x, y, radius, start, end, clockwise);
        if (_pieces.Count > 0)
        {
            var first = arc.Point(0);
            if (first != _current)
            {
                LineTo(first.X, first.Y);
            }
        }
        _pieces.Add(arc);
        _current = arc.Point(1);
        return this;
    }

    /// <summary>Its points, each curve in <paramref name="divisions"/> steps (an arc in twice as
    /// many, a line in one), none twice in a row: three.js's <c>getPoints</c>.</summary>
    public List<Flat> Points(int divisions)
    {
        var points = new List<Flat>();
        Flat? last = null;
        foreach (var piece in _pieces)
        {
            var resolution = piece switch
            {
                Arc => divisions * 2,
                Line => 1,
                _ => divisions,
            };
            for (var step = 0; step <= resolution; step += 1)
            {
                var point = piece.Point((double)step / resolution);
                if (last == point)
                {
                    continue;
                }
                points.Add(point);
                last = point;
            }
        }
        return points;
    }

    private abstract record Piece
    {
        public abstract Flat Point(double t);
    }

    private sealed record Line(Flat From, Flat To) : Piece
    {
        public override Flat Point(double t) =>
            t == 1 ? To : new Flat((To.X - From.X) * t + From.X, (To.Y - From.Y) * t + From.Y);
    }

    private sealed record Quadratic(Flat From, Flat Control, Flat To) : Piece
    {
        public override Flat Point(double t) => new(Bezier(t, From.X, Control.X, To.X), Bezier(t, From.Y, Control.Y, To.Y));

        private static double Bezier(double t, double p0, double p1, double p2)
        {
            var k = 1 - t;
            return k * k * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
        }
    }

    private sealed record Arc(double X, double Y, double Radius, double Start, double End, bool Clockwise) : Piece
    {
        public override Flat Point(double t)
        {
            const double twoPi = Math.PI * 2;
            var delta = End - Start;
            var same = Math.Abs(delta) < Extrusion.Epsilon;
            while (delta < 0)
            {
                delta += twoPi;
            }
            while (delta > twoPi)
            {
                delta -= twoPi;
            }
            if (delta < Extrusion.Epsilon)
            {
                delta = same ? 0 : twoPi;
            }
            if (Clockwise && !same)
            {
                delta = delta == twoPi ? -twoPi : delta - twoPi;
            }
            var angle = Start + t * delta;
            return new Flat(X + Radius * JsTrig.Cos(angle), Y + Radius * JsTrig.Sin(angle));
        }
    }
}

/// <summary>
/// An outline cast as thick as it's asked, its edges bevelled: three.js's <c>ExtrudeGeometry</c>
/// with one bevel segment, as the rope's hardware casts its frames and its cams (#453), then its
/// points welded where they meet (<c>mergeVertices</c>), point for point.
/// </summary>
public static class Extrusion
{
    /// <summary>JavaScript's <c>Number.EPSILON</c>.</summary>
    internal const double Epsilon = 2.220446049250313e-16;

    /// <summary><paramref name="outline"/> cast <paramref name="depth"/> deep from its plane, its
    /// edges bevelled: a triangle soup with each face's own normal.</summary>
    public static Geometry Extrude(Outline outline, double depth, double bevelThickness, double bevelSize, double bevelOffset, int bevelSegments, int curveSegments)
    {
        var placeholder = new List<double>();
        var vertices = outline.Points(curveSegments);
        var holes = outline.Holes.Select(hole => hole.Points(curveSegments)).ToList();
        if (!Clockwise(vertices))
        {
            vertices.Reverse();
            for (var h = 0; h < holes.Count; h += 1)
            {
                if (Clockwise(holes[h]))
                {
                    holes[h].Reverse();
                }
            }
        }
        MergeOverlapping(vertices);
        holes.ForEach(MergeOverlapping);
        var contour = vertices;
        var all = new List<Flat>(contour);
        foreach (var hole in holes)
        {
            all.AddRange(hole);
        }
        var vlen = all.Count;
        var contourMovements = Movements(contour);
        var holesMovements = holes.Select(Movements).ToList();
        var verticesMovements = new List<Flat>(contourMovements);
        foreach (var movements in holesMovements)
        {
            verticesMovements.AddRange(movements);
        }
        void V(double x, double y, double z) => placeholder.AddRange([x, y, z]);
        Flat Scaled(Flat point, Flat way, double size) => new(point.X + way.X * size, point.Y + way.Y * size);
        var contracted = new List<Flat>();
        var expanded = new List<List<Flat>>();
        for (var b = 0; b < bevelSegments; b += 1)
        {
            var t = (double)b / bevelSegments;
            var z = bevelThickness * JsTrig.Cos(t * Math.PI / 2);
            var bs = bevelSize * JsTrig.Sin(t * Math.PI / 2) + bevelOffset;
            for (var i = 0; i < contour.Count; i += 1)
            {
                var vert = Scaled(contour[i], contourMovements[i], bs);
                V(vert.X, vert.Y, -z);
                if (t == 0)
                {
                    contracted.Add(vert);
                }
            }
            for (var h = 0; h < holes.Count; h += 1)
            {
                var hole = holes[h];
                var made = new List<Flat>();
                for (var i = 0; i < hole.Count; i += 1)
                {
                    var vert = Scaled(hole[i], holesMovements[h][i], bs);
                    V(vert.X, vert.Y, -z);
                    if (t == 0)
                    {
                        made.Add(vert);
                    }
                }
                if (t == 0)
                {
                    expanded.Add(made);
                }
            }
        }
        var faces = bevelSegments == 0 ? Triangulate(contour, holes) : Triangulate(contracted, expanded);
        var middle = bevelSize + bevelOffset;
        const int steps = 1;
        for (var s = 0; s <= steps; s += 1)
        {
            for (var i = 0; i < vlen; i += 1)
            {
                var vert = Scaled(all[i], verticesMovements[i], middle);
                V(vert.X, vert.Y, s == 0 ? 0 : depth / steps * s);
            }
        }
        for (var b = bevelSegments - 1; b >= 0; b -= 1)
        {
            var t = (double)b / bevelSegments;
            var z = bevelThickness * JsTrig.Cos(t * Math.PI / 2);
            var bs = bevelSize * JsTrig.Sin(t * Math.PI / 2) + bevelOffset;
            for (var i = 0; i < contour.Count; i += 1)
            {
                var vert = Scaled(contour[i], contourMovements[i], bs);
                V(vert.X, vert.Y, depth + z);
            }
            for (var h = 0; h < holes.Count; h += 1)
            {
                for (var i = 0; i < holes[h].Count; i += 1)
                {
                    var vert = Scaled(holes[h][i], holesMovements[h][i], bs);
                    V(vert.X, vert.Y, depth + z);
                }
            }
        }
        var positions = new List<float>();
        void Add(int index)
        {
            positions.Add((float)placeholder[index * 3]);
            positions.Add((float)placeholder[index * 3 + 1]);
            positions.Add((float)placeholder[index * 3 + 2]);
        }
        // The lids, front and back.
        var back = vlen * (steps + bevelSegments * 2);
        foreach (var face in faces)
        {
            Add(face[2]);
            Add(face[1]);
            Add(face[0]);
        }
        foreach (var face in faces)
        {
            Add(face[0] + back);
            Add(face[1] + back);
            Add(face[2] + back);
        }
        // The sides, round the contour and each hole.
        void Walls(List<Flat> ring, int offset)
        {
            var i = ring.Count;
            while (--i >= 0)
            {
                var j = i;
                var k = i - 1 < 0 ? ring.Count - 1 : i - 1;
                for (var s = 0; s < steps + bevelSegments * 2; s += 1)
                {
                    var a = offset + j + vlen * s;
                    var bb = offset + k + vlen * s;
                    var c = offset + k + vlen * (s + 1);
                    var d = offset + j + vlen * (s + 1);
                    Add(a);
                    Add(bb);
                    Add(d);
                    Add(bb);
                    Add(c);
                    Add(d);
                }
            }
        }
        var layer = 0;
        Walls(contour, layer);
        layer += contour.Count;
        foreach (var hole in holes)
        {
            Walls(hole, layer);
            layer += hole.Count;
        }
        var data = positions.ToArray();
        return new Geometry()
            .Set(Geometry.Position, data, 3)
            .Set(Geometry.Normal, FaceNormals(data), 3);
    }

    /// <summary>Each triangle's own normal at its three corners, as three.js's
    /// <c>computeVertexNormals</c> works it out for a triangle soup.</summary>
    private static float[] FaceNormals(float[] positions)
    {
        var normals = new float[positions.Length];
        for (var i = 0; i < positions.Length; i += 9)
        {
            double ax = positions[i], ay = positions[i + 1], az = positions[i + 2];
            double bx = positions[i + 3], by = positions[i + 4], bz = positions[i + 5];
            double cx = positions[i + 6], cy = positions[i + 7], cz = positions[i + 8];
            var cb = new V3(cx - bx, cy - by, cz - bz).Cross(new V3(ax - bx, ay - by, az - bz));
            for (var corner = 0; corner < 3; corner += 1)
            {
                normals[i + corner * 3] = (float)cb.X;
                normals[i + corner * 3 + 1] = (float)cb.Y;
                normals[i + corner * 3 + 2] = (float)cb.Z;
            }
        }
        for (var i = 0; i < normals.Length; i += 3)
        {
            var unit = new V3(normals[i], normals[i + 1], normals[i + 2]).Normalized();
            normals[i] = (float)unit.X;
            normals[i + 1] = (float)unit.Y;
            normals[i + 2] = (float)unit.Z;
        }
        return normals;
    }

    /// <summary>The geometry with its points that are the same, to a tenth of a millimetre in
    /// every channel, made one, and indexed: three.js's <c>mergeVertices</c>.</summary>
    public static Geometry Welded(Geometry geometry, double tolerance = 1e-4)
    {
        tolerance = Math.Max(tolerance, Epsilon);
        var hashToIndex = new Dictionary<string, int>();
        var count = geometry.Index?.Length ?? geometry.Count;
        var sources = new List<int>();
        var indices = new List<int>();
        var half = tolerance * 0.5;
        var exponent = Math.Log10(1 / tolerance);
        var multiplier = Math.Pow(10, exponent);
        var additive = half * multiplier;
        var hash = new System.Text.StringBuilder();
        for (var i = 0; i < count; i += 1)
        {
            var index = geometry.Index?[i] ?? i;
            hash.Clear();
            foreach (var name in geometry.Names)
            {
                var channel = geometry[name];
                for (var k = 0; k < channel.Size; k += 1)
                {
                    // As JavaScript writes it: no "-0".
                    hash.Append((long)Math.Truncate(channel[index, k] * multiplier + additive)).Append(',');
                }
            }
            var key = hash.ToString();
            if (hashToIndex.TryGetValue(key, out var found))
            {
                indices.Add(found);
            }
            else
            {
                hashToIndex[key] = sources.Count;
                indices.Add(sources.Count);
                sources.Add(index);
            }
        }
        var welded = new Geometry();
        foreach (var name in geometry.Names)
        {
            var channel = geometry[name];
            var data = new float[sources.Count * channel.Size];
            for (var at = 0; at < sources.Count; at += 1)
            {
                Array.Copy(channel.Data, sources[at] * channel.Size, data, at * channel.Size, channel.Size);
            }
            welded.Set(name, data, channel.Size);
        }
        welded.Index = [.. indices];
        return welded;
    }

    private static bool Clockwise(List<Flat> points)
    {
        var n = points.Count;
        var a = 0.0;
        for (int p = n - 1, q = 0; q < n; p = q++)
        {
            a += points[p].X * points[q].Y - points[q].X * points[p].Y;
        }
        return a * 0.5 < 0;
    }

    private static void MergeOverlapping(List<Flat> points)
    {
        const double threshold = 1e-10;
        const double thresholdSquared = threshold * threshold;
        var previous = points[0];
        for (var i = 1; i <= points.Count; i += 1)
        {
            var currentIndex = i % points.Count;
            var current = points[currentIndex];
            var dx = current.X - previous.X;
            var dy = current.Y - previous.Y;
            var distance = dx * dx + dy * dy;
            var scale = Math.Max(Math.Max(Math.Abs(current.X), Math.Abs(current.Y)), Math.Max(Math.Abs(previous.X), Math.Abs(previous.Y)));
            if (distance <= thresholdSquared * scale * scale)
            {
                points.RemoveAt(currentIndex);
                i -= 1;
                continue;
            }
            previous = current;
        }
    }

    private static List<Flat> Movements(List<Flat> ring)
    {
        var movements = new List<Flat>(ring.Count);
        for (int i = 0, il = ring.Count, j = il - 1, k = i + 1; i < il; i++, j++, k++)
        {
            if (j == il)
            {
                j = 0;
            }
            if (k == il)
            {
                k = 0;
            }
            movements.Add(BevelWay(ring[i], ring[j], ring[k]));
        }
        return movements;
    }

    private static Flat BevelWay(Flat point, Flat previous, Flat next)
    {
        double transX, transY, shrink;
        var prevX = point.X - previous.X;
        var prevY = point.Y - previous.Y;
        var nextX = next.X - point.X;
        var nextY = next.Y - point.Y;
        var prevLengthSquared = prevX * prevX + prevY * prevY;
        var collinear = prevX * nextY - prevY * nextX;
        if (Math.Abs(collinear) > Epsilon)
        {
            var prevLength = Math.Sqrt(prevLengthSquared);
            var nextLength = Math.Sqrt(nextX * nextX + nextY * nextY);
            var prevShiftX = previous.X - prevY / prevLength;
            var prevShiftY = previous.Y + prevX / prevLength;
            var nextShiftX = next.X - nextY / nextLength;
            var nextShiftY = next.Y + nextX / nextLength;
            var sf = ((nextShiftX - prevShiftX) * nextY - (nextShiftY - prevShiftY) * nextX) / (prevX * nextY - prevY * nextX);
            transX = prevShiftX + prevX * sf - point.X;
            transY = prevShiftY + prevY * sf - point.Y;
            var transLengthSquared = transX * transX + transY * transY;
            if (transLengthSquared <= 2)
            {
                return new Flat(transX, transY);
            }
            shrink = Math.Sqrt(transLengthSquared / 2);
        }
        else
        {
            var same = false;
            if (prevX > Epsilon)
            {
                same = nextX > Epsilon;
            }
            else if (prevX < -Epsilon)
            {
                same = nextX < -Epsilon;
            }
            else
            {
                same = Math.Sign(prevY) == Math.Sign(nextY);
            }
            if (same)
            {
                transX = -prevY;
                transY = prevX;
                shrink = Math.Sqrt(prevLengthSquared);
            }
            else
            {
                transX = prevX;
                transY = prevY;
                shrink = Math.Sqrt(prevLengthSquared / 2);
            }
        }
        return new Flat(transX / shrink, transY / shrink);
    }

    /// <summary>An outline and its holes in triangles, as three.js's <c>triangulateShape</c>
    /// cuts them: indices into the outline's points, then each hole's.</summary>
    private static List<int[]> Triangulate(List<Flat> contour, List<List<Flat>> holes)
    {
        var data = new List<double>();
        var holeIndices = new List<int>();
        DropRepeatedEnd(contour);
        foreach (var point in contour)
        {
            data.AddRange([point.X, point.Y]);
        }
        var holeIndex = contour.Count;
        holes.ForEach(DropRepeatedEnd);
        foreach (var hole in holes)
        {
            holeIndices.Add(holeIndex);
            holeIndex += hole.Count;
            foreach (var point in hole)
            {
                data.AddRange([point.X, point.Y]);
            }
        }
        var triangles = Earcut.Triangulate([.. data], [.. holeIndices]);
        var faces = new List<int[]>();
        for (var i = 0; i < triangles.Count; i += 3)
        {
            faces.Add([triangles[i], triangles[i + 1], triangles[i + 2]]);
        }
        return faces;
    }

    private static void DropRepeatedEnd(List<Flat> points)
    {
        if (points.Count > 2 && points[^1] == points[0])
        {
            points.RemoveAt(points.Count - 1);
        }
    }
}
