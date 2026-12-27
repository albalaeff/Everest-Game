using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>All the traffic of the city, without a picture of it: who drives where, junction by junction. The game
/// draws what this decides, and the tests run it for hours without the game.</summary>
internal sealed partial class CityTraffic
{
    internal const float Tick = 1f / 60;
    /// <summary>Nothing is put on the streets or taken off them nearer to the player than this.</summary>
    internal const float Unseen = 430;

    internal readonly RoadMap Map;
    internal readonly List<Vehicle> Vehicles = [];
    /// <summary>People, animals and the player's car, as they are this tick.</summary>
    internal readonly List<Passer> Passers = [];
    internal readonly List<Honk> Honks = [];
    /// <summary>Those on foot who are crossing a street, or about to.</summary>
    internal readonly List<Stroller> Strollers = [];
    internal readonly List<Stray> Strays = [];
    internal float Clock { get; private set; }
    /// <summary>How fast everybody drives today, 1 when it is dry.</summary>
    internal float Weather { get; private set; } = 1;
    internal Vector2 Viewer { get; private set; }
    private readonly Random _chance;
    private readonly CityDay _day;
    private readonly List<Way> _places;
    private readonly Way[] _hubs;
    private int _tick;

    internal CityTraffic(RoadMap map, CityDay day, int fleet, Func<Vector2, float> busy, IEnumerable<Vector2> hubs, int seed = 2026)
    {
        Map = map;
        _day = day;
        _chance = new Random(seed);
        foreach (var way in map.Ways) way.Pull = busy(way.At(way.Length / 2, 0));
        _places = [.. map.Ways.Where(w => w.End - w.Start > 45)];
        _hubs = [.. hubs.SelectMany(h => _places.Where(w => w.Stops.Count > 0).OrderBy(w => Vector2.Distance(w.At(w.Length / 2, 0), h)).Take(2))];
        _cells = new List<Vehicle>[Across * Down];
        _solid = new List<Footprint>[Across * Down];
        for (int i = 0; i < _cells.Length; i++) (_cells[i], _solid[i]) = ([], []);
        foreach (var way in map.Ways)
            foreach (var f in way.Fixtures)
                if (way.Back is not { } back || f.Left + f.Right > 0) _solid[Cell(way.Box(f).Middle)].Add(way.Box(f));
        // One of each kind in turn as often as its share comes round, so that any number of them is the same mix.
        var due = new float[Machine.All.Length];
        for (int i = 0; i < fleet; i++)
        {
            for (int k = 0; k < due.Length; k++) due[k] += Machine.All[k].Share;
            int most = Array.IndexOf(due, due.Max());
            due[most] -= 1000;
            Vehicles.Add(new Vehicle(i, Machine.All[most], new Driver(Machine.All[most], _chance)));
        }
        Viewer = new(1e5f);
    }

    /// <summary>Put as many on the road as belong there at this hour.</summary>
    internal void Fill()
    {
        while (Vehicles.Count(v => v.Active) < Wanted && Join()) { }
    }

    // Where everyone is, in squares, to find who is near.
    private const float Square = 12, West = -900, North = -700;
    private const int Across = 150, Down = 117;
    private readonly List<Vehicle>[] _cells;
    private readonly List<Footprint>[] _solid;
    private readonly List<Vehicle> _near = [];

    private static int Cell(Vector2 p) => Math.Clamp((int)((p.X - West) / Square), 0, Across - 1) + Across * Math.Clamp((int)((p.Y - North) / Square), 0, Down - 1);

    private void Sort()
    {
        foreach (var cell in _cells) cell.Clear();
        foreach (var v in Vehicles) if (v.Active) _cells[Cell(v.Box.Middle)].Add(v);
    }

    internal List<Vehicle> Near(Vector2 middle, float radius)
    {
        _near.Clear();
        int a = Cell(middle - new Vector2(radius)), b = Cell(middle + new Vector2(radius));
        for (int y = a / Across; y <= b / Across; y++)
            for (int x = a % Across; x <= b % Across; x++)
                foreach (var v in _cells[y * Across + x])
                    if (Vector2.DistanceSquared(v.Box.Middle, middle) < (radius + 5) * (radius + 5)) _near.Add(v);
        return _near;
    }

