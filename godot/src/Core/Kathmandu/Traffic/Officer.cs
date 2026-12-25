using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>What one of the policeman's arms says to the drivers of a street: stop, with the palm up to them, or come on.</summary>
internal enum Gesture { None, Stop, Come }

/// <summary>One of the policeman's arms, and the street it speaks to.</summary>
internal sealed class Arm(int side)
{
    /// <summary>1 for his left, -1 for his right.</summary>
    internal readonly int Side = side;
    internal Gesture Sign { get; private set; }
    internal Way? To { get; private set; }
    /// <summary>Seconds since it went up. Less than nothing while he is still turning to that street.</summary>
    internal float Age { get; private set; }
    /// <summary>When it comes down again.</summary>
    internal float Until { get; private set; }
    /// <summary>The drivers can see what it means.</summary>
    internal bool Plain => Sign != Gesture.None && Age >= Officer.Rise;

    internal void Give(Gesture sign, Way to, float after, float hold) => (Sign, To, Age, Until) = (sign, to, -after, Officer.Rise + hold);

    internal void Drop(float after = 0) => Until = Math.Min(Until, Math.Max(Age, 0) + after);

    /// <summary>Whether this is the moment its sign becomes plain.</summary>
    internal bool Step(float dt)
    {
        if (Sign == Gesture.None) return false;
        bool was = Plain;
        Age += dt;
        bool now = Plain && !was;
        if (Age >= Until) Sign = Gesture.None;
        return now;
    }
}

/// <summary>The policeman in the middle of a big junction. He turns to a stream and stops it with his palm, waits
/// until the middle is empty, and beckons the next one on: by who has waited longest and in what numbers, never by
/// a clock. He picks his moment: the palm goes up behind whoever is too close to brake, to the first who can. A
/// street is open from the moment he has beckoned it, and shut from the moment his palm is up to it.</summary>
internal sealed class Officer
{
    /// <summary>From the start of a sign until it is plain, and one beckoning of the forearm.</summary>
    internal const float Rise = .55f, Beat = .95f;
    // How far to the front and to the back of his shoulder an arm still points well.
    private const float Across = .30f, Behind = 1.95f;
    // How long he looks for a gap in a stream before whoever is still far off slows down for him, and before he
    // stops it all the same.
    private const float Looks = 2.5f, Patient = 7;

    private readonly Crossroad _junction;
    private readonly List<Way> _waved = [], _calls = [], _shut = [];
    // The hand he will raise to each of the streets he has turned to.
    private readonly List<(Arm Arm, Way Way)> _palms = [];
    // The one he means to call next, chosen as he stops the others.
    private Way? _then;
    private readonly float[] _wait, _warned;
    private readonly Random _mood;
    private bool _stopping, _clearing;
    private float _held, _clear, _idle, _sought, _eyed, _next = 3, _from, _goal, _turned = 1, _turning = 1;

    /// <summary>From early morning until the evening traffic thins out. Nights, drivers sort it out themselves.</summary>
    internal bool OnDuty { get; private set; }
    /// <summary>Nobody is waved on: the junction empties, or he is turning to the next.</summary>
    internal bool Holding => _waved.Count == 0;
    /// <summary>The streets that may go.</summary>
    internal IReadOnlyList<Way> Waved => _waved;
    internal Arm Left { get; } = new(1);
    internal Arm Right { get; } = new(-1);
    /// <summary>Where his chest points: the angle from south towards east.</summary>
    internal float Heading { get; private set; }
    /// <summary>Seconds he has been here.</summary>
    internal float Since { get; private set; }
    /// <summary>How often he has blown his whistle, and whether the last was the long one that stops a street.</summary>
    internal int Blasts { get; private set; }
    internal bool Long { get; private set; }
    /// <summary>The player's own car on its way here, if it is.</summary>
    internal (Way Way, float Line, float Speed)? Guest { get; set; }

    // How long somebody on foot has stood at a street he keeps waving on.
    private float _afoot;

    internal void Kept(float waited) => _afoot = Math.Max(_afoot, waited);

    /// <summary>Where he is turning to.</summary>
    internal float Goal => _goal;

    // How many have set off since he last waved a street on.
    private int _off;

    /// <summary>Somebody drives into the junction from there.</summary>
    internal void Entered(Way way)
    {
        if (_waved.Contains(way)) _off++;
    }

    private bool Turning => _turned < _turning;
    private IEnumerable<Arm> Arms => [Left, Right];

