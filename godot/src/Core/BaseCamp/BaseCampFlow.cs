using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Core.Climb;
using CheckedKit = Everest.Physics.Kit;

namespace Everest.Core.BaseCamp;

/// <summary>
/// What the player says and chooses at Base Camp before a new climb (#489, as today's game asks it in
/// `GamePage.alone`): who's climbing on Your climber, with what the guide says of it; the pack, from
/// Base Camp's store; and what they checked of their kit, nothing to begin with. Set off starts the
/// climb with all three (<c>Climb.Begin</c>, which keeps them as <see cref="ClimbChoices"/>): the next
/// new climb opens on the last one's climber and pack.
/// </summary>
public sealed class BaseCampFlow
{
    /// <summary>The checks of the gear check, by their names in content/gear.json, in the screen's
    /// order, and the picture of each (icons/).</summary>
    public static readonly IReadOnlyList<(string Check, string Picture)> Checks = [("crampons", "crampons"), ("lamp", "headlamp"), ("water", "water")];

    private readonly HashSet<string> _checked = [];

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

    /// <summary>What the player checked of their kit.</summary>
    public CheckedKit Kit => new(Checked("crampons"), Checked("lamp"), Checked("water"));

    public bool Checked(string check) => _checked.Contains(check);

    /// <summary>Ticks a check, or takes its tick off.</summary>
    public void Check(string check)
    {
        if (!_checked.Remove(check))
        {
            _checked.Add(check);
        }
    }
}
