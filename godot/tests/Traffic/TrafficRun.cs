using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu;

namespace Everest.Tests.Traffic;

/// <summary>Some minutes of the city's traffic on its real streets, with people crossing, dogs and cows and what
/// stands at the kerbs, watched from one corner. Every fault is written down with who, where and when.</summary>
public abstract class TrafficRun
{
    internal static readonly RoadMap Map = Streets.TrafficMap();
    internal readonly CityTraffic City;
    internal readonly CityDay Day = new();
    internal readonly Vector2 Viewer = Streets.Plan(Streets.Dillibazar);
    internal readonly Dictionary<string, List<string>> Faults = [];
    internal readonly Dictionary<Cause, int> Standing = [];
    internal readonly Dictionary<HornReason, int> Horns = [];
    /// <summary>How many were near enough to be heard, on average.</summary>
    internal float Near;
    /// <summary>Bikes and others that were first at a stop line others had queued at, and all who queued there.</summary>
    internal int BikesFirst, First, BikesQueued, Queued;
    internal int WrongSide, Samples, Entered, LeftTurns, LeftOnTheMove;
    internal float LongestWait, Minutes;
    internal double Speed;

    internal TrafficRun(int seed, float hour, float minutes)
    {
        Minutes = minutes;
        Day.Advance((float)((hour - Day.LocalHour + 24) % 24 * 300));
        // A map of its own: junctions remember who is on them.
        var map = Streets.TrafficMap();
        var things = Streets.Roadside(map);
        City = new CityTraffic(map, Day, 420, Streets.Busy, Streets.Terminals.Select(Streets.Plan), seed);
        City.Settle(9, 22, Streets.Grazing);
        City.Fill();
        Watch(map, things, new Random(seed), (int)(minutes * 3600));
    }

    internal int Count(string fault) => Faults.TryGetValue(fault, out var all) ? all.Count : 0;
    internal string Tell(string fault) => Faults.TryGetValue(fault, out var all) ? $"{all.Count} {fault}: {string.Join("; ", all.Take(5))}" : "";

    private void Watch(RoadMap map, List<(Way Way, Fixture Thing)> things, Random chance, int ticks)
    {
        void Fault(string what, string who) => (Faults.TryGetValue(what, out var all) ? all : Faults[what] = []).Add(who);
        var crossings = map.Crossroads.Where(c => !c.Bend).SelectMany(c => c.Crossings).ToList();
        var was = City.Vehicles.Select(v => (v.Active, v.Front, v.Pass, v.Crossing, v.Speed)).ToArray();
        var slowest = new float[City.Vehicles.Count];
        var turn = new Turn?[City.Vehicles.Count];
        var touching = new HashSet<(int, int)>();
        // When each street was last open.
        var shut = new Dictionary<Way, float>();
        for (int t = 0; t < ticks; t++)
        {
            Day.Advance(CityTraffic.Tick);
            City.Passers.Clear();
            if (t % 60 == 0 && City.Strollers.Count < 90)
            {
                var p = new Stroller(crossings[chance.Next(crossings.Count)], chance.Next(2) == 0, 1 + .4f * chance.NextSingle());
                if (City.Near(p.At, 6).All(v => !v.Box.Holds(p.At, .8f))) City.Strollers.Add(p);
            }
            City.Step(Viewer);
            foreach (var honk in City.Honks) Horns[honk.Reason] = Horns.GetValueOrDefault(honk.Reason) + 1;
            foreach (var v in City.Vehicles)
            {
                var (active, front, pass, crossing, speed) = was[v.Index];
                string who = $"{v.Machine.Name}{v.Index} at {v.Front.X:F0} {v.Front.Y:F0}, {t / 60f:F1} s";
                if (active != v.Active && Vector2.Distance(active ? front : v.Front, Viewer) < CityTraffic.Unseen - 1) Fault("in sight", who);
                if (active && v.Active)
                {
                    if (Vector2.Distance(front, v.Front) > Math.Max(speed, v.Speed) * CityTraffic.Tick * 1.35f + .02f) Fault("jumps", who);
                    if (pass == null && v.Pass is { } got && v.Way.To.Officer is { OnDuty: true } o && !o.Lets(got.Turn)) Fault("against the police", who);
                    if (!crossing && v.Crossing)
                    {
                        Entered++;
                        if (pass?.Turn is { } way && v.Way.To.Officer is { OnDuty: true, Since: > 4 } him && (him.Palm(way.From)
                            || !way.Left && !him.Waved.Contains(way.From) && t / 60f - shut.GetValueOrDefault(way.From) > 2.4f)) Fault("past his palm", who);
                    }
                    if (v.Pass is { } mine && mine != pass) (turn[v.Index], slowest[v.Index]) = (mine.Turn, 99);
                    if (v.Pass != null) slowest[v.Index] = Math.Min(slowest[v.Index], v.Speed);
                    if (crossing && !v.Crossing && turn[v.Index] is { Left: true })
                    {
                        LeftTurns++;
                        if (slowest[v.Index] > .5f) LeftOnTheMove++;
                    }
                }
                was[v.Index] = (v.Active, v.Front, v.Pass, v.Crossing, v.Speed);
            }
            foreach (var node in map.Crossroads)
            {
                if (node.Officer is not { OnDuty: true } him) continue;
                foreach (var way in node.In) if (him.Waved.Contains(way)) shut[way] = t / 60f;
                foreach (var arm in new[] { him.Left, him.Right })
                    if (arm.Plain && arm.Side * him.Off(arm.To!, him.Heading) is not (> -.75f and < 2.35f)) Fault("an arm out of joint", $"junction {node.Index}, {t / 60f:F1} s, {arm.Side * him.Off(arm.To!, him.Heading):F2}");
            }
            Near += City.Vehicles.Count(v => v.Active && Vector2.Distance(v.Front, Viewer) < 70) / (float)ticks;
            if (t % 20 == 0) Look(map, things, touching, Fault, t / 60f);
        }
    }

