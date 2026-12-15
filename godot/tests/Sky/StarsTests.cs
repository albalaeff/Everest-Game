using Everest.Core.Climbers;
using Everest.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Sky;

/// <summary>The real stars (#525): the catalogue the game draws, the cells the sky shader
/// finds them in, and how bright and what colour they are.</summary>
public class StarsTests(ITestOutputHelper output)
{
    private static readonly Lazy<IReadOnlyList<Star>> Catalogue = new(() => StarCatalogue.Read(Repository.Bytes("godot/sky/stars.bin")));

    private static IReadOnlyList<Star> Stars => Catalogue.Value;

    [Fact]
    public void TheCatalogueHoldsTheStarsToV7AndAHalfBrightestFirst()
    {
        Assert.InRange(Stars.Count, 25000, 27000);
        // Sirius first, at −1.44; nothing fainter than 7.5.
        Assert.Equal(-1.44, Stars[0].Magnitude, 0.01);
        var sirius = Earth.Way(101.2872, -16.7161);
        Assert.True(Stars[0].Way.AngleTo(sirius) < 0.01 * Math.PI / 180);
        Assert.All(Stars, star => Assert.InRange(star.Magnitude, -1.5, 7.5));
        for (var i = 1; i < Stars.Count; i++)
        {
            Assert.True(Stars[i].Magnitude >= Stars[i - 1].Magnitude);
        }
        // About 9,000 to V 6.5 over the whole sky, the naked eye's at a good site.
        var seen = Stars.Count(star => star.Magnitude <= 6.5);
        output.WriteLine($"{Stars.Count} stars, {seen} to V 6.5");
        Assert.InRange(seen, 8500, 9300);
    }

    [Fact]
    public void AboutFourThousandStarsToV6AndAHalfAreUpAtTheClimbsStart()
    {
        var sky = NightSky.At(new DateOnly(2026, 4, 20), 3);
        var up = Stars.Count(star => star.Magnitude <= 6.5 && sky.Seen(star.Way).Y > 0);
        output.WriteLine($"{up} stars to V 6.5 above the horizon at 03:00");
        Assert.InRange(up, 3800, 5000);
    }

    [Fact]
    public void EveryStarIsListedInTheCellOfEveryWayNearIt()
    {
        var cells = StarCells.Of(Stars);
        output.WriteLine($"{cells.Entries} entries, {StarCells.ListWidth} x {cells.ListHeight} texels; the fullest cell lists {cells.Fullest}");
        Assert.True(cells.Fullest <= StarCells.Most, $"a cell lists {cells.Fullest} stars, more than the {StarCells.Most} the shader reads");
        var random = new Random(4851);
        for (var trial = 0; trial < 4000; trial++)
        {
            var star = random.Next(Stars.Count);
            var way = Stars[star].Way;
            // A way up to nine tenths of the margin from the star, any way round.
            var across = (Math.Abs(way.Z) < 0.9 ? new V3(0, 0, 1) : new V3(1, 0, 0)).Cross(way).Normalized();
            var other = way.Cross(across);
            var angle = random.NextDouble() * 2 * Math.PI;
            var off = random.NextDouble() * 0.9 * StarCells.Margin;
            var near = (way * Math.Cos(off) + (across * Math.Cos(angle) + other * Math.Sin(angle)) * Math.Sin(off)).Normalized();
            var (x, y) = StarCells.Cell(near);
            var cell = (y * StarCells.Width + x) * 2;
            var (first, count) = ((int)cells.Cells[cell], (int)cells.Cells[cell + 1]);
            var listed = Enumerable.Range(first, count).Any(entry =>
            {
                var texel = entry * 2 * 4;
                return Math.Abs(cells.List[texel] - way.X) < 1e-6 && Math.Abs(cells.List[texel + 1] - way.Y) < 1e-6 && Math.Abs(cells.List[texel + 2] - way.Z) < 1e-6;
            });
            Assert.True(listed, $"star {star} isn't listed in the cell {off * 180 / Math.PI:0.000} degrees from it");
        }
    }