    /// <summary>What a vehicle would drive into on this ground, if it isn't already coming away from it.</summary>
    internal (Vehicle? Vehicle, Passer? Passer)? Touching(Vehicle me, Footprint box)
    {
        float reach = box.Reach;
        int a = Cell(box.Middle - new Vector2(reach + 4.8f)), b = Cell(box.Middle + new Vector2(reach + 4.8f));
        for (int y = a / Across; y <= b / Across; y++)
            for (int x = a % Across; x <= b % Across; x++)
            {
                foreach (var v in _cells[y * Across + x])
                    if (v != me && v.Active && Hits(me.Box, box, v.Box)) return (v, null);
                foreach (var thing in _solid[y * Across + x])
                    if (Hits(me.Box, box, thing)) return (null, null);
            }
        foreach (var p in Passers)
            if (p.Kind != PasserKind.Door && Hits(me.Box, box, p.Box)) return (null, p);
        return null;
    }

    private static bool Hits(Footprint was, Footprint box, Footprint other)
    {
        float reach = box.Reach + other.Reach;
        if (Vector2.DistanceSquared(box.Middle, other.Middle) > reach * reach) return false;
        float into = box.Into(other);
        return into > -.03f && into > was.Into(other) + 1e-4f;
    }

    /// <summary>One tick of the city. The caller has listed the passers.</summary>
    internal void Step(Vector2 viewer)
    {
        Viewer = viewer;
        Clock += Tick;
        _tick++;
        Weather = 1 - .22f * _day.Rain;
        Honks.Clear();
        Sort();
        bool duty = _day.Minute is >= 330 and < 1270;
        foreach (var node in Map.Crossroads)
        {
            // He comes and goes where nobody sees him do it.
            bool stays = node.Officer != null && Vector2.Distance(viewer, node.Middle) < Unseen && node.Officer.Since > 0;
            if (node.Officer != null) node.Officer.Guest = Guest(node);
            node.Step(Tick, stays ? node.Officer!.OnDuty : duty);
        }
        Afoot();
        foreach (var v in Vehicles)
        {
            if (!v.Active) continue;
            // Far from anyone's eyes a driver looks up less often.
            float away = Vector2.DistanceSquared(v.Front, viewer);
            int every = away < 100 * 100 ? 3 : away < 230 * 230 ? 6 : 12;
            if ((_tick + v.Index) % every == 0) v.Think(this, every * Tick);
        }
        foreach (var v in Vehicles)
        {
            if (!v.Active) continue;
            v.Move(this, Tick);
            v.Free();
        }
        if (_tick % 30 == 0) Watch(.5f);
        if (_tick % 12 == 0) Populate();
    }

    // The player's car on its way to a junction, as the policeman there sees it.
    private (Way, float, float)? Guest(Crossroad node)
    {
        foreach (var p in Passers)
        {
            if (p.Kind != PasserKind.Car || Vector2.DistanceSquared(p.Box.Middle, node.Middle) > 60 * 60) continue;
            foreach (var way in node.In)
            {
                var (s, left) = way.Local(p.Box.Middle);
                float line = way.End - s - p.Box.Long;
                if (line is > -1 and < 40 && Vector2.Dot(p.Box.Along, way.Along) > .75f && left < way.Half && left > (way.Back == null ? -way.Half : -.5f))
                    return (way, line, Math.Max(0, Vector2.Dot(p.Going, way.Along)));
            }
        }
        return null;
    }

    // Those who cross and the animals. Drivers see them as they see everybody else on the road.
    private void Afoot()
    {
        foreach (var node in Map.Crossroads) node.Waiting.Clear();
        for (int i = Strollers.Count - 1; i >= 0; i--)
        {
            var p = Strollers[i];
            p.Step(this, Tick);
            if (p.Done) Strollers.RemoveAt(i);
            else if (p.Wants != null) p.Over.Node.Waiting.Add(p);
            Passers.Add(new(PasserKind.Person, new(p.At, p.Heading, .24f, .3f), p.Going));
        }
        foreach (var a in Strays)
        {
            bool near = Vector2.DistanceSquared(a.At, Viewer) < 130 * 130;
            if (near) a.Step(this, Tick);
            else if (_tick % 6 == 0) a.Step(this, Tick * 6);
            Passers.Add(new(a.Cow ? PasserKind.Cow : PasserKind.Dog, a.Box, a.Heading * a.Speed, a.Gait != Gait.Walk));
        }
    }

