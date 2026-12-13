using System.Text.Json;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The answers a device keeps, as <c>questionnaire.test.ts</c> says.</summary>
public class QuestionnaireTests
{
    private static readonly Questionnaire Questions = new();
    private static readonly ClimberAnswers Typical = Questions.Typical;

    [Fact]
    public void KeepsAnswersThatAnswerEveryQuestionWithinItsLimits()
    {
        var answers = Typical with { Age = 52, Illness = ["ams"], Conditions = ["asthma", "diabetes"] };

        Expect.SameJson(answers, Questions.Check(JsonState.Parse(JsonState.Text(answers))));
    }

    [Fact]
    public void RefusesAnswersFromAnOlderBuildOutOfTheirLimitsOrNotTheQuestionnaires()
    {
        var older = JsonSerializer.SerializeToElement(JsonState.From(Typical).EnumerateObject()
            .Where(answer => answer.Name != "illness")
            .ToDictionary(answer => answer.Name, answer => answer.Value));

        Assert.Null(Questions.Check(older));
        Assert.Null(Questions.Check(Typical with { Age = 12 }));
        Assert.Null(Questions.Check(Typical with { Weight = double.NaN }));
        Assert.Null(Questions.Check(Typical with { Training = "marathons" }));
        Assert.Null(Questions.Check(Typical with { Conditions = ["asthma", "asthma"] }));
        Assert.Null(Questions.Check(JsonState.From("a climber")));
        Assert.Null(Questions.Check(JsonState.Parse("null")));
        Assert.Null(Questions.Check(null));
    }

    [Fact]
    public void OffersEachQuestionsChoicesInTheFilesOrderAndTheHighestPeakEachExperienceHasSummited()
    {
        string[] sexes = ["male", "female", "undisclosed"];
        string[] experiences = ["none", "treks", "alpine", "7000", "8000"];

        Assert.Equal(sexes, Questions.Answers(OneQuestion.Sex));
        Assert.Equal(experiences, Questions.Answers(OneQuestion.Experience));
        Assert.Equal(Questions.Data.Conditions, Questions.Answers(SomeQuestion.Conditions));
        Assert.Equal(8000, Questions.Peak("8000"));
        Assert.Null(Questions.Peak("alpine"));
    }

    [Fact]
    public void RefusesATypicalClientTheQuestionnaireCannotAskAbout()
    {
        var data = Questions.Data with { Typical = Typical with { Experience = "everest" } };

        Expect.Throws<ArgumentException>(() => new Questionnaire(data));
    }
}
