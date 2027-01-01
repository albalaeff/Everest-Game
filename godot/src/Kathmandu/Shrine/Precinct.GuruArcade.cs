using System.Collections.Generic;
using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    // Each continuous fascia closes the space back to the wall. Keep its
    // own height so rain can still reach the top of the deeper balcony.
    private readonly List<(Vector3 Edge, float Width)> _guruEaves = [];

    private void Fascia(Vector3 at, Vector3 size, string colour, GuruJoinery.Finish finish)
    {
        _j.Box(at, size, colour, finish);
        _guruEaves.Add((at + new Vector3(0, size.Y / 2, size.Z / 2), size.X));
    }

    // Three bays of polychrome woodwork under the balcony, one wider bay
    // above. The scallops follow the stepped outline in the street photos.
    private void Arcade()
    {
        var wood = new GuruCarving();
        var edging = new GuruCarving();
        void Bay(float left, float right, float head, float z, float drop)
        {
            float span = right - left;
            Vector3 Top(float t) => new(left + span * t, head, z);
            Vector3 Bottom(float t)
            {
                float s = Abs(2 * t - 1);
                float h = .16f + .23f * s * s + .58f * Pow(s, 5) +
                    .045f * Cos(12 * PI * t) + .018f * Cos(36 * PI * t);
                return Top(t) - Vector3.Up * (drop * h);
            }
            wood.Board(Top, Bottom, .25f, 144, "ffffff");
            foreach (float h in new[] { .012f, .059f })
                edging.Stroke(t => Bottom(t) + new Vector3(0, h, .009f), .012f, Leaf, 144, false);
            _j.Box(new((left + right) / 2, head - .04f, z + .022f), new(span, .046f, .064f), Oxblood);
            foreach (int sign in new[] { -1, 1 })
            {
                float x = sign < 0 ? left : right;
                var centre = new Vector3(x - sign * span * .095f, head - .229f * drop, z + .008f);
                Jewel(centre, .224f * drop, sign + 1);
                for (int j = 0; j < 2; j++)
                {
                    Vector3 Curl(float t)
                    {
                        float angle = PI * (.1f + 2.52f * t);
                        float scale = (1 - .87f * t) * drop;
                        return centre + new Vector3(-sign * (j == 0 ? 1 : -1) * (.185f + Cos(angle) * .118f * scale),
                            .024f + Sin(angle) * .083f * scale, .017f);
                    }
                    edging.Stroke(Curl, .013f, "edbd5b", 22);
                }
            }
        }
        foreach (var (left, right) in new[] { (-5.15f, -1.82f), (-1.82f, 1.82f), (1.82f, 5.15f) })
            Bay(left, right, Balcony - .705f, .184f, .94f);
        Bay(-3.46f, 3.46f, RoofY - .47f, .178f, 1.24f);
        wood.Mount(_guru, "PaintedSpandrels", _j, Floral, 138);
        edging.Mount(_guru, "GiltScallops", _j, Gold, 65);

        // From the inner edge of the kora, the line to the deer passes
        // just over this 0.68 m projecting lip. Keep the fascia below it.
        for (int i = -4; i <= 4; i++)
        {
            float x = i * 1.095f;
            _j.Box(new(x, RoofY - .262f, .175f), new(1.08f, .53f, .766f), i is -4 or 4 ? Oxblood : Teal);
            _j.Box(new(x, RoofY - .54f, .22f), new(1.052f, .044f, .633f), "ffffff", Floral);
            foreach (int s in new[] { -1, 1 })
                _j.Box(new(x + s * .504f, RoofY - .556f, .22f), new(.046f, .054f, .666f), Leaf, Gold);
            _j.Rim(new(x, RoofY - .573f, .248f), .452f, Indigo, Paint, Basis.Identity);
            _j.Turned(new(x, RoofY - .589f, .248f), .116f, .083f, Leaf);
        }
        Fascia(new(0, RoofY - .245f, .545f), new(9.96f, .49f, .12f), "de9133", Gold);
        _j.Box(new(0, RoofY - .507f, .555f), new(10.07f, .086f, .13f), "f8c661", Gold);
        for (int i = -20; i <= 20; i++)
        {
            float x = i * .24f;
            _j.Box(new(x, RoofY - .257f, .605f), new(.211f, .408f, .053f), Leaf, Gold);
            _j.Oval(new(x, RoofY - .15f, .632f), new(.177f, .19f, .06f), "e19a3a");
            _j.Box(new(x, RoofY - .313f, .637f), new(.1f, .196f, .035f), "c58127", Gold);
            _j.Oval(new(x, RoofY - .158f, .661f), new(.08f, .087f, .033f), Leaf);
        }
        foreach (int s in new[] { -1, 1 })
        {
            // Returning corners and the little projecting ridge end.
            _j.Box(new(s * 4.96f, RoofY - .27f, .206f), new(.154f, .395f, .833f), Leaf, Gold);
            _j.Box(new(s * 6.48f, RoofY + .40f, .091f), new(3.06f, .776f, .065f), "f3e0c2", Lacquer);
            _j.Box(new(s * 6.48f, RoofY + .81f, .108f), new(3.12f, .058f, .09f), Leaf, Gold);
            for (int i = 0; i < 12; i++)
                _j.Oval(new(s * (5.1f + i * .248f), RoofY + .69f, .138f), new(.116f, .116f, .041f), Ivory, Paint);
            var nose = new Vector3(4.89f * s, RoofY - .10f, .623f);
            _j.Oval(nose, new(.34f, .334f, .38f), Leaf);
            _j.Oval(nose + new Vector3(0, .094f, .176f), new(.174f, .177f, .092f), Vermilion, Paint);
            _j.Rod(nose + Vector3.Up * .11f, nose + new Vector3(.08f * s, .46f, .165f), .095f, Leaf, Gold);
            _j.Oval(nose + new Vector3(.08f * s, .46f, .165f), new(.133f, .144f, .129f), Leaf);
        }
        _j.Box(new(0, Balcony + .473f, .042f), new(8.26f, .788f, .026f), "f9eee2", Lacquer);
        foreach (float y in new[] { Balcony - .29f, Balcony + .88f, RoofY - .12f })
        {
            float extent = y > 8 ? 8.16f : y > Balcony ? 4.2f : 5.4f;
            int count = (int)(extent * 2 / .202f);
            float z = y > 8 ? .517f : y > Balcony ? .117f : .916f;
            Fascia(new(0, y - .041f, z - .101f), new(2 * extent, .216f, .162f), "623123", Timber);
            for (int i = 0; i < count; i++)
            {
                float x = extent * (2f * (i + .5f) / count - 1);
                if (y > 8 && Abs(x) < 5.05f) continue;
                _j.Box(new(x, y, z), new(.13f, .112f, .116f), i % 2 == 0 ? Teal : Ivory);
                _j.Oval(new(x, y - .088f, z), new(.072f, .077f, .061f), Ivory, Paint);
            }
        }
        _j.Mount(_guru, "ArcadeJoinery", 112);
    }

    private void BellCasting(float x, float z)
    {
        // The arch flares to a pointed floral crest and rolls into two
        // medallions over the posts. No invented script on the bronze band.
        var frame = new GuruCarving();
        Vector3 Arch(float t)
        {
            float u = 2 * t - 1;
            return new(x + 1.12f * u, 3 + .46f * (1 - u * u), z + .138f);
        }
        Vector3 Crest(float t) => Arch(t) + Vector3.Up * (.211f + .325f * Pow(1 - Abs(2 * t - 1), 3));
        frame.Board(Crest, Arch, .274f, 96, "d89b35");
        frame.Stroke(Arch, .039f, Leaf, 64, false);
        frame.Stroke(Crest, .023f, Leaf, 96, false);
        foreach (float h in new[] { .075f, .133f })
            frame.Stroke(t => Arch(t) + Vector3.Up * h, .014f, "ffc668", 64, false);
        for (int i = 0; i < 13; i++)
        {
            var at = Arch(.066f + .072f * i) + Vector3.Up * .156f;
            frame.Stroke(t =>
            {
                float angle = t * 2.4f * PI;
                float r = .062f * (1 - .75f * t);
                return at + new Vector3(r * Cos(angle), r * Sin(angle), .007f);
            }, .012f, Leaf, 20);
        }
        foreach (int s in new[] { -1, 1 })
        {
            for (int i = 0; i < 7; i++)
            {
                var at = new Vector3(x + 1.04f * s, .557f + .359f * i, z + .151f);
                frame.Stroke(t => at + new Vector3(.058f * s * Sin(t * Tau), (t - .5f) * .36f, 0),
                    .025f, "ffd46c", 18);
                _j.Oval(at + new Vector3(.028f * s, .098f, .004f), new(.061f, .126f, .038f), "d38822");
            }
            foreach (float offset in new[] { -.086f, .086f })
                _j.Turned(new(x + s * 1.04f + offset, 1.65f, z + .14f), .031f, 2.67f, Leaf);
            _j.Rim(new(x + s * 1.04f, 3.13f, z + .171f), .35f, Leaf);
            _j.Box(new(x + s * 1.04f, .372f, z), new(.32f, .069f, .39f), "ce8e36", Gold);
        }
        Jewel(new(x, 3.745f, z + .152f), .307f, 1);
        frame.Mount(_guru, "BellSurround", _j, Gold, 95);

        var cast = new GuruCarving();
        cast.Spin(new(x, 0, z), [
            new(.037f, 3.125f), new(.146f, 3.109f), new(.31f, 3.076f), new(.355f, 3.039f),
            new(.358f, 3.01f), new(.373f, 3.006f), new(.383f, 2.989f), new(.38f, 2.965f),
            new(.365f, 2.96f), new(.371f, 2.887f), new(.38f, 2.874f), new(.371f, 2.863f),
            new(.389f, 2.498f), new(.402f, 2.492f), new(.404f, 2.464f), new(.396f, 2.45f),
            new(.42f, 2.33f), new(.47f, 2.176f), new(.54f, 2.036f), new(.591f, 1.956f),
            new(.621f, 1.929f), new(.632f, 1.911f), new(.629f, 1.872f), new(.611f, 1.858f),
            new(.555f, 1.858f), new(.54f, 1.876f), new(.538f, 1.912f), new(.467f, 2.035f),
            new(.34f, 2.33f), new(.295f, 2.779f), new(.29f, 2.921f), new(.234f, 2.969f),
            new(.015f, 3.002f)
        ], "aa8760", 96);
        cast.Mount(_guru, "BronzeBell", _j, Gold, 95);
        for (int k = 0; k < 32; k++)
        {
            var dir = new Vector3(Sin(k * Tau / 32), 0, Cos(k * Tau / 32));
            _j.Rod(new Vector3(x, 2.495f, z) + dir * .388f,
                new Vector3(x, 2.865f, z) + dir * .372f, .021f, "d2af7a", Gold);
            _j.Oval(new Vector3(x, 1.982f, z) + dir * .576f, new(.047f, .048f, .047f), "ac8250");
        }
    }

    private void Sash(float x, float y, float z, float width, float height, int sign)
    {
        // Two casements open outwards at the upper light. The fixed iron
        // lattice remains behind them. Hinges pivot on the outer stile.
        var pivot = new Vector3(x, y, z);
        var turn = new Basis(Vector3.Up, sign * .89f);
        Vector3 P(float u, float v, float d = 0) => pivot + turn * new Vector3(-sign * u, v, d);
        float span = width * .5f;
        foreach (float u in new[] { .033f, span - .033f })
            _j.Box(P(u, 0), new(.066f, height, .087f), Vermilion, Paint, turn);
        foreach (int k in new[] { -1, 0, 1 })
            _j.Box(P(span / 2, k * (height / 2 - .039f)), new(span - .104f, .076f, .079f), Vermilion, Paint, turn);
        _j.Box(P(span / 2, 0), new(span - .093f, height - .09f, .015f), "70817c", Glass, turn);
        foreach (int k in new[] { -1, 1 })
        {
            _j.Turned(P(.015f, k * height * .31f, -.046f), .036f, .151f, "514038", Steel);
            _j.Box(P(.071f, k * height * .31f, -.046f), new(.131f, .055f, .015f), "5e493a", Steel, turn);
        }
    }
}
