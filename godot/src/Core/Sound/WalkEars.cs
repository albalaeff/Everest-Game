using System;
using System.Collections.Generic;
using Everest.Simulation;

namespace Everest.Core.Sound;

/// <summary>A point of the world, in metres, −z up the valley.</summary>
public readonly record struct Spot(double X, double Y, double Z);

/// <summary>Pemba's distance along the route line, the ladder supporting him (if any), and his gait's pace.</summary>
public readonly record struct PembaFooting(double Distance, string? Ladder, double Pace);

/// <summary>
/// What the player hears of the Godot test's walk up the route (#404), told to what hears the climb
/// (<see cref="ISceneListener"/>) as today's 3D scene tells its own (`IcefallScene.tread` and
/// `hear`): the player's boots and Pemba's, a few metres ahead on the same line, each as it comes
/// down, on the ground where the Godot test presses its print (<see cref="Footfalls"/>), on a
/// ladder's rungs (every other rung across a crevasse, each rung up a wall) and kicked into the ice up
/// the two steps with no ladder, as today's gait steps them; what each comes down on, the moraine's
/// stones, the route's bare ice or the snow as soft as the hour has it. The live climb supplies the
/// player's breathing, weather and camp state. Isolated walks default to a fresh climber on a clear day.
/// </summary>
public sealed class WalkEars
{
    /// <summary>A move farther than this in a frame, in metres, is a jump, not a walk: no step is
    /// heard for it.</summary>
    public const double Jump = 3;
    /// <summary>How long a step is off the ground, in metres, as today's gait has it: every other
    /// rung (28 cm apart) across a crevasse, a rung at a time up a wall, and a kick at a time up a
    /// face of ice.</summary>
    public const double AcrossStride = 0.56;
    public const double UprightStride = 0.28;
    public const double IceStride = 0.22;
    /// <summary>How far to each side the player's own boots are heard (`SceneEars.OWN_FEET`).</summary>
    public const double OwnFeet = 0.06;
    /// <summary>How fast a walk starts and stops, a second (`ClimberGait.EASE`).</summary>
    private const double Ease = 7;
    /// <summary>Base Camp's and Camp 1's altitudes, in metres, and how far the drawn ground runs up
    /// the valley between them and how much it rises (`content/route/icefall.json`, the physics'
    /// `SectionScale`).</summary>
    public const double BaseCampAltitude = 5364;
    public const double CampOneAltitude = 5944;
    private const double DrawnRun = 281.25;
    private const double DrawnRise = 45;

    /// <summary>The stretches along the ground with no snow on them, in the route's metres: the
    /// moraine's stones and the route's bare ice (`content/route/icefall.json`, `layout`).</summary>
    public static readonly IReadOnlyList<(double From, double To)> Stones = [(0, 20)];
    public static readonly IReadOnlyList<(double From, double To)> Ice =
        [(71.625, 82.25), (142.375, 150), (312.625, 319.75), (502.75, 507.875)];

    private readonly Route _route;
    private readonly ISceneListener _listener;
    private readonly double _pembaAhead;
    private readonly Dictionary<string, bool> _upright = [];
    private readonly Walking _player = new(Footfalls.Gait.Player, true);
    private readonly Walking _pemba = new(Footfalls.Gait.Pemba, false);
    private readonly Breathing _breathing = new();
    private readonly List<(double Distance, Footing Footing, bool Left, Spot At)> _steps = [];
    private double? _lastPemba;
    private double _elapsed;

    /// <param name="route">The line the player and Pemba walk.</param>
    /// <param name="listener">What hears it.</param>
    /// <param name="pembaAhead">How far ahead of the player on the line Pemba walks, in metres.</param>
    public WalkEars(Route route, ISceneListener listener, double pembaAhead)
    {
        _route = route;
        _listener = listener;
        _pembaAhead = pembaAhead;
        // A ladder stands up a wall when its ends are farther apart up than across, as today's
        // climbers tell it (`Climbers.mode`).
        var ends = new Dictionary<string, (Route.Point First, Route.Point Last)>();
        foreach (var point in route.Points)
        {
            if (point.Ladder is { } ladder)
            {
                ends[ladder] = ends.TryGetValue(ladder, out var seen) ? (seen.First, point) : (point, point);
            }
        }
        foreach (var (ladder, (first, last)) in ends)
        {
            var run = Math.Sqrt(Square(last.X - first.X) + Square(last.Z - first.Z));
            _upright[ladder] = Math.Abs(last.Y - first.Y) > run;
        }
    }

    /// <summary>Seconds of the walk heard so far.</summary>
    public double Elapsed => _elapsed;

    /// <summary>The altitude at a point of the route, in metres: from Base Camp's to Camp 1's by how
    /// far up the valley it is, and the drawn ground's own ups and downs at life size, as the
    /// physics reads its altimeter (`SectionScale.altitudeAt`).</summary>
    public static double Altitude(Route.Point at)
    {
        var share = Math.Clamp(-at.Z / DrawnRun, 0, 1);
        return BaseCampAltitude + (CampOneAltitude - BaseCampAltitude) * share + (at.Y - DrawnRise * share);
    }

