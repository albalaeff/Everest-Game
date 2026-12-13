using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Everest.Core.Climbers;

/// <summary>A part of a piece of gear: what it is to the outfit (<c>Role</c>: the helmet's shell, a
/// crampon's steel), and its mesh.</summary>
public sealed record GearPart(string Role, Geometry Geometry);

/// <summary>
/// The climbers' real gear: a helmet, ski goggles, a crampon, a boot, an ice axe and the pack, from
/// Sketchfab models under CC BY (see <c>climbers/gear/LICENSE.md</c>), as today's game has them
/// (<c>gear-models.ts</c>): each thinned to a game's share of triangles and turned into the frame of
/// the bone it is worn on. <see cref="ClimberBody"/> gives each part the outfit's look for its role,
/// fits the helmet and goggles to the head and hangs them on the skeleton.
/// </summary>
public sealed class GearModels
{
    /// <summary>The pieces in the files.</summary>
    public static readonly string[] Pieces = ["helmet", "goggles", "crampon", "boot", "axe", "pack"];
    /// <summary>The file's first four bytes: "GEAR".</summary>
    private const uint Magic = 0x52414547;
    private readonly Dictionary<string, GearPart[]> _pieces;

    private GearModels(Dictionary<string, GearPart[]> pieces) => _pieces = pieces;

    /// <summary>A piece's parts, each a fresh copy to place.</summary>
    public IReadOnlyList<GearPart> Piece(string name) =>
        _pieces.TryGetValue(name, out var parts)
            ? parts.Select(part => part with { Geometry = part.Geometry.Clone() }).ToArray()
            : throw new ArgumentOutOfRangeException(nameof(name), $"No {name} among the gear");

    /// <summary>The pieces of several files as one gear.</summary>
    public static GearModels Together(IEnumerable<GearModels> files) =>
        new(files.SelectMany(file => file._pieces).ToDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>The gear from its file: "GEAR", the pieces' count; each piece its name and its parts'
    /// count; each part its role, what else its points carry (1: texture places, 2: colours), its
    /// points' and corners' counts, the points' places and normals as floats, their texture places
    /// as floats and their colours as bytes if they have them, and the triangles' corners as 16-bit
    /// numbers, the colours and the corners each padded to four bytes.</summary>
    public static GearModels Parse(ReadOnlySpan<byte> file)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            throw new InvalidDataException("Not the gear's file");
        }
        var offset = 8;
        string Text(ReadOnlySpan<byte> bytes)
        {
            var length = bytes[offset];
            var value = Encoding.Latin1.GetString(bytes.Slice(offset + 1, length));
            offset += 1 + length;
            return value;
        }
        var pieces = new Dictionary<string, GearPart[]>();
        for (var piece = BinaryPrimitives.ReadUInt32LittleEndian(file[4..]); piece > 0; piece--)
        {
            var name = Text(file);
            var parts = new List<GearPart>();
            for (int part = file[offset++]; part > 0; part--)
            {
                var role = Text(file);
                var carries = file[offset++];
                var points = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[offset..]);
                var corners = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + 4)..]);
                offset += 8;
                var geometry = new Geometry()
                    .Set(Geometry.Position, Bytes.Floats(file, ref offset, points * 3), 3)
                    .Set(Geometry.Normal, Bytes.Floats(file, ref offset, points * 3), 3);
                if ((carries & 1) != 0)
                {
                    geometry.Set(Geometry.Uv, Bytes.Floats(file, ref offset, points * 2), 2);
                }
                if ((carries & 2) != 0)
                {
                    var colours = new float[points * 3];
                    for (var at = 0; at < colours.Length; at++)
                    {
                        colours[at] = file[offset + at] / 255f;
                    }
                    offset += Bytes.Padded(points * 3);
                    geometry.Set(Geometry.Colour, colours, 3);
                }
                geometry.Index = Bytes.Corners(file, ref offset, corners);
                parts.Add(new GearPart(role, geometry));
            }
            pieces[name] = [.. parts];
        }
        return new GearModels(pieces);
    }
}

/// <summary>Reading the models' files: little-endian floats and 16-bit corners, blocks padded to
/// four bytes.</summary>
internal static class Bytes
{
    public static int Padded(int bytes) => bytes + (4 - bytes % 4) % 4;

    public static float[] Floats(ReadOnlySpan<byte> file, ref int offset, int count)
    {
        var floats = MemoryMarshal.Cast<byte, float>(file.Slice(offset, count * 4)).ToArray();
        offset += count * 4;
        return floats;
    }

    public static int[] Corners(ReadOnlySpan<byte> file, ref int offset, int count)
    {
        var corners = new int[count];
        for (var corner = 0; corner < count; corner++)
        {
            corners[corner] = BinaryPrimitives.ReadUInt16LittleEndian(file[(offset + 2 * corner)..]);
        }
        offset += Padded(count * 2);
        return corners;
    }
}
