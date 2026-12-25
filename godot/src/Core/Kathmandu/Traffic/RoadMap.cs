using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>What a street is for. Main roads take everything, two files a side. Streets have one file a side and
/// no buses or lorries where they are narrow. Lanes are left to motorbikes, bicycles, rickshaws and people.</summary>
internal enum RoadUse { Main, Street, Lane }

/// <summary>A straight piece of street as it is laid out. One-way ones run from A to B.</summary>
internal readonly record struct Link(Vector2 A, Vector2 B, float Width, RoadUse Use, bool OneWay = false);

/// <summary>One direction of a street. Stations run along it from the junction behind to the one ahead, and
/// offsets to the left of its middle line, so whoever keeps left keeps a positive one.</summary>
internal sealed class Way(int index, Link link, Vector2 from, Vector2 to)
{
    internal readonly int Index = index;
    internal readonly RoadUse Use = link.Use;
    internal readonly Vector2 Origin = from, Along = Vector2.Normalize(to - from);
    internal readonly float Length = Vector2.Distance(from, to), Half = link.Width / 2;
    internal Vector2 Left => new(Along.Y, -Along.X);
    internal Crossroad From = null!, To = null!;
    /// <summary>The other direction, or null on a one-way street.</summary>
    internal Way? Back;
    /// <summary>Between these the vehicle is on the street, outside them in a junction.</summary>
    internal float Start, End;
    /// <summary>How busy the neighbourhood is, 1 for an ordinary street.</summary>
    internal float Pull = 1;
    internal readonly List<Vehicle> Riders = [];
    internal readonly List<Fixture> Fixtures = [];
    internal readonly List<float> Stops = [];

    /// <summary>Room for two cars abreast on this side.</summary>
    internal bool Double => Half >= 5.9f;
    /// <summary>Usual speed, m/s: 36, 27 and 17 km/h.</summary>
    internal float Limit => Use switch { RoadUse.Main => 10, RoadUse.Street => Half > 3.6f ? 7.8f : 6.6f, _ => 4.6f };
    /// <summary>The lowest and highest offset a vehicle may keep to without leaving its own side. One-way streets are all one side.</summary>
    internal float Low(Machine m) => Back == null ? -Half + m.Half + .3f : m.Half + (m.Bike ? .15f : .2f);
    internal float High(Machine m) => Half - m.Half - .15f;

    internal Vector2 At(float s, float left) => Origin + Along * s + Left * left;
    internal (float S, float Left) Local(Vector2 p) => (Vector2.Dot(p - Origin, Along), Vector2.Dot(p - Origin, Left));

    /// <summary>Leave something standing in it, for those who come the other way as well.</summary>
    internal void Block(Fixture thing)
    {
        Fixtures.Add(thing);
        Back?.Fixtures.Add(thing with { From = Length - thing.To, To = Length - thing.From, Right = -thing.Left, Left = -thing.Right });
    }

    internal Footprint Box(Fixture f) => new(At((f.From + f.To) / 2, (f.Right + f.Left) / 2), Along, (f.To - f.From) / 2, (f.Left - f.Right) / 2);

    /// <summary>The offset a driver settles at: the file by the middle, or the one by the kerb.</summary>
    internal float File(Machine m, float side)
    {
        float low = Low(m), high = High(m);
        if (m.Bike)
        {
            float from = Math.Min(high, Double ? 2.1f : Back == null ? 0 : 1.2f);
            return Math.Max(low, from + (high - from) * MathF.Sqrt(side));
        }
        if (Back == null) return Math.Clamp(side < .5f ? -.35f : .35f, low, high);
        if (Double) return side < .5f ? Math.Max(low, 1.5f) : Math.Min(high, Half - 1.62f);
        return Math.Clamp(m.Half + .55f, low, high);
    }
}

/// <summary>A way through a junction, from one street into another.</summary>
internal sealed class Turn(Way from, Way to)
{
    internal readonly Way From = from, To = to;
    /// <summary>Radians to the left.</summary>
    internal readonly float Angle = -Track.Angle(from.Along, to.Along);
    internal bool Left => Angle > .42f;
    internal bool Right => Angle < -.42f;
    private readonly Dictionary<(Machine, int), Swing[]> _fits = [];

    private const float Grid = .3f;

    /// <summary>One way to drive it: the offset to come out at, how wide a curve to take, and how badly that goes. 0 is
    /// clean, .5 and up is over a kerb, across the oncoming side or tighter than it can steer.</summary>
    internal readonly record struct Swing(float Out, float Radius, float Cost);

