using System.Globalization;

namespace Everest.Physics;

/// <summary>How far a boot sinks into the snow, in metres: frozen hard in the cold of the night,
/// and at its softest.</summary>
public sealed record SinkDepths(double Hard, double Soft);

/// <summary>
/// The snow underfoot, as the knowledge base has it (#357): how far a boot sinks into it down the
/// trail's packed middle and into snow nobody has trodden, frozen hard and at its softest; and what
/// walking in it costs, by the terrain factor of Pandolf's equation, a hard road's 1: on snow
/// <see cref="Factor"/>, and <see cref="Deeper"/> more for each metre a boot sinks.
/// </summary>
public sealed record SnowpackSettings(SinkDepths Trodden, SinkDepths Untrodden, double Factor, double Deeper);

/// <summary>How soft the snow is now, from 0, frozen hard in the cold of the night, to 1 at its
/// softest: the mountain's, by its hour and its weather (<c>SnowSoftness</c>, which the core below
/// can't make one of: whoever hands it to the physics wraps it).</summary>
public interface ISoftness
{
    double Now { get; }
}

/// <summary>Snow as soft as one number says, which nothing changes: frozen snow nothing softens, or
/// a test's.</summary>
public sealed record SteadySoftness(double Now) : ISoftness;

/// <summary>
/// The snow underfoot (#357): how far a boot sinks into it, and how much that slows a walker. Down
/// the trail's middle hundreds of boots have packed it, and it holds a boot within a centimetre or
/// two; past the trench they keep to, nobody's boots have trodden it, and a boot goes in deeper,
/// deeper still as the sun softens it or new snow falls. Walking on the level costs the terrain
/// factor times the speed squared, as Pandolf's equation has it, and the factor rises with the
/// depth a boot sinks, so a walker at the same effort goes as one over its square root: off the
/// trail, slower than on it, by the snow's at the same hour. On the trail's packed middle the walk
/// keeps the pace the route's hours are fitted to, and on bare ice and stones there's no snow to
/// slow it.
/// </summary>
public sealed class Snowpack
{
    /// <summary>Snow that nothing softens: the tests' mountains', unless a test softens it.</summary>
    public static readonly ISoftness Frozen = new SteadySoftness(0);

    /// <summary>How far either side of the trail's middle the boots have packed the snow hard, and
    /// past how far nobody's boots have trodden it, in metres: the engine's numbers, as the trail's
    /// width is (<c>Slope.TRAIL</c>), and the 3D picture's trodden snow is so. The second is
    /// TypeScript's <c>TRODDEN</c>, which C# can't name as <see cref="Trodden"/> is.</summary>
    public const double Packed = 0.3;
    public const double TroddenSide = 0.85;

    private readonly SnowpackSettings _settings;
    private readonly ISoftness _soft;
    private readonly IReadOnlyList<Stretch> _bare;

    /// <param name="bare">The stretches of the ground with no snow on them: its bare ice and its stones.</param>
    public Snowpack(SnowpackSettings settings, ISoftness soft, IReadOnlyList<Stretch> bare)
    {
        _settings = settings;
        _soft = soft;
        _bare = bare;
        var (trodden, untrodden, factor, deeper) = settings;
        double[] depths = [trodden.Hard, trodden.Soft, untrodden.Hard, untrodden.Soft];
        if (!(
            depths.All(depth => depth >= 0)
            && trodden.Hard <= trodden.Soft
            && untrodden.Hard <= untrodden.Soft
            && trodden.Hard <= untrodden.Hard
            && trodden.Soft <= untrodden.Soft))
        {
            throw new ArgumentException("A boot sinks no less into soft snow than into frozen, nor into untrodden than the trail's");
        }
        if (!(factor > 0 && deeper >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Snow costs a walker a factor above nought, not {factor}, {deeper}"));
        }
    }

    /// <summary>How trodden the snow is <paramref name="side"/> metres to the right of the trail's
    /// middle, 1 to 0: packed hard down the trench the boots keep to, and nobody's past it.</summary>
    public static double Trodden(double side)
    {
        var share = Math.Min(Math.Max((Math.Abs(side) - Packed) / (TroddenSide - Packed), 0), 1);
        return 1 - share * share * (3 - 2 * share);
    }

    /// <summary>How soft the snow is now, from 0 frozen hard to 1 at its softest.</summary>
    public double Softness => Math.Min(Math.Max(_soft.Now, 0), 1);

    /// <summary>How far a boot sinks into the snow <paramref name="along"/> the ground,
    /// <paramref name="side"/> metres to the right of the trail's middle, in metres: between the
    /// trail's and untrodden snow's by how trodden it is there, and between frozen hard and its
    /// softest by how soft it is now; none on bare ice or stones.</summary>
    public double Sink(double along, double side, double cover = 1) =>
        OnBare(along) ? 0 : Depth(Trodden(side)) * Math.Clamp(cover, 0, 1);

    /// <summary>The share of the trail's pace a walker keeps <paramref name="along"/> the ground,
    /// <paramref name="side"/> metres to the right of its middle: the square root of the terrain
    /// factor down the trail's middle over the one here, at the same hour; all of it on the trail's
    /// packed middle, and on bare ice and stones.</summary>
    public double Pace(double along, double side, double cover = 1)
    {
        if (cover <= 0 || Math.Abs(side) <= Packed || OnBare(along))
        {
            return 1;
        }
        var (_, _, factor, deeper) = _settings;
        var trail = factor + deeper * Depth(1);
        var here = factor + deeper * Depth(Trodden(side)) * Math.Min(1, cover);
        return here <= trail ? 1 : Math.Sqrt(trail / here);
    }

    /// <summary>How far a boot sinks into snow as <paramref name="trodden"/> as that, 1 to 0, now.</summary>
    private double Depth(double trodden)
    {
        var softness = Softness;
        var (packed, loose, _, _) = _settings;
        var onTrail = packed.Hard + (packed.Soft - packed.Hard) * softness;
        var untouched = loose.Hard + (loose.Soft - loose.Hard) * softness;
        return untouched + (onTrail - untouched) * trodden;
    }

    /// <summary>Whether the ground at <paramref name="along"/> has no snow on it.</summary>
    private bool OnBare(double along) => _bare.Any(stretch => along >= stretch.From && along <= stretch.To);
}