    internal Officer(Crossroad junction)
    {
        _junction = junction;
        (_wait, _warned) = (new float[junction.In.Count], new float[junction.In.Count]);
        _mood = new Random(junction.Index * 131 + 7);
    }

    /// <summary>Whether a turn may be made now. The left one slips by unless his palm goes up to that very street.</summary>
    internal bool Lets(Turn turn) => !OnDuty || !Ending(turn.From) && (_waved.Contains(turn.From) || turn.Left && !Arms.Any(a => a.Sign == Gesture.Stop && a.To == turn.From));

    /// <summary>His hand is on its way up to that street, or he has faced it for a while to stop it: only who is
    /// nearly there still goes.</summary>
    internal bool Ending(Way way) => _stopping && _palms.Exists(p => p.Way == way && (_sought > Looks || p.Arm.Sign == Gesture.Stop && p.Arm.To == way));

    /// <summary>It is that street's turn, now or next: who slips by and who walks over the zebra keeps out of its way.</summary>
    internal bool Favours(Way way) => _waved.Contains(way) || _then == way || _calls.Contains(way) || Arms.Any(a => a.Sign == Gesture.Come && a.To == way);

    /// <summary>His arm is on its way up to call that street.</summary>
    internal bool Calling(Way way) => Arms.Any(a => a.Sign == Gesture.Come && !a.Plain && a.To == way);

    /// <summary>His palm is up to that street.</summary>
    internal bool Palm(Way way) => Arms.Any(a => a.Sign == Gesture.Stop && a.Plain && a.To == way);

    /// <summary>The direction he sees the drivers of a street in, as they wait at their line.</summary>
    internal float Bearing(Way way) => Angle(way.At(way.End - 2, way.Back == null ? 0 : way.Half * .45f));
    private float Angle(Vector2 to) => MathF.Atan2(to.X - _junction.Middle.X, to.Y - _junction.Middle.Y);
    /// <summary>How far to the left of a heading that is.</summary>
    internal float Off(Way way, float heading) => MathF.IEEERemainder(Bearing(way) - heading, MathF.Tau);

    private static float Room(Vehicle v) => v.Halt - v.S - v.Nose;

    private static float Weight(Vehicle v) => v.Machine.Slight ? .5f : v.Machine.Rank == Rank.Heavy ? 2 : 1;

    private float Queue(Way way)
    {
        float sum = Guest is { } guest && guest.Way == way ? 1.5f : 0;
        foreach (var v in way.Riders)
            if (!v.Crossing && v.Pass == null && v.S > way.End - 55 && v.Dwell <= 0) sum += Weight(v);
        return sum;
    }

    // Whoever would run into the junction before the next few seconds are over.
    private bool Coming(Way way) => Guest?.Way == way || way.Riders.Exists(v => !v.Crossing && v.Dwell <= 0 && Room(v) is > -1.5f and < 34);

    // How much a street deserves its turn: by its queue, and by how long that has stood.
    private float Due(Way way)
    {
        float queue = Queue(way), wait = _wait[_junction.In.IndexOf(way)] / 22;
        return queue == 0 ? 0 : (queue + 1) * (1 + wait * wait);
    }

    private void Begin()
    {
        Since = _held = _idle = 0;
        (_stopping, _clearing) = (false, false);
        _waved.Clear();
        _calls.Clear();
        _shut.Clear();
        _palms.Clear();
        _then = null;
        Array.Clear(_wait);
        Array.Clear(_warned);
        foreach (var arm in Arms) arm.Drop();
        var first = _junction.In.MaxBy(Queue)!;
        _waved.Add(first);
        Heading = _goal = Bearing(first);
        _turned = _turning = 1;
    }

    internal void Step(float dt, bool duty)
    {
        if (duty && !OnDuty) Begin();
        OnDuty = duty;
        if (!duty) return;
        Since += dt;
        for (int i = 0; i < _wait.Length; i++)
        {
            _wait[i] = _waved.Contains(_junction.In[i]) || Queue(_junction.In[i]) == 0 ? 0 : _wait[i] + dt;
            _warned[i] -= dt;
        }
        if (Turning)
        {
            _turned += dt;
            float t = Math.Clamp(_turned / _turning, 0, 1);
            Heading = _from + (_goal - _from) * t * t * t * (10 + t * (6 * t - 15));
        }
        foreach (var arm in Arms)
            if (arm.Step(dt))
            {
                if (arm.Sign == Gesture.Stop) Shut(arm.To!);
                else if (!_waved.Contains(arm.To!)) _waved.Add(arm.To!);
            }
        if (_stopping) Stop(dt);
        else if (_clearing) Clear(dt);
        else Run(dt);
        _afoot = 0;
    }

