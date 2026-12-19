namespace Everest.Physics;

/// <summary>Ordinary foot travel on the drawn route, in m/s before the snow takes its share.
/// Above a comfortable speed retain a share of the excess, so technique, slope, load and gait
/// still matter. A climber already going slowly keeps their full step.</summary>
public sealed record TravelPace(double Ground, double Across, double Upright, double Ice, double Excess)
{
    public double Walking(double speed) => At(speed, Ground);

    public double Ladder(double speed, Steepness slope) =>
        At(speed, Across + (Upright - Across) * Math.Abs(slope.Sine));

    public double Climbing(double speed) => At(speed, Ice);

    private double At(double speed, double comfortable) =>
        speed <= comfortable ? speed : comfortable + (speed - comfortable) * Excess;
}
