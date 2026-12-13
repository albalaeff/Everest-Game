using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A ladder's end, by where it is along it: its start, at its <c>from</c>, or its finish.</summary>
public enum LadderEnd { Start, Finish }

/// <summary>A ladder's condition: whole, creaking before it breaks, or broken, until it's hauled back.</summary>
public enum LadderCondition { Whole, Creaking, Broken }

/// <summary>A ladder as a level lays it and saves keep it: its ends, by how far along the ground
/// they are, <paramref name="From"/> the one further back; and, in a save, how hard it was bouncing,
/// if at all. A ladder staged to break for training (#209) has the rung it
/// <paramref name="Breaks"/> at, in metres from <paramref name="From"/>, and the climbers it's staged
/// for, its <paramref name="Trainees"/>, the players (#212): only a step of theirs sets it creaking,
/// anyone's if none are named. A save keeps the step it began <paramref name="Creaking"/> on, the
/// step it <paramref name="Broke"/> on, the end that tore <paramref name="Free"/>, how far it's been
/// hauled back up, <paramref name="Raised"/>, from 0 hanging to 1 across (#228), and whether it
/// <paramref name="Slid"/> off its lip under two, rather than breaking where it was staged to
/// (#256).</summary>
public sealed record LadderLayout(
    string Id,
    double From,
    double To,
    double? Bounce = null,
    double? Breaks = null,
    IReadOnlyList<string>? Trainees = null,
    int? Creaking = null,
    int? Broke = null,
    LadderEnd? Free = null,
    double? Raised = null,
    bool? Slid = null);

/// <summary>
/// A ladder between two points of the ground, across a crevasse or up a wall: walking crosses on
/// it, not on the ground between its ends. A key moves a climber along it when it points more
/// along it than across: left and right on a ladder across a crevasse, up and down on one up a
/// wall, and a diagonal on either. Its way 1 is toward its end further along the ground, as
/// walking right is, and it's measured in rungs: metres from its <c>from</c> end. One across a
/// crevasse bounces under the steps on it, the longer the harder, and the bounce dies away when
/// they stop (#190), and less while someone holds its rope taut from an end (#212). One staged to
/// break (#209) creaks once one of its trainees steps past the rung it breaks at, then breaks: the
/// end behind them tears free and it swings down into the crevasse, and there it hangs, nobody
/// walking onto it, until climbers at its lips haul it back up by its ropes and lash it across
/// (#228): no Icefall Doctors come. It breaks once. One across a crevasse may slide off its lip
/// instead, as a climber steps onto it with someone already on it (#256): it creaks and falls the
/// same way, the end they stepped on from torn free.
/// </summary>
public sealed class Ladder
{
    /// <summary>Steeper than this sine, a ladder is up or down a wall, which doesn't bounce.</summary>
    private const double AcrossSine = 0.5;

    /// <summary>Less bounce than this, it lies still: the engine's number.</summary>
    private const double Still = 1e-4;

    /// <summary>Hauled back this near all the way, it's across: the sums' rounding. TypeScript's
    /// <c>ACROSS</c>, which C# can't name as <see cref="Across"/> is.</summary>
    private const double NearlyAcross = 1e-9;

    private readonly LadderLayout _layout;

    /// <summary>Its ends, at <c>from</c> and at <c>to</c>.</summary>
    private readonly Point _start;
    private readonly Point _finish;

    /// <summary>Its way 1, a length of 1.</summary>
    private readonly Point _heading;

    private readonly double[] _ends;

    /// <summary>How hard it bounces now; and the share of it a step sets going this step, less while
    /// its rope is held taut (#212), which the slope sets each step and no save keeps.</summary>
    private double _bouncing;
    private double _steadiness = 1;

    /// <summary>The rung it breaks at, if it's staged to; the steps it began creaking and broke on;
    /// the end that tore free.</summary>
    private double? _breaks;
    private int? _creaking;
    private int? _broke;
    private LadderEnd? _free;

    /// <summary>How far it's been hauled back up since it broke, 0 to 1 (#228).</summary>
    private double _raised;

    /// <summary>Whether it creaks or broke for sliding off its lip under two (#256).</summary>
    private bool _slid;

