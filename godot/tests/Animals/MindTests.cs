using System.Numerics;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Traffic;
using Xunit;

namespace Everest.Tests.Animals;

/// <summary>What the dogs and cows of a street do of themselves, with one another and with somebody on foot.</summary>
public class MindTests
{
    private static readonly Vector2 Far = new(500, 500);

    // A dog of such a nature, up and awake.
    private static (Kennel, DogMind) Meet(Func<DogMind, bool> nature)
    {
        for (int seed = 1; ; seed++)
        {
            var k = new Kennel(seed);
            var dog = (DogMind)k.Put(false, 40, seed);
            if (!nature(dog)) continue;
            for (int t = 0; t < 60 * 3; t++) k.Step(Far);
            if (dog.Body.Stance == Stance.Stand) return (k, dog);
        }
    }

    // So far to the side of it, on the road.
    private static Vector2 By(Mind mind, float off) => mind.Self.At - mind.Self.Home.Left * off * MathF.Sign(mind.Self.Home.Local(mind.Self.At).Left);

    [Fact]
    public void AFriendlyDogComesIsPettedAndFollowsAsFarAsItsStreet()
    {
        var (k, dog) = Meet(d => d.Kind > .75f);
        var me = By(dog, 5);
        bool came = false;
        for (int t = 0; t < 60 * 40 && !came; t++)
        {
            k.Step(me);
            came = Vector2.Distance(dog.Self.At, me) < 1.3f && dog.Self.Speed < .1f;
        }
        Assert.True(came, dog.Doing);
        Assert.True(dog.Tame && dog.Pet());
        float trust = dog.Trust;
        int steady = 0;
        for (int t = 0; t < 60 * 12; t++)
        {
            k.Step(me);
            if (dog.Steady) steady++;
        }
        Assert.True(steady > 60 * 8, $"held still for {steady / 60f:F1} s");
        Assert.True(dog.Trust > trust + .1f);
        dog.Leave();

        // Off along the street, over its end.
        var along = dog.Self.Home.Along * -1;
        float nearest = 99;
        bool followed = false;
        for (int t = 0; t < 60 * 90; t++)
        {
            me += along * 1.5f * Kennel.Tick;
            k.Step(me, along * 1.5f);
            followed |= dog.Doing == "follows";
            if (t is > 60 * 8 and < 60 * 12) nearest = Math.Min(nearest, Vector2.Distance(dog.Self.At, me));
            Assert.True(dog.Self.Holds(dog.Self.At, .8f), "it left its street");
        }
        Assert.True(followed);
        Assert.InRange(nearest, .4f, 2.5f);
        Assert.True(Vector2.Distance(dog.Self.At, me) > 10);
    }

    [Fact]
    public void AShyDogKeepsAwayUntilOneStandsStillLongEnough()
    {
        var (k, dog) = Meet(d => d.Bold < .24f);
        // Whoever walks at it doesn't get near.
        var me = By(dog, 6);
        for (int t = 0; t < 60 * 6; t++)
        {
            var to = Vector2.Normalize(dog.Self.At - me);
            if (Vector2.Distance(me, dog.Self.At) > 1) me += to * 1.4f * Kennel.Tick;
            k.Step(me, to * 1.4f);
            Assert.False(dog.Pet());
        }
        // Who runs at it sees its tail.
        float fastest = 0;
        for (int t = 0; t < 60 * 3; t++)
        {
            var to = Vector2.Normalize(dog.Self.At - me);
            me += to * 4.5f * Kennel.Tick;
            k.Step(me, to * 4.5f);
            fastest = Math.Max(fastest, dog.Self.Speed);
        }
        Assert.True(fastest is > 3 and < 9, $"{fastest} m/s, {dog.Doing}, {dog.Trust}, {Vector2.Distance(dog.Self.At, me)} m off");
        // Nobody about for a while; then somebody who has time.
        for (int t = 0; t < 60 * 60; t++) k.Step(Far);
        me = By(dog, 4.5f);
        bool came = false;
        for (int t = 0; t < 60 * 180 && !came; t++)
        {
            if (Vector2.Distance(me, dog.Self.At) > 8.5f) me = By(dog, 4.5f);
            k.Step(me);
            came = Vector2.Distance(dog.Self.At, me) < 1.7f;
        }
        Assert.True(came, dog.Doing);
    }

