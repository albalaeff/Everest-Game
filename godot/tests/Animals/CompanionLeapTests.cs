using Everest.Core.Kathmandu.Animals;
using Xunit;

namespace Everest.Tests.Animals;

public class CompanionLeapTests
{
    [Theory]
    [InlineData(true, 30)]
    [InlineData(true, 60)]
    [InlineData(false, 60)]
    [InlineData(false, 120)]
    public void TwoSpringsWithTimeToBearWeightBetweenThem(bool entering, int hz)
    {
        var feet = new List<Bound>();
        int brace = 0;
        for (int i = 0; i < 4 * hz; i++)
        {
            var jump = CompanionLeap.At(entering, i / (float)hz);
            if (jump.Air > 0 && (feet.Count == 0 || feet[^1] != jump.Kind)) feet.Add(jump.Kind);
            if (feet.Count == 1 && jump.Air == 0 && jump.Lift(0) == 0 && jump.Lift(3) == 0) brace++;
            if (!jump.Done) continue;
            Assert.Equal(entering ? new[] { Bound.Up, Bound.Across } : new[] { Bound.Back, Bound.Down }, feet);
            Assert.InRange(brace / (float)hz, .10f, .29f);
            Assert.Equal(entering ? 1f : 0f, jump.Seated);
            Assert.Equal(!entering, jump.OnRoad);
            return;
        }
        Assert.Fail("The door never gets released");
    }

    [Fact]
    public void WristsLiftFirstAndCatchBeforeTheHindFeet()
    {
        foreach (var kind in new[] { Bound.Up, Bound.Across, Bound.Back, Bound.Down })
        {
            var start = new CompanionLeap(kind, 0);
            var crest = start with { Time = start.Duration * .5f };
            var touch = start with { Time = start.Duration };
            var weight = touch with { Time = touch.Time + .1f };
            Assert.True(start.Lift(0) > .2f && start.Lift(1) > .2f);
            Assert.Equal(0f, start.Lift(2));
            Assert.Equal(0f, start.Lift(3));
            Assert.True(crest.Arch > .15f && crest.Air == 1);
            Assert.True(touch.Lift(0) < .04f && touch.Lift(1) < .04f);
            Assert.True(touch.Lift(2) > .5f && touch.Lift(3) > .5f);
            var extend = touch with { Time = touch.Time - .09f };
            Assert.True(extend.PawReach > .95f && extend.Lift(0) > .5f);
            Assert.True(touch.Reach > .95f);
            for (int tick = 0; tick <= 9; tick++)
            {
                var contact = touch with { Time = touch.Time + tick / 60f };
                Assert.Equal(0f, contact.PawReach);
            }
            Assert.Equal(0f, weight.Lift(3));
            Assert.True(weight.Settle > weight.Catch);
        }
    }
}
