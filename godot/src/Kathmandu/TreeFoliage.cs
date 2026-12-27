using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>One mipmapped, branching shoot per species. The stem starts at
/// (.5, 0) so every cutout can grow directly from a geometric twig.</summary>
internal sealed class TreeFoliage(TreeSpecies kind)
{
    private const int Side = 512;
    private readonly byte[] _rgba = new byte[Side * Side * 4];
    private readonly Random _rng = new(824 + (int)kind);
    private float Rand(float a, float b) => float.Lerp(a, b, _rng.NextSingle());

    internal static ImageTexture Spray(TreeSpecies species)
    {
        var sprig = new TreeFoliage(species);
        sprig.Grow();
        using var image = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, sprig._rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private void Grow()
    {
        var wood = new Color("725237");
        var green = new Color(kind switch
        {
            TreeSpecies.Schima => "587839", TreeSpecies.Pipal => "779137",
            TreeSpecies.Alder => "7b974a", TreeSpecies.Chir => "627c35",
            TreeSpecies.Rhododendron => "406442", _ => "667b36"
        });
        var p = new Vector2(256, 0);
        for (int j = 0; j < 17; j++)
        {
            var start = new Vector2(256 + 15 * Sin(.41f * j), 35 + j * 22);
            Stroke(p, start, 5 - j * .21f, wood);
            p = start;
            int hand = j % 2 == 0 ? 1 : -1;
            var twig = new Vector2(hand * (47 + 122 * Sin(.18f * j + .24f)) * Rand(.78f,1.05f), Rand(43,88));
            var joint = start;
            for (int k = 1; k <= 9; k++)
            {
                float t = k / 9f;
                var bud = start + twig * t + new Vector2(0, -14 * Sin(t * PI));
                Stroke(joint, bud, 2.75f - 1.65f * t, wood);
                joint = bud;
                var dir = twig.Normalized().Rotated((k % 2 == 0 ? hand : -hand) * Rand(.46f,1.41f));
                var ink = green.Lerp(new Color("bac15a"), Rand(0,.19f)) * Rand(.64f,1.12f);
                if (kind == TreeSpecies.Chir)
                {
                    if (k < 5) continue;
                    // Long flexible needles in groups of three, tufted at the shoot ends.
                    for (int bundle = 0; bundle < 8; bundle++)
                    {
                        var axis = dir.Rotated(Rand(-1.25f,1.25f));
                        for (int n = -1; n <= 1; n++)
                        {
                            var ray = axis.Rotated(n * .14f) * Rand(42,81);
                            var elbow = bud + ray * .52f;
                            Stroke(bud, elbow, 1.65f, ink);
                            Stroke(elbow, bud + ray - new Vector2(0,15), .97f, ink * 1.16f);
                        }
                    }
                    continue;
                }
                if (kind == TreeSpecies.Rhododendron && k < 5) continue;
                var petiole = bud + dir * (kind == TreeSpecies.Pipal ? 10 : 4);
                Stroke(bud, petiole, 1.3f, ink);
                Leaf(petiole, dir, Rand(42,68), ink);
                if (kind == TreeSpecies.Rhododendron)
                    Leaf(bud, dir.Rotated(-.82f), Rand(54,78), ink * .88f);
            }
        }
    }

    // March across the blade in half-pixel slices. The fold, midrib, lateral
    // veins and teeth follow its local axis, even on oblique hanging leaves.
    private void Leaf(Vector2 start, Vector2 along, float length, Color tone)
    {
        var side = along.Orthogonal();
        float bend = Rand(-6,6);
        for (float y = 0; y < length; y += .63f)
        {
            float t = y / length, arc = Sin(t * PI);
            float width = length * (kind switch
            {
                TreeSpecies.Pipal => t < .72f ? .30f * Sqrt(Max(0,Sin(PI * Pow(t / .72f,.69f)))) : .023f * (1 - t) / .28f,
                TreeSpecies.Alder => .31f * Pow(arc,.68f) * (1.21f - .46f * t),
                TreeSpecies.Rhododendron => .16f * Pow(arc,.72f) * (.66f + .72f * t),
                TreeSpecies.Oak => .24f * Pow(arc,.59f) * (.81f + .38f * t),
                _ => .195f * Pow(arc,.87f)
            });
            if (kind is TreeSpecies.Alder or TreeSpecies.Oak) width += .84f * Sin(t * 59);
            var mid = start + along * y + side * (arc * bend);
            for (float x = -width; x <= width; x += .73f)
            {
                float vein = Abs(x) < .77f ? .38f : Cos((y - Abs(x) * .57f) * .95f) > .86f ? .11f : 0;
                float value = .73f + .31f * t + (x > 0 ? .15f : 0) + vein;
                var pt = mid + side * x;
                if (kind == TreeSpecies.Pipal && t < .22f)
                    pt -= along * (.11f * length * (1 - t / .22f) * Min(1,Abs(x) / 6));
                Pixel(pt, tone * value);
            }
        }
    }

    private void Stroke(Vector2 a, Vector2 b, float radius, Color ink)
    {
        var dir = a.DirectionTo(b);
        var across = dir.Orthogonal();
        float length = a.DistanceTo(b);
        for (float y = 0; y <= length; y += .7f)
            for (float x = -radius; x <= radius; x += .72f)
                Pixel(a + dir * y + across * x, x < 0 ? ink : ink * .83f);
    }

    private void Pixel(Vector2 p, Color c)
    {
        int x = (int)p.X, y = (int)p.Y;
        if (x < 2 || x >= Side - 2 || y < 0 || y >= Side - 2) return;
        int k = (y * Side + x) * 4;
        _rgba[k] = (byte)c.R8;
        _rgba[k + 1] = (byte)c.G8;
        _rgba[k + 2] = (byte)c.B8;
        _rgba[k + 3] = 255;
    }
}
