using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Everest.Core.Climbers;

/// <summary>What a surface is made of, for the light: a down suit's nylon, a softshell's cloth,
/// webbing, a helmet's plastic, steel, a lens, skin, a sole's rubber, a rope, a pack's cordura, a
/// glove's leather. The numbers are today's game's <c>aKind</c>.</summary>
public enum Kind
{
    Nylon,
    Softshell,
    Webbing,
    Plastic,
    Metal,
    Lens,
    Skin,
    Rubber,
    Rope,
    Cordura,
    Leather,
}

/// <summary>How a surface looks: its colour (sRGB, as <c>0xc8321f</c>) and what it's made of.</summary>
public readonly record struct Look(int Colour, Kind Kind);

/// <summary>A slab of space: the points within <see cref="Half"/> of the plane through
/// <see cref="At"/> square to <see cref="Normal"/>.</summary>
public readonly record struct Slab(V3 At, V3 Normal, double Half);

/// <summary>A down suit's quilting: seams <see cref="Pitch"/> apart along <see cref="Axis"/> (the
/// shape's own length, or up), pinched <see cref="Depth"/> in, the down puffing out between them.</summary>
public sealed record Quilt(double Pitch, double Depth, V3? Axis = null);

/// <summary>How a shape is set: turned, quilted, or cut out of its part rather than added to it.</summary>
public sealed record Setting(Quat? Turn = null, Quilt? Quilt = null, bool Carve = false)
{
    public static readonly Setting Plain = new();
}

/// <summary>The bones a shape moves with: one (an <c>int</c>), or several, each with its share
/// (<c>[(bone, share), ...]</c>).</summary>
[CollectionBuilder(typeof(Moves), nameof(Create))]
public readonly struct Moves : IEnumerable<(int Bone, double Share)>
{
    private readonly (int Bone, double Share)[]? _bones;

    private Moves((int Bone, double Share)[] bones) => _bones = bones;

    public IReadOnlyList<(int Bone, double Share)> Bones => _bones ?? [];

    public static Moves Create(ReadOnlySpan<(int Bone, double Share)> bones) => new(bones.ToArray());

    public static implicit operator Moves(int bone) => new([(bone, 1.0)]);

    public IEnumerator<(int Bone, double Share)> GetEnumerator() => Bones.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>A sculpt made into a mesh: its geometry, with each point's two nearest looks, their
/// colours (<c>aColor</c>, <c>aColor2</c>, linear) and stuffs (<c>aKind</c>, <c>aKind2</c>), how far the
/// point is to the second's side of where they meet (<c>aSide</c>, negative on the first's), how open
/// it is to the light round it (<c>aOcclusion</c>), and the bones it moves with (<c>skinIndex</c>,
/// <c>skinWeight</c>).</summary>
public sealed record Sculpted(Geometry Geometry, int Triangles);

/// <summary>One shape of a sculpt: where it is, its part and look, the bones it moves with, and its
/// distance from a point, negative inside.</summary>
internal abstract class Shape(int part, int look, (int Bone, double Share)[] bones, bool carve)
{
    /// <summary>How wide a quilting seam is pinched, in metres.</summary>
    private const double Seam = 0.006;
    public readonly double[] Min = new double[3];
    public readonly double[] Max = new double[3];
    private bool _quilted;
    private double _fx, _fy, _fz, _ax, _ay, _az, _pitch, _depth;

    public int Part { get; } = part;
    public int Look { get; } = look;
    public (int Bone, double Share)[] Bones { get; } = bones;
    public bool Carve { get; } = carve;

    public abstract double Distance(double x, double y, double z, Field field);

    /// <summary>Its quilting, seams along <paramref name="axis"/> from <paramref name="from"/>; its
    /// bounds grow by the down's puff.</summary>
    public Shape Quilted(Quilt? quilt, V3 from, V3 axis)
    {
        if (quilt is not null)
        {
            var (ax, ay, az) = quilt.Axis ?? axis;
            var length = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (length == 0)
            {
                length = 1;
            }
            _quilted = true;
            (_fx, _fy, _fz) = from;
            (_ax, _ay, _az) = (ax / length, ay / length, az / length);
            _pitch = quilt.Pitch;
            _depth = quilt.Depth;
            Grow(quilt.Depth);
        }
        return this;
    }

    /// <summary>Its bounds, as a box round <paramref name="centre"/> reaching
    /// <paramref name="reach"/> each way.</summary>
    protected void Bound(V3 centre, V3 reach)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Min[axis] = centre[axis] - reach[axis];
            Max[axis] = centre[axis] + reach[axis];
        }
    }

    protected void Grow(double by)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Min[axis] -= by;
            Max[axis] += by;
        }
    }

    /// <summary>A distance with the quilting's seams and puffs on it.</summary>
    protected double Seamed(double distance, double x, double y, double z)
    {
        if (!_quilted)
        {
            return distance;
        }
        var along = (x - _fx) * _ax + (y - _fy) * _ay + (z - _fz) * _az;
        var share = along / _pitch - Math.Floor(along / _pitch);
        var off = Math.Min(share, 1 - share) * _pitch / Seam;
        return distance + _depth * (Math.Exp(-off * off) - 0.45 * Math.Sin(Math.PI * share));
    }

    protected static double Hypot(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);

    protected static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

    /// <summary>JavaScript's <c>Math.sign</c>: no throw on NaN.</summary>
    protected static double Sign(double value) => value > 0 ? 1.0 : value < 0 ? -1.0 : value;
}

/// <summary>A turned shape's frame: the world's offsets from its centre, in its own axes.</summary>
internal sealed class Frame
{
    public readonly double Cx, Cy, Cz;
    public readonly double M0, M1, M2, M3, M4, M5, M6, M7, M8;

    public Frame(V3 centre, Quat? turn)
    {
        (Cx, Cy, Cz) = centre;
        var (x, y, z, w) = turn ?? Quat.Identity;
        // The inverse of the turn, as a matrix: rows are the shape's own axes in the world.
        M0 = 1 - 2 * (y * y + z * z);
        M1 = 2 * (x * y + z * w);
        M2 = 2 * (x * z - y * w);
        M3 = 2 * (x * y - z * w);
        M4 = 1 - 2 * (x * x + z * z);
        M5 = 2 * (y * z + x * w);
        M6 = 2 * (x * z + y * w);
        M7 = 2 * (y * z - x * w);
        M8 = 1 - 2 * (x * x + y * y);
    }

