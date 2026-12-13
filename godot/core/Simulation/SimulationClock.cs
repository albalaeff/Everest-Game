namespace Everest.Simulation;

/// <summary>
/// The simulation's time, and the one thing it knows of time: a count of fixed steps. Twenty a
/// second is far too short to notice, so the game plays in real time, and a rule scales its rates
/// by <see cref="StepSeconds"/>. The step is the engine's own number, not the mountain's, so it
/// lives here and not in the content data (docs/conventions/simulation-core.md).
/// </summary>
public sealed class SimulationClock(int steps = 0)
{
    public const int StepsPerSecond = 20;
    public const double StepSeconds = 1.0 / StepsPerSecond;

    private int _steps = steps;

    public int Step => _steps;

    /// <summary>The seconds played, from the count, so that they never drift.</summary>
    public double Seconds => (double)_steps / StepsPerSecond;

    public void Tick() => _steps += 1;
}