    /// <summary>The ways to drive it from an offset, the most natural first. There is always one, if a bad one.</summary>
    internal Swing[] Fit(Machine m, float left)
    {
        int cell = (int)MathF.Round(left / Grid);
        if (_fits.TryGetValue((m, cell), out var known)) return known;
        float low = To.Low(m), high = To.High(m), from = cell * Grid, span = Math.Max(.01f, From.High(m) - From.Low(m));
        // Whoever goes in side by side comes out side by side.
        float fair = low + Math.Clamp((from - From.Low(m)) / span, 0, 1) * (high - low);
        var all = new List<Swing>();
        for (int i = 0; i <= 8 && (i < 5 || all.TrueForAll(o => o.Cost > .5f)); i++)
        {
            float to = fair + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * Math.Max(.4f, (high - low) / 5);
            if (to >= low - .01f && to <= high + .01f) all.Add(Best(m, from, to));
        }
        all.Sort((a, b) => (a.Cost + .02f * MathF.Abs(a.Out - fair)).CompareTo(b.Cost + .02f * MathF.Abs(b.Out - fair)));
        return _fits[(m, cell)] = [.. all.Where((o, i) => i == 0 || o.Cost < .5f)];
    }

    // A wide curve first, then a tighter one that keeps off the corner.
    private Swing Best(Machine m, float from, float to)
    {
        var best = new Swing(to, 1e3f, 1e9f);
        for (int k = 0; k < (MathF.Abs(Angle) < .35f ? 1 : 4) && best.Cost > .1f; k++)
        {
            float radius = k == 0 ? 1e3f : m.Radius * (k == 1 ? 2.2f : k == 2 ? 1.5f : 1.03f), cost = Badness(m, from, to, radius);
            if (cost < best.Cost) best = new(to, radius, cost);
        }
        return best;
    }

    /// <summary>The best offset to go in at near one asked for.</summary>
    internal float Entry(Machine m, float wish)
    {
        float low = From.Low(m), high = From.High(m), best = wish, least = 1e9f;
        if (Fit(m, wish)[0].Cost < .12f) return wish;
        for (int i = 0; i <= 8; i++)
        {
            float at = low + (high - low) * i / 8, cost = Fit(m, at)[0].Cost + .03f * MathF.Abs(at - wish);
            if (cost < least) (best, least) = (at, cost);
        }
        return best;
    }

    private readonly Dictionary<Machine, bool> _allowed = [];

    /// <summary>Whether a vehicle of this kind can make the turn at all.</summary>
    internal bool Open(Machine m)
    {
        if (_allowed.TryGetValue(m, out bool known)) return known;
        bool fits = false;
        if (!(m.Rank > Rank.Bike && To.Use == RoadUse.Lane) && To.Half * 2 >= m.Needs && MathF.Abs(Angle) < 2.6f)
            for (int i = 0; i < 9 && !fits; i++)
                fits = Best(m, float.Lerp(From.Low(m), From.High(m), i % 3 / 2f), float.Lerp(To.Low(m), To.High(m), (i + i / 3) % 3 / 2f)).Cost < .5f;
        return _allowed[m] = fits;
    }

    internal Track Line(Machine m, float left, float outLeft, float radius) => Track.Between(From.At(From.End, left), From.Along, To.At(To.Start, outLeft), To.Along,
        From.To.Middle, From.To.Island > 0 ? From.To.Island + m.Half + .3f : 0, radius);

    private float Badness(Machine m, float left, float outLeft, float radius)
    {
        var track = Line(m, left, outLeft, radius);
        float kerb = 0, over = 0;
        var rear = From.At(From.End - m.Wheelbase, left);
        float track_ = m.Half - (m.Bike ? .1f : .16f);
        Span<Vector2> corners = stackalloc Vector2[8];
        for (float s = 0; s <= track.Length + m.Wheelbase + m.Tail; s += .7f)
        {
            var front = s <= track.Length ? track.At(s) : To.At(To.Start + s - track.Length, outLeft);
            rear = front + Vector2.Normalize(rear - front) * m.Wheelbase;
            var along = Vector2.Normalize(front - rear);
            var side = new Vector2(along.Y, -along.X) * track_;
            // All four wheels on the carriageway, but for the inner one behind, which may clip the corner.
            kerb = Math.Max(kerb, Math.Max(Math.Max(From.To.Outside(front + side), From.To.Outside(front - side)),
                Math.Max(From.To.Outside(rear + side), From.To.Outside(rear - side))));
            // The body clear of whoever waits on the other side of either street.
            Footprint.Of(m, front, rear).Outline(corners);
            foreach (var corner in corners)
                foreach (var way in new[] { From, To })
                    if (way.Back != null && way.Local(corner) is var (at, d) && at > (way == To ? way.Start : 0) && at < (way == To ? way.Length : way.End - 1.5f))
                        over = Math.Max(over, -d);
        }
        return Math.Max(0, m.Radius - track.Radius) * .8f + kerb * .5f + Math.Max(0, kerb - .36f) * 6 + over * .5f + Math.Max(0, over - .15f) * 4;
    }
}

/// <summary>The streets as a graph: junctions, the ways between them and the turns from one to another.</summary>
internal sealed class RoadMap
{
    internal readonly List<Way> Ways = [];
    internal readonly List<Crossroad> Crossroads = [];

