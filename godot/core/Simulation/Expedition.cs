using System.Text.Json;

namespace Everest.Simulation;

/// <summary>An expedition's whole state, as plain data: resumed, it goes on exactly from here.</summary>
public sealed record ExpeditionSave(
    Scenario Scenario,
    int Step,
    IReadOnlyList<double> Random,
    IReadOnlyDictionary<string, JsonElement> Rules,
    IReadOnlyList<LoggedStep> Actions);

/// <summary>
/// One expedition: the same in the game, in a test and on the room server. <see cref="Advance"/>
/// is the only door: it takes one fixed step, with what every climber did since the last, and the
/// rules work out what happens. The players' actions come through it, and the agents' NPCs act at
/// its start, from the state the last step left, in the same scenario order (#212). It runs
/// whether or not anyone acted, so the mountain never waits. Nothing here knows a key, a screen or
/// a real clock.
/// </summary>
public sealed class Expedition
{
    private readonly IReadOnlyList<IRule> _rules;
    private readonly SimulationClock _clock;
    private readonly SeededRandom _random;
    private readonly ActionLog _log;
    private readonly Dictionary<string, int> _places;

    private Expedition(Scenario scenario, IReadOnlyList<IRule> rules, SimulationClock clock, SeededRandom random, ActionLog log)
    {
        Scenario = scenario;
        _rules = rules;
        _clock = clock;
        _random = random;
        _log = log;
        _places = [];
        for (var place = 0; place < scenario.Climbers.Count; place++)
        {
            _places[scenario.Climbers[place]] = place;
        }
    }

    public Scenario Scenario { get; }

    public static Expedition Start(Scenario scenario, IReadOnlyList<IRule> rules)
    {
        var expedition = new Expedition(scenario, rules, new SimulationClock(), SeededRandom.FromSeed(scenario.Seed), new ActionLog());
        expedition.LoadRules(scenario.Start);
        return expedition;
    }

    public static Expedition Resume(ExpeditionSave save, IReadOnlyList<IRule> rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(save.Step);

        var expedition = new Expedition(
            save.Scenario,
            rules,
            new SimulationClock(save.Step),
            SeededRandom.Restore(save.Random),
            new ActionLog(save.Actions));
        expedition.LoadRules(save.Rules);
        return expedition;
    }

    /// <summary>How many steps have been played.</summary>
    public int Step => _clock.Step;

    /// <summary>The seconds played, on the simulation's clock.</summary>
    public double Seconds => _clock.Seconds;

    /// <summary>Takes one fixed step, with what every player's climber did since the last, in any
    /// order, and what the agents' NPCs do in it (#212).</summary>
    public void Advance(IReadOnlyList<GameAction>? actions = null)
    {
        var ordered = InOrder(actions ?? []);
        _log.Add(_clock.Step, ordered);
        var sent = new Moment(_clock.Step, _clock.Seconds, ordered, _random);
        var steered = _rules.SelectMany(rule => rule.Act(sent)).ToList();
        var moment = steered.Count == 0 ? sent : sent with { Actions = InOrder([.. ordered, .. steered]) };
        foreach (var rule in _rules)
        {
            rule.Advance(moment);
        }
        _clock.Tick();
    }

    public ExpeditionSave Save()
    {
        var rules = new Dictionary<string, JsonElement>();
        foreach (var rule in _rules)
        {
            rules[rule.Name] = rule.Save();
        }
        return new ExpeditionSave(Scenario, _clock.Step, _random.Save(), rules, _log.Save());
    }

    private void LoadRules(IReadOnlyDictionary<string, JsonElement> states)
    {
        var names = new HashSet<string>();
        foreach (var rule in _rules)
        {
            // A save from before a rule existed goes on with the state the rule gives it (#258).
            JsonElement? state = states.TryGetValue(rule.Name, out var saved) ? saved : rule.Missing();
            if (!names.Add(rule.Name))
            {
                throw new ArgumentException($"Two rules are called {rule.Name}");
            }
            if (state is not { } found)
            {
                throw new ArgumentException($"No state for the rule {rule.Name}");
            }
            rule.Load(found);
        }
    }

    /// <summary>In the scenario's order of climbers, each one's actions as they came, so that which
    /// player's message reached the room server first changes nothing.</summary>
    private IReadOnlyList<GameAction> InOrder(IReadOnlyList<GameAction> actions) =>
        [.. actions.OrderBy(Place)];

    private int Place(GameAction action) =>
        _places.TryGetValue(action.Climber, out var place)
            ? place
            : throw new ArgumentException($"{action.Climber} isn't on this expedition");
}
