using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The self-check, on a sheet over the climb (#406, docs/design/godot-interface.md → The
/// self-check): how the climber feels, in words, as today's game has it, never as a bar of health;
/// what they notice, the cold's injuries in the danger's red; the one number they can read, the pulse
/// oximeter on their finger; and their fingers' colour, as they'd look at them.
/// </summary>
public sealed partial class BodySheet : Sheet
{
    /// <summary>The symptoms that are the cold's injuries, drawn in the danger's red.</summary>
    private static readonly HashSet<string> Injuries = ["frostnip", "frostbite", "numb-fingers", "numb-face", "shivering", "confused", "unconscious"];

    private BodyView _view;

    public BodySheet(BodyView view)
    {
        _view = view;
    }

    public void Show(BodyView view)
    {
        _view = view;
        Rebuild(Hud);
    }

    protected override string Eyebrow => Words.Hud.Say("body.eyebrow");

    protected override string Title => Words.Hud.Say("body.title");

    public override IEnumerable<(Hint Hint, string Words)> Hints() => [(Hint.Close, Words.Hud.Say("key.close"))];

    protected override void Build(VBoxContainer column)
    {
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        column.AddChild(Gap(gap + small * 3));
        column.AddChild(Section(Words.Hud.Say("body.feel")));
        var feel = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        feel.AddThemeConstantOverride("separation", 0);
        feel.AddChild(new Label { Text = Capital(Words.Tent.Say($"feel.{_view.Tiredness}")), ThemeTypeVariation = GameTheme.BigReading, MouseFilter = MouseFilterEnum.Ignore });
        feel.AddChild(new Label { Text = Words.Hud.Say($"body.pace.{_view.Pace}"), ThemeTypeVariation = GameTheme.Chip, MouseFilter = MouseFilterEnum.Ignore });
        column.AddChild(Indented(feel));

        column.AddChild(Gap(gap + small * 3));
        column.AddChild(Section(Words.Hud.Say("body.symptoms")));
        column.AddChild(Gap(small + small / 2));
        var symptoms = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        symptoms.AddThemeConstantOverride("separation", small);
        if (_view.Symptoms.Count == 0)
        {
            symptoms.AddChild(new Label { Text = Words.Hud.Say("body.nothing"), ThemeTypeVariation = GameTheme.Chip, MouseFilter = MouseFilterEnum.Ignore });
        }
        foreach (var symptom in _view.Symptoms)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", small + small / 2);
            var colour = Injuries.Contains(symptom) ? Palette.Danger : Palette.Ice;
            row.AddChild(new Dot(colour.Paint()));
            var label = new Label { Text = Capital(Words.Tent.Say($"symptom.{symptom}")), ThemeTypeVariation = GameTheme.Prompt, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            if (Injuries.Contains(symptom))
            {
                label.AddThemeColorOverride("font_color", Palette.Danger.Paint());
            }
            row.AddChild(label);
            symptoms.AddChild(row);
        }
        column.AddChild(Indented(symptoms));

        column.AddChild(Gap(gap + small * 3));
        var readings = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        readings.AddThemeConstantOverride("separation", gap * 3);
        var oximeter = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        oximeter.AddThemeConstantOverride("separation", small / 2);
        oximeter.AddChild(new Label { Text = Words.Hud.Say("body.oximeter"), ThemeTypeVariation = GameTheme.Section, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        var number = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        number.AddThemeConstantOverride("separation", small / 2);
        number.AddChild(new Label { Text = _view.Oximeter.ToString(System.Globalization.CultureInfo.InvariantCulture), ThemeTypeVariation = GameTheme.BigReading, MouseFilter = MouseFilterEnum.Ignore });
        number.AddChild(Baseline.Unit(this, "%  SpO₂", GameTheme.BigReading, GameTheme.ReadoutUnit));
        oximeter.AddChild(number);
        // The meter runs from 60 % to 100 %, the oximeter's own range on the mountain.
        var gauge = new Gauge { CustomMinimumSize = new Vector2(0, Constant("meter")), Fill = (_view.Oximeter >= 90 ? Palette.Snow : _view.Oximeter >= 80 ? Palette.Ice : Palette.Rope).Paint() };
        gauge.Show((_view.Oximeter - 60) / 40.0);
        oximeter.AddChild(gauge);
        readings.AddChild(oximeter);

        var fingers = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fingers.AddThemeConstantOverride("separation", small);
        fingers.AddChild(new Label { Text = Words.Hud.Say("body.fingers"), ThemeTypeVariation = GameTheme.Section, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        var state = _view.Oximeter >= 90 ? "warm" : _view.Oximeter >= 80 ? "pale" : "blue";
        var swatch = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        swatch.AddThemeConstantOverride("separation", small + small / 2);
        swatch.AddChild(new Dot(state switch { "warm" => new Color("#e8a89a"), "pale" => new Color("#e9dcd6"), _ => new Color("#a7b4cf") }, 2.2f));
        swatch.AddChild(new Label { Text = Words.Hud.Say($"body.fingers.{state}"), ThemeTypeVariation = GameTheme.Prompt, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        fingers.AddChild(swatch);
        readings.AddChild(fingers);
        column.AddChild(Indented(readings));
    }

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <summary>A round dot of colour, a line's height, or <paramref name="scale"/> times that.</summary>
    private sealed partial class Dot : Control
    {
        private readonly Color _colour;
        private readonly float _scale;

        public Dot(Color colour, float scale = 1)
        {
            _colour = colour;
            _scale = scale;
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }

        public override Vector2 _GetMinimumSize()
        {
            var size = GetThemeFontSize("font_size", GameTheme.Prompt) * 0.5f * _scale;
            return new Vector2(size, size);
        }

        public override void _Draw() => DrawCircle(Size / 2, Size.X / 2, _colour);
    }
}
