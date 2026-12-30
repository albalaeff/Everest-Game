using System;
using System.Collections.Generic;
using System.Globalization;
using Everest.Agents;
using Everest.Content;
using Everest.Core.Camps;
using Everest.Core.Climb;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Saves;
using Everest.Simulation;
using Everest.World;
using Godot;

namespace Everest.Climbing;

/// <summary>
/// The climb itself, played by the C# core (#451): the expedition alone on the Icefall with Pemba,
/// stepped twenty times a second by the game's clock (<see cref="SoloClimb"/>), the player's keys and
/// mouse turned into its actions through the first-person sink, the mountain's clock lighting the sky,
/// and the climb saved in the game's own folder, so the game started again goes on where it was (#28).
/// Every other node reads the climb from here: where the player is (<see cref="Along"/>, between two
/// steps), the rules (the body, the packs, the weather, the clock) and the god mode's powers, which the
/// benchmark and the tests use to go anywhere on the route. Under the benchmark it doesn't run: the
/// benchmark holds the eyes and the hour itself.
/// <para>Until the game can teach the ropes and swing the ice tools (the coach's screen, #456), the
/// climb is <see cref="Assisted"/>: W goes on the way the player faces along the route and S back,
/// and the body climbs as a careful climber does (the core's <c>Footwork</c>, as Pemba's): the jumar
/// slid, the cowstails changed over at each anchor, up and down the ladders and the faces of ice on
/// the tools. With <c>--manual</c> the player does all of it themselves, as in today's game: Space
/// slides the jumar, E and R clip and unclip, a click swings a tool.</para>
/// </summary>
public sealed partial class Climb : Node
{
    /// <summary>The steering keys, by where they are on the keyboard, so a Russian layout keeps them.</summary>
    private static readonly Key[] Forward = [Key.W];
    private static readonly Key[] Back = [Key.S];
    private static readonly Key[] Left = [Key.A];
    private static readonly Key[] Right = [Key.D];
    private static readonly Key[] Faster = [Key.Shift];
    private static readonly Key[] RestStep = [Key.C];

    private readonly ActionQueue _queue = new();
    private FirstPersonSink _sink = null!;
    private ClimbControls _controls = null!;
    private FirstPersonPlayer _view = null!;
    private Footwork _footwork = null!;
    private RopeTeam _team = null!;
    private OffTheRope _offTheRope = null!;
    private DrawnAlong _drawnAlong = null!;
    private readonly ClimbTent _tent = new();
    /// <summary>The camps' way through their tents' doors, once it's been looked for: none without camps.</summary>
    private ITentPassage? _camps;
    private ITentEyes? _eyes;
    private bool _campsSought;
    /// <summary>The way along the route W or S sends the assisted climber, or none: they stand; and
    /// the way they face along it, as they looked when last on their feet on the ground.</summary>
    private RouteWay? _going;
    private RouteWay _facing = RouteWay.Up;
    private Daylight _daylight = null!;
    /// <summary>Where the climb is kept (no saves under the benchmark), and the folder of its saves.</summary>
    private IExpeditionStore _store = null!;
    private string? _saves;
    /// <summary>What the player chose at Base Camp (#489), for the climb started over: none yet.</summary>
    private ClimbChoices? _choices;
    private bool _immortal = true;
    private bool _ownIce;
    /// <summary>Where the player stood after the step before the last one and after the last: the
    /// picture draws between them.</summary>
    private Spot _from;
    private Spot _to;

    /// <summary>Where a climber stands on the physics' plane, how far along the ground, and how far
    /// to the right of the trail's middle.</summary>
    public readonly record struct Spot(double X, double Y, double Along, double Side);

    public Mountain Mountain { get; private set; } = null!;

    public ExpeditionRules Rules { get; private set; } = null!;

    public Expedition Expedition { get; private set; } = null!;

    public SoloClimb Solo { get; private set; } = null!;

    public GodMode God { get; private set; } = null!;

