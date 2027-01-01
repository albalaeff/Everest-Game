using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Half the city's width and depth, and the metres to a texel. The shader has the same numbers.
    private const int LaneHalfWidth = 768, LaneHalfDepth = 736, LaneTexel = 2;

    /// <summary>The city paves whatever is left between its houses: brick on edge in the old towns, stone flags round
    /// the bazaars, cement slabs in the newer quarters. Villa gardens and the fields at the edge stay soft.</summary>
    private Texture2D Lanes()
    {
        const int width = 2 * LaneHalfWidth / LaneTexel, depth = 2 * LaneHalfDepth / LaneTexel;
        var paint = new byte[width * depth * 2];
        foreach (var lot in _lots.All)
        {
            var (paved, kind) = CityArchitecture.At(lot.X, lot.Z) switch
            {
                District.Patan or District.Bhaktapur or District.Basantapur => (1f, 1f),
                District.Asan or District.Indra or District.Thamel or District.Boudha or District.Pashupati => (1f, .5f),
                District.Baluwatar => (.45f, 0f),
                District.Lazimpat or District.Swayambhu => (.8f, 0f),
                _ => (.95f, 0f)
            };
            const float reach = 6;
            float r = lot.HalfWidth + lot.HalfDepth + reach;
            int x0 = Math.Max(0, (int)((lot.X - r + LaneHalfWidth) / LaneTexel)), x1 = Math.Min(width - 1, (int)((lot.X + r + LaneHalfWidth) / LaneTexel));
            int z0 = Math.Max(0, (int)((lot.Z - r + LaneHalfDepth) / LaneTexel)), z1 = Math.Min(depth - 1, (int)((lot.Z + r + LaneHalfDepth) / LaneTexel));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float away = Lots.Outside(lot, (x + .5f) * LaneTexel - LaneHalfWidth, (z + .5f) * LaneTexel - LaneHalfDepth);
                    byte laid = (byte)(255 * paved * Mathf.SmoothStep(reach, 1.5f, away));
                    int i = (z * width + x) * 2;
                    if (laid <= paint[i]) continue;
                    (paint[i], paint[i + 1]) = (laid, (byte)(255 * kind));
                }
        }
        // Squares are paved up to the doors of the houses round them.
        foreach (var (middle, radius, kind) in new[] { (Stupa, BoudhaPlan.Paved + 1, .5f), (Krishna, 37f, 1f), (Durbar, 52f, 1f) })
            for (float x = -radius; x <= radius; x += LaneTexel)
                for (float z = -radius; z <= radius; z += LaneTexel)
                {
                    if (x * x + z * z > radius * radius) continue;
                    int i = ((int)((middle.Z + z + LaneHalfDepth) / LaneTexel) * width + (int)((middle.X + x + LaneHalfWidth) / LaneTexel)) * 2;
                    (paint[i], paint[i + 1]) = (255, (byte)(255 * kind));
                }
        // Patchy pale cement between shopfronts. The ends retain the kora
        // paving and the stone apron under the metal leaves.
        for (int z = -652; z <= -492; z += LaneTexel)
            for (int x = 448; x <= 628; x += LaneTexel)
                if (Shechen.Site.OnWay(P(x + 1, z + 1), z > -602 ? 6.5f : 2.3f))
                {
                    int i = ((z + LaneHalfDepth) / LaneTexel * width + (x + LaneHalfWidth) / LaneTexel) * 2;
                    (paint[i], paint[i + 1]) = (255, (byte)(z is > -628 and < -498 ? 0 : 128));
                }
        return ImageTexture.CreateFromImage(Image.CreateFromData(width, depth, false, Image.Format.Rg8, paint));
    }
}
