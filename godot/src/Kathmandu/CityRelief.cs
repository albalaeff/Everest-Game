using Godot;
using System;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>Transfer local terrace, ridge and river heights to the compressed street plan.
/// Each control is game X, Z and the lower quartile of a 49-cell COP30 neighbourhood
/// in metres (see KATHMANDU.md). The comments give the corresponding WGS84 sample centres.</summary>
internal sealed class CityRelief
{
    private static readonly (float X, float Z, float Metres)[] Controls =
    [
        (640, 150, 1329), // Airport 27.7004 85.3566
        (551, 150, 1308), // Gate 27.6998 85.3518
        (520, 42, 1300), // Bridge 27.7063 85.35
        (477, 30, 1304), // Bagmati 27.7096 85.3485
        (418, 12, 1320), // Gaushala 27.7079 85.3442
        (450, -253, 1332), // Chabahil 27.7173 85.3462
        (619, -400, 1331), // Boudha 27.7215 85.362
        (175, -44, 1298), // Maitidevi 27.7051 85.3338
        (0, -44, 1306), // Dillibazar 27.7074 85.3266
        (-315, -63, 1296), // Ratna 27.7072 85.3154
        (-294, -224, 1303), // Kanti 27.7134 85.3174
        (-469, -246, 1313), // Thamel 27.7158 85.31155
        (-469, -370, 1298), // North 27.719 85.3107
        (-472, -62, 1311), // Ason 27.7079 85.31205
        (-611, 58, 1300), // Durbar 27.7043 85.3072
        (-330, 73, 1300), // NewRoad 27.7028 85.313
        (270, 246, 1306), // Baneshwor 27.6883 85.3354
        (517, 359, 1309), // Koteshwor 27.678 85.3491
        (-173, 201, 1285), // Maitighar 27.6952 85.3202
        (-352, 250, 1288), // South 27.6939 85.3137
        (48, -283, 1307), // Naxal 27.716 85.329
        (-700, 80, 1289), // Bishnumati 27.703 85.2998
        (140, 70, 1293), // Dhobikhola 27.7 85.3303
        (-670, -250, 1292), // BishNorth 27.716 85.303
        (0, -450, 1311), // Baluwatar 27.7245 85.3314
        (510, -120, 1310), // Pashupati 27.7105 85.3489
        (96, 240, 1290), // Bijulibazar 27.6921 85.329
        (450, 227, 1292), // Tinkune 27.6861 85.349
        (-90, 208, 1292), // Babarmahal 27.6938 85.3257
        (200, -230, 1308), // MaitiN 27.715 85.335
        (614, -195, 1307), // BoudhaSouth 27.7153 85.361
        (483, 165, 1295), // Sinamangal 27.697 85.3474
        (486, 90, 1298), // Tilganga 27.704 85.3503
        (-596, 304, 1276), // Southwest 27.692 85.3035
        (-717, 323, 1284), // Kalimati 27.697 85.298
    ];

    internal const int Step = 8, East = 960, SouthEdge = 736;
    internal const int Nx = 2 * East / Step, Nz = 2 * SouthEdge / Step;
    private readonly float[,] _grid = new float[Nx + 1, Nz + 1];
    internal static readonly Vector3 Court = P(-499, -56);
    // Rounded mean at the bridge, Sinamangal and Bagmati, relative to arrivals.
    private const float Scale = .23f;
    internal const float River = (1300 - 1329) * Scale;

    // A soft distance weight avoids both pointed peaks at control sites and a
    // long-distance pull from the opposite bank. The outer wall meets the valley at zero.
    private static float Relief(Vector3 p)
    {
        float total = 0, weight = 0;
        foreach (var (x, z, metres) in Controls)
        {
            float d2 = (p - P(x, z)).LengthSquared();
            float w = Exp(-d2 / 24000) / (2400 + d2);
            total += w * (metres - 1329);
            weight += w;
        }
        float blend = Mathf.SmoothStep(0, 184, Min(East - Abs(p.X), SouthEdge - Abs(p.Z)));
        return Scale * blend * total / weight;
    }

    internal CityRelief()
    {
        // Keep level floors under buildings the player can enter and under continuous
        // masonry. Give each pad a grid cell of margin, then ease onto the natural slope.
        var pads = new (Vector3 At, float X, float Z)[]
        {
            (Park, 39, 46), (Stupa, 75, 72), (Durbar, 46, 43), (Court, 24, 23),
            (Thamel + P(-13, 15), 12, 12),
            (P(493, -674), 52, 58), // Shechen podium and entrance garden
            (Shops[0].Inside, 16, 16), (Shops[1].Inside, 16, 16), (Shops[2].Inside, 16, 16)
        };
        var levels = Array.ConvertAll(pads, pad => Relief(pad.At));
        var fixedPoint = new bool[Nx + 1, Nz + 1];
        for (int j = 0; j <= Nz; j++)
            for (int i = 0; i <= Nx; i++)
            {
                var p = P(i * Step - East, j * Step - SouthEdge);
                float y = Relief(p);
                for (int k = 0; k < pads.Length; k++)
                {
                    var (at, x, z) = pads[k];
                    float distance = Max(Abs(p.X - at.X) - x, Abs(p.Z - at.Z) - z);
                    if (distance > 42) continue;
                    y = float.Lerp(levels[k], y, Mathf.SmoothStep(0, 42, distance));
                    if (distance <= 0) { fixedPoint[i, j] = true; break; }
                }
                // The river and the terminal pads stand only 88 game metres apart. Blend
                // those two grades across the full approach, including the bridge.
                float bank = Max(Abs(p.X - 477) - 19, Abs(p.Z - 80) - 233);
                float apron = Max(Abs(p.X - 648) - 64, Abs(p.Z - 150) - 52);
                float toRiver = Max(0, bank), toHall = Max(0, apron);
                float nearest = Min(toRiver, toHall);
                float t = toHall / (toRiver + toHall);
                float bridge = River * float.Lerp(t, Mathf.SmoothStep(0, 1, t), .55f);
                y = float.Lerp(bridge, y, Mathf.SmoothStep(0, 105, nearest) * Mathf.SmoothStep(88, 160, toRiver + toHall));
                if (nearest == 0) fixedPoint[i, j] = true;
                _grid[i, j] = y;
            }

        // Round vertical curves where roads leave a pad. Preserve the level interiors.
        var next = new float[Nx + 1, Nz + 1];
        for (int pass = 0; pass < 16; pass++)
        {
            for (int j = 1; j < Nz; j++)
                for (int i = 1; i < Nx; i++)
                    next[i, j] = fixedPoint[i, j] ? _grid[i, j] : .5f * _grid[i, j] + .125f *
                        (_grid[i - 1, j] + _grid[i + 1, j] + _grid[i, j - 1] + _grid[i, j + 1]);
            (_grid, next) = (next, _grid);
        }
    }

    // The vacant strip behind the airport carries a gentle walk over the east wall.
    // The breakpoints fall on grid lines, including a flat crest across the masonry.
    internal static float Embankment(float x, float z) => 3.2f *
        Math.Clamp((48 - Abs(x - 760)) / 40, 0, 1) * Math.Clamp((40 - Abs(z - 152)) / 32, 0, 1);

    internal Vector3 Point(int i, int j)
    {
        int x = i * Step - East, z = j * Step - SouthEdge;
        return new(x, _grid[i, j] + Embankment(x, z), z);
    }
}
