using System;
using System.Collections.Generic;
using Everest.Core.Level;

namespace Everest.Core;

/// <summary>
/// The snow's prints along the trail (#393): how deep each point of the snow has been pressed down,
/// a byte for each centimetre square, on a map that follows the trail (<see cref="Trail"/>):
/// <see cref="Reach"/> metres to each side of its centre, in layers <see cref="LayerLength"/> metres
/// up the valley, as the ground's shader reads them (a texture array, one layer each). A boot's
/// print is pressed into whatever snow is there, so a print in a print goes deeper, and the trench
/// the route's boots have trodden is as real as the print the player's boot leaves in it.
/// </summary>
public sealed class PrintMap
{
    /// <summary>Texels a layer has each way, and how big one is, in metres.</summary>
    public const int Size = 512;
    public const double Texel = 0.01;

    /// <summary>How far the map reaches to each side of the trail's centre, and how far up the
    /// valley a layer reaches, in metres.</summary>
    public const double Reach = Size * Texel / 2;
    public const double LayerLength = Size * Texel;

    /// <summary>How deep the snow is pressed where a byte is 255, in metres.</summary>
    public const double Deepest = 0.1;

    private readonly byte[][] _layers;
    private readonly bool[] _changed;

    /// <param name="trail">How the trail winds.</param>
    /// <param name="from">How far up the valley the map starts, in metres.</param>
    /// <param name="to">How far up the valley it reaches.</param>
    public PrintMap(Trail trail, double from, double to)
    {
        Trail = trail;
        From = Math.Floor(from / LayerLength) * LayerLength;
        Count = Math.Max(1, (int)Math.Ceiling((to - From) / LayerLength));
        _layers = new byte[Count][];
        for (var layer = 0; layer < Count; layer++)
        {
            _layers[layer] = new byte[Size * Size];
        }
        _changed = new bool[Count];
    }

    public Trail Trail { get; }

    /// <summary>How far up the valley the first layer starts, in metres.</summary>
    public double From { get; }

    /// <summary>How many layers the map has.</summary>
    public int Count { get; }

    /// <summary>A layer's bytes, a row of <see cref="Size"/> for each centimetre up the valley.</summary>
    public byte[] Layer(int layer) => _layers[layer];

    /// <summary>Every print and lane smoothed away, as for a new climb before its trench is trodden
    /// again (<see cref="Footfalls.Tread"/>): each pressed layer to be drawn again.</summary>
    public void Clear()
    {
        for (var layer = 0; layer < Count; layer++)
        {
            if (Array.Exists(_layers[layer], texel => texel != 0))
            {
                Array.Clear(_layers[layer]);
                _changed[layer] = true;
            }
        }
    }

    /// <summary>The layers pressed since the last call, and none after it.</summary>
    public IReadOnlyList<int> TakeChanged()
    {
        var changed = new List<int>();
        for (var layer = 0; layer < Count; layer++)
        {
            if (_changed[layer])
            {
                changed.Add(layer);
                _changed[layer] = false;
            }
        }
        return changed;
    }

    /// <summary>How deep the snow is pressed at a point of the map, in metres, between the four
    /// nearest texels; 0 off the map.</summary>
    public double DepthAt(double u, double v)
    {
        var column = (u + Reach) / Texel - 0.5;
        var row = (v - From) / Texel - 0.5;
        var c0 = (int)Math.Floor(column);
        var r0 = (int)Math.Floor(row);
        var (fc, fr) = (column - c0, row - r0);
        var top = Lerp(ByteAt(c0, r0), ByteAt(c0 + 1, r0), fc);
        var bottom = Lerp(ByteAt(c0, r0 + 1), ByteAt(c0 + 1, r0 + 1), fc);
        return Lerp(top, bottom, fr) / 255.0 * Deepest;
    }

    /// <summary>How deep the snow is pressed at a point of the world.</summary>
    public double DepthAtWorld(double x, double z)
    {
        var (u, v) = Trail.ToMap(x, z);
        return DepthAt(u, v);
    }

