using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Ropes;

/// <summary>What a rope is made of and how it's laid, for the picture's physics (#329).</summary>
/// <param name="Laid">Where it lies at first, in the world, from its first end to its last: its
/// points are laid along this line, evenly.</param>
/// <param name="Length">How long it is from end to end, in metres: at least the laid line's length.</param>
/// <param name="Spacing">How far apart its points are, about, in metres.</param>
/// <param name="Kilos">How heavy a metre of it is, in kilograms.</param>
/// <param name="Radius">How far from its middle it touches what it lies on: its radius, in metres.</param>
/// <param name="Bend">How fast a bend in it springs back, in hertz: how stiff it is to bend; or 0,
/// bent only by its own weight, as a long rope is.</param>
/// <param name="Damping">How fast the air slows it, a second.</param>
/// <param name="HeldFirst">Whether its first end is held: where it's laid, as a fixed line's
/// anchors are, or where <see cref="SoftRope.End"/> puts it each frame, as a cowstail's are.</param>
/// <param name="HeldLast">Whether its last end is held.</param>
/// <param name="Touches">Whether it lies on the ground (<see cref="RopeGround"/>), or goes through it.</param>
public sealed record RopeMake(
    IReadOnlyList<V3> Laid,
    double Length,
    double Spacing,
    double Kilos,
    double Radius,
    double Bend,
    double Damping,
    bool HeldFirst,
    bool HeldLast,
    bool Touches);

/// <summary>
/// A rope in the picture's physics (#329, #365; today's <c>SoftRope</c>, #453): a fixed line from
/// anchor to anchor, or a cowstail from a harness to its device. Its points are a chain the length of
/// the rope apart, which fall, swing and are slowed by the air, stepped in short steps through each
/// frame (<see cref="Frame"/>): each step, every point goes on as fast as it went (its way: where it
/// is less where it was, over the step), the ground (<see cref="RopeGround"/>) pushes back out any
/// that went into it and grips them as snow and ice do, the rope wraps the lips it goes over, and
/// each piece is brought back to its length at once (<see cref="RopeLength"/>), so it never
/// stretches nor springs back. Where something holds it, a hand, a jumar, a carabiner on a cowstail,
/// a point is put into its chain there and held, so the rope runs through it, bending as it likes; a
/// cowstail's carabiner holds it only when the rope would hang further from the harness than the
/// cowstail reaches. Lying still a while, nothing holding it, it dozes until something holds it,
/// weighs on it or blows on it again.
/// </summary>
public sealed class SoftRope
{
    /// <summary>How hard it grips what it lies on: snow and ice, under a rope's sheath; starting
    /// to slide, and sliding.</summary>
    private const double Grip = 0.85;
    private const double Sliding = 0.6;

    /// <summary>How much a point the ground grips gives to a pull along the rope, next to a free
    /// point's 1: the rope lying on the snow stays put while the rope off it gives what the pull
    /// wants, and goes only where the pull leaves nothing else to give.</summary>
    private const double Stuck = 0.1;

    /// <summary>How fast its points' ways become their neighbours', a second: a rope's fibres
    /// rubbing on each other, which stills a tremble along it at once and a swing of the whole of it
    /// hardly.</summary>
    private const double Rubbing = 30;

    /// <summary>How far a hold moves the rope in a frame, at the most, in metres: as far as a hand
    /// goes, not a jump.</summary>
    private const double MostPull = 0.08;

    /// <summary>How far past its length to an anchor a hold may pull it, as a share of that length:
    /// none, and a hair less, so the rope between them is never drawn tighter than straight.</summary>
    private const double Short = 0.002;

    /// <summary>How many times the holds are brought within reach of each other and the anchors.</summary>
    private const int ReachPasses = 4;

    /// <summary>How fast a cowstail brings its device in to its reach, in metres a second at the
    /// most: as fast as a climber pulls a rope taut, not a jerk.</summary>
    private const double MostSpeed = 0.5;

    /// <summary>How near along the rope one climber's two holds must be, in metres, to hold it at
    /// one point; how near two climbers' may be; and, two climbers' holds passing each other along
    /// the rope, how much rope between them it gives at the most, in metres, and how fast that comes
    /// in, in metres a second.</summary>
    private const double Together = 0.01;
    private const double Gap = 0.001;
    private const double Passing = 1;
    private const double Closing = 0.4;

    /// <summary>How far a device's middle is from the rope it's on, in metres: it rests on the
    /// ground no nearer.</summary>
    private const double Device = 0.012;

    /// <summary>How far a held end may go in a frame, in metres, before the rope is laid afresh from
    /// it: its climber put somewhere else, or out of a tent.</summary>
    private const double Jump = 1;

    /// <summary>How little its points may move, in metres, and for how many seconds, for it to doze.</summary>
    private const double Quiet = 0.006;
    private const double QuietFor = 0.5;

    /// <summary>How near the ground a point must be, in metres past the rope's thickness, to lie on it.</summary>
    private const double Lying = 0.002;

    /// <summary>How much nearer than its length a rope's held ends must be for it to hang: nearer
    /// than this, they pull it straight, and it's laid straight between them.</summary>
    private const double Taut = 0.004;

    /// <summary>Gravity, in metres a second a second.</summary>
    private const double Gravity = 9.81;

    /// <summary>The most holds a rope takes at once.</summary>
    private const int MostHolds = 12;

    /// <summary>How much longer than its length a piece of it may be after a frame, in metres,
    /// before the rope is taken for torn: no pull it can take stretches a piece so far, and only
    /// steps gone wrong leave one so, its points flung across the glacier (#391).</summary>
    private const double Torn = 1;

    private readonly RopeMake _make;
    private readonly bool[] _heldEnds;

    /// <summary>Its ends, where they're held this frame, and at the last.</summary>
    private readonly V3[] _ends = new V3[2];
    private readonly V3[] _lastEnds = new V3[2];

    /// <summary>Each point where it is, where it was as the step began, and its way, in metres a second.</summary>
    private readonly double[] _now;
    private readonly double[] _was;
    private readonly double[] _ways;
    private readonly double[] _bent;

    /// <summary>The kilograms hanging on each point this frame, and each point's share of the push a
    /// pull gives it (1 for a bare point, less for one a device weighs on, 0 for a held end).</summary>
    private readonly float[] _weights;
    private readonly double[] _giving;

    /// <summary>Which points the ground's grip held where they were in the step, as snow holds a rope
    /// lying on it: they give to a pull along the rope only so much (<see cref="Stuck"/>).</summary>
    private readonly bool[] _stuck;
    private bool _weighed;

    /// <summary>The holds this frame, in the order they came, and as many as there were at the last.</summary>
    private readonly List<RopeHold> _holds = [];
    private int _holding;
    private int _held;

    /// <summary>The points put into its chain where holds held it, at the last step, along it.</summary>
    private readonly List<ChainNode> _nodes = [];
    private int _noded;

    /// <summary>The chain the length is held on: its points, with those put in for the holds, and
    /// how many; each one's share of a pull (0 held); each piece's length; and which of the rope's
    /// own points each is (−1 and less, a node put in).</summary>
    private readonly double[] _chain;
    private int _links;

