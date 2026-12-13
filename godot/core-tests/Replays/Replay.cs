using System.Text.Json;
using Everest.Simulation;

namespace Everest.Replays;

/// <summary>The whole state once <c>Step</c> steps were played: the generator's and each rule's.</summary>
public sealed record ReplayCheckpoint(int Step, IReadOnlyList<double> Random, IReadOnlyDictionary<string, JsonElement> Rules);

/// <summary>
/// An expedition today's game played and wrote down for this one to play the same (#399,
/// <c>src/content/testing/replays.ts</c>): its scenario, the rules it ran, in order, what the
/// players did on each step, the digest of the state after every step (<see cref="ReplayDigest"/>),
/// each rule's own every <see cref="RulesEvery"/> steps, and the whole state at one step, to resume
/// from. <c>godot-replays.test.ts</c> plays them again in today's game, so they're what it plays
/// now; <c>UPDATE_REPLAYS=1</c> records them afresh.
/// </summary>
/// <param name="Digests">Eight hex digits for each step: the n-th are the state's digest once n
/// steps were played.</param>
/// <param name="RuleDigests">Each rule's state's digest, eight hex digits for every
/// <see cref="RulesEvery"/> steps played.</param>
public sealed record Replay(
    string Name,
    string About,
    IReadOnlyList<string> RuleNames,
    Scenario Scenario,
    int Steps,
    IReadOnlyList<LoggedStep> Actions,
    string Digests,
    IReadOnlyDictionary<string, string> RuleDigests,
    ReplayCheckpoint Checkpoint)
{
    /// <summary>Each rule's own digest is kept every this many steps.</summary>
    public const int RulesEvery = 50;

    /// <summary>Where the replays are, in the tests' own folder.</summary>
    public static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../Replays"));

    /// <summary>Every replay's name.</summary>
    public static IReadOnlyList<string> Names =>
        [.. Directory.EnumerateFiles(Folder, "*.json").Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal)];

    /// <summary>The replay called <paramref name="name"/>.</summary>
    public static Replay Read(string name) => JsonState.To<Replay>(JsonState.Parse(File.ReadAllText(Path.Combine(Folder, $"{name}.json"))));

    /// <summary>The recorded digest of the state once <paramref name="steps"/> steps were played.</summary>
    public string DigestAfter(int steps) => Digests.Substring((steps - 1) * 8, 8);

    /// <summary>The recorded digest of <paramref name="rule"/>'s state once <paramref name="steps"/>
    /// steps were played, a multiple of <see cref="RulesEvery"/>.</summary>
    public string RuleDigestAfter(string rule, int steps) => RuleDigests[rule].Substring((steps / RulesEvery - 1) * 8, 8);

    /// <summary>The digest of an expedition's state, as the replays take it.</summary>
    public static string StateDigest(IReadOnlyList<double> random, IReadOnlyDictionary<string, JsonElement> rules) =>
        ReplayDigest.Of(JsonState.From(new ReplayState(random, rules)));

    /// <summary>Plays the replay on <paramref name="rules"/>, fresh, from its scenario, or from its
    /// checkpoint where <paramref name="fromCheckpoint"/>, with what its players did, holding every
    /// step's state to the recorded one: what went its own way first, or null where nothing did.</summary>
    public string? Divergence(IReadOnlyList<IRule> rules, bool fromCheckpoint = false)
    {
        var names = rules.Select(rule => rule.Name).ToList();
        if (!names.SequenceEqual(RuleNames))
        {
            return $"The rules are {string.Join(", ", names)}, not {string.Join(", ", RuleNames)}";
        }
        var log = new ActionLog(Actions);
        var expedition = fromCheckpoint
            ? Expedition.Resume(
                new ExpeditionSave(Scenario, Checkpoint.Step, Checkpoint.Random, Checkpoint.Rules, [.. Actions.Where(logged => logged.Step < Checkpoint.Step)]),
                rules)
            : Expedition.Start(Scenario, rules);
        while (expedition.Step < Steps)
        {
            expedition.Advance(log.ActionsAt(expedition.Step));
            var save = expedition.Save();
            if (StateDigest(save.Random, save.Rules) != DigestAfter(expedition.Step))
            {
                return $"The state after {expedition.Step} steps isn't the one recorded{Which(expedition, log)}";
            }
        }
        return null;
    }

    /// <summary>Plays the replay on some of its rules alone, fresh, from its scenario, holding each
    /// one's state to its recorded digest every <see cref="RulesEvery"/> steps: for a rule that
    /// draws on no chance but its own and reads no other's state but the clock's, as the weather
    /// (#272), which so plays the same as in the whole expedition. What went its own way first, or
    /// null where nothing did.</summary>
    public string? RuleDivergence(IReadOnlyList<IRule> rules)
    {
        var unknown = rules.Select(rule => rule.Name).Where(name => !RuleNames.Contains(name)).ToList();
        if (unknown.Count > 0)
        {
            return $"{Name} ran no {string.Join(", ", unknown)}";
        }
        var log = new ActionLog(Actions);
        var expedition = Expedition.Start(Scenario, rules);
        while (expedition.Step + RulesEvery <= Steps)
        {
            for (var step = 0; step < RulesEvery; step += 1)
            {
                expedition.Advance(log.ActionsAt(expedition.Step));
            }
            var states = expedition.Save().Rules;
            var differ = rules.Select(rule => rule.Name).Where(rule => ReplayDigest.Of(states[rule]) != RuleDigestAfter(rule, expedition.Step)).ToList();
            if (differ.Count > 0)
            {
                return $"After {expedition.Step} steps, {string.Join(", ", differ)} differ";
            }
        }
        return null;
    }

    /// <summary>Which rules' states aren't the ones recorded at the next step their digests were
    /// kept, played on from a step that went its own way.</summary>
    private string Which(Expedition expedition, ActionLog log)
    {
        var at = (expedition.Step + RulesEvery - 1) / RulesEvery * RulesEvery;
        if (at > Steps)
        {
            return "";
        }
        while (expedition.Step < at)
        {
            expedition.Advance(log.ActionsAt(expedition.Step));
        }
        var rules = expedition.Save().Rules;
        var differ = RuleNames.Where(rule => ReplayDigest.Of(rules[rule]) != RuleDigestAfter(rule, at));
        return $": after {at} steps, {string.Join(", ", differ)} differ";
    }

    private sealed record ReplayState(IReadOnlyList<double> Random, IReadOnlyDictionary<string, JsonElement> Rules);
}
