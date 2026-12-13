using System.Text.Json;
using Everest.Simulation;
using Xunit;
using Xunit.Sdk;

namespace Everest.Content.Tests;

/// <summary>What the guide says of the player's answers, as <c>guide-advice.test.ts</c> says.</summary>
public class GuideAdviceTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly Questionnaire Questions = new();
    private static readonly GuideAdvice Guide = new(Knowledge, Questions);
    private static readonly ClimberAnswers Typical = Questions.Typical;

    [Fact]
    public void TellsTheTypicalClientTheyAreAsFitAsMostAndThatNepalMayAskForA7000MPeak()
    {
        Expect.SameJson<IReadOnlyList<GuideLine>>(
            [Line("guide-as-fit"), Line("guide-peak", ("peak", Knowledge.Number("rules.7000-m-peak")))],
            Guide.Lines(Typical));
    }

    [Fact]
    public void SaysHowFitTheyAreAgainstTheTypicalClientByTheQuestionnairesBands()
    {
        Assert.Equal("guide-fitter", Said(Typical with { Age = 25, Weight = 65, Training = "hard-more" })[0]);
        Assert.Equal("guide-less-fit", Said(Typical with { Weight = 95 })[0]);
        Assert.Equal("guide-much-less-fit", Said(Typical with { Weight = 110, Training = "none" })[0]);
    }

    [Fact]
    public void TellsANoviceTheLaddersAndRopesWillBeSlowAndAVeteranTheyWillBeQuickWithNoPeakToClimbFirst()
    {
        string[] novice = ["guide-as-fit", "guide-novice", "guide-peak"];
        string[] veteran = ["guide-as-fit", "guide-veteran"];

        foreach (var experience in new[] { "none", "treks" })
        {
            Assert.Equal(novice, Said(Typical with { Experience = experience }));
        }
        foreach (var experience in new[] { "7000", "8000" })
        {
            Assert.Equal(veteran, Said(Typical with { Experience = experience }));
        }
    }

    [Fact]
    public void WarnsAnOlderClimberAtTheAgesTheHimalayanDatabaseGives()
    {
        var fewer = Knowledge.Number("body.summits-by-age");
        var older = Knowledge.Number("body.older-climbers");

        Assert.DoesNotContain("guide-summits-by-age", Said(Typical with { Age = fewer }));
        ContainsEqual(Line("guide-summits-by-age", ("age", fewer)), Guide.Lines(Typical with { Age = fewer + 1 }));
        Assert.DoesNotContain("guide-older", Said(Typical with { Age = older }));
        Assert.DoesNotContain("guide-summits-by-age", Said(Typical with { Age = older + 1 }));
        ContainsEqual(Line("guide-older", ("age", older)), Guide.Lines(Typical with { Age = older + 1 }));
    }

    [Fact]
    public void TellsOneWithClass3ObesityThatDoctorsAdviseAgainstGoingHigh()
    {
        var metres = Typical.Height / 100;
        var heaviest = Knowledge.Number("body.severe-obesity") * (metres * metres);

        Assert.DoesNotContain("guide-severe-obesity", Said(Typical with { Weight = Math.Floor(heaviest) }));
        Assert.Contains("guide-severe-obesity", Said(Typical with { Weight = Math.Ceiling(heaviest) }));
    }

    [Fact]
    public void WarnsOfEachAltitudeIllnessAndConditionTheClimberHasHadInTheQuestionnairesOrder()
    {
        var answers = Typical with { Illness = ["hape-hace", "ams"], Conditions = ["diabetes", "asthma"] };
        string[] warnings = ["guide-ams", "guide-hape-hace", "guide-asthma", "guide-diabetes"];

        Assert.Equal(warnings, Said(answers).TakeLast(4));
    }

    [Fact]
    public void NamesEveryLineItMaySay()
    {
        var everything = Typical with { Illness = Questions.Data.Illness, Conditions = Questions.Data.Conditions };

        foreach (var name in Said(everything))
        {
            Assert.Contains(name, Guide.Names);
        }
        Assert.Equal(Guide.Names.Distinct(StringComparer.Ordinal).Count(), Guide.Names.Count);
    }

    /// <summary>The names of the lines the guide says of <paramref name="answers"/>, in order.</summary>
    private static IReadOnlyList<string> Said(ClimberAnswers answers) => [.. Guide.Lines(answers).Select(line => line.Name)];

    /// <summary>A line, with the numbers it's filled with.</summary>
    private static GuideLine Line(string name, params (string Fill, double Number)[] fills) =>
        new(name, fills.ToDictionary(fill => fill.Fill, fill => fill.Number, StringComparer.Ordinal));

    /// <summary>vitest's <c>toContainEqual</c>: one of <paramref name="lines"/> is the same data as
    /// <paramref name="line"/>.</summary>
    private static void ContainsEqual(GuideLine line, IReadOnlyList<GuideLine> lines)
    {
        var want = JsonState.From(line);
        if (!lines.Any(said => JsonElement.DeepEquals(want, JsonState.From(said))))
        {
            throw new XunitException($"Expected {JsonState.Text(lines)}\nto contain {want.GetRawText()}");
        }
    }
}
