using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// What the climbers wear near: a real down jacket and real mountain trousers, from Sketchfab models
/// under CC BY 4.0 (see <c>climbers/garments/LICENSE.md</c>), as today's game has them
/// (<c>garment-models.ts</c>): thinned, turned to face −z, stretched to the climbers' proportions and
/// put on the rest pose of their skeleton, every point with the bones it moves with. Both garments
/// are one geometry; each point's role (<see cref="Roles"/>) says which cloth it is, and how open it
/// is to the sky round it (<c>aOpen</c>) how much the cloth's own folds, the pack and its straps
/// shade it.
/// </summary>
public static class GarmentModels
{
    /// <summary>What each point is, in the order of the file's role numbers: the jacket's shell, its
    /// lining, its rib knit cuffs and hem, its zip's tape, the trousers, and the jacket's collar.</summary>
    public static readonly string[] Roles = ["shell", "lining", "rib", "zip", "trousers", "collar"];
    /// <summary>The file's first four bytes: "GARM".</summary>
    private const uint Magic = 0x4d524147;

    /// <summary>The garments from their file, as one geometry: "GARM", the garments' count; each
    /// garment its name (a byte for its length, then its letters), padded to four bytes; its points'
    /// and corners' counts; the points' places, normals and texture places as floats; their four
    /// bones and those bones' shares in 255ths, as bytes; their roles as bytes; how open each is to
    /// the sky round it, as bytes (255 wide open); and the triangles' corners as 16-bit numbers;
    /// each block padded to four bytes.</summary>
    public static Geometry Parse(ReadOnlySpan<byte> file)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            throw new InvalidDataException("Not the garments' file");
        }
        var offset = 8;
        var pieces = new List<Geometry>();
        for (var garment = BinaryPrimitives.ReadUInt32LittleEndian(file[4..]); garment > 0; garment--)
        {
            offset += Bytes.Padded(1 + file[offset]);
            var points = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[offset..]);
            var corners = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + 4)..]);
            offset += 8;
            var positions = Bytes.Floats(file, ref offset, points * 3);
            var normals = Bytes.Floats(file, ref offset, points * 3);
            var places = Bytes.Floats(file, ref offset, points * 2);
            static float[] Each(ReadOnlySpan<byte> bytes, ref int at, int count, float scale)
            {
                var values = new float[count];
                for (var index = 0; index < count; index++)
                {
                    values[index] = bytes[at + index] * scale;
                }
                at += Bytes.Padded(count);
                return values;
            }
            var bones = Each(file, ref offset, points * 4, 1);
            var shares = Each(file, ref offset, points * 4, 1 / 255f);
            var roles = Each(file, ref offset, points, 1);
            var open = Each(file, ref offset, points, 1 / 255f);
            var geometry = new Geometry()
                .Set(Geometry.Position, positions, 3)
                .Set(Geometry.Normal, normals, 3)
                .Set(Geometry.Uv, places, 2)
                .Set(Geometry.Bones, bones, 4)
                .Set(Geometry.Weights, shares, 4)
                .Set("aRole", roles, 1)
                .Set("aOpen", open, 1);
            geometry.Index = Bytes.Corners(file, ref offset, corners);
            pieces.Add(geometry);
        }
        return Geometry.Merge(pieces);
    }
}
