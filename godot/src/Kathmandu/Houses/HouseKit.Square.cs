using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

// The houses round the Boudhanath Stupa. Each is put together as BoudhaHouses describes it, not drawn by lot.
internal sealed partial class HouseKit
{
    private readonly SquareHouse? _square;
    // On the left and the right: what stands there, and how far a ledge stops short of that end for each metre it stands out,
    // since the ring turns and the next house's ledge comes towards it.
    private readonly Adjoining[] _beside = [Adjoining.House, Adjoining.House];
    private readonly float[] _turned = [0, 0];

    // Shops round a corner begin this far from it, behind the room of the last one on the front.
    private const float Corner = Room + .1f;
    private const float Overhang = .95f;
    private static readonly Color Pale = new("d8d2c4");

    private HouseKit(HouseParts parts, StreetMesh mesh, SquareHouse house, int number, in BoudhaHouses.Plot at, Vector3 stupa, float pavement)
        : this(parts, mesh, Drawn(house, number), new(stupa.X + at.X, pavement, stupa.Z + at.Z), at.Width, at.Depth, at.Turn, true)
    {
        _square = house;
        _skin = _partySkin = house.Brick ? Skin.Weathered : Skin.Lime;
    }

    /// <summary>One of the houses of the square, its front on the pavement at that height.</summary>
    internal static HouseKit OnSquare(HouseParts parts, StreetMesh mesh, int house, Vector3 stupa, float pavement)
    {
        var kit = new HouseKit(parts, mesh, BoudhaHouses.All[house], house, BoudhaHouses.Stand(house), stupa, pavement);
        foreach (int e in new[] { 0, 1 })
        {
            kit._beside[e] = BoudhaHouses.Next(house, 2 * e - 1);
            kit._turned[e] = BoudhaHouses.Turned(house, 2 * e - 1);
        }
        return kit;
    }

    /// <summary>One of the first houses along the lanes that lead to it. One of its ends is on a street, the other on a back lane.</summary>
    internal static HouseKit OnLane(HouseParts parts, StreetMesh mesh, int house, Vector3 stupa, float pavement)
    {
        var way = BoudhaHouses.Waysides[house];
        var kit = new HouseKit(parts, mesh, way.House, BoudhaHouses.All.Length + house, BoudhaHouses.Stand(way), stupa, pavement);
        int street = (way.Hand + 1) / 2;
        (kit._beside[street], kit._beside[1 - street]) = (Adjoining.Lane, Adjoining.Alley);
        return kit;
    }

    /// <summary>Lays the dark on the paving along the foot of its walls, out from the step in front of its shops. The function
    /// tells how high the paving lies. Where it bends, on the way down from the square, no flat patch would lie on it.</summary>
    internal void Darken(Shades paving, Func<Vector3, float> ground)
    {
        const float step = .34f, ahead = .5f;
        Vector3 On(float x)
        {
            var p = _front.At(x, 0, ahead);
            return p with { Y = ground(p) };
        }
        var (left, middle, right) = (On(-_width / 2), On(0), On(_width / 2));
        if (Abs((left.Y + right.Y) / 2 - middle.Y) > .004f) return;
        var (across, outwards) = ((right - left).Normalized(), _front.Turn.Z);
        var lie = new Basis(across, outwards.Cross(across), outwards);
        var joined = (_beside[0] == Adjoining.House ? Joined.Left : 0) | (_beside[1] == Adjoining.House ? Joined.Right : 0);
        paving.Under(new(lie, middle + lie * new Vector3(0, .003f, (step - _depth) / 2 - ahead)), new(_width / 2, (step + _depth) / 2), .45f, .45f, 0, 42, joined);
    }

    private static CityArchitecture Drawn(SquareHouse h, int number) =>
        new(District.Boudha, h.Brick ? Facade.Brickwork : Facade.Plaster, h.Crest switch { Crest.Tiles or Crest.Mansard => Roof.Tile, Crest.Sheet => Roof.Sheet, _ => Roof.Terrace },
            h.Floors.Length + 1, Math.Clamp(h.Floors[0].Groups.Sum(g => g - '0'), 1, 7), number % 6, 0, h.Storey, h.Wall, h.Frame, 41 + 7 * number)
        {
            Trim = h.Trim, Flank = Flank.Painted, Opening = Opening.Casement
        };

