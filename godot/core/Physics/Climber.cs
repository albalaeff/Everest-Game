using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>
/// One climber on the slope: on their feet somewhere along the ground or on a ladder, or falling,
/// a body under gravity. They're a point at their feet. Each cowstail is clipped to a rope, or
/// not. The first ends in the jumar, which runs along its rope only while their hand slides it and
/// they're on their feet, and grips the rope where it is otherwise, in a fall too. The second ends
/// in a carabiner, which always runs. A partial class, as `climber.ts` is long: their state, saves,
/// view and actions here; their steps in Climber.Walking.cs, their falls in Climber.Falls.cs, the
/// ice tools in Climber.Ice.cs and the rescue in Climber.Rescue.cs.
/// </summary>
public sealed partial class Climber
{
    /// <summary>Everything checked.</summary>
    public static readonly Kit Checked = new(Crampons: true, Lamp: true, Water: true);

    /// <summary>The jumar on the first cowstail, and the ice axe.</summary>
    public static readonly Gear Equipped = new(Jumar: true, Tools: 1);

    /// <summary>Nobody hauls anybody.</summary>
    public static readonly Hauls NoHauls = new(_ => 0, _ => [], _ => null, _ => false);

    /// <summary>Nobody rescues anybody.</summary>
    public static readonly IRescueTasks NoRescues = new NoTasks();

    /// <summary>How near the ice a hanging body is to be on it, and how near a face's foot or its
    /// lip a climber stands to start up or down it, in metres: the engine's numbers.</summary>
    private const double Touch = 0.05;
    private const double AtFace = 0.3;
    private const double AtLip = 0.6;
    private const double Exact = 1e-9;

    /// <summary>How near a rescue line's anchor a climber stands to go down it, in metres along the
    /// ground: the engine's number, a lip's.</summary>
    private const double AtAnAnchor = 0.6;

    /// <summary>How fast a ladder, a face, a rope down one or a rescue line takes a climber who
    /// stood beside the trail's middle onto it, in metres a second: the engine's number.</summary>
    private const double OntoLineSpeed = 2.5;

    /// <summary>Ground with no slope, which a walk across the glacier alone is walked as.</summary>
    private static readonly Steepness Level = Steepness.OfWay(1, 0);

    /// <summary>Straight down: TypeScript's <c>DOWN</c>, which C# can't name as <see cref="Down"/> is.</summary>
    private static readonly Point StraightDown = new(0, -1);

    /// <summary>No launch along the ground: a slip on a walk straight across the glacier goes across it alone.</summary>
    private static readonly Point NoLaunch = new(0, 0);

    private readonly double _technique;
    private readonly List<Fall> _falls;
    private double _along;
    private OnLadder? _onLadder;
    private Direction _walking;
    private double _stride;
    private bool _moving;
    private double _exertion;
    private bool _jumarHeld;
    private Carabiner? _first;
    private Carabiner? _second;
    private Falling? _falling;
    private bool _killed;

    /// <summary>The chance a metre of their last step had of slipping; and how sure-footed the body
    /// makes them, at their pace and as tired as they are, a share that divides it.</summary>
    private double _slipChance;
    private double _sureness;
    private Kit _kit;

    /// <summary>Whether a crampon has come loose; the seconds of a refit left; and the seconds
    /// they've been on the move.</summary>
    private bool _cramponLoose;
    private double _refitting;
    private double _onTheMove;

    /// <summary>Whether the haul is held (#209).</summary>
    private bool _haulHeld;
    private Gear _gear;

    /// <summary>On the ice, on their tools, or not; lowering down a face on its rope, or not.</summary>
    private OnIce? _onIce;
    private Lowering? _lowering;

    /// <summary>Whether they hauled a partner in the last step.</summary>
    private bool _pulling;

    /// <summary>Where the player pointed a tool in this step, and with which hand, until the step
    /// takes it.</summary>
    private Swing? _swing;

    /// <summary>The cowstails whose carabiners are going onto a rope, in turn, the first being
    /// clipped now (#197); the chance a second they had of slipping standing still in the last
    /// step; and whether they took a step in it.</summary>
    private IReadOnlyList<ClippingSave> _clipping = [];
    private double _stillChance;

