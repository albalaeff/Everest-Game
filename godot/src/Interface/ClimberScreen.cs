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

    public override IEnumerable<(Hint Hint, string Words)> Hints() =>
    [
        (Hint.Change, Words.Screens.Say("change")),
        (Hint.Select, Words.Screens.Say("select")),
        (Hint.Back, Words.Screens.Say("back")),
    ];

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
        plate.AddChild(heading);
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
            plate.AddChild(row);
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
