using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>Where a piece goes in its solid: its place, its size each way, and how it's turned
/// (an <c>XYZ</c> Euler).</summary>
public sealed record Placing(V3? At = null, V3? Size = null, V3? Turn = null);

/// <summary>
/// A solid thing made of simple pieces, balls, tubes, boxes and rings, each with its own colour,
/// joined into one mesh: a crampon, a carabiner, the goggles' frame (today's <c>solid.ts</c>). The
/// pieces are made as three.js makes its spheres, boxes, cylinders and tori, point for point.
/// </summary>
public sealed class Solid
{
    private readonly List<Geometry> _pieces = [];

    /// <summary>A ball.</summary>
    public Solid Ball(int colour, Placing placing, int detail = 12) =>
        Add(Primitives.Sphere(1, detail, Math.Max((int)Math.Round(detail * 0.7, MidpointRounding.AwayFromZero), 4)), colour, placing);

    /// <summary>A box.</summary>
    public Solid Box(int colour, Placing placing) => Add(Primitives.Box(1, 1, 1), colour, placing);

    /// <summary>A tube standing on its end, a unit tall and a unit across, narrower at the top by
    /// <paramref name="taper"/>.</summary>
    public Solid Tube(int colour, Placing placing, double taper = 1, int sides = 10) =>
        Add(Primitives.Cylinder(0.5 * taper, 0.5, 1, sides), colour, placing);

    /// <summary>A ring lying flat, a unit across, its cord <paramref name="cord"/> thick, made of
    /// <paramref name="round"/> segments.</summary>
    public Solid Ring(int colour, Placing placing, double cord = 0.1, int round = 18)
    {
        var ring = Primitives.Torus(0.5, cord / 2, 6, round);
        ring.Apply(Affine.RotationX(Math.PI / 2));
        return Add(ring, colour, placing);
    }

    /// <summary>A limb of a down suit: a tube <paramref name="length"/> long down from its top,
    /// <paramref name="top"/> across there and <paramref name="bottom"/> at its foot (radii), swelling
    /// a little between and drawn in at <paramref name="baffles"/> seams, closed at both ends.</summary>
    public Solid Limb(int colour, double length, double top, double bottom, int baffles, Placing placing)
    {
        var profile = new List<(double X, double Y)> { (0, 0) };
        var steps = baffles * 6;
        for (var step = 0; step <= steps; step++)
        {
            var share = (double)step / steps;
            var seam = 1 - 0.09 * Math.Pow(Math.Abs(Math.Cos(Math.PI * baffles * share)), 10);
            var swell = 1 + 0.06 * Math.Sin(Math.PI * share);
            profile.Add(((top + (bottom - top) * share) * seam * swell, -length * share));
        }
        profile.Add((0, -length));
        // Turned about the vertical with its outline given top down: its faces look outwards.
        profile.Reverse();
        return Add(Primitives.Lathe(profile, 12), colour, placing);
    }

    /// <summary>A piece of any shape, made elsewhere: a tube along a curve, an outline cast flat
    /// (the rope's hardware, #453).</summary>
    public Solid Piece(Geometry geometry, int colour, Placing? placing = null) => Add(geometry, colour, placing ?? new Placing());

    /// <summary>Another solid's pieces, in their own colours, moved by <paramref name="place"/>: a
    /// thing made upright in its own frame, then stood and leant where it goes.</summary>
    public Solid Merged(Solid other, Affine place)
    {
        _pieces.Add(other.Build().Apply(place));
        return this;
    }

    /// <summary>The pieces as one mesh's geometry, each point with its piece's colour (<c>aColor</c>,
    /// linear).</summary>
    public Geometry Build() => Geometry.Merge(_pieces);

    private Solid Add(Geometry geometry, int colour, Placing placing)
    {
        var turn = placing.Turn ?? V3.Zero;
        var place = Affine.Compose(placing.At ?? V3.Zero, Quat.FromEuler(turn.X, turn.Y, turn.Z), placing.Size ?? V3.One);
        geometry.Remove(Geometry.Uv);
        geometry.Apply(place);
        var linear = Colours.Linear(colour);
        geometry.Set("aColor", Channel.Filled(geometry.Count, (float)linear.X, (float)linear.Y, (float)linear.Z));
        _pieces.Add(geometry);
        return this;
    }
}

