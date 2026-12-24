using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>The right to cross a junction: the squares of its floor held for one vehicle, or for people on foot.</summary>
internal sealed class Pass(Zones zones)
{
    internal readonly Zones Zones = zones;
    internal Vehicle? Holder;
    internal Turn Turn = null!;
    internal Track Track = null!;
    /// <summary>Offsets it goes in and comes out at.</summary>
    internal float In, Out;
    /// <summary>Seconds since it was given.</summary>
    internal float Age;
    /// <summary>Those in front from the same street with some of the same squares. They are followed square by square.</summary>
    internal readonly List<Pass> Behind = [];

    /// <summary>How far the front axle may go, counted from the line, before the ones in front have cleared more, and who that is.</summary>
    internal (float S, Vehicle? By) Clear()
    {
        (float, Vehicle?) best = (1e9f, null);
        Behind.RemoveAll(p => p.Zones.Empty);
        foreach (var pass in Behind)
        {
            int step = Zones.Until(pass.Zones);
            if (step == int.MaxValue) continue;
            float s = step * Track.Step - Holder!.Nose - .5f;
            if (s < best.Item1) best = (s, pass.Holder);
        }
        return best;
    }
}

/// <summary>A junction, or a bend between two streets. Whoever crosses it first reserves every square of the floor
/// their wheels and corners will pass over, so nobody ever waits for another in the middle of it.</summary>
internal sealed class Crossroad(int index, Vector2 middle)
{
    internal readonly int Index = index;
    internal readonly Vector2 Middle = middle;
    internal readonly List<Way> In = [], Out = [];
    internal readonly List<Pass> Passes = [];
    /// <summary>Those at the line whose move it could be, each with the pass it asks for.</summary>
    internal readonly List<Vehicle> Asking = [];
    /// <summary>Where people cross the streets that meet here.</summary>
    internal readonly List<Crossing> Crossings = [];
    /// <summary>Those at a kerb here who want to cross.</summary>
    internal readonly List<Stroller> Waiting = [];
    private readonly Dictionary<Way, Turn[]> _turns = [];
    internal Officer? Officer { get; private set; }
    /// <summary>The radius of the painted drum the policeman stands on.</summary>
    internal float Island => Officer != null ? .75f : 0;
    internal Floor Floor { get; private set; } = null!;
    /// <summary>One way of each street that meets here, running outward where there is one.</summary>
    internal IEnumerable<Way> Arms => Out.Concat(In.Where(w => w.Back == null));
    /// <summary>Only a corner in one street, with nobody to give way to.</summary>
    internal bool Bend => Arms.Count() == 2;
    internal Turn[] Turns(Way from) => _turns[from];
    internal Turn To(Way from, Way to) => Array.Find(_turns[from], t => t.To == to)!;

    private Vector2 Outward(Way arm) => arm.From == this ? arm.Along : -arm.Along;

    /// <summary>Set the lines the streets end at, far enough back for their corners, and list the turns.</summary>
    internal void Lay(bool police)
    {
        var arms = Arms.ToList();
        bool bend = arms.Count <= 2;
        float reach = 0;
        foreach (var arm in arms)
        {
            float back = 0;
            foreach (var other in arms)
            {
                if (other == arm) continue;
                float cos = Vector2.Dot(Outward(arm), Outward(other)), sin = MathF.Sqrt(Math.Max(1e-4f, 1 - cos * cos));
                if (cos < -.9f) continue;
                // Clear of the corner, and room to swing the longest that comes round it to the left.
                float corner = (other.Half + arm.Half * cos) / sin, steer = Math.Min(arm.Half, other.Half) > 4.7f ? 9.8f : 5.9f;
                back = Math.Max(back, Math.Max(corner + (bend ? 4 : 3), Math.Min(20, steer * (1 + cos) / sin + (steer > 6 ? 2.9f : 1.9f))));
            }
            // Behind the zebra, which the wide streets have ten metres from the corner.
            back = Math.Clamp(back, bend ? 6 : arm.Half > 4 ? 12.4f : 8.5f, 26);
            if (arm.From == this) arm.Start = back;
            else arm.End = arm.Length - back;
            if (arm.Back is { } other_)
            {
                if (arm.From == this) other_.End = other_.Length - back;
                else other_.Start = back;
            }
            reach = Math.Max(reach, back);
        }
        if (police) Officer = new Officer(this);
        Floor = new Floor(Middle, reach + 13);
        foreach (var arm in arms) if (Crossing.Over(this, arm) is { } over) Crossings.Add(over);
        foreach (var way in In) _turns[way] = [.. Out.Where(o => o != way.Back).Select(o => new Turn(way, o))];
    }

    /// <summary>How far outside the carriageway a point is, by the streets' own edges.</summary>
    internal float Outside(Vector2 p, Way? besides = null)
    {
        float least = 1e9f;
        foreach (var way in Out) if (way != besides) least = Math.Min(least, Beyond(way, p));
        foreach (var way in In) if (way.Back == null && way != besides) least = Math.Min(least, Beyond(way, p));
        return least;
    }

    private static float Beyond(Way way, Vector2 p)
    {
        var (s, left) = way.Local(p);
        // The paving runs on a little past the corner, as it is laid.
        float end = way.Half * .72f;
        return Math.Max(0, Math.Max(MathF.Abs(left) - way.Half, Math.Max(-end - s, s - way.Length - end)));
    }

    /// <summary>The squares a vehicle covers from the line it waits at to where its tail is out of the junction.</summary>
    internal Zones Sweep(Machine m, Way from, float left, Track track, Way to, float outLeft)
    {
        var rear = from.At(from.End - m.Nose - m.Wheelbase, left);
        int step = 0;
        float last = track.Length + m.Wheelbase + m.Tail;
        for (float s = -m.Nose; s <= last; s += Track.Step, step++)
        {
            var front = s < 0 ? from.At(from.End + s, left) : s <= track.Length ? track.At(s) : to.At(to.Start + s - track.Length, outLeft);
            rear = front + Vector2.Normalize(rear - front) * m.Wheelbase;
            Floor.Stamp(Footprint.Of(m, front, rear), .33f, step);
        }
        return Floor.Take();
    }

    /// <summary>Whether somebody else has part of these squares. Those from the same street who are in front don't count: they are followed.</summary>
    internal bool Taken(Pass mine, Vehicle asker, out Vehicle? by)
    {
        by = null;
        mine.Behind.Clear();
        foreach (var pass in Passes)
        {
            if (pass.Holder == asker || !pass.Zones.Meets(mine.Zones)) continue;
            by = pass.Holder;
            if (pass.Holder is not { } other || pass.Turn.From != asker.Way) return true;
            // Its tail in front of my nose. Beside each other, one of us waits.
            if (other.Way == asker.Way && asker.Way.Local(other.Rear).S - other.Machine.Tail < asker.S + asker.Nose - .3f) return true;
            mine.Behind.Add(pass);
        }
        return false;
    }

    internal void Step(float dt, bool duty)
    {
        for (int i = Passes.Count - 1; i >= 0; i--)
        {
            Passes[i].Age += dt;
            if (Passes[i].Zones.Empty) Passes.RemoveAt(i);
        }
        Asking.RemoveAll(v => v.Way.To != this || v.Request == null || v.Crossing || !v.Active);
        Officer?.Step(dt, duty);
    }
}
