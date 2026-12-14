using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

namespace Everest.Core.IceTools;

/// <summary>
/// The ice tools' meshes in the hand (#456, today's <c>ClimberBody.tool</c> and
/// <c>ToolHands.shaft</c>), each in the tool's own frame: the spike's point at the origin, the shaft
/// up <c>+y</c> and the pick out along <c>+x</c>. The ice axe is the real one off the pack (the
/// gear's "axe", <see cref="GearModels"/>), turned from where it's strapped into that frame, its
/// pick's steel made as thick as a real one's; the technical tool is its own model
/// (<c>climbers/gear/ice-tool.glb</c>), already in that frame. A hand closes on a shaft where it's
/// measured (<see cref="ShaftOf"/>).
/// </summary>
public static class ToolModels
{
    /// <summary>The axe's steel, and its shaft's aluminium, anodised dark (the gear's own looks).</summary>
    public const int Steel = 0x9a9ea5;
    public const int ShaftColour = 0x2b3038;

    /// <summary>A shaft as a hand would close on it where none is found: a plain one's.</summary>
    public static readonly Shaft Plain = new(0, 0.032, 0.022);

    /// <summary>The axe as the real gear has it, on the pack head down, turned into a tool's own frame:
    /// its spike's point, 30 cm up the pack and 9 cm to its right, to the origin, the head up.</summary>
    private static readonly Affine OffThePack = Affine.Translation(0.09, 0.3, 0) * Affine.RotationX(Math.PI);

    /// <summary>The real axe's pick, as its model has it, is a sheet of steel a millimetre and a half
    /// thick, which seen from the hand is a cut-out: a real one's is four and a half, its edges
    /// rounded. How thick it's made, how far its edges' light is turned round them, and how broad a
    /// plate of steel is to be one, in metres.</summary>
    private const double Thick = 0.0045;
    private const double Round = 0.8;
    private const double Broad = 0.05;

    /// <summary>Where a shaft is cut across to measure it, from the grip, metres.</summary>
    private static readonly double[] Cuts = [-0.02, 0, 0.02];

    /// <summary>The ice axe in the hand, for the figure's shader with no skeleton (every point on bone
    /// 0, wholly): each part of the real axe off the pack, in its look, the broad plates of its steel
    /// thickened.</summary>
    public static Geometry Axe(GearModels gear) => Geometry.Merge(gear.Piece("axe").Select(part =>
    {
        var colour = part.Role == "shaft" ? ShaftColour : Steel;
        var placed = Placed(part.Geometry, colour);
        return Unskinned(Thickened(placed), Kind.Metal);
    }).ToList());

    /// <summary>A tool's shaft where a hand closes on it, measured from its mesh <paramref name="grip"/>
    /// metres up it: cut across there, and a little below and above, and the middle cut by width
    /// kept; a plain shaft's where nothing's there.</summary>
    public static Shaft ShaftOf(Geometry geometry, double grip)
    {
        var cuts = Cuts.Select(off => Cut(geometry, grip + off)).OfType<Shaft>().OrderBy(cut => cut.Width).ToList();
        return cuts.Count == 0 ? Plain : cuts[cuts.Count / 2];
    }

    /// <summary>The shaft cut across at <paramref name="height"/>: where the mesh's edges cross it, how
    /// far they spread each way. None if nothing's there.</summary>
    private static Shaft? Cut(Geometry geometry, double height)
    {
        var position = geometry[Geometry.Position];
        var index = geometry.Index;
        var corners = index?.Length ?? position.Count;
        int Corner(int at) => index is null ? at : index[at];
        var (lowX, lowZ, highX, highZ) = (double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        for (var first = 0; first + 2 < corners; first += 3)
        {
            for (var edge = 0; edge < 3; edge++)
            {
                var one = position.Vector(Corner(first + edge));
                var other = position.Vector(Corner(first + (edge + 1) % 3));
                if ((one.Y - height) * (other.Y - height) >= 0)
                {
                    continue;
                }
                var share = (height - one.Y) / (other.Y - one.Y);
                var x = one.X + (other.X - one.X) * share;
                var z = one.Z + (other.Z - one.Z) * share;
                (lowX, lowZ) = (Math.Min(lowX, x), Math.Min(lowZ, z));
                (highX, highZ) = (Math.Max(highX, x), Math.Max(highZ, z));
            }
        }
        return double.IsFinite(lowX) ? new Shaft((lowX + highX) / 2, highX - lowX, highZ - lowZ) : null;
    }

    /// <summary>A real part off the pack, in the tool's frame, coloured all over.</summary>
    private static Geometry Placed(Geometry part, int colour)
    {
        var geometry = part.Clone();
        geometry.Apply(OffThePack);
        var linear = Colours.Linear(colour);
        geometry.Remove(Geometry.Colour);
        geometry.Remove(Geometry.Uv);
        geometry.Set("aColor", Channel.Filled(geometry.Count, (float)linear.X, (float)linear.Y, (float)linear.Z));
        return geometry;
    }

    /// <summary>A broad plate of the real axe's steel that its model cut thinner than a real one's, as
    /// thick as a real one, the way its sides face turned to match, and the light on its edges turned
    /// round towards the side of the plate each is on, so they read rounded; any other part as it is.
    /// In the tool's own frame, the plate across <c>z</c>.</summary>
    private static Geometry Thickened(Geometry geometry)
    {
        var (min, max) = geometry.Bounds();
        var half = Math.Max(Math.Abs(min.Z), Math.Abs(max.Z));
        var wide = Math.Max(max.X - min.X, max.Y - min.Y);
        if (half <= 0 || 2 * half >= Thick || wide < Broad)
        {
            return geometry;
        }
        var scale = Thick / (2 * half);
        var position = geometry[Geometry.Position];
        var normal = geometry[Geometry.Normal];
        for (var point = 0; point < position.Count; point++)
        {
            var z = (double)position[point, 2];
            position[point, 2] = (float)(z * scale);
            var facing = new V3(normal[point, 0], normal[point, 1], normal[point, 2] / scale).Normalized();
            if (Math.Abs(facing.Z) < 0.5)
            {
                facing = (facing with { Z = facing.Z + Math.Sign(z) * Round }).Normalized();
            }
            normal.Set(point, facing);
        }
        return geometry;
    }

    /// <summary>A rigid piece's points made ready for the figure's shader with no skeleton: of one
    /// stuff, open to the sky all round, and wholly on bone 0, which stays where the tool is.</summary>
    private static Geometry Unskinned(Geometry geometry, Kind kind)
    {
        var count = geometry.Count;
        var stuff = (float)kind;
        geometry.Set("aColor2", geometry["aColor"].Clone());
        geometry.Set("aKind", Channel.Filled(count, stuff));
        geometry.Set("aKind2", Channel.Filled(count, stuff));
        geometry.Set("aSide", Channel.Filled(count, (float)-Sculpt.Side));
        geometry.Set("aOcclusion", Channel.Filled(count, 1f));
        geometry.Set(Geometry.Bones, Channel.Filled(count, 0, 0, 0, 0));
        geometry.Set(Geometry.Weights, Channel.Filled(count, 1, 0, 0, 0));
        return geometry;
    }
}
