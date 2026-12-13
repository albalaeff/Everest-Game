using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Agents.Tests;

/// <summary>The agents run inside the core's step, so they keep the core's rules for the same result
/// everywhere (docs/conventions/agents.md), as <c>agents-purity.test.ts</c> holds today's.</summary>
public class AgentsPurityTests
{
    private static readonly ModuleCode Code = new("Agents");

    public static TheoryData<string> Forbidden => [.. ModuleCode.Forbidden.Select(rule => rule.What)];

    [Fact]
    public void HaveFilesToCheck()
    {
        Assert.Contains("Sherpa.cs", Code.Files.Select(file => file.File));
    }

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void DontUse(string what)
    {
        Assert.Empty(Code.Using(ModuleCode.Forbidden.Single(rule => rule.What == what).Pattern));
    }

    [Fact]
    public void ImportNothingButThemselvesTheSlopePhysicsAndTheCore()
    {
        Assert.Empty(Code.Reaching("Everest.Content", "Everest.Saves"));
    }
}
