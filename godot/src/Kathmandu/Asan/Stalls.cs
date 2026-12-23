using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What somebody does at a spot. Keepers stay, customers come and go.</summary>
internal enum Act
{
    Walk, Weigh, Sell, Call, Bag, Show, Thread, Fry, Steam, Pour, Bargain, Browse, Pick, Sip, Try, Pray, Offer, Rest, Unload, Read, Photo
}

/// <summary>Somewhere to do something. A seller's also says what is sold there, which is what they call out.</summary>
internal readonly record struct Spot(Vector3 At, float Yaw, Act Act, bool Keeper, char Trade = ' ');

/// <summary>Shop rooms behind the pillars and the stalls in front of them.</summary>
internal sealed partial class Tole
{
    internal readonly List<Spot> Spots = [];
    private readonly List<(Vector3 At, float Size)> _steam = [];
    private readonly List<Vector3> _smoke = [];

    // Spots face local +z turned by yaw. Keepers look out over their goods.
    // v vegetables, m momo, F marigolds, t and w cloth; the rest sell without calling.
    private char _trade = ' ';

    private void Somebody(float x, float z, float yaw, Act act, bool keeper, float y = 0)
    {
        var at = _c.Frame * new Vector3(x, y, z);
        var way = _c.Frame.Basis * new Vector3(Sin(yaw), 0, Cos(yaw));
        Spots.Add(new(at, Atan2(way.X, way.Z), act, keeper, keeper ? _trade : ' '));
    }

    private void Solid(Transform3D frame, Vector3 centre, Vector3 size, bool wall = true)
    {
        var at = frame * centre;
        float yaw = frame.Basis.GetEuler().Y;
        Plan.Solids.Add((at, new(size.X / 2, size.Z / 2), yaw));
        if (wall) _street.Wall(at, size, yaw);
    }

    private void Shops(Transform3D front, float w, string? trades, int sign, Style style)
    {
        if (string.IsNullOrEmpty(trades)) return;
        float bay = w / trades.Length;
        for (int i = 0; i <= trades.Length; i++)
        {
            _c.Level = 0;
            _c.Place(front);
            float x = Math.Clamp(i * bay, .14f, w - .14f);
            if (style == Style.Newar)
            {
                // Twin carved posts on stone feet under a bracket.
                _c.Box(x, .09f, -.1f, .32f, .2f, .34f, new("7b7265"), Stuff.Stone);
                _c.Beam(new(x, .19f, -.1f), new(x, Ground - .3f, -.1f), .19f, .19f, Sal, Stuff.Timber, 2);
                _c.Box(x, Ground - .28f, -.1f, .9f, .16f, .2f, Sal, Stuff.Timber, 2);
            }
            else _c.Box(x, Ground / 2, -.12f, .3f, Ground, .3f, new("b8a68c"), Stuff.Plaster);
        }
        for (int i = 0; i < trades.Length; i++)
        {
            char trade = trades[i];
            int slot = i;
            _c.Level = 1;
            _c.Place(front * new Transform3D(Basis.Identity, new((i + .5f) * bay, 0, 0)));
            float room = bay - .34f;
            if (trade == '-')
            {
                // Not open yet: the roller is down.
                _c.Level = 0;
                _c.Box(0, Ground / 2 - .1f, -.08f, room, Ground - .35f, .05f, _c.Pick(new Color("4c6b73"), new Color("6b6f58"), new Color("7a4434")), Stuff.Shutter);
                _c.Box(0, .1f, -.03f, room, .09f, .07f, Iron, Stuff.Metal);
                continue;
            }
            // Roller box, fascia board and a bulb.
            _c.Level = 0;
            _c.Box(0, Ground - .27f, -.18f, room, .3f, .26f, Iron, Stuff.Shutter);
            int board = trade switch
            {
                's' => 1, 'g' => 0, 'b' => 11, 'B' => 3, 't' => 4, 'w' => 14, 'p' => 5, 'u' => 6, 'k' => 16, 'm' => 7, 'c' => 8, 'n' => 9, 'i' => 10,
                'l' => 12, 'd' => 13, 'e' => 19, 'h' => 20, 'j' => 17, 'q' => 15, 'x' => 31, 'z' => 26, 'r' => 22, 'o' => 28, 'a' => 21, _ => 30
            };
            if (sign >= 0 && slot == 0) board = sign;
            Board(0, Ground + .33f, .36f, Min(room + .1f, 3.6f), .46f, board, .1f);
            foreach (int s in new[] { -1, 1 }) _c.Beam(new(s * room * .4f, Ground + .1f, 0), new(s * room * .4f, Ground + .14f, .34f), .03f, .03f, Iron, Stuff.Metal);
            _c.Level = 1;
            _c.Beam(new(.2f, Ground - .02f, -1), new(.2f, 2.45f, -1), .008f, .008f, Soot, Stuff.Paint);
            _bulbs.Add(_c.Frame * new Vector3(.2f, 2.15f, .45f));
            _c.Turn(new Vector3(.2f, 2.34f, -1), 8, new("ffd9a0"), Stuff.Glow, (0, 0), (.035f, .035f), (.02f, .09f), (.016f, .12f));
            Room(trade, room);
        }
    }

