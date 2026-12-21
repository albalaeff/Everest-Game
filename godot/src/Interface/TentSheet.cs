using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The tent's screen (#487, docs/design/godot-interface.md → The tent): a sheet at the right over the
/// tent's inside, which the camps draw round the climber sat on their mat. Drawn in squares, not
/// listed, each with its number under it: the stores, each by the gear's picture with its amount, the
/// water and the gas on meters; the chores, each by its glyph with how long it takes, the one in hand
/// ringed in the rope's orange as it goes, with the time it has left, and one that can't begin faint,
/// what it lacks on a red mark in its corner; and what can be done now: drink, eat a bar, the pack,
/// the devices, the way out. The camp over the tent's name, how the climber feels under it, each
/// feeling by its glyph (the clock and the height stay on the climb's own plates). The chosen square
/// alone is named, with what it takes and gives as glyphs with numbers, under the squares; the
/// stove's warning or the night's under that. It lasts while the climber is in the tent: Esc pauses
/// the climb, and T, or the door's square, goes out.
/// </summary>
public sealed partial class TentSheet : Sheet
{
    private readonly TentFacts _facts;
    private readonly Dictionary<string, Tile> _tiles = [];
    private readonly Dictionary<string, Label> _amounts = [];
    private TentState _state;
    private TentPanel _panel = null!;
    private (Words Words, TentReadout Readout)? _readout;
    private string _shape = "";
    private string? _chosen;
    private VBoxContainer? _said;

    /// <param name="facts">The tents' numbers and the canister's gas, from the knowledge base.</param>
    /// <param name="state">The climber's tent, body and pack as the core has them now.</param>
    public TentSheet(TentFacts facts, TentState state)
    {
        _facts = facts;
        _state = state;
    }

    /// <summary>Said when a chore's square is used: to begin it, or to stop it if it's the one in
    /// hand. Never for a chore that can't begin.</summary>
    public event Action<Chore, bool>? ChoreUsed;

    /// <summary>Said when a square of what can be done now is used, if it can be.</summary>
    public event Action<TentAct>? ActUsed;

    public override bool Lasting => true;

    /// <summary>Where the tent is, over its name; the panel is read anew here, first thing as the sheet
    /// is built, in the words it's built in.</summary>
    protected override string? Eyebrow
    {
        get
        {
            _panel = Readout().Of(_state);
            return _panel.Where;
        }
    }

    protected override string Title => Words.Tent.Say("title");

    protected override string? Glyph => "tent";

    protected override string? FirstChosen => _panel.Chores.FirstOrDefault(chore => chore.Doing) is { } doing
        ? Key(doing.Chore)
        : Key(Chore.Melt);

    /// <summary>How the climber feels under the tent's name, each feeling by its glyph, and the sleep
    /// they slept.</summary>
    protected override Control? UnderTitle()
    {
        var marks = _panel.Feel.ToList();
        if (_panel.Slept is { } slept)
        {
            marks.Add(new TentMark(slept.Glyph, slept.Text));
        }
        var flow = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        flow.AddThemeConstantOverride("h_separation", gap);
        flow.AddThemeConstantOverride("v_separation", GetThemeConstant("small_gap", GameTheme.Hud));
        foreach (var mark in marks)
        {
            flow.AddChild(Mark(mark));
        }
        var spaced = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        spaced.AddThemeConstantOverride("margin_top", GetThemeConstant("small_gap", GameTheme.Hud));
        spaced.AddChild(flow);
        return spaced;
    }

    private bool CanUse =>
        _panel.Chores.Any(chore => Key(chore.Chore) == _chosen && Able(chore))
        || _panel.Doings.Any(doing => Key(doing.Act) == _chosen && doing.Able);

    public override IEnumerable<(Hint Hint, string Words)> Hints()
    {
        yield return (Hint.Choose, Words.Hud.Say("key.choose"));
        if (CanUse)
        {
            yield return (Hint.Use, Words.Hud.Say("key.do"));
        }
        yield return (Hint.Leave, Words.Tent.Say("leave"));
    }

    /// <summary>Shows the tent as it is now: its numbers change in place, and the sheet is built anew
    /// only when what's on it changes (a chore begun, a store run out, a symptom felt).</summary>
    public void Show(TentState state)
    {
        _state = state;
        var panel = Readout().Of(state);
        if (Shape(panel) != _shape)
        {
            Rebuild(Hud);
            return;
        }
        _panel = panel;
        foreach (var store in panel.Stores)
        {
            if (_tiles.TryGetValue(Key(store), out var tile))
            {
                tile.Meter = store.Share;
            }
            Amount(Key(store), store.Amount);
        }
        foreach (var chore in panel.Chores)
        {
            if (_tiles.TryGetValue(Key(chore.Chore), out var tile))
            {
                tile.Progress = Progress(chore);
            }
            Amount(Key(chore.Chore), Amount(chore));
        }
        foreach (var doing in panel.Doings)
        {
            Amount(Key(doing.Act), doing.Count);
        }
        Tell();
    }

