using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Houses;

internal sealed partial class HouseKit
{
    /// <summary>Boards for the shops of the ground floor, by their number in Trading. None: people live there.</summary>
    internal int[] Signs { get; set; } = [];
    private const float Room = 1.8f, Head = 2.62f;

    // The finished side walls take the outer skin's thickness. Where a neighbour stands there are none.
    private float Thick(int side) => (side < 0 ? LeftCover : RightCover) > First ? 0 : Skinned;

    private void GroundBody(bool shopped)
    {
        float half = _width / 2;
        Solid(-half, half, -.1f, First, 0, -_depth);
        if (Signs.Length > 0 && !shopped) { ShopRow(); return; }
        var stone = new Color("8d8578");
        if (shopped)
        {
            // Piers and a header beam frame the trader's display.
            Body(-half, half, -.1f, Deck, 0, -_depth, 0, false, false);
            foreach (int e in new[] { -1, 1 })
                Block(_front, e < 0 ? -half : half - .26f, e < 0 ? -half + .26f : half, -.6f, 3.04f, 0, .15f, _wall, _skin, shade: 1.7f);
            GroundBack(false);
            return;
        }
        Body(-half + Thick(-1), half - Thick(1), -.1f, Deck, -Skinned, -_depth + Skinned, 0, false, false);
        bool villa = _plan.Style == Facade.Villa, newar = _plan.Style == Facade.Lattice;
        if (_street || villa)
        {
            int n = Math.Max(2, (int)Round(_width / 2.9f));
            int door = _random.Next(n);
            var holes = Columns(-half, half, n, .6f, 1.55f, i => i == door ? new(.12f, 2.35f, Part.HouseDoor) :
                newar ? new(1, .95f, Part.Lattice) : new(.95f, 1.4f, villa ? Sash(true) : Part.Grille));
            holes[door].W = Min(1.2f, _width / n * .8f);
            Wall(_front, -half, half, -.1f, Deck, _wall, _skin, holes, 1.6f);
            if (!villa) Block(_front, holes[door].X - 1, holes[door].X + 1, -.8f, .1f, 0, .42f, stone, Skin.Stone);
            if (villa) Porch(holes[door].X);
            else if (Chance(4)) Parked(holes[(door + 1) % n].X);
        }
        else
        {
            var holes = Columns(-half, half, 2, .4f, 1.1f, i => i == _plan.Detail % 2 ? new(.1f, 2.15f, Part.HouseDoor) : new(1, 1.2f, newar ? Part.Lattice : Part.Casement));
            Wall(_front, -half, half, -.1f, Deck, _wall, _skin, holes, 1.8f);
            Block(_front, holes[_plan.Detail % 2].X - .8f, holes[_plan.Detail % 2].X + .8f, -.8f, .08f, 0, .4f, stone, Skin.Stone);
        }
        GroundBack(true);
    }

    private void GroundBack(bool sides)
    {
        float half = _width / 2, deep = _depth;
        var back = Back(0, -deep);
        var paint = _plan.Flank == Flank.Raw ? Raw : _wall;
        var skin = _plan.Flank == Flank.Raw ? Skin.Brick : _skin;
        int door = _plan.Detail % 2;
        // With a dressed front the body runs to the rear line. The skin stands on it there.
        var side = sides ? back : back.Shift(0, 0, Skinned);
        Wall(side, -half, half, -.1f, Deck, paint, skin, Columns(-half, half, 2, .4f, 1.1f, i => i == door ? new(.1f, 2.1f, Part.HouseDoor) : new(1.1f, 1.1f, Part.Casement)));
        foreach (int e in new[] { -1, 1 })
        {
            if (!sides || Thick(e) == 0) continue;
            var flank = e < 0 ? Left(-half, -deep / 2) : Right(half, -deep / 2);
            bool corner = _plan.Flank != Flank.Raw || (e < 0 ? LeftOpen : RightOpen);
            Wall(flank, Skinned - deep / 2, deep / 2 - Skinned, -.1f, Deck, _party, _partySkin, corner ? Columns(-deep / 2, deep / 2, 2, .3f, 1.1f, _ => new(1.05f, 1.2f, Part.Casement)) : []);
        }
    }

    private bool StairLeft => _plan.Detail / 3 % 2 == 0;
    private float StairWidth => Min(2.24f, _width * .34f);

