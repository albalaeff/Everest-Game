using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.God;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The god mode, on a sheet of its own over the climb (#485, docs/design/godot-interface.md → God
/// mode): a tester's powers, drawn more than written. At the top, immortal, by an endless loop. Then
/// where to go: the kinds of place as glyphs (the camps, the parts of the route, the ladders, the
/// steps of ice, the hazards, the training), and the route's profile with the player, Pemba and the
/// places of the kind chosen on it. The clock: the day as a band of its sky, the time now on it, and
/// the speed by its chevrons. The weather, each by its glyph, the seed's by a die. What can be staged
/// on the spot: a serac, a ladder breaking, a gust, a twist, a slip, a broken leg. Whatever is in force
/// is underlined in the rope's orange; only the chosen thing is named, once, under them all, with what
/// came of using it. The climb goes on behind it.
/// </summary>
public sealed partial class GodSheet : Sheet
{
    private static readonly Dictionary<GodPlaceKind, (string Glyph, string Words)> Kinds = new()
    {
        [GodPlaceKind.Camp] = ("camp", "camp"),
        [GodPlaceKind.Part] = ("flag", "part"),
        [GodPlaceKind.Ladder] = ("ladder", "ladders"),
        [GodPlaceKind.Face] = ("steps", "face"),
        [GodPlaceKind.Hazard] = ("alert", "hazard"),
        [GodPlaceKind.Training] = ("target", "training"),
    };

    private static readonly (ClimbWeather Weather, string Glyph, string Words)[] Weathers =
    [
        (ClimbWeather.Clear, "sun", "clear"),
        (ClimbWeather.Cloud, "cloud", "cloud"),
        (ClimbWeather.Snow, "snow", "snow"),
        (ClimbWeather.Wind, "wind", "wind"),
        (ClimbWeather.Storm, "storm", "storm"),
        (ClimbWeather.Drawn, "dice", "drawn"),
    ];

    private static readonly (GodStage Stage, string Glyph, string Words)[] Stages =
    [
        (GodStage.Serac, "serac", "serac"),
        (GodStage.Ladder, "ladder-break", "ladder"),
        (GodStage.Gust, "gust", "gust"),
        (GodStage.Twist, "twist", "twist"),
        (GodStage.Slip, "slip", "slip"),
        (GodStage.Injure, "bone", "injure"),
    ];

    private static readonly (double Times, string Glyph)[] Speeds = [(1, "speed-1"), (5, "speed-5"), (20, "speed-20")];

    private readonly IGodPowers _powers;
    private readonly List<(Tile Tile, GodPlaceKind Kind)> _kinds = [];
    private readonly List<(Tile Tile, ClimbWeather Weather)> _weathers = [];
    private readonly List<(Tile Tile, double Times)> _speeds = [];
    private GodPlaceKind _kind;
    private RouteProfile? _profile;
    private DayBand? _band;
    private Tile? _immortal;
    private Label? _name;
    private Label? _note;
    private Label? _you;
    private Label? _sherpa;
    private bool _built;

    /// <summary>The god mode's sheet over <paramref name="powers"/>, the places of <paramref name="kind"/>
    /// on the route at first: the parts of the route, unless it says, few and spread along it.</summary>
    public GodSheet(IGodPowers powers, GodPlaceKind kind = GodPlaceKind.Part)
    {
        _powers = powers;
        _kind = powers.Route.Kinds.Contains(kind) ? kind : powers.Route.Kinds.FirstOrDefault();
    }

    /// <summary>The kind of place the profile shows.</summary>
    public GodPlaceKind Kind => _kind;

    protected override string Title => Words.God.Say("title");

    protected override string? Glyph => "god";

    /// <summary>Immortal, at the right of the sheet's name: an endless loop, underlined while it's on.</summary>
    protected override Control? Aside()
    {
        _immortal = new Tile(Icons.Glyph("immortal"), null, "aside_tile", "aside_tile_icon") { Key = "immortal", InForce = _powers.State.Immortal };
        _immortal.Chosen += _ => Tell(Words.God.Say("immortal"));
        _immortal.Pressed += tile =>
        {
            _powers.Immortal(!_powers.State.Immortal);
            tile.InForce = _powers.State.Immortal;
        };
        return _immortal;
    }

    /// <summary>The pack's keys: left and right step along the route and the day, as they move
    /// between squares, so they need no word of their own.</summary>
    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Choose, Words.Hud.Say("key.choose")),
        (Hint.Use, Words.Hud.Say("key.use")),
        (Hint.Close, Words.Hud.Say("key.close")),
    ];

    protected override void Build(VBoxContainer column)
    {
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        var tileGap = Constant("tile_gap");
        _kinds.Clear();
        _weathers.Clear();
        _speeds.Clear();

        // Where to go: the kinds of place, then the route with the places of the kind on it.
        column.AddChild(Gap(gap));
        column.AddChild(Heading(Words.God.Say("go-to"), null));
        var kinds = Row(tileGap);
        foreach (var kind in _powers.Route.Kinds)
        {
            var (glyph, words) = Kinds[kind];
            var tile = GlyphTile(glyph, $"kind.{GodPlaces.Word(kind)}");
            tile.InForce = kind == _kind;
            tile.Chosen += _ =>
            {
                ShowKind(kind);
                Tell(Words.God.Say(words), Words.Language.Write(_powers.Route.Of(kind).Count));
            };
            kinds.AddChild(tile);
            _kinds.Add((tile, kind));
        }
        column.AddChild(Indented(kinds));
        column.AddChild(Gap(tileGap));
        _profile = new RouteProfile(_powers.Route);
        _profile.Chosen += (place, spot) => TellPlace(place, spot);
        _profile.Pressed += (place, spot) =>
        {
            if (place is not null)
            {
                _powers.Teleport(place);
            }
            else if (spot is { } along)
            {
                _powers.Teleport(along);
            }
            _profile.Follow(_powers.Where);
        };
        _profile.Follow(_powers.Where);
        _profile.Show(_powers.Route.Of(_kind));
        column.AddChild(Indented(_profile));
        column.AddChild(Gap(small));
        column.AddChild(Indented(Whereabouts()));

        // The clock: the day's band, and the speed beside it.
        column.AddChild(Gap(gap));
        column.AddChild(Heading(Words.God.Say("clock"), Words.God.Say("speed")));
        var clock = Row(tileGap);
        _band = new DayBand { Now = Hours(_powers.State.Time) };
        _band.Chosen += hours => Tell(Words.God.Say("clock"), Readouts.Clock(hours ?? _band.Now));
        _band.Pressed += hours =>
        {
            _powers.Hour(hours);
            Tell(Words.God.Say("clock"), Readouts.Clock(hours));
        };
        clock.AddChild(_band);
        foreach (var (times, glyph) in Speeds)
        {
            var tile = GlyphTile(glyph, $"speed.{times}");
            tile.Chosen += _ => Tell(Words.God.Say("speed"), Words.God.Say("times", ("times", times)));
            tile.Pressed += _ =>
            {
                _powers.Speed(times);
                Mark();
            };
            clock.AddChild(tile);
            _speeds.Add((tile, times));
        }
        column.AddChild(Indented(clock));

        // The weather, the seed's by a die.
        column.AddChild(Gap(gap));
        column.AddChild(Heading(Words.God.Say("weather"), null));
        var weathers = Row(tileGap);
        foreach (var (weather, glyph, words) in Weathers)
        {
            var tile = GlyphTile(glyph, $"weather.{words}");
            tile.Chosen += _ => Tell(Words.God.Say(words));
            tile.Pressed += _ =>
            {
                _powers.Weather(weather);
                Mark();
            };
            weathers.AddChild(tile);
            _weathers.Add((tile, weather));
        }
        column.AddChild(Indented(weathers));

        // What can be staged on the spot, and what came of it.
        column.AddChild(Gap(gap));
        column.AddChild(Heading(Words.God.Say("stage"), null));
        var stages = Row(tileGap);
        foreach (var (stage, glyph, words) in Stages)
        {
            var tile = GlyphTile(glyph, $"stage.{words}");
            tile.Chosen += _ => Tell(Words.God.Say(words));
            tile.Pressed += _ => Stage(stage, words);
            stages.AddChild(tile);
        }
        column.AddChild(Indented(stages));

        // The chosen thing's name, and a word on it.
        column.AddChild(Gap(gap));
        var said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        said.AddThemeConstantOverride("separation", small / 2);
        _name = new Label { ThemeTypeVariation = GameTheme.ItemName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore };
        _note = new Label { ThemeTypeVariation = GameTheme.ItemNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        said.AddChild(_name);
        said.AddChild(_note);
        column.AddChild(Indented(said));
        Mark();

        // The first time, the route is chosen: left and right, then Enter, go somewhere at once. Built
        // anew (another language), the sheet keeps what was chosen.
        if (!_built)
        {
            _built = true;
            Callable.From(() => _profile?.GrabFocus()).CallDeferred();
        }
    }

    public override void _Process(double delta)
    {
        if (_profile is null || !IsInstanceValid(_profile))
        {
            return;
        }
        var where = _powers.Where;
        _profile.Follow(where);
        if (_band is not null)
        {
            _band.Now = Hours(_powers.State.Time);
        }
        Whereabouts(where);
        Mark();
    }

    /// <summary>Stages <paramref name="stage"/>, and says so, or why there's nothing of it to stage here.</summary>
    private void Stage(GodStage stage, string words)
    {
        if (_powers.Stage(stage))
        {
            Tell(Words.God.Say(words), Words.Hud.Say("god.staged"));
            return;
        }
        var why = stage == GodStage.Ladder ? "no-ladder" : "no-jolt";
        Tell(Words.God.Say(words), Words.God.Say("none", ("why", Words.God.Say(why))), danger: true);
    }

    /// <summary>Shows the places of <paramref name="kind"/> on the route.</summary>
    private void ShowKind(GodPlaceKind kind)
    {
        _kind = kind;
        foreach (var (tile, each) in _kinds)
        {
            tile.InForce = each == kind;
        }
        _profile?.Show(_powers.Route.Of(kind));
    }

    /// <summary>The speed, the weather and immortal in force, underlined.</summary>
    private void Mark()
    {
        var state = _powers.State;
        foreach (var (tile, times) in _speeds)
        {
            tile.InForce = Math.Abs(state.Speed - times) < 1e-6;
        }
        foreach (var (tile, weather) in _weathers)
        {
            tile.InForce = state.Weather == weather;
        }
        if (_immortal is not null)
        {
            _immortal.InForce = state.Immortal;
        }
    }

    /// <summary>The player's metres along the ground by their glyph, and Pemba's by his name.</summary>
    private Control Whereabouts()
    {
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        var icon = GetThemeConstant("key_icon", GameTheme.Hud);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", small);
        row.AddChild(Icons.GlyphPicture("person", icon, Palette.Snow.Paint()));
        _you = new Label { ThemeTypeVariation = GameTheme.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        _you.AddThemeColorOverride("font_color", Palette.Snow.Paint());
        row.AddChild(_you);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(small * 2, 0), MouseFilter = MouseFilterEnum.Ignore });
        _sherpa = new Label { ThemeTypeVariation = GameTheme.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        _sherpa.AddThemeColorOverride("font_color", Palette.Ice.Paint());
        row.AddChild(_sherpa);
        Whereabouts(_powers.Where);
        return row;
    }

    private void Whereabouts(GodWhere where)
    {
        if (_you is null || _sherpa is null)
        {
            return;
        }
        _you.Text = $"{Metres(where.Along)}  ·  {Readouts.Altitude(Words.Language, where.Altitude)} {Words.Hud.Say("metres")}";
        _sherpa.Visible = where.Sherpa is not null;
        if (where.Sherpa is { } sherpa)
        {
            _sherpa.Text = $"{Words.Sherpa.Say("name")}  {Metres(sherpa)}";
        }
    }

    /// <summary>A place's name, and where it is: metres along the ground, and the altitude there.</summary>
    private void TellPlace(GodPlace? place, double? spot)
    {
        if (place is not null)
        {
            Tell(PlaceName(place), Spot(place.Along));
        }
        else if (spot is { } along)
        {
            Tell(Metres(along), Spot(along));
        }
    }

    private string Spot(double along) =>
        $"{Metres(along)}  ·  {Readouts.Altitude(Words.Language, _powers.Route.AltitudeAt(along))} {Words.Hud.Say("metres")}";

    private string Metres(double along) => $"{Words.Language.Write(Math.Round(along))} {Words.Hud.Say("metres")}";

    /// <summary>A place's name in the sheet's language: a second step of ice in a part, its part's name and 2.</summary>
    private string PlaceName(GodPlace place)
    {
        var (key, number) = GodRoute.NameOf(place);
        var name = Words.Hud.Has(key) ? Words.Hud.Say(key) : place.Name;
        return number is { } n ? $"{name} {Words.Language.Write(n)}" : name;
    }

    private void Tell(string name, string? note = null, bool danger = false)
    {
        if (_name is null || _note is null)
        {
            return;
        }
        _name.Text = name;
        _note.Text = note ?? "";
        _note.Visible = note is not null;
        _note.AddThemeColorOverride("font_color", (danger ? Palette.Danger : Palette.Faint).Paint());
    }

    /// <summary>A glyph on a square, six to a row.</summary>
    private static Tile GlyphTile(string glyph, string key) => new(Icons.Glyph(glyph), null, "glyph_tile", "glyph_tile_icon") { Key = key };

    /// <summary>A section's name in small capitals, and another's at the right, over the things it names.</summary>
    private Control Heading(string name, string? right)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(new Label { Text = name, ThemeTypeVariation = GameTheme.Section, Uppercase = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        if (right is not null)
        {
            // Over the speed's three squares: as wide as they are together.
            var width = Constant("glyph_tile") * Speeds.Length + Constant("tile_gap") * (Speeds.Length - 1);
            row.AddChild(new Label { Text = right, ThemeTypeVariation = GameTheme.Section, Uppercase = true, CustomMinimumSize = new Vector2(width, 0), MouseFilter = MouseFilterEnum.Ignore });
        }
        var spaced = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        spaced.AddThemeConstantOverride("margin_bottom", GetThemeConstant("small_gap", GameTheme.Hud));
        spaced.AddChild(row);
        return Indented(spaced);
    }

    private static HBoxContainer Row(int separation)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", separation);
        return row;
    }

    /// <summary>The god mode's time of day, <c>HH:MM</c>, in hours.</summary>
    private static double Hours(string time)
    {
        var parts = time.Split(':');
        return int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture) + int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) / 60.0;
    }
}
