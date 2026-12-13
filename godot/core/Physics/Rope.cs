using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A rope as saves keep it: its anchors, its length, and each point between them.</summary>
/// <param name="Still">Whether it lay still through the last step it moved in.</param>
public sealed record RopeSave(string Id, Pair From, Pair To, double Length, IReadOnlyList<ParticleSave> Points, bool Still);

/// <summary>
/// A fixed rope between two anchors: a chain of points under Verlet integration, each link no
/// longer than its share of the rope, so it sags, lies on the ground and swings, and never
/// stretches. Each point is also tethered to both anchors by the rope between them, so a long
/// chain holds in a few iterations.
///
/// A cowstail runs on it through a carabiner, which slides: where it is on the rope, a slide, is
/// metres along it from its first anchor. A climber is held where the rope's length lets them be:
/// no further from its two anchors together than the rope and two cowstails, an ellipse around
/// them. That holds them as a rope does, and it can't give under a heavy climber as a chain of
/// light points would. Each climber is held as if alone on it. A jumar that grips the rope holds
/// them the same way, by the rope on each side of it: a circle around each anchor.
/// </summary>
public sealed class Rope
{
    /// <summary>The links' length, about: the engine's number, not the mountain's.</summary>
    public const double LinkMetres = 1;

    private readonly Particle _from;
    private readonly Particle _to;
    private readonly Particle[] _points;
    private readonly Particle[] _chain;
    private readonly Link[] _links;
    private readonly Tether[] _tethers;

    /// <summary>Each link's length, its share of the rope.</summary>
    private readonly double _link;

    private bool _still;

