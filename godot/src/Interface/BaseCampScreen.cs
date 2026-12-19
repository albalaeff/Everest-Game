using System;
using System.Linq;
using Everest.Core;
using Everest.Core.BaseCamp;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A screen of Base Camp before a new climb (#489, docs/design/godot-interface.md → Before the climb):
/// Your climber and the pack, with an optional gear check from the pack.
/// At the top, the two steps by their glyphs, a climber and a pack, the one
/// the player is on in the rope's orange, the ones done in the ice's blue; Base Camp's name in small
/// capitals and the screen's own under them. The choices in the column at the left, over the night's
/// shade; at the right, on a dark plate, what the chosen thing means. Esc goes back a step.
/// </summary>
public abstract partial class BaseCampScreen : Screen
{
    /// <summary>The steps' glyphs, in order (icons/ui/).</summary>
    private static readonly string[] Steps = ["person", "pack"];

    private Plate? _plate;
    private VBoxContainer? _said;
    private Tween? _fade;

    protected BaseCampScreen(BaseCampFlow flow)
    {
        Flow = flow;
    }

    /// <summary>What the player says and chooses at Base Camp, the three screens alike.</summary>
    protected BaseCampFlow Flow { get; }

    /// <summary>The climber (0) or the pack, including its optional gear check (1).</summary>
    protected abstract int Step { get; }

    protected abstract string Title { get; }

    /// <summary>A line under the screen's name, if it has one.</summary>
    protected virtual string? Lead => null;

    /// <summary>What stands at the right of the screen's name, if anything (the pack's weight), and
    /// under it the column's width (the load's meter).</summary>
    protected virtual Control? Aside() => null;

    protected virtual Control? UnderTitle() => null;

    protected override int Top() => GetThemeConstant("top", BaseCampTheme.BaseCamp);

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what is (int)NotificationResized or (int)NotificationThemeChanged && _plate is not null)
        {
            PlacePlate();
        }
    }

    protected sealed override void Build()
    {
        var heading = Group(GameTheme.Heading);
        // The steps, and Base Camp's name in small capitals beside them.
        var steps = StepRow();
        steps.AddChild(new Control { CustomMinimumSize = new Vector2(GetThemeConstant("step_line", BaseCampTheme.BaseCamp), 0), MouseFilter = MouseFilterEnum.Ignore });
        steps.AddChild(new Label { Text = Words.Menu.Say("base-camp"), ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        heading.AddChild(steps);
        heading.AddChild(Spacer(GetThemeConstant("step_gap", BaseCampTheme.BaseCamp) - heading.GetThemeConstant("separation")));
        var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var name = new Label
        {
            Text = Title,
            ThemeTypeVariation = GameTheme.SheetTitle,
            Uppercase = true,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        title.AddChild(name);
        if (Aside() is { } aside)
        {
            aside.SizeFlagsVertical = SizeFlags.ShrinkEnd;
            title.AddChild(aside);
        }
        heading.AddChild(title);
        if (UnderTitle() is { } under)
        {
            heading.AddChild(under);
        }
        if (Lead is { } lead)
        {
            heading.AddChild(new Label { Text = lead, ThemeTypeVariation = GameTheme.LineNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore });
        }
        Gap(GameTheme.GapSmall);
        Fill();

        if (_plate is not null)
        {
            RemoveChild(_plate);
            _plate.QueueFree();
        }
        _plate = new Plate { Name = "Said" };
        _said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _said.AddThemeConstantOverride("separation", GetThemeConstant("plate_gap", BaseCampTheme.BaseCamp));
        _plate.AddChild(_said);
        AddChild(_plate);
        // Its wrapped words settle their height once they know their width: the plate shrinks to them.
        _plate.MinimumSizeChanged += () => Callable.From(PlacePlate).CallDeferred();
        PlacePlate();
        Tell();
    }

    /// <summary>Fills the column with the screen's lines, under its heading.</summary>
    protected abstract void Fill();

    /// <summary>Both ways out of Base Camp commit the same choices, including only explicit checks.</summary>
    protected MenuItem Departure(Container into) =>
        Item(into, "set-off", Words.Gear.Say("set-off"), Host.ReplacesClimb ? Words.Screens.Say("replace-climb") : null,
            () => Host.Begin(Flow.Climber.Answers, Flow.Pack.Counts, Flow.Kit));

    protected void GearSummary(VBoxContainer plate)
    {
        var checks = BaseCampFlow.Checks;
        var count = checks.Count(each => Flow.Checked(each.Check));
        Text(plate, GameTheme.ItemName, Words.Screens.Say("gear-count", ("count", count), ("total", checks.Count)), capitals: true);
        if (count < checks.Count)
        {
            plate.AddChild(Wrapped(Words.Screens.Say("gear-risk"), BaseCampTheme.GuideWords));
        }
    }

    /// <summary>Fills the plate at the right with what the chosen thing means.</summary>
    protected abstract void Say(VBoxContainer plate);

    /// <summary>Says anew on the plate what the chosen thing means: once the choice moves, or an
    /// answer changes.</summary>
    protected void Tell()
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
        Say(_said);
        _plate!.Visible = _said.GetChildCount() > 0;
        _plate.ResetSize();
    }

    /// <summary>The plate's words fade in, as the column's do, when the screen comes up.</summary>
    public override void _Ready()
    {
        base._Ready();
        VisibilityChanged += () =>
        {
            if (Visible && _plate is not null)
            {
                FadeIn();
            }
        };
    }

    public override void _EnterTree()
    {
        Callable.From(FadeIn).CallDeferred();
    }

    /// <summary>A glyph of icons/ui/ in the theme's size for these screens, tinted.</summary>
    protected TextureRect Glyph(string name, string size, Color tint)
    {
        var picture = Icons.GlyphPicture(name, GetThemeConstant(size, BaseCampTheme.BaseCamp), tint);
        return picture;
    }

    /// <summary>A gap down a column, <paramref name="height"/> pixels.</summary>
    protected static Control Spacer(int height) => new() { CustomMinimumSize = new Vector2(0, Math.Max(0, height)), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>Words on the plate, wrapped to its width.</summary>
    protected static Label Wrapped(string words, string look) => new()
    {
        Text = words,
        ThemeTypeVariation = look,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>The steps by their glyphs, joined by hairlines.</summary>
    private HBoxContainer StepRow()
    {
        var size = GetThemeConstant("step", BaseCampTheme.BaseCamp);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", size / 3);
        for (var i = 0; i < Steps.Length; i++)
        {
            if (i > 0)
            {
                row.AddChild(new Hairline(i <= Step ? Palette.Ice.WithAlpha(0.7) : Palette.Hairline)
                {
                    CustomMinimumSize = new Vector2(GetThemeConstant("step_line", BaseCampTheme.BaseCamp), Math.Max(1, GetThemeConstant("line", BaseCampTheme.BaseCamp) / 2)),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                });
            }
            var tint = i == Step ? Palette.Rope : i < Step ? Palette.Ice : Palette.Snow.WithAlpha(0.32);
            row.AddChild(Icons.GlyphPicture(Steps[i], size, tint.Paint()));
        }
        return row;
    }

    /// <summary>The plate stands at the right, as wide as the theme says or as fits beside the column.</summary>
    private void PlacePlate()
    {
        if (_plate is null || !IsInstanceValid(_plate))
        {
            return;
        }
        var width = GetThemeConstant("plate_width", BaseCampTheme.BaseCamp);
        var right = GetThemeConstant("plate_right", BaseCampTheme.BaseCamp);
        var column = GetThemeConstant("left", GameTheme.Screen) + GetThemeConstant("width", GameTheme.Screen);
        var room = Size.X - right - column - GetThemeConstant("gap", GameTheme.Hud) * 2;
        width = (int)Math.Max(Math.Min(width, room), width * 0.6f);
        var top = GetThemeConstant("plate_top", BaseCampTheme.BaseCamp);
        _plate.SetAnchorsPreset(LayoutPreset.TopRight);
        _plate.GrowHorizontal = GrowDirection.Begin;
        _plate.GrowVertical = GrowDirection.End;
        _plate.OffsetRight = -right;
        _plate.OffsetLeft = -right - width;
        // As high as what it says: it grows down from its top.
        _plate.OffsetTop = top;
        _plate.OffsetBottom = top;
        _plate.CustomMinimumSize = new Vector2(width, 0);
        _plate.Size = _plate.GetCombinedMinimumSize();
    }

    private void FadeIn()
    {
        if (_plate is null || !IsInsideTree())
        {
            return;
        }
        _fade?.Kill();
        _plate.Modulate = new Color(1, 1, 1, 0);
        _fade = CreateTween();
        _fade.SetPauseMode(Tween.TweenPauseMode.Process);
        _fade.TweenProperty(_plate, "modulate:a", 1f, 0.36).SetDelay(0.08).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    /// <summary>A hairline between two steps.</summary>
    private sealed partial class Hairline : Control
    {
        private readonly Color _colour;

        public Hairline(Rgba colour)
        {
            _colour = colour.Paint();
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), _colour);
    }
}