    /// <summary>How much of the frame a step is.</summary>
    private double _stepShare = 1;
    private readonly double[] _chainGiving;
    private readonly double[] _rests;
    private readonly int[] _owner;
    private readonly RopeLength _lengths;

    /// <summary>Which of its pieces are bent over an edge, and where, after the last step.</summary>
    private readonly float[] _lips;
    private readonly bool[] _lipped;
    private readonly LipTouch _touch = new();

    /// <summary>The wind this frame, level, newtons a metre, and the time it blows at.</summary>
    private V3 _wind;
    private double _windTime;
    private bool _enabled = true;

    /// <summary>Whether it's dozing, lying still; how long it's lain still, and where its points
    /// were as it began to; and whether something held it, weighed on it or moved an end of it
    /// this frame.</summary>
    private bool _dozing;
    private double _quiet;
    private readonly float[] _lying;

    /// <summary>Where its points were after the last frame it lay whole, and how many times it's
    /// been found torn and laid back there (<see cref="Torn"/>).</summary>
    private readonly double[] _whole;
    private int _mended;
    private bool _stirred;

    public SoftRope(RopeMake make)
    {
        _make = make;
        _heldEnds = [make.HeldFirst, make.HeldLast];
        Count = CountFor(make.Length, make.Spacing);
        Length = make.Length;
        Spacing = make.Length / (Count - 1);
        Points = Along(make.Laid, Count);
        _now = Doubles(Points);
        _was = Doubles(Points);
        _ways = new double[Count * 3];
        _bent = new double[Count * 3];
        _weights = new float[Count];
        _giving = new double[Count];
        Array.Fill(_giving, 1);
        _stuck = new bool[Count];
        if (make.HeldFirst)
        {
            _giving[0] = 0;
        }
        if (make.HeldLast)
        {
            _giving[Count - 1] = 0;
        }
        _lying = (float[])Points.Clone();
        _whole = Doubles(Points);
        var capacity = Count + MostHolds;
        _chain = new double[capacity * 3];
        _chainGiving = new double[capacity];
        _rests = new double[capacity];
        _owner = new int[capacity];
        _lengths = new RopeLength(capacity);
        _lips = new float[(Count - 1) * 3];
        _lipped = new bool[Count - 1];
        _ends[0] = PointAt(0);
        _ends[1] = PointAt(Count - 1);
        _lastEnds[0] = _ends[0];
        _lastEnds[1] = _ends[1];
    }

    /// <summary>How many points it has.</summary>
    public int Count { get; }

    /// <summary>How far apart its points are, in metres, along it.</summary>
    public double Spacing { get; }

    /// <summary>How long it is, end to end, in metres.</summary>
    public double Length { get; }

    /// <summary>Where each point is after the last frame, in the world: x, y and z each, in 32-bit
    /// floats, as today's game keeps them.</summary>
    public float[] Points { get; }

    /// <summary>How many points a rope <paramref name="length"/> metres long has, about
    /// <paramref name="spacing"/> apart: two at least.</summary>
    public static int CountFor(double length, double spacing) => Math.Max((int)JsMath.Round(length / spacing), 1) + 1;

    /// <summary>Whether it's asleep, lying still: its points haven't moved since it fell asleep.</summary>
    public bool Asleep => !_enabled || _dozing;

    /// <summary>Whether its physics runs: off, far from the player, it stays as it lies.</summary>
    public bool Live
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>How many times it's been found torn after a frame and laid back where it last lay
    /// whole (<see cref="Torn"/>): never, while its steps are sound.</summary>
    public int Mends => _mended;

    /// <summary>Where an end is held this frame, a cowstail's at the harness or at its device.</summary>
    public void End(int which, V3 at) => _ends[which] = at;

    /// <summary>Where an end is held.</summary>
    public V3 EndAt(int which) => _ends[which];

    /// <summary>
    /// Holds the rope <paramref name="param"/> metres along it at <paramref name="wanted"/> this
    /// frame: the point it goes through, which is returned. That's <paramref name="wanted"/>, but no
    /// further from where the rope is there than a hand could move it in a frame, and as far from
    /// each anchor as the rope between them reaches, at the most.
    /// </summary>
    public V3 Hold(double param, V3 wanted, int owner = 0)
    {
        var at = Clamped(param);
        var here = Point(at);
        var into = wanted;
        var far = into.DistanceTo(here);
        if (far > MostPull)
        {
            into = (into - here) * (MostPull / far) + here;
        }
        into = WithinAnchors(into, at);
        var hold = Next(at, false, 0);
        hold.At = into;
        hold.Owner = owner;
        return into;
    }

    /// <summary>How near the rope <paramref name="param"/> metres along it can come to
    /// <paramref name="wanted"/>, as far from each held end as the rope between them reaches (as
    /// <see cref="Hold"/> takes it there, but at once and holding nothing): where a hand can't
    /// lift a taut line to itself, the line lets it come no nearer (#455).</summary>
    public V3 Reachable(double param, V3 wanted) => WithinAnchors(wanted, Clamped(param));

    /// <summary>
    /// Ties the rope <paramref name="param"/> metres along it within <paramref name="reach"/> of
    /// <paramref name="from"/> this frame, as a cowstail ties a device on the rope to a harness:
    /// where the rope hangs nearer, it's let be, the device riding it, <paramref name="kilos"/>
    /// heavy; where it would hang further, the device holds it at the cowstail's reach, the rope
    /// running through it.
    /// </summary>
    public void Tether(double param, V3 from, double reach, double kilos, int owner = 0)
    {
        var at = Clamped(param);
        var hold = Next(at, true, reach);
        hold.At = from;
        hold.Kilos = kilos;
        hold.Owner = owner;
    }

    /// <summary>Hangs <paramref name="kilos"/> on the rope <paramref name="param"/> metres along it
    /// this frame: a device on it, its weight shared by the points either side.</summary>
    public void Weigh(double param, double kilos)
    {
        if (kilos <= 0)
        {
            return;
        }
        var (index, share) = IndexOf(param);
        _weights[index] = (float)(_weights[index] + kilos * (1 - share));
        _weights[index + 1] = (float)(_weights[index + 1] + kilos * share);
        _weighed = true;
    }

    /// <summary>Wakes it to move again: a gust has risen, or something holds it, or has let go of it.</summary>
    public void Wake()
    {
        _quiet = 0;
        _dozing = false;
    }

