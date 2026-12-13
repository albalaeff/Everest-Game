using Everest.Core;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class LeadingTests
{
    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    private const double Ahead = 7;

    /// <summary>A player walking, stopping, going back and on again, a frame at a time, and Pemba
    /// ahead of them: each frame's player, his prints pressed as far as the walker presses them,
    /// and Pemba.</summary>
    private static IEnumerable<(double Time, double Player, double Pressed, Leading Pemba)> Walk(params (double Seconds, double Speed)[] legs)
    {
        var route = Icefall.Value;
        var walking = new Walking(route, Footfalls.Gait.Pemba);
        var pemba = new Leading(walking, route.Length);
        var (player, pressed, time) = (10.0, 0.0, 0.0);
        foreach (var (seconds, speed) in legs)
        {
            for (var at = 0.0; at < seconds; at += 1.0 / 60)
            {
                var frame = 1.0 / 60 + 0.003 * Math.Sin(time * 41);
                player = Math.Clamp(player + speed * frame, 0, route.Length);
                pressed = Math.Max(pressed, Math.Min(player + Ahead, route.Length));
                time += frame;
                pemba.Next(player, Ahead, pressed, frame);
                yield return (time, player, pressed, pemba);
            }
        }
    }

    private static readonly (double, double)[] Errands =
    [
        (2, 0), (8, 1.1), (3, 0), (0.4, 1.1), (2, 0), (5, 1.1), (4, -1.1), (6, 0), (6, 1.1), (1.5, 4.4), (3, 0), (10, 0.6), (4, 0),
    ];

    [Fact]
    public void HeNeverOutwalksHisPrintsNorWalksBack()
    {
        var before = double.NaN;
        foreach (var (time, _, pressed, pemba) in Walk(Errands))
        {
            Assert.True(pemba.Distance <= pressed + 1e-9, $"at {time:F2} s he is at {pemba.Distance:F3}, his prints pressed to {pressed:F3}");
            if (!double.IsNaN(before))
            {
                Assert.True(pemba.Distance >= before - 1e-12, $"he walked back at {time:F2} s");
            }
            before = pemba.Distance;
        }
    }

    [Fact]
    public void HeEasesIntoHisWalkAndOutOfIt()
    {
        var (speed, time) = (0.0, 0.0);
        foreach (var (now, _, _, pemba) in Walk(Errands))
        {
            var change = Math.Abs(pemba.Speed - speed) / (now - time);
            // The last few centimetres a second as he comes to a stop on his rest aside.
            var stopping = pemba.Speed == 0 && speed < 0.1;
            Assert.True(change < 2.9 || stopping, $"his speed changed by {change:F2} m/s² at {now:F2} s");
            (speed, time) = (pemba.Speed, now);
        }
    }

    [Fact]
    public void HeStopsOnOneBootTheOtherBesideIt()
    {
        var walking = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var stops = 0;
        var wasWalking = false;
        foreach (var (time, _, _, pemba) in Walk(Errands))
        {
            if (wasWalking && pemba.Speed == 0)
            {
                stops++;
                Assert.True(Math.Abs(walking.RestBefore(pemba.Distance + 1e-7) - pemba.Distance) < 1e-4, $"he stopped at {pemba.Distance:F3} at {time:F2} s, not at a rest");
            }
            wasWalking = pemba.Speed > 0;
        }
        Assert.True(stops >= 4, $"he stopped {stops} times");
    }

    [Fact]
    public void HeKeepsAheadOfAPlayerWalking()
    {
        foreach (var (time, player, _, pemba) in Walk((2, 0), (20, 1.1)))
        {
            if (time > 6)
            {
                Assert.InRange(pemba.Distance - player, Ahead - Leading.Short - 0.6, Ahead);
                Assert.True(pemba.Pace > 0.9);
            }
        }
    }

    [Fact]
    public void HeLooksBackForAPlayerWhoFallsBehind()
    {
        var (turned, lookedBack) = (false, false);
        foreach (var (_, _, _, pemba) in Walk((2, 0), (5, 1.1), (3, -1.1), (12, 0)))
        {
            turned |= pemba.Turn < -0.4;
            lookedBack |= pemba.Look.Yaw < -0.9;
            Assert.True(pemba.Turn is > -0.6 and < 0.01);
        }
        Assert.True(turned && lookedBack);
    }

    [Fact]
    public void AJumpPutsHimWhereHeWouldStand()
    {
        var route = Icefall.Value;
        var walking = new Walking(route, Footfalls.Gait.Pemba);
        var pemba = new Leading(walking, route.Length);
        pemba.Next(40, Ahead, 47, 1.0 / 60);
        Assert.Equal(walking.RestBefore(47), pemba.Distance, 9);
        Assert.Equal(0, pemba.Speed);
        pemba.Next(120, Ahead, 127, 1.0 / 60);
        Assert.Equal(walking.RestBefore(127), pemba.Distance, 9);
    }
    /// <summary>Pemba where the climb's core walks him, a frame at a time: the core steps twenty times
    /// a second, at <paramref name="legs"/>' speeds, and he's drawn between its last two steps; the
    /// player 6 m behind him.</summary>
    private static IEnumerable<(double Time, double Core, Leading Pemba)> Followed(double from, params (double Seconds, double Speed)[] legs)
    {
        var route = Icefall.Value;
        var pemba = new Leading(new Walking(route, Footfalls.Gait.Pemba), route.Length);
        var (before, after, sinceStep, time) = (from, from, 0.0, 0.0);
        foreach (var (seconds, speed) in legs)
        {
            for (var at = 0.0; at < seconds; at += 1.0 / 60)
            {
                var frame = 1.0 / 60 + 0.003 * Math.Sin(time * 41);
                time += frame;
                sinceStep += frame;
                while (sinceStep >= 0.05)
                {
                    sinceStep -= 0.05;
                    (before, after) = (after, after + speed * 0.05);
                }
                var drawn = before + (after - before) * sinceStep / 0.05;
                pemba.Follow(drawn, drawn - 6, frame);
                yield return (time, drawn, pemba);
            }
        }
    }

    [Fact]
    public void FollowingTheCoreHeGoesWhereItHasHimAtItsPace()
    {
        foreach (var (time, core, pemba) in Followed(30, (3, 1.2), (3, 0.6)))
        {
            Assert.Equal(core, pemba.Distance, 9);
            if (time is > 1 and < 3)
            {
                Assert.InRange(pemba.Speed, 1.1, 1.3);
                Assert.Equal(1, pemba.Pace, 2);
                Assert.True(pemba.Settled < 0.01);
            }
            if (time > 4.5)
            {
                Assert.InRange(pemba.Speed, 0.55, 0.65);
                Assert.InRange(pemba.Pace, 0.55, 0.65);
            }
        }
    }

    [Fact]
    public void StoppedByTheCoreHeStandsHisBootsTogetherAndLooksBack()
    {
        var (stood, lookedBack) = (false, false);
        foreach (var (time, _, pemba) in Followed(30, (3, 1), (8, 0)))
        {
            if (time > 3.6)
            {
                Assert.Equal(0, pemba.Speed);
                stood |= pemba.Settled > 0.95 && pemba.Pace < 0.01;
                lookedBack |= pemba.Look.Yaw < -0.9;
            }
        }
        Assert.True(stood && lookedBack);
    }

    [Fact]
    public void FollowingTheCoreAJumpStandsHimThere()
    {
        var route = Icefall.Value;
        var pemba = new Leading(new Walking(route, Footfalls.Gait.Pemba), route.Length);
        pemba.Follow(40, 35, 1.0 / 60);
        pemba.Follow(40.02, 35, 1.0 / 60);
        pemba.Follow(140, 135, 1.0 / 60);
        Assert.Equal(140, pemba.Distance);
        Assert.Equal(0, pemba.Speed);
        Assert.Equal(1, pemba.Settled);
    }
}
