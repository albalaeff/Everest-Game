using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Everest.Tests;

/// <summary>The Buddha eyes on the stupa's tower were copied from the real ones and are finished. Work on the tower round them
/// leaves their artwork, its shader and the wall it is painted on as they are, to the byte.</summary>
public class BoudhaEyesTests
{
    [Theory]
    [InlineData("godot/boudha/eyes.jpg", "98bfab8f5226ad5afc0d600683377258a7906f0766b43c8d09c41b257ff8528d")]
    [InlineData("godot/boudha/eyes_relief.jpg", "41bc12b5bfce190dbe0badc590276d081d4135d2becef8ad9538e0eeb8739f79")]
    [InlineData("godot/shaders/boudha_face.gdshader", "c90be20917a5de3c007005787332fecd254ac29ec325e2c6ee396934c3a5b0b0")]
    public void The_artwork_is_the_one_everybody_knows(string file, string hash) =>
        Assert.Equal(hash, Convert.ToHexStringLower(SHA256.HashData(Repository.Bytes(file))));

    [Fact]
    public void It_sits_where_it_always_sat_on_all_four_sides()
    {
        byte[] file = Repository.Bytes("godot/boudha/Stupa.glb");
        int length = BitConverter.ToInt32(file, 12);
        using var model = JsonDocument.Parse(file.AsMemory(20, length));
        var root = model.RootElement;
        var views = root.GetProperty("bufferViews");
        var data = new SortedDictionary<string, (int At, int Size)>(StringComparer.Ordinal);
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
            foreach (var surface in mesh.GetProperty("primitives").EnumerateArray())
            {
                if (root.GetProperty("materials")[surface.GetProperty("material").GetInt32()].GetProperty("name").GetString() != "face") continue;
                void Keep(string name, int accessor)
                {
                    var view = views[root.GetProperty("accessors")[accessor].GetProperty("bufferView").GetInt32()];
                    data.Add($"{mesh.GetProperty("name").GetString()} {name}", (28 + length + view.GetProperty("byteOffset").GetInt32(), view.GetProperty("byteLength").GetInt32()));
                }
                Keep("INDEX", surface.GetProperty("indices").GetInt32());
                foreach (var attribute in surface.GetProperty("attributes").EnumerateObject()) Keep(attribute.Name, attribute.Value.GetInt32());
            }
        // Places, directions, texture coordinates, the shade of the cornice and the triangles, for three distances.
        Assert.Equal(18, data.Count);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (name, (at, size)) in data)
        {
            hash.AppendData(Encoding.ASCII.GetBytes(name));
            hash.AppendData(file, at, size);
        }
        Assert.Equal("6f56371e810fd1694eed7f164677bc4f159e06929b5228f6548c0b52e2ad7117", Convert.ToHexStringLower(hash.GetHashAndReset()));
    }
}
