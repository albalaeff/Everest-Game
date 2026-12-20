using System.Linq;
using Everest.Content;
using Everest.Core.Climb;
using CheckedKit = Everest.Physics.Kit;

namespace Everest.Core.BaseCamp;

/// <summary>
/// The answers and pack for a new climb. Both start from the last climb's choices when available.
/// </summary>
public sealed class BaseCampFlow
{
    /// <param name="last">What the player chose for the last climb, if anything.</param>
    public BaseCampFlow(Mountain mountain, KnowledgeBase knowledge, ClimbChoices? last = null)
    {
        Questionnaire = mountain.Questionnaire;
        Guide = new GuideAdvice(knowledge, Questionnaire);
        Climber = new ClimberChoice(Questionnaire, last?.Answers);
        var route = mountain.Route;
        Pack = new PackChoice(route.PackNumbers, route.Packs.First(pack => pack.Id == Section.Player), last?.Pack);
    }

    public Questionnaire Questionnaire { get; }

    public GuideAdvice Guide { get; }

    public ClimberChoice Climber { get; }

    public PackChoice Pack { get; }

    /// <summary>New climbs start prepared, regardless of the previous expedition's kit.
    /// The amount of water carried still comes from the pack.</summary>
    public CheckedKit Kit => Everest.Physics.Climber.Checked;
}
