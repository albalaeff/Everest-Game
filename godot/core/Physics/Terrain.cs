using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Physics;

// Which way a climber walks along the ground, TypeScript's `Way`, is an int here: right is 1,
// left −1.

/// <summary>A point as the data and the saves keep it: metres across the side view, and up;
/// <c>[x, y]</c> in JSON.</summary>
[JsonConverter(typeof(PairJson))]
public readonly record struct Pair(double X, double Y);

/// <summary>A point on the slope, in metres: x across the side view, y up.</summary>
public readonly record struct Point(double X, double Y);

/// <summary>A point of the ground's surface, and how far along the ground it is.</summary>
public readonly record struct SurfacePoint(double X, double Y, double Along)
{
    /// <summary>The point, where TypeScript hands a surface point in as a point.</summary>
    public static implicit operator Point(SurfacePoint point) => new(point.X, point.Y);
}

/// <summary>How a ground laid on a line is measured: how far along the line each of its points is,
/// and how far along it each of the line's corners is.</summary>
public sealed record Measure(IReadOnlyList<double> Alongs, IReadOnlyList<double> Corners);

/// <summary>
/// The slope's ground, seen from the side: a line of points in metres, left to right. Its x never
/// goes back, so nothing overhangs, and a wall is two points one above the other. Below the line
/// is solid, and past its ends the ground goes on flat. A climber on their feet is somewhere
/// along it: the distance from its first point, over the surface; or, on ground laid on a line, as
/// the snow is (<see cref="Snow"/>), along the line under it, which turns only at the line's corners.
/// </summary>
public class Terrain
{
    private readonly Segment[] _segments;
    private readonly Segment _first;
    private readonly Segment _last;

