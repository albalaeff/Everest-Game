using Everest.Content;
using Everest.Core;
using Everest.Core.BaseCamp;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.BaseCamp;

/// <summary>Base Camp's screens before the climb (#489): the answers on Your climber as they're
/// changed, kept for the next climb, the pack chosen from the store, and the guide's glyphs.</summary>
public class BaseCampTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly Mountain Mountain = new(Knowledge);

    [Fact]
    public void YourClimberOpensOnTheTypicalClientUnlessAnswersWereKept()
    {
        var questionnaire = Mountain.Questionnaire;
        var kept = questionnaire.Typical with { Age = 52, Conditions = ["asthma"] };

        Assert.Equal(questionnaire.Typical, new ClimberChoice(questionnaire).Answers);
        Assert.Equal(52, new ClimberChoice(questionnaire, kept).Answers.Age);
        Assert.Equal(questionnaire.Typical, new ClimberChoice(questionnaire, kept with { Age = 12 }).Answers);
    }

    [Fact]
    public void ANumberStepsWithinItsLimits()
    {
        var choice = new ClimberChoice(Mountain.Questionnaire);
        var (min, max) = choice.Limits(NumberQuestion.Age);

        Assert.True(choice.Step(NumberQuestion.Age, 1));
        Assert.Equal(41, choice.Answers.Age);
        for (var i = 0; i < 200; i++)
        {
            choice.Step(NumberQuestion.Age, -1);
        }
        Assert.Equal(min, choice.Answers.Age);
        Assert.False(choice.Step(NumberQuestion.Age, -1));
        choice.Step(NumberQuestion.Age, 1000);
        Assert.Equal(max, choice.Answers.Age);
        Assert.True(choice.Step(NumberQuestion.Weight, -5));
        Assert.Equal(70, choice.Answers.Weight);
    }

    [Fact]
    public void AChoiceStepsToTheNextAndStopsAtTheEnds()
    {
        var choice = new ClimberChoice(Mountain.Questionnaire);
        var experiences = choice.Choices(OneQuestion.Experience);

        Assert.Equal("alpine", choice.Answers.Experience);
        Assert.True(choice.Step(OneQuestion.Experience, 1));
        Assert.Equal("7000", choice.Answers.Experience);
        choice.Step(OneQuestion.Experience, 9);
        Assert.Equal(experiences[^1], choice.Answers.Experience);
        Assert.False(choice.Step(OneQuestion.Experience, 1));
        Assert.True(choice.Choose(OneQuestion.Training, 0));
        Assert.Equal("none", choice.Answers.Training);
        Assert.Equal(0, choice.Chosen(OneQuestion.Training));
    }

    [Fact]
    public void AnAnswerOfSeveralIsTickedAndUntickedInTheQuestionnairesOrder()
    {
        var choice = new ClimberChoice(Mountain.Questionnaire);

        choice.Toggle(SomeQuestion.Conditions, "diabetes");
        choice.Toggle(SomeQuestion.Conditions, "asthma");
        Assert.Equal(["asthma", "diabetes"], choice.Answers.Conditions);
        choice.Toggle(SomeQuestion.Conditions, "asthma");
        Assert.Equal(["diabetes"], choice.Answers.Conditions);
        Assert.True(choice.Ticked(SomeQuestion.Conditions, "diabetes"));
        Assert.NotNull(Mountain.Questionnaire.Check(choice.Answers));
        Assert.Throws<ArgumentException>(() => choice.Toggle(SomeQuestion.Illness, "asthma"));
    }

    [Fact]
    public void TheAnswersAreKeptForTheNextClimb()
    {
        var path = Path.Combine(Path.GetTempPath(), $"everest-climber-{Guid.NewGuid():N}", "climber.json");
        var kept = new KeptClimber(path, Mountain.Questionnaire);
        var answers = Mountain.Questionnaire.Typical with { Age = 33, Sex = "female", Illness = ["ams"] };

        Assert.Null(kept.Answers);
        kept.Keep(answers);
        var read = new KeptClimber(path, Mountain.Questionnaire).Answers;
        Assert.NotNull(read);
        Assert.Equal(33, read.Age);
        Assert.Equal("female", read.Sex);
        Assert.Equal(["ams"], read.Illness);
        Assert.Empty(read.Conditions);
    }

    [Fact]
    public void KeptAnswersTheQuestionnaireRefusesAreNone()
    {
        var path = Path.Combine(Path.GetTempPath(), $"everest-climber-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "age": 12, "sex": "male" }""");
        Assert.Null(new KeptClimber(path, Mountain.Questionnaire).Answers);
        File.WriteAllText(path, "not json");
        Assert.Null(new KeptClimber(path, Mountain.Questionnaire).Answers);
    }

    [Fact]
    public void ThePackStartsOnTheRoutesAndHoldsBetweenNoneAndTheMost()
    {
        var route = Mountain.Route;
        var packed = route.Packs.First(pack => pack.Id == Section.Player);
        var pack = new PackChoice(route.PackNumbers, packed);

        Assert.Equal(packed.Items[PackItem.Water], pack.Counts[PackItem.Water]);
        Assert.Equal(Packs.Weight(packed.Items, route.PackNumbers), pack.Weight, 9);
        Assert.Equal(packed.Base + pack.Weight, pack.Total, 9);
        Assert.Equal(3, pack.Most(PackItem.Oxygen));
        Assert.True(pack.Step(PackItem.Oxygen, 2));
        Assert.Equal(2 * route.PackNumbers.Weights[PackItem.Oxygen], pack.Kilograms(PackItem.Oxygen), 9);
        Assert.False(pack.Step(PackItem.Jumar, 1));
        Assert.True(pack.Set(PackItem.Food, 99));
        Assert.Equal(pack.Most(PackItem.Food), pack.Counts[PackItem.Food]);
        Assert.False(pack.Step(PackItem.IceTool, -1));
    }

    [Fact]
    public void TheLoadReadsHeavyPastThreeQuartersOfAPortersLoad()
    {
        var route = Mountain.Route;
        var packed = route.Packs.First(pack => pack.Id == Section.Player);
        var pack = new PackChoice(route.PackNumbers, packed);

        Assert.Equal(Load.Light, pack.Load);
        pack.Set(PackItem.Oxygen, 3);
        Assert.True(pack.Total > 0.75 * PackChoice.FullLoad);
        Assert.Equal(Load.Heavy, pack.Load);
        Assert.Equal(Math.Min(1, pack.Total / PackChoice.FullLoad), pack.Share, 9);
    }

    [Fact]
    public void EveryThingOfThePackHasItsWordsAndItsPicture()
    {
        var words = TextFile.Parse(Repository.Text("content/pack.json"));
        foreach (var item in PackChoice.Items)
        {
            var name = PackChoice.Name(item);
            foreach (var language in Language.All)
            {
                Assert.True(words.In(language).Has($"item.{name}"), name);
                Assert.True(words.In(language).Has($"why.{name}"), name);
                Assert.True(words.In(language).Has($"count.{name}"), name);
            }
            Assert.NotEmpty(Repository.Bytes($"godot/icons/{name}.svg"));
        }
    }

    [Fact]
    public void EveryLineTheGuideSaysHasAGlyph()
    {
        var guide = new GuideAdvice(Knowledge, Mountain.Questionnaire);
        var climber = TextFile.Parse(Repository.Text("content/climber.json"));
        foreach (var line in guide.Names)
        {
            var (glyph, _) = GuideGlyphs.Of(line);
            Assert.NotEmpty(Repository.Bytes($"godot/icons/ui/{glyph}.svg"));
            Assert.True(climber.In(Language.Russian).Has(line), line);
        }
        Assert.True(GuideGlyphs.Of("guide-asthma").Caution);
        Assert.False(GuideGlyphs.Of("guide-fitter").Caution);
    }
}