/// <summary>three.js's own shapes, point for point: <c>SphereGeometry</c>, <c>BoxGeometry</c>,
/// <c>CylinderGeometry</c> and <c>TorusGeometry</c>, with their places, normals and texture places.</summary>
public static class Primitives
{
    public static Geometry Sphere(double radius, int widthSegments, int heightSegments)
    {
        widthSegments = Math.Max(3, widthSegments);
        heightSegments = Math.Max(2, heightSegments);
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        var grid = new List<int[]>();
        var index = 0;
        for (var iy = 0; iy <= heightSegments; iy++)
        {
            var row = new int[widthSegments + 1];
            var v = (double)iy / heightSegments;
            var theta = v * Math.PI;
            var y = radius * Math.Cos(theta);
            var ringRadius = Math.Sqrt(radius * radius - y * y);
            var uOffset = iy == 0 ? 0.5 / widthSegments : iy == heightSegments ? -0.5 / widthSegments : 0;
            for (var ix = 0; ix <= widthSegments; ix++)
            {
                var u = (double)ix / widthSegments;
                var phi = u * Math.PI * 2;
                var vertex = new V3(-ringRadius * Math.Cos(phi), y, ringRadius * Math.Sin(phi));
                Push(vertices, vertex);
                Push(normals, vertex.Normalized());
                uvs.Add((float)(u + uOffset));
                uvs.Add((float)(1 - v));
                row[ix] = index++;
            }
            grid.Add(row);
        }
        for (var iy = 0; iy < heightSegments; iy++)
        {
            for (var ix = 0; ix < widthSegments; ix++)
            {
                var a = grid[iy][ix + 1];
                var b = grid[iy][ix];
                var c = grid[iy + 1][ix];
                var d = grid[iy + 1][ix + 1];
                if (iy != 0)
                {
                    indices.AddRange([a, b, d]);
                }
                if (iy != heightSegments - 1)
                {
                    indices.AddRange([b, c, d]);
                }
            }
        }
        return Made(vertices, normals, uvs, indices);
    }

    public static Geometry Box(double width, double height, double depth)
    {
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        var numberOfVertices = 0;
        void Plane(int u, int v, int w, double udir, double vdir, double planeWidth, double planeHeight, double planeDepth)
        {
            for (var iy = 0; iy < 2; iy++)
            {
                var y = iy * planeHeight - planeHeight / 2;
                for (var ix = 0; ix < 2; ix++)
                {
                    var x = ix * planeWidth - planeWidth / 2;
                    var vector = new double[3];
                    vector[u] = x * udir;
                    vector[v] = y * vdir;
                    vector[w] = planeDepth / 2;
                    vertices.AddRange([(float)vector[0], (float)vector[1], (float)vector[2]]);
                    var normal = new double[3];
                    normal[w] = planeDepth > 0 ? 1 : -1;
                    normals.AddRange([(float)normal[0], (float)normal[1], (float)normal[2]]);
                    uvs.Add(ix);
                    uvs.Add(1 - iy);
                }
            }
            var a = numberOfVertices;
            var b = numberOfVertices + 2;
            var c = numberOfVertices + 3;
            var d = numberOfVertices + 1;
            indices.AddRange([a, b, d, b, c, d]);
            numberOfVertices += 4;
        }
        const int X = 0, Y = 1, Z = 2;
        Plane(Z, Y, X, -1, -1, depth, height, width);
        Plane(Z, Y, X, 1, -1, depth, height, -width);
        Plane(X, Z, Y, 1, 1, width, depth, height);
        Plane(X, Z, Y, 1, -1, width, depth, -height);
        Plane(X, Y, Z, 1, -1, width, height, depth);
        Plane(X, Y, Z, -1, -1, width, height, -depth);
        return Made(vertices, normals, uvs, indices);
    }

    public static Geometry Cylinder(double radiusTop, double radiusBottom, double height, int radialSegments, int heightSegments = 1)
    {
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        var index = 0;
        var halfHeight = height / 2;
        var rows = new List<int[]>();
        var slope = (radiusBottom - radiusTop) / height;
        for (var y = 0; y <= heightSegments; y++)
        {
            var row = new int[radialSegments + 1];
            var v = (double)y / heightSegments;
            var radius = v * (radiusBottom - radiusTop) + radiusTop;
            for (var x = 0; x <= radialSegments; x++)
            {
                var u = (double)x / radialSegments;
                var theta = u * Math.PI * 2;
                var sin = Math.Sin(theta);
                var cos = Math.Cos(theta);
                Push(vertices, new V3(radius * sin, -v * height + halfHeight, radius * cos));
                Push(normals, new V3(sin, slope, cos).Normalized());
                uvs.Add((float)u);
                uvs.Add((float)(1 - v));
                row[x] = index++;
            }
            rows.Add(row);
        }
        for (var x = 0; x < radialSegments; x++)
        {
            for (var y = 0; y < heightSegments; y++)
            {
                var a = rows[y][x];
                var b = rows[y + 1][x];
                var c = rows[y + 1][x + 1];
                var d = rows[y][x + 1];
                if (radiusTop > 0 || y != 0)
                {
                    indices.AddRange([a, b, d]);
                }
                if (radiusBottom > 0 || y != heightSegments - 1)
                {
                    indices.AddRange([b, c, d]);
                }
            }
        }
        void Cap(bool top)
        {
            var centreStart = index;
            var radius = top ? radiusTop : radiusBottom;
            var sign = top ? 1 : -1;
            for (var x = 1; x <= radialSegments; x++)
            {
                Push(vertices, new V3(0, halfHeight * sign, 0));
                Push(normals, new V3(0, sign, 0));
                uvs.AddRange([0.5f, 0.5f]);
                index++;
            }
            var centreEnd = index;
            for (var x = 0; x <= radialSegments; x++)
            {
                var u = (double)x / radialSegments;
                var theta = u * Math.PI * 2;
                var cos = Math.Cos(theta);
                var sin = Math.Sin(theta);
                Push(vertices, new V3(radius * sin, halfHeight * sign, radius * cos));
                Push(normals, new V3(0, sign, 0));
                uvs.Add((float)(cos * 0.5 + 0.5));
                uvs.Add((float)(sin * 0.5 * sign + 0.5));
                index++;
            }
            for (var x = 0; x < radialSegments; x++)
            {
                var c = centreStart + x;
                var i = centreEnd + x;
                if (top)
                {
                    indices.AddRange([i, i + 1, c]);
                }
                else
                {
                    indices.AddRange([i + 1, i, c]);
                }
            }
        }
        if (radiusTop > 0)
        {
            Cap(true);
        }
        if (radiusBottom > 0)
        {
            Cap(false);
        }
        return Made(vertices, normals, uvs, indices);
    }

