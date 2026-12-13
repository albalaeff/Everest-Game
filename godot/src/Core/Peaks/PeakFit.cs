using System;
using System.Linq;
using Everest.Core.Level;

namespace Everest.Core.Peaks;

/// <summary>
/// The real mountains round the game's glacier (#319): which point of the real map (<see cref="Survey"/>)
/// each point of the game's world stands for, and how high the ground stands there.
///
/// The game's route is the real one from Base Camp to Camp 1 drawn a seventh of its size, so the map
/// is too: scaled 1:7, heights and all, and turned so that the real Icefall runs up the game's valley,
/// its lip on the game's lip (<see cref="Scale"/>). Far from the ice that's all, so every summit and
/// ridge stands where the photographs taken on the route show it. The game's ice is wider than the
/// real one at that scale and runs straighter, so near it each side of the map is moved across, the
/// real ice's middle onto the game's (<see cref="Valley.Axis"/>) and each real edge onto the game's,
/// less and less the farther out a point is: the walls rise from the game's ice where the real ones
/// rise from the real ice, and keep their own shapes and steepness. Near the ice the heights count
/// from the game's own glacier (its surface falls and climbs less than the real one's), far off from
/// the route's mean.
/// </summary>
public sealed class PeakFit : IValleyWalls
{
    /// <summary>How much smaller the game's world is than the real one: the route from Base Camp to
    /// Camp 1, about 2 km on the map, is 281 m in the game.</summary>
    public const double Scale = 1.0 / 7;

    /// <summary>How far the game's ground runs on past each end of the route and to each side of the
    /// trail (GlacierShape's BEFORE, AFTER and HALF_WIDTH): inside it the ground's own meshes are
    /// drawn, cut from the same heights (<see cref="Valley.Sides"/>).</summary>
    public const double Before = 150;
    public const double After = 150;
    public const double Reach = 230;

    /// <summary>How far outside the game's ice the walls are moved across in full, and how far out
    /// they're no longer moved at all, in metres.</summary>
    private static readonly (double From, double To) Moved = (20, 320);

    /// <summary>How far outside the ice the heights count from the game's glacier, and how far out
    /// from the route's mean instead.</summary>
    private static readonly (double From, double To) Counted = (60, 500);

    /// <summary>How far outside the ice the walls' foot reaches: their heights count from the real
    /// ground at the ice's edge there, and from the real line's beyond.</summary>
    private static readonly (double From, double To) Foot = (0, 150);

    /// <summary>How far out from the game's ground the walls' own mesh comes to the real ground from
    /// the ground's, in metres.</summary>
    private const double Meeting = 100;

    /// <summary>The stretch of the game's valley the turn and the move are fitted on, from the
    /// Icefall's foot to past Camp 1, in metres up it.</summary>
    private static readonly (double From, double To) Fitted = (120, 650);

    /// <summary>The widest the real ice is taken to be to one side of its line, in the map's metres:
    /// where the glacier bends at Base Camp its edge on the inside runs off down the lower Khumbu, and
    /// that open ice is left beside the game's instead of laid at its edge.</summary>
    private const double Widest = 550;

    /// <summary>The table of the heights each edge of the game's ice stands for, every
    /// <see cref="EdgeStep"/> metres up the valley from <see cref="EdgeFrom"/>, smoothed along it over
    /// <see cref="EdgeBlur"/> so that the real ice's hummocks don't ripple the walls across.</summary>
    private const double EdgeFrom = -800;
    private const double EdgeStep = 2;
    private const double EdgeBlur = 12;

    private readonly Survey _survey;
    private readonly Valley _plan;
    private readonly Trail _trail;
    private readonly Func<double, double> _glacier;
    private readonly double _lip;
    private readonly double _span;
    private readonly double _realLip;
    private readonly double _baseCamp;
    private readonly double _datum;
    private readonly (double East, double North) _realMiddle;
    private readonly (double X, double U) _gameMiddle;
    private readonly (double Cos, double Sin) _turn;
    private readonly double[] _lineUp;
    private readonly double[] _lineAcross;
    private readonly double[] _leftEdge;
    private readonly double[] _rightEdge;

