using System;
using System.Collections.Generic;
using Everest.Physics;

namespace Everest.Core.Ropes;

/// <summary>Where a straight piece of rope goes round a lip of the ground (<see cref="RopeGround.Lip"/>):
/// how far into it it goes, past a rope's thickness from its edge; how far along the piece, 0 at its
/// first end to 1 at its last, it's nearest the edge; where the edge is (<see cref="Y"/> up, at
/// <see cref="Z"/>); and the way from the edge the piece goes round it (<see cref="OutY"/>,
/// <see cref="OutZ"/>: a lip's way has no x).</summary>
public sealed class LipTouch
{
    public double Lift { get; set; }
    public double Share { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double OutY { get; set; }
    public double OutZ { get; set; }
}

/// <summary>
/// The ground the ropes lie on (#329; today's <c>RopeGround</c>, #453): the route's line in the
/// physics' plane (<c>Terrain</c>), carried level across the trail, as the 3D ground beside the
/// trail is: a point <c>x</c> metres up the route and <c>y</c> up is under the world's
/// <c>z = −x</c>, whatever its <c>x</c>. Up a face, the ground is the face; over a crevasse, its
/// floor far below. It says how far a point is above it and which way is out of it, for a rope to
/// be pushed back out of it, and gripped on it as snow and ice grip a rope: cheap enough for a
/// rope's every point each step. Its lips, where the ground turns down over an edge, it knows
/// apart, so a rope's pieces go over them and not through them (<see cref="Lip"/>).
/// </summary>
public sealed class RopeGround
{
    /// <summary>How far either side of a point along the route the line is looked at for the
    /// nearest of it, in metres: a rope's point is pushed out of the ground by no more than a rope's
    /// thickness, so the ground near it is all that matters.</summary>
    private const double Look = 0.5;

    /// <summary>How sharply the ground must turn down at a corner for it to be a lip: the sine of the turn.</summary>
    private const double LipTurn = 0.17;

    /// <summary>The line's points, up the route and up; and each piece's way out of the ground,
    /// the left of the way along it.</summary>
    private readonly double[] _us;
    private readonly double[] _vs;
    private readonly double[] _outU;
    private readonly double[] _outV;

    /// <summary>Its lips: the corners where it turns down, more than a little, over an edge, up the
    /// route and up, and the way out of each, between its two pieces'; and the ways out of the
    /// piece before it and the piece after it, the faces whose ice meets there.</summary>
    private readonly double[] _lipU;
    private readonly double[] _lipV;
    private readonly double[] _lipOutU;
    private readonly double[] _lipOutV;
    private readonly double[] _lipFaces;

    public RopeGround(IReadOnlyList<Pair> line)
    {
        var count = line.Count;
        _us = new double[count];
        _vs = new double[count];
        for (var index = 0; index < count; index += 1)
        {
            _us[index] = line[index].X;
            _vs[index] = line[index].Y;
        }
        _outU = new double[Math.Max(count - 1, 0)];
        _outV = new double[Math.Max(count - 1, 0)];
        for (var index = 0; index < count - 1; index += 1)
        {
            var du = _us[index + 1] - _us[index];
            var dv = _vs[index + 1] - _vs[index];
            var length = Js.Hypot(du, dv);
            if (length == 0)
            {
                length = 1;
            }
            _outU[index] = -dv / length;
            _outV[index] = du / length;
        }
        var lips = new List<int>();
        for (var index = 1; index < count - 1; index += 1)
        {
            // Turning down: from the way along the piece before to the way along the next, clockwise.
            var beforeU = _outV[index - 1];
            var beforeV = -_outU[index - 1];
            var afterU = _outV[index];
            var afterV = -_outU[index];
            if (beforeU * afterV - beforeV * afterU < -LipTurn)
            {
                lips.Add(index);
            }
        }
        _lipU = new double[lips.Count];
        _lipV = new double[lips.Count];
        _lipOutU = new double[lips.Count];
        _lipOutV = new double[lips.Count];
        _lipFaces = new double[lips.Count * 4];
        for (var at = 0; at < lips.Count; at += 1)
        {
            var index = lips[at];
            _lipU[at] = _us[index];
            _lipV[at] = _vs[index];
            var u = _outU[index - 1] + _outU[index];
            var v = _outV[index - 1] + _outV[index];
            var length = Js.Hypot(u, v);
            if (length == 0)
            {
                length = 1;
            }
            _lipOutU[at] = u / length;
            _lipOutV[at] = v / length;
            _lipFaces[4 * at] = _outU[index - 1];
            _lipFaces[4 * at + 1] = _outV[index - 1];
            _lipFaces[4 * at + 2] = _outU[index];
            _lipFaces[4 * at + 3] = _outV[index];
        }
    }

    /// <summary>How many lips it has.</summary>
    public int Lips => _lipU.Length;

    /// <summary>The lip <paramref name="at"/>'s corner: up the route and up.</summary>
    public (double U, double V) LipCorner(int at) => (_lipU[at], _lipV[at]);