    /// <summary>
    /// Presses a boot's print into the snow: its middle at (<paramref name="x"/>,
    /// <paramref name="z"/>) in the world, its toe pointing <paramref name="heading"/> (a yaw: 0 up
    /// the valley, towards −z, growing to the left), sinking <paramref name="depth"/> metres into the
    /// snow it came down on, fresh or <paramref name="slumped"/>. False if it's off the map.
    /// </summary>
    public bool Press(double x, double z, double heading, bool left, double depth, double slumped)
    {
        var (toeX, toeZ) = (-Math.Sin(heading), -Math.Cos(heading));
        var (rightX, rightZ) = (Math.Cos(heading), -Math.Sin(heading));
        // The snow the boot came down on: as deep as it's already pressed under the sole, on the
        // whole.
        var under = 0.0;
        foreach (var (across, along) in Sole)
        {
            var side = left ? -across : across;
            under += DepthAtWorld(x + rightX * side + toeX * along, z + rightZ * side + toeZ * along);
        }
        under /= Sole.Length;

        // The print's box on the map: its four corners, and the texels between them.
        var (uMin, uMax, vMin, vMax) = (double.MaxValue, double.MinValue, double.MaxValue, double.MinValue);
        foreach (var (across, along) in Corners)
        {
            var (u, v) = Trail.ToMap(x + rightX * across + toeX * along, z + rightZ * across + toeZ * along);
            (uMin, uMax, vMin, vMax) = (Math.Min(uMin, u), Math.Max(uMax, u), Math.Min(vMin, v), Math.Max(vMax, v));
        }
        var c0 = Math.Max(0, (int)Math.Floor((uMin + Reach) / Texel));
        var c1 = Math.Min(Size - 1, (int)Math.Ceiling((uMax + Reach) / Texel));
        var r0 = Math.Max(0, (int)Math.Floor((vMin - From) / Texel));
        var r1 = Math.Min(Count * Size - 1, (int)Math.Ceiling((vMax - From) / Texel));
        if (c0 > c1 || r0 > r1)
        {
            return false;
        }
        for (var row = r0; row <= r1; row++)
        {
            var v = From + (row + 0.5) * Texel;
            var aside = Trail.Aside(v);
            var layer = row / Size;
            var bytes = _layers[layer];
            var offset = (row % Size) * Size;
            var touched = false;
            for (var column = c0; column <= c1; column++)
            {
                var u = (column + 0.5) * Texel - Reach;
                var (dx, dz) = (u + aside - x, -v - z);
                var across = dx * rightX + dz * rightZ;
                var along = dx * toeX + dz * toeZ;
                if (Math.Abs(across) > BootPrint.HalfAcross || Math.Abs(along) > BootPrint.HalfAlong)
                {
                    continue;
                }
                var (pressed, inside) = BootPrint.Pressed(left ? -across : across, along, depth, slumped);
                if (inside <= 0)
                {
                    continue;
                }
                // Inside the outline the boot pressed down from the snow it stood on; at the
                // outline its print meets the snow round it.
                var deep = under * inside + pressed;
                var value = (byte)Math.Clamp(Math.Round(deep / Deepest * 255), 0, 255);
                if (value > bytes[offset + column])
                {
                    bytes[offset + column] = value;
                    touched = true;
                }
            }
            _changed[layer] |= touched;
        }
        return true;
    }

    /// <summary>
    /// Presses a lane down the trail, as hundreds of boots pack it: <paramref name="depth"/> metres
    /// deep down its middle, shallower out to <paramref name="width"/> metres across, from
    /// <paramref name="from"/> to <paramref name="to"/> metres up the valley; its middle
    /// <paramref name="middle"/>(v) metres to the right of the trail's centre.
    /// </summary>
    public void Lane(double from, double to, double width, Func<double, double> depth, Func<double, double> middle)
    {
        var r0 = Math.Max(0, (int)Math.Floor((from - From) / Texel));
        var r1 = Math.Min(Count * Size - 1, (int)Math.Ceiling((to - From) / Texel));
        var sigma = width / 4;
        for (var row = r0; row <= r1; row++)
        {
            var v = From + (row + 0.5) * Texel;
            var (deepest, centre) = (depth(v), middle(v));
            var layer = row / Size;
            var bytes = _layers[layer];
            var offset = (row % Size) * Size;
            for (var column = 0; column < Size; column++)
            {
                var off = ((column + 0.5) * Texel - Reach - centre) / sigma;
                if (Math.Abs(off) > 3)
                {
                    continue;
                }
                var value = (byte)Math.Clamp(Math.Round(deepest * Math.Exp(-0.5 * off * off) / Deepest * 255), 0, 255);
                if (value > bytes[offset + column])
                {
                    bytes[offset + column] = value;
                    _changed[layer] = true;
                }
            }
        }
    }

    /// <summary>Points under a boot's sole, across and along it, where it rests on the snow.</summary>
    private static readonly (double Across, double Along)[] Sole =
        [(0, 0), (0, 0.1), (0, -0.1), (0.035, 0.06), (-0.035, 0.06), (0.03, -0.08), (-0.03, -0.08)];

    private static readonly (double Across, double Along)[] Corners =
    [
        (-BootPrint.HalfAcross, -BootPrint.HalfAlong), (BootPrint.HalfAcross, -BootPrint.HalfAlong),
        (-BootPrint.HalfAcross, BootPrint.HalfAlong), (BootPrint.HalfAcross, BootPrint.HalfAlong),
    ];

    private double ByteAt(int column, int row)
    {
        if (column < 0 || column >= Size || row < 0 || row >= Count * Size)
        {
            return 0;
        }
        return _layers[row / Size][(row % Size) * Size + column];
    }

    private static double Lerp(double a, double b, double share) => a + (b - a) * share;
}