    public Trail Trail { get; private set; } = null!;

    public FirstPersonLook Look { get; } = new();

    public PlayerFooting Footing { get; private set; } = null!;

    /// <summary>The player's climber, and their Sherpa's.</summary>
    public string Player => Section.Player;

    public string? Sherpa { get; private set; }

    public SlopePhysics Physics => Rules.Physics;

    /// <summary>Whether the climb runs: not under the benchmark.</summary>
    public bool Running { get; private set; }

    /// <summary>Whether the body climbs for the player, who only says which way (see above).</summary>
    public bool Assisted { get; private set; }

    /// <summary>Whether the player climbs this face of ice themselves, the rest of the climb assisted
    /// (the coach's "Climb it myself", #456): the ice tools' node sets it at a face and clears it off
    /// it. While it holds, the keys, the clicks and the steering are the player's, as with
    /// <c>--manual</c>; cleared, every key is let go and the body climbs on for them.</summary>
    public bool OwnIce
    {
        get => _ownIce;
        set
        {
            if (_ownIce && !value && Assisted)
            {
                _controls.LetGo();
            }
            if (_ownIce != value && Assisted)
            {
                // Afresh, so it says its keys again: what it last sent may no longer hold after a stretch
                // by hand, and it sends a key only when it changes.
                if (value)
                {
                    // The assisted push bypassed ClimbControls. Don't keep walking on a W
                    // released while the player was choosing who climbs the face.
                    _sink.Push(0, 0);
                    _sink.Waits = false;
                }
                _footwork = BodyFootwork();
            }
            _ownIce = value;
        }
    }

    /// <summary>Where a click's swing goes, as the ice tools answer it from the eyes (#456): the
    /// tool's hand (either when none) to the bite on the ice, or none.</summary>
    public Func<Hand?, Aimed?>? ToolAim
    {
        get => _view.Aiming;
        set => _view.Aiming = value;
    }

    /// <summary>Whether the climb is under way: begun or resumed, not the stand-in that waits behind
    /// Base Camp's screens for <see cref="Begin"/> (#489), whose clock stands still and isn't saved.</summary>
    public bool Underway { get; private set; }

    /// <summary>Whether a climber who dies stands up again where their body comes to rest (the god
    /// mode's), as until the game has its death screen (#489's debrief turns it off; <c>--hour</c> and
    /// <c>--along</c> keep it on).</summary>
    public bool Immortal
    {
        get => _immortal;
        set
        {
            _immortal = value;
            if (God is not null)
            {
                God.Immortal = value;
            }
        }
    }

    /// <summary>A new climb begun (<see cref="Begin"/>, <see cref="StartOver"/>): the player at Base
    /// Camp on a new expedition, for the nodes that keep what the last one left (the prints) to forget it.</summary>
    public event Action? Began;

    /// <summary>Where the player is drawn, between the last two steps.</summary>
    public Spot Drawn
    {
        get
        {
            var share = Solo.Progress;
            return new Spot(
                Mix(_from.X, _to.X, share),
                Mix(_from.Y, _to.Y, share),
                Mix(_from.Along, _to.Along, share),
                Mix(_from.Side, _to.Side, share));
        }
    }

    /// <summary>How far along the ground the player is drawn, in metres.</summary>
    public double Along => Drawn.Along;

    /// <summary>The steering keys held, as a player's W and S (<c>Up</c> 1 or −1) and D and A
    /// (<c>Across</c> 1 or −1) would hold them, in place of the keyboard's: the climb through's player
    /// (<c>Timing/ClimbThrough</c>). None, the keyboard steers.</summary>
    public (int Up, int Across)? Driven { get; set; }

    /// <summary>The climb through's F key, through the same controls as the player's.</summary>
    internal void DriveHaul(bool held)
    {
        if (held)
        {
            _controls.Press(ClimbKey.Haul);
        }
        else
        {
            _controls.Release(ClimbKey.Haul);
        }
    }

