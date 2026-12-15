using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// The stars sorted into cells of the sky for the sky shader (#525): each pixel of the sky
/// finds its cell and draws the stars listed there, the only ones near enough to light it. The sky
/// is a cube's six faces, each cut into <see cref="Side"/> × <see cref="Side"/> cells equal in angle;
/// a star is listed in every cell that comes within <see cref="Margin"/> of it, so a pixel sees the
/// whole of its glow from its own cell. The shader works the cell out as <see cref="Cell"/> does.
///
/// <see cref="Cells"/> is a texture <see cref="Width"/> × <see cref="Side"/> of two floats a texel:
/// where its list starts and how many it holds. <see cref="List"/> is a texture
/// <see cref="ListWidth"/> wide of four floats a texel, two texels a star listed: its way in ICRS
/// and V magnitude, then its colour as the eye sees it (<see cref="StarLight.AsSeen"/>).
/// </summary>
public sealed class StarCells
{
    /// <summary>Cells along a face's edge: about two degrees each.</summary>
    public const int Side = 48;

    /// <summary>Texels in a row of the list.</summary>
    public const int ListWidth = 1024;

    /// <summary>How far from a star its glow is drawn, in radians: four pixels of a 1080p view 75
    /// degrees high, with room for the glow of the brightest, and for smaller screens.</summary>
    public const double Margin = 0.6 * Math.PI / 180;

    /// <summary>The most stars a cell lists, the brightest: the shader reads no more.</summary>
    public const int Most = 64;

    private StarCells(float[] cells, float[] list, int listHeight, int entries, int fullest)
    {
        Cells = cells;
        List = list;
        ListHeight = listHeight;
        Entries = entries;
        Fullest = fullest;
    }

    public static int Width => Side * 6;

    public float[] Cells { get; }

    public float[] List { get; }

    public int ListHeight { get; }

    /// <summary>How many stars the cells list in all, a star once for each cell it's in.</summary>
    public int Entries { get; }

    /// <summary>The most any cell lists.</summary>
    public int Fullest { get; }

    /// <summary>The texel of the cell a way in ICRS falls in.</summary>
    public static (int X, int Y) Cell(V3 way)
    {
        var (ax, ay, az) = (Math.Abs(way.X), Math.Abs(way.Y), Math.Abs(way.Z));
        int face;
        double s, t;
        if (ax >= ay && ax >= az)
        {
            (face, s, t) = (way.X > 0 ? 0 : 1, way.Y / ax, way.Z / ax);
        }
        else if (ay >= az)
        {
            (face, s, t) = (way.Y > 0 ? 2 : 3, way.X / ay, way.Z / ay);
        }
        else
        {
            (face, s, t) = (way.Z > 0 ? 4 : 5, way.X / az, way.Y / az);
        }
        return (face * Side + Along(s), Along(t));
    }

    private static int Along(double tangent) => Math.Clamp((int)Math.Floor((Math.Atan(tangent) * 4 / Math.PI + 1) / 2 * Side), 0, Side - 1);

    /// <summary>The stars sorted into cells, brightest first in each.</summary>
    public static StarCells Of(IReadOnlyList<Star> stars)
    {
        var lists = new List<int>[Width * Side];
        var near = new HashSet<int>();
        for (var index = 0; index < stars.Count; index++)
        {
            var way = stars[index].Way;
            var across = (Math.Abs(way.Z) < 0.9 ? new V3(0, 0, 1) : new V3(1, 0, 0)).Cross(way).Normalized();
            var other = way.Cross(across);
            near.Clear();
            Add(near, way);
            foreach (var (ring, count) in new[] { (Margin / 2, 8), (Margin, 24) })
            {
                var (sin, cos) = Math.SinCos(ring);
                for (var k = 0; k < count; k++)
                {
                    var (s, c) = Math.SinCos(2 * Math.PI * k / count);
                    Add(near, way * cos + (across * c + other * s) * sin);
                }
            }
            foreach (var cell in near)
            {
                (lists[cell] ??= []).Add(index);
            }
        }

        var entries = 0;
        var fullest = 0;
        foreach (var list in lists)
        {
            var count = Math.Min(list?.Count ?? 0, Most);
            entries += count;
            fullest = Math.Max(fullest, list?.Count ?? 0);
        }
        var listHeight = Math.Max(1, (entries * 2 + ListWidth - 1) / ListWidth);
        var cells = new float[Width * Side * 2];
        var texels = new float[ListWidth * listHeight * 4];
        var colours = new Dictionary<(double, double), V3>();
        var at = 0;
        for (var cell = 0; cell < lists.Length; cell++)
        {
            var list = lists[cell];
            var count = Math.Min(list?.Count ?? 0, Most);
            cells[cell * 2] = at;
            cells[cell * 2 + 1] = count;
            for (var k = 0; k < count; k++)
            {
                var star = stars[list![k]];
                var key = (Math.Round(star.Colour, 2), Math.Round(star.Magnitude, 1));
                if (!colours.TryGetValue(key, out var colour))
                {
                    colours[key] = colour = StarLight.AsSeen(StarLight.Colour(key.Item1), key.Item2);
                }
                var texel = (at + k) * 2 * 4;
                texels[texel] = (float)star.Way.X;
                texels[texel + 1] = (float)star.Way.Y;
                texels[texel + 2] = (float)star.Way.Z;
                texels[texel + 3] = (float)star.Magnitude;
                texels[texel + 4] = (float)colour.X;
                texels[texel + 5] = (float)colour.Y;
                texels[texel + 6] = (float)colour.Z;
            }
            at += count;
        }
        return new StarCells(cells, texels, listHeight, entries, fullest);
    }

    private static void Add(HashSet<int> near, V3 way)
    {
        var (x, y) = Cell(way.Normalized());
        near.Add(y * Width + x);
    }
}
