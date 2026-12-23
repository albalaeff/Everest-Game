using Godot;
using System;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private static readonly Vector3 Hill = P(-703, -154), Krishna = P(-55, 412),
        Pashupati = P(453, -113), EastBank = P(497, -113);
    private static readonly Street[] Approaches =
    [
        new(Hill + P(32, 0), P(-640, -193), 5),
        new(Krishna, P(-33, 370), 6),
        new(Pashupati, P(431, -101), 5)
    ];

    // Keep an extra half-diagonal for adjoining plots, including their eaves.
    private static bool SacredReserve(Vector3 p, float margin = 11)
    {
        if (p.DistanceTo(Hill) < 38 || p.DistanceTo(Krishna) < 25 ||
            p.DistanceTo(Pashupati) < 23 || p.DistanceTo(EastBank) < 23) return true;
        foreach (var route in Approaches)
            if (route.Distance(p) < margin + route.Width * .5f) return true;
        return false;
    }

    internal static bool SacredClearOfStreets()
    {
        foreach (var road in Roads)
        {
            float gap = road.Width * .5f + 2.5f;
            if (road.Distance(Hill) < gap + 28 || road.Distance(Hill + P(32, 0)) < gap + 4 ||
                road.Distance(Krishna) < gap + 12 || road.Distance(Pashupati) < gap + 11 ||
                road.Distance(EastBank) < gap + 11) return false;
        }
        // Check the walk against the corners of the gallery's outer cap and
        // the attachment posts, including a metre of clearance.
        return Math.Max(FlagRadius + .06f, GalleryRadius / Mathf.Cos(Mathf.Pi / 16) + .36f) + 1 < 24;
    }

    private void SacredSites(ShaderMaterial material)
    {
        // Keep the 16 x 60 random draws of the original strings. Monuments
        // otherwise never advance the generator shared by the rest of the city.
        for (int i = 0; i < 16 * 60; i++) _random.NextSingle();
        BoudhaPrecinct(material);
        _m.Level(0);

        // These centres are also planting exclusions for the small streamed
        // patches. None of the new plinths can receive a background tree.
        _plots.Add(Krishna);
        _plots.Add(Pashupati);
        _plots.Add(EastBank);
        _plots.Add(Hill);
        for (int i = 0; i < 12; i++)
            _plots.Add(Hill + Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 12) * 17);
        foreach (var route in Approaches)
            for (float d = 0; d < route.Length; d += 11)
                _plots.Add(route.A + route.Dir * d);

        // Take the high side as datum, running the base down into the terrace.
        float level = Grade.Height(Krishna);
        foreach (int i in new[] { -1, 1 })
            foreach (int j in new[] { -1, 1 })
                level = Math.Max(level, Grade.Height(Krishna + P(8.35f * i, 8.35f * j)));
        DurbarShrine.Patan(_root, Krishna + Y(level), material);
        _m.Wall(Krishna + Y(level + 1.5f), new(16.7f, 7, 16.7f));

        RiverTemple(material);
        Swayambhu(material);
        _m.Level(0);
    }

    private const float GalleryRadius = 20.48f;
    // Each flag post seats in the coping at the middle of a flat panel.
    private const float FlagRadius = GalleryRadius + .20f;

    private void BoudhaPrecinct(ShaderMaterial material)
    {
        DurbarShrine.Stupa(_root, Stupa + Y(_m.Offset), material, false);
        _m.Drum(Stupa + Y(.65f), 41.64f, 1.3f, new("c5ada0"), 0);
        _m.Wall(Stupa + Y(4), new(28, 8, 28));
        WheelGallery(Stupa, GalleryRadius, false);
        PrayerFlags(Stupa, 16, FlagRadius, 2.79f, 27.03f, 1.68f, 1.35f);
    }

    // One segment per side of the outer drum. The horizontal caps close at
    // the corners. The dark recess exposes brass rollers at pedestrian scale.
    private void WheelGallery(Vector3 p, float radius, bool hill)
    {
        int count = hill ? 24 : 16;
        int bays = hill ? 2 : 5;
        float width = 2 * radius * Mathf.Tan(Mathf.Pi / count);
        Color coping = hill ? Wood : White, metal = new("ae7d40");
        for (int i = 0; i < count; i++)
        {
            float a = (i + .5f) * Mathf.Tau / count;
            Vector3 At(float x, float y, float z) => p + new Vector3(x, y, radius + z).Rotated(Vector3.Up, a);
            _m.Wall(At(0, 1.16f, -.96f), new(width, 2.4f, 2.51f), a);
            _m.Box(At(0, .87f, -.19f), new(width, 1.8f, .34f), new("412c26"), a, range: 0);
            _m.Box(At(0, .31f, -.07f), new(width, .64f, .52f), White, a, Finish.Stucco, 0);
            _m.Box(At(0, 1.66f, -.05f), new(width, .36f, .54f), coping, a, range: 0);
            _m.Box(At(0, 1.88f, -.05f), new(width + .05f, .1f, .72f), hill ? Red : new("bcaaa0"), a, range: 0);
            for (int j = 0; j < bays; j++)
            {
                float span = width / bays, x = (j + .5f) * span - width / 2;
                _m.Box(At(x - span / 2, 1.08f, .07f), new(.19f, .93f, .25f), coping, a, range: 1);
                int rollers = hill ? 2 : 4;
                for (int k = 0; k < rollers; k++)
                {
                    float centre = x + ((k + .5f) / rollers - .5f) * (span - .25f);
                    _m.Drum(At(centre, 1.05f, .107f), .262f, .676f, metal, 2);
                    _m.Drum(At(centre, 1.05f, .107f), .062f, .89f, Ink, 2);
                    _m.Drum(At(centre, 1.05f, .107f), .278f, .085f, Gold, 2);
                }
            }
        }
    }

    private void RiverTemple(ShaderMaterial material)
    {
        float pad = Grade.Height(Pashupati);
        _m.Level(pad + 1.53f);
        _m.Box(Pashupati - Y(1.63f), new(15.1f, 3.26f, 15.1f), White, kind: Finish.Stucco, range: 0, solid: true);
        Pagoda(Pashupati, .98f, 2, material, gilded: true);
        // Only the two banks and exteriors. Keep the existing channel, wall,
        // pedestrian approach and river crossing completely unobstructed.
        foreach (int sign in new[] { -1, 1 })
        {
            for (int j = 0; j < 6; j++)
                _m.Box(Pashupati + new Vector3(7.7f + j * .35f, -1.32f - j * .08f, sign * 4.8f),
                    new(.35f, 2.74f - j * .16f, 4.92f), new("948172"), kind: Finish.Stone, range: 0, solid: true);
            for (int j = 0; j < 2; j++)
            {
                var place = EastBank + P(0, sign * (4 + 4.6f * j));
                _m.Level(Grade.Height(place));
                Color wall = j == 0 ? White : new("9b9285");
                _m.Box(place + Y(.04f), new(4.05f, 1.06f, 4.05f), new("7a685a"), kind: Finish.Stone, range: 0, solid: true);
                _m.Box(place + Y(1.79f), new(3.43f, 2.51f, 3.43f), wall, kind: Finish.Stucco, range: 0, solid: true);
                _m.Box(place + Y(1.45f) + P(-1.73f, 0), new(.12f, 1.78f, 1.15f), Ink);
                for (int k = 0; k < 8; k++)
                {
                    float width = 3.89f - k * .36f;
                    _m.Box(place + Y(3.12f + k * .192f), new(width, .207f, width), k % 2 == 0 ? wall : wall.Darkened(.16f), range: 0);
                }
                _m.Ball(place + Y(4.58f), new(1.43f, 1.07f, 1.43f), wall, 0);
                _m.Drum(place + Y(5.15f), .26f, .95f, Gold, 0);
                _m.Ball(place + Y(5.38f), new(.44f, .35f, .44f), Gold, 0);
            }
            _m.Level(pad + 1.53f);
        }
        _m.Level(0);
    }
}