    /// <summary>How far along the ground <paramref name="climber"/> is drawn now, in metres: the
    /// physics' own measure, but straight over a ladder from one end to the other, where the ground's
    /// would stand still at one lip and leap to the other (<see cref="DrawnAlong"/>).</summary>
    public double AlongOf(string climber) => _drawnAlong.Of(climber);

    /// <summary>Whether it's dark enough for the headlamp, by the mountain's clock.</summary>
    public bool Dark => _daylight.Dark;

    /// <summary>The way through a tent's door this frame, as the camps answer it (#454): where it
    /// carries the body and how it's posed, for the climbers to draw; none outside with nothing under
    /// way, or with no camps.</summary>
    public Passing? Passing => _tent.Passing;

    /// <summary>The way the player's own body faces, as the climbers draw it, for the way into a tent
    /// to start from: the look's turn where nothing sets it.</summary>
    public double? BodyHeading { get; set; }

    /// <summary>The climb saved last, or a new one: <paramref name="running"/> unless the benchmark holds
    /// the picture, the saves kept in <paramref name="saves"/> (none when null). With
    /// <paramref name="awaitBegin"/> and nothing saved, a stand-in waits at Base Camp, not under way,
    /// until the player has chosen their climber and their pack (<see cref="Begin"/>).</summary>
    public void Build(Daylight daylight, bool running, string? saves, bool assisted = true, bool awaitBegin = false, uint? seed = null)
    {
        _daylight = daylight;
        Running = running;
        Assisted = assisted;
        _saves = saves;
        Mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        Rules = Mountain.Rules();
        // Both manual steering and assisted footwork hold back for Pemba until he makes room.
        Rules.Sherpa.KeepLeadInCamp = true;
        _store = saves is null ? new NoStore() : new FileStore(saves);
        var resumed = SoloClimb.Resume(_store.Load(), Rules.All);
        _choices = resumed is null ? null : ClimbChoices.Load(saves);
        Underway = resumed is not null || !awaitBegin;
        Start(resumed ?? Expedition.Start(ClimbChoices.StandIn(Mountain, seed ?? NewSeed()), Rules.All), save: resumed is null && Underway);
        Trail = new Trail(Physics.Terrain.Points[^1].X);
        _drawnAlong = new DrawnAlong(Physics, Mountain.Route.Layout.Ladders);
        Footing = new PlayerFooting(Physics, Player);
        _view = new FirstPersonPlayer(Physics, Player, Trail, Look, Footing);
        _sink = new FirstPersonSink(_queue.Send, new RouteSteering(new PhysicsSlope(Physics)), Player, _view);
        _controls = new ClimbControls(Player, () => Physics.Climber(Player), _sink.Send);
        Settle(true);
        Light();
        // Before the walkers and the climbers, who read where the player is this frame.
        ProcessPriority = -10;
        SetProcess(running);
        SetProcessUnhandledInput(running);
        var state = resumed is not null ? "resumed" : Underway ? "begun" : "waiting at Base Camp";
        GD.Print($"Everest Godot: the climb {state}{(assisted ? ", assisted" : "")}, seed {Expedition.Scenario.Seed}, {Physics.Along(Player):F1} m along at {MountainClock.Text(Rules.Clock.TimeOfDay)}");
    }

    /// <summary>Sends <paramref name="action"/> to the climb, taken with the player's own at the next
    /// step: the screens' actions (the devices, the tent's chores, the oxygen).</summary>
    public void Send(GameAction action) => _queue.Send(action);

    /// <summary>Begins a new climb with the climber the player made (<paramref name="answers"/>), what
    /// they packed and their kit, kept for a climb started over: the stand-in's, or any climb before it,
    /// given up only once the choices are saved. Returns false if they couldn't be written.</summary>
    public bool Begin(ClimberAnswers answers, IReadOnlyDictionary<PackItem, double> pack, Everest.Physics.Kit kit)
    {
        var choices = new ClimbChoices(answers, pack, kit);
        try
        {
            choices.Store(_saves);
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            return false;
        }
        _choices = choices;
        Restart(_choices.Make(Mountain, NewSeed()));
        return true;
    }

