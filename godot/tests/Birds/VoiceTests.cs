using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Birds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Birds;

public class VoiceTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;
    private static readonly River Bagmati = new(477, 6.6f, -14, -145, 305, [-92, 9, 74, 211]);

    private static float Banks(Vector3 at) => Bagmati.Water + (MathF.Abs(at.X - Bagmati.X) < 12 ? 0 : 21);

    // What was called, when and by whom; the bill must be open while it is.
    private static List<(float T, Winged Who, Cue What)> Hear(IEnumerable<Winged> birds, Action<float> step, float seconds, string word)
    {
        var all = birds.ToList();
        var heard = new List<(float, Winged, Cue)>();
        var due = new Dictionary<Winged, float>();
        for (float t = 0; t < seconds; t += Dt)
        {
            step(t);
            foreach (var b in all)
            {
                foreach (var cue in b.Cues.Where(c => c.What == word))
                {
                    heard.Add((t, b, cue));
                    due[b] = t + .12f;
                    Assert.True(Vector3.Distance(cue.At, b.At) < .5f, $"called {Vector3.Distance(cue.At, b.At):F2} m from itself");
                }
                b.Cues.Clear();
                if (!due.TryGetValue(b, out float when) || t < when) continue;
                Assert.True(b.Pose.Gape > .1f, $"called with its bill shut, {b.Pose.Gape:F2}");
                due.Remove(b);
            }
        }
        return heard;
    }

    [Fact]
    public void Ducks_that_are_put_up_call_and_keep_calling_on_the_wing()
    {
        var raft = new Raft(Bagmati, Banks, 6);
        var pair = raft.Pairs[1];
        float z = pair.Drake.At.Z, up = -1;
        var heard = Hear([pair.Drake, pair.Duck], t =>
        {
            raft.People.Clear();
            raft.People.Add(new(Bagmati.X + 4, Bagmati.Water + 1, z + Math.Max(1.5f, 22 - 6 * t)));
            raft.Step(Dt);
            if (up < 0 && pair.Drake.Flying && pair.Duck.Flying) up = t;
        }, 22, "shelduck");
        output.WriteLine($"up at {up:F1} s; calls at {string.Join(" ", heard.Select(h => $"{h.T:F1}"))}");
        Assert.True(up > 0);
        Assert.Equal(2, heard.Where(h => h.T < up + 3).Select(h => h.Who).Distinct().Count());
        Assert.InRange(heard.Count(h => h.T > up + 3), 2, 40);
        // One breath after the other, each with its own.
        foreach (var calls in heard.GroupBy(h => h.Who).Select(g => g.Select(h => h.T).ToList()))
            for (int i = 1; i < calls.Count; i++) Assert.True(calls[i] - calls[i - 1] > .35f, "a call over its own");
    }

    [Fact]
    public void Ducks_left_alone_say_little_by_day_and_nothing_at_night()
    {
        var raft = new Raft(Bagmati, Banks, 4);
        int day = Hear(raft.Birds, _ => raft.Step(Dt), 300, "shelduck").Count;
        raft.Day = 0;
        Hear(raft.Birds, _ => raft.Step(Dt), 90, "shelduck");
        int night = Hear(raft.Birds, _ => raft.Step(Dt), 200, "shelduck").Count;
        output.WriteLine($"{day} calls of eight ducks in five minutes, {night} at night");
        Assert.InRange(day, 8, 120);
        Assert.Equal(0, night);
    }

    [Fact]
    public void Kites_whinny_now_and_then_by_day()
    {
        var sky = new Airspace([new(505, 55, 87), new(420, 60, -43), new(560, 62, -98)], [], Bagmati, _ => 0, 2);
        int kites = sky.Kites.Count, day = Hear(sky.Kites, _ => sky.Step(Dt), 400, "kite").Count;
        sky.Day = 0;
        int night = Hear(sky.Kites, _ => sky.Step(Dt), 200, "kite").Count;
        output.WriteLine($"{day} calls of {kites} kites in 400 s, {night} at night");
        Assert.InRange(day, kites, kites * 12);
        Assert.Equal(0, night);
    }
}
