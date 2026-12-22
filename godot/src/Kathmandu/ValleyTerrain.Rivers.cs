using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyTerrain
{
    // River axes are a sketch in game metres. The built-up intervals stay
    // covered. No channel cuts into an occupied parcel or a bridge approach.
    private readonly record struct Reach(Vector2 A, Vector2 Delta, float InverseLengthSquared,
        float Start, float Fall, float Width, float Shelf);
    private static readonly Dictionary<(int, int), List<Reach>> Channels = Basin();

    private static int Bin(float p) => (int)Floor(p / 128);

    private static Dictionary<(int, int), List<Reach>> Basin()
    {
        var channels = new Dictionary<(int, int), List<Reach>>();
        // Each (x,z,level) list runs downstream. Smooth the plan view, but
        // interpolate levels monotonically so the water never climbs a bend.
        void Add(float width, float shelf, params (float X, float Z, float Y)[] stations)
        {
            Vector2 Point(int i)
            {
                var s = stations[Math.Clamp(i, 0, stations.Length - 1)];
                return new(s.X, s.Z);
            }
            var a = Point(0);
            float start = stations[0].Y;
            for (int i = 1; i < stations.Length; i++)
                for (int n = 1; n <= 6; n++)
                {
                    float t = n / 6f;
                    var b = Point(i - 1).CubicInterpolate(Point(i), Point(i - 2), Point(i + 1), t);
                    float end = float.Lerp(stations[i - 1].Y, stations[i].Y, t);
                    var reach = new Reach(a, b - a, 1 / a.DistanceSquaredTo(b), start, start - end, width, shelf);
                    // Include the entire 202 m floodplain falloff and the widest bank.
                    for (int j = Bin(Min(a.Y, b.Y) - 232); j <= Bin(Max(a.Y, b.Y) + 232); j++)
                        for (int k = Bin(Min(a.X, b.X) - 232); k <= Bin(Max(a.X, b.X) + 232); k++)
                        {
                            if (!channels.TryGetValue((k, j), out var list)) channels[(k, j)] = list = [];
                            list.Add(reach);
                        }
                    a = b;
                    start = end;
                }
        }

        // North mouths follow the Bishnumati, Dhobi Khola and Bagmati controls
        // (west to east). Allow a broader shelf on the first and narrower
        // banks on the second. Their middle reaches pass under the city mesh.
        Add(12, .75f, (-822,-2210,114), (-723,-1902,77), (-799,-1705,48), (-714,-1554,29),
            (-747,-1426,19), (-694,-1290,10), (-672,-1072,4), (-731,-945,1.3f), (-670,-736,0));
        Add(9, .06f, (292,-2194,107), (195,-1872,65), (232,-1658,33), (162,-1471,18),
            (77,-1325,11), (135,-1131,5), (102,-934,1.5f), (140,-736,0));
        Add(17, .46f, (1171,-2280,78), (1006,-2054,57), (1098,-1893,44), (915,-1654,28),
            (707,-1360,13), (740,-1205,7), (661,-1064,3), (548,-940,1.2f), (477,-736,0));
        Add(10, .45f, (2067,-1714,81), (1536,-1528,39), (1290,-1558,24),
            (966,-1406,16), (707,-1360,13));

        // South of the urban blocks the Bagmati bends west around Patan.
        // Match both tributaries at the common level of their confluences.
        Add(18, .54f, (477,736,0), (411,846,-.3f), (323,888,-.48f), (117,908,-.8f),
            (44,944,-.97f), (-109,947,-1.2f), (-260,891,-1.4f), (-412,927,-1.6f),
            (-614,949,-2), (-687,1024,-2.2f), (-632,1207,-2.6f), (-712,1359,-3),
            (-660,1551,-3.6f), (-614,1743,-4.1f), (-383,2149,-5.4f), (-323,2320,-6));
        Add(9, .06f, (96,736,0), (88,787,-.24f), (119,853,-.58f), (117,908,-.8f));
        Add(12, .75f, (-700,736,0), (-675,826,-.82f), (-691,874,-1.32f), (-614,949,-2));
        Add(10, .48f, (-1896,756,68), (-1615,818,35), (-1361,938,16), (-1198,909,8),
            (-1038,951,4), (-913,1004,.6f), (-687,1024,-2.2f));
        return channels;
    }

    private static (float Bank, float Level, Vector2 Flow, float Shelf) River(float x, float z)
    {
        var p = new Vector2(x, z);
        float bank = 210, level = 0, shelf = 0;
        var flow = Vector2.Down;
        if (Channels.TryGetValue((Bin(x), Bin(z)), out var reaches))
        {
            // Keep a connected ribbon even across the 16 m grid's diagonal.
            float outer = Ease(1420, 1590, Max(Abs(x), Abs(z)));
            foreach (var r in reaches)
            {
                float t = Math.Clamp((p - r.A).Dot(r.Delta) * r.InverseLengthSquared, 0, 1);
                var radial = p - (r.A + r.Delta * t);
                float edge = radial.Length() - Max(r.Width, 15 * outer);
                if (edge >= bank) continue;
                bank = edge;
                level = r.Start - t * r.Fall;
                flow = r.Delta.Normalized();
                // One low shoulder and one eroding bank. Reverse the bias
                // gradually at successive bends rather than mirroring the banks.
                float side = Math.Clamp(flow.Cross(radial) / 10, -1, 1);
                shelf = r.Shelf * (.72f + .28f * side * Sin(.014f * (x + z)));
            }
        }
        return (bank, level, flow, shelf);
    }
}
