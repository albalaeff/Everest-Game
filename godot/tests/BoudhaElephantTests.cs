using System;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Everest.Tests;

public class BoudhaElephantTests
{
    // Precinct.Court places both levels at the terrace surface inside a 1.1 × 1.4 × 2.4 m box.
    // In particular the upturned trunk and thin tusks must not stick into the player's path.
    [Theory]
    [InlineData("Elephant_0")]
    [InlineData("Elephant_1")]
    public void The_whole_statue_fits_its_collision_box(string part)
    {
        var file = Repository.Bytes("godot/boudha/Stupa.glb");
        using var model = JsonDocument.Parse(file.AsMemory(20, BitConverter.ToInt32(file, 12)));
        var root = model.RootElement;
        var mesh = root.GetProperty("meshes").EnumerateArray().Single(m => m.GetProperty("name").GetString() == part);
        var surface = Assert.Single(mesh.GetProperty("primitives").EnumerateArray());
        var positions = root.GetProperty("accessors")[surface.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
        var min = positions.GetProperty("min");
        var max = positions.GetProperty("max");
        Assert.InRange(min[0].GetSingle(), -.55f, -.50f);
        Assert.InRange(max[0].GetSingle(), .50f, .55f);
        Assert.InRange(min[1].GetSingle(), -.005f, 0f);
        Assert.InRange(max[1].GetSingle(), 1.25f, 1.4f);
        Assert.InRange(min[2].GetSingle(), -1.2f, -1f);
        Assert.InRange(max[2].GetSingle(), 1.1f, 1.2f);
    }
}
