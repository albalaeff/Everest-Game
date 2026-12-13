using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Everest.Core.Climbers;

/// <summary>A bone of the hand: its name, its parent's place in the list (−1 for the root), and
/// where the joint it turns about is, in the hand's own metres.</summary>
public sealed record HandBone(string Name, int Parent, V3 Joint);

/// <summary>
/// The scanned hand in its liner glove (#342, today's <c>public/models/gear/hand.glb</c>), read as
/// three.js's glTF loader reads it for today's game: its skin (places, normals made unit,
/// texture places, its points' four bones and their shares made to add up to one), its skeleton's
/// joints where they rest, in the order the points' bones name them, and its material's two
/// pictures as the file keeps them (JPEG): the glove's colour and its relief (a normal map).
/// In metres from the wrist's joint, the fingers up <c>y</c>, the palm facing <c>z</c>, the thumb
/// towards <c>x</c>: a right hand.
/// </summary>
public sealed record HandScan(Geometry Geometry, IReadOnlyList<HandBone> Bones, byte[] Colour, byte[] Relief, double Roughness)
{
    private const uint Magic = 0x46546C67;
    private const uint JsonChunk = 0x4E4F534A;
    private const uint BinaryChunk = 0x004E4942;

    /// <summary>The hand from a binary glTF's bytes: its first mesh, skinned by its first skin.</summary>
    public static HandScan Read(byte[] glb)
    {
        if (glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != Magic)
        {
            throw new FormatException("Not a binary glTF");
        }
        var jsonLength = (int)BitConverter.ToUInt32(glb, 12);
        if (BitConverter.ToUInt32(glb, 16) != JsonChunk)
        {
            throw new FormatException("A binary glTF's first chunk is its JSON");
        }
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLength));
        var root = json.RootElement;
        var binary = 20 + jsonLength;
        if (BitConverter.ToUInt32(glb, binary + 4) != BinaryChunk)
        {
            throw new FormatException("The binary glTF has no binary chunk after its JSON");
        }
        var data = binary + 8;
        var accessors = root.GetProperty("accessors");
        var views = root.GetProperty("bufferViews");

        // An accessor's numbers, as floats (whole numbers for bones and corners).
        float[] Read(int accessor, out int size)
        {
            var it = accessors[accessor];
            var view = views[it.GetProperty("bufferView").GetInt32()];
            size = it.GetProperty("type").GetString() switch
            {
                "SCALAR" => 1,
                "VEC2" => 2,
                "VEC3" => 3,
                "VEC4" => 4,
                var other => throw new FormatException($"An accessor of {other}"),
            };
            var count = it.GetProperty("count").GetInt32() * size;
            var start = data + Optional(view, "byteOffset") + Optional(it, "byteOffset");
            var kind = it.GetProperty("componentType").GetInt32();
            var numbers = new float[count];
            for (var k = 0; k < count; k++)
            {
                numbers[k] = kind switch
                {
                    5126 => BitConverter.ToSingle(glb, start + k * 4),
                    5123 => BitConverter.ToUInt16(glb, start + k * 2),
                    5125 => BitConverter.ToUInt32(glb, start + k * 4),
                    5121 => glb[start + k],
                    _ => throw new FormatException($"A component type of {kind}"),
                };
            }
            return numbers;
        }

        var primitive = root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var attributes = primitive.GetProperty("attributes");
        var geometry = new Geometry();
        var places = Read(attributes.GetProperty("POSITION").GetInt32(), out _);
        var normals = Read(attributes.GetProperty("NORMAL").GetInt32(), out _);
        // Made a length of one, as the loader's identity move makes them.
        for (var point = 0; point < normals.Length / 3; point++)
        {
            var unit = new V3(normals[point * 3], normals[point * 3 + 1], normals[point * 3 + 2]).Normalized();
            normals[point * 3] = (float)unit.X;
            normals[point * 3 + 1] = (float)unit.Y;
            normals[point * 3 + 2] = (float)unit.Z;
        }
        geometry.Set(Geometry.Position, places, 3);
        geometry.Set(Geometry.Normal, normals, 3);
        geometry.Set(Geometry.Uv, Read(attributes.GetProperty("TEXCOORD_0").GetInt32(), out _), 2);
        geometry.Set(Geometry.Bones, Read(attributes.GetProperty("JOINTS_0").GetInt32(), out _), 4);
        var shares = Read(attributes.GetProperty("WEIGHTS_0").GetInt32(), out _);
        // Each point's shares made to add up to one, as the loader makes a skinned mesh's.
        for (var point = 0; point < shares.Length / 4; point++)
        {
            double x = shares[point * 4], y = shares[point * 4 + 1], z = shares[point * 4 + 2], w = shares[point * 4 + 3];
            var scale = 1.0 / (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) + Math.Abs(w));
            if (double.IsInfinity(scale))
            {
                (x, y, z, w, scale) = (1, 0, 0, 0, 1);
            }
            shares[point * 4] = (float)(x * scale);
            shares[point * 4 + 1] = (float)(y * scale);
            shares[point * 4 + 2] = (float)(z * scale);
            shares[point * 4 + 3] = (float)(w * scale);
        }
        geometry.Set(Geometry.Weights, shares, 4);
        geometry.Index = Read(primitive.GetProperty("indices").GetInt32(), out _).Select(corner => (int)corner).ToArray();

        // The skeleton: each joint's node, its parent's place among them, where it rests.
        var nodes = root.GetProperty("nodes");
        var joints = root.GetProperty("skins")[0].GetProperty("joints").EnumerateArray().Select(joint => joint.GetInt32()).ToList();
        int ParentOf(int node)
        {
            for (var other = 0; other < nodes.GetArrayLength(); other++)
            {
                if (nodes[other].TryGetProperty("children", out var children)
                    && children.EnumerateArray().Any(child => child.GetInt32() == node))
                {
                    return other;
                }
            }
            return -1;
        }
        V3 At(int node)
        {
            var own = nodes[node].TryGetProperty("translation", out var moved)
                ? new V3(moved[0].GetDouble(), moved[1].GetDouble(), moved[2].GetDouble())
                : V3.Zero;
            var parent = ParentOf(node);
            return parent < 0 ? own : At(parent) + own;
        }
        var bones = joints
            .Select(node => new HandBone(nodes[node].GetProperty("name").GetString() ?? "", joints.IndexOf(ParentOf(node)), At(node)))
            .ToList();

        // The material's pictures.
        var material = root.GetProperty("materials")[primitive.GetProperty("material").GetInt32()];
        byte[] Picture(JsonElement reference)
        {
            var texture = root.GetProperty("textures")[reference.GetProperty("index").GetInt32()];
            var image = root.GetProperty("images")[texture.GetProperty("source").GetInt32()];
            var view = views[image.GetProperty("bufferView").GetInt32()];
            var start = data + Optional(view, "byteOffset");
            return glb[start..(start + view.GetProperty("byteLength").GetInt32())];
        }
        var metal = material.GetProperty("pbrMetallicRoughness");
        var roughness = metal.TryGetProperty("roughnessFactor", out var rough) ? rough.GetDouble() : 1;
        return new HandScan(geometry, bones, Picture(metal.GetProperty("baseColorTexture")), Picture(material.GetProperty("normalTexture")), roughness);
    }

    private static int Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetInt32() : 0;
}
