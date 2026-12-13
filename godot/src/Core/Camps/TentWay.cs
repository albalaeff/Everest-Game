using System;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>Where the player is on their way through a tent's door.</summary>
public enum Passage
{
    Outside,
    GoingIn,
    Inside,
    ComingOut,
}

/// <summary>Where the player stands on the trail as the physics has them, the way their body
/// faces, and where their head looks: where the way in starts from and the way out ends.</summary>
public readonly record struct Standing(V3 At, double Heading, double Yaw, double Pitch);

/// <summary>The player's body while the way through a door carries it: where it is, the way it
/// faces and how it's posed.</summary>
public sealed record PassingBody(V3 At, double Heading, Stance Stance);

/// <summary>
/// The player's body as the way in or out has it this frame: where it is, the way it faces and how
/// it's posed (none: standing where the physics has it); where the head looks while the way leads
/// it (none: the player's own look); how far the door is open; how far in they are, 0 outside to 1
/// inside; the tent; where they are of its door; and how far the right hand reaches for the zip's
/// puller, while it's unzipped.
/// </summary>
public sealed record Passing(PassingBody? Body, (double Yaw, double Pitch)? Look, double Open, double Inside, TentStand? Tent, Passage Passage, double Zipping);

/// <summary>
/// The way into a tent and out of it in first person (#454, today's <c>TentWay</c>, #314), the 2D
/// picture's <c>TentEntry</c> seen through the climber's eyes. The simulation takes a climber in at
/// once; the picture shows how, in its own seconds. Going in, they turn to the tent and step to its
/// door, the right hand runs the zip down and the door swings back; they go down on their hands and
/// knees, crawl through the vestibule and the inner tent's door, turn round and sit on their mat in
/// the room's middle, facing the door, and the door falls to behind them. While the stove burns
/// they shuffle up to the door to it, and the door stands open for the fumes; after, back to their
/// seat. Coming out, they go onto their hands and knees where they sit, the door opens, they crawl
/// out, stand up at the door and step back to the trail, and the door falls to. The head looks
/// where the way goes until they're sat, or stood again; then it's the player's. One already inside
/// when the picture first sees them is sat.
/// </summary>
public sealed class TentWay
{
    /// <summary>How long the way in takes, and the way out, in seconds.</summary>
    public static readonly (double In, double Out) Seconds = (4.4, 3.8);
    /// <summary>Where they kneel at the door, in metres out from the vestibule's stake.</summary>
    public const double Kneel = 0.42;
    /// <summary>How far ahead of their hips they crawl to before turning to sit, in metres.</summary>
    private const double PastSeat = 0.25;
    /// <summary>The way in's parts, as shares of it.</summary>
    private static readonly (double, double) InStep = (0, 0.18), InUnzip = (0.08, 0.38), InKneel = (0.3, 0.46), InCrawl = (0.44, 0.78), InSit = (0.76, 0.97), InShut = (0.84, 1);
    /// <summary>The way out's parts, as shares of it.</summary>
    private static readonly (double, double) OutKneel = (0, 0.14), OutUnzip = (0.04, 0.26), OutCrawl = (0.12, 0.6), OutStand = (0.58, 0.76), OutStep = (0.72, 1), OutShut = (0.74, 0.96);
    /// <summary>How long the door takes to open or fall to inside, for the stove, in seconds.</summary>
    private const double DoorSeconds = 1.1;
    /// <summary>How long a crawling stride is, in metres.</summary>
    private const double Stride = 0.3;

    private bool? _sheltered;
    private double _through = 1;
    private TentStand? _tent;
    private Standing? _from;
    private double _crawled;
    private double? _lastAlong;
    private double _door;
    /// <summary>Where they sit, in the tent's metres: where the way out starts from.</summary>
    private (double Along, double Across) _seated = TentKit.Seat;