    /// <summary>What a boot comes down on <paramref name="along"/> the ground, in the route's
    /// metres: the route's bare ice, the moraine's stones, or the snow.</summary>
    public static Footing Ground(double along)
    {
        if (Within(Ice, along))
        {
            return Footing.Ice;
        }
        return Within(Stones, along) ? Footing.Rock : Footing.Snow;
    }

    /// <summary>A frame <paramref name="seconds"/> long: the player <paramref name="distance"/>
    /// metres along the line, the clock at <paramref name="hour"/>, the ears where
    /// <paramref name="ears"/> says and turned so that <paramref name="right"/> (a length of one)
    /// points to their right. The steps come down, then a breath if one is due, then the air.</summary>
    public void Hear(double seconds, double distance, double hour, Spot ears, Spot right,
        IReadOnlyList<SnowContact>? contacts = null, PembaFooting? pemba = null, AirHeard? air = null, BreathState? body = null)
    {
        seconds = Math.Max(seconds, 0);
        var softness = ClearDay.Softness(hour);
        var jumped = _player.Last is not { } last || Math.Abs(distance - last) > Jump;
        Walk(_player, seconds, distance, jumped, softness, ears, right, contacts is null);
        Walk(_pemba, seconds, Math.Min(distance + _pembaAhead, _route.Length), jumped, softness, ears, right, contacts is null, pemba);
        if (contacts is not null)
        {
            for (var i = 0; i < contacts.Count; i++)
            {
                var contact = contacts[i];
                var step = contact.Step;
                var (x, y, z) = (step.X - ears.X, step.Y - contact.Sink - ears.Y, step.Z - ears.Z);
                var far = Math.Sqrt(x * x + y * y + z * z);
                var pan = contact.Own
                    ? (step.Left ? -OwnFeet : OwnFeet)
                    : far < 1e-3 ? 0 : (x * right.X + y * right.Y + z * right.Z) / far;
                var walker = contact.Own ? _player : _pemba;
                _listener.Stepped(contact.Heard(walker.Pace, far, pan));
            }
        }
        _elapsed += seconds;
        var weather = air ?? new AirHeard(ClearDay.Gust(_elapsed), 0, 0, false, null, ClearDay.Warmth(hour), false);
        var state = body ?? new BreathState(Altitude(_route.At(distance)), Tiredness.Fresh, _player.Moving, false, false);
        if (!state.Dead && !weather.Asleep)
        {
            foreach (var breath in _breathing.Breathe(seconds, state.Altitude, state.Tiredness, state.Moving, state.Masked))
            {
                _listener.Breathed(breath);
            }
        }
        _listener.Heard(seconds, weather);
    }

    /// <summary>A walker's frame: their pace eased towards walking or standing, and each boot they
    /// put down between where they were and where they are, told; none for a jump.</summary>
    private void Walk(Walking walker, double seconds, double to, bool jumped, double softness, Spot ears, Spot right, bool ground,
        PembaFooting? pemba = null)
    {
        var from = walker.Last ?? to;
        walker.Last = to;
        walker.Moving = !jumped && Math.Abs(to - from) > 1e-5;
        walker.Pace += ((walker.Moving ? 1 : 0) - walker.Pace) * Math.Min(seconds * Ease, 1);
        // The isolated walk has no live contacts. In play the fixed lead still supplies ice
        // kicks, but only Pemba's own movement can ring a ladder.
        var livePemba = !walker.Own && !ground;
        _steps.Clear();
        if (walker.Moving)
        {
            Steps(walker.Gait, from, to, ground, !livePemba);
        }
        if (livePemba)
        {
            Rungs(pemba);
        }
        foreach (var (distance, footing, left, at) in _steps)
        {
            var sink = footing == Footing.Snow ? ClearDay.TrailSink(softness) : 0;
            var (x, y, z) = (at.X - ears.X, at.Y + sink - ears.Y, at.Z - ears.Z);
            var far = Math.Sqrt(x * x + y * y + z * z);
            var pan = walker.Own
                ? (left ? -OwnFeet : OwnFeet)
                : far < 1e-3 ? 0 : (x * right.X + y * right.Y + z * right.Z) / far;
            var pace = footing == Footing.Rung && pemba is { } step ? step.Pace : walker.Pace;
            _listener.Stepped(new StepHeard(footing, sink, softness, pace, walker.Own, far, pan));
        }
    }