    private void Look(RoadMap map, List<(Way Way, Fixture Thing)> things, HashSet<(int, int)> touching, Action<string, string> fault, float time)
    {
        foreach (var v in City.Vehicles)
        {
            if (!v.Active) continue;
            string who = $"{v.Machine.Name}{v.Index} at {v.Front.X:F0} {v.Front.Y:F0}, {time:F1} s, {v.Cause}";
            Samples++;
            Speed += v.Speed;
            if (!float.IsFinite(v.Speed + v.Front.X)) fault("not a number", who);
            LongestWait = Math.Max(LongestWait, v.Waited);
            if (v.Speed < .2f && v.Dwell <= 0) Standing[v.Cause] = Standing.GetValueOrDefault(v.Cause) + 1;
            if (!v.Crossing && v.Way.Back != null && v.Left < 0) WrongSide++;
            float outside = v.Crossing || v.Leaving ? v.Way.From.Outside(v.Front) : MathF.Abs(v.Left) + v.Machine.Half - v.Way.Half;
            if (v.Crossing) outside = v.Way.To.Outside(v.Front);
            if (outside > .75f) fault("off the road", $"{who} by {outside:F2}");
            if (v.Way.Use == RoadUse.Lane && !v.Machine.Slight) fault("a car in a lane", who);
            foreach (var o in City.Near(v.Box.Middle, 8))
                if (o.Index > v.Index && v.Box.Into(o.Box) > .02f && touching.Add((v.Index, o.Index))) fault("touches", $"{who} and {o.Machine.Name}{o.Index}");
            foreach (var a in City.Strays)
                if (Vector2.DistanceSquared(a.At, v.Front) < 64 && a.Box.Into(v.Box) > .03f) fault("into an animal", who);
            foreach (var p in City.Strollers)
                if (Vector2.DistanceSquared(p.At, v.Front) < 64 && v.Box.Holds(p.At, .02f)) fault("into somebody", who);
        }
        foreach (var (way, thing) in things)
        {
            var box = way.Box(thing);
            foreach (var v in City.Near(box.Middle, 8))
                if (v.Box.Into(box) > .03f) fault("into something", $"{v.Machine.Name}{v.Index} into the {thing.Kind} at {box.Middle.X:F0} {box.Middle.Y:F0}, {time:F1} s");
            foreach (var a in City.Strays)
                if (a.Box.Into(box) > .05f) fault("an animal in something", $"{(a.Cow ? "a cow" : "a dog")} in the {thing.Kind} at {box.Middle.X:F0} {box.Middle.Y:F0}, {time:F1} s");
        }
        foreach (var node in map.Crossroads)
        {
            for (int i = 0; i < node.Passes.Count; i++)
                for (int j = i + 1; j < node.Passes.Count; j++)
                    if (node.Passes[i].Zones.Meets(node.Passes[j].Zones) && !node.Passes[i].Behind.Contains(node.Passes[j]) && !node.Passes[j].Behind.Contains(node.Passes[i]))
                        fault("one square for two", $"junction {node.Index}, {time:F1} s");
            foreach (var way in node.In)
            {
                var queue = way.Riders.Where(v => !v.Crossing && v.Speed < .3f && v.Dwell <= 0 && way.End - v.S < 40).OrderByDescending(v => v.S).ToList();
                if (queue.Count < 4 || way.End - queue[0].S > 4 || queue.All(v => v.Machine.Bike) || !queue.Any(v => v.Machine.Bike)) continue;
                First++;
                if (queue[0].Machine.Bike) BikesFirst++;
                Queued += queue.Count;
                BikesQueued += queue.Count(v => v.Machine.Bike);
            }
        }
    }
}

/// <summary>Half past eight on a working morning.</summary>
public sealed class Morning() : TrafficRun(1, 8.5f, 3);

/// <summary>Five in the afternoon, other drivers.</summary>
public sealed class Evening() : TrafficRun(4, 17, 3);

/// <summary>Eleven at night.</summary>
public sealed class Night() : TrafficRun(3, 23, 2);
