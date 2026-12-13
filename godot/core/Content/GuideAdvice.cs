namespace Everest.Content;

/// <summary>A line the guide says: its name in content/climber.json, and the numbers it's filled
/// with.</summary>
public sealed record GuideLine(string Name, IReadOnlyDictionary<string, double> Fills);

/// <summary>
/// What the guide says of a climber's answers on Your climber (#145), in plain words, with no number
/// of the model (docs/guidelines/interface.md → The HUD): how fit they are against the typical
/// client, by the questionnaire's bands; what their age means on Everest (body.summits-by-age,
/// body.older-climbers), and a BMI of class 3 obesity (body.severe-obesity); what their experience
/// means on the ladders and ropes, and Nepal's 7,000 m peak to one who hasn't summited one
/// (rules.7000-m-peak); and what the altitude illness they've had and their conditions mean up high
/// (medicine.illness-history, medicine.conditions-and-risk, medicine.see-a-doctor). The illnesses
/// and the conditions change nothing in the body until #37 models them.
/// </summary>
public sealed class GuideAdvice
{
    /// <summary>The lines it may say of any climber, besides one for each illness and condition.</summary>
    private static readonly IReadOnlyList<string> AnyClimbersLines =
    [
        "guide-fitter",
        "guide-as-fit",
        "guide-less-fit",
        "guide-much-less-fit",
        "guide-summits-by-age",
        "guide-older",
        "guide-severe-obesity",
        "guide-novice",
        "guide-veteran",
        "guide-peak",
    ];

    private readonly Questionnaire _questionnaire;
    private readonly ClimberFacts _climbers;
    private readonly double _fewerSummits;
    private readonly double _older;
    private readonly double _severeObesity;
    private readonly double _peak;

    public GuideAdvice(KnowledgeBase knowledge, Questionnaire questionnaire)
    {
        _questionnaire = questionnaire;
        _climbers = new ClimberFacts(knowledge, questionnaire);
        _fewerSummits = knowledge.Number("body.summits-by-age");
        _older = knowledge.Number("body.older-climbers");
        _severeObesity = knowledge.Number("body.severe-obesity");
        _peak = knowledge.Number("rules.7000-m-peak");
    }

    /// <summary>Every line it may say, by name.</summary>
    public IReadOnlyList<string> Names
    {
        get
        {
            var data = _questionnaire.Data;
            return [.. AnyClimbersLines, .. data.Illness.Concat(data.Conditions).Select(id => $"guide-{id}")];
        }
    }

    /// <summary>What it says of <paramref name="answers"/>, in order: their fitness, their age,
    /// their weight, their experience, and each illness and condition they've had.</summary>
    public IReadOnlyList<GuideLine> Lines(ClimberAnswers answers)
    {
        var climber = _climbers.Climber(answers);
        return [Fitness(climber), .. Age(answers), .. Weight(answers), .. Experience(answers, climber), .. Health(answers)];
    }

    private GuideLine Fitness(ClimberStart climber)
    {
        var bands = _questionnaire.Data.Guide;
        var fitness = climber.Fitness;
        if (fitness >= bands.Fitter)
        {
            return Line("guide-fitter");
        }
        if (fitness < bands.MuchLessFit)
        {
            return Line("guide-much-less-fit");
        }
        return Line(fitness < bands.LessFit ? "guide-less-fit" : "guide-as-fit");
    }

    private IEnumerable<GuideLine> Age(ClimberAnswers answers)
    {
        if (answers.Age > _older)
        {
            yield return Line("guide-older", ("age", _older));
        }
        else if (answers.Age > _fewerSummits)
        {
            yield return Line("guide-summits-by-age", ("age", _fewerSummits));
        }
    }

    private IEnumerable<GuideLine> Weight(ClimberAnswers answers)
    {
        if (ClimberFacts.Bmi(answers) >= _severeObesity)
        {
            yield return Line("guide-severe-obesity");
        }
    }

    private IEnumerable<GuideLine> Experience(ClimberAnswers answers, ClimberStart climber)
    {
        var summited = _questionnaire.Peak(answers.Experience) ?? 0;
        if (climber.Technique < 1)
        {
            yield return Line("guide-novice");
        }
        if (climber.Technique > 1)
        {
            yield return Line("guide-veteran");
        }
        if (summited < _peak)
        {
            yield return Line("guide-peak", ("peak", _peak));
        }
    }

    private IEnumerable<GuideLine> Health(ClimberAnswers answers)
    {
        var data = _questionnaire.Data;
        return data.Illness.Where(id => answers.Illness.Contains(id, StringComparer.Ordinal))
            .Concat(data.Conditions.Where(id => answers.Conditions.Contains(id, StringComparer.Ordinal)))
            .Select(id => Line($"guide-{id}"));
    }

    /// <summary>A line by its name, with its numbers by the names it fills them in under, in
    /// order.</summary>
    private static GuideLine Line(string name, params (string Fill, double Number)[] fills)
    {
        var numbers = new OrderedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var (fill, number) in fills)
        {
            numbers[fill] = number;
        }
        return new GuideLine(name, numbers);
    }
}
