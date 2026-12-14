using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Hazards;

/// <summary>
/// The ground under the hazards' puffs (#315), for a puff to thin away where the ground cuts it. Not
/// the scene's depth: a material that reads it, once made, has the Mobile renderer resolve the depth
/// buffer every frame for the rest of the game (Godot 4.8's `global_surface_data.depth_texture_used`
/// is never reset), about half a millisecond on the laptop with nothing falling. Instead the drawn
/// ground's height on a grid, each point looked up once as puffs come over it, and between four points
/// a plane: how high it is under a place and which way it faces.
/// </summary>
/// <param name="height">How high the ground is drawn at (x, z); −∞ off it.</param>
/// <param name="spacing">How far apart the grid's points are, in metres.</param>
public sealed class PuffGround(Func<double, double, double> height, double spacing = 2)
{
    /// <summary>The most points kept: past it the grid is forgotten and looked up again as it's needed.</summary>
    public const int MostKept = 1 << 18;

    private readonly Dictionary<(int, int), double> _heights = [];

    /// <summary>How many of the grid's points have been looked up and are kept.</summary>
    public int Kept => _heights.Count;

    /// <summary>The ground under (<paramref name="x"/>, <paramref name="z"/>): how high it is there and
    /// the way it faces, up and leaning away from its rise; null off the ground.</summary>
    public (double Height, V3 Normal)? Under(double x, double z)
    {
        var u = x / spacing;
        var v = z / spacing;
        var column = (int)Math.Floor(u);
        var row = (int)Math.Floor(v);
        var across = u - column;
        var up = v - row;
        var h00 = Height(column, row);
        var h10 = Height(column + 1, row);
        var h01 = Height(column, row + 1);
        var h11 = Height(column + 1, row + 1);
        if (!double.IsFinite(h00 + h10 + h01 + h11))
        {
            return null;
        }
        var at = h00 * (1 - across) * (1 - up) + h10 * across * (1 - up) + h01 * (1 - across) * up + h11 * across * up;
        var riseX = ((h10 - h00) * (1 - up) + (h11 - h01) * up) / spacing;
        var riseZ = ((h01 - h00) * (1 - across) + (h11 - h10) * across) / spacing;
        return (at, new V3(-riseX, 1, -riseZ).Normalized());
    }

    private double Height(int column, int row)
    {
        if (_heights.TryGetValue((column, row), out var known))
        {
            return known;
        }
        if (_heights.Count >= MostKept)
        {
            _heights.Clear();
        }
        var found = height(column * spacing, row * spacing);
        _heights[(column, row)] = found;
        return found;
    }
}