    /// <summary>The way <paramref name="seconds"/> after the last: the player
    /// <paramref name="sheltered"/> or not, in or at <paramref name="tent"/>, standing on the trail
    /// at <paramref name="standing"/> as the physics has them, with the stove burning or not.</summary>
    public Passing Advance(double seconds, bool sheltered, TentStand? tent, Standing standing, bool stove)
    {
        if (_sheltered is null)
        {
            _sheltered = sheltered;
            _through = 1;
        }
        else if (sheltered != _sheltered)
        {
            _sheltered = sheltered;
            _through = 0;
            _from = standing;
            _crawled = 0;
            _lastAlong = null;
        }
        if (tent is not null)
        {
            _tent = tent;
        }
        if (_tent is not { } pitched)
        {
            return OutsideOf(null);
        }
        var whole = sheltered ? Seconds.In : Seconds.Out;
        _through = Math.Min(1, _through + Math.Max(seconds, 0) / whole);
        if (sheltered)
        {
            if (_through >= 1)
            {
                _door += (stove ? 1 : -1) * (seconds / DoorSeconds);
                _door = Math.Min(Math.Max(_door, 0), 1);
                return Sat(pitched, _door);
            }
            _door = 0;
            return GoingIn(pitched, _from ?? standing);
        }
        _door = 0;
        if (_through >= 1)
        {
            return OutsideOf(pitched);
        }
        return ComingOut(pitched, _from ?? standing, standing);
    }

    /// <summary>Where they are of the door, as the last frame left them.</summary>
    public Passage Passage
    {
        get
        {
            if (_sheltered is null || _tent is null)
            {
                return _sheltered == true ? Passage.Inside : Passage.Outside;
            }
            if (_through >= 1)
            {
                return _sheltered.Value ? Passage.Inside : Passage.Outside;
            }
            return _sheltered.Value ? Passage.GoingIn : Passage.ComingOut;
        }
    }

    private Passing GoingIn(TentStand tent, Standing from)
    {
        var t = _through;
        var stepped = Part(t, InStep);
        var knelt = Part(t, InKneel);
        var crept = Part(t, InCrawl);
        var sat = Part(t, InSit);
        var door = Part(t, InUnzip);
        var closing = Part(t, InShut);
        // Along the tent's middle line from the door's kneeling place to past the seat, then over
        // to the seat as they turn and sit.
        var seatAlong = TentKit.Seat.Along;
        var kneelAt = (Along: -Kneel, Across: 0.0);
        var pastSeat = (Along: seatAlong + PastSeat, Across: TentKit.Seat.Across * 0.8);
        var along = kneelAt.Along + (pastSeat.Along - kneelAt.Along) * crept;
        var across = kneelAt.Across + (pastSeat.Across - kneelAt.Across) * crept;
        var seat = (Along: seatAlong, Across: TentKit.Seat.Across);
        var own = (Along: along + (seat.Along - along) * sat, Across: across + (seat.Across - across) * sat);
        var kneelSpot = World(tent, kneelAt.Along, kneelAt.Across);
        var inTent = World(tent, own.Along, own.Across);
        var at = from.At.Lerp(kneelSpot, stepped);
        var placed = t < InCrawl.Item1 ? at : inTent;
        var facingIn = tent.Heading;
        var facingOut = tent.Heading + Math.PI;
        var heading = Turn(Turn(from.Heading, facingIn, stepped), facingOut, sat);
        var stance = StanceOf(knelt, sat, Crawling(own.Along), 0);
        var yaw = Turn(Turn(from.Yaw, facingIn, stepped), facingOut, sat);
        var pitch = Lerp(Lerp(Lerp(from.Pitch, -0.32, stepped), -0.5, knelt), -0.2, sat);
        return new Passing(
            new PassingBody(placed, heading, stance),
            (yaw, pitch),
            door * (1 - closing),
            Smooth(0.2, 0.75, crept),
            tent,
            Passage.GoingIn,
            door > 0 && door < 1 ? Math.Sin(Math.PI * door) : 0);
    }

    private Passing ComingOut(TentStand tent, Standing from, Standing standing)
    {
        var t = _through;
        var knelt = Part(t, OutKneel);
        var door = Part(t, OutUnzip);
        var crept = Part(t, OutCrawl);
        var stood = Part(t, OutStand);
        var stepped = Part(t, OutStep);
        var closing = Part(t, OutShut);
        var seat = _seated;
        var kneelAt = (Along: -Kneel, Across: 0.0);
        var own = (Along: seat.Along + (kneelAt.Along - seat.Along) * crept, Across: seat.Across + (kneelAt.Across - seat.Across) * crept);
        var facingOut = tent.Heading + Math.PI;
        var kneelSpot = World(tent, kneelAt.Along, kneelAt.Across);
        var at = stepped > 0 ? kneelSpot.Lerp(standing.At, stepped) : World(tent, own.Along, own.Across);
        // Kneeling up from sitting, crawling, then standing: the crawl's stance from sitting by
        // `knelt`, and to standing by `stood`.
        var stance = StanceOf(1 - stood, 1 - knelt, Crawling(-own.Along), 0);
        var yaw = Turn(from.Yaw, facingOut, knelt);
        var pitch = Lerp(Lerp(from.Pitch, -0.45, knelt), -0.05, stood);
        return new Passing(
            new PassingBody(at, facingOut, stance),
            (yaw, pitch),
            door * (1 - closing),
            1 - Smooth(0.25, 0.8, crept),
            tent,
            Passage.ComingOut,
            0);
    }

