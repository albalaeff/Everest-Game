using Everest.Content;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Tests.Climb;

/// <summary>The Icefall as a climb sets off on it, for the climb's tests (today's `IcefallForTests`):
/// the mountain's rules, the expedition started on them, and its slope physics.</summary>
internal sealed class TestIcefall
{
    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    public TestIcefall(double seed = 1, bool alone = false)
    {
        Mountain = new Mountain(Knowledge);
        Rules = Mountain.Rules();
        Expedition = Expedition.Start(Mountain.Scenario(seed, training: false, alone: alone), Rules.All);
    }

    public Mountain Mountain { get; }

    public ExpeditionRules Rules { get; }

    public Expedition Expedition { get; }

    public SlopePhysics Physics => Rules.Physics;
}