    private void Square(SquareHouse h)
    {
        float half = _width / 2, top = Height;
        Trades(h);
        Body(-half + Behind(0), half - Behind(1), Deck, top, -Skinned, -_depth + Skinned, _plan.Bays, false, true);
        Solid(-half, half, Deck, top, 0, -_depth);
        for (int j = 0; j < h.Floors.Length; j++) Floor(h, j, _front, -half, half, h.Floors[j], true);
        foreach (int e in new[] { 0, 1 })
        {
            if (_beside[e] == Adjoining.House) continue;
            var flank = SideWall(e);
            for (int j = 0; j < h.Floors.Length; j++)
                Floor(h, j, flank, Skinned - _depth / 2, _depth / 2 - Skinned, _beside[e] == Adjoining.Lane ? Fitted(h.Floors[j], _depth - 1.4f) : new(Light.Grille, j % 2 == 0 ? "1" : "11", .9f, 1.15f, .95f), _beside[e] == Adjoining.Lane);
        }
        if (h.Blind) Wall(Back(0, -_depth), -half, half, Deck, top, _wall, _skin, []);
        else Rear(0, _storeys.Count - 1);
        // The board of whoever has the upper floors.
        if (h.Board is { } board) Nameplate(_front, 0, _storeys[1].Y - .03f, .16f, 3, 3 / BoudhaHouses.Lettered, board);
        Roofed(h, top);
        // Black cables along the houses, stapled wherever there was a nail.
        for (int i = 0; i < 4; i++)
            _parts.Cable(_front.At(-half, First + .26f + .045f * i, .06f), _front.At(half, First + .2f + .055f * i, .06f), .05f + .05f * i, HouseParts.Near);
    }

    // How far the body stands behind the skin of a side wall. There is none where the next house stands.
    private float Behind(int e) => _beside[e] == Adjoining.House ? 0 : Skinned;

    private Side SideWall(int e) => e == 0 ? Left(-_width / 2, -_depth / 2) : Right(_width / 2, -_depth / 2);
    // How far along a side wall a place is, so many metres from the front corner.
    private float Along(int e, float d) => e == 0 ? _depth / 2 - d : d - _depth / 2;

    /// <summary>As many of a floor's windows as a shorter wall has room for.</summary>
    private static Windows Fitted(Windows f, float width)
    {
        if (f.Joined) return f with { Groups = new string((char)('0' + Math.Clamp((int)((width - .8f) / f.Wide), 1, 9)), 1) };
        int n = Math.Clamp((int)(width / (f.Wide + .75f)), 1, 9);
        return f with { Groups = new string('1', n) };
    }

    // The ends of something that stands out so far from the front: short of a neighbour that turns towards it, and of an open corner.
    private (float X0, float X1) Reached(float z, float tuck = Tuck) =>
        (-_width / 2 + (_beside[0] == Adjoining.House ? _turned[0] * z : tuck), _width / 2 - (_beside[1] == Adjoining.House ? _turned[1] * z : tuck));

    private static Part Fitting(Light light) => light switch
    {
        Light.Leaves => Part.Pair,
        Light.Framed => Part.Framed,
        Light.Fan => Part.Fan,
        Light.Twin => Part.Twin,
        Light.Arched => Part.Arched,
        Light.Band => Part.Pane,
        Light.Ajar => Part.Leaves,
        Light.Grille => Part.Grille,
        _ => Part.Slider
    };

    // Where the windows that belong together stand on a wall between x0 and x1: the middle, the width, how many.
    private static List<(float X, float W, int N)> Grouped(Windows f, float x0, float x1)
    {
        var groups = new List<(float, float, int)>();
        float margin = f.Margin(x1 - x0), x = x0;
        foreach (char g in f.Groups)
        {
            int n = g - '0';
            float w = n * f.Wide + (n - 1) * f.Gap;
            groups.Add((x + margin + w / 2, w, n));
            x += w + 2 * margin;
        }
        return groups;
    }

