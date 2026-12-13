using System;

namespace Everest.Core.Ropes;

/// <summary>
/// A rope's length, held (#329, #365; today's <c>RopeLength</c>, #453): a chain of points, each
/// piece between two of them as long as the rope's piece there (<c>rest</c>), every piece at once,
/// the points something holds left where they are. Each piece's length is a sum each shares with
/// the next, so they're solved together, as one row of sums after another (Thomas's way, a pass
/// along the chain and one back): a rope comes to its length in a pass or two, where bringing its
/// pieces to their length one at a time, each undoing the last a little, takes as many passes as it
/// has pieces, and leaves a long rope stretchy. A piece is held to its length both ways: a rope
/// pushed together bends, as a rope does, rather than its pieces shrink.
///
/// A piece that goes over an edge is bent there (<see cref="Bend"/>): its length is the way from
/// its first point to the edge and on to its second, so the rope wraps the edge as long as it is,
/// and lies still on it, rather than be pulled straight through it and pushed back out each step.
///
/// The chain is any the rope makes: its own points, or with points put in between them, where a
/// hand or a device holds it, its pieces cut there (<see cref="SoftRope"/>).
/// </summary>
public sealed class RopeLength
{
    /// <summary>How many times a solve works the pieces out afresh, each time from where the last
    /// left them: their ways change as the points move, a little.</summary>
    public const int Passes = 2;

    /// <summary>The least share of a pass's pulls tried, halving them, before it's left undone: a
    /// long way from its length, as a rope just laid afresh is, the whole of a pass can overshoot.</summary>
    private const double LeastShare = 1.0 / 8;

    /// <summary>How much each piece's sum gives, next to a free point's 1: a chain pulled straight
    /// has no single answer to how hard each piece pulls, and this picks the least.</summary>
    private const double Give = 1e-6;

    /// <summary>The way each piece leaves its first point and comes into its second, x, y and z
    /// each: the same, but for a bent piece; and how much longer it is than its length, in metres.</summary>
    private readonly double[] _leaving;
    private readonly double[] _coming;
    private readonly double[] _over;

    /// <summary>Where each bent piece is bent, x, y and z, and whether it is.</summary>
    private readonly double[] _bends;
    private readonly bool[] _bent;

    /// <summary>The sums: each piece's own share (the diagonal) and the share it has with the next.</summary>
    private readonly double[] _own;
    private readonly double[] _shared;

    /// <summary>How much each piece pulls its points together: the sums' answer, and the row's
    /// carried along as it's worked out.</summary>
    private readonly double[] _pulls;
    private readonly double[] _carried;

    /// <summary>The points as they were before a pass, to go back to.</summary>
    private readonly double[] _kept;

    /// <summary>A solver for chains of at most <paramref name="capacity"/> points.</summary>
    public RopeLength(int capacity)
    {
        Capacity = capacity;
        var pieces = Math.Max(capacity - 1, 0);
        _leaving = new double[pieces * 3];
        _coming = new double[pieces * 3];
        _over = new double[pieces];
        _bends = new double[pieces * 3];
        _bent = new bool[pieces];
        _own = new double[pieces];
        _shared = new double[pieces];
        _pulls = new double[pieces];
        _carried = new double[pieces];
        _kept = new double[capacity * 3];
    }

    public int Capacity { get; }

    /// <summary>Bends the piece <paramref name="piece"/> over an edge at (x, y, z): its length goes round it.</summary>
    public void Bend(int piece, double x, double y, double z)
    {
        _bends[3 * piece] = x;
        _bends[3 * piece + 1] = y;
        _bends[3 * piece + 2] = z;
        _bent[piece] = true;
    }

    /// <summary>Straightens every piece: none goes over an edge.</summary>
    public void Straighten() => Array.Clear(_bent);

    /// <summary>Whether the piece <paramref name="piece"/> is bent over an edge, and where.</summary>
    public bool BentAt(int piece, out double x, out double y, out double z)
    {
        if (piece < 0 || piece >= _bent.Length || !_bent[piece])
        {
            x = y = z = 0;
            return false;
        }
        x = _bends[3 * piece];
        y = _bends[3 * piece + 1];
        z = _bends[3 * piece + 2];
        return true;
    }

    /// <summary>Brings the first <paramref name="count"/> of <paramref name="points"/> (x, y and z
    /// each) to their pieces' lengths, <paramref name="rest"/>, in <paramref name="passes"/> passes:
    /// each point moved as much as its share of a pull (<paramref name="giving"/>): 1 a bare
    /// point's, less one weighed on, 0 one held where it is.</summary>
    public void Solve(double[] points, double[] giving, double[] rest, int count, int passes = Passes)
    {
        for (var pass = 0; pass < passes; pass += 1)
        {
            Pass(points, giving, rest, count);
        }
    }

    /// <summary>How much too long or too short its pieces are, all told: the sum of each one's,
    /// squared, of those not held at both ends.</summary>
    public double Off(double[] points, double[] giving, double[] rest, int count)
    {
        var sum = 0.0;
        for (var piece = 0; piece < count - 1; piece += 1)
        {
            if (giving[piece] == 0 && giving[piece + 1] == 0)
            {
                continue;
            }
            var off = Long(points, piece) - rest[piece];
            sum += off * off;
        }
        return sum;
    }