    // Shops between posts: some shuttered, some glazed, some open to the back wall. A dark stair goes up beside them.
    private void ShopRow()
    {
        float half = _width / 2;
        var floor = new Color("8f897d");
        var post = _plan.Style is Facade.Curtain ? new Color("6f7274") : _plan.Style == Facade.Frame ? Cement : Chance(3) ? _trim : _wall;
        var postSkin = _plan.Style == Facade.Frame ? Skin.Concrete : _plan.Style == Facade.Curtain ? Skin.Ceramic : _skin;
        float left = half - Thick(-1), right = half - Thick(1);
        Body(-left, right, -.1f, Deck, -Room, -_depth + Skinned, 0, false, false, new Color("a79a84"), Skin.Room);
        // Posts and side walls, the header over the shops and the raised floor with its step.
        foreach (int e in new[] { -1, 1 })
        {
            bool open = Thick(e) > 0;
            Block(_front, e < 0 ? -half : half - .3f, e < 0 ? .3f - half : half, -.6f, Head, open ? -Skinned : -Room, 0, post, postSkin, HouseParts.Always);
            if (!open) continue;
            Block(_front, e < 0 ? -left : half - .3f, e < 0 ? .3f - half : right, -.6f, Head, -Room, -Skinned, post, postSkin, HouseParts.Always);
            var flank = e < 0 ? Left(-half, -_depth / 2) : Right(half, -_depth / 2);
            Wall(flank, Skinned - _depth / 2, _depth / 2 - Skinned, -.1f, Deck, _party, _partySkin,
                (e < 0 ? LeftOpen : RightOpen) ? Columns(-_depth / 2 + .6f, _depth / 2 - .6f, 2, .3f, 1.1f, _ => new(1.05f, 1.2f, Part.Grille)) : []);
        }
        Block(_front, -half, half, Head, Deck, -Skinned, 0, post, postSkin, HouseParts.Always, .75f);
        Block(_front, -left, right, Head, Deck, -Room, -Skinned, post, postSkin, HouseParts.Always, .75f);
        Block(_front, Tuck - half, half - Tuck, -.9f, .14f, -Room - Tuck, .05f, floor, Skin.Floor, shade: .85f);
        Block(_front, -half, half, -.9f, .02f, .05f, .34f, new("7f786c"), Skin.Stone);
        GroundBackOnly();

        float a = -half + .24f, b = half - .24f;
        bool stair = _width > 4.6f;
        if (stair)
        {
            float x = StairLeft ? a + .5f : b - .5f;
            if (Chance(3)) Put(Part.HouseDoor, _front, x, .14f + 1.2f, -.1f, 1, 2.4f, 1, _wall, new("4d5a60"));
            else Put(Part.Stair, _front, x, .14f + (Head - .14f) / 2, -.12f, 1, Head - .14f, 1, _wall, _frame);
            Put(Part.Meters, _front, StairLeft ? -half + .5f : half - .5f, 2.66f, 0, .8f, .8f, .8f, Iron, Iron, HouseParts.Near);
            if (StairLeft) a += 1; else b -= 1;
            float line = StairLeft ? a : b;
            Block(_front, line - .1f, line + .1f, .14f, Head, -Room, 0, post, postSkin, shade: .85f);
            if (StairLeft) a += .1f; else b -= .1f;
        }
        int n = Math.Clamp((int)Round((b - a) / 3), 1, 4);
        float w = (b - a) / n;
        for (int i = 0; i < n; i++)
        {
            float x = a + (i + .5f) * w, wide = w - (n > 1 ? .22f : 0);
            if (i > 0) Block(_front, a + i * w - .11f, a + i * w + .11f, .14f, Head, -Room, 0, post, postSkin, shade: .85f);
            int slot = Signs[i % Signs.Length];
            Shop(x, wide, i == 0 || !Chance(3), slot);
            Signboard(x, wide, slot, i);
        }
        if (Chance(5)) Parked(R(a + 1, b - 1));
    }

    private void GroundBackOnly()
    {
        float half = _width / 2;
        var paint = _plan.Flank == Flank.Raw ? Raw : _wall;
        Wall(Back(0, -_depth), -half, half, -.1f, Deck, paint, _plan.Flank == Flank.Raw ? Skin.Brick : _skin,
            Columns(-half, half, 2, .4f, 1.1f, i => i == _plan.Detail % 2 ? new(.1f, 2.1f, Part.HouseDoor) : new(1.1f, 1.1f, Part.Casement)));
    }

