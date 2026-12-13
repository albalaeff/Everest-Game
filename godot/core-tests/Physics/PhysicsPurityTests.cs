using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>The slope physics runs inside the core's step, so it keeps the core's rules for the same
/// result everywhere (docs/conventions/slope-physics.md), as <c>physics-purity.test.ts</c> holds
/// today's.</summary>
public class PhysicsPurityTests
{
    private static readonly ModuleCode Code = new("Physics");

    public static TheoryData<string> Forbidden => [.. ModuleCode.Forbidden.Select(rule => rule.What)];

    [Fact]
    public void HasFilesToCheck()
    {
        Assert.Contains("Terrain.cs", Code.Files.Select(file => file.File));
    }

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void DoesNotUse(string what)
    {
        Assert.Empty(Code.Using(ModuleCode.Forbidden.Single(rule => rule.What == what).Pattern));
    }

    [Fact]
    public void ImportsNothingButItselfAndTheCoreNoDependencyAndNoneOfTheModulesAbove()
    {
        Assert.Empty(Code.Reaching("Everest.Agents", "Everest.Content", "Everest.Saves"));
    }
}