    // A storey of wall between x0 and x1, its windows and what is fixed about them.
    private void Floor(SquareHouse h, int j, in Side side, float x0, float x1, Windows f, bool dressed)
    {
        var s = _storeys[j];
        var groups = Grouped(f, x0, x1);
        var holes = new List<(float, float, Hole[])>();
        foreach (var (at, w, n) in groups)
            if (f.Light == Light.Band) holes.Add((at, w, [new(s.Y + f.Sill, f.High, Part.Pane, n)]));
            else if (f.Light != Light.Gallery)
                for (int i = 0; i < n; i++) holes.Add((at - w / 2 + (i + .5f) * f.Wide + i * f.Gap, f.Wide, [new(s.Y + f.Sill, f.High, Fitting(f.Light))]));
        Wall(side, x0, x1, Foot(j), s.Top, _wall, _skin, holes.ToArray(), h.Crest is Crest.Tiles or Crest.Sheet && j == h.Floors.Length - 1 ? 1.72f : 1.88f);
        if (!dressed) return;
        if (f.Light == Light.Gallery) foreach (var (at, w, n) in groups) Gallery(side, at, w, n, f, s.Y);
        bool front = side.Origin == _front.Origin;
        var (a, b) = front ? Reached(.1f) : (x0, x1);
        if (j > 0) Line(h, side, s.Y, a, b, front);
        if (j == 0 && h.Course == Course.Tiles)
        {
            var (l, r) = front ? Reached(.85f) : (x0, x1);
            Put(Part.Skirt, side, (l + r) / 2, s.Y + .02f, 0, r - l, .3f, .85f, new(h.Tiles), _trim);
        }
        if (h.Course == Course.Cloth)
            foreach (var (at, w, _) in groups)
                for (int i = 0, n = (int)Round(w + .3f); i < n; i++)
                    Put(Part.Valance, side, at + ((i + .5f) / n - .5f) * (w + .3f), s.Y + f.Sill + f.High + .16f, .01f, (w + .3f) / n, .36f, 1, _trim, _trim);
        if (h.Posts is { } round)
            foreach (var (at, w, _) in groups)
                foreach (int e in new[] { -1, 1 })
                    Put(Part.Column, side, at + e * (w / 2 + .09f), s.Y + s.High / 2 - .02f, .1f, .16f, s.High - .16f, .16f, new(round), new(round));
        if (h.Dress.HasFlag(Finery.Arches) && j == h.Floors.Length - 1)
            foreach (var (at, w, _) in groups) Put(Part.Lunette, side, at, s.Y + f.Sill + f.High + .1f, 0, f.Wide, .34f, 1, Pale, _frame);
        if (h.Dress.HasFlag(Finery.Swags))
            foreach (var (at, _, _) in groups) Put(Part.Swag, side, at, s.Y + f.Sill + f.High + (f.Light == Light.Framed ? .3f : .24f), 0, f.Wide + .1f, .16f, 1, _trim, _trim, HouseParts.Near);
        if (h.Dress.HasFlag(Finery.Pilasters))
        {
            var at = groups.Select((g, i) => i == 0 ? a + .2f : (groups[i - 1].X + groups[i - 1].W / 2 + g.X - g.W / 2) / 2).Append(b - .2f);
            foreach (float p in at) Put(Part.Pilaster, side, p, s.Y + s.High / 2 + .03f, 0, .34f, s.High - .14f, 1, _trim, _trim);
        }
        if (h.Dress.HasFlag(Finery.Pots))
            foreach (var (at, w, _) in groups.Where((_, i) => (2 * j + i) % 3 != 1))
            {
                Block(side, at - w / 2, at + w / 2, s.Y + f.Sill - .14f, s.Y + f.Sill - .1f, 0, .34f, Iron, Skin.Enamel, HouseParts.Near);
                for (int i = 0, n = (int)Round(w / .75f); i < n; i++) Put(Part.Pots, side, at + ((i + .5f) / n - .5f) * w, s.Y + f.Sill - .1f, .19f, .68f, .68f, .68f, Clay, Garment(), HouseParts.Near);
            }
        if (h.Dress.HasFlag(Finery.Balconies))
            foreach (var (at, w, n) in groups)
            {
                if (n > 1 && groups.Count > 2) continue;
                float l = at - w / 2 - .22f, r = at + w / 2 + .22f;
                Block(side, l, r, s.Y + .3f, s.Y + .4f, -.02f, .55f, _trim, Skin.Plaster);
                Railing(side.Shift(0, s.Y + .4f, 0), l + .03f, r - .03f, .53f, Part.Bars, _plan.Detail % 2 == 0 ? Iron : Pale, true, .78f);
            }
    }

    // What runs along the front between two floors.
    private void Line(SquareHouse h, in Side side, float y, float a, float b, bool front)
    {
        float w = b - a, mid = (a + b) / 2;
        switch (h.Course)
        {
            case Course.Belt:
                Put(Part.Belt, side, mid, y, 0, w, 1, 1, _trim, _trim);
                break;
            case Course.Tiles:
                var (l, r) = front ? Reached(.5f) : (a, b);
                Put(Part.Skirt, side, (l + r) / 2, y + .02f, 0, r - l, .2f, .5f, new(h.Tiles), _trim);
                break;
            case Course.Carved:
                Block(side, a, b, y - .12f, y + .08f, -.02f, .07f, _trim, Skin.Carved);
                Block(side, a, b, y + .08f, y + .13f, -.02f, .12f, _frame, Skin.Timber);
                for (int i = 0, n = (int)Round(w / .52f); i < n; i++)
                {
                    float x = a + (i + .5f) * w / n;
                    Block(side, x - .05f, x + .05f, y - .23f, y - .12f, -.02f, .15f, _frame, Skin.Timber, HouseParts.Near);
                }
                break;
        }
    }

