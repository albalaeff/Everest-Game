using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Everest.Climbing;
using Everest.Coaching;
using Everest.Content;
using Everest.Core;
using Everest.Interface;
using Everest.Physics;
using Everest.Simulation;
using Everest.World;
using Godot;

namespace Everest.Walking;

/// <summary>
/// The walk's own screen (#393, #406): the climb's screen (<see cref="ClimbHud"/>) with what the
/// walk knows, the mountain's clock and the altimeter's reading where the climber stands, and the
/// climb's keys, each by the glyph of its job, shown at first and on F1, gone after a while so the
/// mountain has the screen. The
/// square brackets turn the clock back and on by half an hour; keys 1 to 5 turn the weather (#450)
/// to clear, cloud, snow, wind or storm; F2 opens the god mode's sheet (#485). While the climb runs,
/// its instruments read the C# core (the altimeter, the oxygen once the mask is on, the sun on the
/// Icefall's ice), the coach's card at the top right with the things it's about marked in the world
/// (<see cref="ClimbCoach"/>), Pemba's words under them as subtitles (<see cref="PembaSubtitles"/>), Tab
/// opens the self-check and I the pack, each kept up to date while it's open.
/// Not drawn in the benchmark, whose pictures are of the place alone.
/// </summary>
public sealed partial class WalkHud : CanvasLayer
{
    /// <summary>How long the walk's keys stay up once shown, in seconds.</summary>
    private const double KeysFor = 14;

    /// <summary>How often an open sheet is read again from the climb, in seconds.</summary>
    private const double ReadEvery = 0.25;

    private Daylight _daylight = null!;
    private Walker _walker = null!;
    private Route? _route;
    private Terrain? _terrain;
    private SectionScale? _scale;
    private double _keysLeft = KeysFor;
    private bool _keysShown = true;
    private bool _paceKey;
    private IReadOnlyList<KeyPrompt> _now = [];
    private Climb? _climb;
    private WarmthHours? _warmth;
    private double _bottle = 1;
    private Sheet? _live;
    private string _shown = "";
    private double _readIn;
    private GodPowers? _god;
    private PembaSubtitles? _pemba;
    private ClimbCoach? _coach;

    /// <summary>The climb's screen it draws.</summary>
    public ClimbHud Hud { get; } = new() { Name = "Climb" };

    /// <summary>The keys to press now, on the rope's orange, over the walk's.</summary>
    public IReadOnlyList<KeyPrompt> Now
    {
        get => _now;
        set
        {
            _now = value;
            Tell();
        }
    }

    /// <summary>The sun on the ice, for the line under the instruments, if it's known.</summary>
    public SunOnIce? Sun { get; set; }

    /// <summary>The oxygen's flow and bottle, once the mask is on.</summary>
    public OxygenReading? Oxygen { get; set; }

    /// <summary>Whether the pictures (#406, `EVEREST_SCREENS`) fill the screen with made-up numbers,
    /// which the climb's own then leave as they are.</summary>
    public bool Staged { get; set; }

