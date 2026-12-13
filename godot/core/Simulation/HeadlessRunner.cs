namespace Everest.Simulation;

/// <summary>Who acts when nobody is at the keys: a recorded log, or a scripted strategy (#47).</summary>
public interface IActionSource
{
    /// <summary>The actions of this step. A strategy reads the rules it was built with to choose them.</summary>
    IReadOnlyList<GameAction> ActionsAt(int step);
}

/// <summary>
/// Plays an expedition with no screen and no pacing, each step right after the last, for tests,
/// replays and the balance runner's thousands of expeditions (#47).
/// </summary>
public sealed class HeadlessRunner(Expedition expedition, IActionSource source)
{
    /// <summary>Plays at most <paramref name="steps"/> steps, stopping once <paramref name="over"/>
    /// says so; returns how many it played.</summary>
    public int Play(int steps, Func<bool>? over = null)
    {
        var played = 0;
        while (played < steps && !(over?.Invoke() ?? false))
        {
            expedition.Advance(source.ActionsAt(expedition.Step));
            played += 1;
        }
        return played;
    }
}
