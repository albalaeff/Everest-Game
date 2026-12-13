using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A climber's walking on a piece of ground, before the ropes slow it.</summary>
/// <param name="Speed">Along the ground, in m/s.</param>
/// <param name="Exertion">The share of their stride's power it takes: all of it where the power
/// holds them back, less where the fastest walk does.</param>
public readonly record struct WalkingStep(double Speed, double Exertion);

/// <summary>
/// What walking costs, and how fast it goes (docs/conventions/slope-physics.md → Walking and
/// falls): the energy each metre along the ground takes of each kilogram moved, by the steepness,
/// through the measured points, joined by straight lines over the sine; past the steepest measured,
/// each metre of height costs what it costs there, up to the steepest ground walked, up and down.
/// A climber goes as fast as their stride's share of the walking power pays for, but no faster than
/// the fastest walk: up a slope the power holds them back, down one and on the flat their footing.
/// Up a slope a stride pays the level's cost and a share of the climb's extra over it: all of it
/// as measured, less where the game eases the climb, so a slope never goes faster than the level.
/// </summary>
public sealed class Walking
{
    private readonly Curve _cost;
    private readonly double _steepest;

    /// <summary>What a metre costs on the level.</summary>
    private readonly double _level;

    private readonly double _power;
    private readonly double _fastest;
    private readonly double _uphillCostShare;

    public Walking(IReadOnlyList<GradientPoint> measured, double steepest, double power, double fastest, double uphillCostShare = 1)
    {
        _power = power;
        _fastest = fastest;
        _uphillCostShare = uphillCostShare;
        CurvePoint[] points = [.. measured.Select(point => new CurvePoint(Steepness.OfGradient(point.Gradient).Sine, point.Value))];
        _steepest = Steepness.OfDegrees(steepest).Sine;
        if (!(points.Length > 0 && points[0].At < 0 && points[^1].At > 0))
        {
            throw new ArgumentException("Walking needs its cost measured downhill and uphill");
        }
        var (first, last) = (points[0], points[^1]);
        if (!(-_steepest <= first.At && last.At <= _steepest))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The walking cost is measured past the steepest ground walked, {steepest}°"));
        }
        if (!(power > 0 && fastest > 0))
        {
            throw new ArgumentException("Walking needs a power and a fastest walk");
        }
        if (!(uphillCostShare > 0 && uphillCostShare <= 1))
        {
            throw new ArgumentException("Walking pays a share of the climb's extra cost, above nought and up to all of it");
        }
        _cost = new Curve(
        [
            .. first.At > -_steepest ? [ByHeight(first, -_steepest)] : Array.Empty<CurvePoint>(),
            .. points,
            .. last.At < _steepest ? [ByHeight(last, _steepest)] : Array.Empty<CurvePoint>(),
        ]);
        _level = _cost.At(0);
    }

    /// <summary>The cost at <paramref name="sine"/> of a metre of height costing what it does at
    /// <paramref name="point"/>.</summary>
    private static CurvePoint ByHeight(CurvePoint point, double sine) => new(sine, point.Value * sine / point.At);

    /// <summary>How fast a climber walks <paramref name="steepness"/> at <paramref name="stride"/> of
    /// a whole stride's power, and what of it that takes.</summary>
    public WalkingStep Step(Steepness steepness, double stride)
    {
        var bought = stride * _power / CostAt(steepness.Sine);
        if (bought <= _fastest)
        {
            return new WalkingStep(bought, 1);
        }
        return new WalkingStep(_fastest, _fastest / bought);
    }

    /// <summary>What a metre costs at <paramref name="sine"/>: up a slope, the level's and the share
    /// paid of the climb's extra over it; as measured on the level and down.</summary>
    private double CostAt(double sine)
    {
        var cost = _cost.At(sine);
        return sine > 0 ? _level + (cost - _level) * _uphillCostShare : cost;
    }

    /// <summary>Whether it's steeper up than anyone walks.</summary>
    public bool SteeperUp(Steepness steepness) => steepness.Sine > _steepest;

    /// <summary>Whether it's steeper down than anyone walks: a step onto it is a fall.</summary>
    public bool SteeperDown(Steepness steepness) => steepness.Sine < -_steepest;
}