    private Color Shutter() => Pick(new Color("35566b"), new("3f6b52"), new("7c7f80"), new("7a3b32"), new("a49a83"), new("4c6f86"), new("58616a"), new("8a6b3c"));

    private void Shop(float x, float w, bool open, int slot)
    {
        const float low = .14f;
        float high = Head - low, mid = low + high / 2;
        var paint = Shutter();
        if (!open)
        {
            Put(Part.Roller, _front, x, mid, 0, w, high, 1, paint, Iron);
            return;
        }
        if (Fit(_front, x, w, slot, paint) && Chance(3))
            Put(Part.Awning, _front, x, 2.3f, .02f, w, .32f, Min(1.1f, Lip + .25f), Pick(new Color("2f6b4a"), new("a3392c"), new("2b5a86"), new("c98a2b")), new("e8e0cc"));
    }

    /// <summary>An open shop, and whether it is open to the street, not behind glass. The room is empty but for a picture on
    /// its back wall: Valley.Fronts sets the shop out when somebody is near.</summary>
    private bool Fit(in Side side, float x, float w, int slot, Color shutter)
    {
        const float low = .14f;
        float high = Head - low, mid = low + high / 2;
        bool glazed = Trading.Glazed(slot);
        int look = _parts.Look(slot);
        Put(Part.Display, side, x, mid, -Room, w, high, 1, _wall, _wall, seed: Trading.Photograph(slot, look));
        Fronts.Add(new(side.At(x, low, 0), side.Turn.GetEuler().Y, w, slot, look, glazed));
        if (glazed) Put(Part.Shopfront, side, x, mid, 0, w, high, 1, _wall, Pick(new Color("8f979b"), new("5a4032"), new("d7dadb"), new("2f3336")));
        // The shutter's roll stays under the beam of an open shop.
        else Block(side, x - w / 2, x + w / 2, Head - .3f, Head, -.32f, -.06f, shutter, Skin.Enamel, shade: .8f);
        return !glazed;
    }

    private void Board(float x, float y, float z, float w, float h, int trade, bool blade = false)
    {
        var rim = Pick(new Color("2b2a2c"), new("8c8f90"), new("6b1f1c"), new("1f3d5c"));
        float yaw = _front.Turn.GetEuler().Y + (blade ? PI / 2 : 0);
        if (trade < Trading.City) _mesh.Board(At(x, y, z), yaw, new(w, h, .1f), rim, trade, blade);
        else _parts.Add(blade ? Part.Blade : Part.Sign, At(x, y, z), new(w, h, 1), new Basis(Vector3.Up, yaw), rim, rim, HouseParts.Street, trade - Trading.City);
    }

    private void Signboard(float x, float w, int trade, int i)
    {
        float wide = Min(w + .1f, 5.6f), high = Eaved ? .5f : Math.Clamp(wide / 7.2f, .5f, .74f);
        Board(x, 2.56f + high / 2, Lip + .1f, wide, high, trade);
        // Two short steel arms tie the fascia back to the shop header, even under
        // a timber row or a shallow slab that ends before the face of the sign.
        if (_elevation != Elevation.Original)
            foreach (int e in new[] { -1, 1 })
            {
                float mount = x + e * wide * .32f;
                Block(_front, mount - .036f, mount + .036f, 2.82f, 2.9f, -.04f, Lip + .075f,
                    Iron, Skin.Enamel, HouseParts.Near);
            }
        if (Eaved || (i + _plan.Detail) % 3 != 0 || trade >= Trading.City + Trading.Hanging) return;
        // A lettered box standing out over the walk, high enough for a lorry's mirror. Its arms start at the slab's edge.
        float at = x + w * .4f, bottom = 3.7f + .5f * (_plan.Detail % 3), size = .9f + .2f * (trade % 3);
        Board(at, bottom + size / 2, Lip + .15f + size / 2, size, size, trade, true);
        foreach (float y in new[] { .12f, size - .12f })
            Block(_front, at - .02f, at + .02f, bottom + y - .02f, bottom + y + .02f, _storeys[0].Front, Lip + .18f, Iron, Skin.Enamel, HouseParts.Near);
    }

