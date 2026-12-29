using System.Buffers.Binary;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class MarketVisemeTests
{
    [Theory]
    [InlineData("cryPotato", .840f, 1.070f, 4.500f)]
    [InlineData("cryGreens", 2.120f, 2.385f, 5.000f)]
    [InlineData("cryMomo", 1.370f, 1.545f, 4.480f)]
    [InlineData("cryFlowers", 2.450f, 2.790f, 3.680f)]
    [InlineData("cryCloth", 3.830f, 4.100f, 4.820f)]
    public void CallsBreatheAndCarryOnPastOneShortRemark(string clip, float gap, float vowel, float late)
    {
        byte[] ogg = Repository.Bytes($"godot/sounds/city/{clip}.ogg");
        int end = ogg.AsSpan().LastIndexOf("OggS"u8);
        float duration = BinaryPrimitives.ReadInt64LittleEndian(ogg.AsSpan(end + 6)) / 48000f;
        Assert.Equal(default(Viseme), Viseme.MarketCall(clip, gap));
        Assert.True(Viseme.MarketCall(clip, vowel).Open > .5f);
        Assert.True(Viseme.MarketCall(clip, late).Open > .3f);
        Assert.Equal(default(Viseme), Viseme.MarketCall(clip, duration));
    }

    [Fact]
    public void PressTheLipsForMAndRoundThemForO()
    {
        Assert.True(Viseme.MarketCall("cryMomo", 3.028f).Seal > .8f);
        Assert.True(Viseme.MarketCall("cryMomo", 3.145f).Round > .7f);
    }
}
