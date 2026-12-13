namespace Everest.Simulation;

/// <summary>One step's actions in a log: only steps where someone did something are kept.</summary>
public sealed record LoggedStep(int Step, IReadOnlyList<GameAction> Actions);

/// <summary>
/// What the players' climbers did, step by step. With its scenario it's a replay
/// (docs/conventions.md → Time and chance): played by a <see cref="HeadlessRunner"/>, it gives the
/// same expedition again, the agents steering their NPCs as they did (#212).
/// </summary>
public sealed class ActionLog : IActionSource
{
    private readonly OrderedDictionary<int, IReadOnlyList<GameAction>> _steps = [];

    public ActionLog(IEnumerable<LoggedStep>? logged = null)
    {
        foreach (var (step, actions) in logged ?? [])
        {
            Add(step, actions);
        }
    }

    public void Add(int step, IReadOnlyList<GameAction> actions)
    {
        if (actions.Count > 0)
        {
            _steps[step] = actions;
        }
    }

    public IReadOnlyList<GameAction> ActionsAt(int step) => _steps.TryGetValue(step, out var actions) ? actions : [];

    public IReadOnlyList<LoggedStep> Save() => [.. _steps.Select(entry => new LoggedStep(entry.Key, entry.Value))];
}
