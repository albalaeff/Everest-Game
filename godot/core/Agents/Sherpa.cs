using System.Text.Json;
using System.Text.Json.Serialization;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Agents;

/// <summary>
/// A Sherpa who guides his clients through a section (#212), as a client's own Sherpa does in the
/// Icefall (<c>technique.sherpa-leads</c>, <c>technique.personal-sherpa</c>): an agent of the core,
/// steering his climber through the same door as a player (<see cref="IRule.Act"/>), on the footwork of
/// a careful climber (<see cref="Footwork"/>), always clipped in and taking the rest step where a slip
/// is likeliest.
///
/// He waits until a client sets off, then leads, <c>Lead</c> metres ahead of the first of them, and
/// waits for the last once they're <c>Wait</c> behind; one who goes ahead of him he follows,
/// <c>Behind</c> metres back, until they stand still for <c>Pass</c> of the mountain's seconds, and he
/// goes past them on the rope to lead again (#197). He never stands where the ice falls: not in a
/// hazard's zone, on blue ice or on a ladder, but goes on to safe ground. He crosses each ladder first
/// and holds its line taut from its far end until his clients behind are across (the haul, held with
/// nobody to haul, steadies it), and never steps onto a ladder someone's on or that's broken. A ladder
/// that broke and fell into its crevasse where his clients are he goes to the lip of on his side, and
/// holds its rope there to haul it back up with them, at either lip, until it's set back (#228):
/// nobody else will. A client hanging on the rope he goes to, and hauls out from the ground within
/// reach of where they'd come up; then he waits with them on the nearest safe ground for <c>Rest</c>
/// of the mountain's seconds, or until they go on. A hazard going over him he backs out from under. In
/// the camp the section ends at, he stops. The same hazards threaten him as anyone.
///
/// A client who lies hurt comes before all of it (#241). One who can't walk, a bone broken, he goes
/// to: along the route, and across the glacier to them where they lie off the trail (#338), his
/// cowstails off where the rope would hold him back; or, where they lie in a crevasse, to the edge
/// over them, where he builds an anchor from his rescue kit and goes down the rope. He treats what he
/// finds, the tourniquet first, then the splint; goes back up and hauls them out; takes them on his
/// back, and carries them down the route to Base Camp, where he sets them down. A sprain he wraps,
/// where the client stands still by the route. Otherwise he walks the trail's middle, and back onto
/// it first, from wherever across the glacier he is.
/// </summary>
public sealed class Sherpa : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "sherpa";

    /// <summary>How near a spot along the ground he stands to be at it, and how near a ladder's end ahead
    /// he waits when he can't step onto it, in metres.</summary>
    private const double At = 0.3;
    private const double AtLadder = 0.6;

    /// <summary>How far past the nearer end of a hazard's stretch going over him he backs off, and how far
    /// short of the far end of the camp he stops, in metres.</summary>
    private const double Clear = 1;
    private const double ShortOfTheEnd = 2;

    /// <summary>How far behind him a client counts as level with him, in metres; and how near two lengths
    /// are to be the same.</summary>
    private const double Level = 0.5;
    private const double Exact = 1e-6;

    /// <summary>The share of the rescue's reach he comes within of a casualty before he kneels: well
    /// within it, so the work begins where he stops.</summary>
    private const double WellWithin = 0.8;

    private readonly SherpaSettings _settings;
    private readonly SlopePhysics _physics;
    private readonly ISherpaHazards _hazards;
    private readonly ISherpaClock _clock;
    private readonly Dictionary<string, IReadOnlyList<double>> _ladderEnds = new(StringComparer.Ordinal);
    private SherpaSave? _state;
    private Footwork? _footwork;

    public Sherpa(SherpaSettings settings, SlopePhysics physics, ISherpaHazards hazards, ISherpaClock clock)
    {
        _settings = settings;
        _physics = physics;
        _hazards = hazards;
        _clock = clock;
    }

    /// <summary>A Sherpa who reads the mountain's own hazards and clock, as the game's (#399).</summary>
    public Sherpa(SherpaSettings settings, SlopePhysics physics, ObjectiveHazards hazards, MountainClock clock)
        : this(settings, physics, new SherpaHazards(hazards), new SherpaClock(clock))
    {
    }

    public string Name => RuleName;

    /// <summary>When the client holds back at rope-team spacing, lead far enough into camp for
    /// them to cross its boundary. Climbs without that spacing stop at the edge as before.</summary>
    public bool KeepLeadInCamp { get; set; }

    /// <summary>A scenario's start state for a Sherpa: standing, nobody set off yet.</summary>
    public static JsonElement StartState(SherpaStart start) => JsonState.From(Started(start));

    /// <summary>What he's doing, for his voice and the picture.</summary>
    public SherpaView View
    {
        get
        {
            var state = Loaded;
            var ends = state.Rest?.Until;
            return new SherpaView(
                state.Climber,
                state.Doing,
                state.Client,
                state.Holding ? state.Ladder : null,
                ends is { } until ? Math.Max(0, until - _clock.Elapsed) : null);
        }
    }

    /// <summary>Takes the climb afresh from where he stands, between steps, as if he'd just come there: his
    /// footwork and his plans as a scenario starts him, and the clients who've set off: the god
    /// mode's, once it has put him or them somewhere else (#245).</summary>
    public void Afresh()
    {
        var state = Loaded;
        var fresh = Started(new SherpaStart(state.Climber, state.Clients, state.Arrival, state.Base));
        LoadSave(fresh with { SetOff = state.SetOff });
    }

    public void Load(JsonElement state) => LoadSave(JsonState.To<SherpaSave>(state));

    public JsonElement Save() => JsonState.From(Loaded with { Footwork = Steps.Save() });

    /// <summary>What his climber does this step, from where everyone stands after the last.</summary>
    public IReadOnlyList<GameAction> Act()
    {
        var climber = Loaded.Climber;
        var me = _physics.Climber(climber);
        if (me.Dead)
        {
            return [];
        }
        NoticeSetOff();
        var along = _physics.Along(climber);
        NoticeLadder(me, along);
        NoticeStill(along);
        var plan = PlanOf(me, along);
        _state = Loaded with { Doing = plan.Doing, Client = plan.Client, Walking = plan.Way is not null };
        // Off the route, on a rescue line or in a crevasse, the key is his plan's own (#241).
        var moves = plan.Key is { } key ? Steps.Hold(key) : Steps.Actions(plan.Way);
        // He holds a haul from the ground, never out on a ladder's rungs (#256).
        var held = plan.Haul && me.Ladder is null;
        IReadOnlyList<GameAction> haul = held == me.HaulHeld ? [] : [new Haul(climber, held)];
        return [.. moves, .. haul, .. AcrossTo(me, plan.Side ?? 0)];
    }

    IReadOnlyList<GameAction> IRule.Act(Moment moment) => Act();

    public void Advance()
    {
    }

    void IRule.Advance(Moment moment) => Advance();

    /// <summary>The save a scenario starts him with.</summary>
    private static SherpaSave Started(SherpaStart start)
    {
        if (start.Clients.Contains(start.Climber, StringComparer.Ordinal))
        {
            throw new ArgumentException($"{start.Climber} can't guide himself");
        }
        if (!(start.Arrival.From < start.Arrival.To))
        {
            throw new ArgumentException("The camp he guides his clients to has no stretch");
        }
        return new SherpaSave(
            start.Climber,
            start.Clients,
            start.Arrival,
            start.Base,
            Footwork.Standing,
            [],
            SherpaDoing.Waiting,
            Client: null,
            Walking: false,
            Ladder: null,
            Holding: false,
            Rescue: null,
            Rest: null);
    }

    private void LoadSave(SherpaSave save)
    {
        _state = save;
        _footwork = new Footwork(_physics, save.Climber, true, save.Footwork);
        _ladderEnds.Clear();
    }

    /// <summary>
    /// His walk across the glacier to <paramref name="side"/> (#338): straight across, his walk along the
    /// ground held till he's there, and still once he is; his cowstails off where the rope he's clipped
    /// to holds him back short of it. Each step it's on he says where to, as the one he walks to may
    /// move.
    /// </summary>
    private IReadOnlyList<GameAction> AcrossTo(ClimberView me, double side)
    {
        var climber = Loaded.Climber;
        var gap = side - me.Side;
        var share = gap > Exact ? 1 : gap < -Exact ? -1 : 0;
        if (share == 0)
        {
            return me.Across == 0 ? [] : [new Across(climber, share, side)];
        }
        var walk = new Across(climber, share, side);
        if (me.HeldBack != HeldBack.Cowstail)
        {
            return [walk];
        }
        var moves = new List<GameAction> { walk };
        if (me.First is not null)
        {
            moves.Add(new Unclip(climber, Cowstail.First));
        }
        if (me.Second is not null)
        {
            moves.Add(new Unclip(climber, Cowstail.Second));
        }
        return moves;
    }

    /// <summary>Each client seen moving for the first time has set off.</summary>
    private void NoticeSetOff()
    {
        var state = Loaded;
        var now = state.Clients
            .Where(id => state.SetOff.Contains(id, StringComparer.Ordinal) || _physics.Climber(id).Moving)
            .ToList();
        if (now.Count != state.SetOff.Count)
        {
            _state = state with { SetOff = now };
        }
    }

    /// <summary>How long the client furthest ahead of him has stood still, on their feet off a ladder: since
    /// when, while they do.</summary>
    private void NoticeStill(double along)
    {
        var state = Loaded;
        string? first = null;
        foreach (var id in state.SetOff.Where(id => !_physics.Climber(id).Dead))
        {
            if (first is null || _physics.Along(id) > _physics.Along(first))
            {
                first = id;
            }
        }
        var view = first is null ? null : _physics.Climber(first);
        var ahead = first is null ? 0 : _physics.Along(first) - along;
        var still = view is not null && ahead > Level && !view.Moving && OnTheGround(view);
        double? since = still ? (state.StillSince.Since ?? _clock.Elapsed) : null;
        if (since != state.StillSince.Since)
        {
            _state = state with { StillSince = new StillSlot(since) };
        }
    }

    /// <summary>The ladder he's on; stepping off one, he holds its line for whoever is still to cross.</summary>
    private void NoticeLadder(ClimberView me, double along)
    {
        var state = Loaded;
        if (me.Ladder is not null)
        {
            _state = state with { Ladder = me.Ladder, Holding = false };
            return;
        }
        if (state.Ladder is { } ladder && !state.Holding && !me.Falling)
        {
            var end = EndAt(ladder, along);
            _state = end is null ? state with { Ladder = null } : state with { Holding = true };
        }
    }

    /// <summary>What he does now, most pressing first.</summary>
    private Plan PlanOf(ClimberView me, double along) =>
        Casualty(me, along) ??
        Rescue(me, along) ??
        Rested(along) ??
        Retreat(along) ??
        Raise(me, along) ??
        Hold(along) ??
        Guide(me, along);

    /// <summary>A client hanging on the rope: to the ground within reach of where they can be hauled up
    /// from, nearest him, and the haul held there, or as near it as he can stand, a ladder that's
    /// down barring the last of the way, if that's within the haul's reach too (#239); none in
    /// reach, he stands where it's safe. Once they're on their feet again, the rest begins.</summary>
    private Plan? Rescue(ClimberView me, double along)
    {
        var state = Loaded;
        var hanging = state.Clients
            .Select(id => (Id: id, Points: _physics.HaulPoints(id)))
            .Where(client => client.Points.Count > 0)
            .Select(client => (client.Id, client.Points, Spot: HaulSpot(client.Points, along)))
            .OrderBy(client => Away(client.Spot, along))
            .ToList();
        if (hanging.Count == 0)
        {
            if (state.Rescue is { } rescue)
            {
                var view = _physics.Climber(rescue);
                var at = RestSpot(_physics.Along(rescue));
                _state = state with
                {
                    Rescue = null,
                    Rest = view.Dead || at is not { } spot ? null : new Rest(rescue, spot, null),
                };
            }
            return null;
        }
        var client = hanging[0];
        // A walk to the lip is still an approach. Only keep a pull already held for this
        // client. The key survives a save even though the physics' Hauling flag lasts one step.
        var pulling = me.HaulHeld && state.Doing == SherpaDoing.Rescuing && state.Client == client.Id;
        if (!pulling && client.Spot is { } target && SeracBetween(along, target) is { } ice)
        {
            return Retreat(along, ice);
        }
        _state = state with { Rescue = client.Id, Rest = null, Holding = false, Ladder = null };
        if (client.Spot is not { } haulFrom)
        {
            return new Plan(OnTheGround(me) ? null : Forward(me), false, SherpaDoing.Rescuing, client.Id);
        }
        var afoot = OnTheGround(me);
        if (AtHaulSpot(haulFrom, along) && afoot)
        {
            return new Plan(null, true, SherpaDoing.Rescuing, client.Id);
        }
        var way = Move(Toward(haulFrom, along), along);
        var here = _physics.Terrain.Point(along);
        var inReach = client.Points.Any(point => Within(point, here));
        return new Plan(way, way is null && afoot && inReach, SherpaDoing.Rescuing, client.Id);
    }

    /// <summary>Cracking ice across the walk to the haul point, even when he has just
    /// stepped clear. Get out from under ice over him before waiting short of any other.</summary>
    private HazardZone? SeracBetween(double along, double target)
    {
        HazardZone? across = null;
        foreach (var warning in _hazards.Warnings)
        {
            if (warning.Kind != HazardKind.Serac)
            {
                continue;
            }
            var ice = _hazards.Zones.FirstOrDefault(zone => zone.Id == warning.Zone)
                ?? _hazards.Events.FirstOrDefault(staged => staged.Id == warning.Zone);
            if (ice is null || Math.Min(along, target) > ice.To || Math.Max(along, target) < ice.From)
            {
                continue;
            }
            if (along >= ice.From && along <= ice.To)
            {
                return ice;
            }
            across = ice;
        }
        return across;
    }

    /// <summary>Whether he's where he hauls from, <paramref name="spot"/>: on it; or, at the lip of a step
    /// of ice, a lip's reach short of it, since a step nearer would take him down the step (#305).</summary>
    private bool AtHaulSpot(double spot, double along)
    {
        var wall = _physics.IceWall(Loaded.Climber);
        var atALip = wall is IceWallEnd.Lip or IceWallEnd.Rope;
        return Math.Abs(spot - along) <= (atALip ? AtLadder : At);
    }

    /// <summary>
    /// A client who lies hurt (#241), or the one on his back: what a rescuer does next for them.
    /// On his back: down the route to Base Camp, and the haul held there, standing, to set them
    /// down. In Base Camp, the evacuation is over, and he stays with them. A client who can't walk,
    /// or one with a sprain who stands still within his <c>Wait</c>: where the route reaches them, to
    /// them, and the haul held by them, which treats them and then takes one who can't walk onto
    /// his back; where it doesn't, the rope (<see cref="Stranded"/>). None with nobody hurt.
    /// </summary>
    private Plan? Casualty(ClimberView me, double along)
    {
        var state = Loaded;
        var home = state.Base ?? new SherpaStretch(0, 0);
        if (me.Carrying is { } carried)
        {
            if (along <= home.To - At && OnTheGround(me))
            {
                return new Plan(null, true, SherpaDoing.Carrying, carried);
            }
            return new Plan(Move(RouteWay.Down, along), false, SherpaDoing.Carrying, carried);
        }
        var hurt = state.Clients
            .Select(id => new Hurt(id, _physics.Climber(id), _physics.Along(id)))
            .Where(one => !one.View.Dead && one.View.CarriedBy is null)
            .Where(one =>
            {
                var sprained = _physics.AidDue(one.Id) is not null && !one.View.Moving && !one.View.Falling;
                return one.View.Down || (sprained && Math.Abs(one.Theirs - along) <= _settings.Wait);
            })
            .OrderBy(one => Math.Abs(one.Theirs - along))
            .ToList();
        var evacuated = hurt.Find(one => one.View.Down && one.Theirs <= home.To);
        var client = hurt.Find(one => !ReferenceEquals(one, evacuated));
        if (client is null)
        {
            return evacuated is null ? null : new Plan(null, false, SherpaDoing.Evacuated, evacuated.Id);
        }
        _state = state with { Rescue = null, Rest = null, Holding = false, Ladder = null };
        var (id, view, theirs) = (client.Id, client.View, client.Theirs);
        var spots = _physics.AnchorSpots(id);
        if (spots.Count > 0 || view.Hauled || me.OnLine is not null || _physics.DeadEnd(along))
        {
            return Stranded(me, along, id, theirs, spots);
        }
        // Where the route reaches them: to them, along the ground and then across the glacier to
        // wherever across it they lie (#338), and the haul held by them, where he stands.
        var reach = _settings.Aid * WellWithin;
        var here = _physics.Terrain.Point(along);
        var (x, y, across) = (view.X - here.X, view.Y - here.Y, view.Side - me.Side);
        var level = Math.Sqrt(x * x + y * y) <= reach;
        var near = Math.Sqrt(x * x + y * y + across * across) <= reach;
        var afoot = OnTheGround(me);
        if (near && afoot)
        {
            var lifting = _physics.AidDue(id) is null;
            var doing = lifting ? SherpaDoing.Carrying : SherpaDoing.Treating;
            return new Plan(null, true, doing, id, Side: me.Side);
        }
        if (level && afoot)
        {
            // Level with them, off the trail: across to them, the key let go.
            return new Plan(null, false, SherpaDoing.Reaching, id, Key: Direction.Stop, Side: view.Side);
        }
        return new Plan(level ? Forward(me) : Move(Toward(theirs, along), along), false, SherpaDoing.Reaching, id);
    }

    /// <summary>
    /// A client who lies where the route doesn't reach, a crevasse's floor or a ledge down its wall
    /// (#241). From the route: to the edge over them, on Base Camp's side where he can get there,
    /// and the haul held there, which builds the anchor and throws the rope down; then down it, the
    /// key straight down. Beside them: the haul held, for the first aid they're due; then back up
    /// the rope, the key straight up. At the anchor again, the haul held hauls them up to the edge.
    /// </summary>
    private Plan Stranded(ClimberView me, double along, string client, double theirs, IReadOnlyList<double> spots)
    {
        var treated = _physics.AidDue(client) is null;
        if (me.OnLine is not null)
        {
            // On the rope: down it to them, or back up it once they're treated.
            return new Plan(null, false, SherpaDoing.Reaching, client, Key: treated ? Direction.Up : Direction.Down);
        }
        if (_physics.DeadEnd(along) && OnTheGround(me))
        {
            // Down beside them, across the floor to where they lie (#338): the first aid, then the
            // rope back up, from the trail's middle, where it hangs.
            var kit = me.Gear.FirstAid == true;
            var side = _physics.Climber(client).Side;
            return treated || !kit
                ? new Plan(null, false, SherpaDoing.Reaching, client, Key: Direction.Up)
                : new Plan(null, true, SherpaDoing.Treating, client, Key: Direction.Stop, Side: side);
        }
        var line = _physics.Lines.FirstOrDefault(line =>
        {
            var reaches = (theirs - line.Top) * (line.Foot - line.Top) > 0 || Math.Abs(line.Foot - theirs) <= At;
            return spots.Contains(line.Top) || (_physics.Climber(client).Hauled && reaches);
        });
        var spot = line?.Top ?? AnchorSpot(along, theirs, spots);
        if (spot is not { } edge)
        {
            return new Plan(null, false, SherpaDoing.Reaching, client);
        }
        // At the edge, as near as a ladder that's down lets him stand: a lip's reach of it.
        if (Math.Abs(edge - along) > AtLadder || !OnTheGround(me))
        {
            var way = Move(Toward(edge, along), along);
            return new Plan(way, false, SherpaDoing.Reaching, client);
        }
        if (line is null || line.Built < 1)
        {
            return new Plan(null, true, SherpaDoing.Anchoring, client);
        }
        // The rope is down: to them, if they're still to treat and he has what it takes; else the
        // haul, which brings up whoever can be moved.
        var goesDown = !treated && me.Gear.FirstAid == true && !_physics.Climber(client).Hauled;
        return goesDown
            ? new Plan(null, false, SherpaDoing.Reaching, client, Key: Direction.Down)
            : new Plan(null, true, SherpaDoing.HaulingOut, client);
    }

    /// <summary>The edge he anchors a rescue line at, of those over a client who lies at
    /// <paramref name="theirs"/>: the one on Base Camp's side, unless a ladder that's down bars his way
    /// to it from where he is; none if there's none.</summary>
    private double? AnchorSpot(double along, double theirs, IReadOnlyList<double> spots)
    {
        double? lower = spots.Where(spot => spot < theirs).Select(spot => (double?)spot).FirstOrDefault();
        double? upper = spots.Where(spot => spot > theirs).Select(spot => (double?)spot).FirstOrDefault();
        var barred = along > theirs && _physics.Ladders.Any(id =>
        {
            var ends = Ends(id);
            var over = ends.Count >= 2 && ends[0] <= theirs && ends[1] >= theirs;
            return over && _physics.LadderCondition(id) == LadderCondition.Broken;
        });
        return barred ? (upper ?? lower) : (lower ?? upper);
    }

    /// <summary>With a client he pulled out: to the safe spot, and there until the rest is over, or until
    /// they go on without him, or away.</summary>
    private Plan? Rested(double along)
    {
        var state = Loaded;
        if (state.Rest is not { } rest)
        {
            return null;
        }
        var view = _physics.Climber(rest.Client);
        var theirs = _physics.Along(rest.Client);
        var over = rest.Until is { } until && _clock.Elapsed >= until;
        var gone =
            view.Dead ||
            Math.Abs(theirs - rest.At) > _settings.Wait ||
            theirs - along > _settings.Lead.Far;
        if (over || gone)
        {
            _state = state with { Rest = null };
            return null;
        }
        var seat = Seat(rest.At);
        if (Math.Abs(seat - along) > At)
        {
            return new Plan(Move(Toward(seat, along), along), false, SherpaDoing.Resting, rest.Client);
        }
        if (rest.Until is null && Math.Abs(theirs - rest.At) <= _settings.Lead.Near)
        {
            _state = state with { Rest = rest with { Until = _clock.Elapsed + _settings.Rest } };
        }
        return new Plan(null, false, SherpaDoing.Resting, rest.Client);
    }

    /// <summary>A hazard going over him: out from under its stretch to its nearer end, or, short of it,
    /// standing where he is.</summary>
    private Plan? Retreat(double along) => GoingOver(along) is { } stretch ? Retreat(along, stretch) : null;

    private Plan Retreat(double along, HazardZone stretch)
    {
        if (along < stretch.From || along > stretch.To)
        {
            return new Plan(null, false, SherpaDoing.Retreating, null);
        }
        var back = stretch.From - Clear;
        var on = stretch.To + Clear;
        var nearer = along - back <= on - along ? back : on;
        return new Plan(Move(Toward(nearer, along), along), false, SherpaDoing.Retreating, null);
    }

    /// <summary>A ladder down in its crevasse near him and a client (#228): to its lip on his side, and its
    /// rope held there, the haul, until it's set back; a client holding the haul at either lip
    /// hauls it up with him.</summary>
    private Plan? Raise(ClimberView me, double along)
    {
        if (FallenLip(along) is not { } lip)
        {
            return null;
        }
        if (Math.Abs(lip - along) <= AtLadder && OnTheGround(me))
        {
            return new Plan(null, true, SherpaDoing.Raising, null);
        }
        return new Plan(Move(Toward(lip, along), along), false, SherpaDoing.Raising, null);
    }

    /// <summary>The lip on his side of the nearest ladder that's down in its crevasse, within <c>Wait</c>
    /// of him, with a client who's set off and lives within <c>Wait</c> of it; none if there's
    /// none.</summary>
    private double? FallenLip(double along)
    {
        var setOff = Loaded.SetOff;
        var wait = _settings.Wait;
        double? nearest = null;
        foreach (var id in _physics.Ladders)
        {
            var ends = Ends(id);
            if (ends.Count < 2 || _physics.LadderCondition(id) != LadderCondition.Broken)
            {
                continue;
            }
            var (from, to) = (ends[0], ends[1]);
            double? lip = along <= from + AtLadder ? from : along >= to - AtLadder ? to : null;
            var clientNear = setOff.Any(client =>
            {
                var theirs = _physics.Along(client);
                return !_physics.Climber(client).Dead && Math.Min(Math.Abs(theirs - from), Math.Abs(theirs - to)) <= wait;
            });
            if (lip is { } found &&
                clientNear &&
                Math.Abs(found - along) <= wait &&
                (nearest is not { } best || Math.Abs(found - along) < Math.Abs(best - along)))
            {
                nearest = found;
            }
        }
        return nearest;
    }

    /// <summary>At the far end of the ladder he just crossed, its line held taut for the clients still to
    /// cross it, until they're over; not where the ice falls while they're still far behind.</summary>
    private Plan? Hold(double along)
    {
        var state = Loaded;
        if (state.Ladder is not { } ladder || !state.Holding)
        {
            return null;
        }
        var end = EndAt(ladder, along);
        var behind = end is null ? [] : Behind(ladder, end.Value);
        if (end is not { } at || behind.Count == 0)
        {
            _state = state with { Ladder = null, Holding = false };
            return null;
        }
        var nearest = behind[0];
        var on = _physics.Climber(nearest.Id).Ladder == ladder;
        var far = !on && Math.Abs(nearest.Along - at.Other) > _settings.Wait;
        if (far && !SafeAt(along))
        {
            _state = state with { Ladder = null, Holding = false };
            return null;
        }
        return new Plan(null, true, SherpaDoing.Holding, nearest.Id);
    }

    /// <summary>Leading, following, or waiting for the clients who've set off, on safe ground.</summary>
    private Plan Guide(ClimberView me, double along)
    {
        var state = Loaded;
        var (lead, behind, wait) = (_settings.Lead, _settings.Behind, _settings.Wait);
        var team = state.SetOff
            .Where(id => !_physics.Climber(id).Dead)
            .Select(id => (Id: id, Along: _physics.Along(id)))
            .OrderBy(one => one.Along)
            .ToList();
        Plan Stand(SherpaDoing doing, string? client) =>
            new(Safe(me, along) ? null : Forward(me), false, doing, client);
        if (team.Count == 0)
        {
            return Stand(SherpaDoing.Waiting, null);
        }
        var (last, first) = (team[0], team[^1]);
        if (along >= state.Arrival.To - ShortOfTheEnd)
        {
            return Stand(SherpaDoing.Arrived, null);
        }
        Plan Go(SherpaDoing doing) =>
            Move(RouteWay.Up, along) is null
                ? new Plan(null, false, SherpaDoing.Waiting, null)
                : new Plan(RouteWay.Up, false, doing, null);
        if (first.Along - along > Level)
        {
            // A client went ahead of him: he follows them, but never too far from the last.
            var ahead = first.Along - along;
            if (along - last.Along > wait)
            {
                return Stand(SherpaDoing.Waiting, last.Id);
            }
            var stillSince = state.StillSince.Since;
            var rested = stillSince is { } since && _clock.Elapsed - since >= _settings.Pass;
            if (rested && ahead <= behind.Far + Clear)
            {
                // They've stood a while: he goes past them on the rope, and leads again (#197).
                return Go(SherpaDoing.Passing);
            }
            if (ahead > behind.Far || (state.Walking && ahead > behind.Near))
            {
                return Go(SherpaDoing.Following);
            }
            return Stand(SherpaDoing.Following, null);
        }
        var gap = along - first.Along;
        if (along - last.Along > wait)
        {
            return Stand(SherpaDoing.Waiting, last.Id);
        }
        if (along >= state.Arrival.From + (KeepLeadInCamp ? lead.Near : 0))
        {
            return Stand(SherpaDoing.Arrived, null);
        }
        if (gap < lead.Near || (state.Walking && gap < lead.Far))
        {
            return Go(SherpaDoing.Leading);
        }
        return Stand(SherpaDoing.Leading, null);
    }

    /// <summary><paramref name="way"/>, unless it's barred right ahead of him on the ground: a ladder he'd
    /// step onto that's broken, or that someone's on; then none, and he waits at its end.</summary>
    private RouteWay? Move(RouteWay way, double along)
    {
        var state = Loaded;
        var (climber, clients) = (state.Climber, state.Clients);
        if (!OnTheGround(_physics.Climber(climber)))
        {
            return way;
        }
        var barred = _physics.Ladders.Any(id =>
        {
            var ends = Ends(id);
            var end = way == RouteWay.Up ? 0 : 1;
            if (end >= ends.Count)
            {
                return false;
            }
            var onto = ends[end];
            var ahead = way == RouteWay.Up ? onto - along : along - onto;
            if (ahead < -At || ahead > AtLadder)
            {
                return false;
            }
            var taken = clients.Any(client => client != climber && _physics.Climber(client).Ladder == id);
            return taken || _physics.LadderCondition(id) == LadderCondition.Broken;
        });
        return barred ? null : way;
    }

    /// <summary>Where he sits by a client resting at <paramref name="at"/>: a metre on up the route, where
    /// that's safe, or beside them.</summary>
    private double Seat(double at)
    {
        var on = at + Clear;
        return SafeAt(on) && Standable(on) ? on : at;
    }

    /// <summary>The clients who've still to cross a ladder he stands at the end of, nearest the ladder
    /// first: those on it, and those on the ground at its other side.</summary>
    private List<(string Id, double Along)> Behind(string ladder, LadderEndAt end)
    {
        var side = end.Other < end.At ? -1 : 1;
        return [.. Loaded.SetOff
            .Where(id => !_physics.Climber(id).Dead)
            .Select(id => (Id: id, View: _physics.Climber(id), Along: _physics.Along(id)))
            .Where(one => one.View.Ladder == ladder || (one.Along - end.At) * side > At)
            .OrderBy(one => Math.Abs(one.Along - end.At))
            .Select(one => (one.Id, one.Along))];
    }

    /// <summary>The end of <paramref name="ladder"/> he stands at, by how far along the ground it is, and
    /// its other end; none if he's at neither.</summary>
    private LadderEndAt? EndAt(string ladder, double along)
    {
        var ends = Ends(ladder);
        if (ends.Count < 2)
        {
            return null;
        }
        var (from, to) = (ends[0], ends[1]);
        if (Math.Abs(along - to) <= AtLadder)
        {
            return new LadderEndAt(to, from);
        }
        if (Math.Abs(along - from) <= AtLadder)
        {
            return new LadderEndAt(from, to);
        }
        return null;
    }

    /// <summary>A ladder's ends, by how far along the ground they are, the one further back first: found once
    /// a load, since the ladders lie where they're laid.</summary>
    private IReadOnlyList<double> Ends(string ladder)
    {
        if (_ladderEnds.TryGetValue(ladder, out var known))
        {
            return known;
        }
        IReadOnlyList<double> ends = [.. _physics.Ladder(ladder)
            .Select(point => _physics.Terrain.Nearest(point).Along)
            .OrderBy(along => along)];
        _ladderEnds[ladder] = ends;
        return ends;
    }

    /// <summary>Where along the ground he hauls a client hanging from: on the ground within reach of one of
    /// the <paramref name="points"/> they can be hauled up from, at a ladder's end or under the point, the
    /// nearest him; none if no ground is in reach.</summary>
    private double? HaulSpot(IReadOnlyList<Point> points, double along)
    {
        var terrain = _physics.Terrain;
        var ends = _physics.Ladders.SelectMany(Ends).ToList();
        var spots = points
            .SelectMany(point =>
                new[] { terrain.Nearest(point).Along }.Concat(ends)
                    .Where(spot => Within(point, terrain.Point(spot)) && Standable(spot)))
            .OrderBy(spot => Math.Abs(spot - along))
            .ToList();
        return spots.Count == 0 ? null : spots[0];
    }

    /// <summary>Whether <paramref name="from"/> is within the haul's reach of <paramref name="point"/>.</summary>
    private bool Within(Point point, Point from)
    {
        var x = from.X - point.X;
        var y = from.Y - point.Y;
        return Math.Sqrt(x * x + y * y) <= _settings.Reach;
    }

    /// <summary>The nearest spot to <paramref name="from"/> along the ground, either way, where nobody need
    /// stand under falling ice or on blue ice: where he sits with a client he pulled out.</summary>
    private double? RestSpot(double from)
    {
        const double step = 0.5;
        const double farthest = 200;
        for (var away = 0.0; away <= farthest; away += step)
        {
            foreach (var spot in (ReadOnlySpan<double>)[from + away, from - away])
            {
                if (spot >= 0 && spot <= Loaded.Arrival.To && SafeAt(spot) && Standable(spot))
                {
                    return spot;
                }
            }
        }
        return null;
    }

    /// <summary>Whether a climber can stand on the ground at <paramref name="spot"/>: not under a ladder, up
    /// a face of ice between its foot and its lip, or on a ledge nobody walks out of.</summary>
    private bool Standable(double spot)
    {
        bool Between(double from, double to) =>
            spot > Math.Min(from, to) + Exact && spot < Math.Max(from, to) - Exact;
        var under = _physics.Ladders.Any(id =>
        {
            var ends = Ends(id);
            return ends.Count >= 2 && Between(ends[0], ends[1]);
        });
        var face = _physics.Face(spot);
        var up = face is not null && Between(face.Foot, face.Top);
        return !under && !up && !_physics.DeadEnd(spot);
    }

    /// <summary>Whether he stands where it's safe to wait: on his feet on the ground, out of every hazard's
    /// zone and off blue ice.</summary>
    private bool Safe(ClimberView me, double along) => OnTheGround(me) && SafeAt(along);

    /// <summary>Whether the ground at <paramref name="along"/> is out of every hazard's zone and off blue
    /// ice.</summary>
    private bool SafeAt(double along)
    {
        var inZone = _hazards.Zones.Any(zone => along >= zone.From && along <= zone.To);
        var onIce = _physics.Ice.Any(ice => along >= ice.From && along <= ice.To);
        return !inZone && !onIce;
    }

    /// <summary>On his feet on the ground: not on a ladder, on the ice, down a rope or in a fall.</summary>
    private static bool OnTheGround(ClimberView me) =>
        !me.Falling && me.Ladder is null && !me.OnIce && !me.Lowering && me.OnLine is null;

    /// <summary>The stretch of the hazard going over <paramref name="along"/>, a zone's or a training
    /// event's with its lead, or none.</summary>
    private HazardZone? GoingOver(double along)
    {
        var (zones, events) = (_hazards.Zones, _hazards.Events);
        foreach (var warning in _hazards.Warnings)
        {
            var zone = zones.FirstOrDefault(zone => zone.Id == warning.Zone);
            if (zone is not null && along >= zone.From && along <= zone.To)
            {
                return zone;
            }
            var staged = events.FirstOrDefault(staged => staged.Id == warning.Zone);
            if (staged is not null && along >= staged.From - staged.Lead && along <= staged.To + staged.Lead)
            {
                return staged;
            }
        }
        return null;
    }

    /// <summary>The way on: the way he was going on a ladder, the ice or a rope down a step, and up the
    /// route anywhere else.</summary>
    private RouteWay Forward(ClimberView me) => OnTheGround(me) ? RouteWay.Up : (Steps.Going ?? RouteWay.Up);

    /// <summary>The way along the ground to <paramref name="spot"/> from <paramref name="along"/>.</summary>
    private static RouteWay Toward(double spot, double along) => spot >= along ? RouteWay.Up : RouteWay.Down;

    /// <summary>How far along the ground <paramref name="spot"/> is from <paramref name="along"/>, none being
    /// as far as can be.</summary>
    private static double Away(double? spot, double along) => spot is { } at ? Math.Abs(at - along) : double.MaxValue;

    private Footwork Steps => _footwork ?? throw new ArgumentException("The Sherpa has no footwork: load a state first");

    private SherpaSave Loaded => _state ?? throw new ArgumentException("The Sherpa has no state: load one first");

    /// <summary>What he does this step: which way he goes, or none to stand, and whether he holds the haul;
    /// or, off the route's footwork, down a rescue line or back up it, the key he holds (#241).</summary>
    /// <param name="Side">Where across the glacier he goes, in metres to the right of the trail's middle: to
    /// a client who lies hurt off the trail, wherever they lie (#338); missing, the trail's middle,
    /// where the route's ropes, ladders and faces are.</param>
    private sealed record Plan(
        RouteWay? Way,
        bool Haul,
        SherpaDoing Doing,
        string? Client,
        Direction? Key = null,
        double? Side = null);

    /// <summary>A client who lies hurt, or may: their view, and how far along the ground they are.</summary>
    private sealed record Hurt(string Id, ClimberView View, double Theirs);

    /// <summary>The end of a ladder he stands at, and its other end, by how far along the ground they are.</summary>
    private readonly record struct LadderEndAt(double At, double Other);

    /// <summary>A rest with a client he went to pull out: where along the ground, and when it ends on the
    /// mountain's clock, once the client has come to it.</summary>
    private sealed record Rest(
        string Client,
        double At,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Until);

    /// <summary>The Sherpa's whole state, as saves keep it: his start, then the rest.</summary>
    /// <param name="SetOff">The clients who've set off, by moving once: a seat nobody plays never does.</param>
    /// <param name="Walking">Whether he walks now, for the lead's give: he walks on until he's far enough
    /// ahead.</param>
    /// <param name="Ladder">The ladder he's on, or the last he stepped off while he holds its line.</param>
    /// <param name="Rescue">The client he's going to pull out, until they're on their feet; then the rest
    /// with them.</param>
    /// <param name="StillSince">When, on the mountain's clock, the client ahead of him stopped, while they
    /// stand still (#197): missing from the saves of builds before he passed.</param>
    private sealed record SherpaSave(
        string Climber,
        IReadOnlyList<string> Clients,
        SherpaStretch Arrival,
        SherpaStretch? Base,
        FootworkSave Footwork,
        IReadOnlyList<string> SetOff,
        SherpaDoing Doing,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Client,
        bool Walking,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Ladder,
        bool Holding,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Rescue,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Rest? Rest,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] StillSlot StillSince = default);

    /// <summary>His <c>stillSince</c>, as today's saves keep it: left out until a client ahead of him
    /// first stands still, and in the saves of builds before he passed (#197); then when they stopped,
    /// while they stand, and null once they go on. Null and left out are two saves, so
    /// <see cref="Kept"/> tells them apart: <c>default</c> is left out.</summary>
    [JsonConverter(typeof(Converter))]
    private readonly record struct StillSlot
    {
        public StillSlot(double? since)
        {
            Kept = true;
            Since = since;
        }

        /// <summary>Whether a save writes it.</summary>
        public bool Kept { get; }

        /// <summary>When the client ahead stopped, while they stand still.</summary>
        public double? Since { get; }

        /// <summary>Writes the slot as null or the time, and reads it back as kept: one that's left out is
        /// never read, and stays <c>default</c>.</summary>
        public sealed class Converter : JsonConverter<StillSlot>
        {
            public override bool HandleNull => true;

            public override StillSlot Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                new(JsonSerializer.Deserialize<double?>(ref reader, options));

            public override void Write(Utf8JsonWriter writer, StillSlot value, JsonSerializerOptions options) =>
                JsonSerializer.Serialize(writer, value.Since, options);
        }
    }
}
