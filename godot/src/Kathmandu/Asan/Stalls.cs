using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Somewhere to do something: a seller's place for good, or one that customers come to and leave.
/// A seller's also says what is sold there, which is what they call out.</summary>
internal readonly record struct Spot(Vector3 At, float Yaw, Clip Does, bool Keeper, char Trade = ' ', Kit? Kit = null);

/// <summary>Shop rooms behind the pillars and the stalls in front of them.</summary>
internal sealed partial class Tole
{
    internal readonly List<Spot> Spots = [];
    /// <summary>Stalls that are brought crates of vegetables or fruit: their middle, goods towards +z, and how wide they are.</summary>
    internal readonly List<(Transform3D Frame, float Wide, bool Fruit)> Takers = [];
    private readonly List<(Vector3 At, float Size)> _steam = [];
    private readonly List<Vector3> _smoke = [];

    // Spots face local +z turned by yaw. Keepers look out over their goods.
    // v vegetables, m momo, F marigolds, t and w cloth; the rest sell without calling.
    private char _trade = ' ';

    // How far the ground at a point of the local frame is above the frame's own origin.
    private float Rise(float x, float z)
    {
        var at = _c.Frame * new Vector3(x, 0, z);
        return _grade.Height(at) - at.Y;
    }

    /// <summary>Everybody's soles are on the ground where they stand, or on a floor <paramref name="y"/> above the frame.</summary>
    private void Somebody(float x, float z, float yaw, Clip does, bool keeper, float? y = null, Kit? kit = null)
    {
        var at = _c.Frame * new Vector3(x, y ?? Rise(x, z), z);
        var way = _c.Frame.Basis * new Vector3(Sin(yaw), 0, Cos(yaw));
        Spots.Add(new(at, Atan2(way.X, way.Z), does, keeper, keeper ? _trade : ' ', kit));
    }

    /// <summary>Somebody with things to handle, built in front of them on their own axes.</summary>
    private void Worker(float x, float z, float yaw, Clip does, bool keeper, Func<Kit> build, float? y = null)
    {
        Kit? kit = null;
        _c.Within(At(x, y ?? Rise(x, z), z, yaw), () => kit = build());
        Somebody(x, z, yaw, does, keeper, y, kit);
    }

    private void Buyer(Good good, bool low, float x, float z) => Worker(x, z, PI, low ? Clip.ChooseLow : Clip.Choose, false, () => Offered(good, low));
    private void Seller(Good good, bool low, float x, float z) => Worker(x, z, 0, low ? Clip.TendLow : Clip.Tend, true, () => Tended(good, low));
    private void Drinker(float x, float z, float yaw = PI) => Worker(x, z, yaw, Clip.Sip, false, () => new([Thing(Good.Glass, new(Basis.Identity, Station.Glass), Colors.White)], [_c.Frame * new Transform3D(Basis.Identity, Station.Glass)]));

