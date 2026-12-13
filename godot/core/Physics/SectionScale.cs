namespace Everest.Physics;

/// <summary>The real altitude of a section's two ends, in metres, from the knowledge base: plain
/// data, as a layout and a save keep it.</summary>
public sealed record SectionAltitude(double Start, double End);

/// <summary>
/// The scale a section is drawn at, and the altimeter's reading on it
/// (docs/conventions/slope-physics.md → The slope). Every section is drawn at the same share of
/// life, 1/<c>route.drawn-scale</c>, and the mountain's clock runs faster than that, the climber
/// with it, so a section takes its real hours. The real altitude goes from the start's to the end's
/// by the share of the section's width crossed, and the drawn ground's own ups and downs, above and
/// below the straight line between the ends, read at life size: a 10 m fall reads 10 m.
/// </summary>
public sealed class SectionScale
{
    private readonly Point _first;
    private readonly Point _last;

    public SectionScale(Terrain terrain, SectionAltitude altitude)
    {
        Altitude = altitude;
        _first = terrain.Point(0);
        _last = terrain.Point(terrain.Length);
    }

    public SectionAltitude Altitude { get; }

    /// <summary>The real altitude at a point of the section, in metres.</summary>
    public double AltitudeAt(Point point)
    {
        var (first, last, altitude) = (_first, _last, Altitude);
        var width = last.X - first.X;
        var share = width > 0 ? Math.Min(Math.Max((point.X - first.X) / width, 0), 1) : 0;
        var line = first.Y + (last.Y - first.Y) * share;
        return altitude.Start + (altitude.End - altitude.Start) * share + (point.Y - line);
    }

    /// <summary>How many real metres a drawn metre stands for: the real rise over the drawn one.</summary>
    public double Ratio
    {
        get
        {
            var drawn = _last.Y - _first.Y;
            if (drawn == 0)
            {
                throw new ArgumentException("A section that neither rises nor falls has no scale of its own");
            }
            return (Altitude.End - Altitude.Start) / drawn;
        }
    }
}
