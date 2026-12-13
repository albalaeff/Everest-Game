using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>What a head's helmet and glasses are fitted by, in the head bone's own frame (metres, the
/// face towards −z): where the left eye's centre is, the right's being its mirror, and the box the
/// head fills.</summary>
public sealed record HeadFit(V3 Eyes, V3 Min, V3 Max);

/// <summary>
/// A climber's head and face: a real one, cut from the Microsoft Rocketbox avatars (MIT; see
/// <c>climbers/heads/LICENSE.md</c>), as today's game has it (<c>head-model.ts</c>): its mesh already
/// turned into the head bone's frame, each point weighted to the head, the neck and the chest as the
/// avatar's own were; its skin the avatar's colour, normal and specular maps.
/// </summary>
public static class HeadModel
{
    /// <summary>Pemba's head, and the other climbers'.</summary>
    public const string Pemba = "male-adult-10";
    public const string Climber = "male-adult-05";
    /// <summary>The binary's first four bytes: "HEAD".</summary>
    private const uint Magic = 0x44414548;

    /// <summary>Each head's measures, as the files were cut.</summary>
    public static readonly IReadOnlyDictionary<string, HeadFit> Fits = new Dictionary<string, HeadFit>
    {
        [Pemba] = new(new V3(-0.0319, 0.099, -0.0859), new V3(-0.1018, -0.0874, -0.1322), new V3(0.1056, 0.2351, 0.1261)),
        [Climber] = new(new V3(-0.0319, 0.099, -0.0859), new V3(-0.0957, -0.0978, -0.1387), new V3(0.0957, 0.2082, 0.098)),
    };

    /// <summary>A head's mesh from its binary (magic, counts; positions, normals and texture places
    /// as floats; the head's, the neck's and the chest's shares of each point as bytes; the
    /// triangles' corners), put on the skeleton's rest pose, its tangents worked out as three.js
    /// does.</summary>
    public static Geometry Parse(ReadOnlySpan<byte> file)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            throw new InvalidDataException("Not a head's mesh");
        }
        var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[4..]);
        var corners = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[8..]);
        var offset = 12;
        var positions = Bytes.Floats(file, ref offset, count * 3);
        var normals = Bytes.Floats(file, ref offset, count * 3);
        var places = Bytes.Floats(file, ref offset, count * 2);
        var shares = file.Slice(offset, count * 4);
        offset += count * 4;
        var index = new int[corners];
        for (var corner = 0; corner < corners; corner++)
        {
            index[corner] = BinaryPrimitives.ReadUInt16LittleEndian(file[(offset + 2 * corner)..]);
        }
        var bones = new float[count * 4];
        var weights = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            double onHead = shares[4 * point];
            double onNeck = shares[4 * point + 1];
            double onChest = shares[4 * point + 2];
            var total = onHead + onNeck + onChest;
            if (total == 0)
            {
                total = 1;
            }
            bones[4 * point] = ClimberRig.Head;
            bones[4 * point + 1] = ClimberRig.Neck;
            bones[4 * point + 2] = ClimberRig.Chest;
            weights[4 * point] = (float)(onHead / total);
            weights[4 * point + 1] = (float)(onNeck / total);
            weights[4 * point + 2] = (float)(onChest / total);
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, positions, 3)
            .Set(Geometry.Normal, normals, 3)
            .Set(Geometry.Uv, places, 2)
            .Set(Geometry.Bones, bones, 4)
            .Set(Geometry.Weights, weights, 4);
        geometry.Index = index;
        var rest = ClimberRig.Rest();
        geometry.Apply(Affine.Compose(rest.Places[ClimberRig.Head], rest.Turns[ClimberRig.Head], V3.One));
        geometry.ComputeTangents();
        return geometry;
    }
}
