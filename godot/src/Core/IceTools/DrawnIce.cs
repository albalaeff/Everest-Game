using System;
using Everest.Core.Climbers;

namespace Everest.Core.IceTools;

/// <summary>
/// The ice as the level draws it (<c>DrawnGround.HeightAt</c>), where the marks go on it: a line
/// meets it where it first goes under the drawn ground, found a centimetre at a time and then halved
/// down to a tenth of a millimetre; the ice faces out of the ground's slope there. A face of ice is
/// drawn as a steep slope from one row of the ground's points to the next, not straight up, so the
/// ground's height over a point says which side of it the point is on. What's knocked off the ice comes
/// down on the same ground.
/// </summary>
public sealed class DrawnIce(Func<double, double, double> heightAt) : IIceSurface
{
    /// <summary>How far along the line each look goes, how many times the last step is halved, and how
    /// far apart the ground's height is read to find its slope, metres.</summary>
    private const double Step = 0.01;
    private const int Halvings = 7;
    private const double Slope = 0.01;

    public (V3 At, V3 Normal)? Cast(V3 from, V3 way, double far)
    {
        if (Under(from))
        {
            // Begun inside the ice: no way in along the line.
            return null;
        }
        var outside = 0.0;
        for (var gone = Step; gone <= far + 1e-9; gone += Step)
        {
            if (!Under(from + way * gone))
            {
                outside = gone;
                continue;
            }
            var inside = gone;
            for (var halving = 0; halving < Halvings; halving++)
            {
                var middle = (outside + inside) / 2;
                if (Under(from + way * middle))
                {
                    inside = middle;
                }
                else
                {
                    outside = middle;
                }
            }
            var at = from + way * ((outside + inside) / 2);
            var normal = NormalAt(at);
            return (at, normal.Dot(way) > 0 ? -normal : normal);
        }
        return null;
    }

    public double GroundUnder(V3 at) => heightAt(at.X, at.Z);

    /// <summary>Whether a point is under the drawn ground, in the ice or the snow.</summary>
    private bool Under(V3 at) => at.Y < heightAt(at.X, at.Z);

    /// <summary>The way out of the ground at a point on it: square to its slope there.</summary>
    private V3 NormalAt(V3 at)
    {
        double Height(double x, double z)
        {
            var height = heightAt(x, z);
            return double.IsFinite(height) ? height : at.Y;
        }
        var dx = (Height(at.X + Slope, at.Z) - Height(at.X - Slope, at.Z)) / (2 * Slope);
        var dz = (Height(at.X, at.Z + Slope) - Height(at.X, at.Z - Slope)) / (2 * Slope);
        return new V3(-dx, 1, -dz).Normalized();
    }
}
