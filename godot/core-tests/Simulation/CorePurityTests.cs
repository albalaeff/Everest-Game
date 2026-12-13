using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The simulation core keeps to the rules of the step (docs/conventions/simulation-core.md
/// → The same result everywhere), as <c>core-purity.test.ts</c> holds today's.</summary>
public class CorePurityTests
{
    private static readonly ModuleCode Code = new("Simulation");

    public static TheoryData<string> Forbidden => [.. ModuleCode.Forbidden.Select(rule => rule.What)];

    [Fact]
    public void HasFilesToCheck()
    {
        Assert.Contains("Expedition.cs", Code.Files.Select(file => file.File));
    }

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void DoesNotUse(string what)
    {
        Assert.Empty(Code.Using(ModuleCode.Forbidden.Single(rule => rule.What == what).Pattern));
    }

    [Fact]
    public void UsesNothingButItselfNoneOfTheModulesAboveItAndNoEngine()
    {
        Assert.Empty(Code.Reaching("Everest.Physics", "Everest.Agents", "Everest.Content", "Everest.Saves"));
    }

    [Fact]
    public void FindsWhatItRefuses()
    {
        var pow = ModuleCode.Forbidden.Single(rule => rule.What.StartsWith("maths", StringComparison.Ordinal)).Pattern;
        var round = ModuleCode.Forbidden.Single(rule => rule.What.StartsWith("C#'s own rounding", StringComparison.Ordinal)).Pattern;
        var sort = ModuleCode.Forbidden.Single(rule => rule.What.StartsWith("sorts", StringComparison.Ordinal)).Pattern;

        Assert.Matches(pow, "var d = Math.Pow(x, 2);");
        Assert.Matches(pow, "var e = double.Exp(x);");
        Assert.DoesNotMatch(pow, "var s = Math.Sqrt(x) + Math.Floor(y);");
        Assert.Matches(round, "Math.Round(x)");
        Assert.DoesNotMatch(round, "JsMath.Round(x)");
        Assert.Matches(sort, "list.Sort((a, b) => a - b);");
    }
}