    /// <summary>Starts the climb over from Base Camp, a new expedition with the same choices (the
    /// stand-in's where none were made), the weather and the mountain's chances drawn afresh.</summary>
    public void StartOver()
    {
        var seed = NewSeed();
        Restart(_choices?.Make(Mountain, seed) ?? ClimbChoices.StandIn(Mountain, seed));
    }

    /// <summary>The climb <paramref name="expedition"/> played from now, saved first when
    /// <paramref name="save"/>, with Pemba, the god mode's powers and the body's footwork for it. The
    /// rules (and so the physics the other nodes hold) stay the same objects.</summary>
    private void Start(Expedition expedition, bool save)
    {
        Expedition = expedition;
        Solo = new SoloClimb(expedition, _queue, Underway ? _store : new NoStore(), Player) { Assist = Assist };
        if (save)
        {
            Solo.Save();
        }
        var scenario = expedition.Scenario;
        Sherpa = scenario.Npcs is [var sherpa, ..] ? sherpa : null;
        God = new GodMode(Solo, Rules, Mountain.Route, Player, Sherpa, scenario.Seed)
        {
            Immortal = _immortal,
            // Put somewhere, Pemba stands his lead ahead of the player, not on them.
            SherpaAhead = Mountain.SherpaSettings().Lead.Near,
        };
        God.Put += _ => Settle(true);
        _footwork = BodyFootwork();
        _team = new RopeTeam(Physics, Player, Sherpa);
        _offTheRope = new OffTheRope(Physics, Player);
    }

    // Footwork cannot change direction mid-face. Handing back or resuming on the picks
    // must keep the ascent direction, otherwise even W leaves it standing indefinitely.
    private Footwork BodyFootwork() => new(Physics, Player, save: Assisted && Physics.Climber(Player).OnIce
        && Physics.Face(Physics.Along(Player)) is { } face && face.Top > face.Foot
            ? Footwork.Standing with { Way = RouteWay.Up }
            : null);

    /// <summary>A new climb from <paramref name="scenario"/>, under way and saved, the eyes at Base Camp
    /// and every key let go.</summary>
    private void Restart(Scenario scenario)
    {
        _controls.LetGo();
        _queue.Take();
        _ownIce = false;
        Underway = true;
        Start(Expedition.Start(scenario, Rules.All), save: true);
        _going = null;
        _facing = RouteWay.Up;
        Settle(true);
        Light();
        GD.Print($"Everest Godot: a new climb begun, seed {scenario.Seed}");
        Began?.Invoke();
    }

    /// <summary>Turns the mountain's clock on by <paramref name="hours"/> (back is tomorrow's), lit at once.</summary>
    public void TurnClock(double hours)
    {
        God.Hour(MountainClock.Text(Rules.Clock.TimeOfDay + hours * 3600));
        Light();
    }