    /// <summary>How far a box of half-sizes <paramref name="half"/> in the shape's axes reaches
    /// along the world's.</summary>
    public V3 Reach(V3 half) => new(
        Math.Abs(M0) * half.X + Math.Abs(M3) * half.Y + Math.Abs(M6) * half.Z,
        Math.Abs(M1) * half.X + Math.Abs(M4) * half.Y + Math.Abs(M7) * half.Z,
        Math.Abs(M2) * half.X + Math.Abs(M5) * half.Y + Math.Abs(M8) * half.Z);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Local(double x, double y, double z, out double lx, out double ly, out double lz)
    {
        var dx = x - Cx;
        var dy = y - Cy;
        var dz = z - Cz;
        lx = M0 * dx + M1 * dy + M2 * dz;
        ly = M3 * dx + M4 * dy + M5 * dz;
        lz = M6 * dx + M7 * dy + M8 * dz;
    }
}

internal sealed class Ball : Shape
{
    private readonly V3 _at;
    private readonly double _radius;

    public Ball(int part, int look, (int, double)[] bones, bool carve, V3 at, double radius)
        : base(part, look, bones, carve)
    {
        _at = at;
        _radius = radius;
        Bound(at, new V3(radius, radius, radius));
    }

    public override double Distance(double x, double y, double z, Field field) =>
        Seamed(Hypot(x - _at.X, y - _at.Y, z - _at.Z) - _radius, x, y, z);
}

/// <summary>A tapered capsule: two balls and the cone that wraps them (Inigo Quilez's round cone).</summary>
internal sealed class Cone : Shape
{
    private readonly V3 _a;
    private readonly double _ra, _rb, _bx, _by, _bz, _l2, _rr, _a2, _il2;

    public Cone(int part, int look, (int, double)[] bones, bool carve, V3 a, V3 b, double ra, double rb)
        : base(part, look, bones, carve)
    {
        _a = a;
        _ra = ra;
        _rb = rb;
        _bx = b.X - a.X;
        _by = b.Y - a.Y;
        _bz = b.Z - a.Z;
        _l2 = _bx * _bx + _by * _by + _bz * _bz;
        _rr = ra - rb;
        _a2 = _l2 - _rr * _rr;
        _il2 = 1 / _l2;
        var big = Math.Max(ra, rb);
        for (var axis = 0; axis < 3; axis++)
        {
            Min[axis] = Math.Min(a[axis], b[axis]) - big;
            Max[axis] = Math.Max(a[axis], b[axis]) + big;
        }
    }

    public V3 Axis => new(_bx, _by, _bz);

    public override double Distance(double x, double y, double z, Field field)
    {
        var px = x - _a.X;
        var py = y - _a.Y;
        var pz = z - _a.Z;
        var along = px * _bx + py * _by + pz * _bz;
        var past = along - _l2;
        var qx = px * _l2 - _bx * along;
        var qy = py * _l2 - _by * along;
        var qz = pz * _l2 - _bz * along;
        var x2 = qx * qx + qy * qy + qz * qz;
        var y2 = along * along * _l2;
        var z2 = past * past * _l2;
        var k = Sign(_rr) * _rr * _rr * x2;
        double distance;
        if (Sign(past) * _a2 * z2 > k)
        {
            distance = Math.Sqrt(x2 + z2) * _il2 - _rb;
        }
        else if (Sign(along) * _a2 * y2 < k)
        {
            distance = Math.Sqrt(x2 + y2) * _il2 - _ra;
        }
        else
        {
            distance = (Math.Sqrt(x2 * _a2 * _il2) + along * _rr) * _il2 - _ra;
        }
        return Seamed(distance, x, y, z);
    }
}

/// <summary>An ellipsoid, turned (Inigo Quilez's close bound of its distance).</summary>
internal sealed class Ellipsoid : Shape
{
    private readonly Frame _frame;
    private readonly V3 _radii;

    public Ellipsoid(int part, int look, (int, double)[] bones, bool carve, V3 at, V3 radii, Quat? turn)
        : base(part, look, bones, carve)
    {
        _frame = new Frame(at, turn);
        _radii = radii;
        Bound(at, _frame.Reach(radii));
    }

    public override double Distance(double x, double y, double z, Field field)
    {
        _frame.Local(x, y, z, out var lx, out var ly, out var lz);
        var (rx, ry, rz) = _radii;
        var k0 = Hypot(lx / rx, ly / ry, lz / rz);
        var k1 = Hypot(lx / (rx * rx), ly / (ry * ry), lz / (rz * rz));
        var distance = k1 < 1e-9 ? -Math.Min(rx, Math.Min(ry, rz)) : k0 * (k0 - 1) / k1;
        return Seamed(distance, x, y, z);
    }
}

/// <summary>A box with rounded edges, turned.</summary>
internal sealed class Box : Shape
{
    private readonly Frame _frame;
    private readonly V3 _half;
    private readonly double _round;

    public Box(int part, int look, (int, double)[] bones, bool carve, V3 at, V3 half, double round, Quat? turn)
        : base(part, look, bones, carve)
    {
        _frame = new Frame(at, turn);
        _half = half;
        _round = round;
        Bound(at, _frame.Reach(half));
    }

    public override double Distance(double x, double y, double z, Field field)
    {
        _frame.Local(x, y, z, out var lx, out var ly, out var lz);
        var qx = Math.Abs(lx) - _half.X + _round;
        var qy = Math.Abs(ly) - _half.Y + _round;
        var qz = Math.Abs(lz) - _half.Z + _round;
        var outside = Hypot(Math.Max(qx, 0), Math.Max(qy, 0), Math.Max(qz, 0));
        var distance = outside + Math.Min(Math.Max(qx, Math.Max(qy, qz)), 0) - _round;
        return Seamed(distance, x, y, z);
    }
}

/// <summary>A ring, its axis the turn's up: a carabiner, a coil of rope, a cuff.</summary>
internal sealed class Ring : Shape
{
    private readonly Frame _frame;
    private readonly double _major, _minor;

    public Ring(int part, int look, (int, double)[] bones, bool carve, V3 at, double major, double minor, Quat? turn)
        : base(part, look, bones, carve)
    {
        _frame = new Frame(at, turn);
        _major = major;
        _minor = minor;
        var reach = major + minor;
        Bound(at, _frame.Reach(new V3(reach, minor, reach)));
    }

    public override double Distance(double x, double y, double z, Field field)
    {
        _frame.Local(x, y, z, out var lx, out var ly, out var lz);
        return Seamed(Hypot(Hypot(lx, lz) - _major, ly) - _minor, x, y, z);
    }
}