    private void Parked(float x)
    {
        if (!_street) return;
        x = Math.Clamp(x, -_width / 2 + 1, _width / 2 - 1);
        var paint = Pick(new Color("a3232c"), new("26282c"), new("2b4f86"), new("26282c"), new("7da7a4"), new("d8d2c4"));
        float turn = (_plan.Detail % 2 == 0 ? 1 : -1) * PI / 2 + R(-.09f, .09f);
        Bikes.Add(new(new(_front.Turn * new Basis(Vector3.Up, turn), _front.At(x, .004f, .62f)), paint, Chance(3)));
        Solid(x - .9f, x + .9f, 0, 1.1f, .85f, .4f);
    }

    // Two columns and a slab over a villa's door.
    private void Porch(float x)
    {
        foreach (int e in new[] { -1, 1 })
            Put(Part.Column, _front, x + e * 1.15f, .1f + 1.42f, .62f, .3f, 2.84f, .3f, _trim, _trim);
        Block(_front, x - 1.5f, x + 1.5f, -.7f, .1f, 0, .98f, new("9c9488"), Skin.Floor);
    }

    /// <summary>Only the wall of an open plot, its gate, and what grows behind it.</summary>
    internal void Enclose()
    {
        Compound(_width > 5);
        for (float x = -_width / 2 + 1.6f; x < _width / 2 - 1; x += R(2.4f, 4.5f))
        {
            float high = R(4, 7.5f), wide = Chance(4) ? 1.8f : high * R(.6f, .85f);
            // Keep the branches within the three-metre walled plot.
            var kind = wide < 2 ? Part.FalseAshoka : Part.Guava;
            wide = Min(wide, Min(_depth, _width - 2 * Abs(x)) - .6f);
            Put(kind, _front, x, high * .5f - .1f, -_depth * .5f, wide, high, wide, Leaves(), Iron);
            float radius = kind == Part.Guava ? .13f : .085f;
            Solid(x - radius, x + radius, -.2f, 2.5f, -_depth * .5f + radius, -_depth * .5f - radius);
        }
    }

    private Color Leaves() => Pick(new Color("4d6b2c"), new("3c5a2a"), new("5f7a34"), new("6b7f3a"), new("39522b"));

    /// <summary>A wall on the street: gate posts with lamps, a steel gate, spikes or creepers over the coping.</summary>
    private void Compound(bool gated)
    {
        var line = _front.Shift(0, 0, Garden);
        var (left, right) = Garden > 0 ? Fence : (-_width / 2, _width / 2);
        float gate = _plan.Detail % 2 == 0 ? right - 2.3f : left + 2.3f;
        const float high = 1.95f;
        bool brick = Chance(4);
        var paint = brick ? new Color("a24c38") : Pick(_wall, new Color("d8a79a"), new("e3d9c0"), new("b9b3a7"));
        var skin = brick ? Skin.Facing : Skin.Plaster;
        foreach (var (a, b) in gated ? new[] { (left, gate - 1.6f), (gate + 1.6f, right) } : [(left, right)])
        {
            if (b - a < .1f) continue;
            Block(line, a, b, -.8f, high, -.22f, -.04f, paint, skin, HouseParts.Always);
            Block(line, a, b, high, high + .1f, -.28f, .02f, _trim, Skin.Concrete);
            Solid(a, b, -.5f, high, Garden - .04f, Garden - .22f);
            int n = Math.Max(1, (int)Round(b - a));
            if (_plan.Detail % 3 != 0)
                for (int i = 0; i < n; i++) Put(Part.Spikes, line, a + (i + .5f) * (b - a) / n, high + .1f, -.13f, (b - a) / n, 1, 1, Iron, Iron, HouseParts.Near);
            for (float x = a + 1; x < b - .5f; x += 2.1f)
                if (!Chance(3)) Put(Chance(2) ? Part.Vine : Part.Bush, line, x, high - .1f, -.35f, 1.1f, 1, 1, Clay, Clay);
        }
        if (gated)
        {
            foreach (int e in new[] { -1, 1 })
            {
                float x = gate + e * 1.75f;
                Block(line, x - .2f, x + .2f, -.8f, high + .3f, -.34f, .06f, paint, skin, HouseParts.Always);
                Block(line, x - .27f, x + .27f, high + .3f, high + .4f, -.41f, .13f, _trim, Skin.Plaster);
                Put(Part.Globe, line, x, high + .4f, -.14f, 1, 1, 1, _trim, Iron, HouseParts.Near);
            }
            Put(Part.SteelGate, line, gate, high / 2 + .04f, -.13f, 3.1f, high, 1, _wall, Pick(new Color("35566b"), new("2f2f31"), new("6c3f2d"), new("3f5a50")));
            Solid(gate - 1.6f, gate + 1.6f, -.5f, high, Garden - .06f, Garden - .2f);
        }
        // The side walls run back to the end of the plot.
        float deep = Garden + _depth;
        foreach (int e in new[] { -1, 1 })
        {
            float x = e < 0 ? left : right;
            if (Garden > 0 && Abs(x - e * _width / 2) < .6f) continue;
            var side = e < 0 ? Left(x + .02f, Garden - deep / 2) : Right(x - .02f, Garden - deep / 2);
            Block(side, -deep / 2, deep / 2, -.8f, high - .15f, -.18f, 0, paint, skin, HouseParts.Always);
            Solid(e < 0 ? x : x - .18f, e < 0 ? x + .18f : x, -.5f, high, Garden, -_depth);
        }
        if (Garden > 0) Block(line, left, right, -.9f, .03f, -deep + .02f, -.24f, new("8f8a72"), Skin.Floor);
        float back = Garden > 0 ? .7f : .4f - _depth;
        for (int i = 0; i < 5; i++)
            Put(Part.Bush, _front, R(left + .6f, right - .6f), .1f, R(back, Garden - .7f), R(.8f, 1.5f), R(1, 1.9f), R(.8f, 1.4f), Clay, Clay);
        // False ashoka screens the villa. Match the foot to each tree's own height.
        if (Garden > 0)
            for (int i = 0; i < 2; i++)
            {
                if (Chance(3)) continue;
                float offset = R(1.1f, Max(1.1f, (right - left) / 2 - .85f));
                float x = i == 0 ? left + offset : right - offset;
                float wide = R(1.1f, 1.6f), height = R(4.6f, 6.4f), crownDepth = R(.76f, .89f);
                Put(Part.FalseAshoka, _front, x, height * .5f - .1f, Garden - .95f, wide, height, crownDepth, Leaves(), Iron);
                Solid(x - .085f, x + .085f, -.2f, 2.5f, Garden - .865f, Garden - 1.035f);
            }
    }

