using Xunit;

namespace Everest.Physics.Tests;

public class SnowTests
{
    /// <summary>A line of the Icefall's kinds: a flat, a slope up, a wall with a ladder, a crevasse
    /// crossed by one, and a long slope to a flat camp. Its corners are at 0, 20, 45, 48, 64, 94, 98,
    /// 128, 144, 185 and 215 m along it.</summary>
    private static readonly Terrain Line = new(
    [
        new(0, 0),
        new(20, 0),
        new(44, 7),
        new(44, 10),
        new(60, 10),
        new(60, -20),
        new(64, -20),
        new(64, 10),
        new(80, 10),
        new(120, 19),
        new(150, 19),
    ]);

    private static readonly Stretch[] Ladders = [new(45, 48), new(64, 128)];

    private static readonly SnowLayout Layout = new(
        Waves: [new(12, 0.3), new(5, 0.14), new(2.2, 0.06), new(0.9, 0.025)],
        Rounding: 1.5,
        Margin: 1,
        Blend: 2.5,
        Seed: 7,
        // The camp, from 140 m across to the end.
        Level: [new(205, 215)]);

    private static Snow Lying(SnowLayout? layout = null) => new(Line, layout ?? Layout, Ladders);

    /// <summary>How far the snow lies above the line at <paramref name="x"/>.</summary>
    private static double Lift(Snow on, double x) => on.Height(x) - Line.Height(x);

    /// <summary>Every <paramref name="step"/> metres from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static double[] Across(double from, double to, double step = 0.1) =>
        [.. Enumerable.Range(0, (int)Math.Floor((to - from) / step + 1e-9) + 1).Select(index => from + index * step)];

    [Fact]
    public void LiesOnTheLineByEveryWallAlongEveryLadderAndOverEveryCamp()
    {
        var lying = Lying();
        double[] kept = [.. Across(43.5, 44.5), .. Across(59.25, 64.75), .. Across(140, 150)];

        foreach (var x in kept)
        {
            Assert.True(Math.Abs(Lift(lying, x)) < 1e-9, $"At {x} the snow lies {Lift(lying, x)} off the line");
        }
    }

    [Fact]
    public void RisesAndFallsOverTheOpenSnowByTensOfCentimetresAndNoMore()
    {
        var lying = Lying();
        double[] lifts = [.. Across(0, 38).Concat(Across(84, 130)).Select(x => Lift(lying, x))];

        Assert.True(lifts.Max() > 0.12);
        Assert.True(lifts.Min() < -0.12);
        foreach (var height in lifts)
        {
            Assert.True(Math.Abs(height) < 0.8);
        }
    }

    [Fact]
    public void ChangesSmoothlyNowhereSteeperThanAGentleSlopeOfItsOwnOverTheLines()
    {
        var lying = Lying();

        foreach (var x in Across(0, 140, 0.05))
        {
            Assert.True(Math.Abs(Lift(lying, x + 0.05) - Lift(lying, x)) < 0.04);
        }
    }

    [Fact]
    public void FillsAHollowAndRoundsAnEdgeAsSnowLiesOnABreakOfSlope()
    {
        var smooth = Lying(Layout with { Waves = [] });

        // Flat to a slope up at 20 m across: a hollow; the slope to the flat at 120 m: an edge.
        Assert.True(Lift(smooth, 20) > 0.08);
        Assert.True(Lift(smooth, 120) < -0.04);
        // On a straight stretch, the snow is the line.
        Expect.Close(0, Lift(smooth, 32), 9);
        Expect.Close(0, Lift(smooth, 100), 9);
    }

    [Fact]
    public void DrawsTheSameSnowForTheSameSeedAndOtherSnowForAnother()
    {
        var xs = Across(0, 38, 0.5);

        Assert.Equal(xs.Select(x => Lying().Height(x)), xs.Select(x => Lying().Height(x)));
        Assert.NotEqual(xs.Select(x => Lying(Layout with { Seed = 8 }).Height(x)), xs.Select(x => Lying().Height(x)));
    }

    [Fact]
    public void IsMeasuredAlongTheLineUnderItSoWhatsLaidByHowFarAlongTheGroundStaysPut()
    {
        var lying = Lying();

        Assert.Equal(Line.Length, lying.Length);
        // The ladders' ends, where the snow lies on the line.
        foreach (var along in (double[])[45, 48, 64, 128])
        {
            Assert.Equal(Line.Point(along), lying.Point(along));
        }
        foreach (var along in (double[])[5, 12.3, 30, 150.5, 170])
        {
            var point = lying.Point(along);

            Expect.Close(Line.Point(along).X, point.X, 9);
            Expect.Close(lying.Height(point.X), point.Y, 9);
            Expect.Close(along, lying.Nearest(new Point(point.X, point.Y + 0.01)).Along, 2);
        }
    }

    [Fact]
    public void TurnsOnlyAtTheLinesCornersSoAStepStopsThereAndNotAtEachOfItsPoints()
    {
        var lying = Lying();

        Assert.Equal(Line.Corners, lying.Corners);
        Assert.Equal(45, lying.CornerAhead(21, 1));
        Assert.Equal(20, lying.CornerAhead(30, -1));
    }

    [Fact]
    public void SlopesAsTheSnowDoesSteeperThanTheLineUpAHumpsFaceGentlerPastItsCrest()
    {
        var lying = Lying();
        double[] gradients = [.. Across(1, 19, 0.25).Select(along => lying.Ahead(along, 1)).Select(way => way.Y / way.X)];

        Assert.True(gradients.Max() > 0.03);
        Assert.True(gradients.Min() < -0.03);
    }

    [Fact]
    public void KeepsItsPointsNoFurtherApartThanAStepAcrossItsWallsUpright()
    {
        var points = Lying().Points;

        for (var index = 1; index < points.Count; index++)
        {
            Assert.True(points[index].X >= points[index - 1].X);
            Assert.True(points[index].X - points[index - 1].X <= Snow.Step + 1e-9);
        }
        // The crevasse's walls go down and up again, upright.
        double[] walls = [.. points.Where(point => point.X == 60 || point.X == 64).Select(point => point.Y)];
        Assert.Equal([10.0, -20, -20, 10], walls);
    }

    [Fact]
    public void RefusesALevelStretchOffTheGround()
    {
        Assert.Throws<ArgumentException>(() => Lying(Layout with { Level = [new(205, 230)] }));
    }
}