    // ---- Stopping a stream. ----

    private void Stop(float dt)
    {
        if (_waved.Count == 0)
        {
            _palms.Clear();
            (_stopping, _clearing, _clear) = (false, true, 0);
            return;
        }
        _palms.RemoveAll(p => !_waved.Contains(p.Way));
        if (_palms.Count == 0)
        {
            // Two at a time: he has two hands.
            var two = _waved.OrderByDescending(w => w.Riders.Sum(Weight)).Take(2).ToList();
            Face(two);
            _palms.AddRange(Share(two));
            _sought = 0;
        }
        _sought += dt;
        float after = Turning ? Math.Max(0, _turning - _turned - .5f) : 0;
        bool blown = false;
        foreach (var (arm, way) in _palms)
        {
            if (arm.Sign == Gesture.Stop && arm.To == way || _sought < Patient && Late(way, after + Rise)) continue;
            arm.Give(Gesture.Stop, way, after, 60);
            if (!blown) Blow(true);
            blown = true;
        }
    }

    // What a driver needs to stop in: a moment to see it, and his brakes.
    private static float Need(float speed) => .3f * Math.Min(1, speed) + speed * .3f + speed * speed / 7;

    // Somebody will be on his way in by then and too close to stop.
    private static bool Late(Way way, float after) => way.Riders.Exists(v =>
    {
        if (v.Pass == null || v.Crossing) return false;
        float speed = v.Speed < 6 ? v.Speed + 1.4f * v.Machine.Pull * after : v.Speed, room = way.End - v.S - v.Nose - (v.Speed + speed) / 2 * after;
        return room < Need(speed) + .5f;
    });

    // The palm is up. Those who still can, brake; those who can't, go through.
    private void Shut(Way way)
    {
        if (!_waved.Remove(way)) return;
        _shut.Add(way);
        foreach (var v in way.Riders)
            // On the zebra rather than through. Whoever still stands, stays.
            if (v.Pass != null && !v.Crossing && way.End - v.S - v.Nose > Need(v.Speed)) v.Waive(0);
    }

    // The middle empties while his palms stay up.
    private void Clear(float dt)
    {
        _clear += dt;
        bool busy = _junction.Passes.Exists(p => p.Holder is { } v && _shut.Contains(p.Turn.From) && (!v.Crossing || v.S < p.Track.Length * .2f));
        if (_clear < .3f || busy && _clear < 5.5f) return;
        _clearing = false;
        _held = _idle = _off = 0;
        _stuck = 0;
        foreach (var arm in Arms) arm.Drop(2.6f);
        var rest = _junction.In.Where(w => !_shut.Contains(w)).OrderByDescending(w => w == _then && Due(w) > 0).ThenByDescending(Due).Concat(_shut.OrderByDescending(Queue)).ToList();
        _shut.Clear();
        (_then, _eyed) = (null, 0);
        Call(rest[0]);
        Join(rest);
    }

    // ---- Waving streams on. ----

    // A street nobody comes down is open without a wave.
    private void Call(Way way)
    {
        if (Coming(way)) _calls.Add(way);
        else _waved.Add(way);
    }

    // Any other street whose drivers at the line would keep out of the way of those who go.
    private void Join(IEnumerable<Way> ways)
    {
        var asking = _junction.Asking;
        bool Goes(Way way) => _waved.Contains(way) || _calls.Contains(way) || Arms.Any(a => a.Sign == Gesture.Come && a.To == way);
        // Those who can't go yet count as well: they will as soon as there is room for them.
        bool Meets(Pass pass) => _junction.In.Any(w => Goes(w) && w.Riders.Exists(o => o.Pass == null && !o.Crossing && o.Request is { } theirs && pass.Zones.Meets(theirs.Zones)));
        foreach (var way in ways.ToList())
            if (!Goes(way) && asking.Exists(v => v.Way == way)
                && asking.TrueForAll(v => v.Way != way || !_junction.Passes.Exists(p => p.Zones.Meets(v.Request!.Zones)) && !Meets(v.Request!))) Call(way);
    }