    private void Shelf(float x, float y, float z, float w, float d = .3f) => _c.Box(x, y, z, w, .03f, d, Fresh, Stuff.Timber);

    // One trade's room: goods on the back wall, a counter or a platform, more hung in the opening.
    private void Room(char trade, float w)
    {
        const float back = -2.2f;
        _c.Shade = .62f;
        _trade = trade;
        switch (trade)
        {
            case 's' or 'g' or 'r' or 'j' or 'd' or 'l' or 'y': // Spices, groceries, dal and rice, herbs, dried fish, tea, ghee
                for (int s = 0; s < 4; s++)
                {
                    Shelf(0, .75f + s * .46f, back + .2f, w);
                    if (trade is 'g' or 'l' or 'y')
                        _c.Box(0, .95f + s * .46f, back + .19f, w - .1f, .34f, .2f, Colors.White, Stuff.Paper, 1);
                    else
                        for (float x = -w / 2 + .16f; x < w / 2 - .1f; x += .24f)
                        {
                            _c.Turn(new Vector3(x, .77f + s * .46f, back + .22f), 9, new(Powders[_c.Random.Next(Powders.Length)]), Stuff.Grain, (.085f, 0), (.09f, .22f), (0, .23f));
                            _c.Turn(new Vector3(x, 1f + s * .46f, back + .22f), 9, _c.Pick(new Color("b32a22"), Steel, new Color("d9b030")), Stuff.Paint, (.092f, 0), (.09f, .045f), (0, .05f));
                        }
                }
                // Stepped bins and sacks to the edge of the platform.
                for (int row = 0; row < 3; row++)
                    for (float x = -w / 2 + .3f; x < w / 2 - .2f; x += .5f)
                    {
                        _c.Shade = .62f + row * .16f;
                        int g = trade == 'd' ? _c.Pick(2, 5, 7, 12) : trade == 'l' ? _c.Pick(5, 12) : _c.Random.Next(Grains.Length);
                        Sack(x + _c.R(-.04f, .04f), -1.15f + row * .5f, .22f, .62f - row * .16f, g, row == 1, .16f);
                        if (_c.Random.Next(3) == 0) Tag(x, .16f + .84f - row * .16f, -1.05f + row * .5f);
                    }
                _c.Shade = .9f;
                if (trade is 's' or 'j')
                    for (float x = -w / 2 + .25f; x < w / 2; x += .34f)
                        for (int k = 0; k < 9; k++) // Strings of chillies, garlic and dried cheese
                            _c.Blob(Tumbled(new(x + _c.R(-.02f, .02f), 2.5f - k * .075f, -.16f)), new(.03f, .042f, .03f), 6, 4, .2f,
                                Near(((int)(x * 9) & 1) == 0 ? "9c1c12" : "e6dcc6", .1f));
                Somebody(w * .22f, -1.62f, 0, trade == 'l' ? Act.Bag : Act.Weigh, true, .16f);
                Balance(w * .22f - .5f, .8f, -1.1f);
                Buyers(w, .62f, trade == 's' ? Act.Bargain : Act.Browse);
                break;
            case 'b' or 'B' or 'k' or 'z': // Brass and copper, kitchenware, tools
                {
                    Color? metal = trade == 'k' ? new Color("bfc3c6") : null;
                    for (int s = 0; s < 4; s++)
                    {
                        Shelf(0, .55f + s * .52f, back + .28f, w, .42f);
                        for (float x = -w / 2 + .2f; x < w / 2 - .12f; x += .33f)
                            Vessel(x, .57f + s * .52f, back + .28f, _c.Random.Next(6), _c.R(.13f, .17f), metal);
                    }
                    _c.Shade = .9f;
                    for (float x = -w / 2 + .24f; x < w / 2 - .1f; x += .44f)
                    {
                        Vessel(x, .16f, -1.05f + _c.R(-.1f, .1f), _c.Pick(0, 2, 3), _c.R(.2f, .27f), metal);
                        Vessel(x + .1f, .16f, -.42f + _c.R(-.08f, .08f), _c.Pick(0, 0, 1, 2, 4), _c.R(.18f, .27f), metal);
                    }
                    for (float x = -w / 2 + .2f; x < w / 2; x += .31f)
                    {
                        float y = 2.42f - _c.R(0, .35f);
                        _c.Beam(new(x, 2.7f, -.12f), new(x, y, -.12f), .006f, .006f, Iron, Stuff.Paint);
                        if (_c.Random.Next(2) == 0) _c.Turn(new Transform3D(new Basis(Vector3.Right, PI / 2), new(x, y - .16f, -.12f)), 14, metal ?? Brass, Stuff.Metal, 1, (0, 0), (.13f, .01f), (.16f, .05f), (.15f, .05f));
                        else Vessel(x, y - .2f, -.12f, 5, .15f, metal);
                    }
                    Somebody(-w * .22f, -1.45f, 0, Act.Call, true, .16f);
                    Buyers(w, .5f, Act.Browse);
                    break;
                }
            case 't' or 'w' or 'h' or 'o': // Cloth, shawls, caps, wool
                for (int s = 0; s < 5; s++)
                {
                    Shelf(0, .5f + s * .42f, back + .22f, w, .4f);
                    for (float x = -w / 2 + .14f; x < w / 2 - .08f; x += .2f)
                        for (int k = 0; k < 3; k++) // Folded lengths, spine outwards
                            _c.Box(x, .575f + s * .42f + k * .1f, back + .25f, .185f, .09f, .34f, Dye(), Stuff.Cloth, _c.Random.Next(4));
                }
                _c.Shade = .92f;
                _c.Box(0, .32f, -.95f, w - .1f, .34f, 1.3f, Bone, Stuff.Cloth);
                for (int k = 0; k < 7; k++)
                    _c.Turn(At(-w / 2 + .35f + k * (w - .6f) / 6, .56f, -.62f, _c.R(-.2f, .2f), PI / 2), 10, Dye(), Stuff.Cloth, _c.Random.Next(4), (.065f, -.32f), (.07f, .32f), (0, .32f));
                // Saris, shawls and kurta sets hung across the opening on both sides of the way in.
                foreach (int s in new[] { -1, 1 })
                    for (int k = 0; k < 2; k++)
                    {
                        float x = s * (w / 2 - .32f - k * .5f);
                        if (trade == 'h') Kurta(x, 2.55f, .1f + k * .03f);
                        else Drape(new(x - .25f, 2.6f, .1f + k * .05f), new(x + .25f, 2.6f, .1f + k * .05f), _c.R(1.35f, 1.9f), null, trade == 'w' ? _c.Pick(0, 1, 6) : _c.Pick(1, 2, 2, 3));
                    }
                for (float x = -w / 2 + 1.2f; x < w / 2 - 1; x += .42f) Drape(new(x - .19f, 2.72f, .2f), new(x + .19f, 2.72f, .2f), _c.R(.45f, .75f));
                Somebody(.1f, -1.35f, 0, Act.Show, true, .16f);
                Buyers(w * .5f, .52f, Act.Browse);
                break;
            case 'p': // Pote beads and bangles
                _c.Box(0, 1.45f, back + .08f, w, 2.5f, .05f, new("5e1430"), Stuff.Cloth);
                for (int s = 0; s < 3; s++)
                    for (float x = -w / 2 + .1f; x < w / 2; x += .085f)
                        Beads(x, 2.62f - s * .68f, back + .16f, _c.R(.5f, .66f), new Color(_c.Pick("c01824", "0f7a3c", "d9a21a", "1c3fa0", "d4d0c8", "7a1c7c", "e0561c", "12151c")));
                _c.Shade = .92f;
                _c.Box(0, .42f, -.62f, w, .52f, .8f, new("8c1f3f"), Stuff.Cloth);
                for (float x = -w / 2 + .15f; x < w / 2 - .08f; x += .17f) // Bangles stacked on rods
                    _c.Turn(At(x, .78f, -.72f, 0, PI / 2), 12, new Color(_c.Pick("c01824", "0f7a3c", "d9a21a", "b01c78", "1c5fa0")), Stuff.Fruit, 3, (.036f, -.13f), (.036f, .13f), (.029f, .13f), (.029f, -.13f));
                for (int k = 0; k < 5; k++) Beads(-w / 2 + .2f + k * w / 5, 2.55f, -.1f, _c.R(.6f, 1.05f), new Color(_c.Pick("c01824", "0f7a3c", "d9a21a")), .09f);
                Somebody(w * .16f, -1.3f, 0, Act.Thread, true, .3f);
                Buyers(w * .7f, .42f, Act.Try);
                break;
            case 'u': // Things for worship
                for (int s = 0; s < 3; s++)
                {
                    Shelf(0, .85f + s * .55f, back + .22f, w, .36f);
                    for (float x = -w / 2 + .18f; x < w / 2 - .1f; x += .27f) Vessel(x, .87f + s * .55f, back + .22f, _c.Pick(1, 4, 5), _c.R(.1f, .15f));
                }
                _c.Shade = .92f;
                _c.Box(0, .38f, -.7f, w, .44f, 1, new("a3232c"), Stuff.Cloth, 2);
                TikaTray(-w * .3f, .61f, -.5f);
                TikaTray(w * .3f, .61f, -.62f);
                for (int i = 0; i < 10; i++) _c.Box(At(-w * .1f + i % 5 * .1f, .63f + i / 5 * .03f, -.52f, _c.R(-.1f, .1f)), new(.07f, .025f, .24f), Dye(), Stuff.Paper);
                Incense(w * .05f, .6f, -.28f);
                for (float x = -w / 2 + .16f; x < w / 2; x += .2f) Garland(new(x, 2.65f, .06f), new(x + .02f, 1.95f - _c.R(0, .3f), .06f), 0, .03f, _c.Pick("ee8a12", "f2bd1e", "e9e2d0", "c4301a"));
                Somebody(0, -1.42f, 0, Act.Bag, true, .16f);
                Buyers(w, .5f, Act.Browse);
                break;
            case 'm' or 'n' or 'c' or 'i': // Momo, Newari snacks, tea, sweets
                _c.Box(0, 1.5f, back + .06f, w, 2.7f, .04f, _c.Pick(new Color("3f7a78"), new Color("b8a03a"), new Color("8a3a32")), Stuff.Paint);
                foreach (int s in new[] { -1, 1 })
                {
                    _c.Box(s * w * .27f, .58f, -1.5f, w * .36f, .05f, .5f, Fresh, Stuff.Timber);
                    _c.Box(s * w * .27f, .36f, -1.5f, .06f, .42f, .4f, Fresh, Stuff.Timber);
                }
                _c.Shade = .92f;
                _c.Box(0, .5f, -.32f, w - .5f, .68f, .55f, new("8f9596"), Stuff.Metal);
                if (trade == 'm') { Steamer(-w * .2f, .84f, -.34f); Steamer(w * .14f, .84f, -.34f); }
                else if (trade == 'c') { Stove(-w * .2f, .84f, -.34f); Kettle(-w * .2f, 1.1f, -.34f, 1.3f); Glasses(w * .14f, .84f, -.3f, 11); }
                else SnackPlates(w);
                Somebody(0, -.95f, 0, trade == 'm' ? Act.Steam : trade == 'c' ? Act.Pour : Act.Fry, true, .16f);
                Buyers(w, .48f, Act.Sip);
                break;
            default: // Stationery, plastic, electrical, shoes: bright stacked packets
                for (int s = 0; s < 5; s++)
                {
                    Shelf(0, .5f + s * .45f, back + .22f, w, .36f);
                    _c.Box(0, .7f + s * .45f, back + .2f, w - .06f, .36f, .28f, Colors.White, Stuff.Paper, 1);
                }
                _c.Shade = .92f;
                _c.Box(0, .55f, -.6f, w - .7f, .78f, .5f, Fresh, Stuff.Timber, 3);
                _c.Box(0, .99f, -.6f, w - .7f, .1f, .45f, Colors.White, Stuff.Paper, 1);
                if (trade == 'x')
                    for (int k = 0; k < 9; k++)
                        _c.Turn(new Vector3(-w / 2 + .2f + k * (w - .4f) / 8, 2.2f - _c.R(0, .4f), .1f), 12, Dye(), Stuff.Paint, (.12f, 0), (.16f, .24f), (.17f, .24f), (.15f, .23f));
                Somebody(0, -1.15f, 0, Act.Call, true, .16f);
                Buyers(w, .5f, Act.Browse);
                break;
        }
        _c.Shade = 1;
    }

