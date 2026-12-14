using System.Collections.Generic;
using System.Linq;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>A hazard the picture shows going (#315): its key, the zone, its kind, the step it began
/// to on, the step what falls breaks off on (the step it began on where nothing falls from above),
/// and the step it comes down on, all the expedition's steps; whether it came down before the
/// picture saw it begin, and the climbers it came down on, once it has.</summary>
public sealed record HazardShown(string Key, string Zone, HazardKind Kind, int Began, int Breaks, int Comes, bool Unwarned = false)
{
    public IReadOnlyList<string> Under { get; init; } = [];
}

/// <summary>What's new for the picture to show this frame: hazards that began to go (or came down
/// unwarned), and what came down before the picture began, to lay as it lies.</summary>
public sealed record HazardsNew(IReadOnlyList<HazardShown> Going, IReadOnlyList<Strike> Settled);

/// <summary>
/// The route's hazards as the picture follows them (#315), from the core's (`ObjectiveHazards`): each
/// warning once, as it begins, with the steps it breaks off and comes down on; a zone that comes down
/// with no warning seen, at once, as one that began and came down on that step; and the strikes there
/// were before the picture began, which it lays as they lie rather than shows falling. A climb begun
/// over (<see cref="Forget"/>) starts it afresh. It holds only which it has seen.
/// </summary>
public sealed class HazardsSeen
{
    private readonly HashSet<string> _seen = [];
    private readonly Dictionary<string, HazardShown> _waiting = [];
    private int? _struck;

    /// <summary>What's new among <paramref name="warnings"/> and <paramref name="strikes"/>, as
    /// the core has them now.</summary>
    public HazardsNew Follow(IReadOnlyList<Warning> warnings, IReadOnlyList<Strike> strikes)
    {
        if (_struck is null)
        {
            _struck = strikes.Count;
            foreach (var warning in warnings)
            {
                // Begun before the picture opened: shown from where it is.
                _seen.Add(Key(warning.Zone, warning.Began));
            }
            var settled = strikes.ToList();
            var going = warnings.Select(Shown).ToList();
            foreach (var shown in going)
            {
                _waiting[shown.Zone] = shown;
            }
            return new HazardsNew(going, settled);
        }
        var started = new List<HazardShown>();
        foreach (var warning in warnings)
        {
            var key = Key(warning.Zone, warning.Began);
            if (_seen.Add(key))
            {
                var shown = Shown(warning);
                started.Add(shown);
                _waiting[warning.Zone] = shown;
            }
        }
        foreach (var strike in strikes.Skip(_struck.Value))
        {
            if (_waiting.Remove(strike.Zone))
            {
                continue;
            }
            started.Add(new HazardShown(Key(strike.Zone, strike.Step), strike.Zone, strike.Kind, strike.Step, strike.Step, strike.Step, true)
            {
                Under = strike.Climbers,
            });
        }
        _struck = strikes.Count;
        return new HazardsNew(started, []);
    }

    /// <summary>Starts afresh, as for a climb begun over: what it sees next is all new, and the
    /// strikes there are then are laid as they lie.</summary>
    public void Forget()
    {
        _seen.Clear();
        _waiting.Clear();
        _struck = null;
    }

    private static HazardShown Shown(Warning warning) =>
        new(Key(warning.Zone, warning.Began), warning.Zone, warning.Kind, warning.Began, warning.Breaks ?? warning.Began, warning.Comes);

    private static string Key(string zone, int began) => $"{zone}@{began}";
}
