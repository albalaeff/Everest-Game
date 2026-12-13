namespace Everest.Physics;

/// <summary>A corner of a face: how far along the ground it is, and how high.</summary>
public readonly record struct FaceCorner(double Along, double Y);

/// <summary>
/// A face of ice: a stretch of the ground too steep to walk, a wall or a crevasse's side, all of
/// it rising the same way along the ground, or all of it falling. Nobody walks it: a ladder stands
/// on it, or a climber goes up and down it on their ice tools and front points (<c>OnIce</c>). Its
/// foot is its lower end and its top the higher, wherever along the ground they are.
/// </summary>
public sealed class Face
{
    private readonly FaceCorner[] _corners;

    public Face(IReadOnlyList<FaceCorner> corners)
    {
        if (corners.Count < 2)
        {
            throw new ArgumentException("A face needs two corners at least");
        }
        _corners = [.. corners];
    }

    /// <summary>Where along the ground it starts.</summary>
    public double From => First.Along;

    /// <summary>Where along the ground it ends.</summary>
    public double To => Last.Along;

    /// <summary>The way along the ground that climbs it: 1 where it rises with the ground, −1 where
    /// it drops.</summary>
    public int Up => Last.Y > First.Y ? 1 : -1;

    /// <summary>Its lower end, along the ground.</summary>
    public double Foot => Up > 0 ? From : To;

    /// <summary>Its higher end, along the ground.</summary>
    public double Top => Up > 0 ? To : From;

    /// <summary>How high its foot is.</summary>
    public double FootHeight => Math.Min(First.Y, Last.Y);

    /// <summary>How high its top is.</summary>
    public double TopHeight => Math.Max(First.Y, Last.Y);

    private FaceCorner First => _corners[0];

    private FaceCorner Last => _corners[^1];

    /// <summary>Whether a point of the ground <paramref name="along"/> it is on it, its ends included.</summary>
    public bool Holds(double along) => along >= From && along <= To;

    /// <summary>Where along the ground it's <paramref name="height"/> high: its foot below it, its
    /// top above.</summary>
    public double AlongAt(double height)
    {
        if (height <= FootHeight)
        {
            return Foot;
        }
        if (height >= TopHeight)
        {
            return Top;
        }
        for (var index = 0; index < _corners.Length - 1; index++)
        {
            var corner = _corners[index];
            var next = _corners[index + 1];
            var (low, high) = corner.Y <= next.Y ? (corner, next) : (next, corner);
            if (height >= low.Y && height <= high.Y && high.Y > low.Y)
            {
                var share = (height - low.Y) / (high.Y - low.Y);
                return low.Along + (high.Along - low.Along) * share;
            }
        }
        return Top;
    }
}

/// <summary>
/// The ground as a climber can and can't walk it: its faces, each too steep to walk, and the runs
/// of walkable ground between them. A run the route doesn't reach, a ledge down a crevasse's wall
/// or the snow plugging its foot, is a dead end: nobody walks out of it, so a climber held by
/// their rope there still hangs on it, and one without a rope climbs out on their tools or waits
/// for a partner.
/// </summary>
public sealed class Faces
{
    /// <summary>How near a mark of the route is to a run's end to be on it: the engine's number.</summary>
    private const double Near = 1e-6;

    private readonly Face[] _faces;
    private readonly Run[] _runs;

    /// <summary>Whether the route reaches each run: one a ladder's end, a rope's anchor or the
    /// section's ends are on.</summary>
    private readonly bool[] _open;