    /// <summary>What of their ropes held them back in the last step, if anything did (#247).</summary>
    private HeldBack? _heldBack;

    /// <summary>Which way along the slope they face, and whether they've turned to face the viewer
    /// (#235).</summary>
    private int _facing = 1;
    private bool _towardViewer;
    private bool _took;

    /// <summary>What their hard landings have left them (#241).</summary>
    private Injuries _injuries = new();

    /// <summary>Who carries them on their back, and whom they carry (#241): each the other's.</summary>
    private Climber? _carrier;
    private Climber? _passenger;

    /// <summary>The rescue line they're on: going down it or up it, or hauled up it, a casualty.</summary>
    private RescueLine? _onLine;

    /// <summary>Whether the haul they hold has lifted a casualty onto their back or set one down
    /// already (#241): it does neither again until it's let go and held anew, so a long hold doesn't
    /// put a casualty down the moment they're up.</summary>
    private bool _holdSpent;

    /// <summary>Who is lifting them onto their back, or setting them down, and the seconds of it so
    /// far.</summary>
    private LiftSave? _lift;

    /// <summary>The kits they've used up, and what they did for a casualty in the last step.</summary>
    private KitsUsed _spent = new(0, 0);
    private Helping? _helping;

    /// <summary>As a save has them until <see cref="Link"/> finds the climbers and the line: who
    /// carries them, whom they carry and the rescue line they're on.</summary>
    private (string? CarriedBy, string? Carrying, string? OnLine) _linked;

    /// <summary>Whether they're in a tent, under cover (#258).</summary>
    private bool _sheltered;

    /// <summary>Where they stand across the glacier, in metres to the right of the trail's middle,
    /// and their walk across it, if they're walking across (free movement, #338).</summary>
    private double _side;
    private AcrossWalk? _across;

    private Climber(
        string id,
        double technique,
        double along,
        OnLadder? onLadder,
        Direction walking,
        double stride,
        bool moving,
        double exertion,
        bool jumarHeld,
        Carabiner? first,
        Carabiner? second,
        Falling? falling,
        List<Fall> falls,
        bool killed,
        double slipChance,
        double sureness,
        Kit kit,
        bool cramponLoose,
        double refitting,
        double onTheMove,
        bool haulHeld,
        Gear gear,
        OnIce? onIce,
        Lowering? lowering)
    {
        Id = id;
        _technique = technique;
        _along = along;
        _onLadder = onLadder;
        _walking = walking;
        _stride = stride;
        _moving = moving;
        _exertion = exertion;
        _jumarHeld = jumarHeld;
        _first = first;
        _second = second;
        _falling = falling;
        _falls = falls;
        _killed = killed;
        _slipChance = slipChance;
        _sureness = sureness;
        _kit = kit;
        _cramponLoose = cramponLoose;
        _refitting = refitting;
        _onTheMove = onTheMove;
        _haulHeld = haulHeld;
        _gear = gear;
        _onIce = onIce;
        _lowering = lowering;
    }

    public string Id { get; }

    /// <summary>A climber standing at <paramref name="along"/>, still, clipped to nothing, going at
    /// <paramref name="technique"/>'s share of the speed in crampons and of the pace of a clip, with
    /// what they checked of their <paramref name="kit"/>.</summary>
    public static Climber Standing(string id, double along, double technique, Kit? kit = null, Gear? gear = null) => new(
        id,
        technique,
        along,
        null,
        Direction.Stop,
        1,
        false,
        0,
        false,
        null,
        null,
        null,
        [],
        false,
        0,
        1,
        kit ?? Checked,
        false,
        0,
        0,
        false,
        gear ?? Equipped,
        null,
        null);

    /// <summary>The same climber stood on their feet at <paramref name="along"/>, alive and still,
    /// off any ladder, fall, face or clip going on, as <see cref="Standing"/> lays one, with their own
    /// technique, stride, sureness, kit, a crampon come loose, time on the move, gear and falls: the
    /// god mode's (#245). On <paramref name="rope"/>, both cowstails are on it there, the jumar's and
    /// the carabiner's; on none, neither.</summary>
    public Climber Placed(double along, RopeInReach? rope)
    {
        Carabiner? OnRope() => rope is null ? null : new Carabiner(rope.Rope, rope.Slide);
        return new Climber(
            Id,
            _technique,
            along,
            null,
            Direction.Stop,
            _stride,
            false,
            0,
            false,
            OnRope(),
            OnRope(),
            null,
            [.. _falls],
            false,
            0,
            _sureness,
            _kit,
            _cramponLoose,
            0,
            _onTheMove,
            false,
            _gear,
            null,
            null)
        {
            // The kits they've used up: what the packs have counted stays so.
            _spent = _spent,
        };
    }

