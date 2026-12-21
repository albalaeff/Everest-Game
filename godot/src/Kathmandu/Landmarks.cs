using System;
using System.Linq;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private static readonly Color Blue = new("14467a");
    private void AirportHall()
    {
        float east = Mathf.Pi / 2;
        _m.Box(new(677, 0, 150), new(23, .04f, 24), new("bcaf98"), kind: Finish.Tile);
        _m.Box(new(677, 5.55f, 150), new(24, .5f, 25), new("d1c9bc"), solid: true);
        _m.Box(new(688, 2.7f, 150), new(.5f, 5.4f, 24), Red, kind: Finish.Brick, solid: true);
        foreach (int dir in new[] { -1, 1 })
        {
            _m.Box(new(677, 2.7f, 150 + 12 * dir), new(23, 5.4f, .42f), Red, kind: Finish.Brick, solid: true);
            _m.Box(new(666, 2.7f, 150 + 7 * dir), new(.4f, 5.4f, 10), Glass, kind: Finish.Glass, solid: true);
            for (int i = 2; i <= 12; i += 2)
                _m.Box(new(666, 2.7f, 150 + i * dir), new(.6f, 5.4f, .14f), White);
            _m.Box(new(677, 3.8f, 150 + 27 * dir), new(22, 7.6f, 30), Red, kind: Finish.Brick, solid: true);
            for (int i = 14; i < 42; i += 3)
            {
                _m.Box(new(665.7f, 4.35f, 150 + i * dir), new(.65f, 3.9f, 2.67f), Glass, kind: Finish.Glass);
                _m.Box(new(665.4f, 4.35f, 150 + i * dir), new(.15f, .12f, 2.72f), White);
            }
            for (int i = 4; i < 41; i += 6)
            {
                _m.Box(new(658, 2.4f, 150 + i * dir), new(.76f, 4.8f, .76f), Red, kind: Finish.Brick, solid: true);
                _m.Box(new(658, 4.52f, 150 + i * dir), new(1.4f, .45f, 1.4f), White);
            }
            for (int i = 0; i < 5; i++) Tree(P(600 + i * 11, 150 + dir * 20));
        }
        _m.Box(new(661.4f, 5, 150), new(10, .55f, 85), White);
        _m.Box(new(666, 4.1f, 150), new(.55f, 2.4f, 4.1f), Blue);
        _m.Sign(new(666.31f, 3.81f, 150), east, "EXIT    /    KATHMANDU", .29f, White);
        _m.Box(new(666, 6.6f, 150), new(.6f, 2.6f, 25), Red, kind: Finish.Brick);
        _m.Sign(new(665.6f, 6.65f, 150), -east, "TRIBHUVAN INTERNATIONAL AIRPORT", .87f, White, 112);
        for (int x = 668; x < 688; x += 3)
        {
            _m.Box(new(x, 5.24f, 150), new(.14f, .22f, 24), Wood);
            for (int z = 142; z <= 158; z += 4)
                _m.Box(new(x + 1.4f, 5.21f, z), new(1.88f, .1f, .45f), White, kind: Finish.Lamp);
        }
        for (int z = 141; z <= 159; z += 4)
        {
            _m.Box(new(676, .55f, z), new(1.14f, 1.1f, 2.75f), Wood, solid: true);
            _m.Box(new(676, 1.12f, z), new(1.32f, .11f, 2.91f), new("d7c6ae"));
            _m.Box(new(676, 1.38f, z - .67f), new(.12f, .45f, .68f), Ink);
            _m.Box(new(676, 2.12f, z - 1.26f), new(.18f, 4.22f, .13f), Wood);
            _m.Box(new(676, 2.12f, z + 1.26f), new(.18f, 4.22f, .13f), Wood);
            _m.Box(new(676, 2.64f, z), new(.34f, .65f, 2.72f), z == 149 ? new("087452") : Blue);
            _m.Sign(new(676.19f, 2.64f, z), east, z == 149 ? "03    OPEN" : "CLOSED", .27f, White);
        }
        _m.Sign(new(676.3f, 3.78f, 150.55f), east, "IMMIGRATION    /    VISITORS", .46f, White);
        _m.Box(new(676, 3.78f, 150), new(.5f, 1.05f, 23.8f), Blue);
        _m.Sign(new(676.28f, 3.8f, 157.41f), east, "अध्यागमन", .48f, White);
        _m.Sign(new(676.28f, 3.8f, 143.6f), east, "नेपाल", .49f, White);
        foreach (int sign in new[] { -1, 1 })
        {
            for (int i = 0; i < 4; i++)
            {
                var bag = P(679.27f + i * 2, 150 + sign * (4.28f + i % 2));
                _m.Box(bag + Y(.37f), new(.32f, .63f, .44f), _cloth[(i + sign + 4) % _cloth.Length], solid: true);
                _m.Box(bag + Y(.38f), new(.34f, .65f, .052f), Ink);
                _m.Beam(bag + Y(.97f) + P(.12f, -.1f), bag + Y(.97f) + P(.12f, .1f), .027f, Ink);
                foreach (int side in new[] { -1, 1 })
                {
                    _m.Box(bag + new Vector3(.12f, .82f, side * .1f), new(.019f, .3f, .019f), White);
                    _m.Ball(bag + Y(.06f) + P(0, side * .14f), new(.1f, .1f, .1f), Ink);
                }
            }
        }
        // Only lane 03 opens. The clerk stands behind the desk, out of the walking path.
        _m.Wall(new(675, 1.5f, 144.15f), new(1, 3, 12.3f));
        _m.Wall(new(675, 1.5f, 156.85f), new(1, 3, 10.3f));
        for (int z = 139; z <= 161; z += 4)
        {
            if (z == 151) continue;
            _m.Box(new(676.25f, .89f, z), new(.12f, .17f, 1.37f), Red, solid: true);
        }
        GateDoor = new StaticBody3D { Position = new(676, 0, 151) };
        GateDoor.AddChild(new CollisionShape3D { Position = Y(1.25f), Shape = new BoxShape3D { Size = new(1.4f, 2.5f, 1.65f) } });
        GateDoor.AddChild(new MeshInstance3D
        {
            Position = Y(.88f),
            Mesh = new BoxMesh { Size = new(.12f, .18f, 1.6f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Red }
        });
        _root.AddChild(GateDoor);
        for (int i = 0; i < 5; i++)
        {
            foreach (float z in new[] { 147.5f, 152.6f })
            {
                var post = P(678 + i * 1.6f, z);
                _m.Drum(post + Y(.5f), .08f, 1, Ink);
                _m.Drum(post + Y(.065f), .35f, .09f, Ink);
            }
        }
        foreach (float z in new[] { 147.5f, 152.6f })
            _m.Box(new(681.2f, .86f, z), new(6.4f, .09f, .035f), Red, solid: true);
        _m.Box(new(635, -.026f, 150), new(63, .046f, 62), new("89847a"), kind: Finish.Tar);
        for (int i = 0; i < 12; i++)
            _m.Box(new(655, .018f, 145 + i * .92f), new(3.9f, .015f, .47f), White);
        for (int i = 0; i < 10; i++)
            _m.Box(new(613 + i * 3, .02f, 140), new(.11f, .016f, 5), White);
        _m.Box(new(583, 5.5f, 150), new(.22f, 1.6f, 10.1f), new("116147"));
        _m.Sign(new(583.14f, 5.54f, 150), east, "GAUSHALA    /    CITY CENTRE     ↑", .49f, White, 85);
        foreach (var z in new[] { 143, 157 }) _m.Box(new(583, 3, z), new(.24f, 6, .24f), Ink, solid: true);
        _m.Box(new(583, 6.2f, 150), new(.26f, .17f, 14), Ink);
        Walks.Add((P(659, 141), P(659, 159)));
        Walks.Add((P(617, 157), P(646, 157)));
        Light(new(680, 4, 150), new("fff2d6"), 10, 1.55f);
    }

    private void Light(Vector3 p, Color color, float radius, float energy) =>
        _root.AddChild(new OmniLight3D
        {
            Position = p,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = radius,
            OmniAttenuation = .7f,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 24,
            DistanceFadeLength = 12
        });

    private void Outfitter(Shop shop)
    {
        var yaw = shop.Yaw;
        Vector3 At(float x, float y, float z) => shop.Door + new Vector3(x, y, z).Rotated(Vector3.Up, yaw);
        void Part(float x, float y, float z, float w, float h, float d, Color c, bool solid = false, Finish finish = Finish.Paint) =>
            _m.Box(At(x, y, z), new(w, h, d), c, yaw, finish, solid: solid);
        int type = Array.IndexOf(Shops, shop);
        Color banner = type == 0 ? new("9f3026") : type == 1 ? Blue : new("116355");
        Part(0, .01f, -4, 9, .08f, 8, new("ac8268"), false, Finish.Tile);
        Part(0, 2, -8, 9, 4, .27f, Red, true, Finish.Brick);
        Part(0, 7, -4, 9.3f, 6.3f, 8.35f, Red, true, Finish.Brick);
        Part(0, 3.82f, -4, 9.3f, .14f, 8.37f, Wood);
        Part(0, 3.23f, .22f, 9.45f, 1.2f, .44f, banner);
        _m.Sign(At(0, 3.25f, .46f), yaw, shop.Name.ToUpperInvariant(), .6f, White, 73);
        for (int x = -8; x <= 8; x++)
            Part(x * .54f, 2.62f, .72f, .546f, .17f, 1.53f, x % 2 == 0 ? banner : White);
        for (int i = -1; i <= 1; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Part(i * 2.85f, 5.35f + j * 3, .23f, 2.13f, 2, .19f, Wood);
                Part(i * 2.85f, 5.35f + j * 3, .36f, 1.87f, 1.68f, .13f, Glass, false, Finish.Glass);
                Part(i * 2.85f, 5.35f + j * 3, .45f, .08f, 1.71f, .05f, Wood);
            }
        }
        foreach (var s in new[] { -1, 1 })
        {
            Part(s * 4.5f, 2, -4, .21f, 4, 8, new("ae795e"), true, Finish.Brick);
            Part(s * 2.95f, 1.32f, 0, 3.12f, 2.64f, .22f, Wood, true);
            Part(s * 2.95f, 1.52f, .13f, 2.83f, 1.86f, .1f, Glass, false, Finish.Glass);
            Part(s * 3.93f, 1.19f, -4, .83f, 2.4f, 6, Wood, true);
            for (int i = 0; i < 4; i++)
            {
                Part(s * 3.66f, .32f + i * .54f, -4, .78f, .067f, 5.94f, White);
                for (int j = 0; j < 11; j++)
                    Part(s * 3.59f, .56f + i * .54f, -1.43f - j * .51f, .46f, .41f, .4f, _banners[_random.Next(5)]);
            }
            Part(1.8f * s, 3.66f, -3.6f, .2f, .17f, 4, White, false, Finish.Lamp);
        }
        Part(0, .53f, -5.7f, 5, 1.06f, .88f, banner, true);
        Part(0, 1.08f, -5.7f, 5.17f, .12f, 1, Wood);
        Part(0, 2.7f, -7.8f, 6.1f, .88f, .11f, banner);
        _m.Sign(At(0, 2.7f, -7.72f), yaw, shop.Name.ToUpperInvariant(), .39f, White);
        Part(2.02f, 1.28f, -5.94f, .065f, .29f, .08f, Ink);
        Part(2.02f, 1.49f, -5.94f, .61f, .38f, .06f, Ink);
        Part(2.02f, 1.49f, -5.906f, .55f, .32f, .02f, Glass, false, Finish.Glass);
        Part(1.03f, 1.156f, -5.74f, .23f, .016f, .31f, White);
        Part(1.146f, 1.169f, -5.74f, .013f, .01f, .26f, Blue);
        for (int i = 0; i < 3; i++)
        {
            Part(-1.88f, 1.24f + i * .41f, -7.57f, 2.64f, .05f, .52f, Wood);
            for (int k = 0; k < 6; k++)
                Part(-2.87f + k * .39f, 1.42f + i * .41f, -7.53f, .31f, .29f, .36f, _cloth[(i + k) % _cloth.Length], false, Finish.Fabric);
        }
        _m.Sign(At(0, .64f, -5.22f), yaw, "EXPEDITION SUPPLIES", .26f, White);
        for (int i = -3; i <= 3; i++)
        {
            if (i >= 1) continue; // Clear sight line across the till to the shopkeeper.
            var p = At(.51f * i, 1.15f, -5.55f);
            if (type == 0)
            {
                _m.Beam(p, p + Y(.64f), .042f, Gold);
                _m.Beam(p + Y(.64f), p + Y(.6f) + P(.22f, .13f), .05f, Ink);
                _m.Beam(p + Y(.61f), p + Y(.52f) + P(-.18f, -.1f), .044f, Ink);
            }
            else if (type == 1)
            {
                _m.Drum(p + Y(.29f), .19f, .58f, White);
                _m.Ball(p + Y(.58f), new(.19f, .14f, .19f), Blue);
                _m.Drum(p + Y(.685f), .065f, .12f, Gold);
            }
            else Part(i * .51f, 1.26f, -5.56f, .29f, .22f, .29f, _banners[(i + 3) % 5]);
        }
        Light(At(0, 3.22f, -3.9f), new("ffe4af"), 7, 2.4f);
    }

    private void Monuments()
    {
        _m.Box(Park + Y(.01f), new(62, .12f, 76), new("869153"), kind: Finish.Leaves);
        for (int i = 0; i < 24; i++) Tree(Park + P(R(-27, 27), R(-31, 31)));
        _m.Box(Durbar + Y(.025f), new(76, .055f, 70), new("bc7863"), kind: Finish.Stone);
        Pagoda(Durbar + P(-20, -17), 1, 4);
        Pagoda(Durbar + P(17, -22), .8f, 3);
        Pagoda(Durbar + P(16, 19), .66f, 3);
        Pagoda(Thamel + P(-13, 15), .41f, 1);
        _m.Box(Stupa, new(69, .082f, 68), new("b08d74"), kind: Finish.Stone);
        for (int i = 0; i < 4; i++)
        {
            _m.Drum(Stupa + Y(i + .5f), 42 - 3 * i, 1.03f, White, 0);
            _m.Drum(Stupa + Y(i + .86f), 42.28f - 3 * i, .16f, new("d1c5b5"), 0);
        }
        _m.Wall(Stupa + Y(2), new(30, 4, 30));
        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.Tau / 32;
            var offset = Vector3.Back.Rotated(Vector3.Up, a);
            _m.Wall(Stupa + offset * 20 + Y(.5f), new(4.2f, 1, 1.9f), a);
            _m.Drum(Stupa + offset * 19.72f + Y(1.46f), .53f, .91f, White);
            if (i % 2 == 0) StringLine(Stupa + Y(30), Stupa + offset * 21 + Y(1.75f), 2.5f, true);
        }
        _m.Ball(Stupa + Y(4), new(30, 25, 30), White, 0);
        _m.Box(Stupa + Y(18), new(7, 4.8f, 7), new("e6c594"), range: 0);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2;
            Vector3 Face(float x, float y, float z) => Stupa + new Vector3(x, y, z).Rotated(Vector3.Up, a);
            foreach (int s in new[] { -1, 1 })
            {
                _m.Box(Face(s * 1.55f, 18.64f, 3.53f), new(2.31f, .83f, .09f), White, a, range: 0);
                _m.Ball(Face(s * 1.55f, 18.64f, 3.64f), new(.72f, .75f, .72f), Ink, 0);
                _m.Beam(Face(.4f * s, 19.1f, 3.61f), Face(1.66f * s, 19.47f, 3.61f), .14f, Blue, 0);
                _m.Beam(Face(1.66f * s, 19.47f, 3.61f), Face(2.9f * s, 19.17f, 3.61f), .15f, Blue, 0);
            }
            _m.Sign(Face(0, 17.81f, 3.62f), a, "१", 1.82f, Blue, 170);
            _m.Ball(Face(0, 19.5f, 3.56f), new(.35f, .35f, .35f), Red, 0);
        }
        _m.Box(Stupa + Y(20.3f), new(8, .37f, 8), Red, range: 0);
        for (int i = 0; i < 13; i++)
        {
            float s = 7.6f - i * .46f;
            _m.Box(Stupa + Y(20.8f + i * .64f), new(s, .66f, s), Gold, range: 0);
            _m.Box(Stupa + Y(21 + i * .64f), new(s + .15f, .09f, s + .15f), new("a4712e"), range: 0);
        }
        _m.Drum(Stupa + Y(29.6f), 3.7f, .51f, Gold, 0);
        _m.Ball(Stupa + Y(30.65f), new(1.85f, 2.3f, 1.85f), Gold, 0);
        _m.Drum(Stupa + Y(32), .34f, 2, Gold, 0);
        // Bagmati channel, with the road decks kept above the water.
        _m.Box(P(477, 80) - Y(.036f), new(19, .02f, 450), new("4e7575"), kind: Finish.Glass);
        foreach (int s in new[] { -1, 1 })
            for (int i = -141; i < 300; i += 4)
            {
                var p = P(477 + s * 9.5f, i);
                if (Roads.Any(r => r.Distance(p) < r.Width / 2 + 3)) continue;
                _m.Box(p + Y(.43f), new(.61f, .93f, 4), new("817b6e"), kind: Finish.Stone, solid: true);
            }
    }

    private void Pagoda(Vector3 p, float scale, int tiers)
    {
        void Cube(float x, float y, float z, float w, float h, float d, Color color, Finish finish = Finish.Paint) =>
            _m.Box(p + new Vector3(x, y, z) * scale, new Vector3(w, h, d) * scale, color, kind: finish, range: 0);
        _m.Wall(p + Y(2 * scale), new Vector3(15, 4, 15) * scale);
        for (int j = 0; j < 5; j++) Cube(0, .17f + j * .34f, 0, 15 - j, .34f, 15 - j, Red, Finish.Brick);
        for (int i = 0; i < tiers; i++)
        {
            float w = 10 - i * 1.66f, y = 1.7f + i * 4.4f;
            Cube(0, y + 1.88f, 0, w, 3.78f, w, Red, Finish.Brick);
            for (int j = 0; j < 4; j++)
            {
                Vector3 At(float x, float dy, float z) => p + new Vector3(x, y + dy, w / 2 + z).Rotated(Vector3.Up, j * Mathf.Pi / 2) * scale;
                for (float x = .42f; x < w; x += 1.17f)
                {
                    _m.Beam(At(x - w / 2, 1.87f, .11f), At(x - w / 2, 3.16f, 1.84f), .22f * scale, Wood, 1);
                    _m.Beam(At(x - w / 2, 0, .1f), At(x - w / 2, 3.14f, .1f), .19f * scale, Wood, 1);
                }
                _m.Box(At(0, 1.27f, .07f), new Vector3(w * .58f, 2.08f, .18f) * scale, Ink, j * Mathf.Pi / 2);
            }
            Cube(0, y + 3.1f, 0, w + 4.4f, .22f, w + 4.4f, Wood);
            Cube(0, y + 3.25f, 0, w + 4.53f, .13f, w + 4.53f, Gold);
            for (int j = 0; j < 12; j++)
            {
                float side = w + 4.4f - j * .55f;
                Cube(0, y + 3.36f + j * .094f, 0, side, .115f, side, new("714035"));
            }
        }
        _m.Ball(p + Y(scale * (1.9f + tiers * 4.4f)), new Vector3(1, 2.2f, 1) * scale, Gold);
    }
}
