using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Debrief;

/// <summary>A place on the route, by its id in content/route/: a camp or a part of the section, and
/// its stretch of the ground, in metres along it.</summary>
public sealed record RoutePlace(string Id, bool Camp, double From, double To)
{
    public double Length => To - From;
}

/// <summary>
/// The route's places as the debrief and the banner name them (docs/design/godot-interface.md → A
/// place reached): the parts of the section the sources name, end to end, and its camps, the first at
/// its foot and the last at its top. A climber is at a camp inside its stretch, and in a part
/// elsewhere; the ground the first camp stands on (the moraine round Base Camp) is that camp's.
/// </summary>
public sealed class RoutePlaces
{
    public RoutePlaces(IEnumerable<RoutePlace> parts, IEnumerable<RoutePlace> camps)
    {
        Parts = [.. parts.OrderBy(part => part.From)];
        Camps = [.. camps.OrderBy(camp => camp.From)];
        if (Parts.Count == 0 || Camps.Count == 0)
        {
            throw new ArgumentException("A route's places need a part and a camp");
        }
    }

    /// <summary>The parts, in order up the route.</summary>
    public IReadOnlyList<RoutePlace> Parts { get; }

    /// <summary>The camps, in order up the route.</summary>
    public IReadOnlyList<RoutePlace> Camps { get; }

    /// <summary>Where the route starts and ends, along the ground.</summary>
    public double Start => Math.Min(Parts[0].From, Camps[0].From);

    public double End => Math.Max(Parts[^1].To, Camps[^1].To);

    /// <summary>The camp the climb is bound for, at the route's top.</summary>
    public RoutePlace Destination => Camps[^1];

    /// <summary>The part a climber <paramref name="along"/> the ground is in: the last below them,
    /// the first before the route begins.</summary>
    public RoutePlace PartAt(double along) => Parts.LastOrDefault(part => part.From <= along) ?? Parts[0];

    /// <summary>The place a climber <paramref name="along"/> the ground is at, as a banner names it: a
    /// camp in its stretch, or the part they're in, the first camp's for the ground it stands on.</summary>
    public RoutePlace At(double along)
    {
        if (Camps.FirstOrDefault(camp => camp.From <= along && along <= camp.To) is { } camp)
        {
            return camp;
        }
        var part = PartAt(along);
        var first = Camps[0];
        return part.From <= first.To && first.From <= part.To && part.From <= first.From + 1e-9 ? first : part;
    }

    /// <summary>How much of the route a climber <paramref name="along"/> the ground has behind them, 0 to 1.</summary>
    public double Share(double along) => Math.Clamp((along - Start) / Math.Max(1e-9, End - Start), 0, 1);
}

/// <summary>
/// Which place a banner names, frame by frame (docs/design/godot-interface.md → A place reached): the
/// place a climb starts or resumes at, once, and then each place reached for the first time, up the
/// route or anywhere a god mode puts the climber; never one already named, so walking back down
/// says nothing.
/// </summary>
public sealed class PlaceWatch(RoutePlaces places)
{
    private readonly HashSet<string> _named = new(StringComparer.Ordinal);
    private bool _started;

    /// <summary>The place to name now, for a climber <paramref name="along"/> the ground, if any.</summary>
    public RoutePlace? Frame(double along)
    {
        var here = places.At(along);
        if (!_started)
        {
            _started = true;
            // Those already behind them on a climb resumed aren't named as they're left.
            foreach (var place in places.Parts.Concat(places.Camps).Where(place => place.From <= along))
            {
                _named.Add(place.Id);
            }
            _named.Add(here.Id);
            return here;
        }
        return _named.Add(here.Id) ? here : null;
    }

    /// <summary>A new climb: nothing named on it yet.</summary>
    public void Reset()
    {
        _named.Clear();
        _started = false;
    }
}
