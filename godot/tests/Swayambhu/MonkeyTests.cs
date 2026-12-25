using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Swayambhu.Monkeys;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Swayambhu;

public class MonkeyTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;

    [Fact]
    public void A_ray_finds_the_same_as_a_look_at_every_triangle()
    {
        var yard = new Yard();
        var dice = new Random(3);
        float Roll(float a, float b) => a + (b - a) * dice.NextSingle();
        for (int i = 0; i < 4000; i++)
        {
            var from = new Vector3(Roll(-13, 13), Roll(-1, 5), Roll(-13, 13));
            var way = Vector3.Normalize(new Vector3(Roll(-1, 1), Roll(-1, 1), Roll(-1, 1)));
            float best = 40;
            for (int k = 0; k < yard.Hard.Count; k += 3)
                if (new Solids([yard.Hard[k], yard.Hard[k + 1], yard.Hard[k + 2]]).Ray(from, way, 40, out float d, out _)) best = Math.Min(best, d);
            bool hit = yard.Solids.Ray(from, way, 40, out float far, out var normal);
            Assert.Equal(best < 40, hit);
            if (!hit) continue;
            Assert.Equal(best, far, 3);
            Assert.True(Vector3.Dot(normal, way) <= 0);
        }
    }

    [Fact]
    public void A_way_leads_round_the_block_and_up_onto_its_roof()
    {
        var yard = new Yard();
        Vector3 a = new(-6, 0, 1.5f), b = new(7.5f, 0, -7), roof = new(7.5f, Yard.Roof, 1.5f);
        List<Knot> Way(Vector3 from, Vector3 to)
        {
            int p = yard.Ground.Find(from, out var on), q = yard.Ground.Find(to, out var end);
            Assert.True(p >= 0 && q >= 0);
            return yard.Ground.Route(new(), p, on, q, end) ?? throw new Xunit.Sdk.XunitException("no way");
        }
        var flat = Way(a, b);
        float length = 0;
        var last = a;
        foreach (var k in flat) { length += Vector3.Distance(last, k.At); last = k.At; }
        Assert.All(flat, k => Assert.Equal(By.Walk, k.By));
        output.WriteLine($"{length:F1} m for {Vector3.Distance(a, b):F1}: {string.Join(' ', flat.Select(k => k.At))}");
        Assert.InRange(length, Vector3.Distance(a, b) - .01f, Vector3.Distance(a, b) * 1.25f);
        // Between any two knots there is nothing to walk into.
        last = a;
        foreach (var k in flat) { Assert.True(yard.Solids.Clear(last + Vector3.UnitY * .2f, k.At + Vector3.UnitY * .2f)); last = k.At; }
        var up = Way(a, roof);
        Assert.Contains(up, k => k.By is not By.Walk);
        Assert.Equal(Yard.Roof, up[^1].At.Y, 2);
    }

    [Theory]
    [InlineData(1.5f, 1.0f)]
    [InlineData(2.5f, -2.0f)]
    [InlineData(.6f, 0)]
    public void A_leap_ends_where_it_should(float far, float up)
    {
        Vector3 a = new(1, 2, 3), b = new(1 + far * .6f, 2 + up, 3 - far * .8f);
        var leap = Leap.Between(a, b);
        Assert.True(Vector3.Distance(leap.At(0), a) < 1e-3f);
        Assert.True(Vector3.Distance(leap.At(leap.Time), b) < 1e-3f, $"{leap.At(leap.Time)} for {b}");
        Assert.True(leap.At(leap.Time / 2).Y > Math.Min(a.Y, b.Y));
        Assert.True(leap.Going(leap.Time).Y < 0);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(24)]
    [InlineData(44)]
    [InlineData(60)]
    public void A_troop_has_its_heads_its_mothers_and_its_young(int count)
    {
        var troop = new Yard().Settle(new Tuning { Count = count });
        int Of(Role r) => troop.Monkeys.Count(m => m.Role == r);
        Assert.Equal(count, troop.Monkeys.Count);
        Assert.InRange(Of(Role.Alpha), 1, 2);
        Assert.True(Of(Role.Female) >= Of(Role.Male));
        Assert.True(Of(Role.Infant) >= 1 && Of(Role.Juvenile) >= 1);
        Assert.All(troop.Monkeys.Where(m => m.Role is Role.Infant), m => Assert.Equal(Role.Female, m.Mother!.Role));
        Assert.Equal(1, troop.Monkeys.Max(m => m.Rank));
        Assert.Equal(Role.Alpha, troop.Monkeys.MaxBy(m => m.Rank)!.Role);
        // No two of them are alike.
        Assert.Equal(count, troop.Monkeys.Select(m => (m.Nature, m.Body.Size)).Distinct().Count());
    }

    [Fact]
    public void What_they_are_like_follows_the_tuning()
    {
        float Mean(Tuning t, Func<Nature, float> what) => (float)Enumerable.Range(0, 400).Average(i => what(Nature.Of(new Random(i), Role.Juvenile, t)));
        Assert.True(Mean(new() { Boldness = 1 }, n => n.Bold) > Mean(new() { Boldness = 0 }, n => n.Bold) + .3f);
        Assert.True(Mean(new() { Greed = 1 }, n => n.Greedy) > Mean(new() { Greed = 0 }, n => n.Greedy) + .3f);
        Assert.True(Mean(new() { Aggression = 1 }, n => n.Fierce) > Mean(new() { Aggression = 0 }, n => n.Fierce) + .3f);
        Assert.True(Mean(new() { Playfulness = 1 }, n => n.Playful) > Mean(new() { Playfulness = 0 }, n => n.Playful) + .2f);
    }

    [Fact]
    public void Two_minutes_in_the_yard_go_smoothly_and_with_much_to_see()
    {
        var troop = new Yard().Settle(new Tuning { Count = 24 });
        troop.Step(Dt);
        Vector3 Loins(Monkey m) => m.Body.Rig.At[(int)Joint.Pelvis];
        var was = troop.Monkeys.ToDictionary(m => m, m => (At: Loins(m), m.Body.Heading));
        var seen = new HashSet<Aim>();
        int leaps = 0, off = 0, stood = 0;
        float worst = 0, spin = 0;
        string who = "", whirls = "";
        troop.Leapt = (_, up, _) => leaps += up ? 1 : 0;
        for (int i = 0; i < 120 * 60; i++)
        {
            troop.Step(Dt);
            foreach (var m in troop.Monkeys)
            {
                float d = Vector3.Distance(was[m].At, Loins(m)), turn = 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(was[m].Heading, m.Body.Heading))));
                Assert.True(float.IsFinite(d), $"{m.Role} {m.Id} is nowhere at {troop.Time:F1} s");
                if (d > worst) (worst, who) = (d, $"{m.Role} {m.Id} {m.Aim} {m.Way.Going} {m.Body.Act} at {troop.Time:F1} s");
                if (turn > spin) (spin, whirls) = (turn, $"{m.Role} {m.Id} {m.Aim} {m.Way.Going} {m.Body.Act} at {troop.Time:F1} s");
                was[m] = (Loins(m), m.Body.Heading);
                seen.Add(m.Aim);
                if (i < 600 || m.Way.Going is not (Going.Still or Going.Walking)) continue;
                stood++;
                // At a roof's edge its middle may be a finger's breadth beyond the edge.
                bool Under(Vector3 by) => troop.Solids.Find(m.At + by, Vector3.UnitY, .4f, .4f, out var floor, out _) && MathF.Abs(floor.Y - m.At.Y) <= .12f;
                if (!Under(default) && !Under(new(.04f, 0, 0)) && !Under(new(-.04f, 0, 0)) && !Under(new(0, 0, .04f)) && !Under(new(0, 0, -.04f))) off++;
            }
        }
        output.WriteLine($"{leaps} leaps, the longest step {worst:F2} m by {who}; {off} of {stood} off the ground; {string.Join(' ', seen)}");
        // Ten metres a second is a fall from the highest line, and nobody turns round in five pictures.
        Assert.True(worst < .17f, $"{worst:F2} m in one step: {who}");
        Assert.True(spin < .6f, $"{spin:F2} turned in one step: {whirls}");
        Assert.True(off < stood * .005f, $"{off} of {stood} times nothing was underfoot");
        Assert.True(leaps > 3);
        foreach (var aim in new[] { Aim.Watch, Aim.Rest, Aim.Forage, Aim.Groom, Aim.Play, Aim.Cling }) Assert.Contains(aim, seen);
    }

    [Fact]
    public void A_little_one_is_let_down_without_a_leap_and_lands_on_its_feet()
    {
        var troop = new Yard().Settle(new Tuning { Count = 40 });
        Vector3 Loins(Monkey m) => m.Body.Rig.At[(int)Joint.Pelvis];
        var from = new Dictionary<Monkey, float>();
        int down = 0, held = 0;
        float rise = 0, spin = 0;
        for (int i = 0; i < 240 * 30; i++)
        {
            var was = troop.Monkeys.Where(m => m.Role is Role.Infant).ToDictionary(m => m, m => (m.Carried, Loins(m).Y, m.Body.Heading));
            troop.Step(1 / 30f);
            foreach (var (m, (carried, high, heading)) in was)
            {
                if (m.Carried) { held++; from.Remove(m); continue; }
                if (carried && m.Mother!.Way.Going is Going.Still && m.Fear < .4f) from[m] = high;
                if (!from.TryGetValue(m, out float began)) continue;
                rise = MathF.Max(rise, Loins(m).Y - MathF.Max(began, m.At.Y + .33f * m.Body.Size));
                spin = MathF.Max(spin, 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(heading, m.Body.Heading)))));
                if (m.Way.Going is Going.Flying) continue;
                Assert.True(m.Body.Up.Y > .8f, $"{m.Id} comes down on its back at {troop.Time:F1} s");
                down++;
                from.Remove(m);
            }
        }
        output.WriteLine($"{down} let down, {held / 30} s held; rose {rise * 1000:F0} mm, turned {spin:F2} a step");
        Assert.True(down > 5 && held > 300);
        Assert.True(rise < .06f, $"it rose {rise:F2} m");
        Assert.True(spin < .6f, $"it turned {spin:F2} in one step");
    }

    [Fact]
    public void The_flags_are_apart_while_a_monkey_hangs_from_their_line_and_together_again_after()
    {
        var troop = new Yard().Settle(new Tuning { Count = 24 }, new([new(-9, 1.5f, -6), new(-6, 1.35f, -6), new(-3, 1.5f, -6)], false));
        var partings = new Partings();
        int hung = 0, idle = 0;
        for (int i = 0; i < 400 * 30; i++)
        {
            troop.Step(1 / 30f);
            partings.Step(troop.Monkeys, 1 / 30f);
            idle = troop.Monkeys.Any(m => m.Way.Grip is not null) ? 0 : idle + 1;
            if (idle > 30) foreach (var p in partings.Places) Assert.Equal(0, p.Open);
            foreach (var m in troop.Monkeys.Where(m => m.Way.Going is Going.Hanging))
            {
                hung++;
                var hands = m.Way.Grip!.Value.At;
                Assert.Contains(partings.Places.ToArray(), p => p.Open > .8f && Vector3.Distance(p.At, hands) < .01f && p.Half > .1f);
            }
        }
        output.WriteLine($"{hung / 30f:F0} s hung");
        Assert.True(hung > 90);
    }

    [Fact]
    public void At_night_they_sleep_high_up_and_in_the_morning_they_come_down()
    {
        var troop = new Yard().Settle(new Tuning { Count = 24 });
        for (int i = 0; i < 20 * 60; i++) troop.Step(Dt);
        double High() => troop.Monkeys.Average(m => m.At.Y);
        double day = High();
        troop.Night = 1;
        for (int i = 0; i < 120 * 60; i++) troop.Step(Dt);
        int asleep = troop.Monkeys.Count(m => m.Body.Act is Act.Doze or Act.Sit or Act.Scratch or Act.Pick or Act.Yawn or Act.Cling or Act.Ride or Act.Nurse);
        Assert.True(asleep >= troop.Monkeys.Count * .85, $"{asleep} of {troop.Monkeys.Count} asleep: {string.Join(' ', troop.Monkeys.Select(m => m.Body.Act))}");
        Assert.True(High() > day + .6, $"{day:F2} m by day, {High():F2} m at night");
        troop.Night = 0;
        for (int i = 0; i < 90 * 60; i++) troop.Step(Dt);
        Assert.Contains(troop.Monkeys, m => m.Aim is not (Aim.Rest or Aim.Watch or Aim.Cling));
    }

    [Fact]
    public void The_same_seed_lives_the_same_minute()
    {
        List<Vector3> Live()
        {
            var troop = new Yard().Settle(new Tuning { Count = 16 });
            for (int i = 0; i < 60 * 60; i++) troop.Step(Dt);
            return [.. troop.Monkeys.Select(m => m.At)];
        }
        Assert.Equal(Live(), Live());
    }

    [Fact]
    public void Paws_that_stand_do_not_slide()
    {
        var troop = new Yard().Settle(new Tuning { Count = 16, Seed = 8 });
        var was = new Dictionary<(Monkey, int), Vector3>();
        double slid = 0;
        int steps = 0;
        for (int i = 0; i < 60 * 60; i++)
        {
            troop.Step(Dt);
            foreach (var m in troop.Monkeys)
                for (int k = 0; k < 4; k++)
                {
                    var paw = m.Body.Feet.At[k];
                    if (m.Way.Going is Going.Walking && m.Body.Act is Act.Go && !m.Body.Feet.InAir((Paw)k) && was.TryGetValue((m, k), out var before) && before != default) { slid += Vector3.Distance(before, paw); steps++; }
                    was[(m, k)] = !m.Body.Feet.InAir((Paw)k) ? paw : default;
                }
        }
        output.WriteLine($"{slid / Math.Max(1, steps) * 1000:F2} mm a step over {steps}");
        Assert.True(steps > 2000);
        Assert.True(slid / steps < .0015, $"{slid / steps * 1000:F2} mm a step");
    }

    [Fact]
    public void A_clap_frightens_the_near_ones_more_than_the_far()
    {
        var troop = new Yard().Settle(new Tuning { Count = 24, Seed = 5 });
        for (int i = 0; i < 300; i++) troop.Step(Dt);
        // Somebody claps two metres from one of them.
        var at = troop.Monkeys[0].At + new Vector3(1.6f, 1.4f, 1.2f);
        troop.Noise(at, 1);
        var near = troop.Monkeys.OrderBy(m => Vector3.Distance(m.At, at)).ToArray();
        bool left = false;
        for (int i = 0; i < 40; i++) troop.Step(Dt);
        float Fear(IEnumerable<Monkey> of) => of.Average(m => m.Fear);
        Assert.True(Fear(near.Take(8)) > Fear(near.TakeLast(8)), "the far ones are more afraid");
        for (int i = 0; i < 90; i++) { troop.Step(Dt); left |= troop.Monkeys.Exists(m => m.Aim is Aim.Flee or Aim.Yield); }
        Assert.True(left, "nobody made off: " + string.Join(' ', near.Select(m => $"{Vector3.Distance(m.At, at):F1}m {m.Fear:F2} {m.Aim}")));
    }

    // A visitor who stands in the yard. Hand is held out when told.
    private static Troop Visited(Tuning tuning)
    {
        var troop = new Yard().Settle(tuning);
        var v = troop.Visitor;
        (v.Here, v.At, v.Eyes, v.Look, v.HandAt) = (true, new(-2, 0, -2), new(-2, 1.6f, -2), Vector3.Normalize(new(.3f, -.2f, -1)), new(-1.9f, .9f, -2.5f));
        return troop;
    }

    [Fact]
    public void Food_held_out_is_taken_from_the_hand_and_eaten()
    {
        var troop = Visited(new Tuning { Count = 20, Thefts = false });
        var v = troop.Visitor;
        var food = new Thing(ThingKind.Banana, v.HandAt) { Worn = true };
        troop.Things.Add(food);
        (v.Hand, v.Offering) = (food, true);
        Monkey? took = null, ate = null;
        float far = 9;
        troop.Took = (m, _) => (took, far) = (m, Vector3.Distance(m.Body.Rig.PalmOf(m.Body.Manner.Hand), v.HandAt));
        troop.Ate = (m, t) => { if (t == food) ate = m; };
        for (int i = 0; i < 60 * 120 && ate is null; i++) troop.Step(Dt);
        Assert.NotNull(took);
        Assert.Null(v.Hand);
        Assert.True(far < .30f, $"the hand was {far:F2} m from the food");
        Assert.NotNull(ate);
        Assert.True(food.Gone);
    }

    [Fact]
    public void Glasses_are_stolen_and_come_back_for_food()
    {
        var troop = Visited(new Tuning { Count = 20, Boldness = .9f, Greed = .9f });
        var v = troop.Visitor;
        var glasses = new Thing(ThingKind.Glasses, v.Eyes) { Worn = true };
        troop.Things.Add(glasses);
        v.Worn.Add(glasses);
        bool back = false;
        Monkey? thief = null;
        troop.Stole = (m, t) => { if (t == glasses) thief = m; };
        troop.Returned = (_, t) => back |= t == glasses;
        for (int i = 0; i < 60 * 240 && thief is null; i++) troop.Step(Dt);
        Assert.NotNull(thief);
        Assert.Empty(v.Worn);
        Assert.True(glasses.Stolen);
        // Off it runs, and sits down somewhere with it.
        for (int i = 0; i < 60 * 12; i++) troop.Step(Dt);
        Assert.True(Vector3.Distance(thief.At, v.At) > 2.5f);
        for (int i = 0; i < 60 * 60 && !back; i++)
        {
            if (i % 240 == 0 && thief.Holds == glasses) troop.Throw(new Thing(ThingKind.Banana, default), thief.At + new Vector3(.8f, 1, 0), default);
            troop.Step(Dt);
        }
        Assert.True(back, "the glasses were never let go");
        for (int i = 0; i < 180; i++) troop.Step(Dt);
        Assert.True(glasses is { Holder: null, Resting: true, Gone: false });
    }

    [Fact]
    public void Nothing_is_taken_when_thefts_are_off()
    {
        var troop = Visited(new Tuning { Count = 20, Boldness = 1, Greed = 1, Thefts = false });
        var cap = new Thing(ThingKind.Cap, troop.Visitor.Eyes) { Worn = true };
        troop.Things.Add(cap);
        troop.Visitor.Worn.Add(cap);
        for (int i = 0; i < 60 * 120; i++) troop.Step(Dt);
        Assert.True(cap.Worn);
    }
}