    // A row of lights in a timber case that stands out from the wall on brackets, tiles over it.
    private void Gallery(in Side side, float x, float w, int lights, Windows f, float y)
    {
        const float proud = .34f;
        float low = y + f.Sill, high = low + f.High, l = x - w / 2, r = x + w / 2;
        var face = side.Shift(0, 0, proud);
        for (int i = 0; i < lights; i++)
            Put(Part.Bay, face, l + (i + .5f) * f.Wide, (low + high) / 2, 0, f.Wide, f.High, 1, _wall, _frame, seed: _random.NextSingle());
        Block(side, l - .07f, l, low, high, -.02f, proud + .03f, _frame, Skin.Timber);
        Block(side, r, r + .07f, low, high, -.02f, proud + .03f, _frame, Skin.Timber);
        Block(side, l - .13f, r + .13f, low - .15f, low, -.02f, proud + .08f, _frame, Skin.Carved);
        Block(side, l - .13f, r + .13f, high, high + .13f, -.02f, proud + .08f, _frame, Skin.Carved);
        Strips(side, l - .25f, r + .25f, high + .25f, 0, .2f, proud + .3f, new(_square!.Tiles));
        for (int i = 0; i <= lights; i++)
            Put(Part.Strut, side, l + .06f + i * (w - .12f) / lights, low - .15f, 0, .1f, .34f, proud, _frame, _frame, HouseParts.Near);
    }

    // ---- The ground floor ----

    private void Trades(SquareHouse h)
    {
        if (h.Shops[0].Trade == Storefront.Hall) { Hall(); return; }
        float half = _width / 2;
        var floor = new Color("8f897d");
        var step = new Color("8b8478");
        Solid(-half, half, -.1f, First, 0, -_depth);
        bool Traded(int e) => _beside[e] == Adjoining.Lane && h.Side.Length > 0;
        float Cut(int e) => Traded(e) ? Room : Behind(e);
        Body(-half + Cut(0), half - Cut(1), -.1f, Deck, -Room, -_depth + Skinned, 0, false, false, new Color("a79a84"), Skin.Room);
        foreach (int e in new[] { 0, 1 })
        {
            // The pier at the end. Behind it stands the wall of the last shop's room.
            void Pier(float a, float b, float z0, float z1) => Block(_front, e == 0 ? -half + a : half - b, e == 0 ? -half + b : half - a, -.6f, Head, z0, z1, _wall, _skin, HouseParts.Always);
            Pier(0, .3f, _beside[e] == Adjoining.House ? -Room : -Skinned, 0);
            if (_beside[e] != Adjoining.House) Pier(Skinned, .3f, -Room, -Skinned);
        }
        Block(_front, -half, half, Head, Deck, -Skinned, 0, _wall, _skin, HouseParts.Always, .8f);
        Block(_front, -half + Behind(0), half - Behind(1), Head, Deck, -Room, -Skinned, _wall, _skin, HouseParts.Always, .75f);
        Block(_front, Tuck - half, half - Tuck, -.9f, .14f, -Room - Tuck, .05f, floor, Skin.Floor, shade: .85f);
        Block(_front, -half, half, -.9f, .02f, .05f, .34f, step, Skin.Floor);
        GroundBackOnly();
        Row(h, _front, -half + .3f, half - .3f, h.Shops, true);
        foreach (int e in new[] { 0, 1 })
        {
            if (_beside[e] == Adjoining.House) continue;
            var flank = SideWall(e);
            void Piece(float d0, float d1, float y0, float y1, float z0, float z1, Color paint, Skin skin, float shade = 1)
            {
                float a = Along(e, d0), b = Along(e, d1);
                Block(flank, Min(a, b), Max(a, b), y0, y1, z0, z1, paint, skin, HouseParts.Always, shade);
            }
            if (Traded(e))
            {
                float end = _depth - .32f;
                Piece(Skinned, Corner, -.1f, Deck, -Skinned, 0, _wall, _skin);
                Piece(Room, Corner, -.1f, Head, -Room, -Skinned, _wall, _skin, .8f);
                Piece(end, _depth - Skinned, -.1f, Head, -Room, 0, _wall, _skin);
                Piece(Corner, _depth - Skinned, Head, Deck, -Skinned, 0, _wall, _skin, .8f);
                Piece(Room, _depth - Skinned, Head, Deck, -Room, -Skinned, _wall, _skin, .75f);
                Piece(Corner, end, -.9f, .14f, -Room - Tuck, .05f, floor, Skin.Floor, .85f);
                Piece(Corner, end, -.9f, .02f, .05f, .34f, step, Skin.Floor);
                Row(h, flank, Min(Along(e, Corner), Along(e, end)), Max(Along(e, Corner), Along(e, end)), h.Side, false);
                continue;
            }
            float door = Along(e, _depth * .66f), light = Along(e, _depth * .3f);
            (float, float, Hole[])[] holes = [(door, 1, [new(.1f, 2.2f, Part.HouseDoor)]), (light, .9f, [new(1.25f, 1.05f, Part.Grille)])];
            Wall(flank, Skinned - _depth / 2, _depth / 2 - Skinned, -.1f, Deck, _wall, _skin, door < light ? holes : [holes[1], holes[0]]);
        }
    }

