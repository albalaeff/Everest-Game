using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The slope physics' numbers from the knowledge base, as <c>slope-facts.test.ts</c> says.</summary>
public class SlopeFactsTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly SlopeSettings Settings = new SlopeFacts(Knowledge).Settings;

    /// <summary>How many times faster than in life the game goes over the drawn ground: the clock
    /// runs <c>time.compression</c> times faster than play, on ground drawn at
    /// 1/<c>route.drawn-scale</c>.</summary>
    private static readonly double SpeedUp = Number("time.compression") / Number("route.drawn-scale");

    private static double Number(string id) => Knowledge.Number(id);

    private static KnowledgeRange Range(string id) => Knowledge.Range(id);

    [Fact]
    public void TakesGravityAndTheSnowsFrictionFromTheirFacts()
    {
        var friction = Range("technique.snow-friction");

        Assert.Equal(Number("technique.gravity"), Settings.Gravity);
        Assert.True(Settings.Friction >= friction.Min);
        Assert.True(Settings.Friction <= friction.Max);
        Assert.Equal(Number("technique.snow-friction"), Settings.Friction);
    }

    [Fact]
    public void StopsASlideByItselfOnlyOnGroundGentlerThanAbout19DegreesAsTheSelfArrestQuestionSays()
    {
        var degrees = Math.Atan(Settings.Friction) * 180 / Math.PI;

        Assert.Equal(19, JsMath.Round(degrees));
    }

    [Fact]
    public void CostsEachGradientsStepsWhatMinettiEtAlMeasuredAndCostsUphillMoreThanDown()
    {
        var (min, max) = Range("technique.walking-cost-gradients");
        var cost = Settings.WalkingCost;

        Assert.Equal(new GradientPoint(min, Number("technique.walking-cost-steep-down")), cost[0]);
        Assert.Equal(
            new GradientPoint(Number("technique.walking-cost-least-gradient"), Number("technique.walking-cost-least")),
            cost[1]);
        Assert.Equal(new GradientPoint(0, Number("technique.walking-cost-level")), cost[2]);
        Assert.Equal(new GradientPoint(max, Number("technique.walking-cost-steep-up")), cost[4]);
        Assert.Equal(-max, min);
        Assert.True(Number("technique.walking-cost-steep-down") < Number("technique.walking-cost-steep-up") / 4);
    }

    [Fact]
    public void CostsEachMetreOfHeightTheSameFromTheGradientTheMusclesWorkAtTheirEfficiencyUp()
    {
        var efficient = Number("technique.walking-efficiency-gradient");
        var max = Range("technique.walking-cost-gradients").Max;
        static double Sine(double gradient) => gradient / Math.Sqrt(1 + gradient * gradient);
        var (gradient, cost) = Settings.WalkingCost[3];

        Assert.Equal(efficient, gradient);
        Expect.Close(Number("technique.walking-cost-steep-up") / Sine(max), cost / Sine(efficient), 12);
        Assert.Equal(5, Settings.WalkingCost.Count);
    }

    [Fact]
    public void GoesFasterThanInLifeOverTheDrawnGroundAsTheClockRunsFasterThanTheDrawingsScale()
    {
        Assert.True(SpeedUp > 1);
    }

    [Fact]
    public void WalksOnTheFittedPowerNoFasterThanTheFittedFastestWalkBothSpedUpUpToTheIcefallsSteepest()
    {
        Assert.Equal(Number("technique.walking-power") * SpeedUp, Settings.WalkingPower);
        Assert.Equal(Number("technique.fastest-walk") * SpeedUp, Settings.FastestWalk);
        Assert.Equal(Number("technique.uphill-cost-share"), Settings.UphillCostShare);
        Assert.Equal(Range("route.icefall-steepness").Max, Settings.Steepest);
    }

    [Fact]
    public void NeverSlipsOnSnowUpToTheSlipFreeSteepnessAndOnTheSteepestAtTheFittedChanceAMetreAsInLife()
    {
        var steepest = Range("route.icefall-steepness").Max;
        var slipFree = Number("technique.slip-free-steepness");
        var chance = Number("technique.slip-steep");
        SteepnessPoint[] slips = [new(-steepest, chance), new(-slipFree, 0), new(slipFree, 0), new(steepest, chance)];

        Assert.Equal(slips, Settings.SlipChance);
        Assert.True(slipFree > Range("route.icefall-steepness").Min);
        Assert.True(slipFree < steepest);
    }

    [Fact]
    public void CrossesAndClimbsALadderAtTheFittedSpeedsSpedUpAndComesDownItSlowerThanUpSlippingAtOneChanceAMetre()
    {
        var up = Number("technique.ladder-speed-up") * SpeedUp;
        SteepnessPoint[] speeds =
        [
            new(-SlopeFacts.Wall, up * (1 - Number("technique.ladder-down-slower"))),
            new(0, Number("technique.ladder-speed-across") * SpeedUp),
            new(SlopeFacts.Wall, up),
        ];
        SteepnessPoint[] slips = [new(0, Number("technique.ladder-slip"))];

        Assert.Equal(speeds, Settings.LadderSpeed);
        Assert.Equal(slips, Settings.LadderSlipChance);
    }

    [Fact]
    public void CostsAMetreDownALadderTheMiddleOfWhatTheSourcesMeasuredOfAMetreUpIt()
    {
        var (min, max) = Range("technique.ladder-down-cost");

        Expect.Close((min + max) / 2, Settings.LadderDownCost, 10);
        Assert.True(Settings.LadderDownCost > 0.5);
        Assert.True(Settings.LadderDownCost < 0.75);
    }

    [Fact]
    public void SlidesALadderOffItsLipUnderTwoAtTheFittedChanceASharedCrossingAsInLifeNotSpedUp()
    {
        var overload = Settings.LadderBreak.Overload;

        Assert.Equal(Number("technique.ladder-overload-slip"), overload);
        Assert.True(overload > 0);
        Assert.True(overload < 0.5);
    }

    [Fact]
    public void SlipsOnBlueIceAndABouncingLadderAtTheFittedChancesAMetreItsBounceDyingAwaySpedUpAndLandsAtLifeSize()
    {
        var footing = Settings.Footing;

        Assert.Equal(Number("technique.ice-slip"), footing.Ice);
        Assert.Equal(Number("technique.ice-slip-steep"), footing.IceSteep);
        Assert.Equal(Number("technique.ice-friction"), footing.IceFriction);
        Assert.True(footing.IceFriction < Settings.Friction);
        Assert.Equal(
            new BounceSettings(
                Excite: Number("technique.ladder-bounce-excite"),
                Damp: Number("technique.ladder-bounce-damp") * SpeedUp,
                Slip: Number("technique.ladder-bounce-slip"),
                Held: Number("technique.ladder-bounce-held")),
            footing.Bounce);
        Assert.True(footing.Bounce.Held > 0);
        Assert.True(footing.Bounce.Held < 1);
        Assert.Equal(Number("technique.lethal-landing"), Settings.LethalLanding);
        Assert.Equal(Number("technique.climb-back-speed") * SpeedUp, Settings.ClimbBack);
    }

    [Fact]
    public void ReachesKnocksAndArrestsByTheRecordsAtLifeSizeAsTheFallsAre()
    {
        Assert.Equal(Number("technique.cowstail-reach"), Settings.Cowstail);
        Assert.Equal(Number("technique.knock-speed"), Settings.Knock);
        Assert.Equal(Number("technique.arrest-speed"), Settings.ArrestSpeed);
        Assert.Equal(Number("technique.axe-reach"), Settings.AxeReach);
    }

    [Fact]
    public void SinksABootByTheFittedCentimetresInMetresAndCostsItPandolfsTerrainFactor()
    {
        var snowpack = Settings.Snowpack;
        var trail = Range("technique.trail-sink");
        var untrodden = Range("technique.untrodden-sink");
        // Pandolf's terrain factor for a footprint `depth` metres deep, in the records' centimetres.
        static double Factor(double depth) =>
            Number("technique.snow-terrain-factor") + Number("technique.snow-terrain-factor-depth") * depth * 100;

        Expect.Close(trail.Min / 100, snowpack.Trodden.Hard, 12);
        Expect.Close(trail.Max / 100, snowpack.Trodden.Soft, 12);
        Expect.Close(untrodden.Min / 100, snowpack.Untrodden.Hard, 12);
        Expect.Close(untrodden.Max / 100, snowpack.Untrodden.Soft, 12);
        Assert.Equal(Number("technique.snow-terrain-factor"), snowpack.Factor);
        Expect.Close(Factor(0.2), snowpack.Factor + snowpack.Deeper * 0.2, 12);
        // A walker off the trail keeps about 19 twentieths of the trail's pace in the night's frost,
        // and about three quarters of it at the snow's softest.
        static double Pace(double trodden, double untouched) => Math.Sqrt(Factor(trodden) / Factor(untouched));
        Expect.Close(0.95, Pace(trail.Min / 100, untrodden.Min / 100), 1);
        Expect.Close(0.75, Pace(trail.Max / 100, untrodden.Max / 100), 1);
    }
}
