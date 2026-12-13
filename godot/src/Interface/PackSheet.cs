using System;
using System.Collections.Generic;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The pack, on a sheet over the climb (#406, docs/design/godot-interface.md → The pack): its load
/// at the right of its name, the pack's weight and the climber's in all, on a meter under it that
/// turns the rope's orange as the load grows heavy; each item drawn, named, and how many, the chosen
/// one saying what it's for; and what's worn and carried besides, drawn smaller.
/// </summary>
public sealed partial class PackSheet : Sheet
{
    /// <summary>The load the meter is full at, in kilograms, as today's pack screen has it.</summary>
    private const double FullLoad = 20;

    private PackView _view;

    public PackSheet(PackView view)
    {
        _view = view;
    }

    /// <summary>Shows the pack as it is now.</summary>
    public void Show(PackView view)
    {
        _view = view;
        Rebuild(Hud);
    }

    protected override string Eyebrow => Words.Pack.Say("eyebrow");

    protected override string Title => Words.Pack.Say("panel-title");

    protected override string? Lead => _view.Where;

    /// <summary>The load at the right of the pack's name: the pack's weight, and the climber's in all.</summary>
    protected override Control? Aside()
    {
        var load = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        load.AddThemeConstantOverride("separation", 0);
        var weight = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        weight.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        var kilograms = Words.Pack.Say("kilograms", ("kilograms", "|")).Split('|');
        weight.AddChild(new Label { Text = Words.Language.Write(Math.Round(_view.Weight, 1)), ThemeTypeVariation = GameTheme.BigReading, MouseFilter = MouseFilterEnum.Ignore });
        weight.AddChild(Baseline.Unit(this, kilograms[^1].Trim(), GameTheme.BigReading, GameTheme.ReadoutUnit));
        load.AddChild(weight);
        load.AddChild(new Label
        {
            Text = Words.Hud.Say("pack.in-all", ("total", Words.Language.Write(Math.Round(_view.Total, 1)))),
            ThemeTypeVariation = GameTheme.Chip,
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        return load;
    }

    /// <summary>The load's meter under the pack's name, turning the ice's blue, then the rope's
    /// orange, as the load grows heavy.</summary>
    protected override Control? UnderTitle()
    {
        var share = _view.Total / FullLoad;
        var gauge = new Gauge
        {
            CustomMinimumSize = new Vector2(0, Constant("meter")),
            Fill = (share > 0.75 ? Palette.Rope : share > 0.55 ? Palette.Ice : Palette.Snow).Paint(),
        };
        gauge.Show(share);
        var spaced = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        spaced.AddThemeConstantOverride("margin_top", GetThemeConstant("small_gap", GameTheme.Hud));
        spaced.AddThemeConstantOverride("margin_bottom", GetThemeConstant("small_gap", GameTheme.Hud));
        spaced.AddChild(gauge);
        return spaced;
    }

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
        column.AddChild(Gap(gap));
        column.AddChild(Section(Words.Hud.Say("pack.items")));
        column.AddChild(Gap(small));
        var lines = new VBoxContainer { ThemeTypeVariation = GameTheme.Lines, MouseFilter = MouseFilterEnum.Ignore };
        foreach (var row in _view.Rows)
        {
            lines.AddChild(new PackLine(row, Words, Constant("icon")) { Key = row.Item });
        }
        column.AddChild(lines);

        column.AddChild(Gap(gap));
        column.AddChild(Section(Words.Hud.Say("pack.worn")));
        column.AddChild(Gap(small + small / 2));
        var worn = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        worn.AddThemeConstantOverride("h_separation", gap + small);
        worn.AddThemeConstantOverride("v_separation", small + small / 2);
        foreach (var thing in _view.Worn)
        {
            var chip = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            chip.AddThemeConstantOverride("separation", small);
            chip.AddChild(Icons.Picture(thing, Constant("small_icon"), Palette.Mist.Paint()));
            chip.AddChild(new Label { Text = Words.Pack.Say($"worn.{thing}"), ThemeTypeVariation = GameTheme.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
            worn.AddChild(chip);
        }
        column.AddChild(Indented(worn));

    }

    /// <summary>An item's line: its picture, its name, how many, and once it's chosen what it's for
    /// and what Enter does with it.</summary>
    private sealed partial class PackLine : Line
    {
        private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
        private readonly Label _note;
        private readonly Label _count;
        private readonly TextureRect _icon;

        public PackLine(PackRow row, Words words, int icon)
        {
            _row.AddThemeConstantOverride("separation", icon / 2);
            _icon = Icons.Picture(row.Item, icon, Palette.Snow.Paint());
            _icon.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            _row.AddChild(_icon);
            var words_ = new VBoxContainer { ThemeTypeVariation = GameTheme.LineWords, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            NameLabel.Text = words.Pack.Say($"item.{row.Item}");
            NameLabel.ThemeTypeVariation = GameTheme.ItemName;
            words_.AddChild(NameLabel);
            var note = words.Pack.Say($"why.{row.Item}");
            if (row.Store is { } store)
            {
                note = $"{store}.  {note}";
            }
            _note = new Label { Text = note, ThemeTypeVariation = GameTheme.ItemNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false, MouseFilter = MouseFilterEnum.Ignore };
            words_.AddChild(_note);
            _row.AddChild(words_);
            _count = new Label
            {
                Text = words.Pack.Say($"count.{row.Item}", ("count", words.Language.Write(row.Count))),
                ThemeTypeVariation = GameTheme.ItemCount,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _row.AddChild(_count);
            if (row.Count <= 0)
            {
                _icon.SelfModulate = Palette.Snow.WithAlpha(0.35).Paint();
            }
        }

        protected override Control Content => _row;

        protected override void Brighten(float lit)
        {
            base.Brighten(lit);
            _count.Modulate = NameLabel.Modulate;
            _icon.Modulate = NameLabel.Modulate;
            var open = lit > 0.5f;
            if (_note.Visible != open)
            {
                _note.Visible = open;
            }
        }
    }
}