    /// <summary>Use the supported ladder and its stride. Include the arrival mark only, even
    /// going backwards, so turning on a rung never plays it twice.</summary>
    private void Rungs(PembaFooting? pemba)
    {
        var last = _lastPemba;
        _lastPemba = pemba?.Distance;
        if (pemba is not { Ladder: { } ladder } now || last is not { } from
            || now.Distance == from || Math.Abs(now.Distance - from) > Jump)
        {
            return;
        }
        var stride = _upright.GetValueOrDefault(ladder) ? UprightStride : AcrossStride;
        var way = now.Distance > from ? 1 : -1;
        // As in Footfalls.Crossed, allow for rounding when a stride ends exactly on a mark.
        long Reached(double at) => (long)Math.Floor(way * at / stride + 1e-9);
        for (var count = Reached(from) + 1; count <= Reached(now.Distance); count++)
        {
            var distance = way * count * stride;
            if (_route.At(distance).Ladder == ladder)
            {
                var left = (count & 1) == 0;
                _steps.Add((distance, Footing.Rung, left, Beside(distance, Footfalls.Gait.Pemba, left)));
            }
        }
    }

    /// <summary>The boots someone walking with <paramref name="gait"/> puts down going from
    /// <paramref name="from"/> to <paramref name="to"/> metres along the line, in the order they come
    /// down, either way: on the ground where their prints go, off it a stride at a time. Each comes
    /// down as its mark along the line is crossed, so none is heard twice or lost between frames.</summary>
    private void Steps(Footfalls.Gait gait, double from, double to, bool ground, bool rungs)
    {
        var (low, high) = from < to ? (from, to) : (to, from);
        for (var count = Mark(gait.Step, low) + 1; ground && count <= Mark(gait.Step, high); count++)
        {
            // Footfalls' own step at the mark: none on a ladder or up a wall.
            foreach (var step in Footfalls.Walk(_route, (count - 0.5) * gait.Step, (count + 0.5) * gait.Step, gait))
            {
                _steps.Add((step.Distance, Ground(_route.At(step.Distance).Along), step.Left, new Spot(step.X, step.Y, step.Z)));
            }
        }
        ReadOnlySpan<double> strides = [AcrossStride, UprightStride, IceStride];
        const int iceIndex = 2;
        var first = rungs ? 0 : iceIndex;
        for (var index = first; index < strides.Length; index++)
        {
            var stride = strides[index];
            for (var count = Mark(stride, low) + 1; count <= Mark(stride, high); count++)
            {
                var distance = count * stride;
                if (OffTheGround(distance) is { } off && off.Stride == stride)
                {
                    var left = (count & 1) == 0;
                    _steps.Add((distance, off.Footing, left, Beside(distance, gait, left)));
                }
            }
        }
        _steps.Sort((a, b) => from < to ? a.Distance.CompareTo(b.Distance) : b.Distance.CompareTo(a.Distance));
    }

    /// <summary>The last of the marks a <paramref name="stride"/> apart that's at or before
    /// <paramref name="distance"/>, counted from the line's start.</summary>
    private static long Mark(double stride, double distance)
    {
        var count = (long)Math.Floor(distance / stride);
        while ((count + 1) * stride <= distance)
        {
            count++;
        }
        while (count * stride > distance)
        {
            count--;
        }
        return count;
    }

    /// <summary>How a walker steps <paramref name="distance"/> metres along the line when they're off
    /// the ground: across a ladder laid over a crevasse or up one against a wall, on its rungs, or up
    /// a face of ice with no ladder, on their front points; nothing on the ground.</summary>
    private (double Stride, Footing Footing)? OffTheGround(double distance)
    {
        var at = _route.At(distance);
        if (at.Ladder is { } ladder)
        {
            return (_upright.GetValueOrDefault(ladder) ? UprightStride : AcrossStride, Footing.Rung);
        }
        return Math.Abs(_route.Steepness(distance)) > Footfalls.Steepest ? (IceStride, Footing.Face) : null;
    }

    /// <summary>Where a boot off the ground comes down: on the line, to its side.</summary>
    private Spot Beside(double distance, Footfalls.Gait gait, bool left)
    {
        var at = _route.At(distance);
        var side = gait.Aside + (left ? -0.5 : 0.5) * gait.Apart;
        return new Spot(at.X + Math.Cos(at.Heading) * side, at.Y, at.Z - Math.Sin(at.Heading) * side);
    }

    private static bool Within(IReadOnlyList<(double From, double To)> stretches, double along)
    {
        foreach (var (from, to) in stretches)
        {
            if (along >= from && along <= to)
            {
                return true;
            }
        }
        return false;
    }

    private static double Square(double value) => value * value;

    /// <summary>A walker as the ears follow them: how they walk, whether theirs are the player's own
    /// boots, where they were on the line last frame, whether they moved, and how much of a walk it
    /// is, from 0 standing to 1 in full stride.</summary>
    private sealed class Walking(Footfalls.Gait gait, bool own)
    {
        public Footfalls.Gait Gait { get; } = gait;
        public bool Own { get; } = own;
        public double? Last { get; set; }
        public bool Moving { get; set; }
        public double Pace { get; set; }
    }
}