/// <summary>A band laid on another part: its surface raised by <c>thick</c> within the slabs,
/// falling away over <c>edge</c> at their sides, as a padded strap's or a hem's edge does. With no
/// thickness it is the part cut off at the slabs instead, its edge rounded <c>edge</c>: a helmet's
/// rim.</summary>
internal sealed class Band : Shape
{
    private readonly int _base;
    private readonly double _thick, _edge;
    private readonly Slab[] _slabs;

    public Band(int part, int look, (int, double)[] bones, bool carve, int baseIndex, double thick, Slab[] slabs, (double[] Min, double[] Max) bounds, double edge)
        : base(part, look, bones, carve)
    {
        _base = baseIndex;
        _thick = thick;
        _slabs = slabs;
        _edge = edge;
        for (var axis = 0; axis < 3; axis++)
        {
            Min[axis] = bounds.Min[axis] - thick;
            Max[axis] = bounds.Max[axis] + thick;
        }
    }

    public override double Distance(double x, double y, double z, Field field)
    {
        if (_thick <= 0)
        {
            var cut = field.Part(_base);
            foreach (var (at, normal, half) in _slabs)
            {
                var off = Math.Abs((x - at.X) * normal.X + (y - at.Y) * normal.Y + (z - at.Z) * normal.Z);
                cut = -Field.Blended(-cut, half - off, _edge);
            }
            return cut;
        }
        // Raised, not cut: a smooth rise a mesh follows without steps, however fine the band.
        var raised = 1.0;
        var beyond = 0.0;
        foreach (var (at, normal, half) in _slabs)
        {
            var off = Math.Abs((x - at.X) * normal.X + (y - at.Y) * normal.Y + (z - at.Z) * normal.Z);
            var share = Math.Min(Math.Max((half - off) / _edge + 0.5, 0), 1);
            raised *= share * share * (3 - 2 * share);
            beyond = Math.Max(beyond, off - half - _edge / 2);
        }
        // Beyond its sides, as far off as it is from them: the part under it is nearer.
        return field.Part(_base) - _thick * raised + Math.Max(beyond, 0);
    }
}

/// <summary>A cylinder from <c>a</c> to <c>b</c>, tapering from <c>ra</c> to <c>rb</c>, its ends flat
/// and its rims rounded <c>round</c>: a cuff, a gaiter's top, a collar.</summary>
internal sealed class Cylinder : Shape
{
    private readonly double _ux, _uy, _uz, _cx, _cy, _cz, _half, _ra, _rb, _round;

    public Cylinder(int part, int look, (int, double)[] bones, bool carve, V3 a, V3 b, double ra, double rb, double round)
        : base(part, look, bones, carve)
    {
        var length = Hypot(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        if (length == 0)
        {
            length = 1;
        }
        _ux = (b.X - a.X) / length;
        _uy = (b.Y - a.Y) / length;
        _uz = (b.Z - a.Z) / length;
        _cx = (a.X + b.X) / 2;
        _cy = (a.Y + b.Y) / 2;
        _cz = (a.Z + b.Z) / 2;
        _half = length / 2;
        _ra = ra;
        _rb = rb;
        _round = round;
        var big = Math.Max(ra, rb);
        for (var axis = 0; axis < 3; axis++)
        {
            Min[axis] = Math.Min(a[axis], b[axis]) - big;
            Max[axis] = Math.Max(a[axis], b[axis]) + big;
        }
    }

    public V3 Axis => new(_ux, _uy, _uz);

    public override double Distance(double x, double y, double z, Field field)
    {
        var px = x - _cx;
        var py = y - _cy;
        var pz = z - _cz;
        var along = px * _ux + py * _uy + pz * _uz;
        var radial = Hypot(px - along * _ux, py - along * _uy, pz - along * _uz);
        var share = Math.Min(Math.Max((along + _half) / (2 * _half), 0), 1);
        var across = radial - (_ra + (_rb - _ra) * share) + _round;
        var up = Math.Abs(along) - _half + _round;
        var distance = Math.Min(Math.Max(across, up), 0) + Hypot(Math.Max(across, 0), Math.Max(up, 0)) - _round;
        return Seamed(distance, x, y, z);
    }
}

/// <summary>A part of a sculpt: its shapes melt together within <see cref="Blend"/> metres of each
/// other.</summary>
internal sealed class PartOf(string name, double blend, bool hidden)
{
    public string Name { get; } = name;
    public double Blend { get; } = blend;
    public bool Hidden { get; } = hidden;
    public readonly double[] Min = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
    public readonly double[] Max = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
}

/// <summary>Two parts melted together round a point: fully at it, not at all <see cref="Reach"/>
/// from it.</summary>
internal readonly record struct Joint(int A, int B, V3 At, double Reach, double Blend);

/// <summary>The shapes of one part near a cell of space.</summary>
internal sealed class Near(int part)
{
    public int Part { get; } = part;
    public readonly List<int> ShapeList = [];
    public readonly List<int> CarveList = [];
    public int[] Shapes = [];
    public int[] Carves = [];
}

/// <summary>
/// The sculpt's distance at a point, quickly: space cut into cells, each with the shapes near
/// enough to it to matter. A distance is exact up to <c>margin</c>; further out, it is only known to
/// be further.
/// </summary>
internal sealed class Field
{
    private const double Cell = 0.06;
    private readonly IReadOnlyList<Shape> _shapes;
    private readonly IReadOnlyList<PartOf> _parts;
    private readonly IReadOnlyList<Joint> _joints;
    private readonly double _margin;
    private readonly double _ox, _oy, _oz;
    private readonly int _nx, _ny, _nz;
    private readonly Near[]?[] _cells;
    private readonly int[]?[] _cellJoints;
    private readonly int[] _partStamp;
    private readonly double[] _partValue;
    private readonly int[] _nearStamp;
    private readonly Near?[] _nearOf;
    private readonly List<double[]> _boxes = [];
    private int _stamp;
    private int _depth;
    private Near[]? _near;
    private int[]? _jointsHere;
    private double _x, _y, _z;

