using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Debrief;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The debrief (#488, docs/design/godot-interface.md → The debrief), at the camp the climb was bound
/// for, on a death or after an evacuation, over the climb's last picture held still. At the left,
/// where and when by their glyphs, the camp's name or the death's, the route with how far the climb
/// got, the verdict as a badge in the colour of how it went, the time the climb took against the
/// hours the sources give it the first time, and the two actions. At the right, on a dark
/// plate, the expert's review, the verdict with what would have prevented it (today's
/// <c>Debrief</c>, <see cref="ClimbDebrief"/>), then what happened as tiles, each a glyph in the
/// colour of how it went, a number and a few words, the gear checked as the gear's own pictures, and
/// Pemba's words at the end. Pictures and numbers first, words under them.
/// </summary>
public sealed partial class DebriefScreen : Screen
{
    private readonly DebriefView _view;
    private PanelContainer? _plate;
    private bool _shown;
    private double _scale;

    public DebriefScreen(DebriefView view)
    {
        _view = view;
    }

    private string ResumeLabel => _view.Ending == Ending.Arrived
        ? Words.Camps.Say("continue")
        : Words.Screens.Say("debrief.close");

    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Select, Words.Screens.Say("select")),
        (Hint.Back, ResumeLabel),
    ];

    /// <summary>Esc and B close the report. Only at Camp 1 can the player keep climbing.</summary>
    public override void Back() => Host.Resume();

    public override void _Ready()
    {
        base._Ready();
        Fit();
        GetViewport().SizeChanged += Refit;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Refit;
    }

    protected override void Build()
    {
        var said = new ClimbDebrief(Words.Debrief, _view.SunFrom).Of(_view.Facts);
        BuildColumn(said);
        BuildPlate(said);
        if (!_shown)
        {
            _shown = true;
            // A climb that's over chooses the new one first, as today's game does.
            Choose(_view.Ending == Ending.Arrived ? "continue" : "start-over");
        }
    }

    private int Constant(string name) => GetThemeConstant(name, GameTheme.Debriefing);

    /// <summary>The left column: where and when, the title, the route, the verdict, the time, the lines.</summary>
    private void BuildColumn(DebriefSaid said)
    {
        var heading = Group(GameTheme.Heading);
        heading.AddChild(Where());
        var title = _view.Ending switch
        {
            Ending.Arrived => Words.Camps.Say(_view.Places.Destination.Id),
            Ending.Died => Words.Debrief.Say("you-died"),
            _ => Words.Debrief.Say("evacuated"),
        };
        FitTitle(Text(heading, GameTheme.ScreenTitle, title, capitals: true), Constant("title_width"));

        Gap(GameTheme.GapSmall);
        var route = Group(GameTheme.Heading);
        route.AddChild(new RouteStrip(_view.Places, _view.Along)
        {
            CustomMinimumSize = new Vector2(Constant("strip_width"), Constant("strip_height")),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        });

        Gap(GameTheme.GapSmall);
        var verdict = Group(GameTheme.Heading);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("gap"));
        var colour = Tones.Paint(said.Verdict.Tone);
        row.AddChild(new VerdictBadge(Tones.VerdictGlyph(said.Verdict.Key), colour, Constant("badge")));
        var word = new Label
        {
            Text = Words.Screens.Say($"debrief.{said.Verdict.Key}"),
            ThemeTypeVariation = GameTheme.Verdict,
            Uppercase = true,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        word.AddThemeColorOverride("font_color", colour);
        row.AddChild(word);
        verdict.AddChild(row);

        if (_view.Ending == Ending.Arrived)
        {
            Gap(GameTheme.GapSmall);
            var time = Group(GameTheme.Heading);
            var took = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            took.AddThemeConstantOverride("separation", Constant("small_gap") + Constant("small_gap") / 2);
            took.AddChild(Icons.GlyphPicture("clock", GetThemeConstant("icon", GameTheme.Hud), Palette.Ice.Paint()));
            var debrief = new ClimbDebrief(Words.Debrief, _view.SunFrom);
            took.AddChild(new Label { Text = debrief.Duration(_view.Took), ThemeTypeVariation = GameTheme.Took, MouseFilter = MouseFilterEnum.Ignore });
            time.AddChild(took);
            var band = Words.Screens.Say("debrief.first-time", ("min", _view.FirstHoursMin), ("max", _view.FirstHoursMax));
            time.AddChild(new TimeBar(_view.Took / 3600, _view.FirstHoursMin, _view.FirstHoursMax, band)
            {
                CustomMinimumSize = new Vector2(Constant("bar_width"), Constant("bar_height")),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            });
        }

        Gap(GameTheme.GapLarge);
        var lines = Group(GameTheme.Lines);
        Item(lines, "continue", ResumeLabel, null, Host.Resume);
        Item(lines, "start-over", Words.Debrief.Say("start-over"), null, Host.StartOver);
    }

    /// <summary>Where and when, in the small capitals over the title, each by its glyph: the place, if
    /// the climb ended short of the camp, the altitude and the hour.</summary>
    private HBoxContainer Where()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("gap"));
        var icon = Constant("eyebrow_icon");
        var ice = Palette.Ice.Paint();
        if (_view.Ending != Ending.Arrived)
        {
            row.AddChild(new Label { Text = PlaceBanner.NameOf(Words, _view.Places.At(_view.Along)), ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        }
        void Reading(string glyph, string text)
        {
            var pair = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            pair.AddThemeConstantOverride("separation", Constant("small_gap"));
            pair.AddChild(Icons.GlyphPicture(glyph, icon, ice));
            pair.AddChild(new Label { Text = text, ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
            row.AddChild(pair);
        }
        Reading("altitude", $"{Readouts.Altitude(Words.Language, _view.Altitude)} {Words.Hud.Say("metres")}");
        Reading("clock", Readouts.Clock(_view.Hour));
        return row;
    }

    /// <summary>The right: the expert's review, what happened as tiles, and Pemba's words.</summary>
    private void BuildPlate(DebriefSaid said)
    {
        if (_plate is not null)
        {
            RemoveChild(_plate);
            _plate.QueueFree();
        }
        _plate = new PanelContainer { ThemeTypeVariation = GameTheme.DebriefPlate, MouseFilter = MouseFilterEnum.Ignore };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", Constant("small_gap"));
        _plate.AddChild(column);

        column.AddChild(Heading("expert", Words.Screens.Say("debrief.review")));
        var review = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        review.AddThemeConstantOverride("separation", Constant("gap") - Constant("small_gap"));
        review.AddChild(new ColorRect { Color = Tones.Paint(said.Verdict.Tone), CustomMinimumSize = new Vector2(Constant("line") * 1.5f, 0), MouseFilter = MouseFilterEnum.Ignore });
        review.AddChild(new Label
        {
            Text = said.Verdict.Text,
            ThemeTypeVariation = GameTheme.Review,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        column.AddChild(review);

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Constant("small_gap")), MouseFilter = MouseFilterEnum.Ignore });
        column.AddChild(Heading("pace", Words.Screens.Say("debrief.happened")));
        var tiles = said.Lines.Where(line => line.Key is not ("died-at" or "evacuated-at")).ToList();
        var columns = tiles.Count > 12 ? 4 : 3;
        var grid = new GridContainer { Columns = columns, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", Constant("tile_gap"));
        grid.AddThemeConstantOverride("v_separation", Constant("tile_gap"));
        var inner = Constant("plate_width") - 2 * (int)GetThemeStylebox("panel", GameTheme.DebriefPlate).GetMargin(Side.Left);
        var width = (inner - (columns - 1) * Constant("tile_gap")) / columns;
        foreach (var line in tiles)
        {
            grid.AddChild(Tile(line, width));
        }
        column.AddChild(grid);

        if (_view.SherpaLine is { } line2 && Words.Sherpa.Has(line2))
        {
            column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Constant("small_gap")), MouseFilter = MouseFilterEnum.Ignore });
            var pemba = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            pemba.AddThemeConstantOverride("separation", Constant("gap") - Constant("small_gap"));
            pemba.AddChild(Icons.GlyphPicture("person", Constant("tile_icon"), Palette.Rope.Paint()));
            var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            words.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
            words.AddChild(new Label { Text = Words.Sherpa.Say("name"), ThemeTypeVariation = GameTheme.Who, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
            var said2 = Words.Sherpa.Say(line2, ("campAltitude", Readouts.Altitude(Words.Language, _view.Altitude)));
            words.AddChild(new Label
            {
                Text = Words.Screens.Say("debrief.quote", ("said", said2)),
                ThemeTypeVariation = GameTheme.CardWords,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            });
            pemba.AddChild(words);
            column.AddChild(pemba);
        }

        AddChild(_plate);
        PlacePlate(Constant("plate_width"));
        if (!_shown)
        {
            // In from a little to the right as the column comes in from the left.
            _plate.Modulate = new Color(1, 1, 1, 0);
            var tween = CreateTween().SetParallel();
            tween.SetPauseMode(Tween.TweenPauseMode.Process);
            tween.TweenProperty(_plate, "modulate:a", 1f, 0.4).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out).SetDelay(0.08);
        }
    }

    private void PlacePlate(int width)
    {
        if (_plate is null)
        {
            return;
        }
        var right = Constant("plate_right");
        _plate.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight);
        _plate.GrowHorizontal = GrowDirection.Begin;
        _plate.GrowVertical = GrowDirection.Both;
        _plate.OffsetRight = -right;
        _plate.OffsetLeft = -right - width;
        _plate.OffsetTop = 0;
        _plate.OffsetBottom = 0;
        _plate.CustomMinimumSize = new Vector2(width, 0);
    }

    /// <summary>A section's name on the plate, by its glyph.</summary>
    private HBoxContainer Heading(string glyph, string name)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("small_gap"));
        row.AddChild(Icons.GlyphPicture(glyph, Constant("section_icon"), Palette.Ice.Paint()));
        row.AddChild(new Label { Text = name, ThemeTypeVariation = GameTheme.Section, Uppercase = true, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        return row;
    }

    /// <summary>A tile of what happened: the line's glyph in the colour of how it went and its number,
    /// or its pictures (the gear checked, the parts frozen), or its few words; its label under them.</summary>
    private PanelContainer Tile(DebriefLine line, int width)
    {
        var tile = new PanelContainer { ThemeTypeVariation = GameTheme.DebriefTile, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(width, 0) };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", Constant("small_gap") / 2 + 2);
        var colour = Tones.Paint(line.Tone);
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", Constant("small_gap") + 2);
        switch (line.Key)
        {
            case "gear":
                // The gear a climber checks, each by its picture, ticked or crossed.
                foreach (var (item, picture) in new[] { ("crampons", "crampons"), ("lamp", "headlamp"), ("water", "water") })
                {
                    top.AddChild(new GearCheck(picture, !(line.Items ?? []).Contains(item), Constant("gear_icon")));
                }
                break;
            case "frostbite":
                foreach (var part in line.Items ?? [])
                {
                    top.AddChild(Icons.GlyphPicture(part == "face" ? "face" : "hand", Constant("tile_icon"), colour));
                }
                break;
            default:
                top.AddChild(Icons.GlyphPicture(Tones.Glyph(line.Key), Constant("tile_icon"), colour));
                if (line.Short is { } brief)
                {
                    top.AddChild(new Label { Text = brief, ThemeTypeVariation = GameTheme.TileValue, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
                }
                break;
        }
        column.AddChild(top);
        if (line.Short is null && line.Key is not ("gear" or "frostbite"))
        {
            column.AddChild(new Label
            {
                Text = line.Value,
                ThemeTypeVariation = GameTheme.TileWords,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        column.AddChild(new Label
        {
            Text = line.Label,
            ThemeTypeVariation = GameTheme.TileCaption,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        tile.AddChild(column);
        return tile;
    }

    /// <summary>The debrief drawn for the window's size: as the climb's screen is, and smaller on a
    /// screen narrower than 16:9, so the column and the plate stand side by side.</summary>
    /// <summary>A title on one line where it fits the column, else on two lines as even as its words
    /// allow ("Evacuated to / Base Camp"), and smaller only where even those don't fit.</summary>
    private static void FitTitle(Label label, float width)
    {
        var font = label.GetThemeFont("font");
        var size = label.GetThemeFontSize("font_size");
        float Wide(string text) => font.GetStringSize(text.ToUpperInvariant(), HorizontalAlignment.Left, -1, size).X;
        var words = label.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var widest = Wide(label.Text);
        if (widest > width && words.Length > 1)
        {
            var lines = Enumerable.Range(1, words.Length - 1)
                .Select(cut => (string.Join(' ', words[..cut]), string.Join(' ', words[cut..])))
                .MinBy(split => Math.Max(Wide(split.Item1), Wide(split.Item2)));
            label.Text = $"{lines.Item1}\n{lines.Item2}";
            label.AddThemeConstantOverride("line_spacing", -size / 5);
            widest = Math.Max(Wide(lines.Item1), Wide(lines.Item2));
        }
        if (widest > width)
        {
            label.AddThemeFontSizeOverride("font_size", (int)Math.Floor(size * width / widest));
        }
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var narrow = Math.Min(1.0, size.X / size.Y / (16.0 / 9.0));
        var scale = InterfaceScale.Of(size.X, size.Y) * narrow;
        if (Math.Abs(scale - _scale) < 1e-9)
        {
            return;
        }
        _scale = scale;
        Theme = GameTheme.Build(scale);
    }

    private void Refit()
    {
        var before = _scale;
        Fit();
        if (Math.Abs(before - _scale) > 1e-9 && Column is not null)
        {
            Rebuild();
        }
    }

    /// <summary>A piece of gear checked before setting off, by its picture, with a tick of the ice's
    /// blue, or a cross in red where the check was skipped.</summary>
    private sealed partial class GearCheck : Control
    {
        private readonly Texture2D _picture;
        private readonly bool _checked;

        public GearCheck(string picture, bool isChecked, float size)
        {
            _picture = Icons.Of(picture);
            _checked = isChecked;
            CustomMinimumSize = new Vector2(size * 1.18f, size);
            MouseFilter = MouseFilterEnum.Ignore;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        public override void _Draw()
        {
            var size = Size.Y;
            DrawTextureRect(_picture, new Rect2(0, 0, size, size), false, _checked ? Colors.White : new Color(1, 1, 1, 0.55f));
            var radius = size * 0.2f;
            var centre = new Vector2(Size.X - radius, size - radius);
            var colour = (_checked ? Palette.Ice : Palette.Danger).Paint();
            DrawCircle(centre, radius + 1.5f, Palette.Night.Paint());
            DrawCircle(centre, radius, colour);
            var ink = Palette.Night.Paint();
            var width = Math.Max(1.5f, radius / 3.2f);
            var r = radius * 0.5f;
            if (_checked)
            {
                DrawPolyline([centre + new Vector2(-r, 0), centre + new Vector2(-r * 0.25f, r * 0.75f), centre + new Vector2(r, -r * 0.7f)], ink, width, true);
            }
            else
            {
                DrawLine(centre + new Vector2(-r, -r), centre + new Vector2(r, r), ink, width, true);
                DrawLine(centre + new Vector2(-r, r), centre + new Vector2(r, -r), ink, width, true);
            }
        }
    }
}