    // The bays of a ground floor from left to right: shops, and the doors and stairs between them.
    private void Row(SquareHouse h, in Side side, float x0, float x1, Storefront[] shops, bool front)
    {
        const float pier = .24f, narrow = 1.02f;
        int small = shops.Count(s => s.Narrow);
        float wide = (x1 - x0 - small * narrow - (shops.Length - 1) * pier) / Math.Max(1, shops.Length - small), x = x0;
        bool carved = h.Course == Course.Carved;
        for (int i = 0; i < shops.Length; i++)
        {
            var shop = shops[i];
            float w = shop.Narrow ? narrow : wide;
            if (i > 0)
            {
                Block(side, x, x + pier, .14f, Head, -Room, 0, _wall, _skin, shade: .9f);
                if (carved) Put(Part.Post, side, x + pier / 2, .02f, .14f, .15f, Head - .02f, .15f, _frame, _frame);
                x += pier;
            }
            Trader(h, side, x + w / 2, w, shop);
            x += w;
        }
        if (!carved) return;
        foreach (float at in new[] { x0 - .14f, x1 + .14f }) if (front) Put(Part.Post, side, at, .02f, .14f, .15f, Head - .02f, .15f, _frame, _frame);
        Block(side, front ? Reached(.2f).X0 : x0, front ? Reached(.2f).X1 : x1, Head - .012f, Head + .16f, -.02f, .2f, _frame, Skin.Carved);
    }

    private void Trader(SquareHouse h, in Side side, float x, float w, Storefront shop)
    {
        const float low = .14f;
        float high = Head - low, mid = low + high / 2;
        switch (shop.Trade)
        {
            case Storefront.Stair:
                Put(Part.Stair, side, x, mid, -.12f, w, high, 1, _wall, _frame);
                // The meters hang over it, their cables going up the wall, unless a window is in the way.
                if (side.Origin == _front.Origin && Grouped(h.Floors[0], -_width / 2, _width / 2).All(g => Abs(g.X - x) > g.W / 2 + .45f))
                    Put(Part.Meters, side, x, 2.72f, 0, 1, 1, 1, Iron, Iron, HouseParts.Near);
                return;
            case Storefront.Door:
                Put(Part.HouseDoor, side, x, mid, -.1f, w - .02f, high, 1, _wall, _frame.Lerp(new("4a3226"), .5f));
                return;
            case Storefront.Shut:
                Put(Part.Roller, side, x, mid, 0, w, high, 1, Shutter(), Iron);
                return;
        }
        Fit(side, x, w, shop.Trade, Shutter());
        Fronts[^1] = Fronts[^1] with { Outside = h.Course == Course.Carved ? .22f : 0, Awning = shop.Canopy != Canopy.None };
        if (shop.Canopy == Canopy.Sheet)
            Put(Part.Lean, side, x, 2.42f, .02f, w + .16f, .3f, 1.15f, SheetPaint(), Iron);
        else if (shop.Canopy != Canopy.None)
        {
            var (first, second) = Stripes(shop.Canopy);
            Put(Part.Awning, side, x, 2.36f, .02f, w + .12f, .36f, 1.2f, first, second);
        }
        // The board hangs over the awning, or under the tiles that run over the shops.
        bool eaved = h.Course == Course.Tiles;
        float wide = Min(w + .1f, eaved ? 2.4f : 3.3f), tall = shop.Sign == Storefront.Own ? Math.Clamp(wide / 7.2f, .38f, .48f) : wide / BoudhaHouses.Lettered;
        Nameplate(side, x, (eaved ? 2.64f : 2.83f) + tall / 2, .24f, wide, tall, shop.Sign == Storefront.Own ? -1 - shop.Trade : shop.Sign);
    }

    private static (Color First, Color Second) Stripes(Canopy canopy) => canopy switch
    {
        Canopy.Red => (new("a8352b"), new("e6dfcd")),
        Canopy.Blue => (new("2f5f92"), new("e2e3de")),
        Canopy.Green => (new("33704a"), new("e4dfcc")),
        Canopy.Grey => (new("72787c"), new("b9b9b2")),
        Canopy.Orange => (new("cf6a22"), new("e0a655")),
        _ => (new("d3c39c"), new("e9e1cc"))
    };

    // A board of the square's own, or, below zero, one of the city's.
    private void Nameplate(in Side side, float x, float y, float z, float w, float h, int sign)
    {
        var rim = Pick(new Color("2b2a2c"), new("6d6f70"), new("5b1e1b"), new("1f3d5c"));
        var p = side.At(x, y, z);
        if (sign >= 0) _parts.Add(Part.Notice, p, new(w, h, 1), side.Turn, rim, rim, HouseParts.Street, sign);
        else if (-1 - sign < Trading.City) _mesh.Board(p, side.Turn.GetEuler().Y, new(w, h, .1f), rim, -1 - sign);
        else _parts.Add(Part.Sign, p, new(w, h, 1), side.Turn, rim, rim, HouseParts.Street, -1 - sign - Trading.City);
    }

