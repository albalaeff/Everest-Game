using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Everest.Core.Peaks;

/// <summary>A point of the glacier's line (<see cref="Survey"/>): where it is on the map, east and
/// north, in metres; the ice's height there; which way the line runs up the glacier, as a unit step
/// east and north; how far the ice reaches to its left and right going up; and how high the ground
/// stands at those edges, the walls' feet.</summary>
public readonly record struct GlacierPoint(
    double East,
    double North,
    double Height,
    double UpEast,
    double UpNorth,
    double Left,
    double Right,
    double LeftHeight,
    double RightHeight)
{
    /// <summary>How far the ice reaches to one side: the right with <paramref name="side"/> over 0.</summary>
    public double Reach(double side) => side > 0 ? Right : Left;

    /// <summary>How high the ground stands at one side's edge.</summary>
    public double EdgeHeight(double side) => side > 0 ? RightHeight : LeftHeight;
}

/// <summary>
/// The real mountains round the Khumbu Icefall (#319), from Copernicus DEM GLO-30 as
/// godot/tools/cut_terrain.py cuts them into godot/terrain/: the heights on a local map in metres,
/// east and north of Base Camp, in a near grid every 25 m and a far one every 120 m round it; and the
/// Khumbu Glacier's line, every 50 m from below Base Camp up the Icefall and the Western Cwm, with the
/// places on it the game's route is fitted to.
/// </summary>
public sealed class Survey
{
    private readonly Grid[] _grids;
    private readonly GlacierPoint[] _line;

    private Survey(Grid[] grids, GlacierPoint[] line, double step, IReadOnlyDictionary<string, double> places)
    {
        _grids = grids;
        _line = line;
        Step = step;
        Places = places;
    }

    /// <summary>How far apart the line's points are, in metres along it.</summary>
    public double Step { get; }

    /// <summary>How long the line is, in metres.</summary>
    public double Length => Step * (_line.Length - 1);

    /// <summary>The places on the line by name ("base-camp", "icefall-foot", "lip", "camp-1"): how
    /// far along it each is, in metres from its lowest point.</summary>
    public IReadOnlyDictionary<string, double> Places { get; }

