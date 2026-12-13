using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// Deep snow (#357): down the trail's middle hundreds of boots have packed the snow, and a boot
/// sinks a centimetre into it; off the trail nobody has, and it goes in deeper, deeper still as the
/// sun softens it. Walking costs the more the deeper a boot sinks (Pandolf's terrain factor), so
/// Anna, at the same effort, walks slower off the trail than on it: a little in the night's frost,
/// a quarter slower in the afternoon's soft snow. On the trail she keeps the pace the route's hours
/// are fitted to, and on bare ice and stones there's no snow to slow her.
/// </summary>
public class WalkingThroughDeepSnowTests
{
    private static readonly SlopeSettings Calm = TestMountain.Calm;
    private static readonly SlopeSettings DeepSnow = TestMountain.DeepSnow;

    /// <summary>Anna alone on <see cref="TestMountain.Flat"/>, <paramref name="along"/> it: its
    /// ground is bare ice from 40 m to 50, and stones from 50 to 60.</summary>
    private static SlopeLayout OnTheFlat(double along) =>
        TestMountain.Flat.Layout([new ClimberLayout("anna", along)], [], [], null, [new Stretch(40, 50)]) with
        {
            Stones = [new Stretch(50, 60)],
        };

    /// <summary>Anna on the flat at <paramref name="from"/>, <paramref name="side"/> metres to the
    /// right of the trail's middle, its snow as soft as <paramref name="softness"/>.</summary>
    private static Climb Standing(SlopeSettings settings, double softness, double side, double from = 10)
    {
        var climb = new Climb(settings, OnTheFlat(from), 1, new SteadySoftness(softness));
        if (side != 0)
        {
            climb.Play(Steps(2 * Math.Abs(side)), [Across("anna", JsMath.Sign(side), side)]);
        }
        return climb;
    }

    /// <summary>How far Anna walks up the flat in <paramref name="seconds"/> from
    /// <paramref name="from"/>, <paramref name="side"/> metres to the right of the trail's middle,
    /// in snow as soft as <paramref name="softness"/>.</summary>
    private static double Walked(SlopeSettings settings, double softness, double side, double from = 10, double seconds = 5)
    {
        var climb = Standing(settings, softness, side, from);
        var start = climb.Physics.Climber("anna").X;
        climb.Play(Steps(seconds), [Walk("anna", Direction.Right)]);
        return climb.Physics.Climber("anna").X - start;
    }

    [Fact]
    public void KeepsTheTrailsPaceDownItsPackedMiddleHoweverSoftTheSnow()
    {
        var pace = Walked(Calm, 0, 0);

        Expect.Close(5, pace, 9);
        foreach (var softness in new[] { 0, 0.5, 1 })
        {
            Assert.Equal(pace, Walked(DeepSnow, softness, 0));
        }
    }

    [Fact]
    public void WalksSlowerOffTheTrailATwentiethInTheNightsFrostAndAQuarterInSoftSnow()
    {
        var firm = Walked(Calm, 0, 3);
        var frozen = Walked(DeepSnow, 0, 3);
        var soft = Walked(DeepSnow, 1, -3);

        Expect.Close(5, firm, 9);
        Expect.Close(Math.Sqrt((1.3 + 0.082) / (1.3 + 0.082 * 3)), frozen / firm, 9);
        Expect.Close(Math.Sqrt((1.3 + 0.082 * 5) / (1.3 + 0.082 * 20)), soft / firm, 9);
        Assert.True(soft < 0.77 * firm);
    }

    [Fact]
    public void WorksAsHardOffTheTrailAsOnItForTheSlowerWalk()
    {
        var on = Standing(DeepSnow, 1, 0);
        var off = Standing(DeepSnow, 1, 3);
        on.Play(Steps(1), [Walk("anna", Direction.Right)]);
        off.Play(Steps(1), [Walk("anna", Direction.Right)]);

        Assert.Equal(on.Physics.Climber("anna").Exertion, off.Physics.Climber("anna").Exertion);
    }

    [Fact]
    public void WalksAcrossTheGlacierSlowerTooOncePastTheTroddenTrench()
    {
        var firm = new Climb(Calm, OnTheFlat(10));
        var soft = new Climb(DeepSnow, OnTheFlat(10), 1, new SteadySoftness(1));
        foreach (var climb in new[] { firm, soft })
        {
            climb.Play(Steps(2), [Across("anna", 1, 10)]);
        }
        var side = soft.Physics.Climber("anna").Side;

        Expect.Close(2, firm.Physics.Climber("anna").Side, 9);
        Assert.True(side < 1.8);
        Assert.True(side > 2 * 0.76);
    }

    [Fact]
    public void IsntSlowedOffTheTrailOnBareIceOrStonesWheresNoSnow()
    {
        Expect.Close(5, Walked(DeepSnow, 1, 3, 41), 9);
        Expect.Close(5, Walked(DeepSnow, 1, 3, 51), 9);
    }

    [Fact]
    public void KeepsTheStonesThroughASave()
    {
        var climb = Standing(DeepSnow, 1, 3, 51);
        var resumed = new Climb(DeepSnow, climb.Expedition.Save(), new SteadySoftness(1));
        climb.Play(Steps(2), [Walk("anna", Direction.Right)]);
        resumed.Play(Steps(2), [Walk("anna", Direction.Right)]);

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Expect.Close(53, climb.Physics.Climber("anna").X, 9);
    }
}