    // ---- The roofs ----

    private void Roofed(SquareHouse h, float top)
    {
        var tile = new Color(h.Tiles);
        float half = _width / 2, front = 0;
        switch (h.Crest)
        {
            case Crest.Mansard:
                Steep(h, tile, top);
                return;
            case Crest.Sheet:
                Tin(tile, top);
                return;
            case Crest.Tiles:
                Eaves(h, tile, top);
                front = -1.5f;
                break;
            case Crest.Balusters:
            {
                var (a, b) = Reached(.4f, 0);
                Put(Part.Cornice, _front, (a + b) / 2, top - .06f, 0, b - a, 1, 1, _trim, _trim);
                var line = _front.Shift(0, top + .26f, 0);
                foreach (int e in new[] { -1, 0, 1 })
                {
                    float x = e * (half - .22f);
                    Block(line, x - .2f, x + .2f, 0, .98f, -.32f, .05f, _wall, _skin, HouseParts.Always);
                    Block(line, x - .25f, x + .25f, .98f, 1.07f, -.37f, .1f, _trim, Skin.Plaster);
                    if (e == 1) break;
                    Railing(line, x + .2f, x + half - .42f, -.08f, Part.Balusters, _trim, false, .86f);
                }
                break;
            }
            default:
            {
                Block(_front, -half, half, top, top + .88f, -.16f, 0, _wall, _skin, HouseParts.Always);
                var (a, b) = Reached(.08f, 0);
                Block(_front, a, b, top + .88f, top + .97f, -.22f, .07f, _trim, Skin.Plaster, HouseParts.Always);
                if (h.Course is Course.Belt or Course.Carved) Put(Part.Belt, _front, (a + b) / 2, top + .02f, 0, b - a, 1, 1, _trim, _trim);
                break;
            }
        }
        // The terrace: a slab, low walls at its sides and back.
        Block(_front, -half + .02f, half - .02f, top - .03f, top + .1f, -_depth + .02f, Min(front, -.02f), new("9a8f80"), Skin.Floor, HouseParts.Always);
        foreach (int e in new[] { -1, 1 }) Block(_front, e < 0 ? -half : half - .12f, e < 0 ? -half + .12f : half, top, top + .72f, -_depth, front - .16f, _wall, _skin, HouseParts.Always);
        Block(_front, -half + .12f, half - .12f, top, top + .72f, -_depth, -_depth + .12f, _wall, _skin, HouseParts.Always);
        Household(h, top + .1f, front - .2f);
    }

    // Tiles over the front and over a side on a lane, struts under them, the terrace's front wall behind the ridge.
    private void Eaves(SquareHouse h, Color tile, float top)
    {
        const float run = 2.3f, rise = .82f, back = run - Overhang;
        float half = _width / 2, eave = top - .2f, ridge = eave + rise;
        float End(int e) => _beside[e] switch { Adjoining.House => half - _turned[e] * Overhang, Adjoining.Alley => half + .1f, _ => half - back };
        float x0 = -End(0), x1 = End(1);
        Strips(_front, x0, x1, eave, -back, rise, run, tile);
        Block(_front, -half + .02f, half - .02f, top, ridge - .06f, -back - .14f, -back - .02f, _wall, _skin, HouseParts.Always);
        Block(_front, x0, x1, ridge - .05f, ridge + .07f, -back - .16f, -back + .06f, tile, Skin.Ceramic, HouseParts.Always);
        foreach (int e in new[] { 0, 1 })
        {
            if (_beside[e] != Adjoining.Lane)
            {
                float x = (e == 0 ? x0 : x1) + (e == 0 ? .05f : -.05f);
                Put(Part.Cheek, _front, x, top - .06f, -back, .08f, ridge - top - .06f, back + .2f, _frame, _frame, HouseParts.Street, 1, Skin.Timber);
                continue;
            }
            var flank = SideWall(e);
            var turn = e == 0 ? _front.Turn * new Basis(Vector3.Up, -PI / 2) : _front.Turn;
            _parts.Add(Part.PentCorner, _front.At(e == 0 ? -half + back : half - back, eave, -back), new(run, rise, run), turn, tile, _frame, HouseParts.Street, _seed);
            float a = Along(e, back), b = Along(e, _depth + .1f);
            Strips(flank, Min(a, b), Max(a, b), eave, -back, rise, run, tile);
            Block(flank, Min(a, b), Max(a, b), ridge - .05f, ridge + .07f, -back - .16f, -back + .06f, tile, Skin.Ceramic, HouseParts.Always);
            Put(Part.Cheek, flank, b + (e == 0 ? .05f : -.05f), top - .06f, -back, .08f, ridge - top - .06f, back + .2f, _frame, _frame, HouseParts.Street, 1, Skin.Timber);
            if (h.Dress.HasFlag(Finery.Struts)) Props(flank, -_depth / 2 + .3f, _depth / 2 - .3f, top);
        }
        if (h.Dress.HasFlag(Finery.Struts)) Props(_front, -half + .2f, half - .2f, top);
    }

