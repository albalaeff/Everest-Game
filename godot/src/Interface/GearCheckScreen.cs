using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.BaseCamp;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The gear check at Base Camp (#489, as today's `GearCheck`, #196): after the pack, the player ticks
/// what they check of their kit before setting off, the crampons, the headlamp and the water, each by
/// its picture; why each matters stands on the plate at the right while it's chosen. Nothing is
/// ticked to begin with: a check is something the player does, and one they skip catches up with
/// them on the route, not at once. Set off starts the climb with the climber, the pack and the kit
/// chosen. The screen says, small, at its foot, that it's a game model, not instructions for the
/// route.
/// </summary>
public sealed partial class GearCheckScreen : BaseCampScreen
{
    private string? _chosen = BaseCampFlow.Checks[0].Check;

    public GearCheckScreen(BaseCampFlow flow)
        : base(flow)
    {
    }

    protected override int Step => 1;

    protected override string Title => Words.Screens.Say("gear-check");

    protected override string? Lead => Words.Gear.Say("intro");

    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Select, Words.Screens.Say("select")),
        (Hint.Back, Words.Screens.Say("back")),
    ];

    protected override void Fill()
    {
        var lines = Group(GameTheme.Lines);
        foreach (var (check, picture) in BaseCampFlow.Checks)
        {
            var line = new CheckLine { Key = check }.Say(picture, Words.Gear.Say(check), () => Flow.Checked(check), () => Flow.Check(check));
            line.Changed += Tell;
            line.FocusEntered += () =>
            {
                _chosen = check;
                Tell();
            };
            lines.AddChild(line);
        }
        Gap(GameTheme.GapSmall);
        var off = Group(GameTheme.Lines);
        Departure(off).FocusEntered += () =>
        {
            _chosen = null;
            Tell();
        };
        Gap(GameTheme.GapLarge);
        var model = Group(GameTheme.Heading);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        var glyph = Icons.GlyphPicture("alert", GetThemeConstant("key_icon", GameTheme.Hud), Palette.Faint.Paint());
        glyph.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        row.AddChild(glyph);
        row.AddChild(Wrapped(Words.Gear.Say("model"), GameTheme.LineNote));
        model.AddChild(row);
    }

    /// <summary>The chosen check's picture large, and why it matters.</summary>
    protected override void Say(VBoxContainer plate)
    {
        if (_chosen is null)
        {
            GearSummary(plate);
            return;
        }
        var picture = BaseCampFlow.Checks.First(each => each.Check == _chosen).Picture;
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", GetThemeConstant("gap", GameTheme.Hud));
        top.AddChild(Icons.Picture(picture, GetThemeConstant("big_picture", BaseCampTheme.BaseCamp)));
        var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        words.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        var ticked = Flow.Checked(_chosen);
        var state = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        state.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        state.AddChild(Icons.GlyphPicture(ticked ? "check" : "alert", GetThemeConstant("guide_glyph", BaseCampTheme.BaseCamp), (ticked ? Palette.Ice : Palette.Rope).Paint()));
        words.AddChild(state);
        words.AddChild(Wrapped(Words.Gear.Say($"{_chosen}-why"), BaseCampTheme.GuideWords));
        top.AddChild(words);
        plate.AddChild(top);
    }
}