    /// <summary>
    /// A frame, <paramref name="seconds"/> long, in <paramref name="steps"/> steps: the ends where
    /// they're held, each hold coming to where it holds the rope through the steps; the wind
    /// (<paramref name="way"/>, level, newtons a metre, at <paramref name="time"/> seconds) and the
    /// weights on it pushing on it; and the rope on <paramref name="ground"/>. A rope something
    /// stirred wakes, and one lying still long enough dozes.
    /// </summary>
    public void Frame(double seconds, int steps, V3 way, double time, RopeGround? ground)
    {
        if (!_enabled)
        {
            Forget();
            return;
        }
        var moved = DistanceSquared(_ends[0], _lastEnds[0]) > 1e-10 || DistanceSquared(_ends[1], _lastEnds[1]) > 1e-10;
        _stirred = _holding > 0 || _held > 0 || _weighed || moved;
        if (_stirred)
        {
            Wake();
        }
        if (Jumped())
        {
            Relay();
        }
        if (!_dozing && seconds > 0 && steps > 0)
        {
            _wind = way;
            _windTime = time;
            Prepare();
            var each = seconds / steps;
            _stepShare = 1.0 / steps;
            for (var step = 0; step < steps; step += 1)
            {
                Step(each, (double)(step + 1) / steps, ground, 1);
            }
            Settle(seconds);
        }
        _lastEnds[0] = _ends[0];
        _lastEnds[1] = _ends[1];
        Forget();
    }

    /// <summary>Lets it fall from where it was laid and come to lie still,
    /// <paramref name="seconds"/> of steps <paramref name="each"/> long on no wind, slowed each step
    /// as if through water, <paramref name="kept"/> of its way a 60th of a second, so it settles
    /// where it lies rather than swing past it.</summary>
    public void Rest(double seconds, double each, double kept, RopeGround? ground)
    {
        _wind = V3.Zero;
        Prepare();
        var slowing = JsTrig.Pow(kept, each * 60);
        _stepShare = 0;
        for (var time = each; time <= seconds + 1e-9; time += each)
        {
            Step(each, 1, ground, slowing);
        }
        if (IsTorn())
        {
            Mend();
        }
        Array.Copy(_now, _whole, _now.Length);
        CopyToFloats(_now, Points);
        Array.Copy(Points, _lying, Points.Length);
        _quiet = 0;
    }

    /// <summary>Whether the piece <paramref name="piece"/> of the rope, from its point
    /// <paramref name="piece"/> to the next, is bent: over an edge of the ground, or where a hold
    /// holds it; and where, in order along it, into <paramref name="into"/>, which grows to hold
    /// them. How many bends.</summary>
    public int BentAt(int piece, List<V3> into)
    {
        var made = 0;
        var from = piece * Spacing;
        var till = from + Spacing;
        for (var index = 0; index < _noded; index += 1)
        {
            var node = _nodes[index];
            if (node.Param < from || node.Param >= till)
            {
                continue;
            }
            Put(into, made, node.At);
            made += 1;
        }
        if (made == 0 && piece >= 0 && piece < _lipped.Length && _lipped[piece])
        {
            Put(into, 0, new V3(_lips[3 * piece], _lips[3 * piece + 1], _lips[3 * piece + 2]));
            made = 1;
        }
        return made;
    }

    /// <summary>The point of the rope <paramref name="param"/> metres along it, between its points:
    /// through where a hold held it, if one did between them.</summary>
    public V3 Point(double param)
    {
        var (index, share) = IndexOf(param);
        var a = 3 * index;
        // The two points either side of it along the rope, its own or those the holds put in.
        var fromParam = index * Spacing;
        var tillParam = fromParam + Spacing;
        var from = new V3(Points[a], Points[a + 1], Points[a + 2]);
        var till = new V3(Points[a + 3], Points[a + 4], Points[a + 5]);
        var at = Math.Min(Math.Max(param, 0), Length);
        for (var index2 = 0; index2 < _noded; index2 += 1)
        {
            var node = _nodes[index2];
            var on = node.Param;
            if (on <= at && on > fromParam && on < tillParam)
            {
                fromParam = on;
                from = node.At;
            }
            else if (on > at && on < tillParam && on >= fromParam)
            {
                tillParam = on;
                till = node.At;
            }
        }
        var span = tillParam - fromParam;
        var t = span > 1e-9 ? Math.Min(Math.Max((at - fromParam) / span, 0), 1) : share;
        return from.Lerp(till, t);
    }

    /// <summary>The way along the rope <paramref name="param"/> metres along it, towards its last
    /// end: from the point before to the point after the piece it's on, so it turns smoothly.</summary>
    public V3 Ahead(double param)
    {
        var (index, _) = IndexOf(param);
        var before = Math.Max(index - 1, 0);
        var after = Math.Min(index + 2, Count - 1);
        var into = new V3(
            (double)Points[3 * after] - Points[3 * before],
            (double)Points[3 * after + 1] - Points[3 * before + 1],
            (double)Points[3 * after + 2] - Points[3 * before + 2]);
        return into.LengthSquared > 1e-12 ? into.Normalized() : new V3(0, 0, -1);
    }

    /// <summary>How far along the rope its point nearest <paramref name="to"/> is, in metres, looking
    /// from <paramref name="from"/> metres along it to <paramref name="till"/>.</summary>
    public double Nearest(V3 to, double from = 0, double? till = null)
    {
        var upTo = till ?? Length;
        var first = Math.Max((int)Math.Floor(from / Spacing), 0);
        var last = Math.Min((int)Math.Ceiling(upTo / Spacing), Count - 1);
        var best = double.PositiveInfinity;
        var found = from;
        for (var index = first; index < last; index += 1)
        {
            double ax = Points[3 * index];
            double ay = Points[3 * index + 1];
            double az = Points[3 * index + 2];
            var bx = Points[3 * index + 3] - ax;
            var by = Points[3 * index + 4] - ay;
            var bz = Points[3 * index + 5] - az;
            var length = bx * bx + by * by + bz * bz;
            var share = length < 1e-12 ? 0 : Math.Min(Math.Max(((to.X - ax) * bx + (to.Y - ay) * by + (to.Z - az) * bz) / length, 0), 1);
            var dx = ax + bx * share - to.X;
            var dy = ay + by * share - to.Y;
            var dz = az + bz * share - to.Z;
            var far = dx * dx + dy * dy + dz * dz;
            if (far < best)
            {
                best = far;
                found = (index + share) * Spacing;
            }
        }
        return Math.Min(Math.Max(found, from), upTo);
    }

    /// <summary>Before the frame's steps: each point's share of a pull, as the weights on it have
    /// it; and each hold coming from where it held the rope at the last frame, if it's the same
    /// hold, or else from where the rope is: a device new on it put on it there, still. A hold gone
    /// along the rope since the last frame comes from where the rope it holds now was then: a device
    /// slides along a rope, and the rope stays where it lies.</summary>
    private void Prepare()
    {
        var own = _make.Kilos * Spacing;
        for (var point = 0; point < Count; point += 1)
        {
            var end = (point == 0 && _make.HeldFirst) || (point == Count - 1 && _make.HeldLast);
            _giving[point] = end ? 0 : own / (own + _weights[point]);
        }
        for (var index = 0; index < _holding; index += 1)
        {
            var hold = _holds[index];
            if (hold.Was)
            {
                if (Math.Abs(hold.Param - hold.LastParam) > 1e-7)
                {
                    var was = Point(hold.LastParam);
                    var shift = Point(hold.Param) - was;
                    if (hold.Tethered)
                    {
                        hold.Device += shift;
                    }
                    else
                    {
                        hold.From += shift;
                    }
                }
                continue;
            }
            hold.From = hold.Tethered ? hold.At : Point(hold.Param);
            if (hold.Tethered && !hold.Placed)
            {
                hold.Device = Point(hold.Param);
                hold.Moving = V3.Zero;
                hold.Placed = true;
            }
        }
    }