    // Struts from the wall out to the eave.
    private void Props(in Side side, float x0, float x1, float top)
    {
        int n = Math.Max(2, (int)Round((x1 - x0) / 1.45f));
        for (int i = 0; i <= n; i++) Put(Part.Strut, side, x0 + (x1 - x0) * i / n, top - .3f, .02f, .13f, .78f, .74f, _frame, _frame);
    }

    private void Strips(in Side side, float x0, float x1, float eave, float z, float rise, float run, Color tile)
    {
        int n = Math.Max(1, (int)Round((x1 - x0) / 1.35f));
        for (int i = 0; i < n; i++) Put(Part.Pent, side, x0 + (i + .5f) * (x1 - x0) / n, eave, z, (x1 - x0) / n, rise, run, tile, _frame);
    }

    // Two tiled slopes with windows standing in the front one.
    private void Steep(SquareHouse h, Color tile, float top)
    {
        const float over = .6f, rise = 2.15f;
        float half = _width / 2, ridge = Min(3.3f, _depth * .45f), run = ridge + over, eave = top - .12f, slope = rise / run;
        var (x0, x1) = Reached(over, -.1f);
        Strips(_front, x0, x1, eave, -ridge, rise, run, tile);
        var back = Back(0, -_depth);
        Strips(back, -x1, -x0, eave, ridge - _depth, rise, _depth - ridge + .3f, tile);
        Block(_front, x0, x1, eave + rise - .05f, eave + rise + .1f, -ridge - .13f, -ridge + .13f, tile, Skin.Ceramic, HouseParts.Always);
        foreach (int e in new[] { -1, 1 })
        {
            float x = e * (half - .07f);
            Put(Part.Cheek, _front, x, top - .02f, -ridge, .1f, rise - .24f, ridge + .1f, _wall, _wall, HouseParts.Always, 1, _skin);
            Put(Part.Cheek, back, -x, top - .02f, ridge - _depth, .1f, rise - .24f, _depth - ridge, _wall, _wall, HouseParts.Always, 1, _skin);
        }
        Put(Part.Cornice, _front, (x0 + x1) / 2, top - .5f, 0, x1 - x0, .6f, .6f, _trim, _trim);
        int n = _width > 6.5f ? 2 : 1;
        for (int i = 0; i < n; i++)
            Put(Part.Dormer, _front, (i - (n - 1) * .5f) * _width * .46f, eave + slope * (over + .8f) - .06f, -.8f, 1.45f, 1.3f, 2.3f, tile, _frame, seed: _random.NextSingle());
        if (h.Dress.HasFlag(Finery.Struts)) Props(_front, -half + .2f, half - .2f, top + .06f);
        if (h.Aloft.HasFlag(Aloft.Flags)) Strung(eave + rise, -ridge, 1.9f);
    }

    // Rusty sheets on a low house.
    private void Tin(Color sheet, float top)
    {
        const float over = .8f, rise = 1.05f;
        float half = _width / 2, ridge = _depth * .5f, run = ridge + over, eave = top - .12f;
        var (x0, x1) = Reached(over, -.15f);
        var back = Back(0, -_depth);
        foreach (var (side, a, b) in new[] { (_front, x0, x1), (back, -x1, -x0) })
        {
            float length = Sqrt(run * run + rise * rise);
            var turn = side.Turn * new Basis(Vector3.Right, Atan2(rise, run));
            for (int i = 0; i < 3; i++)
            {
                float x = a + (i + .5f) * (b - a) / 3;
                var p = side.At(x, eave + rise / 2 + .014f * i, over - run / 2);
                _parts.Add(Part.Block, p, new((b - a) / 3 + .04f, .035f, length), turn, i == 1 ? sheet.Lerp(new("7d5a45"), .35f) : sheet, sheet, HouseParts.Always, _seed + i * .21f, 1, Skin.Sheet);
            }
            for (int i = 0, n = (int)Round((b - a) / 1.1f); i <= n; i++)
            {
                float x = a + .08f + i * (b - a - .16f) / n;
                Put(Part.Strut, side, x, top - .02f, .02f, .08f, .5f, .62f, _frame.Lerp(new("4a3226"), .7f), _frame, HouseParts.Near);
            }
        }
        foreach (int e in new[] { -1, 1 })
        {
            float x = e * (half - .07f);
            Put(Part.Cheek, _front, x, top - .02f, -ridge, .1f, rise - .16f, ridge + .1f, _wall, _wall, HouseParts.Always, 1, _skin);
            Put(Part.Cheek, back, -x, top - .02f, ridge - _depth, .1f, rise - .16f, _depth - ridge + .1f, _wall, _wall, HouseParts.Always, 1, _skin);
        }
    }