    private void Run(float dt)
    {
        if (_waved.Count > 0) _held += dt;
        bool coming = Arms.Any(a => a.Sign == Gesture.Come);
        bool second = (int)Since != (int)(Since - dt);
        if (_held < 14 && second && _calls.Count == 0) Join(_junction.In.Where(w => !_waved.Contains(w)).OrderByDescending(Due));
        if (Turning) return;
        if (_calls.Count > 0)
        {
            _eyed += dt;
            // Whoever he meant has turned off on the way.
            foreach (var way in _calls.FindAll(w => !Coming(w)))
            {
                _calls.Remove(way);
                _waved.Add(way);
            }
            if (_calls.Count > 0) Beckon(coming);
            return;
        }
        if (Arms.Any(a => a.Sign == Gesture.Come && !a.Plain)) return;
        float most = 0, going = _waved.Sum(Queue);
        foreach (var way in _junction.In)
            if (!_waved.Contains(way)) most = Math.Max(most, Due(way));
        // For people at the kerb he stops a street as well.
        if (_afoot > 24) most = Math.Max(most, _afoot / 8);
        // A dying stream is cut off soon, a full one gets its turn, and nobody is left for long.
        // Whoever has stood at the line since the round before gets off first.
        // When none of his can move because the street beyond is full, it is somebody else's turn.
        _stuck = _waved.Count > 0 && _waved.TrueForAll(Stuck) ? _stuck + dt : 0;
        bool patient = _stuck < 3 && _waved.Exists(w => w.Riders.Exists(v => !v.Crossing && v.Waited > 60 && Room(v) < 4));
        if (most > 0 && (!patient && (_held > 3 && (going == 0 || _stuck > 3) || _held > 12 && most > going * 1.6f && (_off > 5 || _held > 20)) || _held > 28))
        {
            _stopping = true;
            _then = _junction.In.Where(w => !_waved.Contains(w) && Due(w) > 0).MaxBy(Due);
            foreach (var way in _waved.ToList()) if (!Coming(way)) Shut(way);
            Stop(0);
            return;
        }
        Keep(dt, second);
    }

    private float _stuck;

    // Those at the line stay there although he waves them on: there is no room for them beyond.
    private static bool Stuck(Way way)
    {
        bool full = false;
        foreach (var v in way.Riders)
        {
            if (v.Pass != null) return false;
            if (v.Crossing || Room(v) > 4 || v.Cause == Cause.Queue) continue;
            if (v.Cause != Cause.Exit) return false;
            full = true;
        }
        return full;
    }

    // Whoever stands at that street's line has the middle to himself, or nobody stands there yet.
    private bool Ready(Way way)
    {
        var front = _junction.Asking.FindAll(v => v.Way == way && Room(v) < 4);
        return front.Count == 0 || front.Exists(v => v.Able);
    }

    private void Beckon(bool busy)
    {
        if (busy)
        {
            // The other arm, if he need not turn away from the first.
            if (!Ready(_calls[0]) || Reach(_calls[0], Heading, a => a.Sign != Gesture.Come) is not { } other) return;
            other.Give(Gesture.Come, _calls[0], 0, Beat * 3);
            _calls.RemoveAt(0);
            return;
        }
        var two = _calls.Where(Ready).Take(2).ToList();
        bool full = _junction.Asking.FindAll(v => v.Way == _calls[0] && Room(v) < 4) is { Count: > 0 } front && front.TrueForAll(v => v.Full);
        if (two.Count == 0 && (_eyed > 2.5f && _wait[_junction.In.IndexOf(_calls[0])] < 60 || full && _eyed > Patient))
        {
            // Somebody walks there, or the street beyond is full: another one first, unless these have stood for long.
            if (_waved.Count > 0 && full)
            {
                _calls.RemoveAt(0);
                _eyed = 0;
                return;
            }
            if (_waved.Count == 0 && _junction.In.Where(w => !_calls.Contains(w) && Queue(w) > 0 && Ready(w)).MaxBy(Due) is { } free)
            {
                _calls.Clear();
                two.Add(free);
            }
        }
        if (two.Count == 0)
        {
            // He turns to them, and waits until they can go. Into a street that is full he sends nobody.
            if (_eyed < Patient || full)
            {
                Face([_calls[0]]);
                return;
            }
            two.Add(_calls[0]);
        }
        _calls.RemoveAll(two.Contains);
        _eyed = 0;
        float after = Face(two);
        foreach (var (arm, way) in Share(two))
        {
            arm.Give(Gesture.Come, way, after, Beat * 3);
            after += .6f;
        }
        Blow(false);
    }