    private void Pass(double[] points, double[] giving, double[] rest, int count)
    {
        if (count < 2)
        {
            return;
        }
        var was = Ways(points, giving, rest, count);
        if (was < 1e-16)
        {
            return;
        }
        Sums(giving, count);
        // Each piece's pull moves its free points, towards each other or apart: all of it, or,
        // where that leaves the chain further from its length than it was, half of it, or less.
        Array.Copy(points, _kept, 3 * count);
        for (var share = 1.0; share >= LeastShare; share /= 2)
        {
            if (share < 1)
            {
                Array.Copy(_kept, points, 3 * count);
            }
            Pull(points, giving, count, share);
            if (Off(points, giving, rest, count) < was)
            {
                return;
            }
        }
        Array.Copy(_kept, points, 3 * count);
    }

    /// <summary>
    /// How much each piece must pull its points together (<c>pulls</c>, less than nothing) for each
    /// piece's <c>over</c> to be taken out of it, every piece at once. Each piece's sum shares a
    /// point with the next's, so the sums are worked out as one row after another, along the chain
    /// and back.
    /// </summary>
    private void Sums(double[] giving, int count)
    {
        var pieces = count - 1;
        for (var piece = 0; piece < pieces; piece += 1)
        {
            var first = giving[piece];
            var second = giving[piece + 1];
            // A piece held at both ends is as it is: its sum says so, alone.
            _own[piece] = first + second > 0 ? first + second + Give : 1;
            var a = 3 * piece;
            _shared[piece] = piece < pieces - 1
                ? -second * (_coming[a] * _leaving[a + 3] + _coming[a + 1] * _leaving[a + 4] + _coming[a + 2] * _leaving[a + 5])
                : 0;
        }
        // Along the chain, each row's sum carried into the next; then back, each pull found.
        var before = 0.0;
        var pulledBefore = 0.0;
        for (var piece = 0; piece < pieces; piece += 1)
        {
            var above = piece > 0 ? _shared[piece - 1] : 0;
            var diagonal = _own[piece] - above * before;
            var safe = Math.Abs(diagonal) > 1e-12 ? diagonal : 1e-12;
            before = _shared[piece] / safe;
            _carried[piece] = before;
            pulledBefore = (-_over[piece] - above * pulledBefore) / safe;
            _pulls[piece] = pulledBefore;
        }
        for (var piece = pieces - 2; piece >= 0; piece -= 1)
        {
            _pulls[piece] = _pulls[piece] - _carried[piece] * _pulls[piece + 1];
        }
    }

    /// <summary>Each piece's pull, <paramref name="share"/> of it, moving its points along it as
    /// much as each gives.</summary>
    private void Pull(double[] points, double[] giving, int count, double share)
    {
        for (var piece = 0; piece < count - 1; piece += 1)
        {
            var pull = _pulls[piece] * share;
            var a = 3 * piece;
            var first = giving[piece] * pull;
            var second = giving[piece + 1] * pull;
            points[a] = points[a] - _leaving[a] * first;
            points[a + 1] = points[a + 1] - _leaving[a + 1] * first;
            points[a + 2] = points[a + 2] - _leaving[a + 2] * first;
            points[a + 3] = points[a + 3] + _coming[a] * second;
            points[a + 4] = points[a + 4] + _coming[a + 1] * second;
            points[a + 5] = points[a + 5] + _coming[a + 2] * second;
        }
    }

    /// <summary>Each piece's ways, from its first point and into its second, straight or round its
    /// bend, and how much too long it is (<c>over</c>); and how far off its pieces are, all told.</summary>
    private double Ways(double[] points, double[] giving, double[] rest, int count)
    {
        var sum = 0.0;
        for (var piece = 0; piece < count - 1; piece += 1)
        {
            var a = 3 * piece;
            var ax = points[a];
            var ay = points[a + 1];
            var az = points[a + 2];
            var bx = points[a + 3];
            var by = points[a + 4];
            var bz = points[a + 5];
            double length;
            if (_bent[piece])
            {
                var cx = _bends[a];
                var cy = _bends[a + 1];
                var cz = _bends[a + 2];
                length = Unit(cx - ax, cy - ay, cz - az, _leaving, a) + Unit(bx - cx, by - cy, bz - cz, _coming, a);
            }
            else
            {
                length = Unit(bx - ax, by - ay, bz - az, _leaving, a);
                _coming[a] = _leaving[a];
                _coming[a + 1] = _leaving[a + 1];
                _coming[a + 2] = _leaving[a + 2];
            }
            var both = giving[piece] == 0 && giving[piece + 1] == 0;
            var off = both ? 0 : length - rest[piece];
            _over[piece] = off;
            sum += off * off;
        }
        return sum;
    }

    /// <summary>How long the piece <paramref name="piece"/> of the points is, straight or round its bend.</summary>
    private double Long(double[] points, int piece)
    {
        var a = 3 * piece;
        var ax = points[a];
        var ay = points[a + 1];
        var az = points[a + 2];
        var bx = points[a + 3];
        var by = points[a + 4];
        var bz = points[a + 5];
        if (_bent[piece])
        {
            var cx = _bends[a];
            var cy = _bends[a + 1];
            var cz = _bends[a + 2];
            return Js.Hypot(cx - ax, cy - ay, cz - az) + Js.Hypot(bx - cx, by - cy, bz - cz);
        }
        return Js.Hypot(bx - ax, by - ay, bz - az);
    }

    /// <summary>The way (dx, dy, dz), a metre long, into <paramref name="into"/> at
    /// <paramref name="at"/>; and how long it was.</summary>
    private static double Unit(double dx, double dy, double dz, double[] into, int at)
    {
        var length = Js.Hypot(dx, dy, dz);
        if (length > 1e-9)
        {
            into[at] = dx / length;
            into[at + 1] = dy / length;
            into[at + 2] = dz / length;
        }
        else
        {
            into[at] = 0;
            into[at + 1] = -1;
            into[at + 2] = 0;
        }
        return length;
    }
}