    private void Buyers(float w, float z, Act act)
    {
        Somebody(-w * .24f, z, PI, act, false);
        if (w > 2) Somebody(w * .28f, z + .06f, PI, _c.Pick(act, Act.Browse, Act.Bargain), false);
    }

    private void Kurta(float x, float y, float z)
    {
        var dye = Dye();
        int p = _c.Pick(1, 2, 3);
        _c.Beam(new(x - .2f, y, z), new(x + .2f, y, z), .02f, .02f, Fresh);
        _c.Beam(new(x, y, z), new(x, y + .14f, z), .008f, .008f, Iron, Stuff.Metal);
        // Shoulders, waist and flared hem, with sleeves.
        foreach (float side in new[] { .035f, -.035f })
            _c.Sheet((u, v) =>
            {
                float t = 1 - v, half = t < .08f ? .1f + t * 1.5f : t < .45f ? .22f - (t - .08f) * .1f : .183f + (t - .45f) * .2f;
                float s = side > 0 ? u - .5f : .5f - u;
                return new(x + s * 2 * half, y - .02f - t * 1.12f, z + side * (.5f + t) + .012f * Sin(u * 14) * t);
            }, 8, 6, new(.5f, 1.12f), dye, Stuff.Cloth, 20 + p);
        foreach (int s in new[] { -1, 1 })
        {
            Span<Vector3> sleeve = [new(x + s * .17f, y - .06f, z), new(x + s * .26f, y - .3f, z), new(x + s * .27f, y - .56f, z)];
            _c.Tube(sleeve, .05f, 7, dye, Stuff.Cloth, p);
        }
    }

