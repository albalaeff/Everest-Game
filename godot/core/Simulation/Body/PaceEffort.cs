namespace Everest.Simulation;

/// <summary>
/// How fast a climber's steps tire them, by the work they do against the steady pace's up a
/// slope: a pace's speed times the share of their stride's power their steps take. Up a slope
/// they take all of it, and each pace tires them at its own rate; down one, or on the flat, their
/// footing holds them back, and the less of their power their steps take, the less they tire, down
/// to nothing standing. Between the paces it goes in straight lines.
/// </summary>
public sealed class PaceEffort
{
    private readonly Curve _curve;

    /// <summary><paramref name="paces"/> has every pace in it, as <see cref="BodyNumbers.Paces"/>
    /// does.</summary>
    public PaceEffort(IReadOnlyDictionary<Gait, PaceNumbers> paces)
    {
        var points = Enum.GetValues<Gait>().Select(gait => new CurvePoint(paces[gait].Speed, paces[gait].Effort)).ToList();
        if (points.Any(point => !(point.At > 0 && point.Value > 0)))
        {
            throw new ArgumentException("Each pace needs a speed and an effort");
        }
        _curve = new Curve([new CurvePoint(0, 0), .. points.OrderBy(point => point.At)]);
    }

    /// <summary>How many times faster than at the steady pace up a slope a climber tires, at
    /// <paramref name="pace"/>, their steps taking <paramref name="exertion"/> of its power.</summary>
    public double At(PaceNumbers pace, double exertion) => _curve.At(pace.Speed * exertion);
}
