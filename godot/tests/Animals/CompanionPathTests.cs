using System.Numerics;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Animals;

public class CompanionPathTests
{
    // Walk via the same successive sight lines that the city revisits as obstacles move.
    private static void Travel(Vector2 here, Vector2 goal, Func<Vector2, Vector2, bool> clear)
    {
        Assert.False(clear(here, goal));
        for (int i = 0; i < 24 && here != goal; i++)
        {
            var next = CompanionPath.Next(here, goal, clear);
            Assert.NotEqual(here, next);
            Assert.True(clear(here, next));
            here = next;
        }
        Assert.Equal(goal, here);
    }

    [Fact]
    public void GoesAroundTheTravellerToGreet()
    {
        Travel(new(0, .94f), new(0, -.36f), (a, b) => CompanionPath.Passes(a, b, Vector2.Zero, .355f));
        // When the traveller steps into the margin Rudi may still move out of it, never across.
        Assert.True(CompanionPath.Passes(new(.2f, 0), Vector2.UnitX, Vector2.Zero, .55f));
        Assert.False(CompanionPath.Passes(new(.2f, 0), -Vector2.UnitX, Vector2.Zero, .55f));
        Assert.False(CompanionPath.Passes(Vector2.Zero, Vector2.Zero, Vector2.Zero, .55f));
    }

    [Fact]
    public void DetoursAroundTheWalkersCurrentStepAndCanMoveOutOfTheirWay()
    {
        var walker = new Passer { At = new(0, 1) };
        Passer[] people = [walker];
        bool Clear(Vector2 a, Vector2 b) => CompanionPath.PastFeet(a, b, people);
        Assert.True(Clear(-Vector2.UnitX, Vector2.UnitX));
        walker.Off = new(0, -.55f);
        Travel(-Vector2.UnitX, Vector2.UnitX, Clear);
        Assert.False(Clear(Vector2.Zero, Vector2.Zero));
        Assert.False(Clear(Vector2.Zero, Vector2.UnitY));
        Assert.True(Clear(Vector2.Zero, -Vector2.UnitY));
    }

    [Fact]
    public void ABackpackCanBlockTheGreetingAboveTheDogsHead()
    {
        var walker = new Passer { At = new(0, .74f), Build = new(.10f, .145f, .22f) };
        Assert.True(CompanionPath.PastFeet(Vector2.Zero, Vector2.Zero, [walker]));
        Assert.False(CompanionPath.FreeHands(Vector2.Zero, [walker]));
        walker.Twist = System.MathF.PI;
        Assert.True(CompanionPath.FreeHands(Vector2.Zero, [walker]));
    }

    [Theory]
    [InlineData(-1.7f, .4f)]
    [InlineData(-.2f, -2.95f)]
    [InlineData(0, 3.4f)]
    public void FindsTheOpenSideOfTheCar(float x, float z)
    {
        // The hull plus the dog's turning room. The driver is already waiting at the handle.
        Travel(new(x, z), new(2.22f, .63f), (a, b) =>
        {
            if (!CompanionPath.Passes(a, b, new(1.48f, .3f), .55f)) return false;
            for (int i = 0; i <= 100; i++)
            {
                var p = Vector2.Abs(Vector2.Lerp(a, b, i / 100f));
                if (p.X < 1.265f && p.Y < 2.495f) return false;
            }
            return true;
        });
    }

    [Fact]
    public void WaitsAtAShutGateAndFollowsWhenItOpens()
    {
        var from = new Vector2(676.99f, 151.22f);
        var to = new Vector2(673.2f, 151.22f);
        Assert.Equal(from, CompanionPath.Next(from, to, (a, b) => b.X >= 676.98f));
        Assert.Equal(to, CompanionPath.Next(from, to, (a, b) => b.Y is >= 150.655f and <= 151.345f));
    }
}
