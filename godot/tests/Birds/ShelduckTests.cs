using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Birds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Birds;

public class ShelduckTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;
    private static readonly River Bagmati = new(477, 6.6f, -14, -145, 305, [-92, 9, 74, 211], Decks: [(-30, -14), (20, 36), (142, 158)]);

    // Houses of up to 21 m over the water beyond its walls.
    private static float Banks(Vector3 at) => Bagmati.Water + (MathF.Abs(at.X - Bagmati.X) < 12 ? 0 : 21);

    private static float Turned(Quaternion a, Quaternion b) => 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(a, b))));

    // Lives on and checks that nothing jumps: not the body, not the head.
    private static void Live(Raft raft, float seconds, Action<float>? each = null)
    {
        var was = raft.Birds.ToDictionary(b => b, b => (b.At, b.Pose, b.Doing));
        for (float t = 0; t < seconds; t += Dt)
        {
            raft.Step(Dt);
            foreach (var b in raft.Birds)
            {
                var (at, pose, doing) = was[b];
                Assert.True(float.IsFinite(b.At.X + b.At.Y + b.At.Z) && float.IsFinite(b.Pose.HeadAt.X + b.Pose.Head.X), $"{b.Doing} at {t:F1} s");
                float step = Vector3.Distance(at, b.At), head = Vector3.Distance(at + pose.HeadAt, b.At + b.Pose.HeadAt), turn = Turned(pose.Body, b.Pose.Body), look = Turned(pose.Head, b.Pose.Head);
                string who = $"{doing} to {b.Doing} after {b.Since:F2} s, at {t:F1} s";
                Assert.True(step < (b.Flying ? .27f : .035f), $"{step:F3} m in one step: {who}");
                Assert.True(head < (b.Flying ? .29f : .060f), $"the head {head:F3} m in one step: {who}");
                Assert.True(turn < .13f, $"{turn:F2} turned in one step: {who}");
                Assert.True(look < .22f, $"the head {look:F2} turned in one step: {who}");
                was[b] = (b.At, b.Pose, b.Doing);
            }
            each?.Invoke(t);
        }
    }

    [Fact]
    public void They_live_a_quiet_day_on_the_water()
    {
        var raft = new Raft(Bagmati, Banks, 3);
        var seen = new Dictionary<Paddling, int>();
        float near = 9, far = 0;
        Live(raft, 600, _ =>
        {
            foreach (var b in raft.Birds)
            {
                seen[b.Doing] = seen.GetValueOrDefault(b.Doing) + 1;
                Assert.True(MathF.Abs(b.At.X - Bagmati.X) <= Bagmati.Half && MathF.Abs(b.At.Y - Bagmati.Water) < .08f, $"{b.Doing} at {b.At}");
            }
            foreach (var p in raft.Pairs)
            {
                float apart = Vector3.Distance(p.Drake.At, p.Duck.At);
                (near, far) = (Math.Min(near, apart), Math.Max(far, apart));
            }
        });
        output.WriteLine($"{string.Join(", ", seen.Select(s => $"{s.Key} {s.Value * 100 / seen.Values.Sum()} %"))}; mates {near:F2} to {far:F1} m apart");
        foreach (var doing in new[] { Paddling.Swim, Paddling.Dabble, Paddling.Upend, Paddling.Drink, Paddling.Preen, Paddling.Rest, Paddling.Shake }) Assert.Contains(doing, seen.Keys);
        Assert.DoesNotContain(Paddling.Fly, seen.Keys);
        Assert.True(near > .5f && far < 15);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(2, -1)]
    [InlineData(3, 1)]
    [InlineData(3, -1)]
    public void Who_runs_at_them_puts_up_both_and_they_come_down_elsewhere(int reach, int side)
    {
        var raft = new Raft(Bagmati, Banks, 5 + reach);
        Live(raft, 3);
        var pair = raft.Pairs[reach];
        var from = pair.Drake.At;
        float high = 0, start = -1, end = -1, roofs = 99;
        Live(raft, 75, t =>
        {
            raft.People.Clear();
            // Along the bank towards them, and there he stays.
            raft.People.Add(new(Bagmati.X + 4, Bagmati.Water + 1, from.Z + side * Math.Max(1.5f, 22 - 6 * t)));
            foreach (var b in new[] { pair.Drake, pair.Duck })
            {
                if (!b.Flying) continue;
                if (start < 0) start = t;
                end = t;
                high = Math.Max(high, b.At.Y - Bagmati.Water);
                Assert.True(b.At.Y >= Bagmati.Water, $"{b.Doing} under water");
                // Over the houses beside the river only high up.
                if (MathF.Abs(b.At.X - Bagmati.X) > 9) roofs = Math.Min(roofs, b.At.Y - Bagmati.Water);
            }
        });
        float moved = Math.Min(Vector3.Distance(from, pair.Drake.At), Vector3.Distance(from, pair.Duck.At));
        output.WriteLine($"up at {start:F1} s, down at {end:F1} s, {high:F0} m high, {roofs:F0} m over the banks, {moved:F0} m away");
        Assert.True(start > 0 && !pair.Drake.Flying && !pair.Duck.Flying, $"{pair.Drake.Doing}, {pair.Duck.Doing}");
        Assert.True(moved > 30 && Vector3.Distance(pair.Drake.At, pair.Duck.At) < 14 && roofs > 23);
    }

    [Fact]
    public void Who_walks_by_on_the_bank_is_watched_and_then_forgotten()
    {
        var raft = new Raft(Bagmati, Banks, 8);
        raft.People.Add(default);
        int minded = 0, late = 0, easy = 0;
        // Past them at a stroll, then still.
        Live(raft, 180, t =>
        {
            raft.People[0] = new(Bagmati.X + 9.6f, Bagmati.Water + 1, 48 + Math.Min(26, 1.1f * t));
            var bird = raft.Pairs[2].Drake;
            if (t < 40 && bird.Fear > .1f) minded++;
            if (t < 120) return;
            late++;
            if (bird.Doing is not (Paddling.Look or Paddling.Flee)) easy++;
        });
        output.WriteLine($"minded for {minded / 60f:F0} s, at ease for {easy * 100 / late} % of the last minute; {string.Join(", ", raft.Birds.Select(b => b.Doing))}");
        Assert.All(raft.Birds, b => Assert.False(b.Flying));
        Assert.True(minded > 120 && easy > late * .8f);
    }

    // The two closest reaches in the city. Coming back from a tight turn,
    // a pair may be too far off the river to start its descent on that pass.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    public void Both_land_after_a_short_flight_between_neighbouring_reaches(int reach, int side)
    {
        var river = Bagmati with { Reaches = [9, 74], Half = 6.4f };
        var raft = new Raft(river, Banks, 3);
        var pair = raft.Pairs[reach];
        float z = pair.Drake.At.Z;
        bool up = false;
        Live(raft, 90, t =>
        {
            raft.People.Clear();
            raft.People.Add(new(river.X + 4, river.Water + 1.2f, z + side * Math.Max(1.5f, 24 - 6 * t)));
            up |= pair.Drake.Flying && pair.Duck.Flying;
        });
        Assert.True(up);
        Assert.Equal(1 - reach, pair.Reach);
        foreach (var bird in new[] { pair.Drake, pair.Duck })
        {
            Assert.False(bird.Flying, $"{bird.Doing} at {bird.At}");
            Assert.InRange(MathF.Abs(bird.At.Z - river.Reaches[pair.Reach]), 0, River.Room + 3);
        }
    }
}
