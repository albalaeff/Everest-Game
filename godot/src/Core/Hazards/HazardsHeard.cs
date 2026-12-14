using System.Collections.Generic;
using System.Linq;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>A hazard of the route heard to go (#371): its zone, its kind, and whether it begins to go
/// or comes down.</summary>
public readonly record struct HazardGoing(string Zone, HazardKind Kind, bool Falling);

/// <summary>
/// The route's hazards as they're heard to go (#371, today's `HazardsHeard` in
/// src/rendering3d/hazards-heard.ts): each warning once, as it begins, a serac's crack or a slab's;
/// its fall as what falls breaks off (<see cref="Warning.Breaks"/>) or, where nothing breaks off
/// first, as it comes down (a <see cref="Strike"/>); a zone come down with no warning heard, at once.
/// Its clock is the game's steps, as the picture's is, so the fall is heard as the game's breaks.
/// What came down before the picture opened isn't heard.
/// </summary>
public sealed class HazardsHeard
{
    private readonly Dictionary<string, Told> _told = [];
    private int? _struck;

    /// <summary>What's new to hear among <paramref name="warnings"/> and
    /// <paramref name="strikes"/>, the frame having taken <paramref name="taken"/> steps.</summary>
    public IReadOnlyList<HazardGoing> Hear(IReadOnlyList<Warning> warnings, IReadOnlyList<Strike> strikes, int taken)
    {
        var heard = new List<HazardGoing>();
        var live = new HashSet<string>();
        foreach (var (zone, kind, began, breaks, _) in warnings)
        {
            var key = $"{zone}@{began}";
            live.Add(key);
            if (!_told.TryGetValue(key, out var told))
            {
                told = new Told();
                _told[key] = told;
                heard.Add(new HazardGoing(zone, kind, false));
            }
            else
            {
                told.Since += taken;
            }
            if (!told.Fell && breaks is { } broke && told.Since >= broke - began)
            {
                told.Fell = true;
                heard.Add(new HazardGoing(zone, kind, true));
            }
        }
        foreach (var strike in strikes.Skip(_struck ?? strikes.Count))
        {
            var warned = _told.Where(pair => pair.Key.StartsWith($"{strike.Zone}@", System.StringComparison.Ordinal)).ToList();
            var waiting = warned.FirstOrDefault(pair => !pair.Value.Fell);
            if (waiting.Value is { } still)
            {
                still.Fell = true;
            }
            if (waiting.Value is not null || warned.Count == 0)
            {
                heard.Add(new HazardGoing(strike.Zone, strike.Kind, true));
            }
        }
        _struck = strikes.Count;
        foreach (var key in _told.Keys.Where(key => !live.Contains(key)).ToList())
        {
            _told.Remove(key);
        }
        return heard;
    }

    /// <summary>A warning heard: the steps since, and whether its fall has been heard too.</summary>
    private sealed class Told
    {
        public int Since { get; set; }

        public bool Fell { get; set; }
    }
}
