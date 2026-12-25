using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

internal sealed partial class CityTraffic
{
    /// <summary>How often the watchdog has had to step in, by what it did.</summary>
    internal int Yielded, Backed, Rerouted, Recalled;

    // Drivers who wait for each other in a ring would wait for ever. Every half second, look for one and have the
    // smallest in it give way.
    private void Watch(float dt)
    {
        foreach (var v in Vehicles)
        {
            if (!v.Active || v.Waited < 2 || v.Backing > 0) continue;
            // Somebody stands where a long tail swings out: a rider walks his machine aside. At the line a car goes
            // back a little for one that is crossing.
            if (v.Cause == Cause.Squeeze && v.Blocker is { Speed: < .2f } beside && Every(v, 2, dt))
                if (beside.Machine.Bike) beside.Shuffle(v);
                else if (v.Crossing) GiveWay(beside);
            // Too near what is standing there to get out past it, or caught beside it on the way.
            // Where there's no way past, going back doesn't make one.
            bool walled = v.Walled && v.Cause == Cause.Thing;
            bool near = v.Short > .2f && v.Cause == Cause.Thing && Every(v, 2.5f, dt), caught = v.Blocker == null && v.Cause == Cause.Thing && Every(v, 4, dt);
            if ((near || caught) && !walled && !v.Crossing && Stuck(v) && GiveWay(v) || v.Waited < 6) continue;
            var ring = Ring(v);
            if (ring != null)
            {
                var least = ring.Where(o => !o.Crossing).OrderBy(o => o.Machine.Rank).ThenByDescending(o => o.Driver.Patience).ToList();
                if (least.Exists(GiveWay)) continue;
            }
            // Nobody to give way to, and still no way on: another street, or a step back to swing round what's in front.
            if (v.Waited > 16 && v.Cause is Cause.Exit or Cause.Zones && !v.Crossing && v.Pass == null && v.Way.End - v.S < 12 && Every(v, 8, dt) && Divert(v)) continue;
            if (v.Waited > 7 && v.Cause is Cause.Thing or Cause.Passer or Cause.Queue or Cause.Squeeze && !v.Crossing && Every(v, 5, dt) && !walled && Stuck(v)) GiveWay(v);
            if (v.Waited > 9 && v.Cause is Cause.Passer or Cause.Thing && Every(v, 4, dt))
                foreach (var a in Strays)
                {
                    // A bus needs room to swing out, and hoots from further off.
                    var to = a.At - v.Front;
                    if (Vector2.Dot(to, v.Heading) is > -4 and < 18 && MathF.Abs(to.X * v.Heading.Y - to.Y * v.Heading.X) < v.Machine.Half + 2.5f) a.Shoo();
                }
            if (v.Waited > 100 && Hidden(v.Front))
            {
                Retire(v);
                Recalled++;
            }
        }
    }

    private static bool Every(Vehicle v, float seconds, float dt) => (int)(v.Waited / seconds) != (int)((v.Waited - dt) / seconds);

    // Stopped by something that isn't going anywhere itself.
    private static bool Stuck(Vehicle v) => v.Blocker is not { } o ? v.Cause != Cause.Passer || v.Waited > 20 : o.Dwell > 0 || Vector2.Dot(o.Heading, v.Heading) < 0;

    private static List<Vehicle>? Ring(Vehicle v)
    {
        var seen = new List<Vehicle>();
        for (var o = v; o != null && o.Waited > 3; o = o.Blocker ?? o.Hem)
        {
            int at = seen.IndexOf(o);
            if (at >= 0) return seen.GetRange(at, seen.Count - at);
            seen.Add(o);
        }
        return null;
    }

    // Hand back a pass, or step back. Whoever stands right behind steps back too, and so on down the queue.
    private bool GiveWay(Vehicle v) => GiveWay(v, 0);

    private bool GiveWay(Vehicle v, int depth)
    {
        if (depth == 0 && v.Pass != null && v.Waive(4))
        {
            Yielded++;
            return true;
        }
        if (v.Backing > 0 || v.Crossing) return false;
        float back = Math.Max(v.Machine.Bike ? 1.3f : 2.2f, v.Short);
        var box = v.Box with { Middle = v.Box.Middle - v.Box.Along * (back / 2 + .1f), Long = v.Box.Long + back / 2 + .1f };
        foreach (var o in Near(box.Middle, box.Reach + 5).ToArray())
            if (o != v && box.Into(o.Box) > 0 && v.Box.Into(o.Box) < box.Into(o.Box) - .01f
                && (depth > 7 || Vector2.Dot(o.Heading, v.Heading) < .5f || o.Speed > .5f || !(o.Backing > 0 || GiveWay(o, depth + 1)))) return false;
        v.Reverse(back);
        Backed++;
        return true;
    }

    // By another street, one it can turn into from where it stands.
    private bool Divert(Vehicle v, float? from = null)
    {
        var next = v.Next;
        var others = v.Way.To.Turns(v.Way).Where(t => t.To != next && t.Open(v.Machine) && Crowd(t.To) < .5f && (from is not { } at || t.Fit(v.Machine, at)[0].Cost < .3f)).ToList();
        if (others.Count == 0) return false;
        var turn = others[_chance.Next(others.Count)];
        var goal = v.Route[^1];
        var rest = Map.Route(v.Machine, turn.To, goal, w => 1 + Crowd(w));
        if (rest.Count == 0 && turn.To != goal) return false;
        v.Route = [v.Way, .. rest.Count == 0 ? [turn.To] : rest];
        v.Leg = 0;
        v.Request = null;
        v.Aim();
        Rerouted++;
        return true;
    }
}