    /// <summary>Put the street's animals where they live, on streets that are open to them.</summary>
    internal void Settle(int cows, int dogs, Func<Way, float> weight)
    {
        for (int i = 0; i < cows + dogs; i++)
        {
            bool cow = i < cows;
            // One way of each street, and room to get round a cow.
            float Weight(Way w) => w.Back is { } back && back.Index < w.Index || w.End - w.Start < 60 || cow && w.Half < 5.9f ? 0
                : weight(w) * (w.End - w.Start) / (1 + 6 * Strays.Count(a => a.Home == w));
            float at = _chance.NextSingle() * _places.Sum(Weight);
            foreach (var way in _places)
            {
                if ((at -= Weight(way)) >= 0) continue;
                float s = way.Start + 18 + (way.End - way.Start - 46) * _chance.NextSingle();
                if (way.Fixtures.Exists(f => s > f.From - 4 && s < f.To + 4)) break;
                Strays.Add(new Stray(cow, way, s, new Random(_chance.Next())));
                break;
            }
        }
        // Every third cow has a calf, and most dogs somebody to lie beside. One of them has pups.
        var kin = new Random(cows * 100 + dogs);
        foreach (var a in Strays.ToList())
        {
            if (a.Cow ? a.Home.Half < 5.9f || kin.Next(3) > 0 : kin.Next(5) > 2) continue;
            var other = new Stray(a, a.Cow ? .58f : 1, new Random(kin.Next()));
            float s = other.Home.Local(other.At).S;
            if (!other.Home.Fixtures.Exists(f => s > f.From - 2 && s < f.To + 2)) Strays.Add(other);
        }
        if (Strays.Find(a => !a.Cow && !Strays.Exists(o => o.Kin == a)) is { } mother)
            for (int i = 0; i < 3; i++) Strays.Add(new Stray(mother, .52f, new Random(kin.Next())));
    }

    /// <summary>What stands for good within so many metres of a place.</summary>
    internal IEnumerable<Footprint> Solids(Vector2 at, float radius)
    {
        int a = Cell(at - new Vector2(radius + 3)), b = Cell(at + new Vector2(radius + 3));
        for (int y = a / Across; y <= b / Across; y++)
            for (int x = a % Across; x <= b % Across; x++)
                foreach (var thing in _solid[y * Across + x])
                    if (Vector2.Distance(thing.Middle, at) < radius + thing.Reach) yield return thing;
    }

    /// <summary>Whether something of an animal's height gets straight from one place to the other, for all that stands about
    /// beside the road. Without a picture of the city there is nothing.</summary>
    internal Func<Vector2, Vector2, bool>? Open { get; set; }