    /// <param name="survey">The real map.</param>
    /// <param name="plan">The game's valley: where its ice lies (only its middle and half-width are read).</param>
    /// <param name="trail">The trail, which the game's ground is laid round.</param>
    /// <param name="lip">Where the Icefall's lip is, in metres up the game's valley.</param>
    /// <param name="span">Where the route ends, at Camp 1.</param>
    /// <param name="glacier">The game's glacier's own surface up the valley (GlacierShape's base).</param>
    public PeakFit(Survey survey, Valley plan, Trail trail, double lip, double span, Func<double, double> glacier)
    {
        _survey = survey;
        _plan = plan;
        _trail = trail;
        _glacier = glacier;
        _lip = lip;
        _span = span;
        _realLip = survey.Places["lip"];
        _baseCamp = survey.Line(Along(0)).Height;

        // The turn that best lays the real line on the game's ice's middle, at the map's scale.
        var ups = Enumerable.Range(0, 61).Select(i => Fitted.From + (Fitted.To - Fitted.From) * i / 60.0).ToArray();
        var game = ups.Select(u => (X: plan.Axis(u) / Scale, U: u / Scale)).ToArray();
        var real = ups.Select(u => survey.Line(Along(u))).Select(p => (p.East, p.North)).ToArray();
        _gameMiddle = (game.Average(p => p.X), game.Average(p => p.U));
        _realMiddle = (real.Average(p => p.East), real.Average(p => p.North));
        double dot = 0, cross = 0;
        for (var i = 0; i < ups.Length; i++)
        {
            var (gx, gu) = (game[i].X - _gameMiddle.X, game[i].U - _gameMiddle.U);
            var (re, rn) = (real[i].East - _realMiddle.East, real[i].North - _realMiddle.North);
            dot += gx * re + gu * rn;
            cross += gx * rn - gu * re;
        }
        var angle = Math.Atan2(cross, dot);
        _turn = (Math.Cos(angle), Math.Sin(angle));

        // The real line as the game's valley sees it, where it runs up the valley: from a little
        // below the Icefall's foot up the Cwm.
        var from = survey.Places["icefall-foot"] - 150;
        var count = (int)((survey.Length - from) / survey.Step) + 1;
        _lineUp = new double[count];
        _lineAcross = new double[count];
        for (var i = 0; i < count; i++)
        {
            var point = survey.Line(from + i * survey.Step);
            (_lineAcross[i], _lineUp[i]) = ToGame(point.East, point.North);
        }

        // The route's mean: how much lower the game's glacier lies than the real one, on average
        // from Base Camp to Camp 1, which the far walls are lowered by.
        _datum = Enumerable.Range(0, 101).Average(i =>
        {
            var u = span * i / 100;
            return glacier(u) - Scale * (survey.Line(Along(u)).Height - _baseCamp);
        });

        _leftEdge = Edges(-1);
        _rightEdge = Edges(1);
    }

    /// <summary>The height over the sea the game's height 0 stands for: the real glacier at Base Camp.</summary>
    public double BaseCamp => _baseCamp;

    /// <summary>How far along the real glacier's line the game's point <paramref name="upValley"/>
    /// metres up its valley stands, in metres: the lips on each other, a seventh the length.</summary>
    public double Along(double upValley) => _realLip + (upValley - _lip) / Scale;

    /// <summary>The game's point (x across, u up the valley) that the map's point stands for, with the
    /// map turned and scaled alone, as far from the ice.</summary>
    public (double X, double U) ToGame(double east, double north)
    {
        var (e, n) = (east - _realMiddle.East, north - _realMiddle.North);
        var x = _turn.Cos * e + _turn.Sin * n;
        var u = -_turn.Sin * e + _turn.Cos * n;
        return ((x + _gameMiddle.X) * Scale, (u + _gameMiddle.U) * Scale);
    }

    /// <summary>The map's point that the game's point stands for, turned and scaled alone.</summary>
    public (double East, double North) Far(double x, double upValley)
    {
        var (gx, gu) = (x / Scale - _gameMiddle.X, upValley / Scale - _gameMiddle.U);
        return (_realMiddle.East + _turn.Cos * gx - _turn.Sin * gu, _realMiddle.North + _turn.Sin * gx + _turn.Cos * gu);
    }

    /// <summary>The map's point that the game's point stands for: <see cref="Far"/>, after the walls
    /// near the ice are moved across onto the game's ice's edges.</summary>
    public (double East, double North) Real(double x, double upValley)
    {
        var across = x - _plan.Axis(upValley);
        var half = _plan.Half(upValley);
        var outside = Math.Abs(across) - half;
        double moved;
        if (outside >= 0)
        {
            moved = Shift(upValley, Math.Sign(across)) * (1 - FieldNoise.Smooth(Moved.From, Moved.To, outside));
        }
        else
        {
            var (left, right) = (Shift(upValley, -1), Shift(upValley, 1));
            moved = left + (right - left) * Math.Clamp((across / half + 1) / 2, 0, 1);
        }
        return Far(x - moved, upValley);
    }

