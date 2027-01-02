using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Birds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Birds;

public class KiteTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;
    private static readonly River Bagmati = new(477, 6.6f, -14, -145, 305, [-92, 9, 74, 211]);

    // The ground falls to the river from 100 m away.
    private static float Ground(float x) => -13 * (1 - Everest.Core.Kathmandu.Pigeons.Ease.Step(10, 105, MathF.Abs(x - 477)));

    // Houses of 12 m in blocks, streets 14 m wide every 60 m both ways, and the river between its walls.
    private static float City(Vector3 at)
    {
        if (MathF.Abs(at.X - 477) < 9.5f) return -14;
        float x = MathF.Abs((at.X % 60 + 60) % 60 - 30), z = MathF.Abs((at.Z % 60 + 60) % 60 - 30);
        return Ground(at.X) + (x > 23 || z > 23 || MathF.Abs(at.X - 477) < 15 ? 0 : 12);
    }

    private static Airspace Over(int seed)
    {
        var poles = new List<Pole>();
        for (int x = 300; x <= 660; x += 60)
            for (int z = -210; z <= 270; z += 30)
                if (Math.Abs(x - 477) > 14) poles.Add(new(new(x + 5.4f, Ground(x + 5.4f) + 7.2f, z), Vector3.UnitZ, -Vector3.UnitX));
        return new Airspace([new(505, 55, 87), new(420, 60, -43), new(560, 62, -98), new(400, 54, 106)], poles, Bagmati, City, seed);
    }

    private static float Turned(Quaternion a, Quaternion b) => 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(a, b))));

    private static void Live(Airspace sky, float seconds, Action<float>? each = null)
    {
        var was = sky.Kites.ToDictionary(k => k, k => (k.At, k.Pose, k.Doing));
        for (float t = 0; t < seconds; t += Dt)
        {
            sky.Step(Dt);
            foreach (var k in sky.Kites)
            {
                var (at, pose, doing) = was[k];
                string who = $"{doing} to {k.Doing} after {k.Since:F2} s, at {t:F1} s, {k.At}";
                Assert.True(float.IsFinite(k.At.X + k.At.Y + k.At.Z + k.Pose.HeadAt.X + k.Pose.Head.X), who);
                float step = Vector3.Distance(at, k.At), head = Vector3.Distance(at + pose.HeadAt, k.At + k.Pose.HeadAt), turn = Turned(pose.Body, k.Pose.Body), look = Turned(pose.Head, k.Pose.Head);
                Assert.True(step < .30f, $"{step:F3} m in one step: {who}");
                Assert.True(head < .33f, $"the head {head:F3} m in one step: {who}");
                Assert.True(turn < .13f, $"{turn:F2} turned in one step: {who}");
                Assert.True(look < .30f, $"the head {look:F2} turned in one step: {who}");
                foreach (var (a, b) in new[] { (pose.LeftFoot, k.Pose.LeftFoot), (pose.RightFoot, k.Pose.RightFoot) })
                {
                    float foot = Vector3.Distance(at + a.At, k.At + b.At);
                    Assert.True(foot < .32f, $"a foot {foot:F3} m in one step: {who}");
                }
                float over = k.At.Y - City(k.At);
                Assert.True(over > (k.Doing is Soaring.Stoop or Soaring.Climb ? .07f : k.Doing is Soaring.Come or Soaring.Land or Soaring.Leave ? .8f : k.Flying ? 3 : 5), $"{over:F1} m over what is below: {who}");
                was[k] = (k.At, k.Pose, k.Doing);
            }
            each?.Invoke(t);
        }
    }

    public static TheoryData<int> PatrolSeeds => new(Enumerable.Range(1, 96));

    [Theory]
    [MemberData(nameof(PatrolSeeds))]
    public void Patrols_clear_roofs_at_the_edge_of_the_river(int seed)
    {
        // Twelve-metre houses on both banks, with gaps between them. A kite
        // following the open channel can turn across a roof at short notice.
        static float Riverfront(Vector3 at)
        {
            float across = MathF.Abs(at.X - Bagmati.X);
            return Bagmati.Water + (across is >= 15 and <= 27 && MathF.Abs(at.Z % 40) < 8 ? 12 : 0);
        }
        var sky = new Airspace([new(505, 25, 87), new(420, 25, -43), new(455, 25, 106)], [], Bagmati, Riverfront, seed);
        bool crossed = false;
        for (int i = 0; i < 900 * 60; i++)
        {
            sky.Step(Dt);
            foreach (var k in sky.Kites)
            {
                if (k.Doing != Soaring.Patrol) continue;
                float roof = Riverfront(k.At);
                if (roof == Bagmati.Water) continue;
                float over = k.At.Y - roof;
                Assert.True(over >= 2, $"Patrol {over:F2} m above roof at {k.At} on tick {i} after {k.Since} s");
                crossed = true;
            }
        }
        Assert.True(crossed);
    }

    [Fact]
    public void They_live_a_day_over_the_city()
    {
        var sky = Over(4);
        var seen = new Dictionary<Soaring, int>();
        int caught = 0;
        float far = 0;
        Live(sky, 1500, _ =>
        {
            foreach (var k in sky.Kites)
            {
                seen[k.Doing] = seen.GetValueOrDefault(k.Doing) + 1;
                foreach (var cue in k.Cues.Where(c => c.What == "splash"))
                {
                    var a = k.Pose.LeftFoot.At;
                    var b = k.Pose.RightFoot.At;
                    var foot = a.Y < b.Y ? a : b;
                    var tip = k.At + foot * k.Size;
                    Assert.True(k.Holding && k.Doing == Soaring.Climb);
                    Assert.True(k.At.Y + foot.Y <= Bagmati.Water);
                    Assert.InRange(tip.Y - Bagmati.Water, -.03f, 0);
                    Assert.Equal(tip with { Y = Bagmati.Water }, cue.At);
                    caught++;
                }
                k.Cues.Clear();
                far = Math.Max(far, Vector3.Distance(k.At, new(477, 40, 0)));
            }
        });
        output.WriteLine($"{string.Join(", ", seen.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value * 100f / seen.Values.Sum():F1} %"))}; {caught} caught, at most {far:F0} m away");
        foreach (var doing in Enum.GetValues<Soaring>().Where(d => d != Soaring.Sleep)) Assert.Contains(doing, seen.Keys);
        Assert.True(caught > 3 && far < 330);
    }

    [Fact]
    public void At_night_they_sleep_on_poles_and_leave_in_the_morning()
    {
        var sky = Over(9);
        sky.Day = 0;
        Live(sky, 400);
        Assert.All(sky.Kites, k => Assert.Equal(Soaring.Sleep, k.Doing));
        Assert.Equal(sky.Kites.Count, sky.Kites.Select(k => k.At).Distinct().Count());
        sky.Day = 1;
        Live(sky, 240);
        Assert.Contains(sky.Kites, k => k.Flying);
        Assert.DoesNotContain(sky.Kites, k => k.Doing == Soaring.Sleep);
    }

    [Fact]
    public void Its_feet_stay_on_the_pole()
    {
        var sky = Over(9);
        sky.Day = 0;
        Live(sky, 400);
        var k = sky.Kites[0];
        var foot = k.At + k.Pose.LeftFoot.At;
        Live(sky, 60, _ => Assert.True(Vector3.Distance(foot, k.At + k.Pose.LeftFoot.At) < .001f));
        // Somebody on the roof beside it: it goes.
        sky.People.Add(k.At + new Vector3(4, 0, 0));
        Live(sky, 5);
        Assert.True(k.Flying && Vector3.Distance(k.At + k.Pose.LeftFoot.At, foot) > 5);
    }
}