    /// <summary>A driver at the line wants to go. Given a pass, or told what stands in the way of it.</summary>
    internal Cause Ask(Vehicle v, Turn turn, float line)
    {
        var node = v.Way.To;
        var m = v.Machine;
        node.Asking.Remove(v);
        // Where it will be by then, however far over it would like to be.
        float shift = Math.Max(0, v.Way.End - v.S) * v.Sharp * .6f;
        float at = Math.Clamp(v.Left + Math.Clamp(v.Line - v.Left, -shift, shift), v.Boxed ? -m.Half - .5f : v.Way.Low(m) - .3f, v.Way.High(m));
        if (v.Request == null || v.Request.Turn != turn || MathF.Abs(v.Request.In - at) > .1f || v.Other)
        {
            var swings = turn.Fit(m, at);
            // From here it would cut the corner over the pavement. Then it takes another street.
            if (swings[0].Cost > .6f && Divert(v, at)) return Cause.Turn;
            v.Variant = v.Other ? v.Variant + 1 : 0;
            v.Other = false;
            var (to, radius, _) = swings[v.Variant % swings.Length];
            var track = turn.Line(m, at, to, radius);
            v.Request = new Pass(node.Sweep(m, v.Way, at, track, turn.To, to)) { Holder = v, Turn = turn, Track = track, In = at, Out = to };
        }
        var pass = v.Request;
        // The policeman decides. A left turn slips by when the road is clear and his palm is not up to it.
        v.Held = node.Officer is { } officer && !officer.Lets(turn);
        v.Requested = Clock;
        v.Holder = null;
        if (v.Held)
        {
            // He looks whether they could go before he calls them.
            var stop = Blocked(node, pass, v);
            v.Able = line < 4 && stop == Cause.None && !node.Taken(pass, v, out _);
            v.Full = stop == Cause.Exit;
            v.Holder = null;
            node.Asking.Add(v);
            return Cause.Officer;
        }
        if (Blocked(node, pass, v) is not Cause.None and var cause) return cause;
        var way = v.Way;
        v.Claim = m.Rank switch { Rank.Bicycle => .1f, Rank.Bike => .9f, Rank.Car => 1.3f, Rank.Van => 1.9f, _ => 2.8f }
            + (way.Use == RoadUse.Main && !turn.Right && !turn.Left ? 1.4f : 0) + (turn.Right ? -.4f : turn.Left ? .3f : 0)
            + v.Waited * (.25f + .35f * v.Driver.Nerve) + .5f * v.Driver.Nerve - Math.Max(0, line) / Math.Max(2, v.Speed) * .5f;
        // Slipping by to the left without a wave, it keeps out of the way of those who have one, or get one next.
        if (node.Officer is { OnDuty: true } police && !police.Waved.Contains(way))
        {
            v.Claim = Math.Min(v.Claim, .1f);
            foreach (var other in node.Asking)
                if (other.Way != way && other.Held && police.Favours(other.Way) && other.Request is { } theirs && theirs.Zones.Meets(pass.Zones))
                {
                    v.Holder = other;
                    node.Asking.Add(v);
                    return Cause.Turn;
                }
        }
        node.Asking.Add(v);
        if (node.Taken(pass, v, out v.Holder)) return Cause.Zones;
        // A look round first: somebody else may have come up at the same moment.
        if (v.Looked != way)
        {
            v.Looked = way;
            return Cause.Turn;
        }
        // Whoever has the better claim to the same squares goes first: the bigger, the bolder, the one who has waited
        // longer. In one street that is whoever comes first, but nobody is passed for minutes.
        foreach (var other in node.Asking)
            if (other != v && !other.Held && other.Request is { } theirs && Clock - other.Requested < .8f
                && (other.Way == way ? other.Waited > Math.Max(40, v.Waited + 20) : other.Claim > v.Claim) && theirs.Zones.Meets(pass.Zones))
            {
                v.Holder = other;
                return Cause.Turn;
            }
        foreach (var p in node.Waiting)
            if (p.Claim > v.Claim && p.Wants!.Meets(pass.Zones)) return Cause.Passer;
        node.Asking.Remove(v);
        v.Pass = pass;
        v.Request = null;
        node.Passes.Add(pass);
        return Cause.None;
    }

    // No room to come out there, or somebody's bumper in the way: next time, try beside it.
    private Cause Blocked(Crossroad node, Pass pass, Vehicle v)
    {
        v.Other = true;
        if (!Room(node, pass, v, out v.Holder)) return Cause.Exit;
        if (InTheWay(node, pass, v, out v.Holder)) return Cause.Zones;
        foreach (var passer in Passers)
        {
            if (Vector2.Distance(passer.Box.Middle, node.Middle) > node.Floor.Side * Floor.Cell / 2 + 6) continue;
            for (float t = 0; t < 1.7f; t += .4f)
                if (node.Floor.Under(pass.Zones, passer.Box with { Middle = passer.Box.Middle + passer.Going * t }, passer.Going == default ? .1f : .3f)) return Cause.Passer;
        }
        v.Other = false;
        return Cause.None;
    }

    // Whether somebody without a pass stands with a corner where this one means to go.
    private bool InTheWay(Crossroad node, Pass pass, Vehicle v, out Vehicle? by)
    {
        var way = v.Way;
        var start = Footprint.Of(v.Machine, way.At(way.End - v.Nose, pass.In), way.At(way.End - v.Nose - v.Machine.Wheelbase, pass.In));
        foreach (var o in Near(node.Middle, node.Floor.Side * Floor.Cell / 2))
            if (o != v && o.Pass == null && !o.Leaving && o.Speed < 1 && o.Way != pass.Turn.To && node.Floor.Under(pass.Zones, o.Box, 0, o.Way == way ? start : null))
            {
                by = o;
                return true;
            }
        by = null;
        return false;
    }

