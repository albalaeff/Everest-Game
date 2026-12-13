using Everest.Agents;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Content.Testing;

/// <summary>
/// A climber crossing a section headless, as a careful player would, on the footwork the Sherpa's
/// agent moves on (<c>Footwork</c>, #212): up the route or down it, the jumar's slide held, clipped in
/// wherever a rope is within reach, the cowstails across at the anchors one at a time, the ladders up
/// and down the walls, the steps of ice on its tools or down their ropes, the rest step on blue ice and
/// the crossings unless it's told not to, and back up its rope after a slip. At the lip of a ladder
/// that fell into its crevasse it stops and holds the haul, for whoever comes to haul it back up with
/// it (#228); at the end of a ladder someone else is on it waits its turn, one at a time on a ladder,
/// as the coach says (technique.one-on-a-ladder, #256). It writes down the ladders it climbs and the
/// faces of ice it goes up or down. Only tests use it.
/// </summary>
public sealed class Crossing
{
    /// <summary>How near a ladder's end along the ground it stands to be at its lip, in metres.</summary>
    private const double AtTheLip = 1;

    private readonly Expedition _expedition;
    private readonly SlopePhysics _physics;
    private readonly string _climber;
    private readonly RouteWay _way;
    private readonly Footwork _footwork;
    private string? _lastLadder;

    /// <param name="careful">Whether it takes the rest step on the ice and the crossings, or keeps its
    /// steady pace.</param>
    public Crossing(Expedition expedition, SlopePhysics physics, string climber, RouteWay way = RouteWay.Up, bool careful = true)
    {
        _expedition = expedition;
        _physics = physics;
        _climber = climber;
        _way = way;
        _footwork = new Footwork(physics, climber, careful);
    }

    /// <summary>The ladders climbed, in order.</summary>
    public List<string> LaddersClimbed { get; } = [];

    /// <summary>The faces with no ladder it went up or down on its tools, by their foot along the
    /// ground, in order.</summary>
    public List<double> FacesClimbed { get; } = [];

    /// <summary>One step of the crossing: what the walker does, then the expedition's step.</summary>
    public void Step()
    {
        var view = _physics.Climber(_climber);
        // A ladder once, however many times a slip off it puts the walker back on it.
        if (view.Ladder is not null && view.Ladder != _lastLadder && (LaddersClimbed.Count == 0 || LaddersClimbed[^1] != view.Ladder))
        {
            LaddersClimbed.Add(view.Ladder);
        }
        _lastLadder = view.Ladder;
        var afoot = !view.Falling && view.Ladder is null;
        var fallen = afoot && AtAFallenLadder();
        var waits = afoot && AtATakenLadder();
        var actions = _footwork.Actions(fallen || waits ? null : _way);
        if (_footwork.Face is { } face && (FacesClimbed.Count == 0 || FacesClimbed[^1] != face))
        {
            FacesClimbed.Add(face);
        }
        IReadOnlyList<GameAction> haul = fallen == view.HaulHeld ? [] : [new Haul(_climber, fallen)];
        _expedition.Advance([.. actions, .. haul]);
    }

    /// <summary>Steps until the climber is <paramref name="along"/> metres along the ground, or
    /// <paramref name="steps"/> have gone: whether they got there.</summary>
    public bool Until(double along, int steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            if (Reached(along))
            {
                return true;
            }
            Step();
        }
        return Reached(along);
    }

    /// <summary>Whether it stands at the lip of a ladder that's broken (#228).</summary>
    private bool AtAFallenLadder()
    {
        var along = _physics.Along(_climber);
        return _physics.Ladders.Any(id =>
            _physics.LadderCondition(id) == LadderCondition.Broken
            && _physics.Ladder(id).Any(end => Math.Abs(_physics.Terrain.Nearest(end).Along - along) <= AtTheLip));
    }

    /// <summary>Whether it stands at the end of a ladder its way goes onto, someone else on it (#256).</summary>
    private bool AtATakenLadder()
    {
        var along = _physics.Along(_climber);
        return _physics.Ladders.Any(id =>
        {
            var taken = _physics.Climbers.Any(other => other != _climber && _physics.Climber(other).Ladder == id);
            if (!taken)
            {
                return false;
            }
            var ends = _physics.Ladder(id).Select(end => _physics.Terrain.Nearest(end).Along).ToList();
            var onto = _way == RouteWay.Up ? ends.Min() : ends.Max();
            var ahead = _way == RouteWay.Up ? onto - along : along - onto;
            return Math.Abs(ahead) <= AtTheLip;
        });
    }

    /// <summary>Whether the climber is <paramref name="along"/> metres along the ground, or past it, the
    /// way they go.</summary>
    private bool Reached(double along)
    {
        var now = _physics.Along(_climber);
        return _way == RouteWay.Up ? now >= along : now <= along;
    }
}
