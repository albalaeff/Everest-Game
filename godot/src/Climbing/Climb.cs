using System;
using System.Collections.Generic;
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
    /// the picture, the saves kept in <paramref name="saves"/> (none when null).</summary>
    public void Build(Daylight daylight, bool running, string? saves, bool assisted = true)
    {
        _daylight = daylight;
        Running = running;
        Assisted = assisted;
        Mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        Rules = Mountain.Rules();
        IExpeditionStore store = saves is null ? new NoStore() : new FileStore(saves);
        var resumed = SoloClimb.Resume(store.Load(), Rules.All);
        // Training events (#209) wait for the falls (#455) and the ice tools (#456) to be drawn: a
        // staged break or collapse with no body to fall would only puzzle.
        Expedition = resumed ?? Expedition.Start(Mountain.Scenario(NewSeed(), training: false, alone: true), Rules.All);
        Solo = new SoloClimb(Expedition, _queue, store, Player);
        if (resumed is null)
        {
            Solo.Save();
        }
        var scenario = Expedition.Scenario;
        Sherpa = scenario.Npcs is [var sherpa, ..] ? sherpa : null;
        God = new GodMode(Solo, Rules, Mountain.Route, Player, Sherpa, scenario.Seed)
        {
            // Until the game has a death and a debrief to show (Stage 3), a climber who dies stands up
            // again where their body comes to rest, rather than the climb stopping with no word.
            Immortal = true,
            // Put somewhere, Pemba stands his lead ahead of the player, not on them.
            SherpaAhead = Mountain.SherpaSettings().Lead.Near,
        };
        God.Put += _ => Settle(true);
        Trail = new Trail(Physics.Terrain.Points[^1].X);
        Footing = new PlayerFooting(Physics, Player);
        _view = new FirstPersonPlayer(Physics, Player, Trail, Look, Footing);
        _sink = new FirstPersonSink(_queue.Send, new RouteSteering(new PhysicsSlope(Physics)), Player, _view);
        _controls = new ClimbControls(Player, () => Physics.Climber(Player), _sink.Send);
        _footwork = new Footwork(Physics, Player);
        _team = new RopeTeam(Physics, Player, Sherpa);
        Solo.Assist = Assist;
        Settle(true);
        Light();
        // Before the walkers and the climbers, who read where the player is this frame.
        ProcessPriority = -10;
        SetProcess(running);
        SetProcessUnhandledInput(running);
        GD.Print($"Everest Godot: the climb {(resumed is null ? "begun" : "resumed")}{(assisted ? ", assisted" : "")}, seed {scenario.Seed}, {Physics.Along(Player):F1} m along at {MountainClock.Text(Rules.Clock.TimeOfDay)}");
    }

    /// <summary>Queues an action of the player's for the core's next step: a device taken out or put
    /// away, a call on the radio (#486).</summary>
    public void Send(GameAction action) => _queue.Send(action);

    /// <summary>Turns the mountain's clock on by <paramref name="hours"/> (back is tomorrow's), lit at once.</summary>
    public void TurnClock(double hours)
    {
        God.Hour(MountainClock.Text(Rules.Clock.TimeOfDay + hours * 3600));
        Light();
    }

    public override void _Process(double delta)
    {
        Steer();
        _view.Update();
        _sink.Update();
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
                when Input.MouseMode == Input.MouseModeEnum.Captured && !Assisted:
                _controls.Swing(button.ButtonIndex == MouseButton.Right ? Hand.Right : Hand.Left);
                break;
            case InputEventKey { Echo: false } key when KeyOf(key.PhysicalKeycode) is { } control && (!Assisted || !Technique(control)):
                if (key.Pressed)
                {
                    _controls.Press(control);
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
        var across = (Held(Right, focused) ? 1 : 0) - (Held(Left, focused) ? 1 : 0);
        var up = (Held(Forward, focused) ? 1 : 0) - (Held(Back, focused) ? 1 : 0);
        if (Assisted)
        {
            // On a ladder, a face or the rope they go on the way they came onto it, wherever they look.
            if (!Footing.OnLine)
            {
                _facing = _view.LookWay > 0 ? RouteWay.Up : RouteWay.Down;
            }
            var back = _facing == RouteWay.Up ? RouteWay.Down : RouteWay.Up;
            _going = up > 0 ? _facing : up < 0 ? back : null;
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

    /// <summary>What the body does this step for the assisted player: the careful footwork's, held back
    /// a rope team's spacing behind Pemba.</summary>
    private IReadOnlyList<GameAction> Assist() =>
        Assisted ? _footwork.Actions(_team.HoldsBack(_going) ? null : _going) : [];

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
        return new Spot(view.X, view.Y, Physics.Along(Player), view.Side);
    }

    /// <summary>The sky and the headlamp by the mountain's clock.</summary>
    private void Light()
    {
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

    /// <summary>The keys of the technique the assisted climb does for the player.</summary>
    private static bool Technique(ClimbKey key) =>
        key is ClimbKey.ClipFirst or ClimbKey.ClipSecond or ClimbKey.Jumar or ClimbKey.Haul;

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