    public void Build(Daylight daylight, Walker walker)
    {
        // Climbers sets the final eye position at priority 10. Project the coach marks from that same view.
        ProcessPriority = 11;
        _daylight = daylight;
        _walker = walker;
        AddChild(Hud);
        // The altimeter reads as today's game's does (`SectionScale`): by the Icefall's ground, which
        // the route's points are measured along, and the camps' altitudes from the knowledge base.
        _route = Route.Parse(FileAccess.GetFileAsString("res://level/route.json"));
        using var icefall = JsonDocument.Parse(ContentFiles.Text("route/icefall.json"));
        var ground = icefall.RootElement.GetProperty("layout").GetProperty("terrain");
        _terrain = new Terrain([.. ground.EnumerateArray().Select(point => new Pair(point[0].GetDouble(), point[1].GetDouble()))]);
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);
        _scale = new SectionScale(_terrain, new SectionAltitude(knowledge.Number("route.base-camp-altitude"), knowledge.Number("route.camp-1-altitude")));
        _bottle = new BodyFacts(knowledge).OxygenNumbers().BottlePressure;
        _coach = new ClimbCoach(Hud, Main.Saves);
        _pemba = new PembaSubtitles(Hud, new SherpaFacts(knowledge).Fills, knowledge.Number("time.first-light") * 3600)
        {
            Tip = () => _coach?.Tip,
        };
        // The tent's sheet, while the player is in a tent (#487).
        AddChild(new TentScreen(this));
        Tell();
    }

    /// <summary>Opens the pack over the climb, read again from it while it's open: Enter uses the
    /// water or the food chosen, and at a camp - and + leave one in its store or take one (today's
    /// inventory card). Nothing while no climb runs.</summary>
    public void OpenPack()
    {
        if (Live() is not { } climb)
        {
            return;
        }
        var view = ClimbViews.Pack(climb, Hud.Words);
        var sheet = new PackSheet(view);
        sheet.Used += item => Act(now => ClimbViews.Use(now, item));
        sheet.Moved += (item, take) => Act(now => ClimbViews.Move(now, item, take));
        Show(sheet, Said(view));
    }

    /// <summary>Opens the self-check over the climb (the climb's check-self action, as Tab is in
    /// today's game), read again from it while it's open. Nothing while no climb runs.</summary>
    public void OpenBody()
    {
        if (Live() is not { } climb)
        {
            return;
        }
        climb.Send(new CheckSelf(climb.Player));
        var view = ClimbViews.Body(climb, Hud.Words);
        Show(new BodySheet(view), Said(view));
    }

    /// <summary>Shows the walk's keys again for a while, or hides them.</summary>
    public void ShowKeys(bool shown)
    {
        _keysShown = shown;
        _keysLeft = KeysFor;
        Tell();
    }

    public override void _Process(double delta)
    {
        if (_route is null || _terrain is null || _scale is null)
        {
            return;
        }
        double altitude;
        if (Live() is { } climb)
        {
            // Taking an ice face or handing it back changes who controls the pace.
            if (_keysShown && _paceKey != climb.ByHand)
            {
                Tell();
            }
            altitude = climb.Physics.Climber(climb.Player).Altitude;
            var oxygen = climb.Rules.Oxygen.Climber(climb.Player);
            Oxygen = oxygen.Flow > 0 ? new OxygenReading(oxygen.Flow, oxygen.Pressure / _bottle) : null;
            _warmth ??= climb.Mountain.HazardSettings().Warmth;
            var (hours, on) = Readouts.Sun(climb.Rules.Clock.TimeOfDay / 3600, _warmth.From, _warmth.Until);
            Sun = new SunOnIce(hours, on);
            ReadAgain(climb, delta);
            _coach?.Update(climb, delta, GetViewport().GetCamera3D());
            _pemba?.Hear(climb, delta);
        }
        else
        {
            _coach?.Hush();
            altitude = _scale.AltitudeAt(_terrain.Point(_route.At(_walker.Distance).Along));
        }
        Hud.Read(new HudReadings(_daylight.Hour, altitude, Oxygen, Sun));
        if (_keysShown)
        {
            _keysLeft -= delta;
            if (_keysLeft <= 0)
            {
                ShowKeys(false);
            }
        }
    }

    /// <summary>Tab and I before the sheets' own keys, where Tab would move between their squares:
    /// each opens its sheet, or closes it when it's the one open.</summary>
    public override void _Input(InputEvent input)
    {
        if (HudVisibility.Handle(this, input)) return;
        if (input is not InputEventKey { Pressed: true, Echo: false, AltPressed: false, CtrlPressed: false } key)
        {
            return;
        }
        switch (key.PhysicalKeycode)
        {
            case Key.Tab when Hud.Open is BodySheet:
            case Key.I when Hud.Open is PackSheet:
                Hud.Close();
                break;
            case Key.Tab when Live() is not null:
                OpenBody();
                break;
            case Key.I when Live() is not null:
                OpenPack();
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }
        if (key.Keycode == Key.F1)
        {
            ShowKeys(!_keysShown);
            return;
        }
        if (key.Keycode == Key.F2)
        {
            God();
            GetViewport().SetInputAsHandled();
            return;
        }
        HazardWeather? weather = key.Keycode switch
        {
            Key.Key1 => HazardWeather.Clear,
            Key.Key2 => HazardWeather.Cloud,
            Key.Key3 => HazardWeather.Snow,
            Key.Key4 => HazardWeather.Wind,
            Key.Key5 => HazardWeather.Storm,
            _ => null,
        };
        if (weather is { } next)
        {
            _daylight.TurnTo(next);
            GetViewport().SetInputAsHandled();
            return;
        }
        var turn = key.Keycode switch
        {
            Key.Bracketright => 0.5,
            Key.Bracketleft => -0.5,
            _ => 0.0,
        };
        if (turn == 0)
        {
            return;
        }
        // The climb's clock, which lights the sky (#451); the sky alone where no climb runs.
        if (GetNodeOrNull<Climb>("../Climb") is { Running: true } climb)
        {
            climb.TurnClock(turn);
        }
        else
        {
            _daylight.SetHour(((_daylight.Hour + turn) % 24 + 24) % 24);
        }
        _walker.Lamp.Visible = _daylight.Dark;
    }

    /// <summary>The keys along the bottom: those to press now, the walk's while they're up, or the
    /// one that brings them back.</summary>
    private void Tell()
    {
        var hud = Hud.Words.Hud;
        _paceKey = GetNodeOrNull<Climb>("../Climb") is { ByHand: true };
        IReadOnlyList<KeyPrompt> standing = _keysShown
            ?
            [
                new("W  A  S  D", hud.Say("key.walk"), Glyph: "walk"),
                .. (_paceKey ? new[] { new KeyPrompt("Shift", hud.Say("key.faster"), Glyph: "faster") } : []),
                new(KeyCaps.Mouse, hud.Say("key.look"), Glyph: "look"),
                new("Tab", hud.Say("key.body"), Glyph: "body"),
                new("I", hud.Say("key.pack"), Glyph: "pack"),
                new("-  +", hud.Say("key.oxygen"), Glyph: "oxygen"),
                new("[  ]", hud.Say("key.clock"), Glyph: "clock"),
                new("1–5", hud.Say("key.weather"), Glyph: "weather"),
                new("M", hud.Say("key.sound"), Glyph: "sound"),
                new("F2", hud.Say("key.god"), Glyph: "god"),
                new("Esc", hud.Say("key.menu"), Glyph: "menu"),
            ]
            : [new("F1", hud.Say("key.keys"), Glyph: "keys")];
        Hud.Keys(_now, standing);
    }

    /// <summary>Opens the god mode's sheet over the climb (#485), the mouse let go to use it, or closes it.</summary>
    private void God()
    {
        if (Hud.Open is GodSheet)
        {
            Hud.Close();
            return;
        }
        if (GetNodeOrNull<Climb>("../Climb") is not { Running: true } climb)
        {
            return;
        }
        // ClimbHud.Show lets the mouse go, and gives it back to the look when the sheet closes.
        _god ??= new GodPowers(climb, _walker, _daylight);
        Hud.Show(new GodSheet(_god));
    }

    /// <summary>Says the walk's keys in the climb screen's language again, once it changes.</summary>
    public void Speak(Words words)
    {
        Hud.Speak(words);
        Tell();
        _coach?.Speak();
        _pemba?.Speak();
        // The sheet's own words (where the climber is, the camp's store) in the new language.
        _shown = "";
        _readIn = 0;
    }

    /// <summary>The climb, once it's under way (not the stand-in waiting at Base Camp for the
    /// player's choices), while the pictures don't hold the screen.</summary>
    private Climb? Live()
    {
        if (Staged)
        {
            return null;
        }
        if (_climb is null || !IsInstanceValid(_climb))
        {
            _climb = GetNodeOrNull<Climb>("../Climb");
        }
        return _climb is { Running: true, Underway: true } ? _climb : null;
    }

    private void Show(Sheet sheet, string said)
    {
        _live = sheet;
        _shown = said;
        _readIn = ReadEvery;
        Hud.Show(sheet);
    }

    /// <summary>The player's action from a sheet, and the sheet read again as soon as the climb has
    /// taken it.</summary>
    private void Act(System.Action<Climb> act)
    {
        if (Live() is { } climb)
        {
            act(climb);
            _readIn = System.Math.Min(_readIn, 0.1);
        }
    }

    /// <summary>The open sheet read from the climb again every <see cref="ReadEvery"/> seconds, and
    /// drawn again only where what it says has changed.</summary>
    private void ReadAgain(Climb climb, double delta)
    {
        if (_live is null || Hud.Open != _live)
        {
            _live = null;
            return;
        }
        _readIn -= delta;
        if (_readIn > 0)
        {
            return;
        }
        _readIn = ReadEvery;
        switch (_live)
        {
            case PackSheet pack:
                var packView = ClimbViews.Pack(climb, Hud.Words);
                if (Said(packView) is var packSaid && packSaid != _shown)
                {
                    _shown = packSaid;
                    pack.Show(packView);
                }
                break;
            case BodySheet body:
                var bodyView = ClimbViews.Body(climb, Hud.Words);
                if (Said(bodyView) is var bodySaid && bodySaid != _shown)
                {
                    _shown = bodySaid;
                    body.Show(bodyView);
                }
                break;
        }
    }

    private static string Said(Interface.PackView view) =>
        $"{view.Where}|{view.Weight}|{view.Total}|{string.Join("|", view.Rows)}";

    private static string Said(Interface.BodyView view) =>
        $"{view.Tiredness}|{view.Oximeter}|{view.Pace}|{string.Join("|", view.Symptoms)}";
}