public class BaseCampFlowTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly Mountain Mountain = new(Knowledge);

    [Fact]
    public void NothingIsCheckedUntilThePlayerTicksIt()
    {
        var flow = new BaseCampFlow(Mountain, Knowledge, Path.Combine(Path.GetTempPath(), $"everest-{Guid.NewGuid():N}.json"));

        Assert.Equal(new Everest.Physics.Kit(false, false, false), flow.Kit);
        flow.Check("lamp");
        flow.Check("water");
        flow.Check("water");
        Assert.Equal(new Everest.Physics.Kit(false, true, false), flow.Kit);
        Assert.Equal(["crampons", "lamp", "water"], BaseCampFlow.Checks.Select(check => check.Check));
    }

    [Fact]
    public void TheAnswersOfOneClimbOpenTheNext()
    {
        var path = Path.Combine(Path.GetTempPath(), $"everest-{Guid.NewGuid():N}.json");
        var flow = new BaseCampFlow(Mountain, Knowledge, path);
        flow.Climber.Step(NumberQuestion.Age, 9);
        flow.Climber.Toggle(SomeQuestion.Illness, "ams");
        flow.Keep();

        var next = new BaseCampFlow(Mountain, Knowledge, path);
        Assert.Equal(49, next.Climber.Answers.Age);
        Assert.Equal(["ams"], next.Climber.Answers.Illness);
    }

    [Fact]
    public void TheGearChecksWordsAreInBothLanguages()
    {
        var gear = TextFile.Parse(Repository.Text("content/gear.json"));
        foreach (var (check, picture) in BaseCampFlow.Checks)
        {
            Assert.True(gear.In(Language.Russian).Has(check));
            Assert.True(gear.In(Language.English).Has($"{check}-why"));
            Assert.NotEmpty(Repository.Bytes($"godot/icons/{picture}.svg"));
        }
    }
}
