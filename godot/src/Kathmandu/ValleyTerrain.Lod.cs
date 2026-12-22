using Godot;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyTerrain
{
    // Coarsen only a 2x2 patch whose five omitted samples are close to its
    // two diagonal planes. A stitched triangle can keep one or two off-plane
    // midpoints, so the projected-error budget is twice the vertex tolerance.
    private static int[] ReduceTile(int n, Vector3[] points, Color[] masks, Vector2[] uv, float tolerance)
    {
        bool Flat(int start, int end) =>
            Abs(points[(start + end) / 2].Y - .5f * (points[start].Y + points[end].Y)) <= tolerance;
        var reduced = new bool[points.Length];
        for (int j = 0; j < n - 2; j += 2)
            for (int i = 0; i < n - 2; i += 2)
            {
                int a = j * n + i, b = a + 2, c = b + 2 * n, d = c - 2;
                if (!Flat(a, b) || !Flat(b, c) || !Flat(c, d) || !Flat(d, a) || !Flat(a, c)) continue;
                // Keep water intersections and all rice bund contacts exact.
                bool dry = true;
                for (int k = a; k <= d; k += n)
                    for (int p = k; p <= k + 2; p++)
                        if (uv[p].X < 32 || masks[p].G > .1f) dry = false;
                reduced[a] = dry;
            }

        var indices = new List<int>(6 * (n - 1) * (n - 1));
        void Face(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }
        // Keep every boundary vertex next to a full patch or an adjacent
        // tile. No skirts, cracks or dependence on a neighbour's LOD choice.
        void Half(int a, int b, int c, bool keepAB, bool keepBC)
        {
            int u = (a + b) / 2, v = (b + c) / 2;
            if (keepAB && keepBC)
            {
                Face(a, u, v);
                Face(u, b, v);
                Face(a, v, c);
            }
            else if (keepAB) { Face(a, u, c); Face(u, b, c); }
            else if (keepBC) { Face(a, b, v); Face(a, v, c); }
            else Face(a, b, c);
        }
        for (int j = 0; j < n - 2; j += 2)
            for (int i = 0; i < n - 2; i += 2)
            {
                int a = j * n + i, b = a + 2, c = b + 2 * n, d = c - 2;
                if (reduced[a])
                {
                    Half(a, b, c, j == 0 || !reduced[a - 2 * n], !reduced[b]);
                    Half(c, d, a, !reduced[d], i == 0 || !reduced[a - 2]);
                    continue;
                }
                for (int k = a; k <= a + n; k += n)
                    for (int p = k; p <= k + 1; p++)
                    {
                        Face(p, p + 1, p + n + 1);
                        Face(p, p + n + 1, p + n);
                    }
            }
        return indices.ToArray();
    }
}
