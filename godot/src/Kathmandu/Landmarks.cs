using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private static readonly Color Blue = new("14467a");

    // Keep the decorative finish just above the shared walking surface on each level pad.
    private void Paving(Vector3 centre, float width, float depth, Color color, Finish finish, float yaw = 0)
    {
        _m.Box(centre - Y(.036f), new(width, .08f, depth), color, yaw, finish);
    }

    private void AirportHall()
    {
        new ArrivalBay(_root, _m).Build();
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
        // Bring the parapet out over the canopy columns. A name left on the
        // recessed wall disappears behind the canopy as the player approaches.
        _m.Box(new(657, 6.595f, 150), new(.6f, 2.64f, 25), Red, kind: Finish.Brick);
        _m.Box(new(657, 7.976f, 150), new(.86f, .122f, 25.32f), new("624038"));
        _m.Box(new(656.677f, 5.365f, 150), new(.106f, .15f, 25.12f), new("63372c"));
        foreach (int side in new[] { -1, 1 })
        {
            _m.Box(new(661.68f, 6.595f, 150 + side * 12.31f), new(8.76f, 2.64f, .38f), Red, kind: Finish.Brick);
            _m.Box(new(661.79f, 7.975f, 150 + side * 12.31f), new(8.72f, .12f, .61f), new("624038"));
        }
        _m.Lettering.Terminal();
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
        Paving(P(635, 150), 63, 62, new("89847a"), Finish.Tar);
        for (int i = 0; i < 12; i++)
            _m.Box(new(655, .018f, 145 + i * .92f), new(3.9f, .015f, .47f), White);
        for (int i = 0; i < 10; i++)
            _m.Box(new(613 + i * 3, .02f, 140), new(.11f, .016f, 5), White);
        // Two enamel faces clamp around the rails. Keep every cross-member
        // between them, including at the top of the lettering.
        Color steel = new("606967");
        foreach (int z in new[] { 143, 157 })
        {
            float y = Grade.Height(P(583, z)) - .05f;
            _m.Box(new(583, (6.53f + y) / 2, z), new(.24f, 6.53f - y, .24f), steel, solid: true);
            _m.Box(new(583, y + .235f, z), new(.46f, .47f, .46f), new("9b9689"), solid: true);
            _m.Box(new(583, 6.56f, z), new(.3f, .06f, .3f), Ink);
        }
        foreach (float height in new[] { 5.03f, 6.27f })
            _m.Box(new(583, height, 150), new(.205f, .15f, 14), steel);
        foreach (int side in new[] { -1, 1 })
        {
            _m.Beam(new(583, 5.1f, 150 + side * 6.94f), new(583, 6.21f, 150 + side * 5.19f), .095f, steel, 1);
            _m.Box(new(583 + side * .15f, 5.65f, 150), new(.10f, 1.86f, 10.16f), new("38433f"));
        }
        _m.Lettering.Gantry();
        Walks.Add((P(659, 141), P(659, 159)));
        Walks.Add((P(617, 157), P(646, 157)));
    }

    private void Outfitter(Shop shop)
    {
        float level = Grade.Height(shop.Inside);
        _m.Level(level);
        var yaw = shop.Yaw;
        Vector3 At(float x, float y, float z) => shop.Door + new Vector3(x, y, z).Rotated(Vector3.Up, yaw);
        void Part(float x, float y, float z, float w, float h, float d, Color c, bool solid = false, Finish finish = Finish.Paint) =>
            _m.Box(At(x, y, z), new(w, h, d), c, yaw, finish, solid: solid);
        int type = Array.IndexOf(Shops, shop);
        Color banner = type == 0 ? new("9f3026") : type == 1 ? Blue : new("116355");
        Part(0, 2, -8, 9, 4, .27f, Red, true, Finish.Brick);
        Part(0, 3.82f, -4, 9.3f, .14f, 8.37f, Wood);
        int slot = 32 + type;
        // Put the lettering on the leading edge. From the kerb, the canopy otherwise
        // hides the address along the bottom of the board.
        Part(0, 3.22f, .09f, 9.18f, 1.1f, .19f, Wood);
        foreach (float x in new[] { -4.25f, 0, 4.25f })
            Part(x, 3.78f, .63f, .085f, .09f, 1.04f, Ink);
        _m.Board(At(0, 3.27f, 1.31f), yaw, new(9.45f, 1.14f, .44f), banner, slot);
        Blade(At, yaw, 4.23f, 4.15f, slot, type == 1 ? 1.42f : 1.13f, type == 0 ? 1.49f : 1.06f);
        for (int x = -8; x <= 8; x++)
            Part(x * .54f, 2.62f, .72f, .546f, .17f, 1.53f, x % 2 == 0 ? banner : White);
        // The shops are taller than their neighbours', so the flats above start higher up.
        _m.Level(0);
        var home = CityArchitecture.Plan(CityArchitecture.At(shop.Door.X, shop.Door.Z), (int)shop.Door.X, (int)shop.Door.Z, 9.3f) with
        {
            Style = type == 2 ? Facade.Shutters : Facade.Brickwork, Layout = type == 0 ? Layout.HalfBay : Layout.Balconies, Crown = Crown.Terrace,
            Opening = type == 0 ? Opening.Arch : type == 1 ? Opening.Casement : Opening.Shuttered, Flank = Flank.Painted, Storeys = 4 + type % 2, Bays = 4,
            Recess = 1.9f, Jetty = 0, Step = 0, Top = type == 1 ? Roof.Solar : Roof.Garden, Wall = type == 2 ? "d8c6a6" : "a24c38", Frame = "5a4032", Trim = "ece7da"
        };
        _m.Sill = level;
        Lay(new(_parts, _m, home, At(0, .82f, 0) + Y(level), 9.3f, 8.3f, yaw, true), true);
        _m.Sill = 0;
        _m.Level(level);
        foreach (var s in new[] { -1, 1 })
            Part(s * 4.5f, 2, -4, .21f, 4, 8, new("ae795e"), true, Finish.Brick);
        // The supply shops expose their side walls to arriving pedestrians.
        // Paint a return of the actual shop sign.
        int side = type == 0 ? -1 : 1;
        float turn = yaw + side*Mathf.Pi*.5f;
        _m.Board(At(side*4.667f,3.012f,-4),turn,new(7.46f,1.08f,.106f),banner,slot);
        // Preserve the city seed formerly used by four tiers of eleven boxes on each side.
        for (int i = 0; i < 88; i++) _random.Next(_banners.Length);
        Room(shop.Door + Y(level), yaw, 9, type, Trades[type], type);
        _m.Level(0);
    }

    private void Monuments()
    {
        _m.Level(Grade.Height(Park));
        Paving(Park, 62, 76, new("869153"), Finish.Leaves);
        for (int i = 0; i < 24; i++) Tree(Park + P(R(-27, 27), R(-31, 31)));

        float square = Grade.Height(Durbar);
        _m.Level(square);
        Paving(Durbar, 76, 70, new("bc7863"), Finish.Stone);
        var shrine = Durbar + P(-20, -17);
        _m.Wall(shrine + Y(2), new(15, 4, 15)); // Keep the original plaza contact.
        DurbarShrine.Build(_root, shrine + Y(square), _m.Surface);
        var material = DurbarShrine.Material(_m.Surface);
        PalaceSquare.Build(_m);
        OuterSquare.Build(_m);
        ParcelDesk();
        var pagoda = Thamel + P(-13, 15);
        _m.Level(Grade.Height(pagoda));
        Pagoda(pagoda, .41f, 1, material);

        _m.Level(Grade.Height(Stupa));
        SacredSites(material);
        // Bagmati channel, with the road decks kept above the water.
        _m.Level(Grade.Height(P(477, 80)));
        foreach (int s in new[] { -1, 1 })
            for (int i = -141; i < 300; i += 4)
            {
                var p = P(477 + s * 9.5f, i);
                if (Roads.Any(r => r.Distance(p) < r.Width / 2 + 3)) continue;
                _m.Box(p + Y(.43f), new(.61f, .93f, 4), new("817b6e"), kind: Finish.Stone, solid: true);
            }
        _m.Level(0);
    }

    private void Pagoda(Vector3 p, float scale, int tiers, ShaderMaterial material, bool gilded = false, bool guardians = false)
    {
        void Cube(float x, float y, float z, float w, float h, float d, Color color, Finish finish = Finish.Paint) =>
            _m.Box(p + new Vector3(x, y, z) * scale, new Vector3(w, h, d) * scale, color, kind: finish, range: 0);
        _m.Wall(p + Y(2 * scale), new Vector3(15, 4, 15) * scale);
        DurbarShrine.Canopies(_root, p + Y(_m.Offset), material, scale, tiers, gilded);
        if (guardians) DurbarShrine.Guardians(_root, p + Y(_m.Offset), material, scale);
        for (int j = 0; j < 5; j++) Cube(0, .17f + j * .34f, 0, 15 - j, .34f, 15 - j, Red, Finish.Brick);
        for (int i = 0; i < tiers; i++)
        {
            float w = 10 - i * 2.7f, y = 1.7f + i * 4.4f;
            // Return the walls into the sloped soffit, including the steeper
            // shoulders of the lower tiers. Close the corners under the flare.
            bool top = i + 1 == tiers;
            float run = top ? w / 2 + 2.04f : 3.67f;
            float t = 2.25f / run;
            float height = 3.27f + (top ? 2.48f : 1.94f) * t * (.66f + .34f * t);
            Cube(0, y + height / 2, 0, w, height, w, Red, Finish.Brick);
            for (int j = 0; j < 4; j++)
            {
                Vector3 At(float x, float dy, float z) => p + new Vector3(x, y + dy, w / 2 + z).Rotated(Vector3.Up, j * Mathf.Pi / 2) * scale;
                _m.Box(At(0, 3.26f, 1.84f), new Vector3(w + 3.69f, .22f, .2f) * scale, Wood, j * Mathf.Pi / 2);
                for (float x = .42f; x < w; x += 1.17f)
                {
                    _m.Beam(At(x - w / 2, 1.87f, .11f), At(x - w / 2, 3.16f, 1.84f), .22f * scale, Wood, 1);
                    _m.Beam(At(x - w / 2, 0, .1f), At(x - w / 2, 3.14f, .1f), .19f * scale, Wood, 1);
                }
                _m.Box(At(0, 1.27f, .07f), new Vector3(w * .58f, 2.08f, .18f) * scale, Ink, j * Mathf.Pi / 2);
                if (gilded && i == 0)
                    for (int k = -1; k <= 1; k += 2)
                    {
                        _m.Box(At(k * .66f, 1.15f, .23f), new Vector3(1.27f, 2.24f, .11f) * scale,
                            new("b8b2a7"), j * Mathf.Pi / 2);
                        _m.Ball(At(k * .18f, 1.1f, .32f), Vector3.One * (.15f * scale), Gold, 2);
                    }
            }
        }
    }
}
