using Everest.Core.Level;
using Everest.Core.Peaks;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Peaks;

public class PeakFitTests(ITestOutputHelper output)
{
    private static PeakFit Fit => Mountains.Fit;

    [Fact]
    public void ItLaysTheRealLipOnTheGamesAndTheRouteASeventhItsLength()
    {
        var places = Mountains.Survey.Places;
        Assert.Equal(places["lip"], Fit.Along(Mountains.Lip), 6);
        // Base Camp and Camp 1 land within a few hundred metres of the real ones, on a route of 2 km.
        Assert.InRange(Fit.Along(0) - places["base-camp"], -100, 600);
        Assert.InRange(Fit.Along(Mountains.Span) - places["camp-1"], -500, 300);
    }

    [Fact]
    public void ItNeverFoldsTheMap()
    {
        // Each small square of the game's world stands for a patch of the map the same way round, of
        // about 49 times its size: from a fifth of that to five times, never turned over.
        const double step = 0.5;
        var worst = (Least: double.MaxValue, Most: 0.0);
        for (var u = -600.0; u <= 1200; u += 15)
        {
            for (var x = -1500.0; x <= 1500; x += 15)
            {
                var (e0, n0) = Fit.Real(x - step, u);
                var (e1, n1) = Fit.Real(x + step, u);
                var (e2, n2) = Fit.Real(x, u - step);
                var (e3, n3) = Fit.Real(x, u + step);
                var det = ((e1 - e0) * (n3 - n2) - (n1 - n0) * (e3 - e2)) / (4 * step * step);
                worst = (Math.Min(worst.Least, det), Math.Max(worst.Most, det));
                Assert.True(det > 49 / 5.0 && det < 49 * 5.0, $"the map's patch at x {x}, up {u} is {det:0.0} times the game's");
            }
        }
        output.WriteLine($"patches from {worst.Least:0.0} to {worst.Most:0.0} times the game's");
    }

    [Fact]
    public void TheWallsRiseFromTheGamesIceAtItsEdges()
    {
        for (var u = -100.0; u <= 420; u += 10)
        {
            foreach (var side in new[] { -1.0, 1.0 })
            {
                var edge = Mountains.Plan.Axis(u) + side * Mountains.Plan.Half(u);
                // At the ice's edge the ground stands on the glacier, within the real ice's own
                // swell and the ground's bumps across it.
                var at = Fit.Height(edge + side * 0.5, u);
                Assert.True(at > -3 && at < 4, $"the ground at the {(side > 0 ? "right" : "left")} edge {u} up the valley stands {at:0.0} m over the ice");
                var beyond = Enumerable.Range(1, 10).Select(i => Fit.Height(edge + side * 20 * i, u)).ToArray();
                if (side > 0 && u < 90)
                {
                    // Right of the ice below the Icefall the real glacier turns away down the lower
                    // Khumbu: open ice and moraine falling away from the game's glacier, no wall.
                    Assert.True(beyond.Min() > -50 && beyond.Max() < 5, $"the ground right of the ice {u} up the valley runs from {beyond.Min():0.0} to {beyond.Max():0.0} m");
                }
                else
                {
                    // Elsewhere the walls rise over the next couple of hundred metres.
                    Assert.True(beyond.Max() > 10, $"no wall within 200 m of the {(side > 0 ? "right" : "left")} edge at {u} up the valley");
                }
            }
        }
    }

    [Fact]
    public void ItMeetsTheGroundsOwnMeshesAtTheirEdge()
    {
        // The ground's meshes, cut from the valley with these walls, and the walls' own mesh stand at
        // the same height where one gives way to the other.
        var valley = Mountains.Walled;
        for (var u = -PeakFit.Before; u <= Mountains.Span + PeakFit.After; u += 7)
        {
            foreach (var side in new[] { -1.0, 1.0 })
            {
                var x = Mountains.TrailX(u) + side * PeakFit.Reach;
                var ground = Mountains.Glacier.At(u) + valley.Sides(x, u);
                var off = Fit.Drawn(x, u, valley) - ground;
                Assert.True(Math.Abs(off) < 2, $"the walls' mesh stands {off:0.00} m off the ground's {(side > 0 ? "right" : "left")} of the trail {u} up the valley");
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(180)]
    [InlineData(230)]
    [InlineData(281)]
    public void TheSkylineIsTheRealOneSeenFromTheSamePlace(double upValley)
    {
        // All round, the mountains stand as high in the sky as the real ones do from the real place,
        // past the nearest 150 m (a thousand on the map), to within a few degrees.
        var x = Mountains.TrailX(upValley);
        var eye = Mountains.Glacier.At(upValley) + 1.7;
        var (realEast, realNorth) = Fit.Real(x, upValley);
        var realEye = Mountains.Survey.Height(realEast, realNorth) + 2;
        var ahead = Fit.Far(x, upValley + 1);
        var here = Fit.Far(x, upValley);
        var facing = Math.Atan2(ahead.East - here.East, ahead.North - here.North);
        var errors = new List<double>();
        for (var turn = -180; turn < 180; turn += 5)
        {
            var a = turn * Math.PI / 180;
            var game = Skyline((d) => Fit.Drawn(x + Math.Sin(a) * d, upValley + Math.Cos(a) * d, Mountains.Walled) - eye);
            var real = Skyline((d) =>
                Mountains.Survey.Height(realEast + Math.Sin(facing + a) * d / PeakFit.Scale, realNorth + Math.Cos(facing + a) * d / PeakFit.Scale) - realEye,
                PeakFit.Scale);
            errors.Add(game - real);
        }
        var mean = errors.Average(Math.Abs);
        var most = errors.Max(Math.Abs);
        output.WriteLine($"{upValley} m up: the skyline {mean:0.0} degrees off on average, {most:0.0} at most, {errors.Average():+0.0;-0.0} on the whole");
        Assert.True(mean < 5, $"the skyline is {mean:0.0} degrees off on average");
        Assert.True(most < 20, $"the skyline is {most:0.0} degrees off at most");
    }

    /// <summary>The highest angle over the eye, in degrees, of a height (over the eye, in the game's
    /// metres when <paramref name="scale"/> is 1) seen out from 150 m to 6 km.</summary>
    private static double Skyline(Func<double, double> over, double scale = 1)
    {
        var best = -90.0;
        for (var d = 150.0; d < 6000; d = d * 1.01 + 0.5)
        {
            best = Math.Max(best, Math.Atan2(over(d) * (scale == 1 ? 1 : scale), d) * 180 / Math.PI);
        }
        return best;
    }
}
