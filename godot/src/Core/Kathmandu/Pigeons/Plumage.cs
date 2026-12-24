using System;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>A repeating picture of small body feathers laid like tiles, made when the city loads:
/// which way each point faces (red, green), how light its feather is (blue) and how open (alpha).</summary>
public static class Plumage
{
    public const int Size = 512, Across = 14;

    public static byte[] Paint()
    {
        var height = new float[Size * Size];
        var tone = new float[Size * Size];
        const float cell = Size / (float)Across;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // The topmost feather here is the one whose tip lies furthest forward.
                float px = x / cell, py = y / cell, best = -9, mark = .5f;
                int row = (int)Floor(py);
                for (int r = row + 1; r >= row - 2; r--)
                {
                    int column = (int)Floor(px - .5f * (r & 1));
                    float found = -9;
                    for (int c = column - 1; c <= column + 1; c++)
                    {
                        float a = Chance(c, r, 1), b = Chance(c, r, 2), d = Chance(c, r, 3);
                        // Along from the root (0) to the tip (1), and across. Tips point down the picture's rows.
                        float u = px - (c + .5f + .5f * (r & 1)) - .16f * (a - .5f), v = (r + 1.05f - py + .2f * (b - .5f)) / 2.1f;
                        if (v is < 0 or > 1) continue;
                        // Barbs sweep from the quill to the edge and fray it.
                        float strand = (v * 2.1f - Abs(u) * .8f) * 34 + 9 * d, fray = .5f + .5f * Sin(strand) * Sin(strand * .37f + 5 * a);
                        float vane = .7f * Sqrt(Max(0, 1 - Pow(Max(0, (v + .11f * fray - .3f) / .78f), 1.9f)));
                        if (Abs(u) > vane) continue;
                        float edge = Ease.Step(0, .3f, vane - Abs(u));
                        float barb = .03f * Sin(strand) * Ease.Step(0, .12f, Abs(u));
                        float h = .4f * v * edge - .4f * u * u + barb + .05f * d;
                        if (h <= found) continue;
                        (found, tone[y * Size + x]) = (h, mark = .5f + .5f * (d - .5f) + .12f * (Chance(c, r, 4) - .5f) + barb * 2.5f);
                    }
                    // A row nearer the head covers the one behind it.
                    if (found > -9) { best = found; break; }
                }
                height[y * Size + x] = Max(best, 0);
                tone[y * Size + x] = mark;
            }
        var bytes = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float H(int dx, int dy) => height[(y + dy + Size) % Size * Size + (x + dx + Size) % Size];
                float dx = (H(1, 0) - H(-1, 0)) * 4, dy = (H(0, 1) - H(0, -1)) * 4, around = 0;
                for (int k = 0; k < 8; k++) around += H((int)Round(5 * Cos(k * PI / 4)), (int)Round(5 * Sin(k * PI / 4)));
                int i = (y * Size + x) * 4;
                float n = 1 / Sqrt(1 + dx * dx + dy * dy);
                bytes[i] = Byte(.5f - .5f * dx * n);
                bytes[i + 1] = Byte(.5f - .5f * dy * n);
                bytes[i + 2] = Byte(tone[y * Size + x]);
                bytes[i + 3] = Byte(1 - Math.Clamp((around / 8 - H(0, 0)) * 3.2f, 0, .6f));
            }
        return bytes;
    }

    private static byte Byte(float x) => (byte)Math.Clamp(x * 255 + .5f, 0, 255);

    private static float Chance(int c, int r, int salt)
    {
        uint h = (uint)((c + Across * 4) % Across * 73856093) ^ (uint)((r + Across * 4) % Across * 19349663) ^ (uint)(salt * 83492791);
        h = (h ^ (h >> 13)) * 1274126177;
        return (h ^ (h >> 16)) % 4096 / 4095f;
    }
}
