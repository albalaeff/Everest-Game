using Everest.Simulation;

namespace Everest.Physics;

// The parts of a climber that `climber.ts` keeps to itself (#414): a cowstail's carabiner on its
// rope, the rung they stand on, the picks in the ice, a rappel and a fall going on.

/// <summary>A cowstail's carabiner, or its jumar, on a rope: it runs along it, or grips it where it
/// is.</summary>
internal sealed class Carabiner(Rope rope, double slide)
{
    private double _slide = slide;

    public Rope Rope { get; } = rope;

    public CarabinerSave Save() => new(Rope.Id, _slide);

    /// <summary>Where it is on its rope.</summary>
    public Point At => Rope.At(_slide);

    /// <summary>Another carabiner on the same rope, at the same place.</summary>
    public Carabiner Beside() => new(Rope, _slide);

    /// <summary>Slides along the rope to where it's nearest the climber, a cowstail of
    /// <paramref name="reach"/> away, and where the rope still reaches them from both its anchors:
    /// where it would hold them, gripping.</summary>
    public void SlideToward(Point climber, double reach) => _slide = Rope.SlideToward(_slide, climber, reach);

    /// <summary>Whether the rope lets its climber be at a point: anywhere its length reaches while
    /// this runs along it, and within the rope on each side of it while it
    /// <paramref name="grips"/>.</summary>
    public bool Lets(Point point, double reach, bool grips) =>
        grips ? Rope.LetsAt(_slide, point, reach) : Rope.Lets(point, reach);

    /// <summary>Puts a falling climber back where the rope lets them be, if they've gone past it.</summary>
    public void Hold(Particle body, double reach, bool grips)
    {
        if (grips)
        {
            Rope.HoldAt(_slide, body, reach);
        }
        else
        {
            Rope.Hold(body, reach);
        }
    }

    /// <summary>Pulls the rope after the climber, to within the cowstail's reach.</summary>
    public void Pull(Point climber, double reach) => Rope.Follow(_slide, climber, reach);
}

/// <summary>Where on a ladder a climber stands: <paramref name="rung"/> metres along it.</summary>
internal sealed class OnLadder(Ladder ladder, double rung)
{
    public Ladder Ladder { get; } = ladder;

    public double Rung { get; } = rung;

    public static OnLadder Load(OnLadderSave save, Slope slope) => new(slope.Ladder(save.Ladder), save.Rung);

    public OnLadderSave Save() => new(Ladder.Id, Rung);

    public Point Point => Ladder.Point(Rung);
}

/// <summary>A pick in the ice: where it is along the ground, and whose hand's tool it is (#344).</summary>
internal readonly record struct InIce(double Along, Hand Hand);

/// <summary>
/// A climber on the ice: on a face too steep to walk, on their front points, hanging from the pick
/// they swung in last. Their feet go up until that pick is at their shoulder and down until their
/// arm is straight; to go further they swing the next one in. A pick that bites soundly has them
/// kick their feet up under it on their own, until they hang from it on a bent arm (#372). With
/// two tools the other hand's pick stays in the ice while the next goes in, if they take the tools
/// in turns; on the axe alone, there's a moment with none.
/// </summary>
/// <param name="picks">The picks in the ice, a hand's at most each: the one they hang from first.</param>
/// <param name="poor">Whether the pick they hang from bites poorly: swung at full stretch, or into
/// brittle ice.</param>
/// <param name="rising">Whether they're stepping up under the pick they hang from on their own, as
/// it bit soundly: until it's <c>IceClimb.Pull</c> above their feet, or over the lip it's planted
/// past.</param>
/// <param name="biting">How long until the pick they swung in last has bitten, in seconds: they
/// step up under it on their own only after (<c>IceClimb.Swing</c>).</param>
internal sealed class OnIce(Face face, IReadOnlyList<InIce> picks, bool poor, bool rising = false, double biting = 0)
{
    public Face Face { get; } = face;

    public IReadOnlyList<InIce> Picks { get; set; } = picks;

    public bool Poor { get; set; } = poor;