    public static Geometry Torus(double radius, double tube, int radialSegments, int tubularSegments)
    {
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        for (var j = 0; j <= radialSegments; j++)
        {
            var v = (double)j / radialSegments * Math.PI * 2;
            for (var i = 0; i <= tubularSegments; i++)
            {
                var u = (double)i / tubularSegments * Math.PI * 2;
                var vertex = new V3((radius + tube * Math.Cos(v)) * Math.Cos(u), (radius + tube * Math.Cos(v)) * Math.Sin(u), tube * Math.Sin(v));
                Push(vertices, vertex);
                var centre = new V3(radius * Math.Cos(u), radius * Math.Sin(u), 0);
                Push(normals, (vertex - centre).Normalized());
                uvs.Add((float)i / tubularSegments);
                uvs.Add((float)j / radialSegments);
            }
        }
        for (var j = 1; j <= radialSegments; j++)
        {
            for (var i = 1; i <= tubularSegments; i++)
            {
                var a = (tubularSegments + 1) * j + i - 1;
                var b = (tubularSegments + 1) * (j - 1) + i - 1;
                var c = (tubularSegments + 1) * (j - 1) + i;
                var d = (tubularSegments + 1) * j + i;
                indices.AddRange([a, b, d, b, c, d]);
            }
        }
        return Made(vertices, normals, uvs, indices);
    }

    private static void Push(List<float> into, V3 value)
    {
        into.Add((float)value.X);
        into.Add((float)value.Y);
        into.Add((float)value.Z);
    }

    /// <summary>An outline turned about the vertical, <paramref name="segments"/> steps round:
    /// <c>LatheGeometry</c>, its normals averaged along the outline as three.js does.</summary>
    public static Geometry Lathe(IReadOnlyList<(double X, double Y)> points, int segments = 12)
    {
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        var initNormals = new List<double>();
        var inverseSegments = 1.0 / segments;
        var phiLength = Math.PI * 2;
        var (prevX, prevY) = (0.0, 0.0);
        var last = points.Count - 1;
        for (var j = 0; j <= last; j++)
        {
            if (j == last)
            {
                var prev = new V3(prevX, prevY, 0).Normalized();
                initNormals.AddRange([prev.X, prev.Y, prev.Z]);
                continue;
            }
            var dx = points[j + 1].X - points[j].X;
            var dy = points[j + 1].Y - points[j].Y;
            var (nx, ny) = (dy * 1.0, -dx);
            V3 normal;
            if (j == 0)
            {
                (prevX, prevY) = (nx, ny);
                normal = new V3(nx, ny, dy * 0.0).Normalized();
            }
            else
            {
                normal = new V3(nx + prevX, ny + prevY, dy * 0.0).Normalized();
                (prevX, prevY) = (nx, ny);
            }
            initNormals.AddRange([normal.X, normal.Y, normal.Z]);
        }
        for (var i = 0; i <= segments; i++)
        {
            var phi = 0 + i * inverseSegments * phiLength;
            var sin = Math.Sin(phi);
            var cos = Math.Cos(phi);
            for (var j = 0; j <= last; j++)
            {
                vertices.AddRange([(float)(points[j].X * sin), (float)points[j].Y, (float)(points[j].X * cos)]);
                uvs.AddRange([(float)((double)i / segments), (float)((double)j / last)]);
                normals.AddRange([(float)(initNormals[3 * j] * sin), (float)initNormals[3 * j + 1], (float)(initNormals[3 * j] * cos)]);
            }
        }
        for (var i = 0; i < segments; i++)
        {
            for (var j = 0; j < last; j++)
            {
                var a = j + i * points.Count;
                var b = a + points.Count;
                var c = a + points.Count + 1;
                var d = a + 1;
                indices.AddRange([a, b, d, c, d, b]);
            }
        }
        return Made(vertices, normals, uvs, indices);
    }

    private static Geometry Made(List<float> vertices, List<float> normals, List<float> uvs, List<int> indices)
    {
        var geometry = new Geometry()
            .Set(Geometry.Position, [.. vertices], 3)
            .Set(Geometry.Normal, [.. normals], 3)
            .Set(Geometry.Uv, [.. uvs], 2);
        geometry.Index = [.. indices];
        return geometry;
    }
}