    /// <summary>A ladder laid on the ground: its ends on it, <c>from</c> further back than <c>to</c>.</summary>
    public Ladder(LadderLayout layout, Terrain terrain)
    {
        _layout = layout;
        var (id, from, to) = (layout.Id, layout.From, layout.To);
        if (!(from < to))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The ladder {id} goes back along the ground, or has no length"));
        }
        _start = terrain.Point(from);
        _finish = terrain.Point(to);
        var x = _finish.X - _start.X;
        var y = _finish.Y - _start.Y;
        Length = Math.Sqrt(x * x + y * y);
        _heading = new Point(x / Length, y / Length);
        _ends = [from, to];
        _bouncing = layout.Bounce ?? 0;
        _breaks = layout.Breaks;
        _creaking = layout.Creaking;
        _broke = layout.Broke;
        _free = layout.Free;
        _raised = layout.Raised ?? 0;
        _slid = layout.Slid ?? false;
    }

    public double Length { get; }

    public string Id => _layout.Id;

    public LadderLayout Save()
    {
        var (id, from, to, trainees) = (_layout.Id, _layout.From, _layout.To, _layout.Trainees);
        return new LadderLayout(
            id,
            from,
            to,
            Bounce: _bouncing > 0 ? _bouncing : null,
            Breaks: _breaks,
            Trainees: _breaks is null ? null : trainees,
            Creaking: _creaking,
            Broke: _broke,
            Free: _free,
            Raised: _raised > 0 ? _raised : null,
            Slid: _slid ? true : null);
    }

    /// <summary>Whether it's whole, creaking or broken.</summary>
    public LadderCondition Condition =>
        _broke is not null ? LadderCondition.Broken : _creaking is not null ? LadderCondition.Creaking : LadderCondition.Whole;

    /// <summary>The end that tore free when it broke: the other still holds it.</summary>
    public LadderEnd? Torn => _free;

    /// <summary>Where along the ground the lip it tore free of is: behind the climber who set it
    /// creaking, where they came from; none while it's whole.</summary>
    public double? TornLip => _free switch
    {
        null => null,
        LadderEnd.Start => _layout.From,
        _ => _layout.To,
    };

    /// <summary>A step of <paramref name="climber"/>'s from <paramref name="rung"/> to
    /// <paramref name="next"/> on <paramref name="step"/>: past the rung it breaks at, a trainee's
    /// sets it creaking, and the end behind them is the one that will tear free.</summary>
    public void Passed(double rung, double next, int step, string climber)
    {
        var trainees = _layout.Trainees;
        if (_breaks is not { } breaks || _creaking is not null || _broke is not null || next == rung)
        {
            return;
        }
        if (trainees is not null && !trainees.Contains(climber, StringComparer.Ordinal))
        {
            return;
        }
        if ((rung - breaks) * (next - breaks) <= 0)
        {
            _creaking = step;
            _free = next > rung ? LadderEnd.Start : LadderEnd.Finish;
        }
    }

    /// <summary>Whether it could slide off its lip now (#256): whole, across a crevasse, not creaking.</summary>
    public bool Slidable => Across && _creaking is null && _broke is null;

    /// <summary>Whether it creaks, or broke, for sliding off its lip under two rather than where it
    /// was staged to break (#256).</summary>
    public bool Slipped => _slid;

    /// <summary>Slides off its lip at its <paramref name="end"/> from <paramref name="step"/> (#256), a
    /// climber having stepped onto it from there with someone already on it: it creaks, then breaks
    /// as a staged ladder does, that end torn free. Nothing for one that can't slide now.</summary>
    public void SlideOff(int step, LadderEnd end)
    {
        if (!Slidable)
        {
            return;
        }
        _creaking = step;
        _free = end;
        _slid = true;
    }

    /// <summary>On <paramref name="step"/>, a ladder that has creaked <paramref name="creak"/> steps
    /// breaks: whether it broke just now.</summary>
    public bool Snap(int step, int creak)
    {
        if (_creaking is not { } creaking || step - creaking < creak)
        {
            return false;
        }
        _creaking = null;
        _broke = step;
        return true;
    }

    /// <summary>How far a broken ladder has been hauled back up by its ropes (#228), from 0, hanging
    /// where it fell, to 1, across; nought while it's whole.</summary>
    public double HauledBack => _broke is null ? 0 : _raised;

    /// <summary>A broken ladder hauled <paramref name="share"/> of the way further back up (#228): all
    /// the way, it's laid across and lashed again, whole, and holds from then on. Nothing for a whole
    /// one.</summary>
    public void Raise(double share)
    {
        if (_broke is null || !(share > 0))
        {
            return;
        }
        _raised = Math.Min(1, _raised + share);
        if (_raised >= 1 - NearlyAcross)
        {
            _broke = null;
            _breaks = null;
            _free = null;
            _raised = 0;
            _slid = false;
        }
    }

    /// <summary>Its end on the ground nearer <paramref name="point"/>: where along it, and the point.</summary>
    public (double Along, Point Point) NearerEnd(Point point)
    {
        double Away(Point end) => (end.X - point.X) * (end.X - point.X) + (end.Y - point.Y) * (end.Y - point.Y);
        return Away(_start) <= Away(_finish) ? (_layout.From, _start) : (_layout.To, _finish);
    }

    /// <summary>Whether it lies across a crevasse, rather than up or down a wall.</summary>
    public bool Across => Math.Abs(_heading.Y) < AcrossSine;

    /// <summary>How hard it bounces now: nought at rest.</summary>
    public double Bounce => _bouncing;

    /// <summary>A step of <paramref name="metres"/> on it sets it bouncing, by <paramref name="excite"/>
    /// for each metre of its length, times how steady it's held this step; one up a wall doesn't.</summary>
    public void Shake(double metres, double excite)
    {
        if (Across)
        {
            _bouncing += excite * _steadiness * Length * Math.Abs(metres);
        }
    }

    /// <summary>The share of its bounce the steps set going this step: 1, or less while someone holds
    /// its rope taut from an end (#212).</summary>
    public void Steady(double share)
    {
        _steadiness = share;
    }

    /// <summary>Its bounce dies away by <paramref name="damp"/> a second, over <paramref name="seconds"/>:
    /// in straight steps, which round the same everywhere, and to nought once it's too little to feel.</summary>
    public void Settle(double seconds, double damp)
    {
        _bouncing *= Math.Max(0, 1 - damp * seconds);
        if (_bouncing < Still)
        {
            _bouncing = 0;
        }
    }

    /// <summary>The point <paramref name="rung"/> metres along it: its very ends where the ground has them.</summary>
    public Point Point(double rung)
    {
        if (rung >= Length)
        {
            return _finish;
        }
        return new Point(_start.X + _heading.X * rung, _start.Y + _heading.Y * rung);
    }

    /// <summary>Which way a key moves a climber on it: 1, −1, or 0 for one that points more across it.</summary>
    public int Way(Direction direction)
    {
        var (x, y) = Key(direction);
        var along = x * _heading.X + y * _heading.Y;
        var across = x * _heading.Y - y * _heading.X;
        if (along == 0 || Math.Abs(along) < Math.Abs(across))
        {
            return 0;
        }
        return along > 0 ? 1 : -1;
    }

    /// <summary>Which way a climber on the ground at <paramref name="along"/> goes onto it: 1 at its
    /// <c>from</c> end, −1 at its <c>to</c> end, and 0 anywhere else.</summary>
    public int Into(double along) => along == _layout.From ? 1 : along == _layout.To ? -1 : 0;

    /// <summary>The rung at its end <paramref name="way"/>, and where along the ground that end is.</summary>
    public (double Rung, double Along) End(int way) => way > 0 ? (Length, _layout.To) : (0, _layout.From);

    /// <summary>The rung at its end that's <paramref name="along"/> the ground: 0 at <c>from</c>, and
    /// its length at <c>to</c>.</summary>
    public double RungAt(double along) => along == _layout.To ? Length : 0;

    /// <summary>Where along the ground its ends are, for walking to stop at.</summary>
    public IReadOnlyList<double> Ends => _ends;

    /// <summary>Where it lies: its two ends, for the rendering.</summary>
    public IReadOnlyList<Point> Shape => [_start, _finish];

    /// <summary>Its way <paramref name="way"/>, a length of 1.</summary>
    public Point Ahead(int way) => new(_heading.X * way, _heading.Y * way);

    public Steepness Steepness(int way)
    {
        var (x, y) = Ahead(way);
        return Everest.Physics.Steepness.OfWay(x, y);
    }

    /// <summary>Each walking direction as a way on the screen: across, and up.</summary>
    private static Pair Key(Direction direction) => direction switch
    {
        Direction.Right => new(1, 0),
        Direction.Left => new(-1, 0),
        Direction.Up => new(0, 1),
        Direction.Down => new(0, -1),
        Direction.UpRight => new(1, 1),
        Direction.UpLeft => new(-1, 1),
        Direction.DownRight => new(1, -1),
        Direction.DownLeft => new(-1, -1),
        _ => new(0, 0),
    };
}