    public bool Rising { get; set; } = rising;

    public double Biting { get; set; } = biting;

    /// <summary>A save's picks, each with its hand: one from before the hands has the right's first.</summary>
    public static OnIce? Load(OnIceSave save, Slope slope)
    {
        var face = slope.Faces.At(save.At);
        var picks = save.Picks
            .Select((along, index) => new InIce(
                along,
                save.Hands is { } hands && index < hands.Count ? hands[index] : index == 0 ? Hand.Right : Hand.Left))
            .ToArray();
        return face is null ? null : new OnIce(face, picks, save.Poor, save.Rising ?? false, save.Biting ?? 0);
    }

    public OnIceSave Save() => new(
        (Face.From + Face.To) / 2,
        [.. Picks.Select(pick => pick.Along)],
        [.. Picks.Select(pick => pick.Hand)],
        Poor,
        Rising ? true : null,
        Biting > 0 ? Biting : null);

    /// <summary>The pick they hang from, along the ground.</summary>
    public double Hold => Picks.Count > 0 ? Picks[0].Along : Face.Top;

    /// <summary>The hand whose tool goes next, taking them in turns: the one they don't hang from.</summary>
    public Hand Free => Picks.Count > 0 && Picks[0].Hand == Hand.Left ? Hand.Right : Hand.Left;
}

/// <summary>
/// What a swing does, judged on the climber as they are (<c>Climber.JudgeSwing</c>): the crampons'
/// step down from the lip they stand at onto its face, the axe planted over the lip; the first pick
/// into a face, from their feet or from a hang against it, after which they stand on its ice
/// (<see cref="First.Stand"/>, along the ground, from a hang); or the next pick into the face
/// they're on.
/// </summary>
internal abstract record Swung
{
    public sealed record StepDown(Face Face, double Lip) : Swung;

    public sealed record First(Face Face, double Along, bool Poor, double? Stand) : Swung;

    public sealed record Next(double Along, bool Poor) : Swung;
}

/// <summary>
/// A climber lowering themselves down a face of ice on the fixed rope that runs down it, as on the
/// mountain's fixed lines: the rope through their descender, their front points on the ice, their
/// cowstails on the rope. Their feet go down the face, or back up it on the jumar.
/// </summary>
internal sealed class Lowering(Face face)
{
    public Face Face { get; } = face;

    public static Lowering? Load(LoweringSave save, Slope slope)
    {
        var face = slope.Faces.At(save.At);
        return face is null ? null : new Lowering(face);
    }

    public LoweringSave Save() => new((Face.From + Face.To) / 2);
}

/// <summary>A fall going on: the body, where it began, and what the fall's record will say.</summary>
internal sealed class Falling
{
    private readonly double _top;
    private double _lowest;
    private double _speed;

    /// <summary>Where the body was when the step began, across the glacier too.</summary>
    private double _startX;
    private double _startY;
    private double _startSide;

    public Falling(Particle body, int step, double top, double lowest, double speed, FromSave? from)
    {
        Body = body;
        Step = step;
        _top = top;
        _lowest = lowest;
        _speed = speed;
        From = from;
        _startX = body.X;
        _startY = body.Y;
    }

    public Particle Body { get; }

    public int Step { get; }

    public FromSave? From { get; }

    /// <summary>Whether the body touched the ground in the last sub-step.</summary>
    public bool Grounded { get; set; }

    /// <summary>The hardest it has hit the ground, in m/s into it.</summary>
    public double Impact { get; set; }

    /// <summary>Whether the climber holds on where they hang, climbing back up their rope: gravity
    /// has them no more.</summary>
    public bool Holding { get; set; }

    /// <summary>Whether the ladder they stood on broke under them, whether for sliding off its lip
    /// under two (#256), and whether a partner has pulled them up (#209).</summary>
    public bool Broke { get; set; }

    public bool TwoOn { get; set; }

    public bool Pulled { get; set; }

    /// <summary>Who has hauled them so far (#212).</summary>
    public IReadOnlyList<string> Pullers { get; set; } = [];