    public Field(IReadOnlyList<Shape> shapes, IReadOnlyList<PartOf> parts, IReadOnlyList<Joint> joints, double margin)
    {
        _shapes = shapes;
        _parts = parts;
        _joints = joints;
        _margin = margin;
        var min = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
        var max = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        foreach (var shape in shapes)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                min[axis] = Math.Min(min[axis], shape.Min[axis]);
                max[axis] = Math.Max(max[axis], shape.Max[axis]);
            }
        }
        var reach = margin + parts.Select(part => part.Blend).Prepend(0).Max();
        (_ox, _oy, _oz) = (min[0] - reach, min[1] - reach, min[2] - reach);
        int Count(int axis) => Math.Max((int)Math.Ceiling((max[axis] - min[axis] + 2 * reach) / Cell), 1);
        (_nx, _ny, _nz) = (Count(0), Count(1), Count(2));
        var cells = new List<Near>?[_nx * _ny * _nz];
        var cellJoints = new List<int>?[_nx * _ny * _nz];
        for (var index = 0; index < shapes.Count; index++)
        {
            var shape = shapes[index];
            Each(shape.Min, shape.Max, reach, cell =>
            {
                var list = cells[cell] ??= [];
                var near = list.Find(found => found.Part == shape.Part);
                if (near is null)
                {
                    near = new Near(shape.Part);
                    list.Add(near);
                }
                (shape.Carve ? near.CarveList : near.ShapeList).Add(index);
            });
        }
        for (var index = 0; index < joints.Count; index++)
        {
            var joint = joints[index];
            double[] at = [joint.At.X, joint.At.Y, joint.At.Z];
            Each(at, at, joint.Reach + margin, cell => (cellJoints[cell] ??= []).Add(index));
        }
        _cells = new Near[]?[cells.Length];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            if (cells[cell] is { } list)
            {
                foreach (var near in list)
                {
                    near.Shapes = [.. near.ShapeList];
                    near.Carves = [.. near.CarveList];
                }
                _cells[cell] = [.. list];
            }
        }
        _cellJoints = cellJoints.Select(list => list?.ToArray()).ToArray();
        _partStamp = Enumerable.Repeat(-1, parts.Count).ToArray();
        _partValue = new double[parts.Count];
        _nearStamp = Enumerable.Repeat(-1, parts.Count).ToArray();
        _nearOf = new Near?[parts.Count];
    }

    /// <summary>A smooth union of two distances, melted within <paramref name="blend"/> of each
    /// other.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Blended(double a, double b, double blend)
    {
        if (blend <= 0)
        {
            return Math.Min(a, b);
        }
        var share = Math.Max(blend - Math.Abs(a - b), 0) / blend;
        return Math.Min(a, b) - share * share * blend * 0.25;
    }

    /// <summary>Calls <paramref name="visit"/> for each cell of the box from <paramref name="min"/>
    /// to <paramref name="max"/> grown by <paramref name="grow"/>.</summary>
    private void Each(double[] min, double[] max, double grow, Action<int> visit)
    {
        double[] origin = [_ox, _oy, _oz];
        int[] counts = [_nx, _ny, _nz];
        (int, int) Span(int axis) => (
            Math.Max((int)Math.Floor((min[axis] - grow - origin[axis]) / Cell), 0),
            Math.Min((int)Math.Floor((max[axis] + grow - origin[axis]) / Cell), counts[axis] - 1));
        var (x0, x1) = Span(0);
        var (y0, y1) = Span(1);
        var (z0, z1) = Span(2);
        for (var k = z0; k <= z1; k++)
        {
            for (var j = y0; j <= y1; j++)
            {
                for (var i = x0; i <= x1; i++)
                {
                    visit(i + _nx * (j + _ny * k));
                }
            }
        }
    }

    /// <summary>Makes <c>(x, y, z)</c> the point asked about. Whether anything is near it.</summary>
    public bool At(double x, double y, double z)
    {
        _stamp++;
        _x = x;
        _y = y;
        _z = z;
        var i = (int)Math.Floor((x - _ox) / Cell);
        var j = (int)Math.Floor((y - _oy) / Cell);
        var k = (int)Math.Floor((z - _oz) / Cell);
        if (i < 0 || j < 0 || k < 0 || i >= _nx || j >= _ny || k >= _nz)
        {
            _near = null;
            _jointsHere = null;
            return false;
        }
        var cell = i + _nx * (j + _ny * k);
        _near = _cells[cell];
        _jointsHere = _cellJoints[cell];
        if (_near is not null)
        {
            foreach (var near in _near)
            {
                _nearStamp[near.Part] = _stamp;
                _nearOf[near.Part] = near;
            }
        }
        return _near is not null;
    }

    /// <summary>How far the point asked about is from a box: no nearer than to anything inside it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Outside(double[] min, double[] max)
    {
        var dx = Math.Max(Math.Max(min[0] - _x, 0), _x - max[0]);
        var dy = Math.Max(Math.Max(min[1] - _y, 0), _y - max[1]);
        var dz = Math.Max(Math.Max(min[2] - _z, 0), _z - max[2]);
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>A part's distance at the point asked about. A shape whose box is further than the
    /// part's nearest shape by more than the part's blend can't change it, and isn't worked out.</summary>
    public double Part(int index)
    {
        if (_partStamp[index] == _stamp)
        {
            return _partValue[index];
        }
        var near = _nearStamp[index] == _stamp ? _nearOf[index] : null;
        var distance = _margin;
        if (near is not null)
        {
            var blend = _parts[index].Blend;
            var shapes = near.Shapes;
            // The shape whose box is nearest first: the others are measured against it. A band
            // measures the part it lies on in the middle of this, so each depth has its own boxes.
            var first = -1;
            var firstBox = double.PositiveInfinity;
            if (_boxes.Count <= _depth)
            {
                _boxes.Add(new double[256]);
            }
            var boxes = _boxes[_depth];
            if (boxes.Length < shapes.Length)
            {
                boxes = _boxes[_depth] = new double[shapes.Length * 2];
            }
            _depth++;
            for (var at = 0; at < shapes.Length; at++)
            {
                var shape = _shapes[shapes[at]];
                var box = Outside(shape.Min, shape.Max);
                boxes[at] = box;
                if (box < firstBox)
                {
                    firstBox = box;
                    first = at;
                }
            }
            distance = double.PositiveInfinity;
            if (first >= 0)
            {
                distance = _shapes[shapes[first]].Distance(_x, _y, _z, this);
            }
            for (var at = 0; at < shapes.Length; at++)
            {
                if (at == first || boxes[at] >= distance + blend)
                {
                    continue;
                }
                distance = Blended(distance, _shapes[shapes[at]].Distance(_x, _y, _z, this), blend);
            }
            foreach (var carve in near.Carves)
            {
                var shape = _shapes[carve];
                if (Outside(shape.Min, shape.Max) < Math.Abs(distance) + Sculpt.Edge)
                {
                    distance = -Blended(-distance, shape.Distance(_x, _y, _z, this), Sculpt.Edge);
                }
            }
            _depth--;
            if (!double.IsFinite(distance))
            {
                distance = _margin;
            }
        }
        _partStamp[index] = _stamp;
        _partValue[index] = distance;
        return distance;
    }

    /// <summary>The distance at a point from the surface of the parts <paramref name="chosen"/>
    /// marks.</summary>
    public double Distance(double x, double y, double z, bool[] chosen)
    {
        if (!At(x, y, z))
        {
            return _margin;
        }
        var distance = _margin;
        foreach (var near in _near!)
        {
            var part = near.Part;
            var of = _parts[part];
            if (chosen[part] && Outside(of.Min, of.Max) < distance)
            {
                distance = Math.Min(distance, Part(part));
            }
        }
        if (_jointsHere is not null)
        {
            foreach (var index in _jointsHere)
            {
                var joint = _joints[index];
                if (!chosen[joint.A] || !chosen[joint.B])
                {
                    continue;
                }
                var dx = x - joint.At.X;
                var dy = y - joint.At.Y;
                var dz = z - joint.At.Z;
                var far = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (far < joint.Reach)
                {
                    var share = 1 - far / joint.Reach;
                    distance = Math.Min(distance, Blended(Part(joint.A), Part(joint.B), joint.Blend * share * share));
                }
            }
        }
        return distance;
    }

    /// <summary>The shapes of the chosen parts whose boxes are within <paramref name="within"/> of
    /// the point last asked about, each with its distance.</summary>
    public void NearShapes(bool[] chosen, double within, List<(Shape Shape, double Distance)> into)
    {
        into.Clear();
        if (_near is null)
        {
            return;
        }
        foreach (var near in _near)
        {
            if (!chosen[near.Part])
            {
                continue;
            }
            foreach (var index in near.Shapes)
            {
                var shape = _shapes[index];
                if (Outside(shape.Min, shape.Max) < within)
                {
                    into.Add((shape, shape.Distance(_x, _y, _z, this)));
                }
            }
        }
    }
}