    internal RoadMap(IEnumerable<Link> links, IEnumerable<Vector2> chowks)
    {
        var police = chowks.ToList();
        Crossroad Node(Vector2 at)
        {
            var node = Crossroads.Find(c => Vector2.DistanceSquared(c.Middle, at) < 1);
            if (node == null) Crossroads.Add(node = new Crossroad(Crossroads.Count, at));
            return node;
        }
        foreach (var link in Cut([.. links]))
        {
            Crossroad a = Node(link.A), b = Node(link.B);
            var there = new Way(Ways.Count, link, a.Middle, b.Middle) { From = a, To = b };
            Ways.Add(there);
            a.Out.Add(there);
            b.In.Add(there);
            if (link.OneWay) continue;
            var back = new Way(Ways.Count, link, b.Middle, a.Middle) { From = b, To = a, Back = there };
            there.Back = back;
            Ways.Add(back);
            b.Out.Add(back);
            a.In.Add(back);
        }
        foreach (var node in Crossroads) node.Lay(police.Exists(p => Vector2.DistanceSquared(p, node.Middle) < 1));
        foreach (var way in Ways)
        {
            // Bus stops along the main roads, well clear of the corners.
            if (way.Use != RoadUse.Main && !(way.Use == RoadUse.Street && way.Half >= 5)) continue;
            float room = way.End - way.Start - 70;
            int stops = (int)MathF.Ceiling(room / 210);
            for (int i = 0; i < stops; i++) way.Stops.Add(way.Start + 32 + room * (i + .35f) / stops);
        }
    }

    // Two streets that cross without a corner in the plan get their junction.
    private static List<Link> Cut(List<Link> links)
    {
        for (int i = 0; i < links.Count; i++)
            for (int j = i + 1; j < links.Count; j++)
            {
                Link a = links[i], b = links[j];
                Vector2 r = a.B - a.A, s = b.B - b.A, d = b.A - a.A;
                float cross = r.X * s.Y - r.Y * s.X;
                if (MathF.Abs(cross) < 1e-3f) continue;
                float t = (d.X * s.Y - d.Y * s.X) / cross, u = (d.X * r.Y - d.Y * r.X) / cross;
                if (t <= .001f || t >= .999f || u <= .001f || u >= .999f) continue;
                var p = a.A + r * t;
                links[i] = a with { B = p };
                links[j] = b with { B = p };
                links.Add(a with { A = p });
                links.Add(b with { A = p });
            }
        return links;
    }

    internal bool Allowed(Way way, Machine m) => !(way.Use == RoadUse.Lane && !m.Slight) && way.Half * 2 >= m.Needs;

    private readonly Dictionary<Machine, HashSet<Way>> _round = [];

    /// <summary>The ways one of this kind can get to from anywhere and away from again. Into some streets a bus gets
    /// round the corner, but not out at the other end.</summary>
    internal HashSet<Way> Round(Machine m)
    {
        if (_round.TryGetValue(m, out var round)) return round;
        round = [];
        var on = Ways.ToDictionary(w => w, w => Allowed(w, m) ? w.To.Turns(w).Where(t => t.Open(m)).Select(t => t.To).ToList() : []);
        var from = on.SelectMany(w => w.Value.Select(to => (To: to, From: w.Key))).ToLookup(e => e.To, e => e.From);
        HashSet<Way> Spread(Way start, Func<Way, IEnumerable<Way>> next)
        {
            var seen = new HashSet<Way> { start };
            var todo = new Queue<Way>([start]);
            while (todo.TryDequeue(out var way))
                foreach (var one in next(way))
                    if (seen.Add(one)) todo.Enqueue(one);
            return seen;
        }
        var left = Ways.Where(w => Allowed(w, m)).ToHashSet();
        while (left.Count > round.Count)
        {
            var start = left.First();
            var both = Spread(start, w => on[w]);
            both.IntersectWith(Spread(start, w => from[w]));
            left.ExceptWith(both);
            if (both.Count > round.Count) round = both;
        }
        return _round[m] = round;
    }

    /// <summary>The ways to take from the end of one to another, quickest first by the clock and by what is standing
    /// in them. Empty: there is no way there.</summary>
    internal List<Way> Route(Machine m, Way from, Way to, Func<Way, float> slow)
    {
        var cost = new float[Ways.Count];
        var last = new Way?[Ways.Count];
        Array.Fill(cost, float.MaxValue);
        var queue = new PriorityQueue<Way, float>();
        cost[from.Index] = 0;
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out var way, out float so))
        {
            if (so > cost[way.Index]) continue;
            if (way == to && so > 0) break;
            foreach (var turn in way.To.Turns(way))
            {
                if (!turn.Open(m)) continue;
                var next = turn.To;
                // A right turn crosses the others, a street narrower than one's own is for those who live there.
                float more = next.Length / next.Limit * slow(next) + (turn.Right ? 7 : turn.Left ? 1 : 2) + (next.Use > way.Use ? 9 : 0);
                if (so + more >= cost[next.Index]) continue;
                cost[next.Index] = so + more;
                last[next.Index] = way;
                queue.Enqueue(next, so + more);
            }
        }
        var route = new List<Way>();
        if (cost[to.Index] == float.MaxValue || to == from) return route;
        for (var way = to; way != null && way != from; way = last[way.Index]) route.Add(way);
        route.Add(from);
        route.Reverse();
        return route;
    }
}