    /// <summary>Where along the ground the lip they climb back to is, off a ladder that broke.</summary>
    public double? Lip { get; set; }

    /// <summary>The hardest landing judged for what it injured so far (#241), and whether the
    /// hardest landing was onto a face of ice, not ground they could stand on.</summary>
    public double Judged { get; set; }

    public bool OnFace { get; set; }

    /// <summary>
    /// Off the trail on the glacier's own ground (#338), the fall goes across the glacier as well as
    /// along it: how far to the right of the trail's middle the body was a sub-step ago, the climber's
    /// side being where it is now, so the two make its speed across, as a <see cref="Particle"/>'s do
    /// along. None for a fall on the route's line, which keeps its side.
    /// </summary>
    public double? OldSide { get; set; }

    /// <summary>Whether it falls on the glacier's own ground, across it as well as along.</summary>
    public bool OnGlacier => OldSide is not null;

    public static Falling Load(FallingSave save) => new(
        Particle.Load(save.Body),
        save.Step,
        save.Top,
        save.Lowest,
        save.Speed,
        save.From)
    {
        Grounded = save.Grounded,
        Impact = save.Impact ?? 0,
        Holding = save.Holding ?? false,
        Broke = save.Broke ?? false,
        TwoOn = save.TwoOn ?? false,
        Pulled = save.Pulled ?? false,
        Pullers = save.Pullers ?? [],
        Lip = save.Lip,
        Judged = save.Judged ?? 0,
        OnFace = save.OnFace ?? false,
        OldSide = save.OldSide,
    };

    public FallingSave Save() => new(
        Step,
        _top,
        _lowest,
        _speed,
        Grounded,
        Body.Save(),
        From,
        Impact,
        Holding,
        Broke ? true : null,
        TwoOn ? true : null,
        Pulled ? true : null,
        Lip,
        Pullers.Count == 0 ? null : [.. Pullers],
        Judged > 0 ? Judged : null,
        OnFace ? true : null,
        OldSide);

    /// <summary>A step begins, the body <paramref name="side"/> metres to the right of the trail's
    /// middle.</summary>
    public void BeginStep(double side)
    {
        _startX = Body.X;
        _startY = Body.Y;
        _startSide = side;
    }

    /// <summary>Notes the body's height and speed after a sub-step of <paramref name="seconds"/>, the
    /// body <paramref name="side"/> metres to the right of the trail's middle.</summary>
    public void Note(double seconds, double side)
    {
        _lowest = Math.Min(_lowest, Body.Y);
        _speed = Math.Max(_speed, Speed(seconds, side));
    }

    /// <summary>Whether the body lies still on the ground: it has moved less than
    /// <paramref name="speed"/> a second for a whole step of <paramref name="step"/> seconds, and is
    /// slower than that at its end, <paramref name="side"/> metres to the right of the trail's middle.</summary>
    public bool Resting(double speed, double step, double substep, double side)
    {
        var x = Body.X - _startX;
        var y = Body.Y - _startY;
        var across = OnGlacier ? side - _startSide : 0;
        var moved = Math.Sqrt(x * x + y * y + across * across);
        return Grounded && moved < speed * step && Speed(substep, side) < speed;
    }

    /// <summary>How fast the body went over the last sub-step of <paramref name="seconds"/>, in m/s:
    /// across the glacier too, on its own ground.</summary>
    private double Speed(double seconds, double side)
    {
        if (OldSide is not { } old)
        {
            return Body.Speed(seconds);
        }
        var (x, y, across) = (Body.X - Body.OldX, Body.Y - Body.OldY, side - old);
        return Math.Sqrt(x * x + y * y + across * across) / seconds;
    }

    public Fall Record(bool held, bool looseCrampon) => new(
        Step,
        _top - _lowest,
        _speed,
        Impact,
        held,
        looseCrampon ? true : null,
        Broke ? true : null,
        TwoOn ? true : null,
        Pulled ? true : null,
        Pullers.Count == 0 ? null : Pullers);
}