    /// <summary>Sat on the mat, facing the door: in the room's middle, or <paramref name="door"/>
    /// of the way up to it, the hands to the stove, as it burns.</summary>
    private Passing Sat(TentStand tent, double door)
    {
        var cooking = Smooth(0, 1, door);
        _seated = (Lerp(TentKit.Seat.Along, TentKit.Cook.Along, cooking), Lerp(TentKit.Seat.Across, TentKit.Cook.Across, cooking));
        var at = World(tent, _seated.Along, _seated.Across);
        return new Passing(new PassingBody(at, tent.Heading + Math.PI, StanceOf(1, 1, 0, cooking)), null, door, 1, tent, Passage.Inside, 0);
    }

    /// <summary>The crawl's phase where they've crawled to, <paramref name="along"/> metres: a
    /// stride a hand and a knee.</summary>
    private double Crawling(double along)
    {
        if (_lastAlong is { } last)
        {
            _crawled += Math.Abs(along - last);
        }
        _lastAlong = along;
        return _crawled / (2 * Stride) % 1;
    }

    /// <summary>The body between standing, on its hands and knees and sat: <paramref name="down"/>
    /// of the way from standing to crawling, <paramref name="seated"/> of the way from crawling to
    /// sitting, in the crawl's <paramref name="phase"/>, the hands to the stove by <paramref name="warming"/>.</summary>
    private static Stance StanceOf(double down, double seated, double phase, double warming)
    {
        var crawl = Crawl(phase, Math.Min(down, 1 - seated));
        var kneeling = Blend(StandingStill, crawl, down);
        var sitting = Blend(Sitting, Warming, warming);
        return Blend(kneeling, sitting, seated);
    }

    private static readonly Pair<V3> Forward = new(new V3(0, 0, -1), new V3(0, 0, -1));

    /// <summary>Standing at rest.</summary>
    private static readonly Stance StandingStill = new(
        Hips: new V3(0, 0.94, 0),
        Lean: 0.07,
        Twist: 0,
        Ankles: new Pair<V3>(new V3(-0.115, 0.1, 0), new V3(0.115, 0.1, 0)),
        Toes: new Pair<double>(0, 0),
        Wrists: new Pair<Hold>(new V3(-0.255, 0.84, -0.06), new V3(0.255, 0.84, -0.06)),
        Phase: 0,
        Pace: 0,
        Knees: Forward);

    /// <summary>Sat cross-legged on the mats, the knees out and up, the hands on them (the 2D
    /// tent's person, #285: the knees 16 cm over the hips, the shins crossed in front).</summary>
    private static readonly Stance Sitting = new(
        Hips: new V3(0, TentKit.Mats.Top + 0.1, 0),
        Lean: -0.06,
        Twist: 0,
        Ankles: new Pair<V3>(new V3(0.13, TentKit.Mats.Top + 0.06, -0.33), new V3(-0.12, TentKit.Mats.Top + 0.09, -0.4)),
        Toes: new Pair<double>(-0.25, -0.25),
        Wrists: new Pair<Hold>(new V3(-0.33, 0.42, -0.27), new V3(0.33, 0.42, -0.27)),
        Phase: 0,
        Pace: 0,
        Knees: new Pair<V3>(new V3(-1, 0.75, -0.45), new V3(1, 0.75, -0.45)));

    /// <summary>Sat, the hands held out to the stove's warmth either side of the pot.</summary>
    private static readonly Stance Warming = Sitting with
    {
        Lean = 0.14,
        Wrists = new Pair<Hold>(new V3(-0.19, 0.33, -0.55), new V3(0.19, 0.34, -0.54)),
    };