    /// <summary>The survey from its two files: the description (survey.json) and the heights
    /// (survey.bin, zlib-compressed).</summary>
    public static Survey Read(string json, byte[] heights)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var lowest = root.GetProperty("heights").GetProperty("lowest").GetDouble();
        var unit = root.GetProperty("heights").GetProperty("step").GetDouble();
        using var input = new ZLibStream(new MemoryStream(heights), CompressionMode.Decompress);
        using var all = new MemoryStream();
        input.CopyTo(all);
        var bytes = all.ToArray();
        var grids = new List<Grid>();
        var offset = 0;
        foreach (var entry in root.GetProperty("grids").EnumerateArray())
        {
            var columns = entry.GetProperty("columns").GetInt32();
            var rows = entry.GetProperty("rows").GetInt32();
            var values = new float[columns * rows];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = (float)(lowest + unit * (bytes[offset + 2 * i] | (bytes[offset + 2 * i + 1] << 8)));
            }
            offset += 2 * values.Length;
            grids.Add(new Grid(
                entry.GetProperty("west").GetDouble(),
                entry.GetProperty("south").GetDouble(),
                entry.GetProperty("step").GetDouble(),
                columns,
                rows,
                values));
        }
        if (offset != bytes.Length)
        {
            throw new InvalidDataException($"The survey's heights hold {bytes.Length} bytes, its grids {offset}");
        }
        var glacier = root.GetProperty("glacier");
        double[] Numbers(string name) => [.. glacier.GetProperty(name).EnumerateArray().Select(value => value.GetDouble())];
        var (east, north, height, heading) = (Numbers("east"), Numbers("north"), Numbers("height"), Numbers("heading"));
        var (left, right, leftHeight, rightHeight) = (Numbers("left"), Numbers("right"), Numbers("leftHeight"), Numbers("rightHeight"));
        var line = new GlacierPoint[east.Length];
        for (var i = 0; i < line.Length; i++)
        {
            var turn = heading[i] * Math.PI / 180;
            line[i] = new GlacierPoint(east[i], north[i], height[i], Math.Sin(turn), Math.Cos(turn), left[i], right[i], leftHeight[i], rightHeight[i]);
        }
        var places = glacier.GetProperty("places").EnumerateObject().ToDictionary(place => place.Name, place => place.Value.GetDouble());
        return new Survey([.. grids], line, glacier.GetProperty("step").GetDouble(), places);
    }

    /// <summary>The ground's height at a point of the map, in metres over the sea: from the near grid
    /// where it reaches, eased into the far one over its last kilometre, and the far grid's edge
    /// beyond it.</summary>
    public double Height(double east, double north)
    {
        var near = _grids[0];
        var far = _grids[^1];
        var inside = near.Inside(east, north);
        if (inside <= 0 || _grids.Length == 1)
        {
            return far.At(east, north);
        }
        var share = Math.Clamp(inside / 1000, 0, 1);
        return share >= 1 ? near.At(east, north) : far.At(east, north) + (near.At(east, north) - far.At(east, north)) * share * share * (3 - 2 * share);
    }

    /// <summary>How far inside the map a point is, in metres: under 0 off it, where its heights are
    /// only its edge's held.</summary>
    public double Inside(double east, double north) => _grids[^1].Inside(east, north);

    /// <summary>The glacier's line <paramref name="along"/> metres up it from its lowest point,
    /// between its two nearest points, and held at its ends.</summary>
    public GlacierPoint Line(double along)
    {
        var at = Math.Clamp(along / Step, 0, _line.Length - 1);
        var low = Math.Min((int)at, _line.Length - 2);
        var share = at - low;
        var (a, b) = (_line[low], _line[low + 1]);
        double Mix(double p, double q) => p + (q - p) * share;
        var upEast = Mix(a.UpEast, b.UpEast);
        var upNorth = Mix(a.UpNorth, b.UpNorth);
        var length = Math.Sqrt(upEast * upEast + upNorth * upNorth);
        return new GlacierPoint(
            Mix(a.East, b.East),
            Mix(a.North, b.North),
            Mix(a.Height, b.Height),
            upEast / length,
            upNorth / length,
            Mix(a.Left, b.Left),
            Mix(a.Right, b.Right),
            Mix(a.LeftHeight, b.LeftHeight),
            Mix(a.RightHeight, b.RightHeight));
    }

    /// <summary>One grid of heights: its south-west corner on the map, the step between its points
    /// and its size, row by row from the south.</summary>
    private sealed record Grid(double West, double South, double Step, int Columns, int Rows, float[] Values)
    {
        /// <summary>How far inside the grid's edge a point is, in metres: under 0 outside it.</summary>
        public double Inside(double east, double north)
        {
            var (eastEnd, northEnd) = (West + Step * (Columns - 1), South + Step * (Rows - 1));
            return Math.Min(Math.Min(east - West, eastEnd - east), Math.Min(north - South, northEnd - north));
        }

        /// <summary>The height at a point, between the grid's four nearest; its edge's outside it.</summary>
        public double At(double east, double north)
        {
            var column = Math.Clamp((east - West) / Step, 0, Columns - 1.000001);
            var row = Math.Clamp((north - South) / Step, 0, Rows - 1.000001);
            var (c, r) = ((int)column, (int)row);
            var (fc, fr) = (column - c, row - r);
            var index = r * Columns + c;
            var low = Values[index] + (Values[index + 1] - Values[index]) * fc;
            var high = Values[index + Columns] + (Values[index + Columns + 1] - Values[index + Columns]) * fc;
            return low + (high - low) * fr;
        }
    }
}
