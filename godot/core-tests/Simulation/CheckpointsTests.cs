using Everest.Content;
using Everest.Replays;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The packs, the tents and the devices take today's saves from the replays' whole climbs
/// (#399) and write them back as today's game wrote them, to the field and to the digest: until the
/// pieces are joined they can't play those climbs alone, since each reads the others' state.</summary>
public class TheReplaysCheckpointsTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    public static TheoryData<string> Climbs => ["base-camp-day", "icefall-up", "icefall-up-storm-night", "icefall-down"];

    private static IReadOnlyList<IRule> Rules()
    {
        var world = new PackWorld();
        var camp = new TentWorld();
        return
        [
            new Packs(new PackFacts(Knowledge).Numbers, world, world, new OxygenSystem(PacksTests.Oxygen, new MountainClock(60))),
            new Tents(new TentFacts(Knowledge).Numbers, new MountainClock(60), camp, camp, camp, Camping.Pitched),
            new Devices(Carried.Numbers, new MountainClock(60), new DeviceSlope()),
        ];
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void TakesTodaysSavesFromAClimbAndWritesThemBackTheSame(string climb)
    {
        var replay = Replay.Read(climb);
        var checkpoint = replay.Checkpoint;
        foreach (var rule in Rules())
        {
            var today = checkpoint.Rules[rule.Name];
            rule.Load(today);
            var save = rule.Save();
            Today.Same(today, save, $"{climb}.{rule.Name}");
            Assert.Equal(replay.RuleDigestAfter(rule.Name, checkpoint.Step), ReplayDigest.Of(save));
        }
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void LoadsAClimbsStartAndGoesOnFromItsOwnSave(string climb)
    {
        var replay = Replay.Read(climb);
        foreach (var rule in Rules())
        {
            rule.Load(replay.Scenario.Start[rule.Name]);
            var again = rule.Save();
            rule.Load(again);
            Today.Same(again, rule.Save(), $"{climb}.{rule.Name}");
        }
    }
}