    /// <summary>The real ground's height at the game's point, in the game's metres: the map's height
    /// a seventh the size, over the game's glacier near the ice and the route's mean far off.</summary>
    public double Ground(double x, double upValley)
    {
        var (east, north) = Real(x, upValley);
        var height = _survey.Height(east, north);
        var across = x - _plan.Axis(upValley);
        var half = _plan.Half(upValley);
        var outside = Math.Abs(across) - half;
        var line = _survey.Line(Along(upValley));
        // Near the ice the heights count from the real ground where the game's ice's edges land, so
        // the walls rise from the game's ice there; across the ice, and farther out than their foot,
        // from the real line's, so they stand as high over the climber as the real ones over the route.
        var side = across >= 0 ? 1.0 : -1.0;
        var lifted = Edge(side, upValley) - line.Height;
        var from = line.Height + lifted * (outside >= 0 ? 1 - FieldNoise.Smooth(Foot.From, Foot.To, outside) : Math.Abs(across) / half);
        var risen = height - from;
        var near = _glacier(upValley) + Scale * risen * (risen > 0 ? Raised(upValley, side, outside) : 1);
        var far = Scale * (height - _baseCamp) + _datum;
        var counted = (1 - FieldNoise.Smooth(Counted.From, Counted.To, outside)) * Fitting(upValley);
        return far + (near - far) * counted;
    }

    /// <summary>How much of a point's height counts from the route's mean, as far off, rather than
    /// from the game's glacier, as near the ice: 0 near the ice and where the walls meet the game's
    /// own ground, 1 far off. Seen from a place on the route, that much of <see cref="Lift"/> is
    /// added to it.</summary>
    public double FarShare(double x, double upValley)
    {
        var counted = (1 - FieldNoise.Smooth(Counted.From, Counted.To, _plan.Outside(x, upValley))) * Fitting(upValley);
        return (1 - counted) * FieldNoise.Smooth(0, Meeting, OutsideGround(x, upValley));
    }

    /// <summary>How much higher the far mountains stand seen from <paramref name="eyeUp"/> metres up the
    /// valley than <see cref="Ground"/> has them: the game's glacier climbs some 45 m from Base Camp to
    /// Camp 1 where the real one, a seventh its size, climbs some 95, so the far peaks, laid on the
    /// route's mean, would stand too low seen from Base Camp and too high from Camp 1. Moved by this,
    /// they stand as high over the climber as the real ones over the real place.</summary>
    public double Lift(double eyeUp)
    {
        var u = Math.Clamp(eyeUp, 0, _span);
        return _glacier(u) - Scale * (_survey.Line(Along(u)).Height - _baseCamp) - _datum;
    }

    /// <summary>How far outside the game's ice a point is, in metres: under 0 on it.</summary>
    public double OutsideIce(double x, double upValley) => _plan.Outside(x, upValley);

    /// <summary>How far outside the game's own ground a point is, in metres: under 0 inside it, where
    /// the ground's meshes are drawn.</summary>
    public double OutsideGround(double x, double upValley)
    {
        var aside = Math.Abs(x - _trail.Aside(upValley)) - Reach;
        return Math.Max(aside, Math.Max(-Before - upValley, upValley - _span - After));
    }

    /// <summary>The height the walls' own mesh is drawn at: the game's ground's own where the two
    /// meet, at the edge of the ground's meshes (cut from <paramref name="ground"/>: the valley with
    /// these walls, or today's made-up ones while the ground is still cut from those), and the real
    /// ground a little way out.</summary>
    public double Drawn(double x, double upValley, Valley ground)
    {
        var meets = _glacier(upValley) + ground.Sides(x, upValley);
        return meets + (Ground(x, upValley) - meets) * FieldNoise.Smooth(0, Meeting, OutsideGround(x, upValley));
    }

    /// <summary>The height the real ground at the game's point stands at over the sea, in metres, and
    /// how far inside the real map it is (under 0 off it).</summary>
    public (double Altitude, double Inside) Altitude(double x, double upValley)
    {
        var (east, north) = Real(x, upValley);
        return (_survey.Height(east, north), _survey.Inside(east, north));
    }

