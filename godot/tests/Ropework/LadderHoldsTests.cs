using Everest.Core.Ropework;
using Xunit;

namespace Everest.Tests.Ropework;

/// <summary>Hands and feet on a ladder up a wall, rung by rung (#455): today's
/// <c>ladder-holds.test.ts</c>, test for test.</summary>
public class LadderHoldsTests
{
    /// <summary>A ladder 6 m up a wall, as the route lays them: a rung every 28 cm from 14 cm up.</summary>
    private const double Lowest = 0.14;
    private const double Highest = 0.14 + 20 * LadderHolds.Spacing;
    private static readonly LadderHolds OnTheWall = new(Lowest, Highest);
    private static readonly int[] Hands = [0, 1];
    private static readonly int[] Feet = [2, 3];
    private static readonly int[] All = [0, 1, 2, 3];

    /// <summary>The limbs at each centimetre of a climb from <paramref name="from"/> to
    /// <paramref name="to"/> metres up the ladder.</summary>
    private static List<(double Up, LadderLimbs Limbs)> Climb(double from, double to)
    {
        var way = Math.Sign(to - from);
        var frames = new List<(double, LadderLimbs)>();
        for (var up = from; (to - up) * way >= 0; up += way * 0.01)
        {
            frames.Add((up, OnTheWall.At(up)));
        }
        return frames;
    }

    /// <summary>Whether <paramref name="up"/> is one of the ladder's rungs.</summary>
    private static bool ARung(double up)
    {
        var index = (up - Lowest) / LadderHolds.Spacing;
        return Math.Abs(index - Math.Round(index)) < 1e-9 && up <= Highest + 1e-9;
    }

    /// <summary>Each hand and foot where today's game has it, from below the ladder's foot to over
    /// its top (the fixtures' <c>ladder</c>).</summary>
    [Fact]
    public void EveryLimbIsTodays()
    {
        var rows = Today.Json.GetProperty("ladder").EnumerateArray().ToList();
        Assert.True(rows.Count > 200);
        foreach (var row in rows)
        {
            var up = row[0].GetDouble();
            var limbs = OnTheWall.At(up);
            foreach (var limb in All)
            {
                Assert.True(Math.Abs(row[1 + 2 * limb].GetDouble() - limbs[limb].Up) < 1e-9, $"limb {limb} at {up}: up {limbs[limb].Up}");
                Assert.True(Math.Abs(row[2 + 2 * limb].GetDouble() - limbs[limb].Moving) < 1e-9, $"limb {limb} at {up}: moving {limbs[limb].Moving}");
            }
        }
    }

    [Fact]
    public void HoldsEveryHandAndFootNotMovingOnARungOrAFootOnTheGround()
    {
        foreach (var (_, limbs) in Climb(0, 2.4))
        {
            foreach (var limb in All)
            {
                var (up, moving) = limbs[limb];
                if (moving == 0)
                {
                    Assert.True(ARung(up) || (Feet.Contains(limb) && up == 0), $"limb {limb} at {up}");
                }
            }
        }
    }

    [Fact]
    public void KeepsAHandOrFootOnItsRungWhileTheBodyClimbsPastItAndMovesItTwoRungsUp()
    {
        foreach (var limb in All)
        {
            double? held = null;
            var moves = 0;
            foreach (var (_, limbs) in Climb(0.6, 2.4))
            {
                var (up, moving) = limbs[limb];
                if (moving > 0)
                {
                    held = null;
                }
                else if (held is null)
                {
                    held = up;
                    moves += 1;
                }
                else
                {
                    Assert.Equal(held.Value, up, 9);
                }
            }
            Assert.True(moves >= 3, $"limb {limb} moved {moves} times");
        }
    }

    [Fact]
    public void MovesOneLimbAfterAnotherNeverThreeAtOnce()
    {
        var started = new List<int>();
        var before = OnTheWall.At(0.6);
        foreach (var (_, limbs) in Climb(0.61, 1.8))
        {
            foreach (var limb in All)
            {
                if (before[limb].Moving == 0 && limbs[limb].Moving > 0)
                {
                    started.Add(limb);
                }
            }
            Assert.True(All.Count(limb => limbs[limb].Moving > 0) <= 2);
            before = limbs;
        }
        int[] order = [1, 2, 0, 3];
        var first = Array.IndexOf(order, started.Count > 0 ? started[0] : -1);
        Assert.True(first >= 0);
        for (var index = 0; index < started.Count; index += 1)
        {
            Assert.Equal(order[(first + index) % order.Length], started[index]);
        }
    }

