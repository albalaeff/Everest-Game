using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Core;
using Everest.Core.BaseCamp;
using Godot;

namespace Everest.Interface;

/// <summary>
/// Your climber (#489, as today's `ClimberScreen`, #145): before a new climb the guide asks who is
/// climbing, and says in plain words what that means on the mountain, again as each answer changes.
/// Each question is a line with its glyph: the age, the height and the weight as numbers stepped by
/// the left and right arrows; the sex as a word; the training and the mountain experience as levels,
/// bars and peaks, with what each means under them; the illnesses had up high and the conditions
/// doctors ask about as glyphs, ticked. It opens on the answers kept from the last climb, or the
/// typical client's. The guide's words stand on the plate at the right, each by its glyph, the
/// cautions in the rope's orange. Next goes on to the pack.
/// </summary>
public sealed partial class ClimberScreen : BaseCampScreen
{
    private static readonly IReadOnlyDictionary<NumberQuestion, string> NumberGlyphs = new Dictionary<NumberQuestion, string>
    {
        [NumberQuestion.Age] = "hourglass",
        [NumberQuestion.Height] = "height",
        [NumberQuestion.Weight] = "weight",
    };

    public ClimberScreen(BaseCampFlow flow)
        : base(flow)
    {
    }

    protected override int Step => 0;

    protected override string Title => Words.Climber.Say("title");

    public override IEnumerable<(Hint Hint, string Words)> Hints()
    {
        var screens = Words.Screens;
        if (GetViewport().GuiGetFocusOwner() is ToggleRow row)
        {
            var down = row.Key == "illness" ? "↓ ↓" : "↓";
            yield return (Hint.Change, screens.Say("browse-answers"));
            yield return (Hint.Select, screens.Say("toggle-answer", ("down", down)));
        }
        else
        {
            yield return (Hint.Change, screens.Say("change"));
            yield return (Hint.Select, screens.Say("select"));
        }
        yield return (Hint.Back, screens.Say("back"));
    }

    protected override void Fill()
    {
        var choice = Flow.Climber;
        var climber = Words.Climber;
        var lines = Group(GameTheme.Lines);
        foreach (var question in Questionnaire.Numbers)
        {
            var name = QuestionName(question);
            lines.AddChild(Watched(new ValueRow { Key = name }.Say(
                NumberGlyphs[question],
                climber.Say(name),
                by => choice.Step(question, by),
                () => Number(question),
                null,
                () => (choice.Number(question) > choice.Limits(question).Min, choice.Number(question) < choice.Limits(question).Max))));
        }
        lines.AddChild(Watched(new ValueRow { Key = "sex" }.Say(
            "sex",
            climber.Say("sex"),
            by => choice.Step(OneQuestion.Sex, by),
            () => new Label { Text = climber.Say($"sex-{choice.Answers.Sex}"), ThemeTypeVariation = BaseCampTheme.RowChoice, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore },
            null,
            () => Ends(OneQuestion.Sex))));
        lines.AddChild(Watched(Level(OneQuestion.Training, "training", "run", peaks: false)));
        lines.AddChild(Watched(Level(OneQuestion.Experience, "experience", "altitude", peaks: true)));
        lines.AddChild(Watched(Ticks(SomeQuestion.Illness, "illness", "alert")));
        lines.AddChild(Watched(Ticks(SomeQuestion.Conditions, "conditions", "body")));
        Gap(GameTheme.GapSmall);
        var next = Group(GameTheme.Lines);
        Item(next, "next", Words.Screens.Say("to-pack"), null, () => Host.Push(new BaseCampPackScreen(Flow)));
    }