    // What the years hang on a street front.
    private void Services(bool traded)
    {
        if (Garden > 1) Compound(true);
        var s = _storeys[0];
        var side = Front(s.Middle, s.Front);
        float half = _width / 2;
        // Black cable strung along the houses, stapled wherever there was a nail.
        if (_plan.Area is not (District.Baluwatar or District.NewRoad) && _plan.Style is not (Facade.Villa or Facade.Curtain))
        {
            float z = _plan.Layout == Layout.Flush ? .07f : -.02f;
            if (z > 0)
                for (int i = 0; i < 4; i++)
                    _parts.Cable(side.At(-half, s.Y + .28f + .05f * i, z), side.At(half, s.Y + .22f + .06f * i, z), .06f + .05f * i, HouseParts.Near, 1);
        }
        float top = _storeys[^1].Top;
        bool plain = _plan.Layout is Layout.Flush or Layout.Boxed && _plan.Step == 0 && !Attic(_storeys.Count - 1);
        if (plain && _plan.Style is not Facade.Curtain && _plan.Detail % 3 != 0)
        {
            float x = (_plan.Detail % 2 == 0 ? -1 : 1) * (half - .16f);
            if (_elevation == Elevation.StairScreen) x = (StairLeft ? 1 : -1) * (half - .16f);
            Put(Part.Downpipe, side, x, (First + .1f + top) / 2, 0, 1, top - First - .1f, 1, Pick(Iron, Slab, new Color("6a5a4a")), Iron, HouseParts.Near);
        }
        // Hotels and colleges letter their upper floors.
        if (_plan.Storeys > 4 && _plan.Detail % 4 == 0 && _plan.Style is Facade.Plaster or Facade.Brickwork && _plan.Layout is Layout.Flush or Layout.Boxed)
        {
            var above = _storeys[Math.Min(2, _storeys.Count - 1)];
            int[] upstairs = [103, 116, 120, 123, 132, 134, 141, 114];
            float reserve = _elevation == Elevation.StairScreen ? StairWidth : 0;
            float offset = (StairLeft ? 1 : -1) * reserve / 2;
            float face = reserve > 0 ? .28f : .16f;
            Board(above.Middle + offset, above.Y + .28f, above.Front + face, Min(above.Wide - .5f - reserve, 6),
                .62f, upstairs[_plan.Detail / 4 % upstairs.Length]);
        }
        _ = traded;
    }
}