    private Rope(string id, Particle from, Particle to, double length, Particle[] points, bool still)
    {
        Id = id;
        Length = length;
        _from = from;
        _to = to;
        _points = points;
        _still = still;
        var between = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
        if (!(length >= between))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The rope {id} is shorter than the way between its anchors"));
        }
        _chain = [from, .. points, to];
        _link = length / (points.Length + 1);
        _links = new Link[_chain.Length - 1];
        for (var index = 0; index < _links.Length; index++)
        {
            _links[index] = new Link(Point(index), _chain[index + 1], index == 0 ? 0 : 1, index == points.Length ? 0 : 1);
        }
        _tethers = new Tether[points.Length * 2];
        for (var index = 0; index < points.Length; index++)
        {
            _tethers[index * 2] = new Tether(points[index], from, (index + 1) * _link);
            _tethers[index * 2 + 1] = new Tether(points[index], to, (points.Length - index) * _link);
        }
    }

    public string Id { get; }

    public double Length { get; }

    /// <summary>A rope laid straight from one anchor to the other, out of the ground: it falls into place.</summary>
    public static Rope Laid(string id, Point from, Point to, double length, Terrain terrain)
    {
        var links = Math.Max(1, JsMath.Round(length / LinkMetres));
        var points = new List<Particle>();
        for (var index = 0; index < links - 1; index++)
        {
            var share = (index + 1) / links;
            var point = new Point(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share);
            var placed = terrain.Holds(point) ? terrain.Nearest(point) : point;
            points.Add(new Particle(placed.X, placed.Y));
        }
        var (start, end) = (new Particle(from.X, from.Y), new Particle(to.X, to.Y));
        return new Rope(id, start, end, length, [.. points], false);
    }

    public static Rope Load(RopeSave save)
    {
        var (fromX, fromY) = save.From;
        var (toX, toY) = save.To;
        var (from, to) = (new Particle(fromX, fromY), new Particle(toX, toY));
        Particle[] points = [.. save.Points.Select(Particle.Load)];
        return new Rope(save.Id, from, to, save.Length, points, save.Still);
    }

    public RopeSave Save() => new(
        Id,
        new Pair(_from.X, _from.Y),
        new Pair(_to.X, _to.Y),
        Length,
        [.. _points.Select(point => point.Save())],
        _still);

    /// <summary>Whether it runs down a face of ice, as the fixed rope down a step does: one anchor at
    /// the face's lip, a cowstail's height below it at most, or above it, and the other lower than
    /// the face's middle. A rope across a crevasse, anchored at both lips, runs down neither side.</summary>
    public bool RunsDown(Face face, double reach)
    {
        // The two anchors from the lower up, as a stable sort by height has them.
        var (low, high) = _to.Y < _from.Y ? (_to, _from) : (_from, _to);
        var middle = (face.TopHeight + face.FootHeight) / 2;
        return low.Y < middle && high.Y >= face.TopHeight - reach;
    }

    /// <summary>Where it is: its anchors and every point between, for the rendering.</summary>
    public IReadOnlyList<Point> Shape => [.. _chain.Select(point => new Point(point.X, point.Y))];

    /// <summary>Whether it lay still through the last step it moved in: then it waits for a climber.</summary>
    public bool Resting => _still;

    /// <summary>After a step it moved in, notes whether any of its points went further than
    /// <paramref name="metres"/>.</summary>
    public void Rest(double metres)
    {
        _still = _points.All(point => point.Moved() <= metres);
    }

    public void Integrate(double gravity, double seconds)
    {
        foreach (var point in _points)
        {
            point.Integrate(gravity, seconds);
        }
    }

    /// <summary>Gives back what a link has stretched, then keeps each point within its tethers.</summary>
    public void Relax()
    {
        foreach (var (from, to, fromShare, toShare) in _links)
        {
            var x = to.X - from.X;
            var y = to.Y - from.Y;
            var distance = Math.Sqrt(x * x + y * y);
            if (distance > _link)
            {
                var pull = (distance - _link) / distance / (fromShare + toShare);
                from.Shift(x * pull * fromShare, y * pull * fromShare);
                to.Shift(-x * pull * toShare, -y * pull * toShare);
            }
        }
        foreach (var (point, anchor, reach) in _tethers)
        {
            Within(point, anchor, reach);
        }
    }

    public void Land(Terrain terrain, double friction)
    {
        foreach (var point in _points)
        {
            point.Land(terrain, friction);
        }
    }

    /// <summary>Where on it a carabiner would be nearest a point, and how far that is from the point.</summary>
    public (double Slide, double Distance) Nearest(Point point)
    {
        (double Slide, double Distance) best = (0, double.PositiveInfinity);
        for (var index = 0; index < _links.Length; index++)
        {
            var link = _links[index];
            var share = Share(link, point);
            var distance = Distance(Along(link, share), point);
            if (distance < best.Distance)
            {
                best = ((index + share) * _link, distance);
            }
        }
        return best;
    }

    /// <summary>Where a carabiner at <paramref name="slide"/> is: on the link it's on, as far along it.</summary>
    public Point At(double slide)
    {
        var index = LinkAt(slide);
        var share = Math.Min(Math.Max(slide / _link - index, 0), 1);
        return Along(LinkOf(index), share);
    }

    /// <summary>Slides a carabiner from where it is to the point of the rope nearest a climber a
    /// cowstail of <paramref name="reach"/> away, link by link: it runs along the rope, and can't jump
    /// across a loop of it. It stops where the rope on each side of it still reaches them
    /// (<see cref="Reaching"/>).</summary>
    public double SlideToward(double slide, Point climber, double reach) => Reaching(NearestFrom(slide, climber), climber, reach);

    /// <summary>The place nearest <paramref name="slide"/> where a carabiner can be with its climber
    /// at <paramref name="point"/>: no nearer an anchor than leaves rope on that side, with a cowstail
    /// of <paramref name="reach"/>, to reach them, as a jumar that grips there asks
    /// (<see cref="LetsAt"/>). The chain's links lie only about where the rope does: a climber past
    /// its last anchor lifts the rope's end to them, where the chain's nearest point is the anchor,
    /// and a jumar that gripped there would snap them back to it when they slip (#305). Wherever the
    /// rope lets them be (<see cref="Lets"/>) there is such a place; further out, where it's least
    /// short of them on both sides.</summary>
    public double Reaching(double slide, Point point, double reach)
    {
        var least = Distance(point, _from) - reach;
        var most = Length + reach - Distance(point, _to);
        var within = least <= most ? Math.Min(Math.Max(slide, least), most) : (least + most) / 2;
        return Math.Min(Math.Max(within, 0), Length);
    }

    /// <summary>The point of the rope nearest a point, going link by link from <paramref name="slide"/>.</summary>
    private double NearestFrom(double slide, Point point)
    {
        var index = LinkAt(slide);
        var share = Share(LinkOf(index), point);
        var distance = Distance(Along(LinkOf(index), share), point);
        ReadOnlySpan<int> steps = [-1, 1];
        foreach (var step in steps)
        {
            for (var next = index + step; next >= 0 && next < _links.Length; next += step)
            {
                var nextShare = Share(LinkOf(next), point);
                var nextDistance = Distance(Along(LinkOf(next), nextShare), point);
                if (nextDistance >= distance)
                {
                    break;
                }
                index = next;
                share = nextShare;
                distance = nextDistance;
            }
        }
        return (index + share) * _link;
    }

    /// <summary>Whether the rope lets a climber clipped to it be at a point, with a cowstail of
    /// <paramref name="reach"/>.</summary>
    public bool Lets(Point point, double reach) => OverReach(point, reach) <= 0;

    /// <summary>Puts a falling climber back where the rope lets them be, if they've gone past it.</summary>
    public void Hold(Particle body, double reach)
    {
        var over = OverReach(body, reach);
        if (over <= 0)
        {
            return;
        }
        var fromX = body.X - _from.X;
        var fromY = body.Y - _from.Y;
        var toX = body.X - _to.X;
        var toY = body.Y - _to.Y;
        var fromDistance = Math.Sqrt(fromX * fromX + fromY * fromY);
        var toDistance = Math.Sqrt(toX * toX + toY * toY);
        // The way the sum of the two distances grows fastest, out across the ellipse.
        var outX = fromX / fromDistance + toX / toDistance;
        var outY = fromY / fromDistance + toY / toDistance;
        var outward = outX * outX + outY * outY;
        if (outward > 0)
        {
            body.Shift(-over * outX / outward, -over * outY / outward);
        }
    }

    /// <summary>Whether the rope lets a climber be at a point when their jumar grips it at
    /// <paramref name="slide"/>: no further from each anchor than the rope on that side of the jumar
    /// and a cowstail of <paramref name="reach"/>.</summary>
    public bool LetsAt(double slide, Point point, double reach) =>
        Distance(point, _from) <= slide + reach && Distance(point, _to) <= Length - slide + reach;

    /// <summary>Puts a falling climber whose jumar grips the rope at <paramref name="slide"/> back
    /// where the rope lets them be, if they've gone past it.</summary>
    public void HoldAt(double slide, Particle body, double reach)
    {
        Within(body, _from, slide + reach);
        Within(body, _to, Length - slide + reach);
    }

    /// <summary>Pulls the point of the rope nearest a carabiner to within a cowstail of its climber.</summary>
    public void Follow(double slide, Point climber, double reach)
    {
        if (_points.Length > 0)
        {
            var index = Math.Min(Math.Max(JsMath.Round(slide / _link), 1), _points.Length);
            Within(Point(Whole(index)), climber, reach);
        }
    }

    /// <summary>How much further a point is from the two anchors together than the rope lets it be.</summary>
    private double OverReach(Point point, double reach) => Distance(point, _from) + Distance(point, _to) - Length - 2 * reach;

    private int LinkAt(double slide) => Whole(Math.Min(Math.Max(Math.Floor(slide / _link), 0), _links.Length - 1));

    private Link LinkOf(int index) =>
        index >= 0 && index < _links.Length
            ? _links[index]
            : throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The rope {Id} has no link {index}"));

    private Particle Point(int index) =>
        index >= 0 && index < _chain.Length
            ? _chain[index]
            : throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The rope {Id} has no point {index}"));

    /// <summary>A whole number the sums gave as a number, as an index: −1, no index, for what isn't
    /// one, as JavaScript finds nothing at an index that isn't.</summary>
    private static int Whole(double index) => double.IsFinite(index) ? (int)index : -1;

    /// <summary>Moves a point toward <paramref name="toward"/> until it's no further from it than
    /// <paramref name="reach"/>.</summary>
    private static void Within(Particle point, Point toward, double reach)
    {
        var x = toward.X - point.X;
        var y = toward.Y - point.Y;
        var distance = Math.Sqrt(x * x + y * y);
        if (distance > reach)
        {
            var pull = (distance - reach) / distance;
            point.Shift(x * pull, y * pull);
        }
    }

    /// <summary>How far along a link, from 0 to 1, its point nearest <paramref name="point"/> is.</summary>
    private static double Share(Link link, Point point)
    {
        var x = link.To.X - link.From.X;
        var y = link.To.Y - link.From.Y;
        var squared = x * x + y * y;
        if (squared == 0)
        {
            return 0;
        }
        var projected = ((point.X - link.From.X) * x + (point.Y - link.From.Y) * y) / squared;
        return Math.Min(Math.Max(projected, 0), 1);
    }

    private static Point Along(Link link, double share) =>
        new(link.From.X + (link.To.X - link.From.X) * share, link.From.Y + (link.To.Y - link.From.Y) * share);

    private static double Distance(Point from, Point to)
    {
        var x = to.X - from.X;
        var y = to.Y - from.Y;
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>Two points of the chain that may be no further apart than a link.</summary>
    /// <param name="FromShare">How much of a correction its first end takes: an anchor takes none.</param>
    /// <param name="ToShare">How much of it its other end takes.</param>
    private readonly record struct Link(Particle From, Particle To, double FromShare, double ToShare);

    /// <summary>A point of the chain, and the anchor it may be no further from than the rope between them.</summary>
    private readonly record struct Tether(Particle Point, Particle Anchor, double Reach);
}
