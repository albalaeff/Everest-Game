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
        return sprig.Texture();
    }

    // The close mesh puts one of these on each petiole. Use the same outlines
    // as the smaller leaves in the distance texture, with finer venation.
    internal static ImageTexture Blade(TreeSpecies species)
    {
        var blade = new TreeFoliage(species);
        var start = new Vector2(256, 0);
        if (species == TreeSpecies.Chir)
        {
            for (int bundle = 0; bundle < 19; bundle++)
            {
                float angle = blade.Rand(-.39f,.39f);
                float length = blade.Rand(280,481);
                for (int i = -1; i <= 1; i++)
                {
                    var dir = Vector2.Down.Rotated(angle + i * .084f) * length;
                    var prev = start;
                    float bend = blade.Rand(-58,58);
                    for (int j = 1; j <= 6; j++)
                    {
                        float t = j / 6f;
                        var p = start + dir * t + Vector2.Right * (bend * Sin(t * PI));
                        blade.Stroke(prev,p,2.9f - t * 1.6f, Colors.White * (.58f + .39f * t));
                        prev = p;
                    }
                }
            }
        }
        else
        {
            var basePoint = new Vector2(256, species == TreeSpecies.Pipal ? 97 : 52);
            blade.Stroke(start,basePoint,5,new Color("9d9161"));
            blade.Leaf(basePoint,Vector2.Down,493 - basePoint.Y,new Color("dce7cf"));
        }
        return blade.Texture();
    }

    private ImageTexture Texture()
    {
        using var image = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, _rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private void Grow()
    {
        var wood = new Color("625036");
        var green = new Color(kind switch
        {
            TreeSpecies.Schima => "587839", TreeSpecies.Pipal => "779137",
            TreeSpecies.Alder => "7b974a", TreeSpecies.Chir => "627c35",
            TreeSpecies.Rhododendron => "406442", _ => "667b36"
        });
        var p = new Vector2(256, 0);
        for (int j = 0; j < 15; j++)
        {
            var start = new Vector2(256 + 17 * Sin(.46f * j), 30 + j * 26 + Rand(-8,8));
            Stroke(p, start, 3.75f - j * .18f, wood);
            p = start;
            int hand = j % 2 == 0 ? 1 : -1;
            var twig = new Vector2(hand * (46 + 129 * Sin(.20f * j + .29f)) * Rand(.62f,1.05f), Rand(27,97));
            float bow = Rand(-27, 18);
            var joint = start;
            for (int k = 1; k <= 10; k++)
            {
                float t = k / 10f;
                var bud = start + twig * t + new Vector2(0, bow * Sin(t * PI));
                Stroke(joint, bud, 1.95f - 1.07f * t, wood);
                joint = bud;
                var dir = twig.Normalized().Rotated((k % 2 == 0 ? hand : -hand) * Rand(.46f,1.41f));
                var ink = green.Lerp(new Color("c0bd5e"), Rand(0,.23f)) * Rand(.64f,1.14f);
                if (kind == TreeSpecies.Chir)
                {
                    if (k < 5) continue;
                    // Long flexible needles in groups of three, tufted at the shoot ends.
                    for (int bundle = 0; bundle < 7; bundle++)
                    {
                        var axis = dir.Rotated(Rand(-1.25f,1.25f));
                        for (int n = -1; n <= 1; n++)
                        {
                            var ray = axis.Rotated(n * .14f) * Rand(42,81);
                            var elbow = bud + ray * .52f;
                            Stroke(bud, elbow, 1.24f, ink);
                            Stroke(elbow, bud + ray - new Vector2(0,15), .78f, ink * 1.16f);
                        }
                    }
                    continue;
                }
                if (kind == TreeSpecies.Rhododendron && k < 5) continue;
                var petiole = bud + dir * (kind == TreeSpecies.Pipal ? Rand(11,19) : Rand(4,14));
                Stroke(bud, petiole, 1.1f, ink);
                Leaf(petiole, dir.Rotated(Rand(-.41f,.41f)), Rand(30,57), ink);
                if (kind == TreeSpecies.Rhododendron)
                    Leaf(bud, dir.Rotated(-.82f), Rand(45,69), ink * .88f);
                else if (k == 9 || _rng.Next(4) == 0)
                    Leaf(bud, dir.Rotated(-.94f), Rand(31,52), ink * .78f);
            }
        }
    }

    // March across the blade in half-pixel slices. The fold, midrib, lateral
    // veins and teeth follow its local axis, even on oblique hanging leaves.
    private void Leaf(Vector2 start, Vector2 along, float length, Color tone)
    {
        var side = along.Orthogonal();
        float scale = length / 47;
        float bend = Rand(-.085f,.085f) * length;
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
            if (kind is TreeSpecies.Alder or TreeSpecies.Oak) width += .84f * scale * Sin(t * 59);
            var mid = start + along * y + side * (arc * bend);
            for (float x = -width; x <= width; x += .73f)
            {
                float vein = Abs(x) < .38f * scale + .24f ? .31f :
                    Cos((y - Abs(x) * .57f) * .95f / scale) > .93f ? .105f : 0;
                float value = .73f + .31f * t + (x > 0 ? .15f : 0) + vein;
                var pt = mid + side * x;
                if (kind == TreeSpecies.Pipal && t < .22f)
                    pt -= along * (.11f * length * (1 - t / .22f) * Min(1,Abs(x) / (6 * scale)));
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
        c = c.Clamp();
        _rgba[k] = (byte)c.R8;
        _rgba[k + 1] = (byte)c.G8;
        _rgba[k + 2] = (byte)c.B8;
        _rgba[k + 3] = 255;
    }
}
