namespace Everest.Simulation.Testing;

/// <summary>
/// The ground as the hazards' and the jolts' tests have it: climbers standing where a test puts
/// them, clipped to a rope or on a ladder if it says so, as unsteady as it says, and the knocks,
/// deaths and upsets the hazards and the jolts give them, standing in for the slope physics, which
/// the core's tests can't use, as today's <c>test-ground.ts</c> does. Only tests use it.
/// </summary>
public sealed class TestGround : IHazardGround, IJoltGround
{
    private readonly OrderedDictionary<string, double> _places = new(StringComparer.Ordinal);
    private readonly HashSet<string> _onRope = new(StringComparer.Ordinal);
    private readonly HashSet<string> _onLadders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _unsteady = new(StringComparer.Ordinal);

    /// <summary>The climbers, each where along the ground a test puts them, in its order.</summary>
    public TestGround(params (string Climber, double Along)[] places)
    {
        foreach (var (climber, along) in places)
        {
            _places[climber] = along;
        }
    }

    /// <summary>Each knock, in order: who, and on which step.</summary>
    public List<(string Climber, int Step)> Knocks { get; } = [];

    /// <summary>Each death, in order: who, and on which step.</summary>
    public List<(string Climber, int Step)> Kills { get; } = [];

    /// <summary>Each upset by a jolt, in order: who, and on which step (#197).</summary>
    public List<(string Climber, int Step)> Upsets { get; } = [];

    public IReadOnlyList<string> Climbers => [.. _places.Keys];

    public double Along(string climber) =>
        _places.TryGetValue(climber, out var along) ? along : throw new ArgumentException($"{climber} isn't on the test ground");

    public bool Clipped(string climber) => _onRope.Contains(climber);

    public void Knock(string climber, int step) => Knocks.Add((climber, step));

    public void Kill(string climber, int step) => Kills.Add((climber, step));

    /// <summary>Moves a climber to <paramref name="along"/>.</summary>
    public void Put(string climber, double along) => _places[climber] = along;

    /// <summary>Clips a climber to a rope.</summary>
    public void Clip(string climber) => _onRope.Add(climber);

    public bool OnALadder(string climber) => _onLadders.Contains(climber);

    /// <summary>How unsteady a climber is: 1, on the move where a slip can happen, unless a test
    /// says.</summary>
    public double Unsteadiness(string climber) => _unsteady.TryGetValue(climber, out var unsteadiness) ? unsteadiness : 1;

    public void Upset(string climber, int step) => Upsets.Add((climber, step));

    /// <summary>Puts a climber on a ladder.</summary>
    public void Onto(string climber) => _onLadders.Add(climber);

    /// <summary>Sets how unsteady a climber is from now on.</summary>
    public void Steady(string climber, double unsteadiness) => _unsteady[climber] = unsteadiness;
}