    protected override void Build(VBoxContainer column)
    {
        _tiles.Clear();
        _amounts.Clear();
        _shape = Shape(_panel);
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        column.AddChild(Gap(gap + gap / 2));
        column.AddChild(Indented(Row(_panel.Stores.Select(store => Cell(Store(store), store.Amount, store.None ? Palette.Faint : Palette.Snow)))));
        column.AddChild(Gap(gap));
        column.AddChild(Indented(new Rule()));
        column.AddChild(Gap(gap));
        column.AddChild(Indented(Row(_panel.Chores.Select(chore => Cell(ChoreTile(chore), Amount(chore), chore.Doing ? Palette.Rope : Able(chore) ? Palette.Mist : Palette.Faint)))));
        column.AddChild(Gap(Constant("tent_gap")));
        column.AddChild(Indented(Row(_panel.Doings.Select(doing => Cell(DoingTile(doing), doing.Count, doing.Able ? Palette.Snow : Palette.Faint)))));
        column.AddChild(Gap(gap + gap / 2));
        _said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _said.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        column.AddChild(Indented(_said));
        if (_panel.Note is { } note)
        {
            column.AddChild(Gap(gap + gap / 2));
            var plate = new Plate(GameTheme.PlateSmall, note.Danger) { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            plate.AddChild(Mark(new TentMark(note.Glyph, note.Text), GameTheme.Status, note.Danger ? Palette.Snow : Palette.Ice, null));
            column.AddChild(Indented(plate));
        }
        Tell();
    }

    /// <summary>A row of squares, as many as the tent's five across.</summary>
    private HBoxContainer Row(IEnumerable<Control> cells)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("tent_gap"));
        foreach (var cell in cells)
        {
            row.AddChild(cell);
        }
        return row;
    }

    /// <summary>A square with its number under it, in <paramref name="colour"/>: an amount, how long a
    /// chore takes or has left; a blank line keeps the row even where there's none.</summary>
    private VBoxContainer Cell(Tile tile, string? amount, Rgba colour)
    {
        _tiles[tile.Key] = tile;
        tile.Chosen += Choose;
        var cell = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        cell.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        cell.AddChild(tile);
        var label = new Label
        {
            Text = amount ?? Blank,
            ThemeTypeVariation = GameTheme.TileCount,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = new Vector2(Constant("tent_tile"), 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeColorOverride("font_color", colour.Paint());
        _amounts[tile.Key] = label;
        cell.AddChild(label);
        return cell;
    }

    /// <summary>Writes a square's number anew, where it has changed.</summary>
    private void Amount(string key, string? amount)
    {
        if (_amounts.TryGetValue(key, out var label) && label.Text != (amount ?? Blank))
        {
            label.Text = amount ?? Blank;
        }
    }

    /// <summary>Under a chore: the time it has left in hand, else how long it takes; the night's sleep
    /// by the hour it wakes, in hand or not (its hours left are too long for the square, and said
    /// under the squares); nothing for the guitar.</summary>
    private string? Amount(TentChoreView chore) => chore.Doing && chore.Chore != Chore.Sleep
        ? chore.Left
        : chore.Chore == Chore.Sleep
            ? Readouts.Clock(_facts.Numbers.Wake / 3600)
            : chore.Marks.FirstOrDefault(mark => mark.Glyph == "clock")?.Text;

    private static double? Progress(TentChoreView chore) => chore.Doing && chore.Left is not null ? chore.Progress : null;

    private bool Able(TentChoreView chore) => chore.Doing || chore.Able && !_panel.Asleep;

    private Tile Store(TentStore store) =>
        new(Icons.Of(store.Picture), null, "tent_tile", "tent_picture", none: store.None) { Key = Key(store), Meter = store.Share };

    private Tile ChoreTile(TentChoreView chore)
    {
        var able = Able(chore);
        var tile = new Tile(Icons.Glyph(chore.Glyph), null, "tent_tile", "tent_glyph", none: !able)
        {
            Key = Key(chore.Chore),
            Badge = chore.Lacks,
            Tint = (chore.Doing ? Palette.Rope : Palette.Snow).Paint(),
            Progress = Progress(chore),
        };
        tile.Pressed += _ =>
        {
            if (able)
            {
                ChoreUsed?.Invoke(chore.Chore, chore.Doing);
            }
        };
        return tile;
    }

    private Tile DoingTile(TentDoing doing)
    {
        var tile = new Tile(Icons.Glyph(doing.Glyph), null, "tent_tile", "tent_glyph", none: !doing.Able) { Key = Key(doing.Act) };
        tile.Pressed += _ =>
        {
            if (doing.Able)
            {
                ActUsed?.Invoke(doing.Act);
            }
        };
        return tile;
    }

    private void Choose(Tile tile)
    {
        var couldUse = CanUse;
        _chosen = tile.Key;
        if (CanUse != couldUse)
        {
            TellHints();
        }
        Tell();
    }

    /// <summary>The chosen square's name, and what it holds, takes or gives, under the squares.</summary>
    private void Tell()
    {
        if (_said is null)
        {
            return;
        }
        foreach (var child in _said.GetChildren())
        {
            _said.RemoveChild(child);
            child.QueueFree();
        }
        var (name, marks) = Said(_chosen ?? FirstChosen);
        if (name is null)
        {
            return;
        }
        _said.AddChild(new Label { Text = name, ThemeTypeVariation = GameTheme.ItemName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        if (marks.Count == 0)
        {
            return;
        }
        var flow = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("h_separation", GetThemeConstant("gap", GameTheme.Hud));
        flow.AddThemeConstantOverride("v_separation", GetThemeConstant("small_gap", GameTheme.Hud));
        foreach (var mark in marks)
        {
            flow.AddChild(Mark(mark));
        }
        _said.AddChild(flow);
    }

    private (string? Name, IReadOnlyList<TentMark> Marks) Said(string? key)
    {
        if (_panel.Stores.FirstOrDefault(store => Key(store) == key) is { } store)
        {
            return (store.Name, [new TentMark(store.Key switch { "water" => "drop", "gas" => "flame", "bars" or "meals" => "food", _ => "oxygen" }, store.Amount)]);
        }
        if (_panel.Chores.FirstOrDefault(chore => Key(chore.Chore) == key) is { } chore)
        {
            return (chore.Name, chore.Marks);
        }
        if (_panel.Doings.FirstOrDefault(doing => Key(doing.Act) == key) is { } doing)
        {
            return (doing.Name, doing.Count is { } count ? [new TentMark(doing.Glyph, count)] : []);
        }
        return (null, []);
    }

    /// <summary>A glyph with its word or number beside it: the glyph in the ice's blue, the word
    /// faint; both red for a danger, and the glyph crossed out for what a chore lacks.</summary>
    private Control Mark(TentMark mark)
    {
        var red = mark.Lacking || mark.Danger;
        return Mark(mark, GameTheme.Chip, red ? Palette.Danger : Palette.Ice, red ? Palette.Danger : null);
    }

    /// <summary>A glyph in <paramref name="glyph"/> with its words beside it in <paramref name="look"/>,
    /// in <paramref name="words"/> if given.</summary>
    private Control Mark(TentMark mark, string look, Rgba glyph, Rgba? words)
    {
        var size = Constant("mark");
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        row.AddChild(mark.Lacking ? new Crossed(mark.Glyph, size, glyph.Paint()) : Icons.GlyphPicture(mark.Glyph, size, glyph.Paint()));
        var label = new Label { Text = mark.Text, ThemeTypeVariation = look, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        if (words is { } colour)
        {
            label.AddThemeColorOverride("font_color", colour.Paint());
        }
        row.AddChild(label);
        return row;
    }

    /// <summary>The panel's own words, read for the sheet's language.</summary>
    private TentReadout Readout()
    {
        if (_readout is not { } made || made.Words != Words)
        {
            var words = Words;
            made = (words, new TentReadout(words.Tent, _facts.Numbers, _facts.Canister, camp => words.Pack.Say($"camp.{camp}")));
            _readout = made;
        }
        return made.Readout;
    }

    /// <summary>What's on the sheet, but for the numbers that change in place: a change of it builds
    /// the sheet anew.</summary>
    private static string Shape(TentPanel panel) => string.Join('|',
        panel.Where,
        string.Join(',', panel.Feel),
        panel.Slept?.Text,
        panel.Note,
        panel.Asleep,
        string.Join(',', panel.Stores.Select(store => store.None)),
        string.Join(',', panel.Chores.Select(chore => $"{chore.Able}{chore.Doing}{chore.Lacks}{chore.Left is null}{string.Join(';', chore.Marks.Where(_ => !chore.Doing))}")),
        string.Join(',', panel.Doings.Select(doing => doing.Able)));

    /// <summary>A no-break space: an empty line that keeps its height.</summary>
    private const string Blank = "\u00a0";

    private static string Key(TentStore store) => $"store.{store.Key}";

    private static string Key(Chore chore) => $"chore.{TentReadout.Kebab(chore)}";

    private static string Key(TentAct act) => $"do.{TentReadout.Kebab(act)}";

    /// <summary>A glyph crossed out: what a chore lacks.</summary>
    private sealed partial class Crossed : Control
    {
        private readonly Texture2D _glyph;
        private readonly Color _colour;

        public Crossed(string glyph, int size, Color colour)
        {
            _glyph = Icons.Glyph(glyph);
            _colour = colour;
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            CustomMinimumSize = new Vector2(size, size);
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        public override void _Draw()
        {
            DrawTextureRect(_glyph, new Rect2(Vector2.Zero, Size), false, _colour);
            var width = Math.Max(1.5f, Size.X / 11);
            var from = new Vector2(Size.X * 0.08f, Size.Y * 0.92f);
            var to = new Vector2(Size.X * 0.92f, Size.Y * 0.08f);
            DrawLine(from, to, Palette.Night.Paint(), width * 2.6f, true);
            DrawLine(from, to, _colour, width, true);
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
