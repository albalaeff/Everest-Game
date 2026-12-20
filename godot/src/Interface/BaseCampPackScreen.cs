using System;
using System.Collections.Generic;
using Everest.Core;
using Everest.Core.BaseCamp;
using Everest.Simulation;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The pack at Base Camp (#489, as today's `PackScreen`): after Your climber, the player chooses what
/// they carry up the Icefall from Base Camp's store, each thing drawn as many times as a climber
/// carries it, the ones packed bright, the rest faint; the pack's weight at the right of its name,
/// and the climber's load in all on a meter under it that turns the ice's blue and the rope's orange
/// as it grows heavy. It opens on the last pack or the guide's list.
/// The chosen thing's picture, name, weight and what it's for
/// stand on the plate at the right. Set off here or open the optional gear check first.
/// </summary>
public sealed partial class BaseCampPackScreen : BaseCampScreen
{
    /// <summary>What every climber wears and carries anyway (content/pack.json's worn.*).</summary>
    private static readonly string[] Worn = ["ice-axe", "crampons", "harness", "helmet", "headlamp"];

    private PackItem? _chosen = PackItem.Jumar;
    private bool _saveFailed;
    private Label? _weight;
    private Label? _total;
    private Gauge? _meter;

    public BaseCampPackScreen(BaseCampFlow flow)
        : base(flow)
    {
    }

    protected override int Step => 1;

    protected override string Title => Words.Screens.Say("your-pack");

    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Change, Words.Hud.Say("key.leave-take")),
        (Hint.Select, Words.Screens.Say("select")),
        (Hint.Back, Words.Screens.Say("back")),
    ];

    /// <summary>The pack's weight at the right of its name.</summary>
    protected override Control? Aside()
    {
        var weight = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        weight.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        _weight = new Label { ThemeTypeVariation = GameTheme.BigReading, MouseFilter = MouseFilterEnum.Ignore };
        weight.AddChild(_weight);
        weight.AddChild(Baseline.Unit(this, Kilograms(), GameTheme.BigReading, GameTheme.ReadoutUnit));
        return weight;
    }

    /// <summary>The load's meter under the name, the climber's load in all at its right end.</summary>
    protected override Control? UnderTitle()
    {
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        _meter = new Gauge
        {
            CustomMinimumSize = new Vector2(0, GetThemeConstant("meter", GameTheme.Sheet)),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", small + small / 2);
        row.AddChild(_meter);
        row.AddChild(Icons.GlyphPicture("person", GetThemeConstant("key_icon", GameTheme.Hud), Palette.Mist.Paint()));
        _total = new Label { ThemeTypeVariation = GameTheme.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_total);
        var spaced = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        spaced.AddThemeConstantOverride("margin_top", small);
        spaced.AddChild(row);
        Weigh();
        return spaced;
    }

    protected override void Fill()
    {
        var pack = Flow.Pack;
        var lines = Group(GameTheme.Lines);
        foreach (var item in PackChoice.Items)
        {
            var name = PackChoice.Name(item);
            var line = new PackLine { Key = name }.Say(
                Icons.Of(name),
                pack.Most(item),
                () => pack.Counts[item],
                count => pack.Set(item, count),
                () => Count(item));
            line.Changed += () =>
            {
                Weigh();
                Tell();
            };
            line.FocusEntered += () =>
            {
                _chosen = item;
                Tell();
            };
            lines.AddChild(line);
        }

        Gap(GameTheme.GapSmall);
        var actions = Group(GameTheme.Lines);
        Item(actions, "next", Words.Screens.Say("check-gear"), Words.Screens.Say("optional-gear"),
            () => Host.Push(new GearCheckScreen(Flow))).FocusEntered += ShowDeparture;
        Departure(actions).FocusEntered += ShowDeparture;
    }

    internal void SaveFailed()
    {
        Choose("set-off");
        // A repeated failure already has the same message and settled panel height.
        if (!_saveFailed)
        {
            _saveFailed = true;
            Tell();
        }
    }

    private void ShowDeparture()
    {
        _chosen = null;
        Tell();
    }

    protected override void Say(VBoxContainer plate)
    {
        if (_saveFailed)
        {
            var message = Wrapped(Words.Screens.Say("save-failed"), BaseCampTheme.GuideWords);
            message.AddThemeColorOverride("font_color", Palette.Rope.Paint());
            plate.AddChild(message);
        }
        if (_chosen is PackItem item)
        {
            Describe(plate, item);
        }
        else
        {
            GearSummary(plate);
            plate.AddChild(Wrapped(Words.Gear.Say("model"), GameTheme.LineNote));
        }

        Text(plate, GameTheme.Section, Words.Pack.Say("always"), capitals: true);
        var things = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        things.AddThemeConstantOverride("separation", GetThemeConstant("tile_gap", GameTheme.Sheet));
        foreach (var thing in Worn)
        {
            var picture = Icons.Picture(thing, GetThemeConstant("picture", BaseCampTheme.BaseCamp) * 4 / 5);
            picture.TooltipText = Words.Pack.Say($"worn.{thing}");
            picture.MouseFilter = MouseFilterEnum.Pass;
            picture.Modulate = new Color(1, 1, 1, 0.8f);
            things.AddChild(picture);
        }
        plate.AddChild(things);
    }

    /// <summary>The chosen thing: its picture large, its name, what it weighs as packed, and what it's for.</summary>
    private void Describe(VBoxContainer plate, PackItem item)
    {
        var name = PackChoice.Name(item);
        var pack = Flow.Pack;
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", GetThemeConstant("gap", GameTheme.Hud));
        top.AddChild(Icons.Picture(name, GetThemeConstant("big_picture", BaseCampTheme.BaseCamp)));
        var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        words.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        words.AddChild(new Label { Text = Words.Pack.Say($"item.{name}"), ThemeTypeVariation = GameTheme.ItemName, Uppercase = true, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore });
        var weight = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        weight.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        weight.AddChild(new Label { Text = Count(item), ThemeTypeVariation = BaseCampTheme.RowValue, MouseFilter = MouseFilterEnum.Ignore });
        weight.AddChild(new Control { CustomMinimumSize = new Vector2(GetThemeConstant("gap", GameTheme.Hud), 0), MouseFilter = MouseFilterEnum.Ignore });
        weight.AddChild(Icons.GlyphPicture("weight", GetThemeConstant("key_icon", GameTheme.Hud), Palette.Mist.Paint()));
        weight.AddChild(new Label { Text = Words.Pack.Say("kilograms", ("kilograms", Math.Round(pack.Kilograms(item), 2))), ThemeTypeVariation = GameTheme.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        words.AddChild(weight);
        top.AddChild(words);
        plate.AddChild(top);
        plate.AddChild(Wrapped(Words.Pack.Say($"why.{name}"), BaseCampTheme.GuideWords));
    }

    /// <summary>How many of a thing are packed, as the pack writes it: "×2", "1.5 L".</summary>
    private string Count(PackItem item)
    {
        var number = Words.Language.Write(Math.Round(Flow.Pack.Counts[item], 1));
        var count = Words.Pack.Say($"count.{PackChoice.Name(item)}", ("count", number));
        return count == number ? $"×{count}" : count;
    }

    /// <summary>The pack's weight, the load in all, and its meter, as the pack stands.</summary>
    private void Weigh()
    {
        var pack = Flow.Pack;
        if (_weight is not null)
        {
            _weight.Text = Words.Language.Write(Math.Round(pack.Weight, 1));
        }
        if (_total is not null)
        {
            _total.Text = Words.Pack.Say("kilograms", ("kilograms", Math.Round(pack.Total, 1)));
        }
        if (_meter is not null)
        {
            _meter.Fill = (pack.Load switch { Load.Heavy => Palette.Rope, Load.Loaded => Palette.Ice, _ => Palette.Snow }).Paint();
            _meter.Show(pack.Share);
        }
    }

    private string Kilograms() => Words.Pack.Say("kilograms", ("kilograms", "|")).Split('|')[^1].Trim();
}
