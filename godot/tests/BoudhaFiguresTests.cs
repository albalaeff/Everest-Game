using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

/// <summary>What spoils a figure of the Buddha at arm's length and can't be seen from further off.</summary>
public class BoudhaFiguresTests
{
    // Many of one kind are drawn as copies. Past vertex() Godot's MODEL_MATRIX is the group's alone: a figure that looked
    // north was lit as if it looked south, and its gilding seemed to be clay.
    [Theory]
    [InlineData("boudha_figure.gdshaderinc")]
    [InlineData("boudha_gilt.gdshaderinc")]
    [InlineData("boudha_lime.gdshader")]
    public void A_copy_is_lit_the_way_it_is_turned(string shader)
    {
        string text = Repository.Text($"godot/shaders/{shader}");
        int body = text.IndexOf("void fragment()", StringComparison.Ordinal);
        Assert.True(body > 0);
        Assert.DoesNotContain("MODEL_MATRIX", text[body..]);
    }

    // Two walls meet at each corner, in the pier that covers the joint. A pier's niche is deeper than their faces.
    [Theory]
    [InlineData("Side_0")]
    [InlineData("Side_1")]
    [InlineData("SideGate_0")]
    [InlineData("SideGate_1")]
    public void The_walls_leave_the_corner_niches_open_to_their_painted_backs(string part)
    {
        float corner = BoudhaPlan.Wall * MathF.Tan(MathF.PI / BoudhaPlan.Sides);
        foreach (var (a, b, c) in Triangles(part))
        {
            var low = Vector3.Min(a, Vector3.Min(b, c));
            var high = Vector3.Max(a, Vector3.Max(b, c));
            if (high.Z < -.3f || low.Y > 1.4f || high.Y < BoudhaSquare.NicheSill + .1f) continue;
            Assert.InRange(low.X, -corner + .2f, corner);
            Assert.InRange(high.X, -corner, corner - .2f);
        }
    }

    // Bronze and gilding are the metal itself. The three that are made to be painted all over took their white, green or gold
    // skin and their robes with them into the bronze, in patches.
    [Theory]
    [InlineData("shakya")]
    [InlineData("gilt")]
    [InlineData("amitabha")]
    [InlineData("fearless")]
    [InlineData("painted")]
    [InlineData("teaching")]
    public void Cast_in_metal_only_the_hair_the_eyes_and_the_lips_are_painted(string figure)
    {
        const float chin = .73f;
        byte[] file = Repository.Bytes($"godot/boudha/figures/{figure}.glb");
        int length = BitConverter.ToInt32(file, 12);
        using var model = JsonDocument.Parse(file.AsMemory(20, length));
        var root = model.RootElement;
        int At(JsonElement mesh, string what)
        {
            var one = root.GetProperty("accessors")[mesh.GetProperty("primitives")[0].GetProperty("attributes").GetProperty(what).GetInt32()];
            return 28 + length + root.GetProperty("bufferViews")[one.GetProperty("bufferView").GetInt32()].GetProperty("byteOffset").GetInt32();
        }
        // The two finest levels have the same in their pictures.
        var coarser = root.GetProperty("meshes").EnumerateArray().Where(m => m.GetProperty("primitives")[0].GetProperty("attributes").TryGetProperty("COLOR_0", out _)).ToArray();
        Assert.Equal(2, coarser.Length);
        foreach (var mesh in coarser)
        {
            int points = At(mesh, "POSITION"), colours = At(mesh, "COLOR_0"), hair = 0;
            for (int i = 0, count = (At(mesh, "NORMAL") - points) / 12; i < count; i++)
            {
                byte paint = file[colours + 4 * i + 3];
                if (BitConverter.ToSingle(file, points + 12 * i + 4) < chin) Assert.InRange(paint, 0, 128);
                else if (paint == 255) hair++;
            }
            Assert.True(hair > 0);
        }
    }

    private static (Vector3, Vector3, Vector3)[] Triangles(string part)
    {
        byte[] file = Repository.Bytes("godot/boudha/Stupa.glb");
        int length = BitConverter.ToInt32(file, 12);
        using var model = JsonDocument.Parse(file.AsMemory(20, length));
        var root = model.RootElement;
        (int At, int Count) Held(int accessor)
        {
            var one = root.GetProperty("accessors")[accessor];
            var view = root.GetProperty("bufferViews")[one.GetProperty("bufferView").GetInt32()];
            return (28 + length + view.GetProperty("byteOffset").GetInt32(), one.GetProperty("count").GetInt32());
        }
        var mesh = root.GetProperty("meshes").EnumerateArray().Single(m => m.GetProperty("name").GetString() == part);
        var lime = mesh.GetProperty("primitives").EnumerateArray().Single(s => root.GetProperty("materials")[s.GetProperty("material").GetInt32()].GetProperty("name").GetString() == "lime");
        int points = Held(lime.GetProperty("attributes").GetProperty("POSITION").GetInt32()).At;
        var (corners, count) = Held(lime.GetProperty("indices").GetInt32());
        Vector3 Point(int i)
        {
            int at = points + 12 * BitConverter.ToUInt16(file, corners + 2 * i);
            return new(BitConverter.ToSingle(file, at), BitConverter.ToSingle(file, at + 4), BitConverter.ToSingle(file, at + 8));
        }
        return [.. Enumerable.Range(0, count / 3).Select(i => (Point(3 * i), Point(3 * i + 1), Point(3 * i + 2)))];
    }
}
