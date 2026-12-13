using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

// section-scale.test.ts's second part, "SlopePhysics: the altitude", plays the whole slope physics,
// so it came with it (#414): SlopePhysicsAltitudeTests, below.

public class SectionScaleTests
{
    /// <summary><see cref="TestMountain.Slope"/>, which rises 42 m drawn, as a section drawn at a
    /// twelfth: 504 m real.</summary>
    internal static readonly SectionAltitude Twelfth = new(5000, 5504);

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

public class SlopePhysicsAltitudeTests
{
    [Fact]
    public void ShowsEveryClimbersAltitudeWhereTheyAre30MDownACrevasseReads30MLower()
    {
        // Boris stands on the flat ground past the crevasse, 100 m along the ground from its start.
        var layout = TestMountain.Crevasse.Layout([new ClimberLayout("anna", 19), new ClimberLayout("boris", 100)]);
        var climb = new Climb(TestMountain.Calm, layout);
        var before = climb.Physics.Climber("anna").Altitude;

        climb.Play(200, [Walk("anna", Direction.Right)]);

        Assert.Equal(TestMountain.Foot, before);
        Assert.Equal((-30.0, false), (climb.Physics.Climber("anna").Y, climb.Physics.Climber("anna").Falling));
        Assert.Equal(TestMountain.Foot - 30, climb.Physics.Climber("anna").Altitude);
        Assert.Equal(TestMountain.Foot, climb.Physics.Climber("boris").Altitude);
    }

    [Fact]
    public void ReadsTheAltimeterOnASectionDrawnAtATwelfthOfLife()
    {
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", 0), new ClimberLayout("boris", TestMountain.Slope.Terrain.Length)],
            [],
            [],
            SectionScaleTests.Twelfth);
        var climb = new Climb(TestMountain.Calm, layout);

        Assert.Equal(5000, climb.Physics.Climber("anna").Altitude);
        Assert.Equal(5504, climb.Physics.Climber("boris").Altitude);
    }

    [Fact]
    public void KeepsTheSectionsAltitudesInASaveThroughJson()
    {
        var layout = TestMountain.Slope.Layout([new ClimberLayout("anna", 60)], [], [], SectionScaleTests.Twelfth);
        var climb = new Climb(TestMountain.Calm, layout);
        var altitude = climb.Physics.Climber("anna").Altitude;

        var physics = new SlopePhysics(TestMountain.Calm);
        Expedition.Resume(climb.ThroughJson(), [physics]);

        Assert.True(altitude > 5000);
        Assert.Equal(altitude, physics.Climber("anna").Altitude);
        Expect.SameJson(JsonState.From(SectionScaleTests.Twelfth), physics.Save().GetProperty("altitude"));
    }
}