    public static Climber Load(ClimberSave save, Slope slope)
    {
        Carabiner? Clipped(CarabinerSave? clip) => clip is null ? null : new Carabiner(slope.Rope(clip.Rope), clip.Slide);
        return new Climber(
            save.Id,
            save.Technique,
            save.Along,
            save.OnLadder is null ? null : OnLadder.Load(save.OnLadder, slope),
            save.Walking,
            save.Stride,
            save.Moving,
            save.Exertion ?? (save.Moving ? 1 : 0),
            save.JumarHeld,
            Clipped(save.First),
            Clipped(save.Second),
            save.Falling is null ? null : Falling.Load(save.Falling),
            [.. save.Falls],
            save.Dead,
            save.SlipChance ?? 0,
            save.Sureness ?? 1,
            save.Kit ?? Checked,
            save.CramponLoose ?? false,
            save.Refitting ?? 0,
            save.OnTheMove ?? 0,
            save.HaulHeld ?? false,
            save.Gear ?? Equipped,
            save.OnIce is null ? null : OnIce.Load(save.OnIce, slope),
            save.Lowering is null ? null : Lowering.Load(save.Lowering, slope))
        {
            _clipping = save.Clipping ?? [],
            _stillChance = save.StillChance ?? 0,
            _heldBack = save.HeldBack,
            _facing = save.Facing ?? 1,
            _towardViewer = save.TowardViewer ?? false,
            _injuries = new Injuries(save.Injuries),
            _lift = save.Lift,
            _spent = save.Spent ?? new KitsUsed(0, 0),
            _holdSpent = save.HoldSpent ?? false,
            _linked = (save.CarriedBy, save.Carrying, save.OnLine),
            _sheltered = save.Sheltered ?? false,
            _side = save.Side ?? 0,
            _across = save.Across,
        };
    }

    /// <summary>Once every climber of a save is loaded: who carries them and whom they carry, among
    /// <paramref name="others"/>, and the rescue line they're on (#241).</summary>
    public void Link(IReadOnlyDictionary<string, Climber> others, Slope slope)
    {
        var (carriedBy, carrying, onLine) = _linked;
        _carrier = carriedBy is not null && others.TryGetValue(carriedBy, out var carrier) ? carrier : null;
        _passenger = carrying is not null && others.TryGetValue(carrying, out var passenger) ? passenger : null;
        _onLine = onLine is not null && slope.Lines.TryGetValue(onLine, out var line) ? line : null;
        _linked = default;
    }

    public ClimberSave Save() => new(
        Id,
        _technique,
        _along,
        _onLadder?.Save(),
        _walking,
        _stride,
        _moving,
        _exertion,
        _jumarHeld,
        _first?.Save(),
        _second?.Save(),
        _falling?.Save(),
        [.. _falls],
        _killed,
        SlipChance: _slipChance,
        Sureness: _sureness,
        Kit: _kit,
        CramponLoose: _cramponLoose,
        Refitting: _refitting,
        OnTheMove: _onTheMove,
        HaulHeld: _haulHeld ? true : null,
        Gear: _gear,
        OnIce: _onIce?.Save(),
        Lowering: _lowering?.Save(),
        Clipping: _clipping.Count == 0 ? null : [.. _clipping],
        StillChance: _stillChance > 0 ? _stillChance : null,
        HeldBack: _heldBack,
        Facing: _facing == 1 ? null : _facing,
        TowardViewer: _towardViewer ? true : null,
        Injuries: _injuries.All.Count == 0 ? null : [.. _injuries.All],
        CarriedBy: _carrier?.Id,
        Carrying: _passenger?.Id,
        OnLine: _onLine?.Id,
        HoldSpent: _holdSpent ? true : null,
        Lift: _lift,
        Spent: _spent.FirstAid + _spent.RescueKit == 0 ? null : _spent,
        Sheltered: _sheltered ? true : null,
        Side: _side == 0 ? null : _side,
        Across: _across);

