namespace Everest.Physics;

/// <summary>A rescue line as saves keep it: where along the ground its anchor and its foot are, how
/// far its anchor has been built, 0 to 1, and who built it.</summary>
public sealed record RescueLineSave(string Id, double Top, double Foot, double Built, string By);

/// <summary>A rescue line as the picture and the agents see it: its anchor, its foot, the ground's
/// line it hangs down between them, and how far its anchor has been built.</summary>
public sealed record RescueLineView(string Id, double Top, double Foot, IReadOnlyList<Point> Shape, double Built);

/// <summary>
/// A rescue line (#241): the rope a rescuer anchors at the edge over a climber who lies where the
/// route doesn't reach, a crevasse's floor or a ledge down its wall, from their rescue kit: two
/// ice screws equalised at the lip and a rope down the ice to the climber. It hangs down the
/// ground's own line, from its anchor (<see cref="Top"/>) to where the climber lay when it was
/// thrown (<see cref="Foot"/>). Once built, a climber goes down it and back up it, held by it all
/// the way, and a casualty clipped to it is hauled up it. It's no fixed rope of the route: the
/// ground at its foot stays the dead end it was.
/// </summary>
/// <param name="top">Where along the ground its anchor is, at the lip.</param>
/// <param name="foot">Where along the ground its foot is, below.</param>
public sealed class RescueLine(string id, double top, double foot, string by, double built = 0)
{
    private double _built = built;

    public string Id { get; } = id;

    /// <summary>Where along the ground its anchor is, at the lip.</summary>
    public double Top { get; } = top;

    /// <summary>Where along the ground its foot is, below.</summary>
    public double Foot { get; } = foot;

    public string By { get; } = by;

    public static RescueLine Load(RescueLineSave save) => new(save.Id, save.Top, save.Foot, save.By, save.Built);

    public RescueLineSave Save() => new(Id, Top, Foot, _built, By);

    /// <summary>Whether its anchor is in and its rope is down: it holds a climber.</summary>
    public bool Ready => _built >= 1;

    /// <summary>How far its anchor has been built, 0 to 1.</summary>
    public double Progress => Math.Min(1, _built);

    /// <summary><paramref name="share"/> more of the anchor's work done. Whether that finished it.</summary>
    public bool Build(double share)
    {
        if (Ready)
        {
            return false;
        }
        var built = _built + share;
        _built = built >= 1 - 1e-9 ? 1 : built;
        return Ready;
    }

    /// <summary>The way along the ground from its anchor down to its foot.</summary>
    public int Down => Foot >= Top ? 1 : -1;

    /// <summary>Whether a point of the ground <paramref name="along"/> it is on its line, its ends included.</summary>
    public bool Holds(double along) => along >= Math.Min(Top, Foot) && along <= Math.Max(Top, Foot);

    /// <summary>The ground's line it hangs down, from its anchor to its foot, corner by corner.</summary>
    public IReadOnlyList<Point> Shape(Terrain terrain)
    {
        var points = new List<Point> { terrain.Point(Top) };
        var at = Top;
        while (true)
        {
            var corner = terrain.CornerAhead(at, Down);
            var past = Down > 0 ? corner >= Foot : corner <= Foot;
            if (past || corner == at)
            {
                break;
            }
            points.Add(terrain.Point(corner));
            at = corner;
        }
        points.Add(terrain.Point(Foot));
        return points;
    }

    public RescueLineView View(Terrain terrain) => new(Id, Top, Foot, Shape(terrain), Progress);
}
