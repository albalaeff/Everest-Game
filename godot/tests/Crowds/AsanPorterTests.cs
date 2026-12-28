using System.Numerics;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class AsanPorterTests
{
    [Theory]
    [InlineData(.40f)]
    [InlineData(.46f)]
    public void OpposingLoadsSeparateWhenTheirHeadsCrossOrMeet(float apart)
    {
        const float head = .23f;
        var centers = Vector2.UnitX * apart;
        var projected = centers - Vector2.UnitX * (2 * head);

        var (towards, distance) = PorterGap.Between(projected, centers);
        var (back, reverseDistance) = PorterGap.Between(-projected, -centers);

        Assert.Equal(Vector2.UnitX, towards);
        Assert.Equal(-Vector2.UnitX, back);
        Assert.Equal(0f, distance);
        Assert.Equal(0f, reverseDistance);
    }

    [Fact]
    public void PeopleWithClearanceUseTheNearestPoints()
    {
        var projected = new Vector2(.3f, .4f);
        var centers = new Vector2(0, .6f);

        var (towards, distance) = PorterGap.Between(projected, centers);

        Assert.Equal(.5f, distance, .001f);
        Assert.Equal(Vector2.Normalize(projected), towards);
    }
}