    // Nobody goes into a junction they can't get out of.
    private static bool Room(Crossroad node, Pass pass, Vehicle v, out Vehicle? by)
    {
        by = null;
        var to = pass.Turn.To;
        float half = v.Machine.Half + .12f, free = 60;
        foreach (var o in to.Riders)
        {
            if (o.Crossing || Math.Min(o.Left, o.Line) - o.Machine.Half > pass.Out + half || Math.Max(o.Left, o.Line) + o.Machine.Half < pass.Out - half) continue;
            float clear = o.S - o.Machine.Wheelbase - o.Machine.Tail - to.Start + o.Speed * 2.2f;
            if (clear < free) (free, by) = (clear, o);
        }
        // Nor against somebody who has come round what stands at the line there.
        if (to.Back != null)
            foreach (var o in to.Back.Riders)
                if (!o.Crossing && o.Left < o.Machine.Half - .1f && o.Machine.Half - o.Left > pass.Out - half && to.Length - o.S - o.Nose - to.Start is var clear && clear < free) (free, by) = (clear, o);
        foreach (var other in node.Passes)
            if (other.Holder is { } o && o != v && other.Turn.To == to && o.Way != to && MathF.Abs(other.Out - pass.Out) < half + o.Machine.Half)
                free -= o.Machine.Length + 1.3f;
        return free > v.Machine.Length + 1;
    }

    /// <summary>It has pulled up where it wanted to be.</summary>
    internal void Arrive(Vehicle v)
    {
        // Where nobody could get past, only for as long as it takes to let someone out.
        bool stop = v.Machine.Service && v.Next != null || !v.Machine.Slight && v.Way.Half < 5;
        v.Dwell = stop ? 5 + 7 * _chance.NextSingle() : 10 + 45 * _chance.NextSingle() * _chance.NextSingle() + (v.Machine.Service ? 6 : 0);
    }

    /// <summary>It sets off again: on along its line, or on another errand.</summary>
    internal void Depart(Vehicle v)
    {
        v.Waited = 0;
        if (v.Next == null) Errand(v);
    }

    private Way Somewhere(Machine m)
    {
        // Never where it couldn't get out again.
        var round = Map.Round(m);
        if (m.Service && _hubs.Length > 0 && _chance.NextSingle() < .75f && _hubs[_chance.Next(_hubs.Length)] is var hub && round.Contains(hub)) return hub;
        float Weight(Way w) => !round.Contains(w) || m.Service && w.Stops.Count == 0 ? 0 : (w.End - w.Start) * w.Pull * (w.Use == RoadUse.Main ? 1.5f : 1);
        float at = _chance.NextSingle() * _places.Sum(Weight);
        foreach (var way in _places)
            if ((at -= Weight(way)) < 0) return way;
        return _places[0];
    }

    // Somewhere to go, and the way there. The next street of the old route is kept if it is already claimed.
    internal bool Errand(Vehicle v)
    {
        for (int i = 0; i < 8; i++)
        {
            var to = Somewhere(v.Machine);
            if (to == v.Way) continue;
            float mood = .6f + .8f * _chance.NextSingle();
            var route = Map.Route(v.Machine, v.Way, to, w => 1 + mood * Crowd(w) + .5f * _chance.NextSingle());
            if (route.Count < 2) continue;
            v.Route = route;
            v.Leg = 0;
            v.Request = null;
            var stops = to.Stops;
            v.Goal = v.Machine.Service && stops.Count > 0 ? stops[^1] : to.Start + 25 + (to.End - to.Start - 60) * _chance.NextSingle();
            foreach (var f in to.Fixtures)
                if (v.Goal > f.From - 9 && v.Goal < f.To + 12) v.Goal = f.To + 12;
            if (v.Goal > to.End - 12) continue;
            v.Aim();
            return true;
        }
        return false;
    }

    /// <summary>How full a street is, 1 when it is a car park.</summary>
    internal static float Crowd(Way way)
    {
        float length = 0;
        foreach (var v in way.Riders) length += (v.Machine.Length + 2) * v.Machine.Width;
        return length / ((way.End - way.Start) * way.Half * .8f);
    }

