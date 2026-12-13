using Xunit;

namespace Everest.Content.Tests;

/// <summary>What the player's answers make of their climber, as <c>climber-facts.test.ts</c>
/// says.</summary>
public class ClimberFactsTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly Questionnaire Questions = new();
    private static readonly ClimberFacts Facts = new(Knowledge, Questions);
    private static readonly ClimberAnswers Typical = Questions.Typical;

    [Fact]
    public void MakesTheTypicalClientAsTheBodysAndThePhysicsNumbersHaveThem1And1AtTheirMass()
    {
        Assert.Equal(new ClimberStart(Typical.Weight, 1, 1), Facts.Climber(Typical));
    }

    [Fact]
    public void EstimatesVo2maxAsJacksonEtAlDoFromSexAgeBmiAndTheActivityScale()
    {
        var man = Typical with { Sex = "male", Age = 30, Height = 180, Weight = 75, Training = "hard-more" };
        var bmi = 75 / (1.8 * 1.8);
        var jackson =
            Number("body.vo2max-estimate-base")
            + 7 * Number("body.vo2max-estimate-activity")
            - 30 * Number("body.vo2max-estimate-age")
            - bmi * Number("body.vo2max-estimate-bmi")
            + Number("body.vo2max-estimate-sex");

        Expect.Close(jackson, Facts.Vo2max(man), 9);
        Expect.Close(51.9, Facts.Vo2max(man), 1);
        Expect.Close(39.7, Facts.Vo2max(Typical), 1);
    }

    [Fact]
    public void PutsOneWhoWouldRatherNotSayTheirSexHalfwayBetweenAWomanAndAMan()
    {
        double Vo2max(string sex) => Facts.Vo2max(Typical with { Sex = sex });
        var (woman, undisclosed, man) = (Vo2max("female"), Vo2max("undisclosed"), Vo2max("male"));

        Expect.Close((woman + man) / 2, undisclosed, 9);
    }

    [Fact]
    public void MakesAHeavierOlderLessTrainedClimberLessFitAndAFitterOneMore()
    {
        var heavy = Facts.Climber(Typical with { Weight = 100 });
        var unfit = Facts.Climber(Typical with { Age = 55, Weight = 95, Training = "walks" });
        var fit = Facts.Climber(Typical with { Age = 30, Weight = 68, Training = "hard-more" });

        Assert.Equal(100, heavy.Mass);
        Assert.True(heavy.Fitness < 0.9, $"{heavy.Fitness}");
        Assert.True(unfit.Fitness < 0.6, $"{unfit.Fitness}");
        Assert.True(fit.Fitness > 1.15, $"{fit.Fitness}");
    }

    [Fact]
    public void NeverEstimatesBelowTheVo2maxOfIndependenceWhereTheEquationsLinesRunOn()
    {
        var frail = Typical with { Age = 80, Height = 140, Weight = 160, Training = "none", Sex = "female" };

        Assert.Equal(Number("body.independence-vo2max"), Facts.Vo2max(frail));
        Assert.True(Facts.Climber(frail).Fitness > 0);
    }

    [Fact]
    public void GivesANoviceAndAVeteranTheirShareOfTheSpeedOnLaddersAndRopesAnAlpineClimber1()
    {
        double Technique(string experience) => Facts.Climber(Typical with { Experience = experience }).Technique;

        Assert.Equal(Number("technique.novice-share"), Technique("none"));
        Assert.Equal(Number("technique.novice-share"), Technique("treks"));
        Assert.Equal(1, Technique("alpine"));
        Assert.Equal(Number("technique.veteran-share"), Technique("7000"));
        Assert.Equal(Number("technique.veteran-share"), Technique("8000"));
    }

    [Fact]
    public void ReadsTheBmiAsTheWeightOverTheSquareOfTheHeightInMetres()
    {
        Expect.Close(25, ClimberFacts.Bmi(Typical with { Height = 200, Weight = 100 }), 9);
    }

    private static double Number(string id) => Knowledge.Number(id);
}