/// <summary>A part of a sculpt, to add shapes to.</summary>
public sealed class SculptPart
{
    private readonly Sculpt _sculpt;
    private readonly int _part;

    internal SculptPart(Sculpt sculpt, int part)
    {
        _sculpt = sculpt;
        _part = part;
    }

    /// <summary>A ball.</summary>
    public SculptPart Ball(V3 at, double radius, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
            new Ball(part, index, bones, carve, at, radius).Quilted(setting.Quilt, at, V3.Up), look, moves, setting.Carve);
        return this;
    }

    /// <summary>A tapered capsule from <paramref name="a"/>, <paramref name="ra"/> thick, to
    /// <paramref name="b"/>, <paramref name="rb"/> thick: a limb, a finger, a pole.</summary>
    public SculptPart Cone(V3 a, V3 b, double ra, double rb, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
        {
            var cone = new Cone(part, index, bones, carve, a, b, ra, rb);
            return cone.Quilted(setting.Quilt, a, cone.Axis);
        }, look, moves, setting.Carve);
        return this;
    }

    /// <summary>A cylinder from <paramref name="a"/>, <paramref name="ra"/> across, to
    /// <paramref name="b"/>, <paramref name="rb"/> across, its ends flat and its rims rounded
    /// <paramref name="round"/>: a cuff, a gaiter's top, a collar.</summary>
    public SculptPart Cylinder(V3 a, V3 b, double ra, double rb, double round, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
        {
            var cylinder = new Cylinder(part, index, bones, carve, a, b, ra, rb, round);
            return cylinder.Quilted(setting.Quilt, a, cylinder.Axis);
        }, look, moves, setting.Carve);
        return this;
    }

    /// <summary>An ellipsoid of half-sizes <paramref name="radii"/>, turned by the setting's turn.</summary>
    public SculptPart Ellipsoid(V3 at, V3 radii, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
            new Ellipsoid(part, index, bones, carve, at, radii, setting.Turn).Quilted(setting.Quilt, at, V3.Up), look, moves, setting.Carve);
        return this;
    }

    /// <summary>A box of half-sizes <paramref name="half"/>, its edges rounded
    /// <paramref name="round"/>, turned by the setting's turn.</summary>
    public SculptPart Box(V3 at, V3 half, double round, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
            new Box(part, index, bones, carve, at, half, round, setting.Turn).Quilted(setting.Quilt, at, V3.Up), look, moves, setting.Carve);
        return this;
    }

    /// <summary>A ring <paramref name="major"/> across from its centre to its cord's, the cord
    /// <paramref name="minor"/> thick, lying square to the setting's turned up.</summary>
    public SculptPart Ring(V3 at, double major, double minor, Look look, Moves moves, Setting? setting = null)
    {
        setting ??= Setting.Plain;
        _sculpt.Add(_part, (part, index, bones, carve) =>
            new Ring(part, index, bones, carve, at, major, minor, setting.Turn), look, moves, setting.Carve);
        return this;
    }

    /// <summary>A band laid on the part <paramref name="of"/>, <paramref name="thick"/> proud of
    /// it, within the slabs.</summary>
    public SculptPart Band(string of, double thick, Slab[] slabs, Look look, Moves moves, double edge = Sculpt.Edge)
    {
        var baseIndex = _sculpt.IndexOf(of);
        var bounds = _sculpt.BoundsOf(of);
        _sculpt.Add(_part, (part, index, bones, carve) =>
            new Band(part, index, bones, carve, baseIndex, thick, slabs, bounds, edge), look, moves, false);
        return this;
    }
}

/// <summary>
/// A thing sculpted from smooth shapes and made into one mesh: a climber in their clothes, with
/// what they carry (today's <c>sculpt.ts</c>). Its shapes are put in parts; a part's shapes melt into
/// each other, as a sleeve runs into a cuff, and two parts melt together only round a joint they're
/// given, so an arm hanging by the ribs is never webbed to them. The mesh is the surface where the
/// distance to the nearest shape is nought (surface nets), worked out once; each of its points
/// carries its own shape's colour and stuff, the bones it moves with, and how much of the light
/// round it its neighbours leave it.
/// </summary>
public sealed class Sculpt
{
    /// <summary>How round the edges a band or a cut leaves are, in metres.</summary>
    public const double Edge = 0.012;
    /// <summary>How far to one side of where two looks meet a point is told, at the most, in metres.</summary>
    public const double Side = 0.05;
    /// <summary>How far out from a surface its shade looks, in metres, in how many steps, and how
    /// strongly.</summary>
    private const double ShadeStep = 0.014;
    private const int ShadeSteps = 5;
    private const double ShadeStrength = 3.2;
    /// <summary>How far a point still feels a shape's bones beyond the nearest shape's, at the most.</summary>
    private const double Pull = 3;
    /// <summary>How many cells a block of the coarse first look is, each way.</summary>
    private const int Block = 4;

