using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The pack, on a sheet over the climb (#406, docs/design/godot-interface.md → The pack): drawn, not
/// listed. Its load at the right of its name, the pack's weight, and the climber's in all by a
/// climber's glyph, on a meter that turns the rope's orange as the load grows heavy;
/// each item's picture on a square, how many in its corner, faint if there's none; what's worn and
/// carried besides on smaller squares under them. The chosen thing alone is named, with what it's
/// for, under the squares. Enter uses water or food; at a camp - and + leave one in its store or
/// take one from it, and the camp's words stand under the pack's name.
/// </summary>
public sealed partial class PackSheet : Sheet
{
    /// <summary>The load the meter is full at, in kilograms, as today's pack screen has it.</summary>
    private const double FullLoad = 20;

    /// <summary>How many squares a row of the pack's grid holds.</summary>
    private const int Across = 4;

    private PackView _view;
    private bool _canUse;
    private Label? _name;
    private Label? _note;

    public PackSheet(PackView view)
    {
        _view = view;
    }

    /// <summary>Said when the player uses an item (water, food), and when they leave one in a camp's
    /// store (false) or take one from it (true), by the item's name in content/pack.json.</summary>
    public event Action<string>? Used;

    public event Action<string, bool>? Moved;

    /// <summary>Shows the pack as it is now.</summary>
    public void Show(PackView view)
    {
        _view = view;
        Rebuild(Hud);
    }

    protected override string Title => Words.Pack.Say("panel-title");

    protected override string? Glyph => "pack";

    /// <summary>At a camp, what can be done with its store; nothing on the route.</summary>
    protected override string? Lead => AtCamp ? _view.Where : null;

    private bool AtCamp => _view.Rows.Any(row => row.Store is not null);

    /// <summary>The load at the right of the pack's name: the pack's weight.</summary>
    protected override Control? Aside()
    {
        var weight = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        weight.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        weight.AddChild(new Label { Text = Words.Language.Write(Math.Round(_view.Weight, 1)), ThemeTypeVariation = GameTheme.BigReading, MouseFilter = MouseFilterEnum.Ignore });
        weight.AddChild(Baseline.Unit(this, Kilograms(), GameTheme.BigReading, GameTheme.ReadoutUnit));
        return weight;
    }

    /// <summary>The load's meter under the pack's name, turning the ice's blue, then the rope's
    /// orange, as the load grows heavy; the climber's load in all at its right end.</summary>
    protected override Control? UnderTitle()
    {
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        var share = _view.Total / FullLoad;
        var gauge = new Gauge
        {
            CustomMinimumSize = new Vector2(0, Constant("meter")),
            Fill = (share > 0.75 ? Palette.Rope : share > 0.55 ? Palette.Ice : Palette.Snow).Paint(),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        gauge.Show(share);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", small + small / 2);
        row.AddChild(gauge);
        row.AddChild(Icons.GlyphPicture("person", GetThemeConstant("key_icon", GameTheme.Hud), Palette.Mist.Paint()));
        row.AddChild(new Label
        {
            Text = $"{Words.Language.Write(Math.Round(_view.Total, 1))} {Kilograms()}",
            ThemeTypeVariation = GameTheme.Chip,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        var spaced = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        spaced.AddThemeConstantOverride("margin_top", small);
        spaced.AddChild(row);
        return spaced;
    }

    public override IEnumerable<(Hint Hint, string Words)> Hints()
    {
        yield return (Hint.ChooseInPack, Words.Hud.Say("key.choose"));
        if (_canUse)
        {
            yield return (Hint.Use, Words.Hud.Say("key.use"));
        }
        if (AtCamp)
        {
            yield return (Hint.LeaveTake, Words.Hud.Say("key.leave-take"));
        }
        yield return (Hint.Close, Words.Hud.Say("key.close"));
    }

    protected override void Build(VBoxContainer column)
    {
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        var tileGap = Constant("tile_gap");
        column.AddChild(Gap(gap + gap / 2));
        var grid = new GridContainer { Columns = Across, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", tileGap);
        grid.AddThemeConstantOverride("v_separation", tileGap);
        foreach (var row in _view.Rows)
        {
            // A plain count as "×2"; water in its litres, "1.5 L".
            var number = Words.Language.Write(row.Count);
            var count = Words.Pack.Say($"count.{row.Item}", ("count", number));
            count = count == number ? $"×{count}" : count;
            var tile = new Tile(Icons.Of(row.Item), count, "tile", "tile_icon", none: row.Count <= 0) { Key = row.Item };
            tile.Chosen += _ => Tell(Words.Pack.Say($"item.{row.Item}"), row.Store is { } store ? $"{store}.  {Words.Pack.Say($"why.{row.Item}")}" : Words.Pack.Say($"why.{row.Item}"));
            if (row.Usable)
            {
                tile.Pressed += _ => Used?.Invoke(row.Item);
                tile.FocusEntered += () => ShowUse(true);
                tile.FocusExited += () => ShowUse(false);
            }
            if (AtCamp)
            {
                // Only at a camp: on the route - and + stay the oxygen's.
                tile.Moved += (_, take) =>
                {
                    if (take ? row.More : row.Less)
                    {
                        Moved?.Invoke(row.Item, take);
                    }
                };
            }
            grid.AddChild(tile);
        }
        column.AddChild(Indented(grid));

        // What's worn and carried besides, smaller, under a hairline.
        column.AddChild(Gap(gap));
        column.AddChild(Indented(new Rule()));
        column.AddChild(Gap(gap));
        var worn = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        worn.AddThemeConstantOverride("separation", tileGap);
        foreach (var thing in _view.Worn)
        {
            var tile = new Tile(Icons.Of(thing), null, "small_tile", "small_tile_icon") { Key = thing };
            tile.Chosen += _ => Tell(Words.Pack.Say($"worn.{thing}"), null);
            worn.AddChild(tile);
        }
        column.AddChild(Indented(worn));

        // The chosen thing's name and what it's for.
        column.AddChild(Gap(gap + gap / 2));
        var said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        said.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        _name = new Label { ThemeTypeVariation = GameTheme.ItemName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore };
        _note = new Label { ThemeTypeVariation = GameTheme.ItemNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        said.AddChild(_name);
        said.AddChild(_note);
        column.AddChild(Indented(said));
    }

    private void ShowUse(bool show)
    {
        _canUse = show;
        TellHints();
    }

    private void Tell(string name, string? note)
    {
        _name!.Text = name;
        _note!.Text = note ?? "";
        _note.Visible = note is not null;
    }

    private string Kilograms() => Words.Pack.Say("kilograms", ("kilograms", "|")).Split('|')[^1].Trim();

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
