using System;
using System.Collections.Generic;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The self-check, on a sheet over the climb (#406, docs/design/godot-interface.md → The
/// self-check): drawn as three dials a climber reads at a glance. How much they have left, as today's
/// game says it in a word (fresh, tired...), never as a number of health; the one number they can
/// read, the pulse oximeter on their finger; and their fingers, the colour they'd see. Under them the
/// pace, by how many of three marks are lit, and what they notice, each by its glyph with its name
/// under it, the cold's injuries in the danger's red.
/// </summary>
public sealed partial class BodySheet : Sheet
{
    /// <summary>The symptoms that are the cold's injuries, drawn in the danger's red.</summary>
    private static readonly HashSet<string> Injuries = ["frostnip", "frostbite", "numb-fingers", "numb-face", "shivering", "confused", "unconscious"];

    /// <summary>Each symptom's glyph (icons/ui/).</summary>
    private static readonly Dictionary<string, string> Glyphs = new()
    {
        ["out-of-breath"] = "lungs",
        ["thirsty"] = "drop",
        ["hungry"] = "food",
        ["sleepy"] = "sleepy",
        ["cold"] = "cold",
        ["shivering"] = "shiver",
        ["confused"] = "alert",
        ["unconscious"] = "alert",
        ["numb-fingers"] = "hand",
        ["numb-face"] = "face",
        ["frostnip"] = "hand",
        ["frostbite"] = "hand",
    };

    /// <summary>How much a climber has left, by how they feel, as a share of the dial.</summary>
    private static readonly Dictionary<string, double> Left = new()
    {
        ["fresh"] = 0.95,
        ["tired"] = 0.62,
        ["profoundly-tired"] = 0.36,
        ["exhausted"] = 0.14,
    };

    private BodyView _view;
    private Control? _close;

    public BodySheet(BodyView view)
    {
        _view = view;
    }

    public void Show(BodyView view)
    {
        _view = view;
        Rebuild(Hud);
    }

    protected override string Title => Words.Hud.Say("body.title");

    protected override string? Glyph => "body";

    // The usual Close cap says Esc, which stows a held device first. Tab always closes just this sheet.
    public override IEnumerable<(Hint Hint, string Words)> Hints() => [];

    private void CloseHint()
    {
        if (_close is { } previous)
        {
            RemoveChild(previous);
            previous.QueueFree();
        }
        var hint = KeyCaps.Pair("Tab", Words.Hud.Say("key.close"), GameTheme.Hint);
        _close = hint;
        AddChild(hint);
        hint.SetAnchorsPreset(LayoutPreset.BottomLeft);
        hint.GrowVertical = GrowDirection.Begin;
        hint.ThemeChanged += Place;
        Place();

        void Place()
        {
            hint.OffsetLeft = hint.OffsetRight = Constant("left");
            hint.OffsetTop = hint.OffsetBottom = -Constant("bottom");
        }
    }

    protected override void Build(VBoxContainer column)
    {
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        column.AddChild(Gap(gap * 2));

        var dials = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        dials.AddThemeConstantOverride("separation", gap * 2);
        dials.AddChild(Strength());
        dials.AddChild(Oximeter());
        dials.AddChild(Fingers());
        column.AddChild(Indented(dials));

        column.AddChild(Gap(gap + small));
        column.AddChild(Indented(Pace()));

        column.AddChild(Gap(gap + small));
        column.AddChild(Indented(new Rule()));
        column.AddChild(Gap(gap));
        column.AddChild(Indented(Symptoms()));
        CloseHint();
    }

    /// <summary>How much the climber has left: a bolt on a dial, the word for how they feel under it.</summary>
    private Control Strength()
    {
        var left = Left.GetValueOrDefault(_view.Tiredness, 0.5);
        var colour = left > 0.75 ? Palette.Snow : left > 0.5 ? Palette.Ice : left > 0.25 ? Palette.Rope : Palette.Danger;
        var dial = new Dial();
        dial.Show(left, colour.Paint());
        dial.AddChild(Icons.GlyphPicture("energy", Constant("symptom"), colour.Paint()));
        return Read(dial, Capital(Words.Tent.Say($"feel.{_view.Tiredness}")));
    }

    /// <summary>The pulse oximeter: its number on a dial that runs from 60 % to 100 %, the
    /// oximeter's own range on the mountain.</summary>
    private Control Oximeter()
    {
        var reading = _view.Oximeter;
        var colour = reading >= 90 ? Palette.Snow : reading >= 80 ? Palette.Ice : reading >= 70 ? Palette.Rope : Palette.Danger;
        var dial = new Dial();
        dial.Show((reading - 60) / 40.0, colour.Paint());
        var number = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        number.AddThemeConstantOverride("separation", 0);
        number.AddChild(new Label { Text = reading.ToString(System.Globalization.CultureInfo.InvariantCulture), ThemeTypeVariation = GameTheme.DialNumber, MouseFilter = MouseFilterEnum.Ignore });
        number.AddChild(Baseline.Unit(this, "%", GameTheme.DialNumber, GameTheme.DialUnit));
        dial.AddChild(number);
        return Read(dial, "SpO₂");
    }

    /// <summary>The fingers: a hand in their colour on a dial of it, the word for it under.</summary>
    private Control Fingers()
    {
        var state = _view.Oximeter >= 90 ? "warm" : _view.Oximeter >= 80 ? "pale" : "blue";
        var colour = state switch { "warm" => new Color("#f0a898"), "pale" => new Color("#ece0da"), _ => new Color("#9fb0d8") };
        var dial = new Dial();
        dial.Show(1, colour with { A = 0.85f });
        dial.AddChild(Icons.GlyphPicture("hand", Constant("symptom"), colour));
        return Read(dial, Capital(Words.Hud.Say($"body.fingers.{state}")));
    }

    /// <summary>A dial with a word under it.</summary>
    private Control Read(Dial dial, string words)
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) + 2);
        column.AddChild(dial);
        column.AddChild(new Label
        {
            Text = words,
            ThemeTypeVariation = GameTheme.Caption,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(Constant("dial"), 0),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        return column;
    }

    /// <summary>The pace: footprints, and three marks, as many lit as the climber is hurrying.</summary>
    private Control Pace()
    {
        var lit = _view.Pace switch { "rest-step" => 1, "faster" => 3, _ => 2 };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        row.AddThemeConstantOverride("separation", small);
        row.AddChild(Icons.GlyphPicture("pace", GetThemeConstant("icon", GameTheme.Hud), Palette.Ice.Paint()));
        row.AddChild(new Control { CustomMinimumSize = new Vector2(small, 0), MouseFilter = MouseFilterEnum.Ignore });
        for (var mark = 1; mark <= 3; mark++)
        {
            var colour = mark > lit ? Palette.Snow.WithAlpha(0.18) : lit == 3 ? Palette.Rope : Palette.Snow;
            row.AddChild(new Pip(colour.Paint()));
        }
        return row;
    }

    /// <summary>What the climber notices, each by its glyph with its name under it.</summary>
    private Control Symptoms()
    {
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        if (_view.Symptoms.Count == 0)
        {
            return new Label { Text = Words.Hud.Say("body.nothing"), ThemeTypeVariation = GameTheme.Chip, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        }
        var grid = new GridContainer { Columns = 4, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", small + small / 2);
        grid.AddThemeConstantOverride("v_separation", small * 2);
        var width = (Constant("dial") * 3 + GetThemeConstant("gap", GameTheme.Hud) * 4 - 3 * (small + small / 2)) / 4;
        foreach (var symptom in _view.Symptoms)
        {
            var landing = symptom.StartsWith("injury.", StringComparison.Ordinal);
            var injury = landing || Injuries.Contains(symptom);
            var colour = (injury ? Palette.Danger : Palette.Snow).Paint();
            var cell = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(width, 0) };
            cell.AddThemeConstantOverride("separation", small);
            var glyph = landing ? "injury" : Glyphs.GetValueOrDefault(symptom, "alert");
            var picture = Icons.GlyphPicture(glyph, Constant("symptom"), colour);
            picture.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            cell.AddChild(picture);
            var name = new Label
            {
                Text = Capital(landing ? Words.Debrief.Say(symptom) : Words.Tent.Say($"symptom.{symptom}")),
                ThemeTypeVariation = GameTheme.SymptomName,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            if (injury)
            {
                name.AddThemeColorOverride("font_color", colour);
            }
            cell.AddChild(name);
            grid.AddChild(cell);
        }
        return grid;
    }

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <summary>One of the pace's marks: a short round bar.</summary>
    private sealed partial class Pip : Control
    {
        private readonly Color _colour;

        public Pip(Color colour)
        {
            _colour = colour;
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }

        public override Vector2 _GetMinimumSize()
        {
            var line = GetThemeConstant("dial_line", GameTheme.Sheet);
            return new Vector2(line * 3.4f, line);
        }

        public override void _Draw()
        {
            var box = new StyleBoxFlat { BgColor = _colour, AntiAliasing = true };
            box.SetCornerRadiusAll((int)(Size.Y / 2));
            DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        }
    }

    /// <summary>A hairline across the sheet.</summary>
    private sealed partial class Rule : Control
    {
        public Rule()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override Vector2 _GetMinimumSize() => new(0, 1);

        public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Palette.Hairline.Paint());
    }
}
