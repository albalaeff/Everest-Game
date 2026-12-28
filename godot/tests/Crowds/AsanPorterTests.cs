using Everest.Kathmandu.Asan;
using Godot;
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
        var centers = Vector3.Right * apart;
        var projected = centers - Vector3.Right * (2 * head);

        var (towards, distance) = Crowd.Separation(projected, centers);
        var (back, reverseDistance) = Crowd.Separation(-projected, -centers);

        Assert.Equal(Vector3.Right, towards);
        Assert.Equal(Vector3.Left, back);
        Assert.Equal(0f, distance);
        Assert.Equal(0f, reverseDistance);
    }

    [Fact]
    public void PeopleWithClearanceUseTheNearestPoints()
    {
        var projected = new Vector3(.3f, 0, .4f);
        var centers = new Vector3(0, 0, .6f);

        var (towards, distance) = Crowd.Separation(projected, centers);

        Assert.Equal(.5f, distance, .001f);
        Assert.Equal(projected.Normalized(), towards);
    }
}