    /// <summary>
    /// One step, <paramref name="seconds"/> long, <paramref name="share"/> of the way through the
    /// frame: each free point on as fast as it went, pulled by gravity, the wind and what hangs on
    /// it, and slowed by the air, <paramref name="slowing"/> more; its ends and its holds where they
    /// are that far through the frame; then the ground's touches, the holds, the lips and the rope's
    /// length; and each point's way, from where it went.
    /// </summary>
    private void Step(double seconds, double share, RopeGround? ground, double slowing)
    {
        var air = JsTrig.Exp(-_make.Damping * seconds) * slowing;
        var gravity = Gravity * seconds;
        Array.Copy(_now, _was, _now.Length);
        var blowing = _wind.LengthSquared > 1e-9;
        var own = _make.Kilos * Spacing;
        for (var point = 0; point < Count; point += 1)
        {
            if (_giving[point] == 0)
            {
                continue;
            }
            var p = 3 * point;
            var vx = _ways[p] * air;
            var vy = (_ways[p + 1] - gravity) * air;
            var vz = _ways[p + 2] * air;
            if (blowing)
            {
                // The wind's push on its share of the rope, on it and what hangs on it.
                var mass = own + _weights[point];
                var push = Blow(point);
                vx += push.X * seconds / mass;
                vy += push.Y * seconds / mass;
                vz += push.Z * seconds / mass;
            }
            _ways[p] = vx;
            _ways[p + 1] = vy;
            _ways[p + 2] = vz;
            _now[p] = _now[p] + vx * seconds;
            _now[p + 1] = _now[p + 1] + vy * seconds;
            _now[p + 2] = _now[p + 2] + vz * seconds;
        }
        for (var which = 0; which < 2; which += 1)
        {
            if (_heldEnds[which])
            {
                var at = which == 0 ? 0 : 3 * (Count - 1);
                var end = _lastEnds[which].Lerp(_ends[which], share);
                _now[at] = end.X;
                _now[at + 1] = end.Y;
                _now[at + 2] = end.Z;
            }
        }
        var under = _make.Touches ? ground : null;
        if (under is not null)
        {
            OnGround(under, true);
        }
        if (_make.Bend > 0)
        {
            Stiffen(seconds);
        }
        if (Straight())
        {
            LayStraight();
        }
        else
        {
            PlaceNodes(seconds, share, air, under);
            ChainUp();
            if (under is not null)
            {
                OverLips(under);
            }
            _lengths.Solve(_chain, _chainGiving, _rests, _links);
            if (Tie(seconds, share, _stepShare))
            {
                _lengths.Solve(_chain, _chainGiving, _rests, _links);
            }
            Unchain(seconds);
        }
        if (under is not null)
        {
            OnGround(under, false);
        }
        for (var point = 0; point < Count; point += 1)
        {
            var p = 3 * point;
            _ways[p] = (_now[p] - _was[p]) / seconds;
            _ways[p + 1] = (_now[p + 1] - _was[p + 1]) / seconds;
            _ways[p + 2] = (_now[p + 2] - _was[p + 2]) / seconds;
        }
        Rub(seconds);
    }

    /// <summary>
    /// Each point in the ground, or nearer it than the rope's thickness, pushed out of it, the way
    /// out nearest it; and, <paramref name="gripping"/>, held where it was by the ground's grip as
    /// far as the push lets it, as snow and ice hold a rope: the harder it's pressed into it, the
    /// harder. A point that slid along it in the step less than its grip holds goes back to where it
    /// was; one that slid further, that much less far.
    /// </summary>
    private void OnGround(RopeGround ground, bool gripping)
    {
        if (gripping)
        {
            Array.Clear(_stuck);
        }
        for (var point = 0; point < Count; point += 1)
        {
            if (_giving[point] == 0)
            {
                continue;
            }
            var p = 3 * point;
            var y = _now[p + 1];
            var z = _now[p + 2];
            var above = ground.Above(y, z, out var outY, out var outZ);
            if (above >= _make.Radius + (gripping ? Lying : 0))
            {
                continue;
            }
            var into = Math.Max(_make.Radius - above, 0);
            _now[p + 1] = y + outY * into;
            _now[p + 2] = z + outZ * into;
            if (!gripping)
            {
                continue;
            }
            // How far it slid along the ground in the step: its move, less what's into it or out.
            var dx = _now[p] - _was[p];
            var dy = _now[p + 1] - _was[p + 1];
            var dz = _now[p + 2] - _was[p + 2];
            var off = dy * outY + dz * outZ;
            dy -= off * outY;
            dz -= off * outZ;
            var slid = Js.Hypot(dx, dy, dz);
            // Its grip, as hard as it was pressed into the ground in the step.
            var pressed = into;
            if (slid <= Grip * pressed)
            {
                _stuck[point] = true;
            }
            if (slid < 1e-12)
            {
                continue;
            }
            var back = slid <= Grip * pressed ? 1 : Math.Min(Sliding * pressed / slid, 1);
            _now[p] = _now[p] - dx * back;
            _now[p + 1] = _now[p + 1] - dy * back;
            _now[p + 2] = _now[p + 2] - dz * back;
        }
    }

    /// <summary>A bend in it springing back, as stiff as it is: each point brought a little towards
    /// the middle of its neighbours.</summary>
    private void Stiffen(double seconds)
    {
        var spring = 2 * Math.PI * _make.Bend * seconds;
        var pull = Math.Min(spring * spring, 0.5);
        Array.Copy(_now, _bent, _now.Length);
        for (var point = 1; point < Count - 1; point += 1)
        {
            var give = _giving[point];
            if (give == 0)
            {
                continue;
            }
            var p = 3 * point;
            for (var axis = 0; axis < 3; axis += 1)
            {
                var middle = (_bent[p - 3 + axis] + _bent[p + 3 + axis]) / 2;
                _now[p + axis] = _bent[p + axis] + (middle - _bent[p + axis]) * pull * give;
            }
        }
    }

    /// <summary>Whether both its ends are held as far apart as it's long, or nearly, and nothing
    /// else holds it: pulled straight.</summary>
    private bool Straight()
    {
        if (!_make.HeldFirst || !_make.HeldLast || _holding > 0)
        {
            return false;
        }
        var last = 3 * (Count - 1);
        var apart = Js.Hypot(_now[last] - _now[0], _now[last + 1] - _now[1], _now[last + 2] - _now[2]);
        return apart >= Length * (1 - Taut);
    }

    /// <summary>Its points laid evenly along the straight line between its ends.</summary>
    private void LayStraight()
    {
        var last = 3 * (Count - 1);
        for (var point = 1; point < Count - 1; point += 1)
        {
            var t = (double)point / (Count - 1);
            for (var axis = 0; axis < 3; axis += 1)
            {
                _now[3 * point + axis] = _now[axis] + (_now[last + axis] - _now[axis]) * t;
            }
        }
        _noded = 0;
    }