    /// <summary>The guide's words, each by its glyph.</summary>
    protected override void Say(VBoxContainer plate)
    {
        var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        heading.AddChild(Glyph("guide", "guide_glyph", Palette.Ice.Paint()));
        heading.AddChild(new Label { Text = Words.Climber.Say("guide"), ThemeTypeVariation = GameTheme.Section, Uppercase = true, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        var advice = new Advice(plate.GetParent<Plate>(), Column)
        {
            AccessibilityRegion = true,
            AccessibilityName = Words.Climber.Say("guide"),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.MaximizeFirst,
        };
        var pages = Wrapped("↑\u00a0PgUp/LB   ↓\u00a0PgDn/RB", GameTheme.Hint);
        pages.HorizontalAlignment = HorizontalAlignment.Right;
        pages.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var bar = advice.GetVScrollBar();
        pages.Visible = bar.Visible;
        bar.VisibilityChanged += () => pages.Visible = bar.Visible;
        heading.AddChild(pages);
        plate.AddChild(heading);
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", plate.GetThemeConstant("separation"));
        advice.AddChild(rows);
        plate.AddChild(advice);
        foreach (var line in Flow.Guide.Lines(Flow.Climber.Answers))
        {
            var (glyph, caution) = GuideGlyphs.Of(line.Name);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", GetThemeConstant("glyph_gap", BaseCampTheme.BaseCamp));
            var picture = Glyph(glyph, "guide_glyph", (caution ? Palette.Rope : Palette.Ice).Paint());
            picture.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            row.AddChild(picture);
            var fills = line.Fills.Select(fill => (fill.Key, (object)fill.Value)).ToArray();
            row.AddChild(Wrapped(Words.Climber.Say(line.Name, fills), BaseCampTheme.GuideWords));
            rows.AddChild(row);
        }
    }

    /// <summary>Grow with the guide's words, stopping above the bottom margin. Only the words
    /// scroll, so the guide's name and the page controls stay in view.</summary>
    private sealed partial class Advice(Plate panel, Control questions) : ScrollContainer
    {
        public override void _Ready()
        {
            GetViewport().SizeChanged += Fit;
            ItemRectChanged += Fit;
            panel.SortChildren += Fit;
            Fit();
        }

        public override void _ExitTree()
        {
            GetViewport().SizeChanged -= Fit;
            ItemRectChanged -= Fit;
            panel.SortChildren -= Fit;
        }

        private void Fit()
        {
            var bottom = GetThemeConstant("hints_bottom", GameTheme.Screen) + GetThemeStylebox("panel", GameTheme.Plate).GetMargin(Side.Bottom);
            var window = GetViewportRect().Size;
            CustomMaximumSize = new Vector2(-1, Math.Max(1, window.Y - GlobalPosition.Y - bottom));

            // After a wide window narrows, a question can still be wider than the theme's
            // column. Use the right margin before the scroll area can intercept that row.
            var left = Math.Min(questions.GetRect().End.X + GetThemeConstant("small_gap", GameTheme.Hud), window.X - panel.Size.X);
            if (panel.Position.X < left)
            {
                panel.Position = new Vector2(left, panel.Position.Y);
            }
        }

        // Leave focus and ordinary navigation to the questions. Overlap pages so even a
        // message that straddles the page edge can be read in full.
        public override void _UnhandledInput(InputEvent input)
        {
            if (!IsVisibleInTree() || !GetVScrollBar().Visible)
            {
                return;
            }
            var direction = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                _ when input.IsActionPressed("ui_page_up", allowEcho: true) => -1,
                _ when input.IsActionPressed("ui_page_down", allowEcho: true) => 1,
                _ => 0,
            };
            if (direction != 0)
            {
                ScrollVertical += direction * (int)(Size.Y / 2);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    /// <summary>A line whose changes the guide answers.</summary>
    private T Watched<T>(T line) where T : Line
    {
        switch (line)
        {
            case ValueRow value:
                value.Changed += Tell;
                break;
            case ToggleRow ticks:
                ticks.Changed += Tell;
                ticks.FocusEntered += Host.Hint;
                ticks.FocusExited += Host.Hint;
                break;
        }
        return line;
    }

    /// <summary>A number with its unit, standing on the number's baseline.</summary>
    private Control Number(NumberQuestion question)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud) / 2);
        row.AddChild(new Label { Text = Words.Language.Write(Flow.Climber.Number(question)), ThemeTypeVariation = BaseCampTheme.RowValue, MouseFilter = MouseFilterEnum.Ignore });
        var unit = question switch
        {
            NumberQuestion.Height => Words.Climber.Say("cm"),
            NumberQuestion.Weight => Words.Climber.Say("kg"),
            _ => null,
        };
        if (unit is not null)
        {
            row.AddChild(Baseline.Unit(this, unit, BaseCampTheme.RowValue, BaseCampTheme.RowUnit));
        }
        return row;
    }

    /// <summary>A question of one answer drawn as a level, with what the answer means under its name.</summary>
    private ValueRow Level(OneQuestion question, string name, string glyph, bool peaks)
    {
        var choice = Flow.Climber;
        return new ValueRow { Key = name }.Say(
            glyph,
            Words.Climber.Say(name),
            by => choice.Step(question, by),
            () => new LevelMarks(choice.Choices(question).Count - 1, choice.Chosen(question), peaks),
            () => Words.Climber.Say($"{name}-{choice.Choices(question)[choice.Chosen(question)]}"),
            () => Ends(question));
    }

    /// <summary>A question of several answers, each by its glyph.</summary>
    private ToggleRow Ticks(SomeQuestion question, string name, string glyph)
    {
        var choice = Flow.Climber;
        var answers = choice.Choices(question).Select(id => (id, GuideGlyphs.OfAnswer(id), Words.Climber.Say($"{name}-{id}"))).ToList();
        return new ToggleRow { Key = name }.Say(glyph, Words.Climber.Say(name), answers, id => choice.Ticked(question, id), id => choice.Toggle(question, id));
    }

    private (bool Less, bool More) Ends(OneQuestion question)
    {
        var chosen = Flow.Climber.Chosen(question);
        return (chosen > 0, chosen < Flow.Climber.Choices(question).Count - 1);
    }

    private static string QuestionName(NumberQuestion question) => question switch
    {
        NumberQuestion.Age => "age",
        NumberQuestion.Height => "height",
        _ => "weight",
    };
}
