using Everest.Core.Level;
using Everest.Core.Peaks;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Peaks;

public class PeakFitTests(ITestOutputHelper output)
{
    private static PeakFit Fit => Mountains.Fit;

    [Fact]
    public void ItsRouteIsTheLevels()
    {
        Assert.Equal(Mountains.Span, Mountains.TodaysSpan(), 6);
        var parts = Mountains.Parts();
        Assert.Equal(Mountains.Foot, parts["moraine"].To, 6);
        Assert.Equal(Mountains.Lip, parts["western-cwm"].From, 6);
    }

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
                Assert.True(at > -4 && at < 8, $"the ground at the {(side > 0 ? "right" : "left")} edge {u} up the valley stands {at:0.0} m over the ice");
                var beyond = Enumerable.Range(1, 10).Select(i => Fit.Height(edge + side * 20 * i, u)).ToArray();
                if (side > 0 && u < 0)
                {
                    // Right of the ice at Base Camp the real glacier turns away down the lower
                    // Khumbu: open ice and moraine falling away from the game's glacier, no wall.
                    Assert.True(beyond.Min() > -50 && beyond.Max() < 8, $"the ground right of the ice {u} up the valley runs from {beyond.Min():0.0} to {beyond.Max():0.0} m");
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
                var ground = Mountains.Glacier(u) + valley.Sides(x, u);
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
        // past the nearest 150 m (a thousand on the map), to within a few degrees. Low on the route
        // less so: there the game's ice runs straight on up to the lip, where the real Icefall comes
        // down at an angle to the Cwm, so straight ahead the game sees on past where the real
        // Icefall's side stands, and its walls stand farther off across its wider ice.
        var x = Mountains.TrailX(upValley);
        var eye = Mountains.Glacier(upValley) + 1.7;
        var (realEast, realNorth) = Fit.Real(x, upValley);
        var realEye = Mountains.Survey.Height(realEast, realNorth) + 2;
        var ahead = Fit.Far(x, upValley + 1);
        var here = Fit.Far(x, upValley);
        var facing = Math.Atan2(ahead.East - here.East, ahead.North - here.North);
        var errors = new List<double>();
        for (var turn = -180; turn < 180; turn += 5)
        {
            var a = turn * Math.PI / 180;
            var lift = Fit.Lift(upValley);
            var game = Skyline((d) =>
            {
                var (atX, atU) = (x + Math.Sin(a) * d, upValley + Math.Cos(a) * d);
                return Fit.Drawn(atX, atU, Mountains.Walled) + Fit.FarShare(atX, atU) * lift - eye;
            });
            var real = Skyline((d) =>
                Mountains.Survey.Height(realEast + Math.Sin(facing + a) * d / PeakFit.Scale, realNorth + Math.Cos(facing + a) * d / PeakFit.Scale) - realEye,
                PeakFit.Scale);
            errors.Add(game - real);
        }
        var mean = errors.Average(Math.Abs);
        var most = errors.Max(Math.Abs);
        output.WriteLine($"{upValley} m up: the skyline {mean:0.0} degrees off on average, {most:0.0} at most, {errors.Average():+0.0;-0.0} on the whole");
        Assert.True(mean < (upValley < 150 ? 7 : 5), $"the skyline is {mean:0.0} degrees off on average");
        Assert.True(most < (upValley < 150 ? 25 : 20), $"the skyline is {most:0.0} degrees off at most");
    }

    [Theory]
    // Up the valley from Camp 1: Lhotse at its head, Everest over the West Shoulder to the left,
    // Nuptse to the right; Pumori behind, back down it from Base Camp.
    [InlineData("Lhotse", 27.9617, 86.9333, 8516, 281, 0)]
    [InlineData("Everest", 27.9881, 86.9250, 8848, 281, -30)]
    [InlineData("Nuptse", 27.9670, 86.8866, 7861, 281, 35)]
    [InlineData("Lhotse", 27.9617, 86.9333, 8516, 0, 0)]
    [InlineData("Pumori", 28.0154, 86.8279, 7161, 0, 180)]
    public void TheSummitsStandWhereTheRouteSeesThem(string name, double latitude, double longitude, double summit, double upValley, double bearing)
    {
        var (east, north) = SurveyTests.At(latitude, longitude);
        var (x, u) = Mountains.Fit.ToGame(east, north);
        var (fromX, fromU) = (Mountains.TrailX(upValley), upValley);
        var turned = Math.Atan2(x - fromX, u - fromU) * 180 / Math.PI;
        var off = (turned - bearing + 540) % 360 - 180;
        output.WriteLine($"{name} from {upValley} m up stands {turned:0}° round from straight up the valley");
        Assert.True(Math.Abs(off) < 12, $"{name} stands {turned:0}° round from straight up the valley");
        // and as high in the sky as from the real place, to within a couple of degrees.
        var distance = Math.Sqrt((x - fromX) * (x - fromX) + (u - fromU) * (u - fromU));
        var seen = Mountains.Fit.Ground(x, u) + Mountains.Fit.FarShare(x, u) * Mountains.Fit.Lift(upValley);
        var game = Math.Atan2(seen - Mountains.Glacier(upValley), distance) * 180 / Math.PI;
        var (realEast, realNorth) = Mountains.Fit.Real(fromX, fromU);
        var real = Math.Atan2(summit - Mountains.Survey.Height(realEast, realNorth), distance / PeakFit.Scale) * 180 / Math.PI;
        Assert.True(Math.Abs(game - real) < 2.5, $"{name} stands {game:0.0}° high in the game's sky, {real:0.0}° in the real one");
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