    /// <summary>On the hands and knees, <paramref name="phase"/> through a stride: the left hand
    /// with the right knee, then the right hand with the left, each lifted a little as it goes
    /// forward, by <paramref name="pace"/>.</summary>
    private static Stance Crawl(double phase, double pace)
    {
        (double Ahead, double Lift) Limb(double offset)
        {
            var own = (phase + offset) % 1;
            var planted = own < 0.5;
            var swing = (own - 0.5) / 0.5;
            var ahead = (planted ? 0.5 - 2 * own : swing * swing * (3 - 2 * swing) - 0.5) * Stride;
            return (ahead * pace, planted ? 0 : Math.Sin(Math.PI * swing) * 0.06 * pace);
        }
        V3 Hand(int side)
        {
            var (ahead, lift) = Limb(side == 0 ? 0 : 0.5);
            return new V3((side == 0 ? -1 : 1) * 0.17, 0.09 + lift, -0.56 - ahead);
        }
        V3 Knee(int side)
        {
            var (ahead, lift) = Limb(side == 0 ? 0.5 : 0);
            return new V3((side == 0 ? -1 : 1) * 0.13, 0.1 + lift, 0.4 - ahead);
        }
        return new Stance(
            Hips: new V3(0, 0.52, 0),
            Lean: 1.36,
            Twist: 0.05 * Math.Sin(2 * Math.PI * phase) * pace,
            Ankles: new Pair<V3>(Knee(0), Knee(1)),
            Toes: new Pair<double>(2.8, 2.8),
            Wrists: new Pair<Hold>(Hand(0), Hand(1)),
            Phase: phase,
            Pace: pace,
            Knees: new Pair<V3>(new V3(0, -0.3, -1), new V3(0, -0.3, -1)));
    }

    /// <summary>One stance <paramref name="share"/> of the way to another, every joint eased between them.</summary>
    private static Stance Blend(Stance from, Stance to, double share)
    {
        var t = Math.Min(Math.Max(share, 0), 1);
        V3 Reach(V3 a, V3 b) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        Pair<V3> Both(Pair<V3> a, Pair<V3> b) => new(Reach(a.Left, b.Left), Reach(a.Right, b.Right));
        return new Stance(
            Hips: Reach(from.Hips, to.Hips),
            Lean: Lerp(from.Lean, to.Lean, t),
            Twist: Lerp(from.Twist, to.Twist, t),
            Ankles: Both(from.Ankles, to.Ankles),
            Toes: new Pair<double>(Lerp(from.Toes.Left, to.Toes.Left, t), Lerp(from.Toes.Right, to.Toes.Right, t)),
            Wrists: new Pair<Hold>(Reach(from.Wrists.Left.At, to.Wrists.Left.At), Reach(from.Wrists.Right.At, to.Wrists.Right.At)),
            Phase: to.Phase,
            Pace: Lerp(from.Pace, to.Pace, t),
            Knees: Both(from.Knees ?? Forward, to.Knees ?? Forward));
    }

    /// <summary>Not on any way through a door.</summary>
    private static Passing OutsideOf(TentStand? tent) => new(null, null, 0, 0, tent, Passage.Outside, 0);

    /// <summary>Where a point of a tent's own frame is in the world: <paramref name="along"/> metres
    /// in from its door's end, and <paramref name="across"/> to its right as one looks in.</summary>
    public static V3 World(TentStand tent, double along, double across)
    {
        var cos = Math.Cos(tent.Heading);
        var sin = Math.Sin(tent.Heading);
        return new V3(tent.At.X + cos * across - sin * along, tent.At.Y, tent.At.Z - sin * across - cos * along);
    }

    /// <summary><paramref name="share"/> of the way through a part of the way, from its start to its end, eased.</summary>
    private static double Part(double share, (double From, double To) part) => Smooth(part.From, part.To, share);

    /// <summary>From one heading to another, <paramref name="share"/> of the way, the short way round.</summary>
    private static double Turn(double from, double to, double share) => from + Math.Atan2(Math.Sin(to - from), Math.Cos(to - from)) * share;

    private static double Lerp(double from, double to, double share) => from + (to - from) * share;

    private static double Smooth(double from, double to, double value) => TentCloth.Smooth(from, to, value);
}
