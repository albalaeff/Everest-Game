using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Content;

/// <summary>The player's answers on the Your climber screen (#145), as the device keeps them: their
/// age, height in cm and weight in kg, and by their ids in content/questionnaire.json their sex,
/// their training, their mountain experience, and the altitude illnesses and the conditions
/// they've had.</summary>
public sealed record ClimberAnswers(
    double Age,
    string Sex,
    double Height,
    double Weight,
    string Training,
    string Experience,
    IReadOnlyList<string> Illness,
    IReadOnlyList<string> Conditions);

/// <summary>The questions with a number for an answer, each within its limits.</summary>
public enum NumberQuestion
{
    Age,
    Height,
    Weight,
}

/// <summary>The questions with one answer of their choices.</summary>
public enum OneQuestion
{
    Sex,
    Training,
    Experience,
}

/// <summary>The questions with as many of their choices as apply, or none.</summary>
public enum SomeQuestion
{
    Illness,
    Conditions,
}

/// <summary>One of a question's choices, by its id in content/questionnaire.json.</summary>
public interface IChoice
{
    string Id { get; }
}

/// <summary>A sex, and the share of the estimate's sex term it takes.</summary>
public sealed record SexChoice(string Id, double Share) : IChoice;

/// <summary>A training, and the point of the estimate's activity scale it is.</summary>
public sealed record TrainingChoice(string Id, double Activity) : IChoice;

/// <summary>An experience: the record of the share of the speed on ladders and ropes it gives,
/// none for the typical client's own, and the height in metres of the highest peak it has
/// summited, none for none.</summary>
public sealed record ExperienceChoice(string Id, string? Technique = null, double? Peak = null) : IChoice;

/// <summary>The shares of the typical client's VO2max where the guide's words change.</summary>
public sealed record GuideBands(
    double Fitter,
    [property: JsonPropertyName("less-fit")] double LessFit,
    [property: JsonPropertyName("much-less-fit")] double MuchLessFit);

/// <summary>content/questionnaire.json, as the game reads it.</summary>
/// <param name="Guide">The shares of the typical client's VO2max where the guide's words change.</param>
public sealed record QuestionnaireData(
    ClimberAnswers Typical,
    IReadOnlyDictionary<NumberQuestion, KnowledgeRange> Limits,
    IReadOnlyList<SexChoice> Sex,
    IReadOnlyList<TrainingChoice> Training,
    IReadOnlyList<ExperienceChoice> Experience,
    IReadOnlyList<string> Illness,
    IReadOnlyList<string> Conditions,
    GuideBands Guide);

/// <summary>
/// The Your climber screen's questions (#145), from content/questionnaire.json: the numbers asked
/// for and their limits, the choices of each other question by id, with what each puts into the
/// estimate (a sex's share of its term, a training's point on its activity scale, an experience's
/// record of its technique and the highest peak it has summited), and the typical client's answers,
/// which a first climb starts from.
/// </summary>
public sealed class Questionnaire
{
    /// <summary>The questions answered with a number.</summary>
    public static readonly IReadOnlyList<NumberQuestion> Numbers = [NumberQuestion.Age, NumberQuestion.Height, NumberQuestion.Weight];

    /// <summary>The questions answered by choosing, in the screen's order: one choice of each.</summary>
    public static readonly IReadOnlyList<OneQuestion> One = [OneQuestion.Sex, OneQuestion.Training, OneQuestion.Experience];

    /// <summary>The questions answered by choosing, in the screen's order: as many as apply.</summary>
    public static readonly IReadOnlyList<SomeQuestion> Some = [SomeQuestion.Illness, SomeQuestion.Conditions];

    /// <summary>content/questionnaire.json, read once.</summary>
    private static readonly Lazy<QuestionnaireData> Questions = new(() => ContentFiles.Read<QuestionnaireData>("questionnaire.json"));

    /// <summary>The questionnaire of content/questionnaire.json.</summary>
    public Questionnaire()
        : this(Questions.Value)
    {
    }

    public Questionnaire(QuestionnaireData data)
    {
        Data = data;
        Typical = Check(data.Typical) ?? throw new ArgumentException("The typical client's answers aren't the questionnaire's");
    }

    public QuestionnaireData Data { get; }

    public ClimberAnswers Typical { get; }

    /// <summary><paramref name="answers"/> if they answer every question within its limits, by the
    /// questionnaire's ids, or null.</summary>
    public ClimberAnswers? Check(ClimberAnswers? answers)
    {
        if (answers is null)
        {
            return null;
        }
        var numbers = Numbers.All(question =>
        {
            var (min, max) = Data.Limits[question];
            var value = Given(answers, question);
            return value >= min && value <= max;
        });
        var choices =
            One.All(question => Answers(question).Contains(Given(answers, question), StringComparer.Ordinal))
            && Some.All(question => IsSome(Given(answers, question), Answers(question)));
        if (!numbers || !choices)
        {
            return null;
        }
        return answers with { Illness = [.. answers.Illness], Conditions = [.. answers.Conditions] };
    }

