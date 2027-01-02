using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What brings somebody to the stupa.</summary>
internal enum Caller { Devout, Elder, Monk, Local, Tourist, Pupil }

/// <summary>What somebody there is at.</summary>
internal enum Deed { Walk, Wheels, Stand, Talk, Browse, Pray, Light, Spin, Sit, Photo }

/// <summary>What is always in the right hand of some who pray on their way: a string of beads, or a prayer wheel of their own.</summary>
internal enum Token { None, Beads, Mani }

/// <summary>One of those at the stupa. Where they are is in metres from its middle, x east and y south.</summary>
internal sealed class Soul(int id, Party party, int place)
{
    internal readonly int Id = id;
    internal readonly Party Party = party;
    /// <summary>Which of the company they are: the first one leads.</summary>
    internal readonly int Place = place;
    /// <summary>What the player's coming through makes of them.</summary>
    internal readonly Passer Pass = new();
    internal Token Token;

    internal Vector2 At, Going;
    /// <summary>How the hips face, how fast they turn and how fast they walk.</summary>
    internal float Yaw, Swing, Speed;
    internal Deed Deed = Deed.Walk;
    /// <summary>Stands (or sits) at what they came for.</summary>
    internal bool There;
    /// <summary>How far down on a bench, 1 seated.</summary>
    internal float Sat;
    /// <summary>What they look at, if it is anything in particular, how high it is, and whether it is their turn to speak.</summary>
    internal Vector2? Eyes;
    internal float High = 1.5f;
    internal bool Tells;
    /// <summary>For how long yet they talk to the player.</summary>
    internal float Hears;
    /// <summary>For how long they have wanted to go on and could not.</summary>
    internal float Stuck;
    /// <summary>In the middle of something that has to be finished first: a taper or a telephone in the hand. Whoever draws them says so.</summary>
    internal bool Engaged { get; set; }

    // ---- on their way
    internal Halt? Halt;
    internal int Spot;
    internal Vector2[] Way = [];
    internal int Leg;
    internal float Think, Wait, Turned, Share = 1;
    internal Veer Veer = Veer.None;
}

/// <summary>People who came together, or somebody alone.</summary>
internal sealed class Party(Caller caller, float pace)
{
    internal readonly Caller Caller = caller;
    internal readonly float Pace = pace;
    internal Soul[] Souls = [];
    internal Stage Stage = Stage.Away;
    /// <summary>How far from the stupa's middle they like to walk. Whoever walks by the wall has a hand on its wheels.</summary>
    internal float Track;
    internal bool ByWall;
    /// <summary>Metres still to go round before they leave, and before they think of a stop.</summary>
    internal float Left, Next;
    internal float Stay;
    /// <summary>Whether the places where they stop have been shared out among them.</summary>
    internal bool Shared;
    /// <summary>Whose turn it is to speak, and for how long. Below zero nobody does.</summary>
    internal int Speaker = -1;
    internal float Turn;
    internal bool Here => Stage != Stage.Away;
}

internal enum Stage { Away, Come, Round, Stop, Leave }

/// <summary>Everybody at the Boudhanath Stupa: the walk round it, clockwise, alone or in small companies, each at their own
/// pace; the stops at its wheels, lamps, shrine, benches and shops; talk beside the path; and the coming and going by the
/// four lanes, with the hours. No engine in it: the city draws them (Kathmandu/Crowds/Visitors.cs).</summary>
internal sealed partial class Kora
{
    /// <summary>How many there are when the square is at its fullest, before work and at dusk.</summary>
    internal const int Most = 300;
    // A party may only enter or leave a visible lane beyond the last drawn person.
    internal const float SightRange = 196;
    /// <summary>Where the hand reaches the wheels from: metres from the wall's face to the spine.</summary>
    internal const float Beside = .56f;
    /// <summary>The band most walk in. The strip between it and the wall belongs to those at the wheels.</summary>
    private const float Inner = BoudhaPlan.KoraIn + .35f, Outer = BoudhaPlan.KoraOut - .25f;
    /// <summary>How far out along a lane somebody comes from, and which side of it they keep to: their left.</summary>
    private const float Far = BoudhaPlan.LaneEnd - 1.5f, Mouth = BoudhaPlan.Fronts + .6f, Keep = 1.9f;

