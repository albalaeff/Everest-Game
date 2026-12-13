using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

// section-scale.test.ts's second part, "SlopePhysics: the altitude", plays the whole slope physics,
// so it comes with it (#414).

public class SectionScaleTests
{
    /// <summary><see cref="TestMountain.Slope"/>, which rises 42 m drawn, as a section drawn at a
    /// twelfth: 504 m real.</summary>
    private static readonly SectionAltitude Twelfth = new(5000, 5504);

    private readonly SectionScale _scale = new(TestMountain.Slope.Terrain, Twelfth);

    [Fact]
    public void ReadsTheRealAltitudeOfTheSectionsEnds()
    {
        Assert.Equal(5000, _scale.AltitudeAt(new Point(0, 0)));
        Assert.Equal(5504, _scale.AltitudeAt(new Point(120, 42)));
    }

    [Fact]
    public void ReadsTheRealRiseByTheShareOfTheSectionsWidthCrossedOnTheLineBetweenTheEnds()
    {
        Assert.Equal(5252, _scale.AltitudeAt(new Point(60, 21)));
        Assert.Equal(5126, _scale.AltitudeAt(new Point(30, 10.5)));
    }

    [Fact]
    public void ReadsTheDrawnGroundAboveAndBelowThatLineAtLifeSizeA10MFallReads10M()
    {
        // The ledge at x = 90 stands 10.5 m above the line from the foot to the end.
        Expect.Close(5000 + 378 + 10.5, _scale.AltitudeAt(new Point(90, 42)), 9);
        Expect.Close(5000 + 378 + 0.5, _scale.AltitudeAt(new Point(90, 32)), 9);
    }

    [Fact]
    public void GoesNoFurtherThanTheEndsAltitudesPastThemWhereTheGroundIsFlat()
    {
        Assert.Equal(5000, _scale.AltitudeAt(new Point(-10, 0)));
        Assert.Equal(4997, _scale.AltitudeAt(new Point(-10, -3)));
        Assert.Equal(5504, _scale.AltitudeAt(new Point(200, 42)));
    }

    [Fact]
    public void SaysWhatTheSectionIsDrawnAtFromItsRealRiseAgainstItsDrawnOne()
    {
        Assert.Equal(12, _scale.Ratio);
        Expect.Close(1, new SectionScale(TestMountain.Gentle.Terrain, new SectionAltitude(6000, 6026.8)).Ratio, 9);
    }

    [Fact]
    public void CantSayItForASectionThatDoesntRise()
    {
        var flat = new SectionScale(TestMountain.Flat.Terrain, new SectionAltitude(5000, 5000));

        Assert.Throws<ArgumentException>(() => flat.Ratio);
        Assert.Equal(4998, flat.AltitudeAt(new Point(50, -2)));
    }
}
