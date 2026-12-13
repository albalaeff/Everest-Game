using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Everest.Core.Level;

/// <summary>Something that stands on the ground and keeps the sky off it: where its foot is, how wide it
/// is at the foot and how tall, in metres.</summary>
public interface IStanding
{
    double X { get; }

    double Z { get; }

    double Width { get; }

    double Depth { get; }

    double Height { get; }
}

/// <summary>
/// How much of the sky each point of the ground sees, 0 to 1 (`SkyShare` in src/rendering3d/sky-share.ts):
/// all of it on open snow, half at a wall's foot, little on a crevasse's floor. It is what gives the
/// picture its depth (#313): the sky's light on a point is scaled by it, so a crevasse darkens down
/// its walls and a tower's foot sits in its own shade. Worked out once, when the level loads, from
/// the ground's own points and what stands on them, and kept at the points: nothing is worked out per
/// frame.
/// </summary>
public sealed class SkyShare
{
    /// <summary>The ways the horizon is looked for from a point, in rows and columns of its sheet.</summary>
    private static readonly (int Up, int Across)[] Ways = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>How many points off the horizon is looked for, each way.</summary>
    private static readonly int[] Steps = [1, 2, 3, 5, 8, 12, 18, 26];

    /// <summary>A square of the map of what stands on the ground, in metres, and how far a tower's shade
    /// reaches out from its foot, as a share of its height and at most.</summary>
    private const double CellSize = 1;
    private static readonly (double Share, double Most) Reach = (0.7, 7);

    /// <summary>How much of the sky a tower takes from the ground at its very foot.</summary>
    private const double AtFoot = 0.6;

    private readonly float[] _shade;
    private readonly int _columns;
    private readonly int _rows;
    private readonly double _left;
    private readonly double _near;

    /// <param name="standing">What stands on the ground: the towers of ice.</param>
    public SkyShare(IReadOnlyList<IStanding> standing)
    {
        double left = 0, right = 0, near = 0, far = 0;
        foreach (var tower in standing)
        {
            left = Math.Min(left, tower.X);
            right = Math.Max(right, tower.X);
            near = Math.Min(near, tower.Z);
            far = Math.Max(far, tower.Z);
        }
        const double margin = 24;
        _left = left - margin;
        _near = near - margin;
        _columns = (int)Math.Ceiling((right - left + 2 * margin) / CellSize) + 1;
        _rows = (int)Math.Ceiling((far - near + 2 * margin) / CellSize) + 1;
        _shade = new float[_columns * _rows];
        foreach (var tower in standing)
        {
            var foot = Math.Max(tower.Width, tower.Depth) * 0.45;
            var reach = Math.Min(tower.Height * Reach.Share, Reach.Most);
            var outward = foot + reach;
            var fromColumn = (int)Math.Floor((tower.X - outward - _left) / CellSize);
            var fromRow = (int)Math.Floor((tower.Z - outward - _near) / CellSize);
            var cells = (int)Math.Ceiling(2 * outward / CellSize) + 1;
            for (var row = fromRow; row <= fromRow + cells; row++)
            {
                for (var column = fromColumn; column <= fromColumn + cells; column++)
                {
                    if (row < 0 || column < 0 || row >= _rows || column >= _columns)
                    {
                        continue;
                    }
                    var off = V8.Hypot(_left + column * CellSize - tower.X, _near + row * CellSize - tower.Z);
                    var share = 1 - Math.Min(Math.Max((off - foot) / reach, 0), 1);
                    var taken = AtFoot * share * share;
                    var index = row * _columns + column;
                    // Two towers by one another take more than either, never all.
                    _shade[index] = (float)(1 - (1 - (double)_shade[index]) * (1 - taken));
                }
            }
        }
    }

    /// <summary>The share of the sky left at a place by what stands round it, 0 to 1.</summary>
    public double Under(double x, double z)
    {
        var column = (x - _left) / CellSize;
        var row = (z - _near) / CellSize;
        var c = (int)Math.Floor(column);
        var r = (int)Math.Floor(row);
        if (c < 0 || r < 0 || c >= _columns - 1 || r >= _rows - 1)
        {
            return 1;
        }
        var acrossShare = column - c;
        var upShare = row - r;
        double At(int rr, int cc) => _shade[rr * _columns + cc];
        var taken = (At(r, c) * (1 - acrossShare) + At(r, c + 1) * acrossShare) * (1 - upShare)
            + (At(r + 1, c) * (1 - acrossShare) + At(r + 1, c + 1) * acrossShare) * upShare;
        return 1 - taken;
    }

    /// <summary>The share of the sky each point of a sheet of ground sees: <paramref name="positions"/>
    /// are its points, x, y and z in turn, in <paramref name="rows"/> rows of <paramref name="columns"/>.
    /// From each point the horizon is found eight ways across the sheet; what it hides of the sky, a
    /// wall more than a slope, is taken off.</summary>
    public float[] Over(float[] positions, int rows, int columns)
    {
        var shares = new float[rows * columns];
        // Row by row on the cores free: each point's share is its own.
        Parallel.For(0, rows, r =>
        {
            for (var c = 0; c < columns; c++)
            {
                var index = r * columns + c;
                double x = positions[3 * index];
                double y = positions[3 * index + 1];
                double z = positions[3 * index + 2];
                var hidden = 0.0;
                foreach (var (up, across) in Ways)
                {
                    // The sine of the horizon's height this way, squared: the share of a flat ground's
                    // light from the sky that a horizon so high keeps off.
                    var highest = 0.0;
                    foreach (var step in Steps)
                    {
                        var rr = r + up * step;
                        var cc = c + across * step;
                        if (rr < 0 || cc < 0 || rr >= rows || cc >= columns)
                        {
                            break;
                        }
                        var other = rr * columns + cc;
                        var rise = positions[3 * other + 1] - y;
                        if (rise <= 0)
                        {
                            continue;
                        }
                        var away = V8.Hypot(positions[3 * other] - x, positions[3 * other + 2] - z);
                        highest = Math.Max(highest, rise * rise / (rise * rise + away * away));
                    }
                    hidden += highest;
                }
                shares[index] = (float)((1 - hidden / Ways.Length) * Under(x, z));
            }
        });
        return shares;
    }
}