    public bool Dead => _killed;

    public ClimberView View(Slope slope)
    {
        var where = Where(slope);
        var down = Down;
        var terrain = slope.Terrain;
        return new ClimberView(
            X: where.X,
            Y: where.Y,
            Altitude: slope.Scale.AltitudeAt(where),
            Falling: _falling is not null,
            Dead: _killed,
            Walking: _walking,
            Moving: _moving,
            Exertion: _exertion,
            First: _first?.Rope.Id,
            Second: _second?.Rope.Id,
            FirstAt: _first?.At,
            SecondAt: _second?.At,
            JumarHeld: _jumarHeld,
            Ladder: _onLadder?.Ladder.Id,
            Falls: [.. _falls],
            SlipChance: _slipChance,
            Hanging: Hangs(slope),
            Kit: _kit,
            CramponLoose: _cramponLoose,
            Refitting: _refitting > 0,
            Hauling: _pulling,
            HaulHeld: _haulHeld,
            OnIce: _onIce is not null,
            Picks: _onIce is null ? [] : [.. _onIce.Picks.Select(pick => terrain.Point(pick.Along))],
            PickHands: _onIce is null ? [] : [.. _onIce.Picks.Select(pick => pick.Hand)],
            PickPoor: _onIce?.Poor ?? false,
            // Down a rescue line or back up it, they go as down a fixed rope: held by it, on the ice.
            Lowering: _lowering is not null || (_onLine is not null && !down),
            Gear: _gear,
            Clipping: _clipping.Count > 0 ? _clipping[0].Cowstail : null,
            StillChance: _stillChance,
            HeldBack: _heldBack,
            Facing: _facing,
            TowardViewer: _towardViewer,
            Injuries: [.. _injuries.All],
            Down: down,
            CarriedBy: _carrier?.Id,
            Carrying: _passenger?.Id,
            OnLine: _onLine?.Id,
            Hauled: _onLine is not null && down,
            Helping: _helping,
            Sheltered: _sheltered,
            Side: SideNow,
            OnTrail: OnTrail,
            Across: _across?.Share ?? 0,
            RisingOnPick: _onIce?.Rising ?? false);
    }

    /// <summary>Where they stand across the glacier now, in metres to the right of the trail's
    /// middle (free movement, #338): on a rescuer's back, where the rescuer does.</summary>
    public double SideNow => _carrier?._side ?? _side;

    /// <summary>Whether they stand on the trail, within its half-width of its middle
    /// (<see cref="Slope.Trail"/>).</summary>
    public bool OnTrail => Math.Abs(SideNow) <= Slope.Trail;