    /// <summary>How many vehicles are out at this hour.</summary>
    internal int Wanted
    {
        get
        {
            float hour = (float)_day.LocalHour;
            ReadOnlySpan<(float Hour, float Share)> curve =
                [(0, .12f), (4, .1f), (5.5f, .34f), (7, .8f), (8.5f, 1), (11, .86f), (15, .86f), (17, 1), (19, .74f), (21, .4f), (23, .18f), (24, .12f)];
            float share = 0;
            for (int i = 1; i < curve.Length; i++)
                if (hour <= curve[i].Hour)
                {
                    share = curve[i - 1].Share + (curve[i].Share - curve[i - 1].Share) * (hour - curve[i - 1].Hour) / (curve[i].Hour - curve[i - 1].Hour);
                    break;
                }
            // On a strike day hardly anyone dares to take a vehicle out.
            return (int)(Vehicles.Count * share * (_day.Bandh ? .22f : 1) * (1 - .12f * _day.Rain));
        }
    }

    private bool Working(Machine m)
    {
        float hour = (float)_day.LocalHour;
        // Buses stop in the evening, lorries keep out of the rush.
        if (m.Service) return hour is > 5.3f and < 21.2f && !_day.Bandh;
        if (m.Name == "Freight") return !_day.Rush && !_day.Bandh;
        return m.Name != "Trishaw" || hour is > 6 and < 21;
    }

    private void Populate()
    {
        int out_ = Vehicles.Count(v => v.Active), wanted = Wanted;
        if (out_ < wanted) Join();
        else
            foreach (var v in Vehicles)
                if (v.Active && !v.Crossing && (out_ > wanted + 3 || !Working(v.Machine)) && Hidden(v.Front) && _chance.NextSingle() < .1f)
                {
                    Retire(v);
                    break;
                }
    }

    private bool Hidden(Vector2 p) => Vector2.DistanceSquared(p, Viewer) > Unseen * Unseen;

    internal void Retire(Vehicle v)
    {
        v.Drop();
        v.Way.Riders.Remove(v);
        v.Active = false;
        _cells[Cell(v.Box.Middle)].Remove(v);
    }

    // Put one more on a street nobody is looking at.
    private bool Join()
    {
        for (int i = 0; i < 40; i++)
        {
            var v = Vehicles[_chance.Next(Vehicles.Count)];
            if (v.Active || !Working(v.Machine)) continue;
            var way = Somewhere(v.Machine);
            float s = way.Start + 12 + (way.End - way.Start - 40) * _chance.NextSingle();
            float left = way.File(v.Machine, v.Driver.Side);
            if (!Hidden(way.At(s, left)) || Crowd(way) > .4f) continue;
            v.Put(way, s, left, 0);
            if (way.Riders.Exists(o => MathF.Abs(o.S - s) < 11 + o.Machine.Length && !o.Crossing) || way.Fixtures.Exists(f => s > f.From - 12 && s < f.To + 14) || Strays.Exists(a => Vector2.DistanceSquared(a.At, v.Front) < 100) || Met(v) || !Errand(v))
            {
                v.Active = false;
                continue;
            }
            v.Put(way, s, left, way.Limit * .6f * v.Machine.Pace);
            v.Seen = 0;
            way.Riders.Add(v);
            _cells[Cell(v.Box.Middle)].Add(v);
            return true;
        }
        return false;
    }

    // Whether somebody comes the other way over the middle there.
    private bool Met(Vehicle v) => v.Way.Back is { } back
        && back.Riders.Exists(o => !o.Crossing && Math.Min(o.Left, o.Line) - o.Machine.Half < .3f && MathF.Abs(back.Length - o.S - v.S) < 34 + o.Machine.Length);

    private float _quiet;
    /// <summary>A horn sounds only near the player, one at a time, less by night and never beside the stupa.</summary>
    internal void Sound(Vehicle v, HornReason reason, float likely)
    {
        if (Clock < _quiet || Vector2.DistanceSquared(v.Front, Viewer) > 70 * 70) return;
        if (_day.Minute is < 360 or > 1260) likely *= .3f;
        if (_chance.NextSingle() > likely) return;
        Honks.Add(new(v, reason));
        _quiet = Clock + .7f + 2.4f * _chance.NextSingle();
    }
}