    /// <summary>
    /// Where the holds hold the rope this step, <paramref name="seconds"/> long,
    /// <paramref name="share"/> of the way through the frame, as nodes in order along it: a hand's or
    /// a pinned device's, held where it is that far through the frame; a device on a cowstail, a
    /// weight of its own, on as fast as it went, pulled by gravity, slowed by the
    /// <paramref name="air"/>, and out of the <paramref name="ground"/>, going where the rope takes
    /// it. Two at one point of the rope are one node, held if either is.
    /// </summary>
    private void PlaceNodes(double seconds, double share, double air, RopeGround? ground)
    {
        var own = _make.Kilos * Spacing;
        var used = 0;
        for (var index = 0; index < _holding && used < MostHolds; index += 1)
        {
            var hold = _holds[index];
            if (used == _nodes.Count)
            {
                _nodes.Add(new ChainNode());
            }
            var node = _nodes[used];
            node.Param = hold.Param;
            node.Owner = hold.Owner;
            node.Holds.Clear();
            node.Holds.Add(index);
            node.Taut = false;
            node.Pulling = 0;
            if (hold.Tethered)
            {
                hold.Before = hold.Device;
                var moving = hold.Moving;
                moving = new V3(moving.X, moving.Y - Gravity * seconds, moving.Z) * air;
                hold.Moving = moving;
                var device = hold.Device + moving * seconds;
                if (ground is not null)
                {
                    var above = ground.Above(device.Y, device.Z, out var outY, out var outZ);
                    if (above < Device)
                    {
                        device += new V3(0, outY, outZ) * (Device - above);
                    }
                }
                hold.Device = device;
                node.At = device;
                node.Held = false;
                node.Giving = own / (own + Math.Max(hold.Kilos, 1e-3));
            }
            else
            {
                node.At = hold.From.Lerp(hold.At, share);
                node.Held = true;
                node.Giving = 0;
            }
            used += 1;
        }
        // In order along the rope: few, so one by one.
        for (var index = 1; index < used; index += 1)
        {
            var node = _nodes[index];
            var at = index - 1;
            while (at >= 0 && _nodes[at].Param > node.Param)
            {
                _nodes[at + 1] = _nodes[at];
                at -= 1;
            }
            _nodes[at + 1] = node;
        }
        // One climber's two at one point, one: held where the held one has it, or, both free,
        // between them.
        var kept = 0;
        for (var index = 0; index < used; index += 1)
        {
            var node = _nodes[index];
            var last = kept > 0 ? _nodes[kept - 1] : null;
            if (last is not null && last.Owner == node.Owner && node.Param - last.Param < Together)
            {
                if (node.Held && !last.Held)
                {
                    last.At = node.At;
                    last.Held = true;
                    last.Giving = 0;
                }
                else if (!node.Held && !last.Held)
                {
                    last.At = last.At.Lerp(node.At, 0.5);
                    last.Giving = 1 / (1 / Math.Max(last.Giving, 1e-6) + 1 / Math.Max(node.Giving, 1e-6));
                }
                last.Holds.AddRange(node.Holds);
                continue;
            }
            _nodes[index] = _nodes[kept];
            _nodes[kept] = node;
            kept += 1;
        }
        _noded = kept;
        // Each a hair along the rope from the one before, at least; and the rope between them: as
        // much as there is, but between two climbers' holds as far as they are apart, if further,
        // coming in as a rope runs through a device: so one passing another along the rope doesn't
        // snap the rope between them.
        var closing = Closing * seconds;
        for (var index = 0; index < kept; index += 1)
        {
            var node = _nodes[index];
            node.Start = node.At;
            if (index == 0)
            {
                node.Apart = node.Param;
                continue;
            }
            var last = _nodes[index - 1];
            node.Param = Math.Max(node.Param, last.Param + Gap);
            var along = node.Param - last.Param;
            node.Apart = last.Owner == node.Owner
                ? along
                : Math.Max(along, Math.Min(node.At.DistanceTo(last.At) - closing, Passing));
        }
        Reachable(false);
    }

    /// <summary>Its chain for the step: its own points, and the nodes put in between them, in order
    /// along it, each piece as long as the rope between its ends.</summary>
    private void ChainUp()
    {
        var link = 0;
        var next = 0;
        var used = _noded;
        for (var point = 0; point < Count; point += 1)
        {
            var param = point * Spacing;
            while (next < used && _nodes[next].Param <= param)
            {
                link = Link(link, next);
                next += 1;
            }
            var c = 3 * link;
            var p = 3 * point;
            _chain[c] = _now[p];
            _chain[c + 1] = _now[p + 1];
            _chain[c + 2] = _now[p + 2];
            _chainGiving[link] = _giving[point] * (_stuck[point] ? Stuck : 1);
            _owner[link] = point;
            link += 1;
        }
        while (next < used)
        {
            link = Link(link, next);
            next += 1;
        }
        _links = link;
        for (var piece = 0; piece < link - 1; piece += 1)
        {
            _rests[piece] = Math.Max(ParamOf(piece + 1) - ParamOf(piece), 1e-6);
        }
        // Between two climbers' holds come nearer along the rope than they are apart, the rope
        // between them as long as they're apart.
        for (var index = 1; index < used; index += 1)
        {
            var node = _nodes[index];
            var last = _nodes[index - 1];
            var along = node.Param - last.Param;
            if (node.Apart <= along + 1e-9 || along <= 0)
            {
                continue;
            }
            var stretch = node.Apart / along;
            for (var piece = last.Link; piece < node.Link; piece += 1)
            {
                _rests[piece] = _rests[piece] * stretch;
            }
        }
    }

    /// <summary>The node <paramref name="index"/> put into the chain at <paramref name="link"/>; the next link.</summary>
    private int Link(int link, int index)
    {
        var node = _nodes[index];
        var c = 3 * link;
        _chain[c] = node.At.X;
        _chain[c + 1] = node.At.Y;
        _chain[c + 2] = node.At.Z;
        _chainGiving[link] = node.Held ? 0 : node.Giving;
        _owner[link] = -1 - index;
        node.Link = link;
        return link + 1;
    }

    /// <summary>How far along the rope the chain's link <paramref name="link"/> is, in metres.</summary>
    private double ParamOf(int link)
    {
        var owned = _owner[link];
        return owned >= 0 ? owned * Spacing : _nodes[-1 - owned].Param;
    }

