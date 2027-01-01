using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu.Crowds;

/// <summary>The people at the Boudhanath Stupa. Who comes, where they go and what they stop for is told by the rules
/// (Core/Kathmandu/Crowds/Kora.cs); here they get their clothes and gestures, and lay their hands on things.</summary>
internal sealed partial class Visitors : IThrong, IHosts
{
    // They come to life before anybody is near enough to see them, and rest once nobody is.
    private const float Come = Troupe.Reach + BoudhaPlan.LaneEnd + 16, Gone = Come + 20;

    private sealed class Guest(Soul soul) : Figure
    {
        internal readonly Soul Soul = soul;
        internal bool About;
        /// <summary>For how long they have stood, and until something else comes to them.</summary>
        internal float Still, Whim, Glance;
        internal int Strokes;
        internal Deed Was;
        internal bool Told, HadTurn;
        internal float ReplyIn;
        /// <summary>Whom they look at on the way.</summary>
        internal Guest? Whom;
        /// <summary>The hand on the wheels: whether it is just now, and where it was.</summary>
        internal bool OnWheels;
        internal Precinct.Palm Palms;
        /// <summary>How far round the prayer wheel in their hand is.</summary>
        internal float Round;
        /// <summary>How the telephone lies in the hand that holds it up.</summary>
        internal Transform3D Lies;
    }

    private readonly Precinct _stupa;
    private readonly RoadGrade _grade;
    private readonly CityDay _day;
    private readonly Troupe _troupe;
    private readonly Passage _among;
    private readonly RoadContacts _contacts;
    private readonly PhysicsDirectSpaceState3D _space;
    private readonly Handful _held;
    private readonly Random _dice = new(2563);
    private readonly Func<Vector3, float> _under;
    private readonly List<Soul> _by = [];
    private readonly Tales _tales = new();
    private Kora? _kora;
    private Guest[] _guests = [];
    private Vector3 _eye, _player;
    private bool _awake;
    private float _mix;
    private int _prepared;

    internal Visitors(Node3D root, Valley valley, Troupe troupe, Passage among, RoadContacts contacts)
    {
        (_stupa, _grade, _day, _troupe, _among, _contacts) = (valley.Boudhanath, valley.Grade, valley.Day, troupe, among, contacts);
        _space = root.GetWorld3D().DirectSpaceState;
        _held = new(root, "Boudha", _stupa.Centre, valley.Asan.Surface, [Good.Mani, Good.ManiHead, Good.Taper, Good.Phone]);
        _under = at => Ground(at.X, at.Z);
        among.Throngs.Add(this);
    }

    private float Ground(float x, float z) => _grade.Height(new Vector3(x, 0, z));

    private N2 Centre => Passage.Plan(_stupa.Centre);
    private Vector3 World(N2 at, float high = 0) => new(_stupa.Centre.X + at.X, _stupa.Centre.Y + high, _stupa.Centre.Z + at.Y);

    // Halts query the same streets many times. Reuse the shape during this
    // synchronous pass, before the first visitor can enter drawing range.
    private Kora Prepare()
    {
        using var body = new CylinderShape3D { Height = 1.3f };
        using var ask = new PhysicsShapeQueryParameters3D { Shape = body, CollisionMask = 1 };
        bool Free(N2 at, float room)
        {
            body.Radius = room;
            ask.Transform = new(Basis.Identity, World(at, 1.05f));
            using var hits = _space.IntersectShape(ask, 1);
            return hits.Count == 0;
        }
        return new(2563, Free) { Centre = Centre, Overlook = OnRoof };
    }

    // A rooftop can see past an alley wall, but a lane behind the dome
    // must still admit visitors. Only test actual entry and exit positions.
    private bool OnRoof(N2 at)
    {
        if (_eye.Y <= _stupa.Centre.Y + 4 || at.LengthSquared() < BoudhaPlan.Backs * BoudhaPlan.Backs) return false;
        var target = World(at);
        if (!_troupe.Watched(target)) return false;
        target.Y = Ground(target.X, target.Z) + 1.95f;
        using var ray = PhysicsRayQueryParameters3D.Create(_eye, target, 1);
        using var hit = _space.IntersectRay(ray);
        return hit.Count == 0;
    }

    /// <summary>A moment later, seen through <paramref name="eye"/>.</summary>
    internal void Step(float dt, Camera3D eye, Vector3 player)
    {
        (_eye, _player) = (eye.GlobalPosition, player);
        var from = Passage.Plan(_eye) - Centre;
        float far = from.Length();
        if (_kora is null && far <= Come + 48)
        {
            _kora = Prepare();
            _guests = [.. _kora.Souls.Select(s => new Guest(s))];
        }
        if (_kora is null) return;
        // Preserve the seeded order. Only a jump straight into the square
        // needs all the initial wardrobes in a single frame.
        int end = far <= Come ? _guests.Length : Math.Min(_prepared + 32, _guests.Length);
        for (; _prepared < end; _prepared++)
        {
            var g = _guests[_prepared];
            Dress(g, Choose(g, initial: true));
        }
        if (far > (_awake ? Gone : Come))
        {
            if (_awake) Rest();
            return;
        }
        _awake = true;
        _kora.You = Passage.Plan(player) - Centre;
        for (float left = Min(dt, .25f); left > 0; left -= 1 / 30f) _kora.Step(Min(left, 1 / 30f), from, _day.Minute, _day.Rain, _among.Press, _among.People);
        foreach (var g in _guests) Follow(g, dt);
        if ((_mix -= dt) < 0)
        {
            _mix = 1;
            Mix();
        }
        foreach (var g in _guests)
        {
            if (!g.About) continue;
            _troupe.Show(g, ground: _under);
            Holds(g, eye);
        }
        _held.Send();
    }