    public override void _Process(double delta)
    {
        if (!Underway)
        {
            // The stand-in behind Base Camp's screens: the eyes may look round, the clock stands still.
            Look.Follow(delta, null);
            return;
        }
        Steer();
        _view.Update();
        // Assisted, the body's footwork walks along the route the way the push goes, and the sink
        // only walks them across the glacier; by hand, the sink walks both.
        _sink.WalksAlong = ByHand;
        _sink.Keeps = !ByHand;
        _sink.Update();
        GoAssisted();
        var steps = Solo.Advance(delta);
        if (steps > 0)
        {
            _from = _to;
            _to = Now();
            if (steps > 1)
            {
                // A long frame: the step before the last isn't known, and the eyes go straight there.
                _from = _to;
            }
        }
        God.Update(delta);
        Look.Follow(delta, null);
        PassTents(delta);
        Light();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion when Input.MouseMode == Input.MouseModeEnum.Captured:
                Look.Turn(-motion.Relative.X * FirstPersonLook.Mouse, -motion.Relative.Y * FirstPersonLook.Mouse);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button
                when Input.MouseMode == Input.MouseModeEnum.Captured && ByHand && Underway:
                _controls.Swing(button.ButtonIndex == MouseButton.Right ? Hand.Right : Hand.Left);
                break;
            case InputEventKey { Echo: false } key when Underway && KeyOf(key.PhysicalKeycode) is { } control && (ByHand || !Technique(control)):
                if (key.Pressed)
                {
                    _controls.Press(control, _tent.Passing?.Passage);
                }
                else
                {
                    _controls.Release(control);
                }
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationApplicationFocusOut:
                if (Running)
                {
                    _controls.LetGo();
                }
                break;
            // The menu opened over the climb, or the window closing: the climb kept as it stands.
            case NotificationPaused:
            case NotificationWMCloseRequest:
                if (Running)
                {
                    _controls.LetGo();
                    Solo.Save();
                }
                break;
        }
    }

    /// <summary>The steering keys held now, sent where they changed; assisted, the way they go.</summary>
    private void Steer()
    {
        var focused = GetWindow().HasFocus();
        var across = Driven?.Across ?? (Held(Right, focused) ? 1 : 0) - (Held(Left, focused) ? 1 : 0);
        var up = Driven?.Up ?? (Held(Forward, focused) ? 1 : 0) - (Held(Back, focused) ? 1 : 0);
        if (!ByHand)
        {
            // On a ladder, a face or the rope they go on the way they came onto it, wherever they look.
            if (!Footing.OnLine)
            {
                _facing = _view.LookWay > 0 ? RouteWay.Up : RouteWay.Down;
            }
            var back = _facing == RouteWay.Up ? RouteWay.Down : RouteWay.Up;
            _going = up > 0 ? _facing : up < 0 ? back : null;
            // On their feet on the ground, W, A, S and D walk where they look and to the sides, along
            // the route and across the glacier (#338): the sink splits the push (see GoAssisted). They
            // stand while their hands take their cowstails off the rope.
            _sink.Waits = _offTheRope.Unclipping;
            _sink.Push(up, across);
            return;
        }
        // Forward is the way they look along the route, or up the ladder, the face or the rope.
        if (_team.HoldsBack((up * _view.Way) switch { > 0 => RouteWay.Up, < 0 => RouteWay.Down, _ => null }))
        {
            up = 0;
        }
        _controls.Steer(across, up, Held(Faster, focused), Held(RestStep, focused));
    }

    /// <summary>The camps told where the core has the player, the look led through a tent's door, and
    /// the light let into the eyes as the tent has them.</summary>
    private void PassTents(double seconds)
    {
        if (!_campsSought)
        {
            _campsSought = true;
            var camps = GetNodeOrNull<Node>("../Camps");
            _camps = camps as ITentPassage;
            _eyes = camps as ITentEyes;
        }
        if (_camps is null)
        {
            return;
        }
        var drawn = Drawn;
        var standing = ClimbTent.Stood(Trail, drawn.X, drawn.Y, drawn.Side, BodyHeading ?? Look.Yaw, Look);
        _tent.Frame(_camps, seconds, Physics.Climber(Player).Sheltered, Rules.Tents.Tent(Player), standing, Look);
        // The eyes opened to the tent's dim light, or shut asleep.
        _daylight.Eyes = ClimbTent.Exposure(_eyes);
    }

    /// <summary>Assisted, on their feet on the ground, the way along the route the sink found the push
    /// walks them (#338): none where they walk straight across the glacier or something's in the way
    /// along it; the walk across is the sink's own. On a ladder, a face or the rope, forward is still
    /// the way they came onto it (<see cref="Steer"/>).</summary>
    private void GoAssisted()
    {
        if (ByHand || Footing.OnLine)
        {
            return;
        }
        _going = _sink.Going switch
        {
            > 0 => RouteWay.Up,
            < 0 => RouteWay.Down,
            _ => null,
        };
    }

    /// <summary>Where a climber <paramref name="along"/> metres along the ground and
    /// <paramref name="side"/> metres to the right of the trail's middle stands in the world: on the
    /// ground as it's drawn there off the trail, once the level has handed it in (#338); on the route's
    /// own line until then.</summary>
    public Core.Level.Spot Stands(double along, double side) => StandsOver(Physics.Terrain.Point(along), side);

    /// <summary>Where a climber the physics has at <paramref name="point"/> of the route's line,
    /// <paramref name="side"/> metres to the right of its middle, stands in the world: as
    /// <see cref="Stands"/>.</summary>
    public Core.Level.Spot StandsOver(Point point, double side) => Footing.Free?.Spot(point, side) ?? Trail.Place(point, side);

    /// <summary>What the body does this step for the assisted player: the careful footwork's, held back
    /// a rope team's spacing behind Pemba, its cowstails off where the player walks away from the
    /// rope across the glacier (#338).</summary>
    private IReadOnlyList<GameAction> Assist() =>
        ByHand ? [] : _offTheRope.Step(_footwork.Actions(_team.HoldsBack(_going) ? null : _going), across: _sink.Aside != 0);

    /// <summary>Whether the player climbs by hand now: not assisted, or on a face they climb themselves.</summary>
    internal bool ByHand => !Assisted || _ownIce;

    /// <summary>The player where the physics has them now, the eyes taken there at once when
    /// <paramref name="jump"/>.</summary>
    private void Settle(bool jump)
    {
        _to = Now();
        if (jump)
        {
            _from = _to;
            Look.Face(Trail.Heading(_to.X) + (_view.Way < 0 ? Math.PI : 0));
        }
    }

    private Spot Now()
    {
        var view = Physics.Climber(Player);
        return new Spot(view.X, view.Y, _drawnAlong.Of(Player), view.Side);
    }

    /// <summary>The sky and the headlamp by the mountain's clock.</summary>
    private void Light()
    {
        // The night sky's date, whatever sets the hour: the climb's day by its clock.
        _daylight.Date = DateOnly.ParseExact(Rules.Clock.Start.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays((int)Rules.Clock.Day);
        if (!Running)
        {
            return;
        }
        _daylight.SetHour(Rules.Clock.TimeOfDay / 3600);
    }

    private static ClimbKey? KeyOf(Key key) => key switch
    {
        Key.Tab => ClimbKey.CheckSelf,
        Key.Minus or Key.KpSubtract => ClimbKey.OxygenDown,
        Key.Equal or Key.KpAdd => ClimbKey.OxygenUp,
        Key.E => ClimbKey.ClipFirst,
        Key.R => ClimbKey.ClipSecond,
        Key.Space => ClimbKey.Jumar,
        Key.F => ClimbKey.Haul,
        Key.T => ClimbKey.Tent,
        _ => null,
    };

    /// <summary>The keys of the technique the assisted climb does for the player. F stays the player's:
    /// hauling, first aid, rescue lines, carrying and raising a broken ladder, which the body never does.</summary>
    private static bool Technique(ClimbKey key) =>
        key is ClimbKey.ClipFirst or ClimbKey.ClipSecond or ClimbKey.Jumar;

    private static bool Held(Key[] keys, bool focused) =>
        focused && Array.Exists(keys, key => Input.IsPhysicalKeyPressed(key));

    private static double Mix(double a, double b, double share) => a + (b - a) * share;

    /// <summary>A new seed for a new climb, so no two are alike.</summary>
    private static double NewSeed() => System.Random.Shared.NextInt64(0, uint.MaxValue);

    /// <summary>No saves: the benchmark's climb, which nothing goes on with.</summary>
    private sealed class NoStore : IExpeditionStore
    {
        public ExpeditionSave? Load() => null;

        public void Store(ExpeditionSave save)
        {
        }
    }
}