    /// <summary>
    /// How far a point of the world <paramref name="y"/> up and at <paramref name="z"/> is above the
    /// ground, in metres, below it less than nothing, wherever across the trail it is; and the way
    /// out of the ground nearest it (<paramref name="outY"/>, <paramref name="outZ"/>). Off the
    /// line's ends, the ground runs on level.
    /// </summary>
    public double Above(double y, double z, out double outY, out double outZ)
    {
        var u = -z;
        var pieces = _us.Length - 1;
        if (pieces < 1)
        {
            outY = 1;
            outZ = 0;
            return y - (_vs.Length > 0 ? _vs[0] : double.NegativeInfinity);
        }
        var first = Math.Max(IndexAt(u - Look) - 1, 0);
        var last = Math.Min(IndexAt(u + Look) + 1, pieces - 1);
        var nearest = double.PositiveInfinity;
        var height = 0.0;
        outY = 0;
        outZ = 0;
        for (var piece = first; piece <= last; piece += 1)
        {
            var au = _us[piece];
            var av = _vs[piece];
            var du = _us[piece + 1] - au;
            var dv = _vs[piece + 1] - av;
            var length = du * du + dv * dv;
            var share = length < 1e-12 ? 0 : Js.Clamp(((u - au) * du + (y - av) * dv) / length, 0, 1);
            var offU = u - (au + du * share);
            var offV = y - (av + dv * share);
            var far = offU * offU + offV * offV;
            if (far >= nearest)
            {
                continue;
            }
            nearest = far;
            // The way out: the piece's own, or at a corner between two, the two's together.
            var wayU = _outU[piece];
            var wayV = _outV[piece];
            var corner = share <= 0 ? piece - 1 : share >= 1 ? piece + 1 : -1;
            if (corner >= 0 && corner < pieces)
            {
                wayU += _outU[corner];
                wayV += _outV[corner];
                var turned = Js.Hypot(wayU, wayV);
                if (turned == 0)
                {
                    turned = 1;
                }
                wayU /= turned;
                wayV /= turned;
            }
            var distance = Math.Sqrt(far);
            height = offU * wayU + offV * wayV >= 0 ? distance : -distance;
            outY = wayV;
            outZ = -wayU;
        }
        return height;
    }

    /// <summary>
    /// Whether a straight piece of rope from a to b (each <c>y</c> up, at <c>z</c>, wherever across
    /// the trail) goes round a lip of the ground, as a rope's piece between two of its points on
    /// either side of an edge does: nearer the edge than <paramref name="radius"/>, the rope's
    /// thickness, or into it. And, into <paramref name="touch"/>, the lip it goes into most, how far,
    /// where its edge is, where along the piece it comes nearest it, and which way from the edge the
    /// piece goes round it: towards where it would have gone, if it clears the ice, so a piece only
    /// grazing the edge goes round it no further than it would have; or out of the edge, between its
    /// two sides, if it cuts into the ice.
    ///
    /// The ice under an edge is what's behind both its faces, the one up to it and the one on from
    /// it: a piece lying on the snow at the foot of a face, or hanging in front of it, is outside it,
    /// however far under the edge it is (#391). And a piece cuts into the ice under an edge no deeper
    /// than it's long: a piece in the ice further from the edge than that, at the foot of the face or
    /// behind it, is the ground's to push out (<see cref="Above"/>), and bent round an edge metres
    /// away its length would go there and back, flinging the rope across the glacier.
    /// </summary>
    public bool Lip(double ay, double az, double by, double bz, double radius, LipTouch touch)
    {
        var au = -az;
        var bu = -bz;
        var du = bu - au;
        var dv = by - ay;
        var length = du * du + dv * dv;
        if (_lipU.Length == 0 || length < 1e-12)
        {
            return false;
        }
        var reach = radius + Math.Sqrt(length) / 2;
        var from = Math.Min(au, bu) - reach;
        var till = Math.Max(au, bu) + reach;
        var low = 0;
        var high = _lipU.Length;
        while (low < high)
        {
            var middle = (low + high) >> 1;
            if (_lipU[middle] < from)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        touch.Lift = 0;
        for (var at = low; at < _lipU.Length && _lipU[at] <= till; at += 1)
        {
            var cu = _lipU[at];
            var cv = _lipV[at];
            var share = ((cu - au) * du + (cv - ay) * dv) / length;
            if (share <= 0 || share >= 1)
            {
                continue;
            }
            // From the edge to the nearest point of the piece: out of the ice, or into it.
            var offU = au + du * share - cu;
            var offV = ay + dv * share - cv;
            var wayU = _lipOutU[at];
            var wayV = _lipOutV[at];
            var far = Js.Hypot(offU, offV);
            var f = 4 * at;
            var outside = offU * _lipFaces[f] + offV * _lipFaces[f + 1] > 0 || offU * _lipFaces[f + 2] + offV * _lipFaces[f + 3] > 0;
            if (!outside && far * far > length)
            {
                continue;
            }
            var lift = outside ? radius - far : radius + far;
            if (lift <= touch.Lift)
            {
                continue;
            }
            touch.Lift = lift;
            touch.Share = share;
            touch.Y = cv;
            touch.Z = -cu;
            if (outside && far > 1e-9)
            {
                touch.OutY = offV / far;
                touch.OutZ = -offU / far;
            }
            else
            {
                touch.OutY = wayV;
                touch.OutZ = -wayU;
            }
        }
        return touch.Lift > 0;
    }

    /// <summary>The piece of the line <paramref name="u"/> metres up the route is over: the last
    /// whose start is at or before it.</summary>
    private int IndexAt(double u)
    {
        var low = 0;
        var high = _us.Length - 1;
        while (high - low > 1)
        {
            var middle = (low + high) >> 1;
            if (_us[middle] <= u)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }
}
