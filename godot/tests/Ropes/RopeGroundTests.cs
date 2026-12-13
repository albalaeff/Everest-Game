using Everest.Core.Ropes;
using Xunit;

namespace Everest.Tests.Ropes;

public class RopeGroundTests
{
    private static RopeGround Icefall() => new(Recorded.Line(Recorded.Json.GetProperty("ground").GetProperty("line")));

    [Fact]
    public void SaysHowFarAPointIsAboveTheRoutesGroundAndTheWayOutAsTodaysGameDoes()
    {
        var ground = Icefall();
        var samples = 0;
        foreach (var sample in Recorded.Json.GetProperty("ground").GetProperty("above").EnumerateArray())
        {
            var height = ground.Above(sample[0].GetDouble(), sample[1].GetDouble(), out var outY, out var outZ);
            Assert.Equal(sample[2].GetDouble(), height);
            Assert.Equal(sample[3].GetDouble(), outY);
            Assert.Equal(sample[4].GetDouble() + 0.0, outZ + 0.0);
            samples += 1;
        }
        Assert.True(samples > 1000);
    }

    [Fact]
    public void FindsThePiecesThatGoRoundItsLipsAsTodaysGameDoes()
    {
        var ground = Icefall();
        var touch = new LipTouch();
        var hits = 0;
        foreach (var piece in Recorded.Json.GetProperty("ground").GetProperty("lips").EnumerateArray())
        {
            var hit = ground.Lip(piece[0].GetDouble(), piece[1].GetDouble(), piece[2].GetDouble(), piece[3].GetDouble(), piece[4].GetDouble(), touch);
            Assert.Equal(piece[5].GetInt32() == 1, hit);
            Assert.Equal(piece[6].GetDouble(), touch.Lift);
            if (hit)
            {
                Assert.Equal(piece[7].GetDouble(), touch.Share);
                Assert.Equal(piece[8].GetDouble(), touch.Y);
                Assert.Equal(piece[9].GetDouble() + 0.0, touch.Z + 0.0);
                Assert.Equal(piece[10].GetDouble() + 0.0, touch.OutY + 0.0);
                Assert.Equal(piece[11].GetDouble() + 0.0, touch.OutZ + 0.0);
                hits += 1;
            }
        }
        Assert.True(hits > 20);
        Assert.True(ground.Lips > 10);
    }
}
