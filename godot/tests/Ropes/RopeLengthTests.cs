using Everest.Core.Ropes;
using Xunit;

namespace Everest.Tests.Ropes;

public class RopeLengthTests
{
    [Fact]
    public void BringsEveryKindOfChainToItsLengthAsTodaysGameDoesToTheLastDigit()
    {
        var chains = 0;
        foreach (var chain in Recorded.Json.GetProperty("lengths").EnumerateArray())
        {
            var count = chain.GetProperty("count").GetInt32();
            var points = Recorded.Doubles(chain.GetProperty("points"));
            var giving = Recorded.Doubles(chain.GetProperty("giving"));
            var rest = Recorded.Doubles(chain.GetProperty("rest"));
            var solver = new RopeLength(count + 2);
            foreach (var bend in chain.GetProperty("bends").EnumerateArray())
            {
                solver.Bend(bend[0].GetInt32(), bend[1].GetDouble(), bend[2].GetDouble(), bend[3].GetDouble());
            }
            Assert.Equal(chain.GetProperty("offBefore").GetDouble(), solver.Off(points, giving, rest, count));
            solver.Solve(points, giving, rest, count, chain.GetProperty("passes").GetInt32());
            Assert.Equal(Recorded.Doubles(chain.GetProperty("out")), points);
            Assert.Equal(chain.GetProperty("off").GetDouble(), solver.Off(points, giving, rest, count));
            chains += 1;
        }
        Assert.Equal(24, chains);
    }

    [Fact]
    public void KnowsWhereItsPiecesAreBent()
    {
        var solver = new RopeLength(5);
        solver.Bend(2, 1, 2, 3);
        Assert.True(solver.BentAt(2, out var x, out var y, out var z));
        Assert.Equal((1.0, 2.0, 3.0), (x, y, z));
        Assert.False(solver.BentAt(1, out _, out _, out _));
        solver.Straighten();
        Assert.False(solver.BentAt(2, out _, out _, out _));
    }
}
