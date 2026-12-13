using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>A point of a curve: where along it, and the value there; <c>[at, value]</c> in JSON.</summary>
[JsonConverter(typeof(CurvePointJson))]
public readonly record struct CurvePoint(double At, double Value);

/// <summary>
/// A number that depends on another, such as a climber's blood oxygen on the altitude: the data's
/// points, in order, joined by straight lines. Past its ends it keeps its end values. It's built
/// from + − × ÷ alone, so it gives the same digits everywhere
/// (docs/conventions/simulation-core.md → The same result everywhere).
/// </summary>
public sealed class Curve
{
    private readonly CurvePoint[] _points;

    public Curve(IReadOnlyList<CurvePoint> points)
    {
        if (points.Count == 0)
        {
            throw new ArgumentException("A curve needs a point at least");
        }
        for (var index = 1; index < points.Count; index++)
        {
            if (points[index].At <= points[index - 1].At)
            {
                throw new ArgumentException("A curve's points go in order, each further along than the one before");
            }
        }
        _points = [.. points];
    }

    /// <summary>Where its first point is.</summary>
    public double Start => _points[0].At;

    /// <summary>Where its last point is.</summary>
    public double End => _points[^1].At;

    public double At(double where)
    {
        var first = _points[0];
        if (where <= first.At)
        {
            return first.Value;
        }
        var below = first;
        foreach (var point in _points)
        {
            if (where <= point.At)
            {
                var share = (where - below.At) / (point.At - below.At);
                return below.Value + (point.Value - below.Value) * share;
            }
            below = point;
        }
        return _points[^1].Value;
    }
}

/// <summary>A <see cref="CurvePoint"/> as today's game writes it: <c>[at, value]</c>.</summary>
public sealed class CurvePointJson : JsonConverter<CurvePoint>
{
    public override CurvePoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var pair = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return pair is [var at, var value] ? new CurvePoint(at, value) : throw new JsonException("A curve's point is [at, value]");
    }

    public override void Write(Utf8JsonWriter writer, CurvePoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.At);
        writer.WriteNumberValue(value.Value);
        writer.WriteEndArray();
    }
}
