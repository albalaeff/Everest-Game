using Everest.Content;
using Everest.Core;
using Everest.Core.BaseCamp;
using Everest.Core.Climb;
using Everest.Saves;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.BaseCamp;

/// <summary>Base Camp's screens before the climb (#489): the answers on Your climber as they're
/// changed, the pack chosen from the store, and the guide's glyphs.</summary>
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

public class BaseCampFlowTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"everest-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly Mountain Mountain = new(Knowledge);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ANewClimbMatchesCheckingAllThreeWithTheSamePack(int water)
    {
        var flow = new BaseCampFlow(Mountain, Knowledge);
        flow.Pack.Set(PackItem.Water, water);
        var choices = new ClimbChoices(flow.Climber.Answers, flow.Pack.Counts, flow.Kit);
        var prepared = new Everest.Physics.Kit(Crampons: true, Lamp: true, Water: true);
        var expected = Mountain.Scenario(7, choices.Answers, prepared, training: true, choices.Pack, alone: true);

        Assert.Equal(JsonState.Text(expected), JsonState.Text(choices.Make(Mountain, 7)));
        Assert.Equal(water, choices.Pack[PackItem.Water]);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    public void OnlyTheAnswersAndPackCarryOverFromAnOlderClimb(bool crampons, bool lamp, bool water)
    {
        var flow = new BaseCampFlow(Mountain, Knowledge, ClimbChoices.Load(_folder));
        flow.Climber.Step(NumberQuestion.Age, 9);
        flow.Climber.Toggle(SomeQuestion.Illness, "ams");
        flow.Pack.Set(PackItem.Food, 4);
        var saved = new ClimbChoices(flow.Climber.Answers, flow.Pack.Counts, new Everest.Physics.Kit(crampons, lamp, water));
        saved.Store(_folder);
        var expedition = Expedition.Start(saved.Make(Mountain, 7), Mountain.Rules().All);
        expedition.Advance();
        var store = new FileStore(_folder);
        store.Store(expedition.Save());
        var previous = ClimbChoices.Load(_folder);
        Assert.NotNull(previous);

        var next = new BaseCampFlow(Mountain, Knowledge, previous);
        Assert.Equal(49, next.Climber.Answers.Age);
        Assert.Equal(["ams"], next.Climber.Answers.Illness);
        Assert.Equal(4, next.Pack.Counts[PackItem.Food]);
        Assert.Equal(flow.Pack.Weight, next.Pack.Weight);
        Assert.Equal(new Everest.Physics.Kit(true, true, true), next.Kit);
        Assert.Equal(saved.Kit, previous.Kit);
        Assert.Equal(JsonState.Text(saved.Make(Mountain, 7)), JsonState.Text(previous.Make(Mountain, 7)));

        var rules = Mountain.Rules();
        var resumed = SoloClimb.Resume(store.Load(), rules.All);
        Assert.NotNull(resumed);
        Assert.Equal(saved.Kit, rules.Physics.Climber(Section.Player).Kit);
        expedition.Advance();
        resumed.Advance();
        Assert.Equal(JsonState.Text(expedition.Save()), JsonState.Text(resumed.Save()));
    }

    [Fact]
    public void AnswersOrAPackTheGameNoLongerTakesOpenOnTheTypicalClientAndTheMost()
    {
        var answers = Mountain.Questionnaire.Typical with { Age = 12 };
        var pack = new Dictionary<PackItem, double> { [PackItem.Food] = 99, [PackItem.Water] = -3 };
        var flow = new BaseCampFlow(Mountain, Knowledge, new ClimbChoices(answers, pack, new Everest.Physics.Kit(true, true, true)));

        Assert.Equal(Mountain.Questionnaire.Typical, flow.Climber.Answers);
        Assert.Equal(flow.Pack.Most(PackItem.Food), flow.Pack.Counts[PackItem.Food]);
        Assert.Equal(0, flow.Pack.Counts[PackItem.Water]);
        Assert.Equal(0, flow.Pack.Counts[PackItem.Jumar]);
    }

    [Fact]
    public void DepartureAndWornGearHaveWordsAndPicturesInBothLanguages()
    {
        var gear = TextFile.Parse(Repository.Text("content/gear.json"));
        var pack = TextFile.Parse(Repository.Text("content/pack.json"));
        var screens = TextFile.Parse(Repository.Text("content/screens.json"));
        foreach (var language in Language.All)
        {
            Assert.True(gear.In(language).Has("set-off"));
            Assert.True(gear.In(language).Has("model"));
            Assert.True(screens.In(language).Has("replace-climb"));
            Assert.True(screens.In(language).Has("save-failed"));
            foreach (var picture in new[] { "ice-axe", "crampons", "harness", "helmet", "headlamp" })
            {
                Assert.True(pack.In(language).Has($"worn.{picture}"));
                Assert.NotEmpty(Repository.Bytes($"godot/icons/{picture}.svg"));
            }
        }
    }
}