    [Fact]
    public void HasTheHandsOnRungsAboveTheHeadAndTheFeetOnRungsUnderTheHips()
    {
        foreach (var (up, limbs) in Climb(0.3, 1.2))
        {
            foreach (var hand in Hands)
            {
                Assert.InRange(limbs[hand].Up - up, 1.2, 1.9);
            }
            foreach (var foot in Feet)
            {
                Assert.InRange(limbs[foot].Up - up, -0.05, 0.6);
            }
        }
    }

    [Fact]
    public void ComesDownTheWayItWentUp()
    {
        var up = Climb(0.6, 2.4);
        var down = Climb(2.4, 0.6);
        static List<long> Held(List<(double Up, LadderLimbs Limbs)> frames, int limb)
        {
            var rungs = frames
                .Select(frame => frame.Limbs[limb])
                .Where(each => each.Moving == 0)
                .Select(each => (long)Math.Floor(each.Up * 1000 + 0.5))
                .ToList();
            return rungs.Where((rung, index) => index == 0 || rungs[index - 1] != rung).ToList();
        }
        foreach (var limb in All)
        {
            var wentUp = Held(up, limb);
            wentUp.Reverse();
            Assert.Equal(wentUp, Held(down, limb));
        }
    }

    [Theory]
    [InlineData(0.6, 2.84)]
    [InlineData(2.84, 0.6)]
    public void PutsEachBootDownOnARungOnceEveryTwoRungsTheLeftAndTheRightInTurn(double from, double to)
    {
        var landed = new List<int>();
        var before = OnTheWall.At(from);
        foreach (var (_, limbs) in Climb(from, to))
        {
            foreach (var foot in LadderHolds.Landed(before, limbs))
            {
                // Down on a rung, holding it, where the boot stays till its next turn.
                Assert.Equal(0, limbs[Feet[foot]].Moving);
                Assert.True(ARung(limbs[Feet[foot]].Up));
                landed.Add(foot);
            }
            before = limbs;
        }
        // 2.24 m is eight rungs: four turns of each boot's.
        Assert.InRange(landed.Count, 7, 9);
        for (var index = 1; index < landed.Count; index += 1)
        {
            Assert.NotEqual(landed[index - 1], landed[index]);
        }
    }

    [Fact]
    public void PutsNoBootDownWhileTheClimberStandsOnTheRungsNorABootAlreadyOnOne()
    {
        var standing = OnTheWall.At(1.3);
        Assert.Empty(LadderHolds.Landed(standing, OnTheWall.At(1.3)));
        var moving = Climb(0.6, 2.4).First(frame => frame.Limbs[2].Moving > 0.5).Limbs;
        Assert.Empty(LadderHolds.Landed(moving, moving));
    }

    [Fact]
    public void PutsTheLastBootDownOnTheGroundSteppingOffTheLowestRung()
    {
        var landed = new List<double>();
        var before = OnTheWall.At(1.2);
        foreach (var (_, limbs) in Climb(1.2, -0.6))
        {
            foreach (var foot in LadderHolds.Landed(before, limbs))
            {
                landed.Add(limbs[Feet[foot]].Up);
            }
            before = limbs;
        }
        Assert.Equal(0, landed[^1]);
    }

    [Fact]
    public void StandsAFootOnTheGroundBelowTheLowestRungAndKeepsAHandOnTheHighestAtTheTop()
    {
        var bottom = OnTheWall.At(0);
        Assert.Contains(Feet, foot => bottom[foot].Up == Lowest || bottom[foot].Up == 0);
        foreach (var foot in Feet)
        {
            Assert.True(bottom[foot].Up <= Lowest + 2 * LadderHolds.Spacing);
        }
        var top = OnTheWall.At(Highest + 0.14);
        foreach (var hand in Hands)
        {
            Assert.True(top[hand].Up <= Highest + 1e-9);
        }
    }
}