    /// <summary>Takes an action of theirs: the walking, the cowstails and the jumar are the
    /// physics', the rest isn't. The dead take none, and nor does one in a tent (#258).</summary>
    public void Hear(GameAction action, Slope slope)
    {
        if (_killed || _sheltered)
        {
            return;
        }

        // Down with a bone broken, or on a rescuer's back, they take no step and swing no tool (#241).
        var helpless = Down || _carrier is not null;
        if (helpless && action is Simulation.Walk or Across or Turn or Tool)
        {
            return;
        }
        if (action is Across across)
        {
            GoAcross(across);
        }
        if (action is Simulation.Walk walk)
        {
            _walking = walk.Direction;
            // A walk turns them side-on, the way it points across the slope (#235).
            if (walk.Direction != Direction.Stop)
            {
                _towardViewer = false;
                var way = Ways(walk.Direction);
                _facing = way != 0 ? way : _facing;
            }
        }
        // On their feet on the ground, they stop and turn to face out of the slope (#235).
        var afoot = _falling is null && _onLadder is null && _onIce is null && _lowering is null && _onLine is null;
        if (action is Turn && afoot)
        {
            _towardViewer = true;
            _walking = Direction.Stop;
            _across = null;
        }
        if (action is Jumar jumar)
        {
            _jumarHeld = jumar.Held;
        }
        if (action is Haul haul)
        {
            _haulHeld = haul.Held;
            // Let go, the next hold lifts a casualty or sets one down again (#241).
            _holdSpent = _holdSpent && haul.Held;
        }
        bool Going(Cowstail cowstail) => _clipping.Any(clip => clip.Cowstail == cowstail);
        if (action is Clip clip && CowstailOf(clip.Cowstail) is null && !Going(clip.Cowstail))
        {
            if (_falling is null)
            {
                var nearest = RopeInReach(slope);
                var seconds = slope.Settings.Clip / _technique;
                if (nearest is not null && !(seconds > 0))
                {
                    Fasten(clip.Cowstail, new Carabiner(nearest.Rope, nearest.Slide));
                }
                else if (nearest is not null)
                {
                    // Their hands at it, the carabiner goes on once the clip's seconds are up (#197).
                    _clipping = [.. _clipping, new ClippingSave(clip.Cowstail, nearest.Rope.Id, nearest.Slide, seconds)];
                }
            }
            else if (Hangs(slope))
            {
                // Hanging on a rope by one cowstail: the other goes onto the same rope, beside it.
                var carabiners = Carabiners;
                if (carabiners.Count > 0)
                {
                    Fasten(clip.Cowstail, carabiners[0].Beside());
                }
            }
        }
        if (action is Unclip unclip)
        {
            Fasten(unclip.Cowstail, null);
            _clipping = [.. _clipping.Where(going => going.Cowstail != unclip.Cowstail)];
        }
        if (action is not Tool tool)
        {
            return;
        }
        if (_injuries.NoGrip)
        {
            // A broken arm swings no axe, and refits no crampon.
            return;
        }
        var sliding = _falling is not null && _falling.Grounded && !Hangs(slope);
        // Their crampons, on their feet on the ground with one loose: they kneel to refit it.
        var refits = tool.Which == ToolKind.Crampons
            && _cramponLoose
            && _falling is null
            && _onLadder is null
            && _onIce is null
            && _lowering is null
            && _onLine is null
            && _refitting <= 0;
        if (tool.Which == ToolKind.IceAxe && sliding)
        {
            Arrest(new Point(tool.X, tool.Y), slope);
        }
        else if (refits)
        {
            _refitting = slope.Settings.Footing.Crampon.Refit;
        }
        else
        {
            // A pick swung into the ice, or the front points kicked into it: the step takes it.
            _swing = Swing.Of(tool);
        }
    }

    /// <summary>The rope a clip of theirs would take now, and where on it: the nearest within a
    /// cowstail's reach of their feet, or of their body in a fall; at an anchor two ropes share, the
    /// one that goes on the way they face (<see cref="Slope.RopeWithin"/>, #305). None out of reach
    /// of every rope.</summary>
    public RopeInReach? RopeInReach(Slope slope)
    {
        // Across the glacier the ropes run beside the trail's middle (`Slope.RopeSide`).
        if (Math.Abs(SideNow - Slope.RopeSide) > slope.Settings.Cowstail)
        {
            return null;
        }
        return slope.RopeWithin(Where(slope), _facing);
    }

    /// <summary>Into a tent, under cover, or out of it (#258): going in, they stop where they stand,
    /// side on, and let go of whatever their hands held.</summary>
    public void Shelter(bool inside)
    {
        if (inside && !_sheltered)
        {
            _walking = Direction.Stop;
            _jumarHeld = false;
            _haulHeld = false;
            _clipping = [];
            _towardViewer = false;
            // In at the door, which faces the trail's middle: out again, they stand there.
            _across = null;
            _side = 0;
        }
        _sheltered = inside;
    }

