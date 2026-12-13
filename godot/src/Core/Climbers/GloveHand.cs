using System;

namespace Everest.Core.Climbers;

/// <summary>
/// What the scanned hand's gloves share (today's <c>GloveHand</c>'s own makings): the suit's cuff
/// and sleeve on the glove's wrist, and a left hand from the right. The hand holding a device up
/// to read it, today's <c>GloveHand</c> itself, comes with the devices.
/// </summary>
public static class GloveHand
{
    /// <summary>The cuff's binding, and the sleeve, the red of the player's own jacket, so it
    /// matches the arm seen looking down.</summary>
    private const int Cuff = 0x16171b;

    /// <summary>The suit's cuff and its sleeve round the forearm, from the glove's cuff towards the
    /// elbow, <paramref name="length"/> of it, in the hand's frame: along the forearm the way it
    /// rests, which the arm's bone turns.</summary>
    public static Geometry Sleeve(HandRig rig, double length = 0.34)
    {
        var down = -rig.Along;
        var turn = Along(down);
        V3 At(double metres) => down * metres + rig.Palmar * 0.004 + rig.Across * 0.003;
        return new Solid()
            .Tube(Cuff, new Placing(At(0.042), new V3(0.078, 0.036, 0.064), turn), 1.04, 16)
            .Limb(ClimberBody.Player.Suit, length, 0.04, 0.056, 3, new Placing(At(0.056), null, Along(rig.Along)))
            .Build();
    }

    /// <summary>A hand's skin mirrored across its own x, or across another of its axes, 0 to 2: a
    /// left hand from a right one, its triangles turned round so their fronts still face out.</summary>
    public static Geometry Mirrored(Geometry source, int axis = 0)
    {
        var geometry = source.Clone();
        foreach (var name in new[] { Geometry.Position, Geometry.Normal })
        {
            var channel = geometry[name];
            for (var point = 0; point < channel.Count; point++)
            {
                channel[point, axis] = -channel[point, axis];
            }
        }
        if (geometry.Index is { } index)
        {
            for (var corner = 0; corner + 2 < index.Length; corner += 3)
            {
                (index[corner + 1], index[corner + 2]) = (index[corner + 2], index[corner + 1]);
            }
        }
        return geometry;
    }

    /// <summary>The turn that stands a thing's own axis, up it, along <paramref name="way"/>, as an
    /// <c>XYZ</c> Euler: as three.js finds it from the quaternion, through its matrix.</summary>
    private static V3 Along(V3 way)
    {
        var m = Affine.Rotation(Quat.FromUnitVectors(V3.Up, way.Normalized()));
        var (m11, m12, m13) = (m.Ax.X, m.Ay.X, m.Az.X);
        var (m22, m23) = (m.Ay.Y, m.Az.Y);
        var (m32, m33) = (m.Ay.Z, m.Az.Z);
        var y = Math.Asin(Math.Clamp(m13, -1, 1));
        return Math.Abs(m13) < 0.9999999
            ? new V3(Math.Atan2(-m23, m33), y, Math.Atan2(-m12, m11))
            : new V3(Math.Atan2(m32, m22), y, 0);
    }
}
