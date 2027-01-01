using System.Globalization;
using System.Text.Json;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A rope as a level lays it: its anchors on the ground, by how far along it they are.</summary>
/// <param name="Length">In metres: at least the way between its anchors, and the rest is slack.</param>
public sealed record RopeLayout(string Id, double From, double To, double Length);

/// <summary>A climber as a level starts them: standing somewhere along the ground.</summary>
/// <param name="Technique">Their skill in crampons, on ladders and on fixed ropes: the share of the
/// speed they go at on the ground, a ladder or the ice, and of the typical client's pace at a clip
/// (#197), 1 unless it says otherwise.</param>
/// <param name="Kit">What they checked of their kit before setting off (#196): all of it unless it
/// says otherwise.</param>
/// <param name="Gear">What they carry of the gear the slope's techniques need: the jumar and the ice
/// axe unless it says otherwise.</param>
public sealed record ClimberLayout(string Id, double Along, double? Technique = null, Kit? Kit = null, Gear? Gear = null);

/// <summary>A section of the route as a scenario starts it: its ground and the snow on it, if any,
/// the stretches of it that are bare blue <paramref name="Ice"/> (#190), the stretches of its faces
/// whose ice is <paramref name="Brittle"/>, the stretches that are <paramref name="Stones"/>, with no
/// snow on them (#357), the real altitude of its ends, its ropes and ladders, and who's on it.</summary>
public sealed record SlopeLayout(
    IReadOnlyList<Pair> Terrain,
    SectionAltitude Altitude,
    IReadOnlyList<RopeLayout> Ropes,
    IReadOnlyList<LadderLayout> Ladders,
    IReadOnlyList<ClimberLayout> Climbers,
    SnowLayout? Snow = null,
    IReadOnlyList<Stretch>? Ice = null,
    IReadOnlyList<Stretch>? Brittle = null,
    IReadOnlyList<Stretch>? Stones = null);

/// <summary>A face of ice by its ends along the ground: its foot, and its top.</summary>
public sealed record FaceEnds(double Foot, double Top);

/// <summary>Where a climber on their feet stands at a wall of ice with no ladder
/// (<see cref="SlopePhysics.IceWall"/>): at its foot, to climb on their tools; at its lip, to climb
/// down it; or at its lip with a fixed rope down it, to lower themselves on it.</summary>
public enum IceWallEnd { Foot, Lip, Rope }

/// <summary>What the lamps light: the slope physics, which moves the climbers in their kit, and lays
/// down one the cold kills (#272). TypeScript's <c>KittedLegs</c>, whose <c>climber(id)</c> has the
/// kit: here it's <see cref="KitOf"/>.</summary>
public interface IKittedLegs : ILegs
{
    /// <summary>What a climber checked of their kit.</summary>
    Kit KitOf(string id);

    void Kill(string id, int step);
}