    private readonly Random _dice;
    private readonly List<Party> _parties = [];
    private readonly List<Soul> _souls = [];
    private readonly List<Soul>[] _near = [.. Enumerable.Range(0, Slices).Select(_ => new List<Soul>())];
    private const int Slices = 96;
    private readonly List<Other> _others = [];
    private Vector2 _eye;
    // An elevated lens can see over the walls used in the street-level plan.
    internal Func<Vector2, bool>? Overlook { get; set; }
    private float _minute, _rain, _coming;
    private int _here;

    internal IReadOnlyList<Soul> Souls => _souls;
    internal IReadOnlyList<Party> Parties => _parties;
    /// <summary>Dogs and whatever else gets in the way there without being one of them.</summary>
    internal readonly List<Other> Strays = [];

    /// <summary><paramref name="free"/> says whether there is room for a body somewhere, where the engine knows of more than
    /// the plan does.</summary>
    internal Kora(int seed, Func<Vector2, float, bool>? free = null)
    {
        _dice = new(seed);
        Halts(free ?? ((_, _) => true));
        // Half as many again as ever come at once: who is there changes with the hour.
        while (_souls.Count < Most * 3 / 2) Gather((_parties.Count % 20) switch
        {
            0 or 3 or 7 or 10 or 14 or 17 => Caller.Devout, 1 or 8 or 15 => Caller.Elder, 4 or 12 => Caller.Monk, 6 or 13 or 18 => Caller.Tourist, 11 => Caller.Pupil, _ => Caller.Local
        });
    }

    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();
    private bool Chance(float share) => _dice.NextSingle() < share;

    private void Gather(Caller caller)
    {
        float r = _dice.NextSingle();
        int size = caller switch
        {
            Caller.Devout => r < .62f ? 1 : r < .92f ? 2 : 3, Caller.Elder => r < .6f ? 1 : 2, Caller.Monk => r < .4f ? 1 : r < .8f ? 2 : 3,
            Caller.Tourist => r < .35f ? 1 : r < .85f ? 2 : 3, Caller.Pupil => r < .4f ? 2 : r < .8f ? 3 : 4, _ => r < .3f ? 1 : r < .68f ? 2 : r < .9f ? 3 : 4
        };
        float pace = caller switch { Caller.Elder => Roll(.62f, .84f), Caller.Tourist => Roll(.82f, 1.02f), Caller.Monk => Roll(.95f, 1.2f), Caller.Pupil => Roll(1.05f, 1.25f), _ => Roll(.84f, 1.16f) };
        // Two who talk walk slower than one alone.
        var party = new Party(caller, pace * (size > 1 ? .94f : 1));
        party.ByWall = size == 1 && caller is (Caller.Devout or Caller.Elder) && Chance(.42f);
        party.Souls = [.. Enumerable.Range(0, size).Select(i => new Soul(_souls.Count + i, party, i))];
        if (!party.ByWall && caller is (Caller.Devout or Caller.Elder or Caller.Monk))
            foreach (var s in party.Souls) s.Token = _dice.NextSingle() switch { < .34f => Token.Beads, < .5f when caller != Caller.Monk => Token.Mani, _ => Token.None };
        _souls.AddRange(party.Souls);
        _parties.Add(party);
    }

    // ------------------------------------------------------------------ who comes when

    /// <summary>How full the square is, 1 at its fullest: before work and at dusk the most walk round, at noon half as many, at
    /// night a few.</summary>
    internal static float Fullness(float hour)
    {
        static float Rise(float from, float to, float x) => Smooth((x - from) / (to - from));
        return .05f + .95f * Rise(4, 5.6f, hour) - .46f * Rise(8.4f, 10.4f, hour) + .46f * Rise(14.8f, 16.8f, hour) - .95f * Rise(18.9f, 21.8f, hour);
    }

    private static float Smooth(float t) => Math.Clamp(t, 0, 1) is var x ? x * x * (3 - 2 * x) : 0;

    // How likely it is that somebody comes just now, against the others.
    private static float Comes(Caller who, float hour) => who switch
    {
        Caller.Devout => hour is < 9 or > 16 ? 1.6f : .8f,
        Caller.Elder => hour is < 9.5f or (> 15.5f and < 19) ? 1.5f : .8f,
        Caller.Monk => hour is < 8 or > 15 ? 1.3f : .8f,
        Caller.Tourist => hour is > 9 and < 18.5f ? 1.5f : .25f,
        Caller.Pupil => hour is (> 8.6f and < 10.1f) or (> 15.4f and < 17.3f) ? 2 : 0,
        _ => hour is < 6 or > 20.5f ? .6f : 1.1f
    };

