using System;
using System.Linq;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Debrief;
using Everest.Walking;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The climb's end and its places (#488): it watches the climb the C# core plays, names each place
/// reached on a banner over the climb (<see cref="PlaceWatch"/>), and once the climb comes to its end
/// (<see cref="ClimbEnd"/>), at the camp it was bound for, dead or carried down, puts the debrief up
/// over its last picture. The arrival's debrief waits for the camp's banner to be read. Since a death
/// now has its debrief and a new climb, the climb is mortal: the god mode's immortality is kept only
/// where the command line puts the climber somewhere (`--hour`, `--along`), for the checks and films
/// that go there.
/// </summary>
public sealed partial class Debriefing : Node
{
    /// <summary>How long the camp's banner is read before the arrival's debrief, in seconds.</summary>
    private const double ArrivalAfter = 2.6;

    /// <summary>How long into a climb its first banner waits, the night opening on it, in seconds.</summary>
    private const double FirstAfter = 1.2;

    private Climb _climb = null!;
    private Screens _screens = null!;
    private PlaceBanner? _banner;
    private RoutePlaces _places = null!;
    private ClimbEnd _end = null!;
    private PlaceWatch _watch = null!;
    private bool _immortal;
    private double _into;
    private Ending? _due;
    private double _dueIn;

    /// <summary>The route's places on the climb's section.</summary>
    public static RoutePlaces PlacesOf(Climb climb) => new(
        climb.Mountain.Route.Parts.Select(part => new RoutePlace(part.Id, false, part.From, part.To)),
        climb.Mountain.Route.Camps.Select(camp => new RoutePlace(camp.Id, true, camp.From, camp.To)));

    /// <summary>Watches <paramref name="climb"/> for <paramref name="screens"/>, its banners drawn on
    /// <paramref name="hud"/>'s layer, if there is one.</summary>
    public void Build(Climb climb, Screens screens, WalkHud? hud)
    {
        _climb = climb;
        _screens = screens;
        _places = PlacesOf(climb);
        _end = new ClimbEnd(_places.Destination.From);
        _watch = new PlaceWatch(_places);
        var options = Options.Parse(OS.GetCmdlineUserArgs());
        _immortal = options.Hour is not null || options.Along is not null;
        // Under the screens, which never pause, the climb's end waits with the climb.
        ProcessMode = ProcessModeEnum.Pausable;
        if (hud is not null)
        {
            _banner = new PlaceBanner { Name = "PlaceBanner" };
            hud.AddChild(_banner);
            _banner.Speak(screens.Words);
        }
        climb.Began += Began;
        climb.Immortal = _immortal;
    }

    public override void _ExitTree()
    {
        if (_climb is not null)
        {
            _climb.Began -= Began;
        }
    }

    /// <summary>Speaks <paramref name="words"/>' language from now on.</summary>
    public void Speak(Words words) => _banner?.Speak(words);

    public override void _Process(double delta)
    {
        // Not while the stand-in waits behind Base Camp's screens for the climb to begin (#489).
        if (_climb is not { Running: true, Underway: true })
        {
            return;
        }
        _into += delta;
        var physics = _climb.Physics;
        var player = _climb.Player;
        var along = physics.Along(player);
        if (_into >= FirstAfter && _watch.Frame(along) is { } place)
        {
            _banner?.Show(new PlaceView(place, physics.Climber(player).Altitude, along, _places));
        }
        var view = physics.Climber(player);
        var page = _climb.Rules.Logbook.Page(player);
        if (_end.Frame(delta, view.Dead, view.Falling, along, page.Evacuated is not null) is { } ending && _due is null)
        {
            _due = ending;
            _dueIn = ending == Ending.Arrived ? ArrivalAfter : 0;
        }
        if (_due is not { } due)
        {
            return;
        }
        _dueIn -= delta;
        if (_dueIn > 0)
        {
            return;
        }
        // Put up once the climb is on the screen to end: not under a screen, nor as the night passes.
        if (_screens.Debrief(View(_climb, _places, due)))
        {
            _due = null;
            _banner?.TakeDown();
        }
    }

    /// <summary>What the debrief shows of <paramref name="climb"/>, ended as <paramref name="ending"/> says.</summary>
    public static DebriefView View(Climb climb, RoutePlaces places, Ending ending)
    {
        var (rules, physics, player) = (climb.Rules, climb.Physics, climb.Player);
        var view = physics.Climber(player);
        var page = rules.Logbook.Page(player);
        var facts = new DebriefFacts(page, view.Falls, rules.Hazards.Strikes, player, view.Kit, climb.Sherpa, view.Injuries, rules.Body.Chilled(player));
        var hour = ending switch
        {
            Ending.Died => page.Died,
            Ending.Evacuated => page.Evacuated,
            _ => page.Arrived,
        } ?? rules.Clock.TimeOfDay;
        var hours = climb.Mountain.Route.Hours;
        return new DebriefView(
            ending,
            facts,
            climb.Mountain.HazardSettings().Warmth.From,
            hour / 3600,
            view.Altitude,
            physics.Along(player),
            places,
            rules.Clock.Played,
            hours.Min,
            hours.Max,
            SherpaLine(climb, ending));
    }

    /// <summary>What Pemba says at the end, by its name in content/sherpa.json: at the camp, or at the
    /// camp he carried the player down to, one of his lines for it by the climb's seed; nothing if he's
    /// dead, or the player is.</summary>
    private static string? SherpaLine(Climb climb, Ending ending)
    {
        if (climb.Sherpa is not { } sherpa || climb.Physics.Climber(sherpa).Dead || ending == Ending.Died)
        {
            return null;
        }
        var cue = ending == Ending.Arrived ? "camp-1" : "base-camp";
        var lines = Words.In(Language.English).Sherpa.Names.Where(name => name.StartsWith($"{cue}.", StringComparison.Ordinal)).ToList();
        if (lines.Count == 0)
        {
            return null;
        }
        var seed = climb.Expedition.Scenario.Seed;
        return lines[(int)(Math.Abs(Math.Floor(seed)) % lines.Count)];
    }

    /// <summary>A new climb: nothing named or said of it yet.</summary>
    private void Began()
    {
        _end.Reset();
        _watch.Reset();
        _into = 0;
        _due = null;
        _banner?.TakeDown();
    }
}
