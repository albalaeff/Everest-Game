using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Everest.Climbing;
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
/// to clear, cloud, snow, wind or storm; F2 opens the god mode's sheet (#485). Not drawn in the benchmark, whose pictures are of the
/// place alone.
/// </summary>
public sealed partial class WalkHud : CanvasLayer
{
    /// <summary>How long the walk's keys stay up once shown, in seconds.</summary>
    private const double KeysFor = 14;

    private Daylight _daylight = null!;
    private Walker _walker = null!;
    private Route? _route;
    private Terrain? _terrain;
    private SectionScale? _scale;
    private double _keysLeft = KeysFor;
    private bool _keysShown = true;
    private IReadOnlyList<KeyPrompt> _now = [];
    private GodPowers? _god;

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

    public void Build(Daylight daylight, Walker walker)
    {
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
        // The tent's sheet, while the player is in a tent (#487).
        AddChild(new TentScreen(this));
        Tell();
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
        var altitude = _scale.AltitudeAt(_terrain.Point(_route.At(_walker.Distance).Along));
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
        IReadOnlyList<KeyPrompt> standing = _keysShown
            ?
            [
                new("W  S", hud.Say("key.walk"), Glyph: "walk"),
                new("Shift", hud.Say("key.faster"), Glyph: "faster"),
                new(KeyCaps.Mouse, hud.Say("key.look"), Glyph: "look"),
                new("Tab", hud.Say("key.body"), Glyph: "body"),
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
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _god ??= new GodPowers(climb, _walker, _daylight);
        Hud.Show(new GodSheet(_god));
    }

    /// <summary>Says the walk's keys in the climb screen's language again, once it changes.</summary>
    public void Speak(Words words)
    {
        Hud.Speak(words);
        Tell();
    }
}