    private int Wanted => (int)Round(Most * Fullness(_minute / 60) * (1 - .45f * _rain));

    /// <summary>The next moment, for somebody whose eyes are <paramref name="eye"/> metres from the stupa's middle. The player's
    /// own coming through people is in <paramref name="press"/>, for the ones who are <paramref name="near"/>.</summary>
    internal void Step(float dt, Vector2 eye, float minute, float rain = 0, Press? press = null, IReadOnlyList<Passer>? near = null)
    {
        // While the square is visible even a clock skip must use the lanes.
        const float beyond = SightRange + BoudhaPlan.LaneEnd + 4;
        float elapsed = Abs(minute - _minute);
        bool jumped = _here == 0 || eye.LengthSquared() > beyond * beyond && Min(elapsed, 1440 - elapsed) > 20;
        (_eye, _minute, _rain) = (eye, minute, rain);
        if (jumped) Begin();
        foreach (var slice in _near) slice.Clear();
        _here = 0;
        foreach (var s in _souls)
        {
            if (!s.Party.Here) continue;
            _near[Slice(s.At)].Add(s);
            _here++;
        }
        foreach (var party in _parties) if (party.Here) Plan(party, dt);
        foreach (var party in _parties)
        {
            if (!party.Here) continue;
            Converse(party, dt);
            foreach (var s in party.Souls) Go(s, dt, press, near);
        }
        if ((_coming -= dt) > 0) return;
        _coming = .8f;
        if (_here < Wanted) Arrive();
    }

    private static int Slice(Vector2 at) => (int)((Atan2(at.X, at.Y) / Tau + 1.5f) * Slices) % Slices;

    /// <summary>Everybody within some metres of a place.</summary>
    internal void Near(Vector2 at, float within, List<Soul> into)
    {
        float far = at.Length();
        int wide = far < within + 5 ? Slices / 2 : (int)(within / far * Slices / Tau) + 1, middle = Slice(at);
        for (int i = -wide; i <= Min(wide, Slices - 1 - wide); i++)
            foreach (var s in _near[(middle + i + Slices) % Slices])
                if ((s.At - at).LengthSquared() < within * within) into.Add(s);
    }

    // The clock has been put on, or somebody comes to see: they are found where they would be by then.
    private void Begin()
    {
        foreach (var halt in _halts) Array.Clear(halt.Who);
        foreach (var party in _parties)
        {
            party.Stage = Stage.Away;
            foreach (var s in party.Souls) Forget(s);
        }
        int here = 0, wanted = Wanted;
        while (here < wanted && Next() is { } party)
        {
            here += party.Souls.Length;
            Settle(party);
            if (Chance(.4f) && Find(party, 0, BoudhaPlan.Kora * Tau) is { } halt && !_souls.Exists(o => o.Party.Here && !o.There && (o.At - halt.Middle).LengthSquared() < 2))
            {
                Take(party, halt);
                Share(party, halt);
                foreach (var s in party.Souls) Land(s);
                party.Stay *= _dice.NextSingle();
                continue;
            }
            // Somewhere on the way round with nobody else just there.
            for (int i = 0; i < 40; i++)
            {
                Place(party, Roll(-PI, PI));
                if (!_souls.Exists(o => o.Party != party && o.Party.Here && party.Souls.Any(s => (s.At - o.At).LengthSquared() < 1.1f))) break;
            }
        }
    }

    private static void Forget(Soul s)
    {
        s.Pass.Reset();
        (s.Halt, s.Way, s.Leg, s.There, s.Sat, s.Speed, s.Swing, s.Going, s.Stuck) = (null, [], 0, false, 0, 0, 0, default, 0);
        (s.Eyes, s.Tells, s.Hears, s.Deed, s.Veer, s.Turned, s.Share, s.Wait, s.Engaged) = (null, false, 0, Deed.Walk, Veer.None, 0, 1, 0, false);
    }

    // One of those who aren't here, by who comes at this hour.
    private Party? Next()
    {
        float hour = _minute / 60, sum = 0;
        Party? next = null;
        foreach (var party in _parties)
        {
            if (party.Here) continue;
            float likely = Comes(party.Caller, hour);
            sum += likely;
            if (likely > 0 && _dice.NextSingle() * sum < likely) next = party;
        }
        return next;
    }

