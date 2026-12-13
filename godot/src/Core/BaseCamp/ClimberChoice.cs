using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;

namespace Everest.Core.BaseCamp;

/// <summary>
/// The answers on Your climber as the player changes them (#489, as today's `ClimberScreen`): each
/// number stepped up or down within its question's limits, each question of one answer stepped to
/// the choice before or after it, stopping at the first and the last, and each answer of a question
/// of several ticked or not. It starts from the answers kept from the last climb, or the typical
/// client's (content/questionnaire.json), and always holds answers the questionnaire accepts.
/// </summary>
public sealed class ClimberChoice
{
    private readonly Questionnaire _questionnaire;

    public ClimberChoice(Questionnaire questionnaire, ClimberAnswers? kept = null)
    {
        _questionnaire = questionnaire;
        Answers = questionnaire.Check(kept) ?? questionnaire.Typical;
    }

    /// <summary>The answers as they stand.</summary>
    public ClimberAnswers Answers { get; private set; }

    /// <summary>A number's answer, and its limits.</summary>
    public double Number(NumberQuestion question) => question switch
    {
        NumberQuestion.Age => Answers.Age,
        NumberQuestion.Height => Answers.Height,
        NumberQuestion.Weight => Answers.Weight,
        _ => throw new ArgumentException($"{question} isn't a question of a number"),
    };

    public KnowledgeRange Limits(NumberQuestion question) => _questionnaire.Data.Limits[question];

    /// <summary>The choices of a question of one answer, in the screen's order, and which is chosen.</summary>
    public IReadOnlyList<string> Choices(OneQuestion question) => _questionnaire.Answers(question);

    public int Chosen(OneQuestion question) => Choices(question).ToList().IndexOf(One(question));

    /// <summary>The choices of a question of several answers, in the screen's order, and whether
    /// <paramref name="id"/> is ticked.</summary>
    public IReadOnlyList<string> Choices(SomeQuestion question) => _questionnaire.Answers(question);

    public bool Ticked(SomeQuestion question, string id) => Some(question).Contains(id, StringComparer.Ordinal);

    /// <summary>Steps a number by <paramref name="by"/>, held within its limits; true if it changed.</summary>
    public bool Step(NumberQuestion question, int by)
    {
        var (min, max) = Limits(question);
        var value = Math.Clamp(Math.Round(Number(question)) + by, min, max);
        if (value == Number(question))
        {
            return false;
        }
        Answers = question switch
        {
            NumberQuestion.Age => Answers with { Age = value },
            NumberQuestion.Height => Answers with { Height = value },
            _ => Answers with { Weight = value },
        };
        return true;
    }

    /// <summary>Steps a question of one answer <paramref name="by"/> choices on, stopping at the first
    /// and the last; true if it changed.</summary>
    public bool Step(OneQuestion question, int by) => Choose(question, Chosen(question) + by);

    /// <summary>Chooses the <paramref name="index"/>th choice of a question of one answer, if it has
    /// one; true if it changed.</summary>
    public bool Choose(OneQuestion question, int index)
    {
        var choices = Choices(question);
        var chosen = Math.Clamp(index, 0, choices.Count - 1);
        if (chosen == Chosen(question))
        {
            return false;
        }
        var id = choices[chosen];
        Answers = question switch
        {
            OneQuestion.Sex => Answers with { Sex = id },
            OneQuestion.Training => Answers with { Training = id },
            _ => Answers with { Experience = id },
        };
        return true;
    }

    /// <summary>Ticks <paramref name="id"/> if it isn't, and takes the tick off if it is; the answers
    /// keep the questionnaire's order.</summary>
    public void Toggle(SomeQuestion question, string id)
    {
        var choices = Choices(question);
        if (!choices.Contains(id, StringComparer.Ordinal))
        {
            throw new ArgumentException($"{id} isn't one of the answers to {question}");
        }
        var ticked = Ticked(question, id);
        IReadOnlyList<string> some = [.. choices.Where(choice => choice == id ? !ticked : Ticked(question, choice))];
        Answers = question == SomeQuestion.Illness ? Answers with { Illness = some } : Answers with { Conditions = some };
    }

    private string One(OneQuestion question) => question switch
    {
        OneQuestion.Sex => Answers.Sex,
        OneQuestion.Training => Answers.Training,
        _ => Answers.Experience,
    };

    private IReadOnlyList<string> Some(SomeQuestion question) => question == SomeQuestion.Illness ? Answers.Illness : Answers.Conditions;
}
