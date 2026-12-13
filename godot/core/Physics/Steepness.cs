using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A point of a curve by steepness: an angle in degrees, uphill positive, and the value
/// there; <c>[degrees, value]</c> in JSON.</summary>
[JsonConverter(typeof(SteepnessPointJson))]
public readonly record struct SteepnessPoint(double Degrees, double Value);

/// <summary>A point of a curve by gradient: the rise over the run, uphill positive, and the value
/// there; <c>[gradient, value]</c> in JSON.</summary>
[JsonConverter(typeof(GradientPointJson))]
public readonly record struct GradientPoint(double Gradient, double Value);

/// <summary>
/// How steep a way over the ground is, as the sine of its angle: up is positive, down negative, a
/// wall ±1. The data gives angles in degrees, as climbers and sources do, or gradients, as the
/// physiologists' treadmills do. An angle's sine is worked out here with <c>+ - * /</c> alone,
/// because each browser rounds <c>Math.sin</c> its own way (docs/conventions/simulation-core.md →
/// The same result everywhere).
/// </summary>
public sealed class Steepness
{
    /// <summary>Terms of the sine's series past the first: the last is below 10⁻¹⁸ at a wall.</summary>
    private const int Terms = 10;

    private Steepness(double sine) => Sine = sine;

    public double Sine { get; }

    public static Steepness OfDegrees(double degrees)
    {
        if (!(Math.Abs(degrees) <= 90))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{degrees}° is past the vertical"));
        }
        var angle = degrees * Math.PI / 180;
        var term = angle;
        var sine = angle;
        for (var power = 1; power <= Terms; power++)
        {
            term = -term * angle * angle / (2.0 * power * (2 * power + 1));
            sine += term;
        }
        return new Steepness(sine);
    }

    /// <summary>The steepness of a way <paramref name="across"/> and <paramref name="up"/> metres
    /// over the ground.</summary>
    public static Steepness OfWay(double across, double up)
    {
        var length = Math.Sqrt(across * across + up * up);
        if (length == 0)
        {
            throw new ArgumentException("A way of no length has no steepness");
        }
        return new Steepness(up / length);
    }

    /// <summary>The steepness of a gradient: <paramref name="gradient"/> metres up for each metre across.</summary>
    public static Steepness OfGradient(double gradient) => OfWay(1, gradient);

    /// <summary>The same way gone the other way: down what this goes up, and up what it goes down.</summary>
    public Steepness Reversed => new(-Sine);
}

/// <summary>
/// A number that depends on how steep the ground is, such as the slip chance: the data's points,
/// from the steepest down to the steepest up, joined by straight lines over the sine, a
/// <see cref="Curve"/> of the core. Past its ends it keeps its end values.
/// </summary>
public sealed class SteepnessCurve
{
    private readonly Curve _curve;

    public SteepnessCurve(IReadOnlyList<SteepnessPoint> points)
    {
        _curve = new Curve([.. points.Select(point => new CurvePoint(Steepness.OfDegrees(point.Degrees).Sine, point.Value))]);
    }

    public double At(Steepness steepness) => _curve.At(steepness.Sine);

    /// <summary>Whether it's steeper up than the curve's last point.</summary>
    public bool SteeperUp(Steepness steepness) => steepness.Sine > _curve.End;

    /// <summary>Whether it's steeper down than the curve's first point.</summary>
    public bool SteeperDown(Steepness steepness) => steepness.Sine < _curve.Start;
}

/// <summary>A <see cref="SteepnessPoint"/> as today's game writes it: <c>[degrees, value]</c>.</summary>
public sealed class SteepnessPointJson : JsonConverter<SteepnessPoint>
{
    public override SteepnessPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var pair = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return pair is [var degrees, var value]
            ? new SteepnessPoint(degrees, value)
            : throw new JsonException("A point by steepness is [degrees, value]");
    }

    public override void Write(Utf8JsonWriter writer, SteepnessPoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Degrees);
        writer.WriteNumberValue(value.Value);
        writer.WriteEndArray();
    }
}

/// <summary>A <see cref="GradientPoint"/> as today's game writes it: <c>[gradient, value]</c>.</summary>
public sealed class GradientPointJson : JsonConverter<GradientPoint>
{
    public override GradientPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var pair = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return pair is [var gradient, var value]
            ? new GradientPoint(gradient, value)
            : throw new JsonException("A point by gradient is [gradient, value]");
    }

    public override void Write(Utf8JsonWriter writer, GradientPoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Gradient);
        writer.WriteNumberValue(value.Value);
        writer.WriteEndArray();
    }
}