/// <summary>
/// The slope physics, as a rule of the core run inside its step (docs/conventions/slope-physics.md):
/// climbers walk over the ground and cross on ladders, a slip where friction can't hold them becomes
/// a fall, and a fixed rope holds a climber clipped to it, on the carabiner or the jumar. It's the
/// ground the objective hazards look at, and the knocks they give are falls here; a climber they
/// kill falls and lies still. Its numbers are handed to it; the ground, the ropes, the ladders and
/// the climbers are its state, which a scenario starts and a save keeps.
/// </summary>
/// <param name="softness">How soft the snow is now (#357): the mountain's, by its hour and its
/// weather; frozen hard where nothing softens it, as on the tests' mountains.</param>
public sealed class SlopePhysics(SlopeSettings settings, ISoftness? softness = null)
    : IRule, IHazardGround, IJoltGround, ILegs, IKittedLegs, IHarness, ICampground, IDeviceGround
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "slope-physics";

    /// <summary>Across the glacier (free movement, #338): half the trodden trail's width, how far to
    /// the right of its middle the fixed ropes run, and how far across the valley a climber goes
    /// either way, in metres, as the physics has them: the 3D picture lays its trail and ropes so.</summary>
    public const double Trail = Physics.Slope.Trail;
    public const double RopeSide = Physics.Slope.RopeSide;
    public const double Valley = Physics.Slope.Valley;

    /// <summary>How near a face's foot a climber stands to be at it, in metres: the engine's number.</summary>
    private const double AtFace = 0.3;

    /// <summary>How near a face's lip a climber stands to be at it, in metres along the ground.</summary>
    private const double AtLip = 0.6;

    private readonly ISoftness _softness = softness ?? Physics.Snowpack.Frozen;

    private readonly OrderedDictionary<string, Climber> _onSlope = [];

    private Slope? _slope;

    private IGlacier? _glacier;

    /// <summary>Optional pacing for ordinary foot travel. The scene supplies it per climber,
    /// outside the save. Without it the reference simulation uses the original rates.</summary>
    public Func<string, TravelPace?>? Travel { get; set; }

    /// <summary>The ground as the save has it, once loaded: its line, the snow on it, its ice and its
    /// stones.</summary>
    private Ground _ground = new([], null, null, null, null);

    public string Name => RuleName;

    /// <summary>
    /// The glacier's ground off the trail's middle, as the game's level draws it (free movement,
    /// #338): once handed in, every climber off the trail is stopped where it is (a tower, a tent, a
    /// step too steep, the valley's walls) and walks at the pace and effort its slope costs the way
    /// they go, and slips by it. Not part of a save: the game hands it in again each time it builds
    /// its level. None, the line alone, as before.
    /// </summary>
    public IGlacier? Glacier
    {
        get => _glacier;
        set
        {
            _glacier = value;
            if (_slope is not null)
            {
                _slope.Glacier = value;
            }
        }
    }

    /// <summary>A scenario's start state for a layout: the snow lying on the ground, the ropes and
    /// ladders laid, every climber standing.</summary>
    public static JsonElement StartState(SlopeLayout layout)
    {
        var terrain = Laid(layout.Terrain, layout.Snow, layout.Ladders);
        double OnTheGround(double along, string what)
        {
            if (!(along >= 0 && along <= terrain.Length))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{what} is off the ground, at {along} m along it"));
            }
            return along;
        }
        RopeSave[] ropes = [.. layout.Ropes.Select(rope =>
        {
            Point Anchor(double along) => terrain.Point(OnTheGround(along, $"The rope {rope.Id}"));
            return Physics.Rope.Laid(rope.Id, Anchor(rope.From), Anchor(rope.To), rope.Length, terrain).Save();
        })];
        LadderLayout[] ladders = [.. layout.Ladders.Select(ladder =>
        {
            double End(double along) => OnTheGround(along, $"The ladder {ladder.Id}");
            var (from, to) = (End(ladder.From), End(ladder.To));
            var laid = new LadderLayout(
                ladder.Id,
                from,
                to,
                Breaks: ladder.Breaks,
                Trainees: ladder.Breaks is null ? null : ladder.Trainees);
            return new Ladder(laid, terrain).Save();
        })];
        ClimberSave[] climbers = [.. layout.Climbers.Select(climber =>
        {
            var technique = climber.Technique ?? 1;
            if (!(technique > 0))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{climber.Id} needs a technique above nought, not {technique}"));
            }
            return Physics.Climber.Standing(climber.Id, OnTheGround(climber.Along, climber.Id), technique, climber.Kit, climber.Gear).Save();
        })];
        return JsonState.From(new SlopeSave(
            layout.Terrain,
            layout.Snow,
            layout.Ice,
            layout.Brittle,
            layout.Stones,
            layout.Altitude,
            ropes,
            ladders,
            climbers));
    }

    /// <summary>What a climber is doing, for the rendering and the rules above.</summary>
    public ClimberView Climber(string id) => ClimberFor(id).View(Loaded);

    /// <summary>The falls listed in the climb's debrief.</summary>
    public IReadOnlyList<Fall> DebriefFalls(string id) => ClimberFor(id).DebriefFalls();

    Whereabouts ILegs.Climber(string id)
    {
        var view = Climber(id);
        return new Whereabouts(view.Altitude, view.Moving, view.Exertion, view.Sheltered, view.Hanging, view.Dead);
    }

    HarnessClimber IHarness.Climber(string id)
    {
        var view = Climber(id);
        return new HarnessClimber(view.Falling, view.Dead)
        {
            DownOrCarried = view.Down || view.CarriedBy is not null,
        };
    }

    CampgroundClimber ICampground.Climber(string id)
    {
        var view = Climber(id);
        return new CampgroundClimber(view.Falling, view.Dead, view.Down, view.Carrying, view.OnTrail, view.CarriedBy);
    }

    DeviceGroundClimber IDeviceGround.Climber(string id)
    {
        var view = Climber(id);
        return new DeviceGroundClimber(view.Dead, view.Hanging, view.Altitude);
    }

    Kit IKittedLegs.KitOf(string id) => Climber(id).Kit;

    /// <summary>Every living climber on the slope, in the layout's order: the hazards' ground.</summary>
    public IReadOnlyList<string> Climbers => [.. _onSlope.Values.Where(climber => !climber.Dead).Select(climber => climber.Id)];

    /// <summary>Whether a climber is clipped to a rope, by either cowstail.</summary>
    public bool Clipped(string id) => ClimberFor(id).Ropes.Count > 0;

    /// <summary>Sets how far a climber's strides go from now on, as a share of the walking power and
    /// the ladder speeds.</summary>
    public void Stride(string id, double share) => ClimberFor(id).SetStride(share);

    /// <summary>Sets how sure-footed a climber is from now on: the share of their footing they get
    /// back.</summary>
    public void Sureness(string id, double share) => ClimberFor(id).SetSureness(share);

    /// <summary>Sets what a climber carries of the gear the slope's techniques need, from now on:
    /// their pack's (<c>Packs</c>).</summary>
    public void Equip(string id, Gear gear) => ClimberFor(id).Equip(gear);

    void IHarness.Equip(string id, HarnessGear gear) =>
        Equip(id, new Gear(gear.Jumar, gear.Tools, gear.FirstAid, gear.RescueKit));

    /// <summary>Takes a climber into a tent, under cover, where they stay put whatever their keys
    /// say, or lets them out again: the tents' (<c>Tents</c>, #258).</summary>
    public void Shelter(string id, bool inside) => ClimberFor(id).Shelter(inside);

    /// <summary>Puts fresh batteries in a climber's headlamp: it's checked from now on.</summary>
    public void Relamp(string id) => ClimberFor(id).Relamp();

    /// <summary>How far along the ground a climber is: their feet, or the ground nearest their body.</summary>
    public double Along(string id) => ClimberFor(id).AlongNow(Loaded);

    /// <summary>
    /// Stands a climber on their feet <paramref name="along"/> the ground, alive and still, off any
    /// ladder, fall, face or rope, as a scenario lays them (<see cref="StartState"/>), with their own
    /// technique, kit, gear and falls: the god mode's, between steps, never a rule's (#245).
    /// <paramref name="clipped"/>, both their cowstails go onto the rope within reach there at once,
    /// if one is.
    /// </summary>
    public void Stand(string id, double along, bool clipped)
    {
        var slope = Loaded;
        if (!(along >= 0 && along <= slope.Terrain.Length))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{id} can't stand off the ground, at {along} m along it"));
        }
        var rope = clipped ? slope.RopeWithin(slope.Terrain.Point(along)) : null;
        var climber = ClimberFor(id);
        // Off anyone's back first, and nobody left on theirs (#241).
        climber.Unlink(slope);
        _onSlope[id] = climber.Placed(along, rope);
    }

    /// <summary>Injures a climber as a hard landing would have, between steps, on
    /// <paramref name="step"/>: the god mode's (#245), to stage a rescue (#241). A broken bone puts
    /// them down where they stand.</summary>
    public void Injure(string id, InjuryPart part, InjuryKind kind, int step) => ClimberFor(id).Injure(part, kind, step);

    /// <summary>Stages a ladder to break for training (#209) as a scenario stages one, between steps:
    /// across and whole again, breaking <paramref name="rung"/> metres out from its near end under a
    /// step of one of its <paramref name="trainees"/>: the god mode's (#245). Whoever stands on it
    /// stays there.</summary>
    public void StageBreak(string id, double rung, IReadOnlyList<string> trainees)
    {
        var save = SaveState();
        if (!save.Ladders.Any(laid => laid.Id == id))
        {
            throw new ArgumentException($"There's no ladder {id} to break");
        }
        LadderLayout[] ladders = [.. save.Ladders.Select(laid =>
            laid.Id == id ? new LadderLayout(id, laid.From, laid.To, Breaks: rung, Trainees: trainees) : laid)];
        LoadState(save with { Ladders = ladders });
    }

    /// <summary>Knocks a climber off their feet, down the slope, on <paramref name="step"/>: what a
    /// hazard does when it goes. A clipped climber's rope holds them, as in any fall; one already
    /// falling falls on.</summary>
    public void Knock(string id, int step) => ClimberFor(id).Knock(Loaded, step);

    /// <summary>Kills a climber on <paramref name="step"/>: knocked down as by <see cref="Knock"/>,
    /// they lie where they come to rest and take no more actions.</summary>
    public void Kill(string id, int step) => ClimberFor(id).Kill(Loaded, step);

    /// <summary>How a jolt they can't prevent unbalances a climber now (#197), a gust or a ladder
    /// twisting: the share of its chance that slips them, nought where nothing slips
    /// (<see cref="Physics.Climber.Unsteadiness"/>).</summary>
    public double Unsteadiness(string id) => ClimberFor(id).Unsteadiness(Loaded);

    /// <summary>A jolt slips a climber on <paramref name="step"/>, from where they stand: their rope
    /// holds them if they're clipped.</summary>
    public void Upset(string id, int step) => ClimberFor(id).Upset(Loaded, step);

    /// <summary>Who is coming past a climber on a rope they share (#197): on their feet within
    /// <paramref name="reach"/> metres behind them along the ground, stepping their way, while the
    /// climber stands or goes the other way; or none.</summary>
    public string? PasserOf(string id, double reach)
    {
        var me = ClimberFor(id);
        if (me.OnTheGround is not { } at || me.Dead)
        {
            return null;
        }
        foreach (var other in _onSlope.Values)
        {
            if (other == me || other.Dead || other.OnTheGround is not { } there || !other.TookAStep)
            {
                continue;
            }
            var toward = JsMath.Sign(at - there);
            var near = Math.Abs(at - there) <= reach;
            var shared = other.Ropes.Any(rope => me.Ropes.Contains(rope));
            var aside = !me.TookAStep || me.Heading != toward;
            if (toward != 0 && other.Heading == toward && near && shared && aside)
            {
                return other.Id;
            }
        }
        return null;
    }

    /// <summary>Whether a climber stands on a ladder: a twist at its lashings jolts whoever is on it.</summary>
    public bool OnALadder(string id) => Climber(id).Ladder is not null;

    /// <summary>Where a rope lies: its anchors and every point between.</summary>
    public IReadOnlyList<Point> Rope(string id) => Loaded.Rope(id).Shape;

    /// <summary>How long a rope is between its anchors, in metres: at least the way between them, and
    /// the rest slack, as far as it reaches (#256).</summary>
    public double RopeLength(string id) => Loaded.Rope(id).Length;

    /// <summary>Where a ladder lies: its two ends.</summary>
    public IReadOnlyList<Point> Ladder(string id) => Loaded.Ladder(id).Shape;

    /// <summary>The ropes on the slope, in the layout's order, for the rendering to draw.</summary>
    public IReadOnlyList<string> Ropes => [.. Loaded.Ropes.Keys];

    /// <summary>The ladders on the slope, in the layout's order.</summary>
    public IReadOnlyList<string> Ladders => [.. Loaded.Ladders.Keys];

    /// <summary>The rope nearest a climber's feet within a cowstail's reach, or none: what a clip
    /// would take. At an anchor two ropes share, the one that goes on the way they face (#305).</summary>
    public string? RopeWithin(string id) => ClimberFor(id).RopeInReach(Loaded)?.Rope.Id;

    /// <summary>How a pick a climber swung now at a point of the slope would bite, without swinging it
    /// (#344): soundly, poorly, or not at all; the crampons' step down from a lip, soundly. What the
    /// 3D picture's mark shows, in training, where the next pick would go.</summary>
    public Bite? PickBite(string id, Swing swing) => ClimberFor(id).BiteOf(swing, Loaded);

    /// <summary>Where a climber hanging on their rope would be brought back onto their feet: their
    /// way back up it, or off a face of ice, the end of it their ropes let them come off at (#305);
    /// none for one on their feet, or not hanging (#209): where the Sherpa's agent goes to pull them
    /// out (#212).</summary>
    public Point? LiftPoint(string id) => ClimberFor(id).LiftPoint(Loaded);

    /// <summary>Where a hauler can stand within the haul's reach of to haul a hanging climber up:
    /// their way back up the rope, and off a ladder that stands, its ends (#239); none for one who
    /// doesn't hang.</summary>
    public IReadOnlyList<Point> HaulPoints(string id) => [.. ClimberFor(id).HaulPoints(Loaded).Select(haul => haul.Point)];

    /// <summary>How hard a ladder bounces now: nought at rest, and on one up a wall.</summary>
    public double LadderBounce(string id) => Loaded.Ladder(id).Bounce;

    /// <summary>Whether a ladder is whole, creaking before it breaks, or broken until it's hauled
    /// back (#209, #228).</summary>
    public LadderCondition LadderCondition(string id) => Loaded.Ladder(id).Condition;

    /// <summary>The end of a ladder that tore free, while it's broken.</summary>
    public LadderEnd? LadderTorn(string id) => Loaded.Ladder(id).Torn;

    /// <summary>How far a ladder's been hauled back up, from 0, hanging, to 1, across.</summary>
    public double LadderRaised(string id) => Loaded.Ladder(id).HauledBack;

    /// <summary>The rescue lines thrown on the slope, built or half built, in the order they were
    /// begun (#241): each one's anchor and foot along the ground, and the line it hangs down.</summary>
    public IReadOnlyList<RescueLineView> Lines
    {
        get
        {
            var slope = Loaded;
            return [.. slope.Lines.Values.Select(line => line.View(slope.Terrain))];
        }
    }

    /// <summary>Where a rescuer can anchor a line over a climber who lies where the route doesn't
    /// reach, a crevasse's floor or a ledge down its wall: the edges above them, along the ground,
    /// the one further back first (#241). None for a climber the route reaches, or one off the
    /// ground.</summary>
    public IReadOnlyList<double> AnchorSpots(string id)
    {
        var slope = Loaded;
        if (ClimberFor(id).StrandedAt(slope) is not { } lies)
        {
            return [];
        }
        int[] ways = [-1, 1];
        return [.. ways.Select(way => slope.AnchorSpot(lies, way)).OfType<double>()];
    }

    /// <summary>What first aid a climber is due next, and how far it has come; none for one who's due
    /// none (#241).</summary>
    public AidDue? AidDue(string id) => ClimberFor(id).AidDue(settings.Rescue.Aid);

    /// <summary>Whether a casualty can be moved, hauled or carried: nothing bleeds, and what's broken
    /// is splinted (#241).</summary>
    public bool Movable(string id) => ClimberFor(id).Movable;

    /// <summary>How many first-aid kits and rescue kits a climber has used up so far (#241): the packs
    /// take them out of the pack.</summary>
    public KitsUsed KitsSpent(string id) => ClimberFor(id).KitsSpent;

    /// <summary>The stretches of the ground that are bare blue ice, along it.</summary>
    public IReadOnlyList<Stretch> Ice => _ground.Ice ?? [];

    /// <summary>The stretches of the ground's faces whose ice is brittle, along it.</summary>
    public IReadOnlyList<Stretch> Brittle => _ground.Brittle ?? [];

    /// <summary>The stretches of the ground that are stones, the moraine's, with no snow on them (#357).</summary>
    public IReadOnlyList<Stretch> Stones => _ground.Stones ?? [];

    /// <summary>The snow on the ground (#357): how far a boot sinks into it, how soft it is now, and
    /// how much it slows a walker off the trail.</summary>
    public Snowpack Snowpack => Loaded.Snowpack;

    /// <summary>The faces of ice no ladder stands on or crosses, which the route goes up on the tools
    /// and down on the rope: each one's ends along the ground, its foot first, for the picture. A face
    /// between a ladder's ends, a wall it stands against or a crevasse's side, is the ladder's.</summary>
    public IReadOnlyList<FaceEnds> BareFaces
    {
        get
        {
            var slope = Loaded;
            return [.. slope.Faces.All
                .Where(face => !slope.UnderALadder((face.From + face.To) / 2))
                .Select(face => new FaceEnds(face.Foot, face.Top))];
        }
    }

    /// <summary>The face of ice a climber at <paramref name="along"/> stands at or hangs on: its ends
    /// along the ground, its foot first, for the coach and the walkers of the tests.</summary>
    public FaceEnds? Face(double along)
    {
        var faces = Loaded.Faces;
        var face = faces.At(along) ?? faces.Above(along, AtFace);
        return face is null ? null : new FaceEnds(face.Foot, face.Top);
    }

    /// <summary>The wall of ice with no ladder a climber on their feet stands at: at its foot, to
    /// climb on their tools; at its lip, to climb down it, or to lower themselves down it on the fixed
    /// rope that runs down it (<see cref="IceWallEnd.Rope"/>); or none.</summary>
    public IceWallEnd? IceWall(string id)
    {
        var view = Climber(id);
        if (view.Falling || view.Dead || view.OnIce || view.Lowering || view.Ladder is not null)
        {
            return null;
        }
        var slope = Loaded;
        var along = Along(id);
        var foot = slope.Faces.Above(along, AtFace);
        if (foot is not null && !slope.LadderEndBy(foot.Foot, Physics.Slope.ByALadder))
        {
            return IceWallEnd.Foot;
        }
        var lip = slope.Faces.Below(along, AtLip);
        if (lip is not null && !slope.LadderEndBy(lip.Top, Physics.Slope.ByALadder))
        {
            return slope.RopeDown(lip) ? IceWallEnd.Rope : IceWallEnd.Lip;
        }
        return null;
    }

    /// <summary>Whether the ground at <paramref name="along"/> is a dead end, which nobody walks out of.</summary>
    public bool DeadEnd(double along) => Loaded.Faces.DeadEnd(along);

    public Terrain Terrain => Loaded.Terrain;

    public void Load(JsonElement state) => LoadState(JsonState.To<SlopeSave>(state));

    public JsonElement Save() => JsonState.From(SaveState());

    public void Advance(Moment moment)
    {
        var slope = Loaded;
        foreach (var action in moment.Actions)
        {
            ClimberFor(action.Climber).Hear(action, slope);
        }
        slope.Travel = Travel;
        slope.Advance([.. _onSlope.Values], moment);
    }

    /// <summary>The ground a layout or a save lays: its line, with the snow on it if it has any,
    /// level along its ladders.</summary>
    private static Terrain Laid(IReadOnlyList<Pair> terrain, SnowLayout? snow, IReadOnlyList<LadderLayout> ladders)
    {
        var line = new Terrain(terrain);
        return snow is null ? line : new Snow(line, snow, [.. ladders.Select(ladder => new Stretch(ladder.From, ladder.To))]);
    }

    private void LoadState(SlopeSave save)
    {
        var terrain = Laid(save.Terrain, save.Snow, save.Ladders);
        var ropes = new OrderedDictionary<string, Rope>();
        foreach (var rope in save.Ropes)
        {
            ropes[rope.Id] = Physics.Rope.Load(rope);
        }
        var ladders = new OrderedDictionary<string, Ladder>();
        foreach (var ladder in save.Ladders)
        {
            ladders[ladder.Id] = new Ladder(ladder, terrain);
        }
        var slope = new Slope(
            settings,
            terrain,
            save.Altitude,
            ropes,
            ladders,
            save.Ice ?? [],
            save.Brittle ?? [],
            save.Stones ?? [],
            _softness)
        {
            Glacier = _glacier,
        };
        _slope = slope;
        _ground = new Ground(save.Terrain, save.Snow, save.Ice, save.Brittle, save.Stones);
        foreach (var line in save.Lines ?? [])
        {
            slope.Lines[line.Id] = RescueLine.Load(line);
        }
        _onSlope.Clear();
        foreach (var climber in save.Climbers)
        {
            _onSlope[climber.Id] = Physics.Climber.Load(climber, slope);
        }
        foreach (var climber in _onSlope.Values)
        {
            climber.Link(_onSlope, slope);
        }
    }

    private SlopeSave SaveState()
    {
        var slope = Loaded;
        var (terrain, snow, ice, brittle, stones) = _ground;
        return new SlopeSave(
            terrain,
            snow,
            ice,
            brittle,
            stones,
            slope.Scale.Altitude,
            [.. slope.Ropes.Values.Select(rope => rope.Save())],
            [.. slope.Ladders.Values.Select(ladder => ladder.Save())],
            [.. _onSlope.Values.Select(climber => climber.Save())],
            slope.Lines.Count == 0 ? null : [.. slope.Lines.Values.Select(line => line.Save())]);
    }

    private Slope Loaded => _slope ?? throw new ArgumentException("The slope physics has no slope: load a state first");

    private Climber ClimberFor(string id) =>
        _onSlope.TryGetValue(id, out var climber) ? climber : throw new ArgumentException($"{id} isn't on the slope");

    /// <summary>The ground as a save has it: its line, the snow on it, its ice, its brittle faces and
    /// its stones.</summary>
    private sealed record Ground(
        IReadOnlyList<Pair> Terrain,
        SnowLayout? Snow,
        IReadOnlyList<Stretch>? Ice,
        IReadOnlyList<Stretch>? Brittle,
        IReadOnlyList<Stretch>? Stones);

    /// <summary>The slope physics' whole state, as saves keep it: the ground's line and how the snow
    /// lies on it, which lays the same snow again. <paramref name="Stones"/> is missing from the saves
    /// of builds before the snow underfoot (#357), and where there's none: there, the moraine's stones
    /// are snow. <paramref name="Lines"/>, the rescue lines thrown on it (#241), is missing from the
    /// saves of builds before them, and where there's none.</summary>
    private sealed record SlopeSave(
        IReadOnlyList<Pair> Terrain,
        SnowLayout? Snow,
        IReadOnlyList<Stretch>? Ice,
        IReadOnlyList<Stretch>? Brittle,
        IReadOnlyList<Stretch>? Stones,
        SectionAltitude Altitude,
        IReadOnlyList<RopeSave> Ropes,
        IReadOnlyList<LadderLayout> Ladders,
        IReadOnlyList<ClimberSave> Climbers,
        IReadOnlyList<RescueLineSave>? Lines = null);
}