    private void TikaTray(float x, float y, float z)
    {
        string[] reds = ["c4121a", "e0601a", "e8b41c", "c41c6c", "7a1220", "e8e0d2"];
        for (int i = 0; i < 6; i++) Cone(x + (i % 3 - 1) * .2f, y, z + (i / 3 - .5f) * .2f, .085f, reds[i], 1.25f);
    }

    private void SnackPlates(float w)
    {
        // Bara, sel roti, samosa and lakhamari on steel plates beside a pan of hot oil.
        Stove(-w * .3f, .84f, -.34f);
        _c.Turn(new Vector3(-w * .3f, 1.1f, -.34f), 18, Iron, Stuff.Metal, (.1f, 0), (.24f, .06f), (.3f, .13f), (.31f, .13f), (.27f, .09f), (0, .085f));
        for (int i = 0; i < 6; i++)
            _c.Turn(At(-w * .3f + .15f * Cos(i * 1.05f), 1.19f, -.34f + .15f * Sin(i * 1.05f)), 10, new("c98634"), Stuff.Fruit, 0, (.03f, 0), (.05f, .008f), (.03f, .018f), (.018f, .01f));
        _steam.Add((_c.Frame * new Vector3(-w * .3f, 1.35f, -.34f), .7f));
        for (int k = 0; k < 3; k++)
        {
            float x = w * (.02f + k * .15f);
            _c.Turn(new Vector3(x, .85f, -.3f), 14, Steel, Stuff.Metal, (.12f, 0), (.18f, .02f), (.18f, .03f), (.11f, .012f), (0, .012f));
            for (int i = 0; i < 14; i++)
                _c.Blob(Tumbled(new(x + _c.R(-.1f, .1f), .89f + _c.R(0, .09f), -.3f + _c.R(-.1f, .1f))), new(.035f, .02f, .035f), 6, 4, .15f, Near(_c.Pick("c98a3a", "b06a26", "dba85c"), .1f));
        }
    }

