using Everest.Core.Camps;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>Base Camp's big dome (#454, today's <c>BigDome</c>): the same cloth and trim as today's.</summary>
public class BigDomeTests
{
    private static readonly BigDome Dome = new(Sizes.Dome.Width, Sizes.Dome.Height);

    [Fact]
    public void Stands_as_tall_as_todays_its_lamp_and_its_cloth_where_todays_are()
    {
        var domes = Json.GetProperty("domes");
        Near(domes.GetProperty("tall").GetDouble(), Dome.Tall, 1e-9, "tall");
        Near(domes.GetProperty("lamp"), Dome.Lamp, 1e-8, "lamp");
        (double Round, double Up)[] samples = [(0, 0), (1.2, 0.3), (-2.5, 0.8), (3, 1)];
        for (var index = 0; index < samples.Length; index++)
        {
            Near(domes.GetProperty("at")[index], Dome.At(samples[index].Round, samples[index].Up), 4e-8, $"on the dome at {samples[index]}");
        }
    }

    [Fact]
    public void Is_cut_and_trimmed_as_todays()
    {
        var domes = Json.GetProperty("domes");
        Same(domes.GetProperty("cloth"), Dome.Cloth(), "cloth");
        Same(domes.GetProperty("far"), Dome.Cloth(0x4a78c9), "a far dome's cloth");
        Same(domes.GetProperty("trim"), Dome.Trim((x, z) => Ground(x + 2, z - 5) - 0.4), "trim");
    }

    [Fact]
    public void Ties_its_guy_lines_to_the_scanned_rocks_where_they_stand_instead_of_its_own()
    {
        static double Ground(double x, double z) => 0.05 * x - 0.02 * z;
        var stones = Dome.Stones(Ground);
        Assert.Equal(4, stones.Count);
        foreach (var stone in stones)
        {
            // On the ground, a metre and more out from its foot, as big as the rock it drew.
            Assert.Equal(Ground(stone.At.X, stone.At.Z), stone.At.Y, 12);
            Assert.True(Math.Sqrt(stone.At.X * stone.At.X + stone.At.Z * stone.At.Z) > Sizes.Dome.Width / 2 + 1);
            Assert.InRange(stone.Size, 0.2, 0.4);
        }
        Assert.Equal(4, stones.Select(stone => stone.Turn).Distinct().Count());
        // Its own rocks left out: four balls of 7 rings fewer, the guy lines kept.
        var drawn = Dome.Trim(Ground);
        var tied = Dome.Trim(Ground, drawStones: false);
        Assert.True(tied.Triangles < drawn.Triangles);
        Assert.Equal(0, (drawn.Triangles - tied.Triangles) % 4);
    }
}
