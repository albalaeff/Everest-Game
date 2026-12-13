using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Everest.Core;

/// <summary>
/// The route's line from today's 3D Icefall (`level/route.json`, exported by
/// `tools/export-level.mjs`): where the feet go from Base Camp to past the big crevasse, on the
/// ground and over the ladders, in the world's metres (−z up the valley). Walked by the distance
/// along the line itself; a place is named by how far along the route it is, as the game's
/// physics names it.
/// </summary>
public sealed class Route
{
    /// <summary>A point of the line: how far along the route, where in the world, which way the
    /// trail heads there (a yaw, 0 up the valley, growing to the left), and the ladder it's on.</summary>
    public readonly record struct Point(double Along, double X, double Y, double Z, double Heading, string? Ladder);

    private readonly Point[] _points;
    private readonly double[] _distance;

    public Route(IReadOnlyList<Point> points)
    {
        if (points.Count < 2)
        {
            throw new ArgumentException("A route needs two points at least.", nameof(points));
        }
        _points = [.. points];
        _distance = new double[_points.Length];
        for (var at = 1; at < _points.Length; at++)
        {
            var (a, b) = (_points[at - 1], _points[at]);
            _distance[at] = _distance[at - 1] + Math.Sqrt(Square(b.X - a.X) + Square(b.Y - a.Y) + Square(b.Z - a.Z));
        }
    }

    public IReadOnlyList<Point> Points => _points;

    /// <summary>How long the line is, in metres walked.</summary>
    public double Length => _distance[^1];

    public static Route Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var points = new List<Point>();
        foreach (var row in document.RootElement.GetProperty("points").EnumerateArray())
        {
            var ladder = row[5].ValueKind == JsonValueKind.String ? row[5].GetString() : null;
            points.Add(new Point(row[0].GetDouble(), row[1].GetDouble(), row[2].GetDouble(), row[3].GetDouble(), row[4].GetDouble(), ladder));
        }
        return new Route(points);
    }

    /// <summary>The point <paramref name="distance"/> metres along the line, between the two
    /// nearest; held at its ends.</summary>
    public Point At(double distance)
    {
        var d = Math.Clamp(distance, 0, Length);
        var after = Array.BinarySearch(_distance, d);
        if (after >= 0)
        {
            return _points[after];
        }
        after = ~after;
        var before = after - 1;
        var span = _distance[after] - _distance[before];
        var share = span <= 0 ? 0 : (d - _distance[before]) / span;
        var (a, b) = (_points[before], _points[after]);
        return new Point(
            Lerp(a.Along, b.Along, share),
            Lerp(a.X, b.X, share),
            Lerp(a.Y, b.Y, share),
            Lerp(a.Z, b.Z, share),
            LerpAngle(a.Heading, b.Heading, share),
            share < 0.5 ? a.Ladder : b.Ladder);
    }

    /// <summary>How far along the line a place <paramref name="along"/> metres along the route is.</summary>
    public double DistanceAt(double along)
    {
        if (along <= _points[0].Along)
        {
            return 0;
        }
        for (var at = 1; at < _points.Length; at++)
        {
            if (_points[at].Along >= along)
            {
                var (a, b) = (_points[at - 1], _points[at]);
                var span = b.Along - a.Along;
                var share = span <= 0 ? 0 : (along - a.Along) / span;
                return Lerp(_distance[at - 1], _distance[at], share);
            }
        }
        return Length;
    }

    /// <summary>How steep the line is at <paramref name="distance"/>: the sine of its climb,
    /// 1 straight up a ladder on a wall.</summary>
    public double Steepness(double distance)
    {
        var a = At(distance - 0.2);
        var b = At(distance + 0.2);
        var run = Math.Sqrt(Square(b.X - a.X) + Square(b.Z - a.Z));
        var rise = b.Y - a.Y;
        var length = Math.Sqrt(run * run + rise * rise);
        return length <= 1e-9 ? 0 : rise / length;
    }

    private static double Square(double value) => value * value;

    private static double Lerp(double a, double b, double share) => a + (b - a) * share;

    private static double LerpAngle(double a, double b, double share)
    {
        var turn = Math.IEEERemainder(b - a, 2 * Math.PI);
        return a + turn * share;
    }
}