    /// <summary>The answers a device kept, as plain data, if they answer every question within its
    /// limits, by the questionnaire's ids, or null: answers a device kept from an older build,
    /// say.</summary>
    public ClimberAnswers? Check(JsonElement answers) => Check(Read(answers));

    /// <summary>The ids of a question's choices, in the order the screen offers them.</summary>
    public IReadOnlyList<string> Answers(OneQuestion question) => [.. Choices(question).Select(choice => choice.Id)];

    /// <summary>The ids of a question's choices, in the order the screen offers them.</summary>
    public IReadOnlyList<string> Answers(SomeQuestion question) => question switch
    {
        SomeQuestion.Illness => Data.Illness,
        SomeQuestion.Conditions => Data.Conditions,
        _ => throw new ArgumentException($"{question} isn't one of the questionnaire's questions"),
    };

    /// <summary>The share of the estimate's sex term <paramref name="sex"/> takes: a man's whole, a
    /// woman's none, and halfway for one who'd rather not say.</summary>
    public double SexShare(string sex) => Choice(sex, Data.Sex).Share;

    /// <summary>The point of the estimate's activity scale a training is.</summary>
    public double Activity(string training) => Choice(training, Data.Training).Activity;

    /// <summary>The record of the share of the speed on ladders and ropes an experience gives, or
    /// null for the typical client's own.</summary>
    public string? Technique(string experience) => Choice(experience, Data.Experience).Technique;

    /// <summary>The height in metres of the highest peak a climber with this experience has
    /// summited, or null for none.</summary>
    public double? Peak(string experience) => Choice(experience, Data.Experience).Peak;

    private IReadOnlyList<IChoice> Choices(OneQuestion question) => question switch
    {
        OneQuestion.Sex => Data.Sex,
        OneQuestion.Training => Data.Training,
        OneQuestion.Experience => Data.Experience,
        _ => throw new ArgumentException($"{question} isn't one of the questionnaire's questions"),
    };

    private static double Given(ClimberAnswers answers, NumberQuestion question) => question switch
    {
        NumberQuestion.Age => answers.Age,
        NumberQuestion.Height => answers.Height,
        NumberQuestion.Weight => answers.Weight,
        _ => throw new ArgumentException($"{question} isn't one of the questionnaire's questions"),
    };

    private static string Given(ClimberAnswers answers, OneQuestion question) => question switch
    {
        OneQuestion.Sex => answers.Sex,
        OneQuestion.Training => answers.Training,
        OneQuestion.Experience => answers.Experience,
        _ => throw new ArgumentException($"{question} isn't one of the questionnaire's questions"),
    };

    private static IReadOnlyList<string> Given(ClimberAnswers answers, SomeQuestion question) => question switch
    {
        SomeQuestion.Illness => answers.Illness,
        SomeQuestion.Conditions => answers.Conditions,
        _ => throw new ArgumentException($"{question} isn't one of the questionnaire's questions"),
    };

    /// <summary>Plain data as answers, if it gives each question an answer of its kind: a number,
    /// a word, or a list of words.</summary>
    private static ClimberAnswers? Read(JsonElement given)
    {
        if (given.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        double? Number(string question) =>
            given.TryGetProperty(question, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)
                ? number
                : null;
        string? Word(string question) =>
            given.TryGetProperty(question, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        IReadOnlyList<string>? Words(string question) =>
            given.TryGetProperty(question, out var value)
            && value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().All(id => id.ValueKind == JsonValueKind.String)
                ? [.. value.EnumerateArray().Select(id => id.GetString()!)]
                : null;
        var read = (
            Number("age"),
            Word("sex"),
            Number("height"),
            Number("weight"),
            Word("training"),
            Word("experience"),
            Words("illness"),
            Words("conditions"));
        return read is ({ } age, { } sex, { } height, { } weight, { } training, { } experience, { } illness, { } conditions)
            ? new ClimberAnswers(age, sex, height, weight, training, experience, illness, conditions)
            : null;
    }

    private static TChoice Choice<TChoice>(string id, IReadOnlyList<TChoice> choices) where TChoice : class, IChoice =>
        choices.FirstOrDefault(choice => choice.Id == id) ?? throw new ArgumentException($"{id} isn't one of the questionnaire's answers");

    /// <summary>Whether <paramref name="answer"/> is a list of <paramref name="choices"/>, each at
    /// most once. Answers the serializer read, the typical client's, may leave the list out or hold
    /// a null in it.</summary>
    private static bool IsSome(IReadOnlyList<string>? answer, IReadOnlyList<string> choices) =>
        answer is not null
        && answer.All(id => choices.Contains(id, StringComparer.Ordinal))
        && answer.Distinct(StringComparer.Ordinal).Count() == answer.Count;
}
