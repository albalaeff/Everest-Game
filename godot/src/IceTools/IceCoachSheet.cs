using System;
using System.Collections.Generic;
using Everest.Core;
using Everest.Interface;
using Godot;

namespace Everest.IceTools;

/// <summary>
/// The coach's sheet at the foot of a face of ice (#456), while the body climbs for the player: how
/// the tools go up a face, drawn more than written (where to look, which button swings which hand's
/// tool, the ring on the ice in its three colours, the picks in turn up the face with the feet after
/// them, the last over the lip), and the choice of climbing it themselves or letting the body climb it.
/// The body waits at the foot till they choose; closed without a choice, the body climbs.
/// </summary>
public sealed partial class IceCoachSheet : Sheet
{
    /// <summary>The ring's colours on the ice: where a pick would bite soundly, poorly, or not at all.</summary>
    public static readonly Color Sound = new(0.49f, 0.89f, 0.6f);
    public static readonly Color Poor = Palette.Sun.Paint();
    public static readonly Color Out = Palette.Danger.Paint();

    private Label? _name;
    private Label? _note;
    private bool _answered;

    /// <summary>Said once, with whether the player climbs the face themselves.</summary>
    public event Action<bool>? Answered;

    protected override string? Eyebrow => Words.Hud.Say("ice.coach");

    protected override string Title => Words.Hud.Say("coach.ice");

    protected override string? Glyph => "ice-wall";

    public override IEnumerable<(Hint Hint, string Words)> Hints()
    {
        yield return (Hint.Choose, Words.Hud.Say("key.choose"));
        yield return (Hint.Use, Words.Hud.Say("key.use"));
        yield return (Hint.Close, Words.Hud.Say("key.hand-back"));
    }

    public override void _ExitTree()
    {
        // Closed with no choice made (Esc, or another sheet opened over it): the body climbs.
        Answer(false);
    }

    protected override void Build(VBoxContainer column)
    {
        var gap = GetThemeConstant("gap", GameTheme.Hud);
        var small = GetThemeConstant("small_gap", GameTheme.Hud);
        var glyph = Constant("glyph");
        column.AddChild(Gap(gap));
        var how = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        how.AddThemeConstantOverride("separation", small + small / 2);
        how.AddChild(Row(glyph, Words.Hud.Say("ice.look"), "look"));
        how.AddChild(Row(glyph, Words.Hud.Say("ice.buttons"), "mouse"));
        how.AddChild(Rings(glyph));
        how.AddChild(Row(glyph, Words.Hud.Say("ice.turns"), "ice-climb"));
        how.AddChild(Row(glyph, Words.Hud.Say("ice.lip"), "lip"));
        column.AddChild(Indented(how));

        column.AddChild(Gap(gap + gap / 2));
        var choices = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        choices.AddThemeConstantOverride("separation", Constant("tile_gap"));
        choices.AddChild(Choice("myself", Icons.Of("ice-tool"), "tile_icon", true));
        choices.AddChild(Choice("body", Icons.Glyph("person"), "glyph_tile_icon", false));
        column.AddChild(Indented(choices));

        column.AddChild(Gap(gap));
        var said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        said.AddThemeConstantOverride("separation", small / 2);
        _name = new Label { ThemeTypeVariation = GameTheme.ItemName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore };
        _note = new Label { ThemeTypeVariation = GameTheme.ItemNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        said.AddChild(_name);
        said.AddChild(_note);
        column.AddChild(Indented(said));
        Tell("myself");
    }

    /// <summary>A line of the how: its glyph, and a few words beside it.</summary>
    private static HBoxContainer Row(int size, string words, string glyph)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", size / 2);
        row.AddChild(Icons.GlyphPicture(glyph, size, Palette.Ice.Paint()));
        row.AddChild(new Label
        {
            Text = words,
            ThemeTypeVariation = GameTheme.LineNote,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        return row;
    }

    /// <summary>The ring on the ice in its three colours, each with its word.</summary>
    private HBoxContainer Rings(int size)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", size / 2);
        foreach (var (colour, words) in new[] { (Sound, "ice.sound"), (Poor, "ice.poor"), (Out, "ice.out") })
        {
            var one = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            one.AddThemeConstantOverride("separation", size / 4);
            one.AddChild(new Ring(colour) { CustomMinimumSize = new Vector2(size, size) });
            one.AddChild(new Label { Text = Words.Hud.Say(words), ThemeTypeVariation = GameTheme.LineNote, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
            row.AddChild(one);
        }
        return row;
    }

    private Tile Choice(string key, Texture2D picture, string pictureSize, bool myself)
    {
        var tile = new Tile(picture, null, "tile", pictureSize) { Key = key };
        tile.Chosen += _ => Tell(key);
        tile.Pressed += _ => Answer(myself);
        return tile;
    }

    private void Tell(string key)
    {
        _name!.Text = Words.Hud.Say($"ice.{key}");
        _note!.Text = Words.Hud.Say($"ice.{key}-note");
    }

    private void Answer(bool myself)
    {
        if (_answered)
        {
            return;
        }
        _answered = true;
        Answered?.Invoke(myself);
    }

    /// <summary>The ring a pick would go in at, as it's drawn on the ice: a ring with a dot at its middle.</summary>
    private sealed partial class Ring(Color colour) : Control
    {
        public Ring()
            : this(Colors.White)
        {
        }

        public override void _Draw()
        {
            var middle = Size / 2;
            var radius = Math.Min(Size.X, Size.Y) * 0.36f;
            DrawArc(middle, radius, 0, Mathf.Tau, 48, colour, Math.Max(2, radius * 0.22f), antialiased: true);
            DrawCircle(middle, radius * 0.22f, colour, antialiased: true);
        }
    }
}
