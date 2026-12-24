namespace Everest.Physics;

/// <summary>Ordinary walking in m/s before snow. A slow step keeps its full speed.
/// Above the reference retain a share of the excess so slope, technique and gait still matter.</summary>
public sealed record TravelPace(double Ground, double Excess)
{
    public double Walking(double speed) =>
        speed <= Ground ? speed : Ground + (speed - Ground) * Excess;
}
