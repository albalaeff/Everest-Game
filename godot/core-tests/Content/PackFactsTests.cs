using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The packs' numbers from the knowledge base. Today's game has no test of its own for
/// them (its pack story tests play them, #417): this holds them to the numbers today's
/// <c>PackFacts</c> reads (Recorded/packs.json), to the last digit.</summary>
public class PackFactsTests
{
    [Fact]
    public void GivesThePacksTheNumbersTodaysGameDoes()
    {
        var facts = new PackFacts(new KnowledgeBase(KnowledgeFiles.All));

        Today.Same(Today.Recorded("packs.json").GetProperty("facts"), JsonState.From(facts.Numbers));
    }
}