    [Fact]
    public void StarsHaveTheirColours()
    {
        var vega = StarLight.Colour(0.0);
        var sun = StarLight.Colour(0.65);
        var betelgeuse = StarLight.Colour(1.85);
        foreach (var colour in new[] { vega, sun, betelgeuse })
        {
            Assert.Equal(1, 0.2126 * colour.X + 0.7152 * colour.Y + 0.0722 * colour.Z, 6);
        }
        Assert.True(vega.Z > vega.X, "Vega is blue-white");
        Assert.True(sun.X > sun.Z, "a star like the Sun is yellow-white");
        Assert.True(betelgeuse.X > 1.5 * betelgeuse.Z, "Betelgeuse is orange");

        // To the eye at night only the bright stars show colour: a faint red star looks nearly white.
        var bright = StarLight.AsSeen(betelgeuse, 0.5);
        var faint = StarLight.AsSeen(betelgeuse, 6);
        Assert.True((bright - betelgeuse).Length < 1e-9, "the brightest show their colour fully");
        Assert.Equal(1, 0.2126 * faint.X + 0.7152 * faint.Y + 0.0722 * faint.Z, 6);
        Assert.InRange(faint.X / faint.Z, 1, 1 + 0.2 * (betelgeuse.X / betelgeuse.Z - 1));
    }

    [Fact]
    public void TheStarsComeOutAsTheSunSinks()
    {
        Assert.Equal(7.0, StarLight.Faintest(-30));
        var last = double.MinValue;
        for (var height = 15.0; height >= -20; height -= 0.5)
        {
            var faintest = StarLight.Faintest(height);
            Assert.True(faintest >= last);
            last = faintest;
        }
        // Sirius and Venus by civil twilight's end, the Plough's stars at nautical twilight's.
        Assert.True(StarLight.Faintest(-6) > 1.5);
        Assert.True(StarLight.Faintest(-12) > 5);
        Assert.True(StarLight.Faintest(0) < -1.5);
    }

    [Fact]
    public void TheMoonIsAPaleDiscByDayAndBrightAtNight()
    {
        var full = StarLight.MoonFace(-12.7, 0.2591 * Math.PI / 180, 1);
        Assert.InRange(full, 3.2, 3.6);
        // A thin crescent's lit face is lit from the side, and fainter.
        Assert.True(StarLight.MoonFace(-6.5, 0.2591 * Math.PI / 180, 0.08) > full + 2);
        const double dayZenith = 0.134;
        var day = StarLight.MoonRadiance(full, StarLight.SkyBrightness(60), dayZenith) / dayZenith;
        output.WriteLine($"the full Moon by day is {day:0.0} times the sky overhead");
        Assert.InRange(day, 2, 5);
        Assert.True(StarLight.MoonRadiance(full, StarLight.SkyBrightness(-30), 0.00268) > 100 * StarLight.MoonAtMost);
        Assert.Equal(StarLight.NightSky, StarLight.SkyBrightness(-40));
    }

    [Fact]
    public void TheAirDimsAndReddensStarsLowDown()
    {
        var overhead = StarLight.Through(90);
        var low = StarLight.Through(5);
        Assert.InRange(overhead.Y, 0.89, 0.93);
        Assert.True(low.Y < overhead.Y * 0.5);
        Assert.True(low.Z / low.X < overhead.Z / overhead.X);
    }

    [Fact]
    public void AStarOfV6IsAFaintPointAgainstTheNightsSky()
    {
        // The night's zenith as the game draws it, and a pixel of a 1080p view 75 degrees high.
        const double zenith = 0.00268;
        var pixel = 2 * Math.Tan(37.5 * Math.PI / 180) / 1080;
        var peak = StarLight.ZeroMagnitude(zenith) * Math.Pow(10, -0.4 * 6) / (2 * Math.PI * pixel * pixel);
        output.WriteLine($"a V 6 star's light in a pixel is {peak / zenith:0.0} times the sky's");
        Assert.InRange(peak / zenith, 2, 20);
    }
}