    /// <summary>What they carry of the gear from now on: what their pack holds (<c>Packs</c>).</summary>
    public void Equip(Gear gear)
    {
        if (!(gear.Tools >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{Id} can't carry {gear.Tools} ice tools"));
        }
        _gear = gear;
    }

    /// <summary>Fresh batteries in their headlamp: it's checked from now on.</summary>
    public void Relamp() => _kit = _kit with { Lamp = true };

    /// <summary>Sets how far their strides go from now on, as a share of the walking power and the
    /// ladder speeds.</summary>
    public void SetStride(double share)
    {
        if (!(share >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{Id} can't take strides of {share} times the speed"));
        }
        _stride = share;
    }

    /// <summary>Sets how sure-footed they are from now on: the share of their footing they get back.</summary>
    public void SetSureness(double share)
    {
        if (!(share >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{Id} can't be {share} times as sure-footed"));
        }
        _sureness = share;
    }

    /// <summary>Where they stand along the ground, on their feet off a ladder and off the ice; none
    /// otherwise.</summary>
    public double? OnTheGround =>
        _falling is null && _onLadder is null && _onIce is null && _onLine is null && _carrier is null ? _along : null;

    /// <summary>Whether they took a step in the last step.</summary>
    public bool TookAStep => _took;

    /// <summary>The way along the ground their key points: 1 on, -1 back, 0 neither.</summary>
    public int Heading => Ways(_walking);

    /// <summary>The ropes their cowstails are clipped to.</summary>
    public IReadOnlyList<Rope> Ropes => [.. Carabiners.Select(carabiner => carabiner.Rope)];

    /// <summary>How far along the ground they are: their feet, or the ground nearest their body; in a
    /// fall on the glacier's own ground, the route's ground as far up the valley as the body (#338).</summary>
    public double AlongNow(Slope slope) => _falling is { OnGlacier: true } falling && slope.Glacier is not null
        ? AlongOver(slope.Terrain, falling.Body.X)
        : slope.Terrain.Nearest(Where(slope)).Along;

    /// <summary>The way along the ground a key takes a climber: 1 on, -1 back, 0 neither.</summary>
    private static int Ways(Direction direction) => direction switch
    {
        Direction.Right or Direction.UpRight or Direction.DownRight => 1,
        Direction.Left or Direction.UpLeft or Direction.DownLeft => -1,
        _ => 0,
    };

    /// <summary>Whether their key points down: straight down, or down and to a side.</summary>
    private bool Downward => _walking is Direction.Down or Direction.DownLeft or Direction.DownRight;

    /// <summary>Whether their key points up: straight up, or up and to a side.</summary>
    private bool Upward => _walking is Direction.Up or Direction.UpLeft or Direction.UpRight;

    /// <summary>Their feet, on the ground or on a ladder, or their body in a fall.</summary>
    private Point Where(Slope slope)
    {
        if (_carrier is not null)
        {
            return _carrier.Where(slope);
        }
        if (_falling is not null)
        {
            return _falling.Body;
        }
        return _onLadder?.Point ?? slope.Terrain.Point(_along);
    }

    /// <summary>The carabiners clipped to a rope, the first cowstail's first.</summary>
    private IReadOnlyList<Carabiner> Carabiners
    {
        get
        {
            var carabiners = new List<Carabiner>(2);
            if (_first is not null)
            {
                carabiners.Add(_first);
            }
            if (_second is not null)
            {
                carabiners.Add(_second);
            }
            return carabiners;
        }
    }

    private Carabiner? CowstailOf(Cowstail cowstail) => cowstail == Cowstail.First ? _first : _second;

    /// <summary>Puts a cowstail's carabiner on a rope, or takes it off: TypeScript's <c>clip</c>,
    /// which C# can't name as the action <c>Clip</c> is.</summary>
    private void Fasten(Cowstail cowstail, Carabiner? carabiner)
    {
        if (cowstail == Cowstail.First)
        {
            _first = carabiner;
        }
        else
        {
            _second = carabiner;
        }
    }

    /// <summary>Whether a carabiner of theirs grips its rope: the jumar does, if they carry one,
    /// unless they're on their feet with their hand sliding it, or climbing back up the rope on it,
    /// where it holds them only as they let go (#209).</summary>
    private bool Grips(Carabiner carabiner)
    {
        var sliding = (_jumarHeld || _lowering is not null) && _falling is null;
        var jumar = ReferenceEquals(carabiner, _first) && _gear.Jumar;
        return jumar && !sliding && _falling?.Holding != true;
    }

    /// <summary>How sure-footed they are now: as the body makes them, and less on a loose crampon.</summary>
    private double Sure(Slope slope) => _sureness * (_cramponLoose ? slope.Settings.Footing.Crampon.Loose : 1);

    private static double Distance(Point from, Point to)
    {
        var x = to.X - from.X;
        var y = to.Y - from.Y;
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>Nobody rescues anybody.</summary>
    private sealed class NoTasks : IRescueTasks
    {
        public RescueTask? Of(Climber climber) => null;
    }
}