    // Prayer flags from a pole down to both front corners of the roof.
    private void Strung(float y, float z, float high)
    {
        float half = _width / 2 - .3f, lean = _plan.Detail % 2 == 0 ? .16f : -.12f;
        var top = _front.At(lean * _width, y + high, z);
        Block(_front, lean * _width - .025f, lean * _width + .025f, y - .3f, y + high + .1f, z - .025f, z + .025f, Iron, Skin.Enamel);
        foreach (int e in new[] { -1, 1 })
        {
            var foot = _front.At(e * half, y + .35f, z + .1f);
            var along = foot - top;
            _parts.Add(Part.Pennants, (top + foot) / 2, new(along.Length(), .3f + .1f * (e + 1), 1), new(along.Normalized(), Vector3.Up, along.Cross(Vector3.Up).Normalized()), Pale, Iron, HouseParts.Street, _seed);
        }
    }

    // What the people of the house keep on their terrace. y is its floor, z its front edge.
    private void Household(SquareHouse h, float y, float z)
    {
        float half = _width / 2;
        int turn = _plan.Detail % 2 == 0 ? -1 : 1;
        var kept = h.Aloft;
        if (h.Dress.HasFlag(Finery.Attic))
        {
            // Two more rooms, set back, under a roof of their own.
            float w = _width * .66f, x = turn * (half - w / 2 - .3f), face = z - 1.9f, deep = _depth + face - .5f;
            Block(_front, x - w / 2, x + w / 2, y - .02f, y + 2.35f, face - deep, face, _wall.Lerp(Pale, .35f), _skin, HouseParts.Always);
            Solid(x - w / 2, x + w / 2, y, y + 2.35f, face, face - deep);
            int n = Math.Max(2, (int)(w / 1.15f));
            for (int i = 0; i < n; i++) Put(Part.Pane, _front, x + ((i + .5f) / n - .5f) * (w - .7f), y + 1.35f, face + .14f, (w - .7f) / n, 1.35f, 1, _wall, _frame, seed: _random.NextSingle());
            Put(Part.Hip, _front, x, y + 2.35f + .42f, face - deep / 2, w + 1, .84f, deep + 1, new(h.Tiles), _frame, HouseParts.Always, 1, Skin.Roof);
        }
        if (kept.HasFlag(Aloft.Umbrellas))
            for (int i = 0, n = Math.Max(1, (int)(_width / 2.9f)); i < n; i++)
                Put(Part.Umbrella, _front, ((i + .5f) / n - .5f) * (_width - .4f), y, z - 1.35f - .5f * (i % 2), 2.6f, 2.42f + .1f * (i % 3), 2.6f, new(h.Umbrella.First), new(h.Umbrella.Second), HouseParts.Street);
        if (kept.HasFlag(Aloft.Shed))
            Put(Part.Canopy, _front, -turn * half * .3f, y + 1.25f, z - 2.4f, _width * .56f, 2.5f, 2.9f, SheetPaint(), Iron, HouseParts.Always);
        if (kept.HasFlag(Aloft.Plants))
            for (int i = 0, n = Math.Max(2, (int)(_width / 1.9f)); i < n; i++)
            {
                float x = ((i + .5f) / n - .5f) * (_width - .8f);
                if (i % 3 == 2 && h.Crest != Crest.Tiles) Put(Part.Vine, _front, x, y + .78f, .02f, 1, 1, 1, Clay, Clay);
                else Put(Part.Pots, _front, x, h.Crest == Crest.Parapet ? y + .87f : y, h.Crest == Crest.Parapet ? -.08f : z - .25f, 1.15f, 1.15f, h.Crest == Crest.Parapet ? .62f : 1.15f, Clay, Garment());
            }
        if (kept.HasFlag(Aloft.Tank)) Tanks(_front, -turn * half * .5f, y, -_depth + 1.2f, 1.15f);
        if (kept.HasFlag(Aloft.Panels)) Put(Part.Heater, _front, turn * half * .35f, y, z - 1.6f, 1, 1, 1, new("d8dadb"), Iron, HouseParts.Street);
        if (kept.HasFlag(Aloft.Washing)) Put(Part.Washing, _front, turn * half * .3f, y + 1.95f, z - .7f, 1.25f, 1, 1, Garment(), Garment(), HouseParts.Street);
        if (kept.HasFlag(Aloft.Dish)) Put(Part.Dish, _front, -turn * half * .55f, y, z - .9f, 1.2f, 1.2f, 1.2f, new("d9d9d4"), Iron, HouseParts.Street);
        if (kept.HasFlag(Aloft.Flags)) Strung(y + .6f, z - .4f, 2.9f);
    }
}