    private static readonly Crop[] Winter =
    [
        Crop.Tomato, Crop.Potato, Crop.Onion, Crop.Cauliflower, Crop.Cabbage, Crop.Radish, Crop.Carrot, Crop.Greens, Crop.Chilli, Crop.Garlic,
        Crop.Ginger, Crop.Eggplant, Crop.Bean, Crop.Cucumber, Crop.Lemon, Crop.Coriander, Crop.Greens, Crop.Greens
    ];

    private static int TagFor(Crop crop) => crop switch
    {
        Crop.Radish => 15, Crop.Potato => 16, Crop.Cauliflower => 17, Crop.Orange => 18, Crop.Banana => 19, Crop.Garlic => 20, Crop.Ginger => 21,
        Crop.Tomato => 22, Crop.Greens => 23, _ => -1
    };

    /// <summary>A stall at (x, z), its goods towards the customers on local +z.</summary>
    private void Stall(char kind, float x, float z, float yaw, float w = 2)
    {
        var ground = P2(x, z);
        var frame = new Transform3D(new Basis(Vector3.Up, yaw), ground);
        _c.Level = 1;
        _c.Place(frame);
        _trade = kind switch { 'm' => 'F', 'o' => 'm', _ => kind };
        switch (kind)
        {
            case 'v': // Vegetables on a sheet, the seller on a low stool behind
                {
                    Ground2(w, 1.25f, _c.Pick(new Color("2f5c8c"), new Color("b8a888"), new Color("6a7a3a"), new Color("8c3a2c")));
                    int n = Math.Max(3, (int)(w / .56f));
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < n; i++)
                        {
                            var crop = Winter[_c.Random.Next(Winter.Length)];
                            float cx = (i + .5f) * w / n - w / 2 + _c.R(-.03f, .03f), cz = .28f - row * .56f + _c.R(-.03f, .03f);
                            float r = Min(.27f, w / n * .48f);
                            if (_c.Random.Next(4) == 0) { Crate(cx, 0, cz, _c.R(-.1f, .1f), _c.Pick("1f5fa8", "b3261e", "d9a21a", "2f7a46")); Heap(crop, cx, .2f, cz, .23f, .16f, .17f); }
                            else { Tray(cx, .02f, cz, r); Heap(crop, cx, .05f, cz, r * .92f, r * .92f, _c.R(.13f, .21f)); }
                            if (_c.Random.Next(3) > 0) Tag(cx + _c.R(-.05f, .05f), .27f, cz + .1f, TagFor(crop));
                        }
                    Balance(w * .5f - .1f, .0f, -.55f);
                    Seat(0, -.95f);
                    Somebody(0, -.95f, 0, _c.Pick(Act.Weigh, Act.Sell, Act.Weigh), true);
                    Somebody(-w * .25f, .82f, PI, Act.Pick, false);
                    Somebody(w * .27f, .86f, PI + .2f, Act.Bargain, false);
                    Solid(frame, new(0, .2f, -.16f), new(w, .4f, 1.5f));
                    break;
                }
            case 'f': // A fruit cart on bicycle wheels
                {
                    Cart(w);
                    Crop[] fruit = [Crop.Orange, Crop.Apple, Crop.Banana, Crop.Orange, Crop.Lemon, Crop.Apple];
                    int n = Math.Max(2, (int)(w / .5f));
                    for (int i = 0; i < n; i++)
                        for (int row = 0; row < 2; row++)
                        {
                            float cx = (i + .5f) * w / n - w / 2, cz = .24f - row * .46f;
                            var crop = fruit[(i + row * 2) % fruit.Length];
                            Heap(crop, cx, .88f, cz, w / n * .5f, .23f, .2f);
                            if (row == 0) Tag(cx, 1.03f, cz + .2f, TagFor(crop));
                        }
                    Balance(w * .5f - .14f, .88f, 0, PI / 2);
                    Somebody(0, -.82f, 0, _c.Pick(Act.Call, Act.Bag), true);
                    Somebody(-w * .2f, .82f, PI, Act.Browse, false);
                    Somebody(w * .3f, .86f, PI - .2f, Act.Bargain, false);
                    Solid(frame, new(0, .5f, 0), new(w, 1, .98f));
                    break;
                }
            case 's': // Spices and dal in sacks, with cones of powder on a board
                {
                    for (int row = 0; row < 2; row++)
                        for (float cx = -w / 2 + .26f; cx < w / 2 - .1f; cx += .5f)
                        {
                            Sack(cx + _c.R(-.03f, .03f), .26f - row * .5f, .22f, .34f + row * .16f, _c.Random.Next(Grains.Length), _c.Random.Next(3) == 0);
                            if (_c.Random.Next(3) == 0) Tag(cx, .62f + row * .16f, .3f - row * .5f);
                        }
                    _c.Box(0, .62f, -.74f, w, .06f, .42f, Fresh, Stuff.Timber);
                    _c.Box(0, .3f, -.74f, w - .2f, .6f, .3f, Fresh, Stuff.Timber, 3);
                    for (float cx = -w / 2 + .16f; cx < w / 2 - .1f; cx += .24f) Cone(cx, .65f, -.7f, .1f, Powders[_c.Random.Next(Powders.Length)]);
                    Balance(w * .5f + .12f, 0, -.7f);
                    Somebody(0, -1.28f, 0, Act.Weigh, true);
                    Somebody(-w * .22f, .86f, PI, Act.Bargain, false);
                    Somebody(w * .25f, .84f, PI, Act.Browse, false);
                    Solid(frame, new(0, .3f, -.2f), new(w, .6f, 1.4f));
                    break;
                }
            case 'm': // Marigolds: baskets of heads, garlands on a rail, a seller stringing more
                {
                    Ground2(w, 1.1f, new("7a1c2c"));
                    foreach (int s in new[] { -1, 1 }) _c.Beam(new(s * w * .5f, 0, -.42f), new(s * w * .5f, 1.75f, -.42f), .045f, .045f, Fresh);
                    _c.Beam(new(-w * .54f, 1.72f, -.42f), new(w * .54f, 1.72f, -.42f), .04f, .04f, Fresh);
                    for (float cx = -w / 2 + .1f; cx < w / 2; cx += .125f)
                        Garland(new(cx, 1.7f, -.4f), new(cx + .05f, 1.7f, -.4f), _c.R(.36f, .58f), .03f, _c.Pick("ee8a12", "ee8a12", "f2bd1e", "c4361a", "ece4d2"));
                    for (int i = 0; i < 4; i++)
                    {
                        float cx = (i - 1.5f) * w / 4;
                        Basket(cx, 0, .16f, .24f, .24f);
                        Flowers(cx, .19f, .16f, .22f, _c.Pick("ee8a12", "f2bd1e", "c4361a", "e9e0cc"));
                    }
                    for (int i = 0; i < 6; i++) Diyo(-w * .4f + i * .12f, .02f, .5f, i % 2 == 0);
                    Seat(0, -.86f);
                    Somebody(0, -.86f, 0, Act.Thread, true);
                    Somebody(-w * .2f, .84f, PI, Act.Pick, false);
                    Somebody(w * .26f, .84f, PI, Act.Browse, false);
                    Solid(frame, new(0, .3f, -.1f), new(w, .6f, 1.3f));
                    break;
                }
            case 'u': // Tika, incense, lamps and offerings on a red cloth
                {
                    _c.Box(0, .24f, 0, w, .48f, .8f, new("9a1c24"), Stuff.Cloth, 2);
                    TikaTray(-w * .28f, .49f, .16f);
                    TikaTray(w * .22f, .49f, .2f);
                    for (int i = 0; i < 9; i++) Diyo(-w * .4f + i * .1f, .49f, -.1f, i % 3 == 0);
                    for (int i = 0; i < 12; i++) _c.Box(At(w * .06f + i % 6 * .085f, .5f + i / 6 * .026f, -.2f, _c.R(-.1f, .1f)), new(.065f, .022f, .22f), Dye(), Stuff.Paper);
                    for (int i = 0; i < 3; i++) Vessel(-w * .42f + i * .19f, .48f, -.27f, _c.Pick(1, 4, 5), .1f);
                    Incense(w * .44f, .48f, -.2f);
                    for (int i = 0; i < 5; i++) _c.Turn(new Vector3(w * .42f, .49f + i * .004f, .1f), 9, new("4c6a2c"), Stuff.Fruit, (0, .003f), (.09f, .012f)); // Leaf plates
                    Tag(0, .56f, .34f, 26);
                    Seat(0, -.78f, .3f);
                    Somebody(0, -.78f, 0, Act.Bag, true, .1f);
                    Somebody(-w * .1f, .78f, PI, Act.Browse, false);
                    Solid(frame, new(0, .3f, -.12f), new(w, .6f, 1.1f));
                    break;
                }
            case 'p': // A bead and bangle stand
                {
                    _c.Box(0, .34f, 0, w, .68f, .62f, new("5e1430"), Stuff.Cloth, 1);
                    foreach (int s in new[] { -1, 1 }) _c.Beam(new(s * w * .49f, 0, -.26f), new(s * w * .49f, 1.86f, -.26f), .035f, .035f, Fresh);
                    for (int r = 0; r < 2; r++) _c.Beam(new(-w / 2, 1.84f - r * .52f, -.26f), new(w / 2, 1.84f - r * .52f, -.26f), .025f, .025f, Fresh);
                    for (int r = 0; r < 2; r++)
                        for (float cx = -w / 2 + .06f; cx < w / 2 - .03f; cx += .07f)
                            Beads(cx, 1.83f - r * .52f, -.25f, _c.R(.38f, .5f), new Color(_c.Pick("c01824", "c01824", "0f7a3c", "d9a21a", "1c3fa0", "d4d0c8", "e0561c")));
                    for (float cx = -w / 2 + .12f; cx < w / 2 - .08f; cx += .155f)
                        for (int r = 0; r < 2; r++)
                            _c.Turn(At(cx, .72f + r * .05f, .18f - r * .2f, 0, PI / 2), 12, new Color(_c.Pick("c01824", "0f7a3c", "d9a21a", "b01c78", "1c5fa0", "dcd6c8")), Stuff.Fruit, 3,
                                (.036f, -.08f), (.036f, .08f), (.03f, .08f), (.03f, -.08f));
                    Tag(w * .3f, .8f, .31f, 30);
                    Seat(-w * .1f, -.72f, .42f);
                    Somebody(-w * .1f, -.72f, 0, Act.Thread, true, .2f);
                    Somebody(-w * .15f, .66f, PI, Act.Try, false);
                    Somebody(w * .3f, .7f, PI + .2f, Act.Browse, false);
                    Solid(frame, new(0, .4f, -.1f), new(w, .8f, .9f));
                    break;
                }
            case 'b': // Brass and copper set out on the flags
                {
                    Ground2(w, 1.1f, new("4a4038"));
                    for (int row = 0; row < 3; row++)
                        for (float cx = -w / 2 + .18f; cx < w / 2 - .1f; cx += .38f)
                            Vessel(cx + _c.R(-.04f, .04f), .02f, .36f - row * .36f, row == 2 ? 0 : _c.Random.Next(6), row == 2 ? .2f : _c.R(.11f, .17f));
                    Seat(0, -.9f, .3f);
                    Somebody(0, -.9f, 0, Act.Call, true, .1f);
                    Somebody(w * .2f, .82f, PI, Act.Pick, false);
                    Solid(frame, new(0, .3f, -.1f), new(w, .6f, 1.3f));
                    break;
                }
            case 't': // Shawls and saris over rails
                {
                    foreach (int s in new[] { -1, 1 })
                    {
                        _c.Beam(new(s * w * .5f, 0, -.3f), new(s * w * .5f, 2.05f, -.3f), .04f, .04f, Steel, Stuff.Metal);
                        _c.Beam(new(s * w * .5f, 0, .3f), new(s * w * .5f, 1.1f, .3f), .04f, .04f, Steel, Stuff.Metal);
                    }
                    _c.Beam(new(-w / 2, 2.05f, -.3f), new(w / 2, 2.05f, -.3f), .03f, .03f, Steel, Stuff.Metal);
                    _c.Beam(new(-w / 2, 1.1f, .3f), new(w / 2, 1.1f, .3f), .03f, .03f, Steel, Stuff.Metal);
                    for (float cx = -w / 2; cx < w / 2 - .2f; cx += .42f)
                    {
                        Drape(new(cx + .02f, 2.06f, -.28f), new(cx + .4f, 2.06f, -.28f), _c.R(1.2f, 1.6f), null, _c.Pick(0, 1, 2, 3, 6));
                        Drape(new(cx + .02f, 1.11f, .32f), new(cx + .4f, 1.11f, .32f), _c.R(.7f, .95f), null, _c.Pick(0, 1, 2, 6));
                    }
                    Tag(w * .3f, 1.16f, .36f);
                    Somebody(0, -.8f, 0, Act.Show, true);
                    Somebody(-w * .2f, .8f, PI, Act.Browse, false);
                    Somebody(w * .28f, .84f, PI, Act.Bargain, false);
                    Solid(frame, new(0, .9f, 0), new(w, 1.8f, .8f));
                    break;
                }
            case 'o' or 'c' or 'n': // Momo, tea, chatamari on a wheeled counter
                {
                    Cart(w);
                    _c.Box(0, .6f, .47f, w, .5f, .02f, _c.Pick(new Color("b3261e"), new Color("1f5fa8"), new Color("d9a21a")), Stuff.Paint);
                    if (kind == 'o')
                    {
                        Steamer(-w * .28f, .87f, -.05f);
                        Steamer(w * .05f, .87f, -.08f);
                        for (int i = 0; i < 9; i++) _c.Blob(At(w * .32f + i % 3 * .07f, .93f + i / 6 * .03f, .1f + i / 3 % 2 * .08f), new(.032f, .026f, .032f), 7, 4, .12f, new("e8dcc4"));
                        _c.Turn(new Vector3(w * .36f, .88f, .14f), 14, Steel, Stuff.Metal, (.1f, 0), (.17f, .02f), (.17f, .028f), (0, .012f));
                        for (int i = 0; i < 3; i++) _c.Turn(new Vector3(w * .2f + i * .09f, .87f, .34f), 8, i == 1 ? new("4a7a26") : new("a8240f"), Stuff.Paint, (.03f, 0), (.032f, .15f), (.012f, .19f), (0, .22f));
                        Board(0, .6f, .485f, Min(1.7f, w - .1f), .3f, 7);
                    }
                    else if (kind == 'c')
                    {
                        Stove(-w * .3f, .87f, 0);
                        Kettle(-w * .3f, 1.13f, 0, 1.4f);
                        Stove(w * .02f, .87f, -.05f);
                        _c.Turn(new Vector3(w * .02f, 1.13f, -.05f), 16, new("a9adad"), Stuff.Metal, (.16f, 0), (.17f, .16f), (.18f, .16f), (.165f, .13f), (0, .13f));
                        _c.Turn(new Vector3(w * .02f, 1.255f, -.05f), 12, new("a9764a"), Stuff.Fruit, (.16f, 0), (0, .004f));
                        _steam.Add((_c.Frame * new Vector3(w * .02f, 1.35f, -.05f), .8f));
                        _steam.Add((_c.Frame * new Vector3(-w * .3f + .3f, 1.45f, 0), .35f));
                        Glasses(w * .33f, .88f, .12f, 13);
                        for (int i = 0; i < 3; i++) _c.Turn(new Vector3(w * .2f + i * .16f, .87f, -.3f), 10, new Color(_c.Pick("e0c89a", "c98a4a")), Stuff.Glass, (.06f, 0), (.065f, .16f), (.05f, .19f), (.05f, .21f), (0, .21f));
                        Board(0, .6f, .485f, Min(1.7f, w - .1f), .3f, 8);
                    }
                    else
                    {
                        SnackPlates(w);
                        _c.Turn(new Vector3(w * .4f, .87f, .22f), 16, Iron, Stuff.Metal, (.2f, 0), (.22f, .02f), (0, .022f));
                        _c.Turn(new Vector3(w * .4f, .893f, .22f), 14, new("e6d3a0"), Stuff.Fruit, (.17f, 0), (.16f, .006f), (0, .008f));
                        Board(0, .6f, .485f, Min(1.7f, w - .1f), .3f, 9);
                    }
                    Somebody(0, -.86f, 0, kind == 'o' ? Act.Steam : kind == 'c' ? Act.Pour : Act.Fry, true);
                    Somebody(-w * .3f, .9f, PI, Act.Sip, false);
                    Somebody(w * .3f, .92f, PI - .3f, Act.Sip, false);
                    Bench(w * .5f + .85f, .5f);
                    Solid(frame, new(0, .5f, 0), new(w, 1, .98f));
                    break;
                }
        }
    }

    // Tea drinkers' bench at the end of a counter, with a drinker already on it.
    private void Bench(float x, float z)
    {
        _c.Box(x, .4f, z, .3f, .05f, 1.2f, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 1 }) _c.Box(x, .2f, z + s * .48f, .24f, .4f, .06f, Fresh);
        Somebody(x, z - .3f, PI / 2, Act.Rest, true, .42f);
        Somebody(x, z + .32f, PI / 2, Act.Rest, true, .42f);
    }

    private void Seat(float x, float z, float h = .14f)
    {
        _c.Box(x, h - .025f, z, .34f, .04f, .28f, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 1 }) _c.Box(x + s * .13f, h / 2 - .02f, z, .035f, h - .04f, .26f, Old);
    }

    private void Ground2(float w, float d, Color dye) =>
        _c.Sheet((u, v) => new((u - .5f) * (w + .2f), .012f + .01f * Sin(u * 13) * Sin(v * 9), (.5f - v) * (d + .1f)), 6, 4, new(w, d), dye, Stuff.Cloth, 7);

    private void Cart(float w)
    {
        _c.Box(0, .84f, 0, w, .06f, .96f, Fresh, Stuff.Timber, 3);
        foreach (float s in new[] { -1f, 1f })
        {
            _c.Box(0, .89f, s * .48f, w, .09f, .03f, Fresh);
            _c.Box(s * w / 2, .89f, 0, .03f, .09f, .96f, Fresh);
            _c.Beam(new(-w * .46f, .62f, s * .4f), new(w * .46f, .62f, s * .4f), .05f, .07f, Fresh);
            foreach (float e in new[] { -.3f, .3f })
            {
                _c.Beam(new(w * e, .32f, s * .4f), new(w * e, .84f, s * .4f), .04f, .04f, Iron, Stuff.Metal);
                Wheel(new(w * e, .32f, s * .47f), .32f);
            }
        }
    }

    private void Wheel(Vector3 at, float r)
    {
        Span<Vector3> rim = stackalloc Vector3[21];
        for (int i = 0; i < 21; i++) rim[i] = at + new Vector3(Cos(Tau * i / 20), Sin(Tau * i / 20), 0) * r;
        _c.Tube(rim, .022f, 6, new("222224"), Stuff.Paint);
        for (int i = 0; i < 10; i++)
            _c.Beam(at, at + new Vector3(Cos(Tau * i / 10), Sin(Tau * i / 10), 0) * r, .006f, .006f, Steel, Stuff.Metal);
        _c.Turn(new Transform3D(new Basis(Vector3.Right, PI / 2), at), 8, Iron, Stuff.Metal, 0, (.035f, -.05f), (.035f, .05f), (0, .05f));
    }

    private void Flowers(float x, float y, float z, float r, string tint)
    {
        _c.Blob(At(x, y, z), new(r * .95f, r * .5f, r * .95f), 10, 5, .06f, new Color(tint).Darkened(.2f));
        _c.Fine(() =>
        {
            for (int i = 0; i < 46; i++)
            {
                float t = (i + .5f) / 46, a = i * 2.39996f, d = Sqrt(t) * r;
                _c.Blob(Tumbled(new(x + Cos(a) * d, y + r * .56f * Sqrt(1 - t * .9f), z + Sin(a) * d)), new(.034f, .024f, .034f), 6, 4, .16f, Near(tint, .13f));
            }
        });
    }
}