    private readonly List<Shape> _shapes = [];
    private readonly List<PartOf> _parts = [];
    private readonly List<Joint> _joints = [];
    private readonly List<Look> _looks = [];
    private Field? _whole;

    /// <summary>The part called <paramref name="name"/>, made if it isn't yet; its shapes melt
    /// within <paramref name="blend"/> metres. A part made hidden is a form for others to lay bands
    /// on, never made into the mesh.</summary>
    public SculptPart Part(string name, double blend = 0, bool hidden = false)
    {
        if (!_parts.Any(part => part.Name == name))
        {
            _parts.Add(new PartOf(name, blend, hidden));
        }
        return new SculptPart(this, IndexOf(name));
    }

    /// <summary>The names of its parts, in the order they were made.</summary>
    public IReadOnlyList<string> Names => _parts.Where(part => !part.Hidden).Select(part => part.Name).ToList();

    internal void Add(int part, Func<int, int, (int, double)[], bool, Shape> make, Look look, Moves moves, bool carve)
    {
        var shape = make(part, LookIndex(look), [.. moves.Bones], carve);
        _shapes.Add(shape);
        var of = _parts[part];
        if (!carve)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                of.Min[axis] = Math.Min(of.Min[axis], shape.Min[axis]);
                of.Max[axis] = Math.Max(of.Max[axis], shape.Max[axis]);
            }
        }
        _whole = null;
    }

    internal (double[] Min, double[] Max) BoundsOf(string name)
    {
        var found = _parts[IndexOf(name)];
        return (found.Min, found.Max);
    }

    /// <summary>The parts the mesh is made of, marked: all but the hidden ones.</summary>
    private bool[] Shown() => _parts.Select(part => !part.Hidden).ToArray();

    /// <summary>Melts parts <paramref name="a"/> and <paramref name="b"/> together round
    /// <paramref name="at"/>: fully there, within <paramref name="blend"/>; not at all
    /// <paramref name="reach"/> from it.</summary>
    public Sculpt Join(string a, string b, V3 at, double reach, double blend)
    {
        _joints.Add(new Joint(IndexOf(a), IndexOf(b), at, reach, blend));
        _whole = null;
        return this;
    }

    /// <summary>The distance from a point to the sculpt's surface, negative inside.</summary>
    public double Distance(double x, double y, double z)
    {
        _whole ??= new Field(_shapes, _parts, _joints, 0.1);
        return _whole.Distance(x, y, z, Shown());
    }

    /// <summary>The sculpt made into a mesh of cells <paramref name="cell"/> metres across: of the
    /// parts named (all, if none), its points' bones pulled by shapes within
    /// <paramref name="soft"/> of the nearest.</summary>
    public Sculpted Mesh(double cell, IReadOnlyCollection<string>? parts = null, double soft = 0.01)
    {
        var chosen = new bool[_parts.Count];
        for (var index = 0; index < _parts.Count; index++)
        {
            chosen[index] = !_parts[index].Hidden && (parts is null || parts.Contains(_parts[index].Name));
        }
        var all = Shown();
        var blend = _parts.Select(part => part.Blend).Prepend(0).Max();
        var margin = Math.Max(6 * cell + blend, ShadeStep * ShadeSteps + 2 * cell);
        var field = new Field(_shapes, _parts, _joints, margin);
        double Distance(double x, double y, double z) => field.Distance(x, y, z, chosen);

        double[] min = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        double[] max = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        for (var index = 0; index < _parts.Count; index++)
        {
            if (!chosen[index])
            {
                continue;
            }
            var part = _parts[index];
            for (var axis = 0; axis < 3; axis++)
            {
                min[axis] = Math.Min(min[axis], part.Min[axis] - 2 * cell - part.Blend);
                max[axis] = Math.Max(max[axis], part.Max[axis] + 2 * cell + part.Blend);
            }
        }
        var (ox, oy, oz) = (min[0], min[1], min[2]);
        int Cells(int axis) => (int)Math.Ceiling((max[axis] - min[axis]) / cell / Block) * Block;
        var (nx, ny, nz) = (Cells(0), Cells(1), Cells(2));
        var sx = nx + 1;
        var sy = ny + 1;
        int Corner(int i, int j, int k) => i + sx * (j + sy * k);
        var values = new float[sx * sy * (nz + 1)];
        Array.Fill(values, float.NaN);

        // A coarse first look, a block at a time, then each corner of the blocks the surface may
        // cross: only near the surface is the distance worked out finely.
        var (bx, by, bz) = (nx / Block, ny / Block, nz / Block);
        var active = new List<int>();
        var within = Block * cell * Math.Sqrt(3) / 2 + cell;
        for (var k = 0; k < bz; k++)
        {
            for (var j = 0; j < by; j++)
            {
                for (var i = 0; i < bx; i++)
                {
                    var centre = Distance(ox + (i + 0.5) * Block * cell, oy + (j + 0.5) * Block * cell, oz + (k + 0.5) * Block * cell);
                    if (Math.Abs(centre) <= within)
                    {
                        active.Add(i);
                        active.Add(j);
                        active.Add(k);
                    }
                }
            }
        }
        for (var block = 0; block < active.Count; block += 3)
        {
            var (i0, j0, k0) = (active[block] * Block, active[block + 1] * Block, active[block + 2] * Block);
            for (var k = k0; k <= k0 + Block; k++)
            {
                for (var j = j0; j <= j0 + Block; j++)
                {
                    for (var i = i0; i <= i0 + Block; i++)
                    {
                        var at = Corner(i, j, k);
                        if (float.IsNaN(values[at]))
                        {
                            values[at] = (float)Distance(ox + i * cell, oy + j * cell, oz + k * cell);
                        }
                    }
                }
            }
        }

        // A point in each cell the surface crosses, where its edges' crossings average.
        var vertexOf = new int[nx * ny * nz];
        Array.Fill(vertexOf, -1);
        var crossed = new List<int>();
        var places = new List<double>();
        var sample = new double[8];
        for (var block = 0; block < active.Count; block += 3)
        {
            var (i0, j0, k0) = (active[block] * Block, active[block + 1] * Block, active[block + 2] * Block);
            for (var k = k0; k < k0 + Block; k++)
            {
                for (var j = j0; j < j0 + Block; j++)
                {
                    for (var i = i0; i < i0 + Block; i++)
                    {
                        var inside = 0;
                        for (var bit = 0; bit < 8; bit++)
                        {
                            double value = values[Corner(i + (bit & 1), j + ((bit >> 1) & 1), k + ((bit >> 2) & 1))];
                            sample[bit] = value;
                            if (value < 0)
                            {
                                inside |= 1 << bit;
                            }
                        }
                        if (inside == 0 || inside == 255)
                        {
                            continue;
                        }
                        double sumX = 0, sumY = 0, sumZ = 0;
                        var count = 0;
                        for (var bit = 0; bit < 8; bit++)
                        {
                            foreach (var axis in (ReadOnlySpan<int>)[1, 2, 4])
                            {
                                if ((bit & axis) != 0)
                                {
                                    continue;
                                }
                                var a = sample[bit];
                                var b = sample[bit | axis];
                                if (a < 0 == b < 0)
                                {
                                    continue;
                                }
                                var share = a / (a - b);
                                sumX += (bit & 1) + (axis == 1 ? share : 0);
                                sumY += ((bit >> 1) & 1) + (axis == 2 ? share : 0);
                                sumZ += ((bit >> 2) & 1) + (axis == 4 ? share : 0);
                                count++;
                            }
                        }
                        vertexOf[i + nx * (j + ny * k)] = places.Count / 3;
                        crossed.Add(i);
                        crossed.Add(j);
                        crossed.Add(k);
                        places.Add(ox + (i + sumX / count) * cell);
                        places.Add(oy + (j + sumY / count) * cell);
                        places.Add(oz + (k + sumZ / count) * cell);
                    }
                }
            }
        }

        // Each edge the surface crosses joins the points of its four cells.
        var faces = new List<int>();
        int CellAt(int i, int j, int k) => vertexOf[i + nx * (j + ny * k)];
        for (var at = 0; at < crossed.Count; at += 3)
        {
            var (i, j, k) = (crossed[at], crossed[at + 1], crossed[at + 2]);
            double here = values[Corner(i, j, k)];
            for (var axis = 0; axis < 3; axis++)
            {
                double there = values[Corner(i + (axis == 0 ? 1 : 0), j + (axis == 1 ? 1 : 0), k + (axis == 2 ? 1 : 0))];
                if (here < 0 == there < 0)
                {
                    continue;
                }
                // The two other axes, in turn: y and z round x, z and x round y, x and y round z.
                var (ui, uj, uk) = axis == 0 ? (0, 1, 0) : axis == 1 ? (0, 0, 1) : (1, 0, 0);
                var (vi, vj, vk) = axis == 0 ? (0, 0, 1) : axis == 1 ? (1, 0, 0) : (0, 1, 0);
                if (i - ui - vi < 0 || j - uj - vj < 0 || k - uk - vk < 0)
                {
                    continue;
                }
                var a = CellAt(i, j, k);
                var b = CellAt(i - ui, j - uj, k - uk);
                var c = CellAt(i - ui - vi, j - uj - vj, k - uk - vk);
                var d = CellAt(i - vi, j - vj, k - vk);
                if (a < 0 || b < 0 || c < 0 || d < 0)
                {
                    continue;
                }
                if (here < 0)
                {
                    faces.AddRange([a, b, c, a, c, d]);
                }
                else
                {
                    faces.AddRange([a, c, b, a, d, c]);
                }
            }
        }

        // Each point moved onto the surface, and lit by the way the surface faces there.
        var pointCount = places.Count / 3;
        var positions = new float[pointCount * 3];
        var normals = new float[pointCount * 3];
        var step = Math.Max(cell * 0.25, 0.0015);
        for (var point = 0; point < pointCount; point++)
        {
            var startX = places[3 * point];
            var startY = places[3 * point + 1];
            var startZ = places[3 * point + 2];
            var (x, y, z) = (startX, startY, startZ);
            double gx = 0, gy = 0, gz = 0;
            // Two Newton steps onto the surface; the last one's slope is the way the surface faces.
            for (var pass = 0; pass < 2; pass++)
            {
                var here = Distance(x, y, z);
                gx = Distance(x + step, y, z) - Distance(x - step, y, z);
                gy = Distance(x, y + step, z) - Distance(x, y - step, z);
                gz = Distance(x, y, z + step) - Distance(x, y, z - step);
                var squared = (gx * gx + gy * gy + gz * gz) / (4 * step * step);
                if (squared < 1e-8)
                {
                    break;
                }
                var by2 = here / squared / (2 * step);
                x -= gx * by2;
                y -= gy * by2;
                z -= gz * by2;
                var moved = Math.Sqrt((x - startX) * (x - startX) + (y - startY) * (y - startY) + (z - startZ) * (z - startZ));
                if (moved > cell)
                {
                    var back = cell / moved;
                    x = startX + (x - startX) * back;
                    y = startY + (y - startY) * back;
                    z = startZ + (z - startZ) * back;
                }
            }
            var length = Math.Sqrt(gx * gx + gy * gy + gz * gz);
            if (length == 0)
            {
                length = 1;
            }
            positions[3 * point] = (float)x;
            positions[3 * point + 1] = (float)y;
            positions[3 * point + 2] = (float)z;
            normals[3 * point] = (float)(gx / length);
            normals[3 * point + 1] = (float)(gy / length);
            normals[3 * point + 2] = (float)(gz / length);
        }

        // Each point's look, its bones and its shade.
        var colours = new float[pointCount * 3];
        var others = new float[pointCount * 3];
        var kinds = new float[pointCount];
        var otherKinds = new float[pointCount];
        var sides = new float[pointCount];
        var open = new float[pointCount];
        var boneIndex = new float[pointCount * 4];
        var boneShare = new float[pointCount * 4];
        var found = new List<(Shape Shape, double Distance)>();
        var nearestOfPart = new List<(int Part, double Distance, int Look)>();
        var partAway = new List<double>();
        var pulls = new List<(int Bone, double Pull)>();
        for (var point = 0; point < pointCount; point++)
        {
            double x = positions[3 * point];
            double y = positions[3 * point + 1];
            double z = positions[3 * point + 2];
            field.At(x, y, z);
            var nearest = double.PositiveInfinity;
            Shape? owner = null;
            field.NearShapes(chosen, Pull * soft + blend + cell, found);
            foreach (var (shape, distance) in found)
            {
                if (distance < nearest)
                {
                    nearest = distance;
                    owner = shape;
                }
            }
            // The two looks that meet nearest the point, in a fixed order, and how far the point is
            // to one side of where they meet: the shader draws that edge straight through each
            // triangle, not along the mesh's own edges. Parts are weighed against parts, whole: a
            // band and the part it lies on meet exactly where the band ends, which their shapes, one
            // by one, don't say near a blend.
            nearestOfPart.Clear();
            foreach (var (shape, away) in found)
            {
                var known = nearestOfPart.FindIndex(entry => entry.Part == shape.Part);
                if (known < 0)
                {
                    nearestOfPart.Add((shape.Part, away, shape.Look));
                }
                else if (away < nearestOfPart[known].Distance)
                {
                    nearestOfPart[known] = (shape.Part, away, shape.Look);
                }
            }
            var ownerPart = -1;
            var ownerAway = double.PositiveInfinity;
            var ownerLook = owner?.Look ?? 0;
            partAway.Clear();
            foreach (var (part, _, look) in nearestOfPart)
            {
                var away = field.Part(part);
                partAway.Add(away);
                if (away < ownerAway)
                {
                    ownerAway = away;
                    ownerPart = part;
                    ownerLook = look;
                }
            }
            var second = ownerLook;
            var secondAway = double.PositiveInfinity;
            for (var entry = 0; entry < nearestOfPart.Count; entry++)
            {
                var (part, _, look) = nearestOfPart[entry];
                var away = partAway[entry];
                if (part != ownerPart && look != ownerLook && away < secondAway)
                {
                    second = look;
                    secondAway = away;
                }
            }
            // Within the owning part, a shape of another look: a sole under a boot, a palm on a glove.
            foreach (var (shape, away) in found)
            {
                if (shape.Part == ownerPart && shape.Look != ownerLook && away < secondAway)
                {
                    second = shape.Look;
                    secondAway = away;
                }
            }
            nearest = double.IsFinite(ownerAway) ? Math.Min(ownerAway, nearest) : nearest;
            var low = Math.Min(ownerLook, second);
            var high = Math.Max(ownerLook, second);
            var side = second == ownerLook
                ? -Side
                : Math.Min(Math.Max(ownerLook == low ? nearest - secondAway : secondAway - nearest, -Side), Side);
            var lowLook = low < _looks.Count ? _looks[low] : new Look(0xffffff, Kind.Nylon);
            var highLook = high < _looks.Count ? _looks[high] : new Look(0xffffff, Kind.Nylon);
            var lowColour = Colours.Linear(lowLook.Colour);
            var highColour = Colours.Linear(highLook.Colour);
            colours[3 * point] = (float)lowColour.X;
            colours[3 * point + 1] = (float)lowColour.Y;
            colours[3 * point + 2] = (float)lowColour.Z;
            others[3 * point] = (float)highColour.X;
            others[3 * point + 1] = (float)highColour.Y;
            others[3 * point + 2] = (float)highColour.Z;
            kinds[point] = (float)lowLook.Kind;
            otherKinds[point] = (float)highLook.Kind;
            sides[point] = (float)side;
            pulls.Clear();
            foreach (var (shape, away) in found)
            {
                var behind = away - nearest;
                if (behind > Pull * soft)
                {
                    continue;
                }
                var pull = Math.Exp(-behind / soft);
                foreach (var (bone, share) in shape.Bones)
                {
                    var known = pulls.FindIndex(entry => entry.Bone == bone);
                    if (known < 0)
                    {
                        pulls.Add((bone, pull * share));
                    }
                    else
                    {
                        pulls[known] = (bone, pulls[known].Pull + pull * share);
                    }
                }
            }
            // The four strongest, ties kept in the order they came (a stable sort, as JavaScript's).
            var strongest = pulls.Select((entry, order) => (entry, order))
                .OrderByDescending(pair => pair.entry.Pull)
                .ThenBy(pair => pair.order)
                .Take(4)
                .Select(pair => pair.entry)
                .ToList();
            var total = strongest.Sum(entry => entry.Pull);
            if (total == 0)
            {
                total = 1;
            }
            for (var slot = 0; slot < strongest.Count; slot++)
            {
                boneIndex[4 * point + slot] = strongest[slot].Bone;
                boneShare[4 * point + slot] = (float)(strongest[slot].Pull / total);
            }
            if (strongest.Count == 0)
            {
                boneShare[4 * point] = 1;
            }
            open[point] = (float)Shade(field, all, x, y, z, normals[3 * point], normals[3 * point + 1], normals[3 * point + 2]);
        }

        var geometry = new Geometry()
            .Set(Geometry.Position, positions, 3)
            .Set(Geometry.Normal, normals, 3)
            .Set("aColor", colours, 3)
            .Set("aColor2", others, 3)
            .Set("aKind", kinds, 1)
            .Set("aKind2", otherKinds, 1)
            .Set("aSide", sides, 1)
            .Set("aOcclusion", open, 1)
            .Set(Geometry.Bones, boneIndex, 4)
            .Set(Geometry.Weights, boneShare, 4);
        geometry.Index = [.. faces];
        return new Sculpted(geometry, faces.Count / 3);
    }

    /// <summary>How open a point facing <c>(nx, ny, nz)</c> is to the light round it, 0 to 1: how
    /// near the sculpt comes in front of it, a few steps out (a distance field's shade).</summary>
    public double Openness(double x, double y, double z, double nx, double ny, double nz)
    {
        _whole ??= new Field(_shapes, _parts, _joints, 0.1);
        return Shade(_whole, Shown(), x, y, z, nx, ny, nz);
    }

    private static double Shade(Field field, bool[] all, double x, double y, double z, double nx, double ny, double nz)
    {
        var shut = 0.0;
        var weight = 1.0;
        for (var out_ = 1; out_ <= ShadeSteps; out_++)
        {
            var far = out_ * ShadeStep;
            shut += (far - field.Distance(x + nx * far, y + ny * far, z + nz * far, all)) * weight;
            weight *= 0.75;
        }
        return Math.Min(Math.Max(1 - ShadeStrength * shut, 0), 1);
    }

    internal int IndexOf(string name)
    {
        var index = _parts.FindIndex(part => part.Name == name);
        return index >= 0 ? index : throw new ArgumentOutOfRangeException(nameof(name), $"No part {name} in the sculpt");
    }

    private int LookIndex(Look look)
    {
        var found = _looks.IndexOf(look);
        if (found >= 0)
        {
            return found;
        }
        _looks.Add(look);
        return _looks.Count - 1;
    }
}
