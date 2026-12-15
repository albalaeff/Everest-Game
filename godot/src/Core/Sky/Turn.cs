using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// A turn from one set of axes to another (the real sky's frames, #525): a 3×3 matrix whose
/// rows are the new axes in the old ones, so a way's parts in the new axes are its dot products with
/// them. Astronomy's frame turns are written the same way, R1, R2 and R3 turning the axes about x, y
/// and z (the IAU's precession, the Earth's turning under the stars).
/// </summary>
public readonly record struct Turn(V3 X, V3 Y, V3 Z)
{
    public static readonly Turn None = new(new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1));

    /// <summary>The axes turned by <paramref name="angle"/> radians about x.</summary>
    public static Turn R1(double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return new(new V3(1, 0, 0), new V3(0, cos, sin), new V3(0, -sin, cos));
    }

    /// <summary>The axes turned by <paramref name="angle"/> radians about y.</summary>
    public static Turn R2(double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return new(new V3(cos, 0, -sin), new V3(0, 1, 0), new V3(sin, 0, cos));
    }

    /// <summary>The axes turned by <paramref name="angle"/> radians about z.</summary>
    public static Turn R3(double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return new(new V3(cos, sin, 0), new V3(-sin, cos, 0), new V3(0, 0, 1));
    }

    /// <summary>A way's parts in the new axes.</summary>
    public V3 Of(V3 way) => new(X.Dot(way), Y.Dot(way), Z.Dot(way));

    /// <summary>The way back: the old axes in the new ones.</summary>
    public Turn Back => new(new V3(X.X, Y.X, Z.X), new V3(X.Y, Y.Y, Z.Y), new V3(X.Z, Y.Z, Z.Z));

    /// <summary>This turn and then <paramref name="next"/>.</summary>
    public Turn Then(Turn next)
    {
        var back = Back;
        return new(back.Of(next.X), back.Of(next.Y), back.Of(next.Z));
    }
}