    // How they mean to spend the time.
    private void Settle(Party party)
    {
        party.Stage = Stage.Round;
        float wide = (Math.Min(party.Souls.Length, 3) - 1) * Abreast / 2;
        party.Track = party.ByWall ? BoudhaPlan.Wall + Beside : Roll(Inner + wide, Outer - wide);
        party.Left = BoudhaPlan.Kora * Tau * party.Caller switch { Caller.Devout => Roll(1.5f, 4), Caller.Elder => Roll(1, 3), Caller.Pupil => Roll(.3f, .9f), _ => Roll(.6f, 2.2f) };
        party.Next = Pause(party) * _dice.NextSingle();
        (party.Speaker, party.Turn) = (-1, Roll(2, 12));
    }

    // Metres from one stop to the next thought of another.
    private float Pause(Party party) => party.Caller switch { Caller.Devout => Roll(90, 320), Caller.Tourist => Roll(20, 90), Caller.Pupil => Roll(80, 260), _ => Roll(45, 200) };

    private void Place(Party party, float bearing)
    {
        foreach (var s in party.Souls)
        {
            var (along, out_) = Beat(party, s.Place);
            float turn = bearing - along / party.Track, far = party.ByWall ? Line(turn) : party.Track + out_;
            s.At = new(Sin(turn) * far, Cos(turn) * far);
            s.Yaw = Body.Heading(Onward(s.At));
            s.Speed = party.Pace;
            s.Think = _dice.NextSingle() * .16f;
        }
    }

    // In at the end of a lane, out of sight.
    private void Arrive()
    {
        if (Next() is not { } party) return;
        int first = _dice.Next(5) % 4;
        for (int i = 0; i < 4; i++)
        {
            // Most come from the main road in the south.
            var lane = Lanes[(first + i) % 4];
            var side = Body.LeftOf(-lane);
            var from = lane * Far + side * Keep;
            Vector2 Entry(Soul s)
            {
                var (along, across) = Beat(party, s.Place);
                return from + side * (across * .9f) - lane * along;
            }
            if (party.Souls.Any(s => Seen(Entry(s))) ||
                _souls.Exists(o => o.Party.Here && (o.At - from).LengthSquared() < 9)) continue;
            Settle(party);
            party.Stage = Stage.Come;
            foreach (var s in party.Souls)
            {
                Forget(s);
                s.At = Entry(s);
                var off = side * (Beat(party, s.Place).Out * .9f);
                s.Yaw = Body.Heading(-lane);
                s.Way = [lane * Mouth + side * Keep + off];
            }
            return;
        }
    }

    /// <summary>The lanes, by the way out: south first, then west, north and east.</summary>
    internal static readonly Vector2[] Lanes = [new(0, 1), new(-1, 0), new(0, -1), new(1, 0)];

    /// <summary>Whether somebody at a place is in the player's sight, or would be: not behind the stupa, nor round the corner of
    /// a lane.</summary>
    internal bool Seen(Vector2 at)
    {
        var to = at - _eye;
        float far = to.Length();
        if (far > SightRange + 4) return false;
        if (far < 6 || Overlook?.Invoke(at) == true) return true;
        // Past the middle, behind the wall and what rises there.
        float t = Math.Clamp(-Vector2.Dot(_eye, to) / (far * far), 0, 1);
        if ((_eye + to * t).Length() < BoudhaPlan.Wall - 3) return false;
        // Through a lane or not at all, for one on the square and one behind the houses.
        bool In(Vector2 p) => p.Length() < BoudhaPlan.Fronts + .5f;
        if (In(_eye) == In(at)) return true;
        Vector2 a = In(_eye) ? _eye : at, b = In(_eye) ? at : _eye;
        for (float r = BoudhaPlan.Fronts + .5f; r < BoudhaPlan.Backs; r += 2)
        {
            // Where the line of sight passes this far out.
            var by = b - a;
            float aa = by.LengthSquared(), ab = Vector2.Dot(a, by), root = Sqrt(Max(0, ab * ab - aa * (a.LengthSquared() - r * r)));
            float s = (root - ab) / aa;
            if (s is <= 0 or >= 1) continue;
            var point = a + by * s;
            if (BoudhaPlan.OnLane(point.X, point.Y, .4f)) continue;
            bool open = false;
            foreach (var alley in BoudhaHouses.Alleys)
                if (alley.Contains(point.X, point.Y, .4f)) { open = true; break; }
            if (!open) return false;
        }
        return true;
    }
}