    private void Cook(char kind, float x, float z, float? y = null)
    {
        if (kind == 'm') Worker(x, z, 0, Clip.Steam, true, () =>
        {
            var (s, raw) = (Station.Steamer, Station.Raw);
            Steamer(s.X, s.Y, s.Z, true, Station.Dumpling(0), Station.Dumpling(1));
            _c.Turn(raw, 30, Steel, Stuff.Metal, (.13f, 0), (.165f, .012f), (.17f, .02f), (.16f, .014f), (0, .006f));
            Heap(Good.Momo, raw.X, raw.Y + .008f, raw.Z, .13f, .13f, .06f);
            var lid = new Transform3D(Basis.Identity, s + Vector3.Up * (Station.Tier + Station.Lid));
            Transform3D[] places = [lid, new(Basis.Identity, Station.Dumpling(0)), new(Basis.Identity, Station.Dumpling(1))];
            return new([Thing(Good.Lid, lid, Colors.White), Thing(Good.Momo, places[1], gone: true), Thing(Good.Momo, places[2], gone: true)], [.. places.Select(p => _c.Frame * p)]);
        }, y);
        else if (kind == 'c') Worker(x, z, 0, Clip.Pour, true, () =>
        {
            var (s, t) = (Station.KettleStove, Station.TeaTray);
            Stove(s.X, s.Y, s.Z);
            Glasses(t.X, t.Y, t.Z, 12);
            var home = new Transform3D(Basis.Identity, s + Vector3.Up * (Station.Hob + Station.Bail));
            _steam.Add((_c.Frame * (s + new Vector3(.2f, .42f, 0)), .35f));
            return new([Thing(Good.Kettle, home, Colors.White)], [_c.Frame * home]);
        }, y);
        else Worker(x, z, 0, Clip.Fry, true, () =>
        {
            // A pan of hot oil with rounds of bread turning in it.
            var p = Station.Pan2;
            Stove(p.X, p.Y, p.Z);
            _c.Turn(p + Vector3.Up * Station.Hob, 32, Iron, Stuff.Metal, (.08f, 0), (.17f, .045f), (.225f, .12f), (.235f, .125f), (.225f, .13f), (.21f, .1f));
            _c.Turn(p + Vector3.Up * Station.Oil, 26, new("8a5a1c"), Stuff.Glass, (.214f, 0), (0, .001f));
            for (int i = 0; i < 5; i++)
                _c.Turn(p + new Vector3(.145f * Sin(i * 1.05f - .3f), Station.Oil, .145f * Cos(i * 1.05f - .3f)), 22, Near("c98634", .08f), Stuff.Fruit, (.022f, 0), (.028f, .009f), (.04f, .013f), (.052f, .008f), (.055f, 0));
            _steam.Add((_c.Frame * (p + Vector3.Up * .5f), .7f));
            var grip = new Transform3D(Basis.Identity, Acting.Stir(0));
            return new([Thing(Good.Ladle, grip, Colors.White)], [_c.Frame * grip]);
        }, y);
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
                Board(0, Ground + .33f, .36f, Min(room + .1f, 3.6f), .46f, new[] { 2, 18, 23, 24, 27 }[(int)Abs(front.Origin.X * 3 + slot * 2) % 5], .1f);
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
                        // Room for the customers' table and the keeper's stool.
                        if (row > 0 && x < -w * .22f + .5f && x > -w * .22f - .4f || row == 1 && Abs(x - w * .24f) < .42f) continue;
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
                Keeper(Clip.Watch, w * .24f, -.72f);
                Bench(-w * .22f, trade switch { 's' or 'j' => _c.Pick(Good.Garlic, Good.Ginger), 'g' or 'l' or 'y' => Good.Packet, 'd' => Good.Onion, _ => Good.Lemon });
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
                        if (Abs(x - w * .24f) < .5f || Abs(x + w * .22f) < .5f) continue;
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
                    Keeper(Clip.Polish, w * .24f, -.95f);
                    Bench(-w * .22f, trade == 'z' ? Good.Packet : Good.Bowl);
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
                _c.Box(0, .2f, -1.1f, w - .1f, .1f, 1.7f, Bone, Stuff.Cloth);
                for (int k = 0; k < 4; k++) // Bolts stood in the corner
                    _c.Turn(At(-w / 2 + .16f + k * .13f, .57f, -1.1f + .05f * (k % 2), 0, .06f), 16, Dye(), Stuff.Cloth, _c.Random.Next(4), (.05f, -.32f), (.055f, .32f), (0, .32f));
                // Saris, shawls and kurta sets hung across the opening on both sides of the way in.
                foreach (int s in new[] { -1, 1 })
                    for (int k = 0; k < 2; k++)
                    {
                        float x = s * (w / 2 - .32f - k * .5f);
                        if (trade == 'h') Kurta(x, 2.55f, .1f + k * .03f);
                        else Drape(new(x - .25f, 2.6f, .1f + k * .05f), new(x + .25f, 2.6f, .1f + k * .05f), _c.R(1.35f, 1.9f), null, trade == 'w' ? _c.Pick(0, 1, 6) : _c.Pick(1, 2, 2, 3));
                    }
                for (float x = -w / 2 + 1.2f; x < w / 2 - 1; x += .42f) Drape(new(x - .19f, 2.72f, .2f), new(x + .19f, 2.72f, .2f), _c.R(.45f, .75f));
                Keeper(Clip.Sort, w * .16f, -1.45f);
                Bench(-w * .1f, Good.Fold);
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
                Keeper(Clip.Watch, w * .2f, -1.3f);
                Bench(-w * .16f, Good.Bangle);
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
                Keeper(Clip.Thread, 0, -1.62f);
                Bench(-w * .05f, Good.Incense);
                break;
            case 'm' or 'n' or 'c' or 'i': // Momo, Newari snacks, tea, sweets
                _c.Box(0, 1.5f, back + .06f, w, 2.7f, .04f, _c.Pick(new Color("3f7a78"), new Color("b8a03a"), new Color("8a3a32")), Stuff.Paint);
                foreach (int s in new[] { -1, 1 })
                {
                    _c.Box(s * w * .27f, .58f, -1.5f, w * .36f, .05f, .5f, Fresh, Stuff.Timber);
                    _c.Box(s * w * .27f, .36f, -1.5f, .06f, .42f, .4f, Fresh, Stuff.Timber);
                }
                _c.Shade = .92f;
                _c.Box(0, .16f + Station.Deck / 2, -.33f, w - .5f, Station.Deck, .56f, new("8f9596"), Stuff.Metal);
                Edge(0, -.61f, w - .5f, .16f);
                if (trade == 'm') _c.Within(At(0, .16f, 0), () => Steamer(-w * .3f, Station.Deck, -.32f, false));
                else if (trade != 'c') _c.Within(At(w * .3f, .16f + Station.Deck, -.3f), Snacks);
                Cook(trade is 'm' or 'c' ? trade : 'n', 0, -.99f, .16f);
                foreach (int s in new[] { -1, 1 })
                {
                    if (s > 0 && w < 2) continue;
                    Trestle(s * w * .27f, .1f, .5f, .4f, Station.Deck);
                    Drinker(s * w * .27f, .62f);
                }
                break;
            default: // Stationery, plastic, electrical, shoes: bright stacked packets
                for (int s = 0; s < 5; s++)
                {
                    Shelf(0, .5f + s * .45f, back + .22f, w, .36f);
                    _c.Box(0, .7f + s * .45f, back + .2f, w - .06f, .36f, .28f, Colors.White, Stuff.Paper, 1);
                }
                _c.Shade = .92f;
                _c.Box(w * .15f, .16f + Station.High / 2, -.6f, w * .5f, Station.High, .5f, Fresh, Stuff.Timber, 3);
                Edge(w * .15f, -.83f, w * .5f, .16f);
                for (float x = -w * .06f; x < w * .37f; x += .12f) Lay(Good.Packet, At(x, .16f + Station.High + .03f, -.48f, _c.R(-.1f, .1f)));
                if (trade == 'x')
                    for (int k = 0; k < 9; k++)
                        _c.Turn(new Vector3(-w / 2 + .2f + k * (w - .4f) / 8, 2.2f - _c.R(0, .4f), .1f), 26, Dye(), Stuff.Paint, (.12f, 0), (.16f, .24f), (.17f, .24f), (.15f, .23f));
                Keeper(Clip.Wait, w * .15f, -1.21f);
                Bench(-w * .24f, Good.Packet);
                break;
        }
        _c.Shade = 1;
    }

    private int _shops;

    // Every other shop's keeper is out on an errand, or at the back.
    private void Keeper(Clip does, float x, float z)
    {
        const float floor = .16f;
        bool here = _shops++ % 2 == 0;
        if (does is Clip.Watch or Clip.Polish or Clip.Thread) _c.Within(At(0, floor, 0), () => Seat(x, z, Station.Stool));
        if (does == Clip.Sort) _c.Box(x, floor + Station.High / 2, z + Station.Piles[0].Z, .84f, Station.High, .4f, Bone, Stuff.Cloth);
        if (does == Clip.Sort) Edge(x, z + Station.Lip, .84f, floor);
        if (does is Clip.Sort or Clip.Thread or Clip.Polish) Worker(x, z, 0, does, here, does == Clip.Sort ? Piles : does == Clip.Thread ? Strings : Rubbing, floor);
        else if (here) Somebody(x, z, 0, does, true, floor);
        // Nobody to stand there: no customer may go behind the counter either.
        if (!here && does is Clip.Sort or Clip.Thread or Clip.Polish) Spots.RemoveAt(Spots.Count - 1);
    }

    /// <summary>A table at the shop's threshold with something to choose from.</summary>
    private void Bench(float x, Good good)
    {
        var heap = Station.BuyerHeap(false);
        Trestle(x - heap.X, .56f - heap.Z, .54f, .5f, Station.High);
        Buyer(good, false, x, .56f);
    }

    /// <summary>Two piles of folded shawls, the top one of which goes from one to the other.</summary>
    private Kit Piles()
    {
        for (int s = 0; s < 2; s++)
            for (int k = 0; k < 3; k++) Lay(Good.Fold, new(new Basis(Vector3.Up, _c.R(-.05f, .05f)), Station.Piles[s] + Vector3.Up * (.024f + k * .043f)));
        Transform3D[] places = [.. Station.Piles.Select(p => new Transform3D(Basis.Identity, p + Vector3.Up * (Station.PileHigh + .024f)))];
        return new([Thing(Good.Fold, places[0])], [.. places.Select(p => _c.Frame * p)]);
    }

    /// <summary>A basket of marigold heads, and the garland they are strung on.</summary>
    private Kit Strings()
    {
        var b = Station.Blooms;
        _c.Box(b.X, b.Y / 2, b.Z, .4f, b.Y, .36f, Fresh, Stuff.Timber, 3);
        Basket(b.X, b.Y, b.Z, .16f, .13f);
        Heap(Good.Marigold, b.X, b.Y + .055f, b.Z, .135f, .135f, .06f);
        var top = new Transform3D(Basis.Identity, Acting.String);
        return new([Thing(Good.Strand, top, Colors.White), Thing(Good.Marigold, top, Colors.White, true)], [_c.Frame * top]);
    }

    /// <summary>A brass bowl in one hand and a rag in the other.</summary>
    private Kit Rubbing()
    {
        Transform3D bowl = Acting.Bowl, rag = new(Basis.Identity, Acting.Rub(0));
        return new([Thing(Good.Bowl, bowl), Thing(Good.Rag, rag, new("b9a48a"))], [_c.Frame * bowl, _c.Frame * rag]);
    }

    // A lip along a counter's near side.
    private void Edge(float x, float z, float w, float floor = 0) => _c.Box(x, floor + Station.Edge - .035f, z, w, .07f, .03f, Fresh);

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

    // Bara, sel roti and lakhamari on a steel plate.
    private void Snacks()
    {
        _c.Turn(Vector3.Zero, 28, Steel, Stuff.Metal, (.12f, 0), (.18f, .02f), (.183f, .028f), (.17f, .02f), (.11f, .008f), (0, .008f));
        for (int i = 0; i < 16; i++)
        {
            float a = i * 2.4f, d = .035f * Sqrt(i % 9 + .2f);
            var at = At(Sin(a) * d, .018f + i / 9 * .024f, Cos(a) * d, _c.R(0, 6), _c.R(-.2f, .2f));
            _c.Turn(at, 18, Near(_c.Pick("c98a3a", "b06a26", "dba85c"), .1f), Stuff.Fruit, 0, (.018f, -.006f), (.036f, -.004f), (.041f, .004f), (.034f, .012f), (.016f, .012f), (.012f, .004f));
        }
    }

    private static readonly Good[] Winter =
    [
        Good.Tomato, Good.Potato, Good.Onion, Good.Cauliflower, Good.Cabbage, Good.Radish, Good.Carrot, Good.Greens, Good.Chilli, Good.Garlic,
        Good.Ginger, Good.Eggplant, Good.Bean, Good.Cucumber, Good.Lemon, Good.Coriander, Good.Greens, Good.Greens
    ];

    // What one hand closes on.
    private static readonly Good[] Handy = [Good.Tomato, Good.Potato, Good.Onion, Good.Orange, Good.Carrot, Good.Cucumber, Good.Eggplant, Good.Lemon, Good.Garlic, Good.Radish];

    private static int TagFor(Good crop) => crop switch
    {
        Good.Radish => 15, Good.Potato => 16, Good.Cauliflower => 17, Good.Orange => 18, Good.Banana => 19, Good.Garlic => 20, Good.Ginger => 21,
        Good.Tomato => 22, Good.Greens => 23, _ => -1
    };

    /// <summary>A stall at (x, z), its goods towards the customers on local +z.</summary>
    private void Stall(char kind, float x, float z, float yaw, float w = 2)
    {
        var ground = P2(x, z);
        var frame = new Transform3D(new Basis(Vector3.Up, yaw), ground);
        _c.Level = 1;
        _c.Place(frame);
        if (kind is 'v' or 'f') Takers.Add((frame, w, kind == 'f'));
        _trade = kind switch { 'm' => 'F', 'o' => 'm', _ => kind };
        switch (kind)
        {
            case 'v' or 's' or 'b' or 'm': // On a low platform, the seller on a stool behind
                {
                    Platform(w, _c.Pick(new Color("2f5c8c"), new Color("b8a888"), new Color("6a7a3a"), new Color("8c3a2c")));
                    int n = Math.Max(3, (int)(w / .58f));
                    float step = w / n;
                    float Column(int i) => (i + .5f) * step - w / 2;
                    Good Ware(int i) => kind switch
                    {
                        'v' => Handy[_c.Random.Next(Handy.Length)], 's' => i == 0 ? Good.Garlic : _c.Pick(Good.Ginger, Good.Onion, Good.Lemon), 'b' => Good.Bowl, _ => Good.Marigold
                    };
                    float front = .98f - Station.BuyerHeap(true).Z, back = -.98f + Station.SellerReach(true), sits = Column(1);
                    for (int i = 0; i < n; i++)
                    {
                        float cx = Column(i);
                        if (i == 0 || i == n - 1)
                        {
                            var good = Ware(i);
                            Buyer(good, true, cx + Station.BuyerHeap(true).X, .98f);
                            if (kind == 'v' && TagFor(good) >= 0) Tag(cx + .1f, Station.Low + .26f, front - .16f, TagFor(good));
                        }
                        else Fill(cx, front, step);
                        if (Abs(cx - sits) > .8f) Fill(cx, back, step);
                    }
                    Seat(sits, -.98f, Station.Stool);
                    if (kind is 'v' or 's') Seller(kind == 'v' ? Handy[_c.Random.Next(Handy.Length)] : Good.Ginger, true, sits, -.98f);
                    else
                    {
                        Worker(sits, -.98f, 0, kind == 'b' ? Clip.Polish : Clip.Thread, true, kind == 'b' ? Rubbing : Strings);
                        Fill(Column(n - 1), back, step);
                    }
                    if (kind == 'm')
                    {
                        // Garlands on a rail over the seller's head.
                        foreach (int s in new[] { -1, 1 }) _c.Beam(new(s * w * .5f, 0, -.42f), new(s * w * .5f, 1.95f, -.42f), .045f, .045f, Fresh);
                        _c.Beam(new(-w * .54f, 1.92f, -.42f), new(w * .54f, 1.92f, -.42f), .04f, .04f, Fresh);
                        for (float cx = -w / 2 + .1f; cx < w / 2; cx += .125f)
                            Garland(new(cx, 1.9f, -.4f), new(cx + .05f, 1.9f, -.4f), _c.R(.3f, .42f), .03f, _c.Pick("ee8a12", "ee8a12", "f2bd1e", "c4361a", "ece4d2"));
                    }
                    Solid(frame, new(0, .2f, 0), new(w, .4f, 1));
                    break;

                    void Fill(float cx, float cz, float room)
                    {
                        const float y = Station.Low;
                        float r = Min(.26f, room * .47f);
                        if (kind == 'b')
                        {
                            for (int k = 0; k < 4; k++) Vessel(cx + (k % 2 - .5f) * r * 1.1f, y, cz + (k / 2 - .5f) * r * 1.1f, _c.Random.Next(6), _c.R(.09f, .12f));
                            return;
                        }
                        if (kind == 'm') { Basket(cx, y, cz, r * .94f, .16f); Heap(Good.Marigold, cx, y + .09f, cz, r * .82f, r * .82f, .12f); return; }
                        if (kind == 's')
                        {
                            if (cz > 0) for (int k = 0; k < 4; k++) Cone(cx + (k % 2 - .5f) * .22f, y, cz + (k / 2 - .5f) * .22f, .1f, Powders[_c.Random.Next(Powders.Length)]);
                            else Sack(cx, cz, .2f, .3f, _c.Random.Next(Grains.Length), _c.Random.Next(3) == 0, y);
                            return;
                        }
                        var crop = Winter[_c.Random.Next(Winter.Length)];
                        if (_c.Random.Next(4) == 0) { Crate(cx, y, cz, _c.R(-.05f, .05f), _c.Pick("1f5fa8", "b3261e", "d9a21a", "2f7a46")); Heap(crop, cx, y + .19f, cz, .235f, .155f, .17f); }
                        else { Tray(cx, y, cz, r); Heap(crop, cx, y + .012f, cz, r * .95f, r * .95f, _c.R(.15f, .21f)); }
                        if (_c.Random.Next(3) > 0) Tag(cx + _c.R(-.05f, .05f), y + .27f, cz - .1f, TagFor(crop));
                    }
                }
            case 'f': // A fruit cart on bicycle wheels
                {
                    Cart(w);
                    Good[] fruit = [Good.Orange, Good.Apple, Good.Banana, Good.Lemon];
                    int first = _c.Random.Next(2);
                    foreach (int s in new[] { -1, 1 }) Buyer(fruit[(first + s + 1) % 4 == 2 ? 0 : (first + s + 1) % 4], false, s * w * .31f + Station.BuyerHeap(false).X, .86f);
                    Heap(Good.Banana, 0, .88f, .25f, .14f, .17f, .17f);
                    Seller(fruit[first], false, 0, -.86f);
                    Tag(-w * .31f, 1.09f, .06f, TagFor(fruit[first]));
                    Solid(frame, new(0, .5f, 0), new(w, 1, .98f));
                    break;
                }
            case 'p' or 'u': // Bangles and beads, or things for worship, on a covered table
                {
                    w = Max(w, 1.68f);
                    bool beads = kind == 'p';
                    _c.Box(0, Station.High / 2, 0, w, Station.High, .92f, new(beads ? "5e1430" : "9a1c24"), Stuff.Cloth, 2);
                    Edge(0, -.47f, w);
                    foreach (int s in new[] { -1, 1 }) Buyer(beads ? Good.Bangle : s < 0 ? Good.Incense : Good.Marigold, false, s * w * .27f + Station.BuyerHeap(false).X, .83f);
                    Seller(beads ? Good.Bangle : Good.Incense, false, 0, -.86f);
                    foreach (int s in new[] { -1, 1 }) _c.Beam(new(s * w * .5f, 0, -.49f), new(s * w * .5f, 2.1f, -.49f), .035f, .035f, Fresh);
                    _c.Beam(new(-w / 2, 2.08f, -.49f), new(w / 2, 2.08f, -.49f), .025f, .025f, Fresh);
                    for (float cx = -w / 2 + .06f; cx < w / 2 - .03f; cx += .07f)
                        if (beads) Beads(cx, 2.07f, -.48f, Abs(cx) < .3f ? _c.R(.2f, .28f) : _c.R(.4f, .6f), new Color(_c.Pick("c01824", "c01824", "0f7a3c", "d9a21a", "1c3fa0", "d4d0c8", "e0561c")));
                    if (!beads)
                    {
                        for (float cx = -w / 2 + .1f; cx < w / 2; cx += .16f) if (Abs(cx) > .28f) Garland(new(cx, 2.06f, -.48f), new(cx + .05f, 2.06f, -.48f), _c.R(.3f, .45f), .03f, _c.Pick("ee8a12", "f2bd1e", "ece4d2"));
                        for (int i = 0; i < 6; i++) Diyo(-.05f + i % 2 * .1f, Station.High, .1f + i / 2 * .1f, i % 3 == 0);
                    }
                    Solid(frame, new(0, .45f, 0), new(w, .9f, .95f));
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
                    // The seller folds at a table by the end of the rails.
                    float at = w / 2 + .6f;
                    Trestle(at, -.45f + Station.Piles[0].Z, .8f, .4f, Station.High);
                    Edge(at, -.45f + Station.Lip, .8f);
                    Worker(at, -.45f, 0, Clip.Sort, true, Piles);
                    Somebody(-w * .25f, .84f, PI, Clip.Feel, false);
                    Somebody(w * .25f, .84f, PI, Clip.Feel, false);
                    Solid(frame, new(0, .9f, 0), new(w, 1.8f, .8f));
                    Solid(frame, new(at, .45f, .1f), new(.8f, .9f, .42f));
                    break;
                }
            case 'o' or 'c' or 'n': // Momo, tea, chatamari on a wheeled counter
                {
                    Cart(w);
                    _c.Box(0, .6f, .47f, w, .5f, .02f, _c.Pick(new Color("b3261e"), new Color("1f5fa8"), new Color("d9a21a")), Stuff.Paint);
                    if (kind == 'o')
                    {
                        Steamer(-w * .36f, Station.Deck, -.05f, false);
                        for (int i = 0; i < 3; i++) _c.Turn(new Vector3(w * .4f, .87f, -.2f + i * .09f), 22, i == 1 ? new("4a7a26") : new("a8240f"), Stuff.Paint, (.03f, 0), (.032f, .006f), (.032f, .13f), (.014f, .17f), (.012f, .2f), (0, .204f));
                        _c.Turn(new Vector3(w * .36f, .87f, .22f), 30, Steel, Stuff.Metal, (.1f, 0), (.16f, .02f), (.163f, .027f), (.15f, .02f), (0, .01f));
                        for (int i = 0; i < 9; i++) Lay(Good.Momo, At(w * .36f + .085f * Sin(i * .785f) * Min(i, 1), .9f, .22f + .085f * Cos(i * .785f) * Min(i, 1), i));
                    }
                    else if (kind == 'c')
                    {
                        // Milk simmering in an open pan beside the kettle, and jars of rusks.
                        Stove(w * .3f, Station.Deck, -.2f);
                        _c.Turn(new Vector3(w * .3f, Station.Deck + Station.Hob, -.2f), 32, new("a9adad"), Stuff.Metal, (.13f, 0), (.15f, .02f), (.155f, .15f), (.165f, .154f), (.16f, .16f), (.148f, .15f), (.146f, .11f));
                        _c.Turn(new Vector3(w * .3f, Station.Deck + Station.Hob + .115f, -.2f), 28, new("c08a5a"), Stuff.Fruit, (.147f, 0), (0, .002f));
                        _steam.Add((_c.Frame * new Vector3(w * .3f, 1.35f, -.2f), .8f));
                        for (int i = 0; i < 2; i++) _c.Turn(new Vector3(-w * .4f, .87f, -.05f + i * .2f), 26, new Color(i == 0 ? "e0c89a" : "c98a4a"), Stuff.Glass, (.06f, 0), (.066f, .01f), (.066f, .15f), (.052f, .18f), (.056f, .185f), (.056f, .205f), (0, .21f));
                    }
                    else foreach (int s in new[] { -1, 1 }) _c.Within(At(s * w * .34f, Station.Deck, -.05f), Snacks);
                    Board(0, .6f, .485f, Min(1.7f, w - .1f), .3f, kind == 'o' ? 7 : kind == 'c' ? 8 : 9);
                    Cook(kind == 'o' ? 'm' : kind, 0, -.86f);
                    Drinker(-w * .3f, .86f);
                    Drinker(w * .22f, .86f);
                    Seats(w * .5f + .85f, .5f);
                    Solid(frame, new(0, .5f, 0), new(w, 1, .98f));
                    break;
                }
        }
    }

    // Tea drinkers' bench at the end of a counter, with a drinker already on it.
    private void Seats(float x, float z)
    {
        _c.Box(x, .415f, z, .3f, .05f, 1.2f, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 1 }) _c.Box(x, .2f, z + s * .48f, .24f, .4f, .06f, Fresh);
        Somebody(x, z - .3f, PI / 2, Clip.Rest, true);
    }

    // Planks on blocks under an oilcloth, for goods that are chosen from on one's heels.
    private void Platform(float w, Color dye)
    {
        for (int k = 0; k < 5; k++) _c.Box(0, Station.Low - .025f, -.436f + k * .208f, w, .03f, .198f, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 0, 1 }) _c.Box(s * (w / 2 - .12f), (Station.Low - .04f) / 2, .02f, .11f, Station.Low - .04f, .8f, Old);
        _c.Sheet((u, v) => new((u - .5f) * (w + .02f), Station.Low - .008f + .002f * Sin(u * 23) * Sin(v * 17), .5f - v * 1.04f), 12, 6, new(w, 1), dye, Stuff.Cloth, 7);
        _c.Sheet((u, v) => new((u - .5f) * (w + .02f), Station.Low - .1f + v * .092f, .505f + .012f * Sin(u * 40) * (1 - v)), 24, 2, new(w, .1f), dye, Stuff.Cloth, 7);
    }

    private void Seat(float x, float z, float h = .14f)
    {
        _c.Box(x, h - .025f, z, .34f, .04f, .28f, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 1 }) _c.Box(x + s * .13f, h / 2 - .02f, z, .035f, h - .04f, .26f, Old);
    }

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
}
