using System.Numerics;
using System.Text.Json;
using Xunit;

namespace Everest.Tests;

public class BoudhaOrnamentTests
{
    // The kit writes packed float triples. Check the baked vertices, including the cheaper meshes.
    private static Vector3[] Read(string name, string finish)
    {
        byte[] file = Repository.Bytes("godot/boudha/Stupa.glb");
        int length = BitConverter.ToInt32(file, 12);
        using var doc = JsonDocument.Parse(file.AsMemory(20, length));
        var root = doc.RootElement;
        var mesh = root.GetProperty("meshes").EnumerateArray().Single(m => m.GetProperty("name").GetString() == name);
        var surface = Assert.Single(mesh.GetProperty("primitives").EnumerateArray());
        var material = root.GetProperty("materials")[surface.GetProperty("material").GetInt32()];
        Assert.Equal(finish, material.GetProperty("name").GetString());
        var position = root.GetProperty("accessors")[surface.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
        var view = root.GetProperty("bufferViews")[position.GetProperty("bufferView").GetInt32()];
        int start = 28 + length + view.GetProperty("byteOffset").GetInt32();
        var points = new Vector3[position.GetProperty("count").GetInt32()];
        for (int i = 0, at = start; i < points.Length; i++, at += 12)
            points[i] = new(BitConverter.ToSingle(file, at), BitConverter.ToSingle(file, at + 4), BitConverter.ToSingle(file, at + 8));
        return points;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Both_riders_sit_on_the_cloth_and_stay_inside_the_upper_guard(int level)
    {
        var elephant = Read($"Elephant_{level}", "lime");
        float saddle = elephant.Where(p => Math.Abs(p.X) < .1f && Math.Abs(p.Z + .274f) < .14f).Max(p => p.Y);
        var warrior = Read($"Warrior_{level}", "lime");
        var bearer = Read($"Bearer_{level}", "lime");
        foreach (var rider in new[] { warrior, bearer })
        {
            Assert.InRange(rider.Min(p => p.Y), .92f, saddle);
            Assert.InRange(rider.Max(p => p.Y), 1.95f, 2.65f);
            Assert.All(rider, p =>
            {
                Assert.InRange(p.X, -.55f, .55f);
                Assert.InRange(p.Z, -.81f, .29f);
            });
        }
        // Viewed from the steps, the raised sword is to the left of the warrior's head.
        Assert.Contains(warrior, p => p.X < -.18f && p.Y > 2.08f);
        Assert.DoesNotContain(bearer, p => p.X < -.18f && p.Y > 2.08f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Wheel_and_both_deer_keep_their_bases_on_the_parapet(int level)
    {
        var group = Read($"Dharma_{level}", "gilt");
        Assert.All(group, p =>
        {
            Assert.InRange(p.X, -1.5f, 1.5f);
            Assert.InRange(p.Z, -.25f, .25f);
        });
        foreach (float x in new[] { -1f, 0f, 1f })
        {
            var section = group.Where(p => Math.Abs(p.X - x) < .40f);
            Assert.InRange(section.Min(p => p.Y), -.002f, .002f);
            Assert.InRange(section.Max(p => p.Y), x == 0 ? 1.58f : .84f, x == 0 ? 1.86f : 1.12f);
        }
    }

    [Fact]
    public void Close_casting_keeps_the_two_oval_plates_and_wheel_round()
    {
        var group = Read("Dharma_0", "gilt");

        // Bound the gap between a straight mesh edge and the true arc, including
        // the closing edge. Undo the plates' 2:1 squash before measuring it.
        static void CheckRim(IEnumerable<Vector2> rim, float radius)
        {
            var angles = rim.Where(p => Math.Abs(p.Length() - radius) < .0001f)
                .Select(p => MathF.Atan2(p.Y, p.X)).Order().ToArray();
            Assert.NotEmpty(angles);
            float step = angles.Append(angles[0] + MathF.Tau).Skip(1).Zip(angles, (b, a) => b - a).Max();
            Assert.InRange(radius * (1 - MathF.Cos(step / 2)), 0, .0002f);
        }

        CheckRim(group.Where(p => Math.Abs(p.Z) < .0001f)
            .Select(p => new Vector2(p.X, p.Y - 1.152f)), .534f);
        foreach (float x in new[] { -1.041f, 1.041f })
            CheckRim(group.Where(p => p.Y is > .06f and < .09f)
                .Select(p => new Vector2(p.X - x, 2 * p.Z)), .44f);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Close_deer_have_raised_ears_and_folded_forelegs_on_the_plate(int side)
    {
        var deer = Read("Dharma_0", "gilt").Select(p => p with { X = side * p.X - 1.041f })
            .Where(p => Math.Abs(p.X) < .44f && p.Y > .25f).ToArray();
        foreach (int face in new[] { -1, 1 })
        {
            var ear = deer.Where(p => p.X is > -.19f and < -.12f && p.Z * face > .09f);
            Assert.Contains(ear, p => p.Y > .989f);
            Assert.Contains(ear, p => p.Y is > .90f and < .945f);
            Assert.Contains(deer, p => p.X is > -.26f and < -.19f && p.Y is > .263f and < .275f && p.Z * face > .10f);
        }
    }
}