    public Terrain(IReadOnlyList<Pair> points, Measure? measure = null)
    {
        var segments = new List<Segment>();
        var alongs = new List<double> { measure is { Alongs.Count: > 0 } ? measure.Alongs[0] : 0 };
        for (var index = 1; index < points.Count; index++)
        {
            var (x, y) = points[index];
            var start = alongs[^1];
            var (fromX, fromY) = points[index - 1];
            var length = Math.Sqrt((x - fromX) * (x - fromX) + (y - fromY) * (y - fromY));
            if (x < fromX || length == 0)
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The ground goes back on itself, or stands still, at point {index}"));
            }
            var end = measure is null ? start + length : index < measure.Alongs.Count ? measure.Alongs[index] : start;
            if (!(end > start))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The ground's measure doesn't go on along it at point {index}"));
            }
            segments.Add(new Segment(new Point(fromX, fromY), new Point(x, y), start, end - start, length));
            alongs.Add(end);
        }
        if (segments.Count == 0)
        {
            throw new ArgumentException("The ground needs two points at least");
        }
        if (measure is not null && measure.Alongs.Count != points.Count)
        {
            throw new ArgumentException("The ground's measure misses some of its points");
        }
        _segments = [.. segments];
        _first = _segments[0];
        _last = _segments[^1];
        Points = [.. points];
        Alongs = measure is null ? [.. alongs] : [.. measure.Alongs];
        Corners = measure is null ? Alongs : [.. measure.Corners];
    }

    public IReadOnlyList<Pair> Points { get; }

    /// <summary>How far along the ground each point is.</summary>
    public IReadOnlyList<double> Alongs { get; }

    /// <summary>How far along the ground each corner is, where a step stops: every point of a line.</summary>
    public IReadOnlyList<double> Corners { get; }

    /// <summary>The distance along the whole ground.</summary>
    public double Length => _last.Start + _last.Span;

    /// <summary>The point at a distance along the ground, which stops at its ends.</summary>
    public Point Point(double along)
    {
        if (along >= Length)
        {
            return _last.To;
        }
        var segment = Under(Math.Max(along, 0), 1);
        var share = (Math.Max(along, 0) - segment.Start) / segment.Span;
        return new Point(
            segment.From.X + (segment.To.X - segment.From.X) * share,
            segment.From.Y + (segment.To.Y - segment.From.Y) * share);
    }

    /// <summary>Which way, a length of 1, the ground goes on from <paramref name="along"/> in the
    /// walking direction, 1 or −1: at a corner, the segment ahead.</summary>
    public Point Ahead(double along, int way)
    {
        var (from, to, _, _, length) = Under(along, way);
        return way > 0
            ? new Point((to.X - from.X) / length, (to.Y - from.Y) / length)
            : new Point((from.X - to.X) / length, (from.Y - to.Y) / length);
    }

    /// <summary>How far along the ground the next corner in the walking direction is, or its end.</summary>
    public double CornerAhead(double along, int way)
    {
        var corners = Corners;
        // The first corner further along than `along`.
        var low = 0;
        var high = corners.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (corners[middle] > along)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }
        if (way > 0)
        {
            return low < corners.Count ? corners[low] : Length;
        }
        var behind = low >= 1 && corners[low - 1] == along ? low - 2 : low - 1;
        return behind >= 0 ? corners[behind] : _first.Start;
    }

    /// <summary>The height of the ground at <paramref name="x"/>: a wall's top, on the wall.</summary>
    public double Height(double x)
    {
        if (x <= _first.From.X)
        {
            return _first.From.Y;
        }
        if (x >= _last.To.X)
        {
            return _last.To.Y;
        }
        var height = double.NegativeInfinity;
        for (var index = FirstReaching(x); index < _segments.Length; index++)
        {
            var (from, to, _, _, _) = _segments[index];
            if (from.X > x)
            {
                break;
            }
            var y = to.X == from.X
                ? Math.Max(from.Y, to.Y)
                : from.Y + (to.Y - from.Y) * (x - from.X) / (to.X - from.X);
            height = Math.Max(height, y);
        }
        return height;
    }

    /// <summary>Whether a point is in the ground, below its surface.</summary>
    public bool Holds(Point point) => point.Y < Height(point.X);

    /// <summary>The point of the surface nearest a point, a wall's face beside it.</summary>
    public SurfacePoint Nearest(Point point)
    {
        if (point.X <= _first.From.X)
        {
            return new SurfacePoint(point.X, _first.From.Y, 0);
        }
        if (point.X >= _last.To.X)
        {
            return new SurfacePoint(point.X, _last.To.Y, Length);
        }
        // The surface right above or below is this far, so nothing nearer is further across.
        var reach = Math.Abs(Height(point.X) - point.Y);
        var nearest = new SurfacePoint(point.X, Height(point.X), 0);
        var distance = double.PositiveInfinity;
        for (var index = FirstReaching(point.X - reach); index < _segments.Length; index++)
        {
            var segment = _segments[index];
            if (segment.From.X > point.X + reach)
            {
                break;
            }
            var found = OnSegment(segment, point);
            var away = (found.X - point.X) * (found.X - point.X) + (found.Y - point.Y) * (found.Y - point.Y);
            if (away < distance)
            {
                nearest = found;
                distance = away;
            }
        }
        return nearest;
    }

    /// <summary>The segment a climber at <paramref name="along"/> walks on, going <paramref name="way"/>:
    /// at a corner, the one ahead.</summary>
    private Segment Under(double along, int way)
    {
        var low = 0;
        var high = _segments.Length - 1;
        while (low < high)
        {
            var middle = (low + high) / 2;
            var (_, _, start, span, _) = _segments[middle];
            var past = way > 0 ? along >= start + span : along > start + span;
            if (past)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return _segments[low];
    }

    /// <summary>The first segment that reaches as far right as <paramref name="x"/>.</summary>
    private int FirstReaching(double x)
    {
        var low = 0;
        var high = _segments.Length - 1;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (_segments[middle].To.X < x)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    private static SurfacePoint OnSegment(Segment segment, Point point)
    {
        var (from, to, start, span, length) = segment;
        var acrossX = to.X - from.X;
        var acrossY = to.Y - from.Y;
        var projected = ((point.X - from.X) * acrossX + (point.Y - from.Y) * acrossY) / (length * length);
        var share = Math.Min(Math.Max(projected, 0), 1);
        return new SurfacePoint(from.X + acrossX * share, from.Y + acrossY * share, start + span * share);
    }

    /// <param name="Start">How far along the ground it starts.</param>
    /// <param name="Span">How far along it it goes.</param>
    /// <param name="Length">How long it is, end to end.</param>
    private readonly record struct Segment(Point From, Point To, double Start, double Span, double Length);
}

/// <summary>A <see cref="Pair"/> as today's game writes it: <c>[x, y]</c>.</summary>
public sealed class PairJson : JsonConverter<Pair>
{
    public override Pair Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var pair = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return pair is [var x, var y] ? new Pair(x, y) : throw new JsonException("A point is [x, y]");
    }

    public override void Write(Utf8JsonWriter writer, Pair value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