    /// <summary>How high the walls stand over the game's glacier at a point (<see cref="IValleyWalls"/>):
    /// the real ground off the ice, nothing on it.</summary>
    public double Height(double x, double upValley) =>
        _plan.Outside(x, upValley) < 0 ? 0 : Ground(x, upValley) - _glacier(upValley);

    /// <summary>How far across the game's world a side's walls near the ice are moved before the map
    /// is turned and scaled: the real ice's middle onto the game's, the real edge onto the game's.</summary>
    private double Shift(double upValley, double side)
    {
        var line = _survey.Line(Along(upValley));
        var middle = LineAcross(upValley) - _plan.Axis(upValley);
        var edge = side * (Math.Min(line.Reach(side), Widest) * Scale - _plan.Half(upValley));
        return -(middle + edge) * Fitting(upValley);
    }

    /// <summary>How much the walls are fitted round the game's ice at a point up the valley: in full
    /// along the game's own ground, not at all well past its ends, where the map is the real one only
    /// turned and scaled and the real valley runs on its own way.</summary>
    private double Fitting(double upValley) =>
        FieldNoise.Smooth(-Before - 200, -Before + 30, upValley) * (1 - FieldNoise.Smooth(_span + After, _span + After + 250, upValley));

    /// <summary>How much higher the walls near the ice stand than the map's, a point outside the ice
    /// on a side: as many times as they stand farther from the ice's middle than the real ones do from
    /// the real line, moved across onto the game's wider ice, so they fill as much of the sky.</summary>
    private double Raised(double upValley, double side, double outside)
    {
        if (outside <= 0)
        {
            return 1;
        }
        var half = _plan.Half(upValley);
        var pushed = side * Shift(upValley, side);
        var raised = (half + outside) / (Math.Max(half - pushed, 0.3 * half) + outside);
        return Math.Clamp(raised, 0.75, 1.6);
    }

    /// <summary>The real ground's height at the game's ice's edge on a side, a point up the valley:
    /// read from the table, held past its ends.</summary>
    private double Edge(double side, double upValley)
    {
        var table = side > 0 ? _rightEdge : _leftEdge;
        var at = Math.Clamp((upValley - EdgeFrom) / EdgeStep, 0, table.Length - 1);
        var i = Math.Min((int)at, table.Length - 2);
        return table[i] + (table[i + 1] - table[i]) * (at - i);
    }

    /// <summary>The real ground's heights where the game's ice's edge on a side lands on the map, up
    /// the whole valley, smoothed along it.</summary>
    private double[] Edges(double side)
    {
        var count = (int)((_span - 2 * EdgeFrom) / EdgeStep) + 1;
        var raw = new double[count];
        for (var i = 0; i < count; i++)
        {
            var u = EdgeFrom + i * EdgeStep;
            var (east, north) = Real(_plan.Axis(u) + side * _plan.Half(u), u);
            raw[i] = _survey.Height(east, north);
        }
        var reach = (int)Math.Ceiling(3 * EdgeBlur / EdgeStep);
        var weights = Enumerable.Range(-reach, 2 * reach + 1).Select(k => Math.Exp(-0.5 * Math.Pow(k * EdgeStep / EdgeBlur, 2))).ToArray();
        var smooth = new double[count];
        for (var i = 0; i < count; i++)
        {
            double sum = 0, weight = 0;
            for (var k = -reach; k <= reach; k++)
            {
                var j = Math.Clamp(i + k, 0, count - 1);
                sum += raw[j] * weights[k + reach];
                weight += weights[k + reach];
            }
            smooth[i] = sum / weight;
        }
        return smooth;
    }

    /// <summary>How far across the game's valley the real line runs at a point up it, with the map
    /// turned and scaled alone: held at the ends of the stretch where it runs up the valley.</summary>
    private double LineAcross(double upValley)
    {
        var ups = _lineUp;
        if (upValley <= ups[0])
        {
            return _lineAcross[0];
        }
        for (var i = 1; i < ups.Length; i++)
        {
            if (ups[i] >= upValley && ups[i] > ups[i - 1])
            {
                var share = (upValley - ups[i - 1]) / (ups[i] - ups[i - 1]);
                return _lineAcross[i - 1] + (_lineAcross[i] - _lineAcross[i - 1]) * share;
            }
        }
        return _lineAcross[^1];
    }
}
