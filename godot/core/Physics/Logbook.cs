using System.Text.Json;
using System.Text.Json.Serialization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>One climber's page of the logbook, in the mountain's seconds, and the hours they arrived
/// or died at, as seconds since midnight, or none yet.</summary>
/// <param name="Unclipped">On the route with no cowstail on a rope; and of that,
/// <paramref name="Exposed"/>, where a slip was a fall: on blue ice, on a ladder across a crevasse,
/// or by one.</param>
/// <param name="UnderSeracs">Under the seracs; and of that, <paramref name="Stopped"/>, standing
/// still.</param>
/// <param name="Evacuated">The hour they were set down in the camp the section set off from, carried
/// down with a bone broken (#241): none yet, and missing from the saves of builds before it.</param>
public sealed record LogPage(
    string Id,
    double Unclipped,
    double Exposed,
    double UnderSeracs,
    double Stopped,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Arrived,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Died,
    double? Evacuated = null);

/// <summary>
/// The climb's logbook (#194), as a rule run after the physics in each step: for each climber, how
/// long they were unclipped on the route, and how long where a slip was a fall; how long they spent
/// under the seracs, and how long they stood still there; and the hours they arrived at the camp and
/// died at, or were set down in the camp they set off from, carried down hurt (#241). The debrief
/// reads it; the falls the rope caught are the physics' own. It only reads the physics and the
/// hazards, and keeps its own numbers, which a save keeps.
/// </summary>
/// <param name="stretch">Where on the section the logbook counts: from where the route needs a rope
/// to the camp it ends at. TypeScript's <c>LoggedStretch</c>.</param>
/// <param name="base">How far along the ground the camp the section sets off from reaches, where a
/// climber who can't walk is carried down to (#241): none where the section has no such
/// camp.</param>
public sealed class Logbook(
    SlopePhysics physics,
    ObjectiveHazards hazards,
    MountainClock clock,
    Stretch stretch,
    double? @base = null) : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "logbook";

    /// <summary>How far from a crevasse's ladder an unclipped climber is where a slip is a
    /// fall.</summary>
    public const double ByACrevasse = 3;

    private OrderedDictionary<string, LogPage> _pages = new(StringComparer.Ordinal);

    public string Name => RuleName;

    /// <summary>A scenario's start state: an empty page for each climber.</summary>
    public static JsonElement StartState(IReadOnlyList<string> climbers) =>
        JsonState.From(new LogbookSave([.. climbers.Select(id => new LogPage(id, 0, 0, 0, 0, null, null))]));

    /// <summary>A climber's page.</summary>
    public LogPage Page(string id) =>
        _pages.TryGetValue(id, out var page)
            ? page
            : throw new ArgumentException($"{id} has no page in the logbook");

    public void Load(JsonElement state)
    {
        var pages = new OrderedDictionary<string, LogPage>(StringComparer.Ordinal);
        foreach (var page in JsonState.To<LogbookSave>(state).Pages)
        {
            pages[page.Id] = page;
        }
        _pages = pages;
    }

    public JsonElement Save() => JsonState.From(new LogbookSave([.. _pages.Values]));

    public void Advance(Moment moment) => Advance();

    /// <summary>Writes a step on every page.</summary>
    public void Advance()
    {
        var seconds = clock.SecondsAStep;
        var hour = clock.TimeOfDay;
        for (var index = 0; index < _pages.Count; index += 1)
        {
            _pages.SetAt(index, Write(_pages.GetAt(index).Value, seconds, hour));
        }
    }

    /// <summary>A climber's page after a step of <paramref name="seconds"/>, at
    /// <paramref name="hour"/>.</summary>
    private LogPage Write(LogPage page, double seconds, double hour)
    {
        if (page.Died is not null || page.Evacuated is not null)
        {
            return page;
        }
        var view = physics.Climber(page.Id);
        if (view.Dead)
        {
            return page with { Died = hour };
        }
        var along = physics.Along(page.Id);
        if (@base is { } reach && view.Down && along <= reach)
        {
            // Set down in the camp they set off from: the evacuation is over.
            return page with { Evacuated = hour };
        }
        // Arrival closes the exposure tally. The climber can still continue from camp.
        if (page.Arrived is not null)
        {
            return page;
        }
        if (along >= stretch.To)
        {
            return page with { Arrived = hour };
        }
        if (along < stretch.From)
        {
            return page;
        }
        var clipped = view.First is not null || view.Second is not null;
        var exposed = !clipped && Exposed(along, view);
        var underSeracs = hazards.Zones.Any(
            zone => zone.Kind == HazardKind.Serac && along >= zone.From && along <= zone.To);
        // A passenger follows the carrier's movement and is only stopped when the carrier is.
        var traveller = underSeracs && view.CarriedBy is { } carrier ? physics.Climber(carrier) : view;
        return page with
        {
            Unclipped = page.Unclipped + (clipped ? 0 : seconds),
            Exposed = page.Exposed + (exposed ? seconds : 0),
            UnderSeracs = page.UnderSeracs + (underSeracs ? seconds : 0),
            Stopped = page.Stopped + (underSeracs && !traveller.Moving && !traveller.Falling ? seconds : 0),
        };
    }

    /// <summary>Whether a climber at <paramref name="along"/> is where a slip is a fall: on blue ice,
    /// or on a ladder across a crevasse or by one.</summary>
    private bool Exposed(double along, ClimberView view)
    {
        if (physics.Ice.Any(ice => along >= ice.From && along <= ice.To))
        {
            return true;
        }
        return physics.Ladders.Any(id =>
        {
            var shape = physics.Ladder(id);
            if (shape.Count < 2)
            {
                return false;
            }
            var (start, end) = (shape[0], shape[1]);
            var across = Math.Abs(end.Y - start.Y) < Math.Abs(end.X - start.X);
            bool Near(Point point)
            {
                var x = point.X - view.X;
                var y = point.Y - view.Y;
                return Math.Sqrt(x * x + y * y) <= ByACrevasse;
            }
            return across && (view.Ladder == id || Near(start) || Near(end));
        });
    }

    /// <summary>The logbook's whole state, as saves keep it.</summary>
    private sealed record LogbookSave(IReadOnlyList<LogPage> Pages);
}
