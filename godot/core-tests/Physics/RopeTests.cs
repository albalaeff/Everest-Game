using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>A rope, held to today's numbers to the last digit (<see cref="Recorded"/>).</summary>
public class RopeTests
{
    /// <summary>Laid across the crevasse and left to fall into it: 20 steps a digest, the rope as laid
    /// first.</summary>
    private static readonly string[] OverTheCrevasse =
    [
        "1e390066", "4c157c92", "dc100868", "02b58266", "4b665be4", "cd3100b3", "a747d021", "9243a7cb", "9888eca6", "e137ccf6",
        "3d45580b", "0422194b", "b825666c", "463fcc80", "70564133", "6b9e9d0d", "1c75bea2", "4754664e", "190a8bfb", "a5f7eb80",
        "f633785a", "509766d1", "68af6009", "cf5e8fed", "47cf0085", "5e69b687", "aa719996", "2a5ee59e", "1271d4bc", "b7d4c50b",
        "46ba858d",
    ];

    /// <summary>A climber falling into the crevasse on it: a step's ten sub-steps of the climber and
    /// the rope after them, ten steps a digest.</summary>
    private static readonly string[] Holding =
    [
        "6de5770b", "eec7b14b", "aab24ac5", "ad5f4f2f", "d6a89e69", "9bfad45b", "78dd7662", "e9508adf", "d52eb1d9", "9a65fd40",
        "6a1f2300", "4b332ac8", "cecd6e59", "02f260a3", "8637ab88", "f63929c7", "787b88ec", "5aa1107c", "5ccf43f9", "beca0b2d",
    ];

    /// <summary>A climber's reach on their cowstail, in metres.</summary>
    private const double Reach = 0.8;

    private static readonly Terrain Crevasse = TestMountain.Crevasse.Terrain;

    /// <summary>24 m of rope fixed at both lips of the crevasse, 15 m apart.</summary>
    private static Rope Over() => Rope.Laid("over", new Point(14, 0), new Point(29, 0), 24, Crevasse);

    /// <summary>A step of the slope's physics for a rope alone, as today's has it.</summary>
    private static void Play(Rope rope)
    {
        rope.Integrate(Recorded.Gravity, Recorded.Step);
        for (var round = 0; round < 4; round++)
        {
            rope.Relax();
            rope.Land(Crevasse, Recorded.Friction);
        }
        rope.Rest(0.01 * Recorded.Step);
    }

    [Fact]
    public void LaidAcrossACrevasseSagsIntoItAndComesToRestAsTodaysDoes()
    {
        var rope = Over();
        var trace = new List<object> { rope.Save() };
        var rested = 0;
        for (var step = 1; step <= 600; step++)
        {
            Play(rope);
            if (rope.Resting && rested == 0)
            {
                rested = step;
            }
            trace.Add(new { Rope = rope.Save(), rope.Resting });
        }

        Assert.Equal(OverTheCrevasse, Recorded.Blocks(trace, 20));
        Assert.Equal(128, rested);
        Assert.Equal([new Point(14, 0), new Point(14.625, 0), new Point(15.25, 0)], rope.Shape.Take(3));
    }

    [Fact]
    public void HoldsAClimberFallingIntoTheCrevasseByTheirCowstailAsTodaysDoes()
    {
        var rope = Over();
        for (var step = 1; step <= 600; step++)
        {
            Play(rope);
        }
        var body = new Particle(21.5, -2);
        var slide = rope.Nearest(body).Slide;
        var trace = new List<object>();
        for (var step = 1; step <= 200; step++)
        {
            for (var substep = 0; substep < 10; substep++)
            {
                body.Integrate(Recorded.Gravity, Recorded.Substep);
                slide = rope.SlideToward(slide, body, Reach);
                var lets = rope.Lets(body, Reach);
                var letsAt = rope.LetsAt(slide, body, Reach);
                if (step <= 100)
                {
                    rope.Hold(body, Reach);
                }
                else
                {
                    rope.HoldAt(slide, body, Reach);
                }
                var touched = body.Land(Crevasse, Recorded.Friction);
                trace.Add(new { Body = body.Save(), Slide = slide, Lets = lets, LetsAt = letsAt, Touched = touched });
            }
            rope.Integrate(Recorded.Gravity, Recorded.Step);
            for (var round = 0; round < 4; round++)
            {
                rope.Follow(slide, body, Reach);
                rope.Relax();
                rope.Land(Crevasse, Recorded.Friction);
            }
            rope.Rest(0.01 * Recorded.Step);
            var nearest = rope.Nearest(body);
            trace.Add(new
            {
                Rope = rope.Save(),
                rope.Resting,
                Nearest = new { nearest.Slide, nearest.Distance },
                At = rope.At(slide),
                Reaching = rope.Reaching(slide, body, Reach),
            });
        }

        Assert.Equal(Holding, Recorded.Blocks(trace, 110));
        Assert.Equal(new ParticleSave(20, -10.301065428458584, 20, -10.301065428458584), body.Save());
        Assert.Equal(11.12110593169681, slide);
    }

    [Fact]
    public void RunsDownAFaceFromItsTopToBelowItsMiddleSavesAsTodaysAndLoadsItsSave()
    {
        var down = Rope.Laid("down", new Point(14, 0), new Point(21.5, -30), 35, Crevasse);
        var face = new Face([new FaceCorner(20, 0), new FaceCorner(50, -30)]);

        Assert.False(Over().RunsDown(face, 1));
        Assert.True(down.RunsDown(face, 1));
        Assert.Equal("af968f32", Recorded.Digest(down.Save()));
        var loaded = Rope.Load(JsonState.To<RopeSave>(JsonState.From(down.Save())));
        Assert.Equal(Recorded.Digest(down.Save()), Recorded.Digest(loaded.Save()));
        Assert.Equal(down.Shape, loaded.Shape);
    }

    [Fact]
    public void IsNoShorterThanTheWayBetweenItsAnchors()
    {
        Expect.Throws<ArgumentException>(
            () => Rope.Laid("short", new Point(14, 0), new Point(29, 0), 14.5, Crevasse),
            "The rope short is shorter than the way between its anchors");
    }
}
