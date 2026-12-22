using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class CitySoundTests
{
    [Theory]
    [InlineData(2.55f, 22, 24)]
    [InlineData(5.55f, 31, 34)]
    public void FootfallsFollowActualTravelAtAnyTickRate(float speed, int least, int most)
    {
        foreach (var hz in new[] { 30, 60, 120 })
        {
            var walk = new StreetStride();
            int heard = 0;
            for (int i = 0; i < 10 * hz; i++)
                if (walk.Advance(speed / hz, 1f / hz, true)) heard++;
            Assert.InRange(heard, least, most);
            for (int i = 0; i < hz; i++)
            {
                Assert.False(walk.Advance(.00001f, 1f / hz, true));
                Assert.False(walk.Advance(speed / hz, 1f / hz, false));
            }
            Assert.False(walk.Advance(10, 1f / hz, true));
        }
    }

    [Fact]
    public void EngineKeepsPowerAcrossRecordingChangesWithoutPitchJumps()
    {
        for (int rpm = 820; rpm <= 5500; rpm += 10)
        {
            float power = 0;
            for (int band = 0; band < EngineBands.Count; band++)
            {
                var (pitch, gain) = EngineBands.At(band, rpm);
                power += gain * gain;
                Assert.InRange(pitch, .57f, 1.94f);
                Assert.InRange(gain, 0, 1);
                Assert.InRange(Math.Abs(gain - EngineBands.At(band, rpm + 1).Gain), 0, .004f);
            }
            Assert.Equal(1, power, 5);
        }
        Assert.Equal(1, EngineBands.At(0, 820).Gain);
        Assert.Equal(1, EngineBands.At(3, 4600).Gain);
        Assert.Equal(840 * EngineBands.At(0, 950).Pitch, 1470 * EngineBands.At(1, 950).Pitch, 2);
    }
}