    /// <summary>
    /// After the chain's first solve, <paramref name="seconds"/> into the step: each device's
    /// cowstail brought taut where the rope took the device further from the harness than it
    /// reaches, no faster than a cowstail comes taut, and the device held there for the second; each
    /// within reach of all the harnesses tied to it, if it can be, where they are
    /// <paramref name="share"/> of the way through the frame. Whether any was.
    /// </summary>
    private bool Tie(double seconds, double share, double step)
    {
        var any = false;
        var most = MostSpeed * seconds;
        for (var index = 0; index < _noded; index += 1)
        {
            var node = _nodes[index];
            if (node.Held)
            {
                continue;
            }
            var c = 3 * node.Link;
            var solved = new V3(_chain[c], _chain[c + 1], _chain[c + 2]);
            node.Solved = solved;
            node.At = solved;
            var pulled = false;
            for (var pass = 0; pass < ReachPasses; pass += 1)
            {
                foreach (var at in node.Holds)
                {
                    var hold = _holds[at];
                    if (!hold.Tethered)
                    {
                        continue;
                    }
                    var anchor = hold.From.Lerp(hold.At, share);
                    var (point, was) = Within(node.At, anchor, hold.Reach);
                    node.At = point;
                    pulled = was || pulled;
                }
            }
            if (!pulled)
            {
                continue;
            }
            node.Taut = true;
            // The cowstails that hold it, taut: those it's at the reach of.
            foreach (var at in node.Holds)
            {
                var hold = _holds[at];
                if (!hold.Tethered)
                {
                    continue;
                }
                var anchor = hold.From.Lerp(hold.At, share);
                if (node.At.DistanceTo(anchor) < hold.Reach * (1 - Short))
                {
                    continue;
                }
                Put(node.Anchors, node.Pulling, anchor);
                Put(node.AnchorsWas, node.Pulling, hold.From.Lerp(hold.At, share - step));
                node.Pulling += 1;
            }
            // Brought in no faster than a cowstail comes taut.
            var moved = node.At.DistanceTo(solved);
            if (moved > most)
            {
                node.At = (node.At - solved) * (most / moved) + solved;
            }
            node.Held = true;
            any = true;
        }
        if (!any)
        {
            return false;
        }
        Reachable(true);
        for (var index = 0; index < _noded; index += 1)
        {
            var node = _nodes[index];
            if (!node.Held)
            {
                continue;
            }
            var c = 3 * node.Link;
            _chain[c] = node.At.X;
            _chain[c + 1] = node.At.Y;
            _chain[c + 2] = node.At.Z;
            _chainGiving[node.Link] = 0;
        }
        return true;
    }

    /// <summary>The rope's own points where the chain left them, and each device where its node is,
    /// its way from where it went in the step, <paramref name="seconds"/> long.</summary>
    private void Unchain(double seconds)
    {
        for (var link = 0; link < _links; link += 1)
        {
            var point = _owner[link];
            var c = 3 * link;
            if (point >= 0)
            {
                var p = 3 * point;
                _now[p] = _chain[c];
                _now[p + 1] = _chain[c + 1];
                _now[p + 2] = _chain[c + 2];
                continue;
            }
            var node = _nodes[-1 - point];
            node.At = new V3(_chain[c], _chain[c + 1], _chain[c + 2]);
            foreach (var at in node.Holds)
            {
                var hold = _holds[at];
                if (!hold.Tethered)
                {
                    continue;
                }
                hold.Device = node.At;
                // Pulled taut, its way is where the rope took it, less what its cowstails didn't let
                // it go: where they brought it is no way of its own, so a cowstail coming taut
                // doesn't fling it on.
                var moving = Js.Divide((node.Taut ? node.Solved : node.At) - hold.Before, seconds);
                if (node.Taut)
                {
                    moving = Slack(node, moving, seconds);
                }
                hold.Moving = moving;
            }
        }
    }

    /// <summary>A device's way <paramref name="moving"/>, its cowstails pulled taut at
    /// <paramref name="node"/>, the step <paramref name="seconds"/> long: no faster away from a
    /// harness than the harness goes, nor towards it, so the device goes on as each harness goes,
    /// that way, and as it likes across.</summary>
    private static V3 Slack(ChainNode node, V3 moving, double seconds)
    {
        for (var pass = 0; pass < ReachPasses; pass += 1)
        {
            for (var index = 0; index < node.Pulling; index += 1)
            {
                var anchor = node.Anchors[index];
                var was = node.AnchorsWas[index];
                var toward = anchor - node.At;
                var far = toward.Length;
                if (far < 1e-9)
                {
                    continue;
                }
                toward = Js.Divide(toward, far);
                var harness = Js.Divide(anchor - was, seconds);
                moving += toward * (harness.Dot(toward) - moving.Dot(toward));
            }
        }
        return moving;
    }

    /// <summary>
    /// The held nodes (<paramref name="held"/>, or all) no further from the anchors, and from the
    /// held nodes either side of them, than the rope between them reaches: nearer by a hair, so the
    /// rope between is never pulled tighter than straight. Two devices give way to each other alike;
    /// a hand or a pinned device holds its point, and a device gives way to it.
    /// </summary>
    private void Reachable(bool held)
    {
        const double reachShare = 1 - Short;
        bool Pinned(ChainNode node)
        {
            foreach (var at in node.Holds)
            {
                if (at < _holds.Count && !_holds[at].Tethered)
                {
                    return true;
                }
            }
            return false;
        }
        for (var pass = 0; pass < ReachPasses; pass += 1)
        {
            ChainNode? before = null;
            for (var index = 0; index < _noded; index += 1)
            {
                var node = _nodes[index];
                if (held && !node.Held)
                {
                    continue;
                }
                if (before is not null)
                {
                    var reach = Math.Max(Between(before, node) * reachShare, 0);
                    var far = node.At.DistanceTo(before.At);
                    if (far > reach && far > 1e-9)
                    {
                        var mine = Pinned(node);
                        var theirs = Pinned(before);
                        var giving = mine == theirs ? 0.5 : mine ? 0 : 1;
                        var gap = (node.At - before.At) * ((far - reach) / far);
                        node.At += gap * -giving;
                        before.At += gap * (1 - giving);
                    }
                }
                if (_make.HeldFirst)
                {
                    node.At = Within(node.At, _ends[0], node.Param * reachShare).Point;
                }
                if (_make.HeldLast)
                {
                    node.At = Within(node.At, _ends[1], (Length - node.Param) * reachShare).Point;
                }
                before = node;
            }
        }
    }

    /// <summary>How much rope is between two of its nodes this step, the one
    /// <paramref name="before"/> the other, in metres: as <c>Apart</c> says between each two in a
    /// row from the one to the other.</summary>
    private double Between(ChainNode before, ChainNode node)
    {
        var rope = 0.0;
        for (var index = _nodes.IndexOf(node); index > 0; index -= 1)
        {
            var here = _nodes[index];
            var last = _nodes[index - 1];
            rope += Math.Max(here.Apart, here.Param - last.Param);
            if (ReferenceEquals(last, before))
            {
                return rope;
            }
        }
        return node.Param - before.Param;
    }

    /// <summary>Each piece of its chain that cuts across a lip of the ground bent over its edge, a
    /// rope's thickness out of it, for its length to go round it; the others straight. And, for
    /// drawing it, the rope's own pieces bent so.</summary>
    private void OverLips(RopeGround ground)
    {
        _lengths.Straighten();
        Array.Clear(_lipped);
        for (var piece = 0; piece < _links - 1; piece += 1)
        {
            var a = 3 * piece;
            var b = a + 3;
            if (!ground.Lip(_chain[a + 1], _chain[a + 2], _chain[b + 1], _chain[b + 2], _make.Radius, _touch))
            {
                continue;
            }
            var x = _chain[a] + (_chain[b] - _chain[a]) * _touch.Share;
            var ey = _touch.Y + _touch.OutY * _make.Radius;
            var ez = _touch.Z + _touch.OutZ * _make.Radius;
            _lengths.Bend(piece, x, ey, ez);
            var own = (int)Math.Floor(ParamOf(piece) / Spacing + 1e-6);
            if (own >= 0 && own < Count - 1 && _owner[piece] >= 0)
            {
                _lipped[own] = true;
                _lips[3 * own] = (float)x;
                _lips[3 * own + 1] = (float)ey;
                _lips[3 * own + 2] = (float)ez;
            }
        }
    }

