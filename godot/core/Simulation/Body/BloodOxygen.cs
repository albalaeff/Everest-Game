namespace Everest.Simulation;

/// <summary>
/// What the air, and the oxygen a climber breathes, leave their body at an altitude: the altitude
/// it feels, the real one less what the oxygen buys; their SpO2 there; and the share of their
/// sea-level capacity left there, which falls in a straight line above the onset.
/// </summary>
public sealed class BloodOxygen
{
    private readonly BodyNumbers _numbers;
    private readonly Curve _saturation;

    public BloodOxygen(BodyNumbers numbers)
    {
        _numbers = numbers;
        _saturation = new Curve(numbers.Saturation);
    }

    /// <summary>The altitude the body feels at <paramref name="altitude"/> on <paramref name="flow"/>
    /// L/min, on the move or at rest: no lower than sea level.</summary>
    public double Felt(double altitude, double flow, bool moving)
    {
        var (onTheMove, resting) = _numbers.OxygenGain;
        return Math.Max(0, altitude - (moving ? onTheMove : resting) * flow);
    }

    /// <summary>SpO2 at an altitude the body feels, in %.</summary>
    public double Spo2(double felt) => _saturation.At(felt);

    /// <summary>The share of a climber's sea-level capacity left at an altitude the body feels, down
    /// to nothing.</summary>
    public double Capacity(double felt)
    {
        var (onset, decline) = _numbers.Capacity;
        var thousands = Math.Max(0, felt - onset) / 1000;
        return Math.Max(0, 1 - (decline / 100) * thousands);
    }
}
