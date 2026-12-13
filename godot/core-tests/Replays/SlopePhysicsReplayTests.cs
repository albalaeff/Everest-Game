using System.Text.Json;
using Everest.Content;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The slope physics and the logbook (#414) in the whole climbs today's game recorded: the
/// states it saved of them load here and save again as they were, and the physics plays alone on the
/// real Icefall, from each climb's checkpoint with what its players did, as today's game plays it
/// there to the last digit.</summary>
public class SlopePhysicsReplayTests
{
    private static readonly SlopeSettings Settings = new SlopeFacts(new KnowledgeBase(KnowledgeFiles.All)).Settings;

    /// <summary>The climbs that ran the slope physics and the logbook: every replay but the
    /// clock's.</summary>
    private static readonly IReadOnlyList<string> ClimbNames =
        [.. Replay.Names.Where(name => Replay.Read(name).RuleNames.Contains(SlopePhysics.RuleName))];

    public static TheoryData<string> Climbs => [.. ClimbNames];

    /// <summary>
    /// Today's digests of the slope physics' save every 200 steps from each climb's checkpoint, and
    /// of the generator's state at the end, the physics alone on the knowledge base's numbers with
    /// the snow 0.6 soft, the players' logged actions on their steps, to 400 steps past the climb's
    /// end: recorded once by playing the same in today's TypeScript (src/physics, with the replays'
    /// <c>ReplayDigest</c>). The players walk at a fresh climber's stride with no body to tire them,
    /// so they go their own way, but each game goes it the same.
    /// </summary>
    private static readonly Dictionary<string, string[]> Alone = new(StringComparer.Ordinal)
    {
        ["icefall-up"] =
        [
            "6e4f234d", "87151048", "120367c3", "dbe06a9b", "762ac43d", "fde72c15", "690bff54", "00abe502",
            "22e67bb8", "f4289037", "2f302b27", "28cdd108", "1069ded7", "74e22997", "e5f9e973", "e0dcafcc",
        ],
        ["icefall-down"] =
        [
            "09d3da84", "696bd855", "200c76d8", "ba303fcf", "38a08381", "952e7739",
        ],
        ["icefall-up-storm-night"] =
        [
            "2b8fa1ce", "4648587e", "efe550c0", "1b98906f", "08159674", "b079231d", "0c7e69f5", "5c30541b",
            "639793a3", "b80b26f7",
        ],
        ["base-camp-day"] =
        [
            "bbf79158", "bbf79158", "bbf79158", "cbe83a26", "773e5a41", "ee5f0582", "ee5f0582", "c8d064bf",
        ],
    };

    [Fact]
    public void HasClimbsThatRanTheSlopePhysicsAndTheLogbook()
    {
        Assert.Equal(["base-camp-day", "icefall-down", "icefall-up", "icefall-up-storm-night"], ClimbNames);
        Assert.All(ClimbNames, name => Assert.Contains(Logbook.RuleName, Replay.Read(name).RuleNames));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void LoadsTheSlopePhysicsOfACheckpointAndSavesItAsTodaysGameDid(string name)
    {
        var state = Replay.Read(name).Checkpoint.Rules[SlopePhysics.RuleName];
        var physics = new SlopePhysics(Settings);

        physics.Load(state);

        Assert.Equal(ReplayDigest.Of(state), ReplayDigest.Of(physics.Save()));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void LoadsTheLogbookOfACheckpointAndSavesItAsTodaysGameDid(string name)
    {
        var state = Replay.Read(name).Checkpoint.Rules[Logbook.RuleName];
        var physics = new SlopePhysics(Settings);
        var clock = new MountainClock(1);
        var logbook = new Logbook(physics, new ObjectiveHazards(NoHazards, clock, physics), clock, new Stretch(0, 1));

        logbook.Load(state);

        Assert.Equal(ReplayDigest.Of(state), ReplayDigest.Of(logbook.Save()));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void PlaysThePhysicsAloneOnTheIcefallAsTodaysGameDoes(string name)
    {
        var replay = Replay.Read(name);
        var rule = SlopePhysics.RuleName;
        var scenario = replay.Scenario with
        {
            Start = new Dictionary<string, JsonElement> { [rule] = replay.Scenario.Start[rule] },
        };
        var save = new ExpeditionSave(
            scenario,
            replay.Checkpoint.Step,
            replay.Checkpoint.Random,
            new Dictionary<string, JsonElement> { [rule] = replay.Checkpoint.Rules[rule] },
            []);
        var physics = new SlopePhysics(Settings, new SteadySoftness(0.6));
        var expedition = Expedition.Resume(save, [physics]);
        var logged = replay.Actions.ToDictionary(step => step.Step, step => step.Actions);
        var digests = new List<string>();

        while (expedition.Step < replay.Steps + 400)
        {
            expedition.Advance(logged.GetValueOrDefault(expedition.Step, []));
            if ((expedition.Step - replay.Checkpoint.Step) % 200 == 0)
            {
                digests.Add(ReplayDigest.Of(physics.Save()));
            }
        }
        digests.Add(ReplayDigest.Of(JsonState.From(expedition.Save().Random)));

        Assert.Equal(Alone[name], digests);
    }

    /// <summary>Hazards a logbook loaded and saved never asks about.</summary>
    private static readonly HazardSettings NoHazards = new(
        new Dictionary<HazardKind, HazardOdds>(),
        new WarmthHours(6, 14, 20),
        new SunShares(0.5, 0),
        new HazardTraining(5));
}
