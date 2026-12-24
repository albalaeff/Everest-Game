using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Swayambhu;
using Xunit;

namespace Everest.Tests.Swayambhu;

/// <summary>Where people walk among solid things: round them, never through a rail, and with room for their shoulders.</summary>
public sealed class WalksTests
{
    // A yard ten metres square, with whatever stands in it.
    private static Walks Yard(params (float X0, float Z0, float X1, float Z1, float Low, float High)[] things)
    {
        var hard = new List<Vector3>();
        foreach (var (x0, z0, x1, z1, low, high) in things)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => hard.AddRange([a, b, c, a, c, d]);
            Quad(new(x0, high, z0), new(x1, high, z0), new(x1, high, z1), new(x0, high, z1));
            Quad(new(x0, low, z0), new(x1, low, z0), new(x1, high, z0), new(x0, high, z0));
            Quad(new(x0, low, z1), new(x1, low, z1), new(x1, high, z1), new(x0, high, z1));
            Quad(new(x0, low, z0), new(x0, low, z1), new(x0, high, z1), new(x0, high, z0));
            Quad(new(x1, low, z0), new(x1, low, z1), new(x1, high, z1), new(x1, high, z0));
        }
        return new Walks(hard, new(-6, -6), new(6, 6), 0, p => p.X is > -5 and < 5 && p.Y is > -5 and < 5);
    }

    [Fact]
    public void WaysGoRoundWhatStandsInThem()
    {
        var yard = Yard((-2, -.2f, 5, .2f, 0, 1));
        var way = yard.Way(new(3, -3), new(3, 3));
        Assert.NotNull(way);
        Assert.Equal(new Vector2(3, -3), way[0]);
        Assert.Equal(new Vector2(3, 3), way[^1]);
        Assert.Contains(way, p => p.X < -2);
        for (int i = 1; i < way.Count; i++) Assert.True(yard.Straight(way[i - 1], way[i], Walks.Room - .1f), $"{way[i - 1]} to {way[i]}");
    }

    [Fact]
    public void ThereIsNoWayThroughAClosedWall()
    {
        var yard = Yard((-5.5f, -.2f, 5.5f, .2f, 0, 1));
        Assert.Null(yard.Way(new(3, -3), new(3, 3)));
    }

    [Theory]
    [InlineData(0, .1f, true)]
    [InlineData(0, .4f, false)]
    [InlineData(1, 1.4f, false)]
    [InlineData(2, 2.4f, true)]
    public void PeopleStepOverALedgeAndUnderALintelButNotOverARail(float low, float high, bool free) =>
        Assert.Equal(free, Yard((-1, -1, 1, 1, low, high)).Clear(default) > 1);

    [Fact]
    public void OutOfATightPlaceNobodyGoesThroughTheRail()
    {
        var yard = Yard((-5, -.05f, 5, .05f, .8f, .9f));
        for (float x = -3; x < 3; x += .37f)
            foreach (int side in new[] { -1, 1 })
            {
                var p = yard.Free(new(x, side * .2f));
                Assert.True(p.Y * side > 0, $"{x} {side}: {p}");
                Assert.True(yard.Clear(p) >= Walks.Room);
            }
    }
}
