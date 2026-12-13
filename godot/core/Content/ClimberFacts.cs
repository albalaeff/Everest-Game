namespace Everest.Content;

/// <summary>What the player's answers make of their climber as they set off: their own mass in kg,
/// their fitness for the body (<c>BodyStart.Fitness</c>) and their technique for the physics
/// (<c>ClimberLayout.Technique</c>).</summary>
public sealed record ClimberStart(double Mass, double Fitness, double Technique);

/// <summary>
/// What a climber's answers mean on the mountain, by the knowledge base (#145): their VO2max at sea
/// level, as Jackson et al. estimate it from their sex, age, BMI and training
/// (<c>body.vo2max-estimate-*</c>), no lower than the VO2max of independence, where the estimate's
/// straight lines run on into nonsense; their fitness, that VO2max as a share of the typical
/// client's, whom the body's numbers are fitted to; and their technique, the share of the speed
/// their experience gives them on ladders and ropes.
/// </summary>
public sealed class ClimberFacts
{
    private const double CmAMetre = 100;

    private readonly KnowledgeBase _knowledge;
    private readonly Questionnaire _questionnaire;
    private readonly Estimate _estimate;
    private readonly double _least;
    private readonly double _typical;

    public ClimberFacts(KnowledgeBase knowledge, Questionnaire questionnaire)
    {
        _knowledge = knowledge;
        _questionnaire = questionnaire;
        double Number(string name) => knowledge.Number($"body.vo2max-estimate-{name}");
        _estimate = new Estimate(Number("base"), Number("activity"), Number("age"), Number("bmi"), Number("sex"));
        _least = knowledge.Number("body.independence-vo2max");
        _typical = Vo2max(questionnaire.Typical);
    }

    /// <summary>Their BMI: their weight over the square of their height in metres. Today's game
    /// squares with <c>**</c>, which JavaScript works out for a square as the height times
    /// itself.</summary>
    public static double Bmi(ClimberAnswers answers)
    {
        var metres = answers.Height / CmAMetre;
        return answers.Weight / (metres * metres);
    }

    /// <summary>Their VO2max at sea level, in mL O₂/kg/min, as Jackson et al. estimate it, and no
    /// lower than the VO2max of independence.</summary>
    public double Vo2max(ClimberAnswers answers)
    {
        var estimate = _estimate;
        var estimated =
            estimate.Base
            + estimate.Activity * _questionnaire.Activity(answers.Training)
            - estimate.Age * answers.Age
            - estimate.Bmi * Bmi(answers)
            + estimate.Sex * _questionnaire.SexShare(answers.Sex);
        return Math.Max(estimated, _least);
    }

    /// <summary>Their climber as they set off: their weight, their VO2max as a share of the typical
    /// client's, and the share of the speed their experience gives them on ladders and ropes.</summary>
    public ClimberStart Climber(ClimberAnswers answers)
    {
        var technique = _questionnaire.Technique(answers.Experience);
        return new ClimberStart(
            answers.Weight,
            Vo2max(answers) / _typical,
            technique is null ? 1 : _knowledge.Number(technique));
    }

    /// <summary>The terms of Jackson et al.'s estimate.</summary>
    private sealed record Estimate(double Base, double Activity, double Age, double Bmi, double Sex);
}