    /// <summary>Its fibres rubbing: each point's way brought a little towards its neighbours', so a
    /// tremble along it dies at once, the rope as a whole swinging on.</summary>
    private void Rub(double seconds)
    {
        var share = 0.5 * (1 - JsTrig.Exp(-Rubbing * seconds));
        for (var axis = 0; axis < 3; axis += 1)
        {
            var before = _ways[axis];
            for (var point = 1; point < Count - 1; point += 1)
            {
                var p = 3 * point + axis;
                var here = _ways[p];
                if (_giving[point] > 0)
                {
                    var middle = (before + _ways[p + 3]) / 2;
                    _ways[p] = here + (middle - here) * share;
                }
                before = here;
            }
        }
    }

    /// <summary>After the frame's steps, <paramref name="seconds"/> long: its points where the steps
    /// left them; and, lying still long enough with nothing stirring it, it dozes.</summary>
    private void Settle(double seconds)
    {
        if (IsTorn())
        {
            Mend();
        }
        Array.Copy(_now, _whole, _now.Length);
        CopyToFloats(_now, Points);
        var moved = 0.0;
        for (var index = 0; index < Points.Length; index += 1)
        {
            moved = Math.Max(moved, Math.Abs((double)Points[index] - _lying[index]));
        }
        if (moved > Quiet || _stirred)
        {
            Array.Copy(Points, _lying, Points.Length);
            _quiet = 0;
        }
        else
        {
            _quiet += seconds;
        }
        if (_quiet >= QuietFor)
        {
            _dozing = true;
            Array.Clear(_ways);
        }
    }

