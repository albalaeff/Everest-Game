using System;
using System.Numerics;
using Everest.Core.Kathmandu.Birds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Birds;

public sealed class ShelduckMovementTests(ITestOutputHelper output)
{
    private const float StepSeconds = 1 / 60f;
    private const int ObservationTicks = 240;
    // Wait through ordinary rest bouts before measuring the active swim.
    private const int WarmupLimit = 600 * 60;
    private const float RequiredTravel = .08f;

    [Fact]
    public void AnActiveShelduckTravelsEightCentimetresIn240Ticks()
    {
        // Use the Bagmati reach layout without a current carrying the pair.
        var river = new River(477, 6.4f, -14, -145, 305, [-92, 9, 74, 211], Flow: 0);
        var raft = new Raft(river, _ => river.Water, seed: 3);
        var pair = raft.Pairs[2];
        var bird = pair.Drake;
        int warmup = 0;
        while (warmup < WarmupLimit && (bird.Doing != Paddling.Swim || bird.Swimming < .1f))
        {
            raft.Step(StepSeconds);
            warmup++;
        }
        Assert.Equal(Paddling.Swim, bird.Doing);
        Assert.True(bird.Swimming >= .1f, "The seeded bird never entered an active swim.");

        var last = new Vector2(bird.At.X, bird.At.Z);
        float travel = 0;
        for (int tick = 0; tick < ObservationTicks; tick++)
        {
            raft.Step(StepSeconds);
            var position = new Vector2(bird.At.X, bird.At.Z);
            travel += Vector2.Distance(last, position);
            last = position;
            Assert.False(bird.Flying);
            Assert.False(pair.Duck.Flying);
            Assert.InRange(MathF.Abs(bird.At.Y - river.Water), 0, .08f);
            Assert.True(Vector3.Distance(bird.At, pair.Duck.At) >= .6f, $"Pair spacing at tick {tick + 1}.");
        }
        output.WriteLine($"Swam {travel:F4} m in {ObservationTicks} ticks after {warmup} warmup ticks.");
        Assert.True(travel >= RequiredTravel, $"Only {travel:F4} m in {ObservationTicks} ticks.");
    }
}