    private void Rest()
    {
        _awake = false;
        foreach (var g in _guests)
        {
            g.About = false;
            g.Soul.Pass.Reset();
        }
        _held.Send();
    }

    void IThrong.Near(Vector3 at, float within, List<Passer> into)
    {
        if (!_awake || _kora is null) return;
        foreach (var g in _guests)
        {
            if (!g.About) continue;
            var off = g.At - at;
            // Whoever is still on the way back to what they did is seen to it.
            if ((off.X * off.X + off.Z * off.Z > within * within || Abs(off.Y) > 2) && g.Soul.Pass.Settled) continue;
            _kora.Tell(g.Soul);
            into.Add(g.Soul.Pass);
        }
    }

    Passer? IHosts.Before(Sight sight)
    {
        if (!_awake || _kora is null) return null;
        Passer? found = null;
        foreach (var g in _guests)
        {
            if (!g.About || !Kora.Hosts(g.Soul)) continue;
            // Nobody talks to somebody on a bench from behind.
            if (g.Soul.Sat > 0 && N2.Dot(Body.Ahead(g.Soul.Yaw), sight.From - Passage.Plan(g.At)) < .1f) continue;
            if (sight.Faces(g.Soul.Pass, g.Here)) found = g.Soul.Pass;
        }
        return found;
    }

    (string, string) IHosts.Hear(Passer who, Vector3 player)
    {
        var g = Array.Find(_guests, g => g.Soul.Pass == who)!;
        _kora!.You = Passage.Plan(player) - Centre;
        Kora.Hail(g.Soul);
        string line = _tales.Tell(g.Soul, _day.Minute / 60, _day.Rain);
        g.Line = line;
        return (Tales.Name(g.Soul, g.Look.Rig.Woman), line);
    }

    // ------------------------------------------------------------------ for the rest of the city

    /// <summary>Men who murmur their prayers on the way, the nearest first.</summary>
    internal IEnumerable<Figure> Praying(Vector3 near, float within) => _guests.Where(g => g.About && !g.Look.Rig.Woman && g.Soul.Party is { Caller: Caller.Devout or Caller.Elder or Caller.Monk, Souls.Length: 1 }
        && g.At.DistanceSquaredTo(near) < within * within).OrderBy(g => g.At.DistanceSquaredTo(near));

    /// <summary>Where the nearest of those stands who look at a shop within so many metres of a place.</summary>
    internal Vector3? Browser(Vector3 at, float within)
    {
        Vector3? found = null;
        foreach (var g in _guests)
        {
            if (!g.About || !g.Soul.There || g.Soul.Deed != Deed.Browse || g.Here.DistanceTo(at) is var far && far >= within) continue;
            (found, within) = (g.Here, far);
        }
        return found;
    }

    /// <summary>Whether somebody is between so far behind and so far ahead of one who walks that way, and no further to the side.</summary>
    internal bool InTheWay(Vector3 at, Vector3 way, float from, float to, float aside)
    {
        foreach (var g in _guests)
        {
            if (!g.About) continue;
            var off = (g.At - at) with { Y = 0 };
            float along = off.Dot(way);
            if (along > from && along < to && (off - way * along).Length() < aside) return true;
        }
        return false;
    }

    /// <summary>Who is about wherever it is asked for, and whether they walk.</summary>
    internal IEnumerable<(Vector3 At, bool Walks)> About(Func<Vector3, bool> where) => _guests.Where(g => g.About && where(g.At)).Select(g => (g.At, !g.Soul.There));

    /// <summary>What gets in their way without being one of them, until they are told anew.</summary>
    internal void Strays(IEnumerable<(Vector3 At, Vector3 Going, float Room)> strays)
    {
        if (_kora is null || !_awake) return;
        _kora.Strays.Clear();
        foreach (var (at, going, room) in strays)
            if (Passage.Plan(at) - Centre is var p && p.LengthSquared() < 95 * 95) _kora.Strays.Add(new(p, Passage.Plan(going), room));
    }

    /// <summary>For a check to look at them (City.CrowdCheck.cs).</summary>
    internal IEnumerable<StreetLife.Folk> Sights()
    {
        foreach (var g in _guests)
        {
            if (!g.About) continue;
            var s = g.Soul;
            yield return new(s, $"{s.Party.Caller} {s.Id} at {s.At.X:F1} {s.At.Y:F1}, {s.Party.Stage} {s.Deed} {g.Clip}{(s.Halt is { } halt ? $" for {halt.Reason}" : "")}, {s.Speed:F2} m/s", g.Here, g.Yaw + s.Pass.Swivel, s.Speed, g, s.Pass,
                g.At.DistanceSquaredTo(_player) < 60 * 60, s.There || s.Sat > 0, s.Party.Speaker >= 0, s.Stuck, 9);
        }
    }

    /// <summary>One of those who are at something just now, for a picture: the nth nearest.</summary>
    internal Figure? Doing(Clip clip, int nth, Vector3 near) => _guests.Where(g => g.About && g.Clip == clip && g.Blend >= 1).OrderBy(g => g.At.DistanceSquaredTo(near)).Skip(nth).FirstOrDefault();
}