    /// <summary>Whether a piece of it is further from its length than any pull takes it
    /// (<see cref="Torn"/>), or lost altogether: its steps gone wrong.</summary>
    private bool IsTorn()
    {
        var most = (Spacing + Torn) * (Spacing + Torn);
        for (var point = 1; point < Count; point += 1)
        {
            var p = 3 * point;
            var dx = _now[p] - _now[p - 3];
            var dy = _now[p + 1] - _now[p - 2];
            var dz = _now[p + 2] - _now[p - 1];
            var far = dx * dx + dy * dy + dz * dz;
            if (!(far <= most))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Torn, it's laid back where it last lay whole, still, nothing put into its chain: so
    /// a step gone wrong is a frame of a rope held still, never a rope drawn across the glacier.</summary>
    private void Mend()
    {
        Array.Copy(_whole, _now, _now.Length);
        Array.Copy(_whole, _was, _was.Length);
        Array.Clear(_ways);
        _noded = 0;
        _mended += 1;
    }

    /// <summary>The frame's holds and weights done with: each hold kept as the next frame's start.</summary>
    private void Forget()
    {
        for (var index = 0; index < _holds.Count; index += 1)
        {
            var hold = _holds[index];
            hold.Was = index < _holding;
            if (hold.Was)
            {
                hold.From = hold.At;
            }
            else
            {
                hold.Placed = false;
            }
        }
        _held = _holding;
        _holding = 0;
        if (_weighed)
        {
            Array.Clear(_weights);
            _weighed = false;
        }
        if (_dozing || !_enabled)
        {
            _noded = 0;
        }
    }

    /// <summary>The next hold this frame, <paramref name="param"/> metres along it, tethered within
    /// <paramref name="reach"/> or pinned: the same hold as the last frame's in its place, if it's
    /// as far along, about.</summary>
    private RopeHold Next(double param, bool tether, double reach)
    {
        RopeHold hold;
        if (_holding >= _holds.Count)
        {
            hold = new RopeHold { Param = param, LastParam = param, Tethered = tether, Reach = reach };
            _holds.Add(hold);
        }
        else
        {
            hold = _holds[_holding];
            if (!hold.Was || hold.Tethered != tether || Math.Abs(hold.Param - param) > 2 * Spacing || _holding >= _held)
            {
                hold.Was = false;
                hold.Placed = false;
            }
        }
        hold.LastParam = hold.Was ? hold.Param : param;
        hold.Param = param;
        hold.Tethered = tether;
        hold.Reach = reach;
        _holding += 1;
        return hold;
    }

    /// <summary><paramref name="param"/> brought within the rope, a hair in from its held ends.</summary>
    private double Clamped(double param)
    {
        var least = _make.HeldFirst ? Spacing * 0.05 : 0;
        var most = _make.HeldLast ? Length - Spacing * 0.05 : Length;
        return Math.Min(Math.Max(param, least), most);
    }

    /// <summary>A point, held <paramref name="param"/> metres along the rope, brought within the
    /// rope's reach of each anchor, the one and then the other.</summary>
    private V3 WithinAnchors(V3 point, double param)
    {
        const double reachShare = 1 - Short;
        for (var pass = 0; pass < ReachPasses; pass += 1)
        {
            if (_make.HeldFirst)
            {
                point = Within(point, _ends[0], param * reachShare).Point;
            }
            if (_make.HeldLast)
            {
                point = Within(point, _ends[1], (Length - param) * reachShare).Point;
            }
        }
        return point;
    }

    private V3 PointAt(int index) => new(Points[3 * index], Points[3 * index + 1], Points[3 * index + 2]);

    /// <summary>The piece of the rope <paramref name="param"/> metres along it is on, and how far
    /// along that piece.</summary>
    private (int Index, double Share) IndexOf(double param)
    {
        var at = Math.Min(Math.Max(param / Spacing, 0), Count - 1);
        var index = Math.Min((int)Math.Floor(at), Count - 2);
        return (index, at - index);
    }

    /// <summary>The wind's push on the point <paramref name="point"/>, gusting along the rope as it
    /// does across a slope: stronger here, weaker there, and lifting it a little, as a rope flutters.</summary>
    private V3 Blow(int point)
    {
        var time = _windTime;
        var strength = _wind.Length;
        var wave = JsTrig.Sin(time * 1.9 + point * Spacing * 1.7) * 0.5 + 0.5;
        var flutter = JsTrig.Sin(time * 7.3 + point * Spacing * 5.1);
        var push = Spacing * (0.55 + 0.45 * wave);
        return new V3(_wind.X * push, strength * Spacing * 0.25 * flutter, _wind.Z * push);
    }

    /// <summary>Whether a held end has gone further from where the rope's end is than an end can be
    /// pulled in a frame.</summary>
    private bool Jumped()
    {
        var last = 3 * (Count - 1);
        for (var which = 0; which < 2; which += 1)
        {
            var at = which == 0 ? 0 : last;
            var end = _ends[which];
            var far = Js.Hypot(_now[at] - end.X, _now[at + 1] - end.Y, _now[at + 2] - end.Z);
            if (_heldEnds[which] && far > Jump)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The rope laid afresh from where its ends are held, still: hanging between them in a V as long
    /// as it is, or straight down from the one end held. Its points are as far apart as the rope's,
    /// so it doesn't spring; it swings into a curve from there.
    /// </summary>
    private void Relay()
    {
        var start = _make.HeldFirst || !_make.HeldLast ? _ends[0] : _ends[1];
        V3? to = _make.HeldFirst && _make.HeldLast ? _ends[1] : null;
        V3 bottom;
        if (to is not { } other)
        {
            bottom = start with { Y = start.Y - Length / 2 };
        }
        else
        {
            var apart = start.DistanceTo(other);
            var half = Length / 2;
            var halfApart = apart / 2;
            var drop = Math.Sqrt(Math.Max(half * half - halfApart * halfApart, 0));
            bottom = ((start + other) * 0.5) with { Y = (start.Y + other.Y) / 2 - drop };
        }
        IReadOnlyList<V3> line = to is not { } far ? [start, bottom with { Y = start.Y - Length }] : [start, bottom, far];
        var laid = Along(line, Count);
        for (var index = 0; index < Count; index += 1)
        {
            var source = !_make.HeldFirst && _make.HeldLast ? Count - 1 - index : index;
            _now[3 * index] = laid[3 * source];
            _now[3 * index + 1] = laid[3 * source + 1];
            _now[3 * index + 2] = laid[3 * source + 2];
        }
        Array.Copy(_now, _was, _now.Length);
        Array.Clear(_ways);
        Array.Copy(_now, _whole, _now.Length);
        CopyToFloats(_now, Points);
        Array.Copy(Points, _lying, Points.Length);
        _lastEnds[0] = _ends[0];
        _lastEnds[1] = _ends[1];
        foreach (var hold in _holds)
        {
            hold.Was = false;
            hold.Placed = false;
        }
        _noded = 0;
    }

    /// <summary>A point brought within <paramref name="reach"/> of <paramref name="from"/>, if it's
    /// further; and whether it was.</summary>
    private static (V3 Point, bool Moved) Within(V3 point, V3 from, double reach)
    {
        var far = point.DistanceTo(from);
        if (far > reach && far > 1e-9)
        {
            return ((point - from) * (Math.Max(reach, 0) / far) + from, true);
        }
        return (point, false);
    }

    /// <summary><paramref name="count"/> points evenly along a line of the world, x, y and z each.</summary>
    private static float[] Along(IReadOnlyList<V3> line, int count)
    {
        var points = new float[count * 3];
        var lengths = new double[Math.Max(line.Count, 1)];
        for (var index = 1; index < line.Count; index += 1)
        {
            var a = line[index - 1];
            var b = line[index];
            lengths[index] = lengths[index - 1] + Js.Hypot(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        }
        var total = lengths[^1];
        var piece = 0;
        for (var index = 0; index < count; index += 1)
        {
            var want = count > 1 ? total * index / (count - 1) : 0;
            while (piece < line.Count - 2 && lengths[piece + 1] < want)
            {
                piece += 1;
            }
            var a = line[Math.Min(piece, line.Count - 1)];
            var b = line[Math.Min(piece + 1, line.Count - 1)];
            var start = lengths[Math.Min(piece, lengths.Length - 1)];
            var end = piece + 1 < lengths.Length ? lengths[piece + 1] : start;
            var span = end - start;
            var share = span > 1e-12 ? Math.Min(Math.Max((want - start) / span, 0), 1) : 0;
            points[3 * index] = (float)(a.X + (b.X - a.X) * share);
            points[3 * index + 1] = (float)(a.Y + (b.Y - a.Y) * share);
            points[3 * index + 2] = (float)(a.Z + (b.Z - a.Z) * share);
        }
        return points;
    }

    private static double DistanceSquared(V3 a, V3 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    private static double[] Doubles(float[] values)
    {
        var doubles = new double[values.Length];
        for (var index = 0; index < values.Length; index += 1)
        {
            doubles[index] = values[index];
        }
        return doubles;
    }

    private static void CopyToFloats(double[] from, float[] into)
    {
        for (var index = 0; index < into.Length; index += 1)
        {
            into[index] = (float)from[index];
        }
    }

    private static void Put(List<V3> into, int at, V3 value)
    {
        if (at < into.Count)
        {
            into[at] = value;
        }
        else
        {
            into.Add(value);
        }
    }

    /// <summary>Where something holds a rope this frame, <c>Param</c> metres along it from its first
    /// end: a hand or a pinned device holding it at a point it goes through (<c>At</c>), coming there
    /// from where it held it at the last frame (<c>From</c>); or a device on it, <c>Kilos</c> heavy,
    /// on a cowstail tied within <c>Reach</c> of a harness (<c>At</c>, from <c>From</c>), a weight of
    /// its own on the rope that goes where the rope and its cowstail take it (<c>Device</c>, its way
    /// <c>Moving</c>).</summary>
    private sealed class RopeHold
    {
        public double Param { get; set; }

        /// <summary>How far along the rope it held it at the last frame.</summary>
        public double LastParam { get; set; }

        /// <summary>Whose it is: one climber's holds give way to each other as one; another's pass them.</summary>
        public int Owner { get; set; }

        public bool Tethered { get; set; }

        public double Reach { get; set; }

        public double Kilos { get; set; }

        public V3 At { get; set; }

        public V3 From { get; set; }

        /// <summary>Whether it held the rope at the last frame.</summary>
        public bool Was { get; set; }

        /// <summary>A device's: where it is, where it was as the step began, and its way, in metres a
        /// second; and whether it's been put on the rope yet.</summary>
        public V3 Device { get; set; }

        public V3 Before { get; set; }

        public V3 Moving { get; set; }

        public bool Placed { get; set; }
    }

    /// <summary>A point put into the rope's chain where holds hold it: how far along it; where;
    /// whether it's held where it is this step, or goes as the rope pulls it, its share of a pull
    /// <c>Giving</c>; its place in the chain; and the holds at it, by their place in the frame's holds.</summary>
    private sealed class ChainNode
    {
        public double Param { get; set; }

        public V3 At { get; set; }

        public bool Held { get; set; }

        public double Giving { get; set; }

        public int Link { get; set; }

        public List<int> Holds { get; } = [];

        /// <summary>Whether a cowstail pulled it taut this step; and how many did, and where each
        /// one's harness is, and was as the step began.</summary>
        public bool Taut { get; set; }

        public int Pulling { get; set; }

        public List<V3> Anchors { get; } = [];

        public List<V3> AnchorsWas { get; } = [];

        /// <summary>Where the rope took it this step, before a cowstail pulled it taut.</summary>
        public V3 Solved { get; set; }

        /// <summary>Whose hold it is; where it was as the step began; and how much rope is between it
        /// and the node before it this step, in metres.</summary>
        public int Owner { get; set; }

        public V3 Start { get; set; }

        public double Apart { get; set; }
    }
}