    // ---- While they roll. ----

    // Now and then he hurries his stream along, and shows his palm to whoever comes on too fast on another.
    private void Keep(float dt, bool second)
    {
        if (Arms.Any(a => a.Sign != Gesture.None))
        {
            _idle = 0;
            return;
        }
        _idle += dt;
        if (!second) return;
        foreach (var way in _junction.In)
        {
            int i = _junction.In.IndexOf(way);
            if (_waved.Contains(way) || _warned[i] > 0 || Late(way, Rise)) continue;
            static bool Fast(float line, float speed) => line is > 1 and < 34 && speed > 3.4f && line < speed * 3.6f;
            if (!(Guest is { } g && g.Way == way && Fast(g.Line, g.Speed)) && !way.Riders.Exists(v => !v.Crossing && v.Pass == null && Fast(Room(v), v.Speed))) continue;
            _warned[i] = 9;
            float after = Face([way]);
            if (Reach(way, _goal, _ => true) is not { } arm) return;
            arm.Give(Gesture.Stop, way, after, 1.9f);
            if (Guest?.Way == way) Blow(true);
            return;
        }
        if (_idle < _next || _waved.Count == 0) return;
        var busiest = _waved.MaxBy(Queue)!;
        if (Queue(busiest) < 1.5f || Stuck(busiest)) return;
        _next = 2.5f + 5 * _mood.NextSingle();
        float turn = Face([busiest]);
        if (Reach(busiest, _goal, _ => true) is { } hand) hand.Give(Gesture.Come, busiest, turn, Beat * (2 + _mood.Next(2)));
    }

    private void Blow(bool stop) => (Blasts, Long) = (Blasts + 1, stop);

    // ---- Which way he stands, and which arm he uses. ----

    // An arm that points at a street from there.
    private Arm? Reach(Way way, float heading, Func<Arm, bool> free)
    {
        float off = Off(way, heading);
        // Straight ahead, the right one.
        var first = off > .12f ? Left : Right;
        foreach (var arm in new[] { first, first == Left ? Right : Left })
            if (free(arm) && arm.Side * off is > -Across and < Behind) return arm;
        return null;
    }

    private List<(Arm, Way)> Share(List<Way> ways)
    {
        if (ways.Count == 1) return [(Reach(ways[0], _goal, _ => true)!, ways[0])];
        bool first = Off(ways[0], _goal) > Off(ways[1], _goal);
        return [(first ? Left : Right, ways[0]), (first ? Right : Left, ways[1])];
    }

    /// <summary>Turn so that he has an arm for each of one or two streets. Returns how long that takes him.</summary>
    private float Face(List<Way> ways)
    {
        float goal = Heading;
        if (ways.Count == 1)
        {
            float off = Off(ways[0], Heading);
            // A street at his side is well where it is. For one behind him he turns until it is half in front.
            if (MathF.Abs(off) > 1.75f) goal = Heading + off - MathF.CopySign(.7f, off);
        }
        else
        {
            float a = Bearing(ways[0]), between = MathF.IEEERemainder(Bearing(ways[1]) - a, MathF.Tau), middle = a + between / 2;
            float ahead = MathF.IEEERemainder(middle - Heading, MathF.Tau);
            // Two that face each other can be served from either side.
            float back = MathF.IEEERemainder(middle + MathF.PI - Heading, MathF.Tau);
            float turn = MathF.PI - MathF.Abs(between) / 2 < Behind - .15f && MathF.Abs(back) < MathF.Abs(ahead) ? back : ahead;
            if (MathF.Abs(turn) > .3f) goal = Heading + turn;
        }
        if (goal == Heading)
        {
            (_from, _goal, _turned, _turning) = (Heading, Heading, 1, 1);
            return 0;
        }
        (_from, _goal, _turned, _turning) = (Heading, goal, 0, .35f + MathF.Abs(goal - Heading) / 2.7f);
        // A palm that would point backward comes down. The arms are up again when he has finished turning.
        foreach (var arm in Arms)
            if (arm.Sign != Gesture.None && arm.Side * Off(arm.To!, goal) is < -Across - .2f or > Behind + .1f) arm.Drop();
        return Math.Max(0, _turning - .5f);
    }
}
