using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>A point mass, held to today's numbers to the last digit (<see cref="Recorded"/>).</summary>
public class ParticleTests
{
    /// <summary>Thrown onto the snow of a slope: 20 sub-steps a digest.</summary>
    private static readonly string[] OnSnow =
    [
        "cc6f6144", "29b1bea4", "31fafc97", "953ea708", "c55deedd", "fe923e67", "8db9ecb6", "9035e11a", "e9de75f4", "bc2d25e4",
        "e40a79ae", "776894d5", "5d089685", "0e86fb7a", "51526aa2", "f4ac30a6", "30dfa981", "83637262", "e14f3302", "2b24ae9e",
    ];

    /// <summary>Thrown against a wall's face, then put above it and nudged: 20 sub-steps a digest.</summary>
    private static readonly string[] OnAWall =
    [
        "cf0bf828", "ed123844", "a32a47c4", "078098a9", "3b30acdf", "db32223f", "a4bf97c8", "91644713", "7e560484", "b2bfe534",
    ];

    [Fact]
    public void FallsOntoTheSnowOfASlopeLandsAndSlidesAsTodaysDoes()
    {
        var snow = new Snow(TestMountain.Slope.Terrain, TestMountain.Snow);
        var body = new Particle(60, 20, 59.98, 20);
        var trace = new List<object>();
        var hardest = 0.0;
        for (var substep = 1; substep <= 400; substep++)
        {
            body.Integrate(Recorded.Gravity, Recorded.Substep);
            var into = body.Into(snow, Recorded.Substep);
            var (speed, fromBelow) = body.Landing(snow, Recorded.Substep);
            var touched = body.Land(snow, Recorded.Friction);
            hardest = Math.Max(hardest, speed);
            trace.Add(new { Body = body.Save(), Into = into, Speed = speed, FromBelow = fromBelow, Touched = touched, Moving = body.Speed(Recorded.Substep) });
        }

        Assert.Equal(OnSnow, Recorded.Blocks(trace, 20));
        Assert.Equal(new ParticleSave(59.0737886956722, 15.936421243578959, 59.09380381322737, 15.954736934037234), body.Save());
        Assert.Equal(6.47362814869319, hardest);
    }

    [Fact]
    public void IsThrownAgainstAWallsFaceNotLandingFromBelowAndIsPutAndNudgedAsTodaysIs()
    {
        var wall = TestMountain.Wall.Terrain;
        var body = new Particle(19.5, 5, 19.45, 5);
        var trace = new List<object>();
        for (var substep = 1; substep <= 200; substep++)
        {
            if (substep == 100)
            {
                body.Place(18, 12);
            }
            if (substep == 150)
            {
                body.Shift(0.1, 0);
            }
            body.Integrate(Recorded.Gravity, Recorded.Substep);
            var (speed, fromBelow) = body.Landing(wall, Recorded.Substep);
            var touched = body.Land(wall, Recorded.Friction);
            trace.Add(new { Body = body.Save(), Speed = speed, FromBelow = fromBelow, Touched = touched, Moved = body.Moved() });
        }

        Assert.Equal(OnAWall, Recorded.Blocks(trace, 20));
        Assert.Equal(new ParticleSave(23.200000000000074, 10.738005000002026, 23.100000000000072, 10.762750000001986), body.Save());
    }

    [Fact]
    public void SavesAsTodaysGameDoesWhereItIsAndWhereItWas()
    {
        var particle = Particle.Load(new ParticleSave(1, 2, 0.5, 2.25));

        Assert.Equal("[1,2,0.5,2.25]", Everest.Simulation.JsonState.Text(particle.Save()));
        Assert.Equal(new Point(1, 2), (Point)particle);
        Assert.Equal(new ParticleSave(3, 4, 3, 4), new Particle(3, 4).Save());
    }
}