    [Fact]
    public void ACalfDrinksAndStaysWithItsMother()
    {
        var k = new Kennel(3);
        var cow = k.Put(true, 60, 30);
        var calf = k.Put(true, 0, 31, cow.Self, true);
        int drinks = 0;
        for (int t = 0; t < 60 * 900; t++)
        {
            k.Step(Far);
            if (calf.Body.Doing == "suckle") drinks++;
            Assert.True(Vector2.Distance(calf.Self.At, cow.Self.At) < 30, $"{Vector2.Distance(calf.Self.At, cow.Self.At)} m off at {t / 60} s, {calf.Doing}, {calf.Self.Led}, {calf.Self.Gait}");
        }
        Assert.True(drinks > 60 * 5, $"{drinks / 60f:F1} s");
    }

    [Fact]
    public void ACowLetsItselfBeTouchedAndMindsAHorn()
    {
        var k = new Kennel(4);
        var cow = k.Put(true, 60, 12);
        for (int t = 0; t < 60 * 4; t++) k.Step(Far);
        var nose = cow.Self.At + cow.Self.Heading * 2.2f;
        for (int t = 0; t < 60 * 6; t++) k.Step(nose);
        Assert.True(cow.Tame && cow.Pet());
        for (int t = 0; t < 60 * 5; t++) k.Step(nose);
        Assert.True(cow.Steady);
        cow.Leave();
        for (int t = 0; t < 60 * 3; t++) k.Step(nose);
        Assert.False(cow.Steady);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(23)]
    public void AStreetFullOfThemStaysInOrder(float hour)
    {
        var k = new Kennel(1, hour);
        var minds = new List<Mind>();
        for (int i = 0; i < 4; i++) minds.Add(k.Put(false, 30 + 4 * i, 10 + i));
        minds.Add(k.Put(false, 0, 20, minds[0].Self, true));
        minds.Add(k.Put(true, 60, 30));
        minds.Add(k.Put(true, 0, 31, minds[5].Self, true));
        var done = new HashSet<string>();
        for (int t = 0; t < 60 * 420; t++)
        {
            // Somebody goes up and down there in the last minutes.
            float s = MathF.Sin(t * .0016f);
            k.Step(t > 60 * 240 ? k.Street.From.Middle + k.Street.Along * (45 + 30 * s) + k.Street.Left * 4.5f : Far, k.Street.Along * (t > 60 * 240 ? 2.9f * MathF.Cos(t * .0016f) : 0));
            foreach (var mind in minds)
            {
                done.Add((mind is CowMind ? "cow " : "dog ") + mind.Body.Doing);
                Assert.True(mind.Self.Holds(mind.Self.At, .8f), $"{mind.Name} ({mind.Doing}, {mind.Self.Led}) out of its street at {t / 60} s: {mind.Self.Home.Local(mind.Self.At)} of {mind.Self.Home.Start} to {mind.Self.Home.End}");
                Assert.InRange(mind.Self.Speed, 0, mind is CowMind ? 4.5f : 8.5f);
                // Nobody walks through anybody, unless it is let: a calf under its mother.
                foreach (var other in minds)
                {
                    if (other == mind) continue;
                    float deep = mind.Self.Box.Into(other.Self.Box);
                    Assert.True(deep < (mind.Self.Close == other.Self || other.Self.Close == mind.Self ? .62f : mind.Self.Cow && other.Self.Cow ? .35f : .25f), $"{mind.Name} ({mind.Doing}) {deep:F2} m in {other.Name} ({other.Doing}) at {t / 60f:F1} s");
                }
            }
        }
        // They have a life.
        Assert.True(done.Count(d => d.StartsWith("dog", StringComparison.Ordinal)) > 9, string.Join(", ", done));
        Assert.True(done.Count(d => d.StartsWith("cow", StringComparison.Ordinal)) > 5, string.Join(", ", done));
    }
}