    /// <summary>The faces and runs of <paramref name="terrain"/> as <paramref name="walking"/> takes
    /// it, the route's <paramref name="marks"/> (its ladders' ends and its ropes' anchors, along the
    /// ground) saying which runs it reaches.</summary>
    public Faces(Terrain terrain, Walking walking, IReadOnlyList<double> marks)
    {
        var faces = new List<Face>();
        var runs = new List<Run>();
        var corners = new List<FaceCorner>();
        Run? run = null;
        void CloseFace()
        {
            if (corners.Count >= 2)
            {
                faces.Add(new Face(corners));
            }
            corners = [];
        }
        void CloseRun()
        {
            if (run is { } closed)
            {
                runs.Add(closed);
            }
            run = null;
        }
        var points = terrain.Points;
        var alongs = terrain.Alongs;
        for (var index = 1; index < points.Count; index++)
        {
            var (fromX, fromY) = points[index - 1];
            var (toX, toY) = points[index];
            var from = alongs[index - 1];
            var to = alongs[index];
            var length = Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
            var steepness = Steepness.OfWay((toX - fromX) / length, (toY - fromY) / length);
            if (walking.SteeperUp(steepness) || walking.SteeperDown(steepness))
            {
                CloseRun();
                var turns = corners.Count >= 2 && (corners[^1].Y > corners[^2].Y) != (toY > fromY);
                if (turns)
                {
                    CloseFace();
                }
                if (corners.Count == 0)
                {
                    corners.Add(new FaceCorner(from, fromY));
                }
                corners.Add(new FaceCorner(to, toY));
            }
            else
            {
                CloseFace();
                run = run is { } going ? going with { To = to } : new Run(from, to);
            }
        }
        CloseFace();
        CloseRun();
        _faces = [.. faces];
        _runs = [.. runs];
        double[] ends = [0, terrain.Length, .. marks];
        _open = [.. _runs.Select(run => ends.Any(mark => mark >= run.From - Near && mark <= run.To + Near))];
    }

    /// <summary>Every face, in order along the ground.</summary>
    public IReadOnlyList<Face> All => _faces;

    /// <summary>The face a point of the ground <paramref name="along"/> it is on, or none: at a
    /// corner two faces share, the one further along.</summary>
    public Face? At(double along)
    {
        Face? found = null;
        foreach (var face in _faces)
        {
            if (face.Holds(along))
            {
                found = face;
            }
        }
        return found;
    }

    /// <summary>The face whose foot is within <paramref name="reach"/> metres along the ground of
    /// <paramref name="along"/>, or none: the one a climber standing there starts up.</summary>
    public Face? Above(double along, double reach) => Nearest(along, reach, face => face.Foot);

    /// <summary>The face whose top is within <paramref name="reach"/> metres along the ground of
    /// <paramref name="along"/>, or none: the one a climber standing at its lip starts down, and the
    /// one a pick planted over the lip is on.</summary>
    public Face? Below(double along, double reach) => Nearest(along, reach, face => face.Top);

    /// <summary>Whether the ground at <paramref name="along"/> is a dead end: walkable, but on a run
    /// the route doesn't reach, with no ladder, no rope and no way to walk out.</summary>
    public bool DeadEnd(double along)
    {
        var index = RunAt(along);
        return index >= 0 && !_open[index];
    }

    /// <summary>Where the route's ground begins again <paramref name="way"/> along the ground from a
    /// dead end at <paramref name="along"/> (#241): the nearer end of the first run the route
    /// reaches that way, the lip a rescuer stands at over a climber who lies in the dead end. None
    /// from ground that's no dead end, or where the ground ends first.</summary>
    public double? WayOut(double along, int way)
    {
        var index = RunAt(along);
        if (index < 0 || _open[index])
        {
            return null;
        }
        for (var next = index + way; next >= 0 && next < _runs.Length; next += way)
        {
            if (_open[next])
            {
                return way > 0 ? _runs[next].From : _runs[next].To;
            }
        }
        return null;
    }

    /// <summary>The first run that <paramref name="along"/> is on, its ends included, or −1.</summary>
    private int RunAt(double along) => Array.FindIndex(_runs, run => along >= run.From && along <= run.To);

    private Face? Nearest(double along, double reach, Func<Face, double> end)
    {
        Face? found = null;
        var away = reach;
        foreach (var face in _faces)
        {
            var distance = Math.Abs(end(face) - along);
            if (distance <= away)
            {
                found = face;
                away = distance;
            }
        }
        return found;
    }

    /// <summary>A stretch of the ground a climber walks from end to end, between the faces that
    /// stop them.</summary>
    private readonly record struct Run(double From, double To);
}
