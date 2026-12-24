using System;
using System.Collections.Generic;
using Godot;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    internal readonly List<(Vector3 Wall, Vector3 Normal, string Sign, bool Open)> Fronts = [];

    // Dressing has its own seed so a change to the stock never moves a whole street.
    private readonly Random _detail = new(492);

    // Slots in kt_signs.svg. Keep the one original draw per signed plot, then prefer
    // a name that hasn't appeared nearby, including across the street.
    private static readonly string[] StreetNames =
    [
        "Bhaktapur Pottery", "Momo House", "Himal Travels", "Yak Wool",
        "Mountain Tea", "KTM Guest House", "Thakali Kitchen", "Books & Maps",
        "Bakery", "Handloom", "Pashmina", "Courtyard Crafts",
        "Momo & Dal Bhat", "Chiya Pasal", "Asan Handloom", "Pharmacy",
        "Phone Repairs", "Barber", "Tailor", "Meat Counter",
        "Vegetable Market", "Mithai", "Hill Café", "Nepal Paper",
        "Peak Outfitters", "Mandala Art", "Didi Khaja Ghar", "Shrestha Stores",
        "Rupa Jewellers", "City Photo", "Valley Lodge", "Tara Footwear"
    ];

    private int NearbyTrade(Vector3 p, int slot, District area)
    {
        int[]? local = area switch
        {
            District.Asan => AsanTrades,
            District.Indra => IndraTrades,
            District.NewRoad => NewRoadTrades,
            District.Thamel => ThamelTrades,
            _ => null
        };
        int count = local?.Length ?? StreetNames.Length;
        for (int i = 0; i < count; ++i)
        {
            int candidate = local == null ? (slot + i*7)%count : local[(slot+i)%count];
            if (candidate == 14 && area != District.Asan) continue;
            if (!Fronts.Exists(f => f.Sign.Equals(StreetNames[candidate],StringComparison.OrdinalIgnoreCase)
                && f.Wall.DistanceSquaredTo(p) < 38*38)) return candidate;
        }
        // Prefer a plausible trade when the immediate catchment is already full.
        return local == null ? (slot == 14 ? 9 : slot) : local[slot%count];
    }

    // The box is fixed to a steel angle, clear of the balcony rail and the shop awning.
    private void Blade(Func<float, float, float, Vector3> at, float angle, float x, float bottom,
        int slot, float width, float height)
    {
        const float inset = 1.12f;
        // Keep the brace below the second balcony slab, including on tall boards.
        bottom = Math.Min(bottom, 5.75f - height);
        float top = bottom + height;
        float reach = inset + width;
        _m.Box(at(x, top + .03f, reach / 2), new(.08f, .067f, reach + .06f), Ink, angle);
        _m.Box(at(x, top + .16f, .04f), new(.12f, .41f, .09f), Ink, angle);
        _m.Beam(at(x, top + .34f, .06f), at(x, top + .048f, inset + .09f), .045f, Ink, 1);
        _m.Board(at(x, bottom + height / 2, inset + width / 2), angle + Mathf.Pi / 2,
            new(width, height, .106f), Ink, slot, projecting: true);
    }

    private readonly Color[] _cloth = [new("ab3020"),new("b7661f"),new("27425d"),new("55a097"),new("742f50"),
        new("a08c66"),new("ece1c3"),new("9d2844"),new("344d47"),new("c38b18")];

    // What the dressing left on a ground floor: a room to walk into, a trader's display, or nothing yet.
    private enum Dressing { Room, Display, Bare }

    private Dressing Frontage(Vector3 p, float w, float depth, float angle, bool old, float lip, Color banner, int slot,
        Func<float, float, float, Vector3> at)
    {
        bool quiet = _m.Mute;
        void Trim(float x, float y, float z, float width, float height, float d, Color c, Finish finish = Finish.Paint, int detail = 2)
            => _m.Box(at(x, y, z), new(width, height, d), c, angle, finish, detail);
        var dark = Ink.Darkened(.53f);
        var area = CityArchitecture.At(p.X,p.Z);
        bool busy = slot >= 0;
        var light = banner == White ? Ink : White;
        var accent = _cloth[_detail.Next(_cloth.Length)];
        bool open = busy ? _detail.Next(7) != 0 : _detail.Next(4) == 0;
        bool market = old && AsonMarket.TryDraw(_m, w, angle, at);
        if (market) open = false;
        bool store = open && old && OpenStore(p, w, depth, angle, at);
        if (store) slot = Stores[^1].Call("sign_slot").AsInt32();
        else if (market) slot = 37;
        else if (busy) slot = NearbyTrade(at(0, 0, 0) with { Y = 0 }, slot, area);
        bool grain = !market && !store && area == District.Asan && (!open || slot is 20 or 27 or 4);
        if (grain && !open) slot = 27;
        int turn = ((int)Math.Abs(p.X)+(int)Math.Abs(p.Z))%100;
        string title = market ? "दाल र चामल" : busy ? StreetNames[slot] : "";
        Fronts.Add((at(0, 0, 0) with { Y = 0 }, Vector3.Back.Rotated(Vector3.Up, angle), title, open));
        if (!busy && (area is District.Lazimpat or District.Baluwatar or District.Bhaktapur ||
            area == District.Residential && !open))
        {
            float x = w*.23f;
            Trim(x,1.31f,.08f,1.62f,2.62f,.17f,Wood,detail: 1);
            Trim(x,1.25f,.19f,1.39f,2.46f,.09f,banner.Darkened(.38f),detail: 1);
            for (int i = 0; i < 3; i++)
                Trim(x, .46f+.74f*i,.255f,1.12f,.58f,.064f,banner.Darkened(.5f));
            Trim(x-.51f,1.19f,.32f,.074f,.35f,.078f,Gold);
            Trim(-x,1.52f,.08f,w*.34f,1.55f,.15f,Wood,detail: 1);
            Trim(-x,1.52f,.175f,w*.32f,1.37f,.09f,Glass,Finish.Window,1);
            for (int i = -3; i <= 3; i++) Trim(-x+i*w*.045f,1.52f,.235f,.032f,1.41f,.035f,Ink);
            Fronts[^1] = (Fronts[^1].Wall, Fronts[^1].Normal, "", false);
            return Dressing.Bare;
        }
        // Grain, beads, trekking gear and hung cloth are set out in front. Any other trade keeps to a shop of the house's
        // own, and only its share of the random stream is drawn here.
        bool display = market || grain || area == District.Indra ||
            open && area == District.Thamel && slot is 24 or 2 or 5 or 30 or 7 or 3 or 9 or 10 or 14 or 18;
        if (!store && !display) _m.Mute = true;
        if (area == District.Indra && !market) TradingEave(at,angle,w);
        if (grain && !open)
        {
            float span = Math.Min(w-.44f,6);
            float drop = 0;
            for (int i = -2; i <= 2; i++)
                drop = Math.Max(drop,p.Y-Grade.Height(at(i*span*.25f,0,.74f)));
            // A stepped masonry shoe carries both uprights across the slope.
            Trim(0,-drop*.5f,.38f,span,.26f+drop,.72f,new("968577"),Finish.Stone,1);
            MarketCounter(at,angle,w,turn);
            _m.Wall(at(0,.63f-drop*.5f,.37f),new(span,1.35f+drop,.74f),angle);
        }
        if (!market)
        {
            if (!store) Trim(0, 1.26f, .04f, w - .33f, 2.51f, .12f, open ? dark : banner.Lerp(White, .31f), open ? Finish.Paint : Finish.Shutter, 1);
            if (!store) Trim(0, 1.28f, .14f, .17f, 2.55f, .21f, Wood);
            if (busy)
            {
                // Hang from the outer lip of the first slab. Its overhang would cut
                // through the upper strokes of a fascia mounted flat on the wall.
                float width = Math.Min(w - .18f, 8.5f);
                float height = Math.Clamp(width / 8.5f, .64f, .8f);
                if (area == District.Indra) lip = .66f;
                if (area == District.Indra) height = .55f;
                _m.Board(at(0, 2.53f + height / 2, lip + .055f), angle,
                    new(width, height, .12f), old ? Wood : Ink, slot);
            }
            else
            {
                Trim(0, 2.9f, .27f, w - .14f, .73f, .25f, banner, detail: 1);
                Trim(0, 2.55f, .38f, w - .15f, .045f, .06f, light);
                Trim(0, 3.23f, .38f, w - .15f, .045f, .06f, light);
            }
        }
        if (open)
        {
            int stock = _detail.Next(3);
            float drop = .12f + _detail.NextSingle() * .23f;
            int n = old ? 11 : 1;
            for (int i = 0; i < n; i++)
            {
                var shade = i % 2 == 0 ? accent : White;
                // Its ends hang clear of the house's own.
                float strip = (w - .08f) / n, x = strip * (i + .5f - n / 2f);
                _m.Beam(at(x, 2.54f, .05f), at(x, 2.54f - drop, 1.16f), strip, shade, 2, .055f);
                Trim(x, 2.46f - drop, 1.145f, strip, .17f, .065f, shade);
            }
            // Sample the original display colours in the same order even in a real room.
            if (store)
            {
                int samples = stock <= 1 ? 9 : 15;
                for (int i = 0; i < samples; i++) { _detail.NextSingle(); _detail.Next(_cloth.Length); }
                for (int j = 0; j < 6; j++) _detail.Next(_cloth.Length);
            }
            else
            {
                // Continue a raised display plinth down to the sloping footway.
                float end = w / 2 - .14f;
                float lowest = Math.Min(Grade.Height(at(-end, 0, .71f)), Grade.Height(at(end, 0, .71f)));
                float skirt = Math.Max(0, p.Y - Math.Min(lowest, Grade.Height(at(0, 0, .71f))) + .1f);
                Trim(0, .15f - skirt / 2, .38f, w - .28f, .21f + skirt, .66f, new("968577"), Finish.Stone);
                Trim(-w * .26f, 1.31f, .16f, w * .38f, 1.91f, .08f, Glass, Finish.Glass);
                for (int i = 0; i < 3; i++) Trim(-w * (.086f + .177f * i), 1.31f, .22f, .062f, 2.01f, .08f, Wood);
                Trim(w * .24f, 2.21f, .33f, w * .38f, .04f, .05f, new("f4d293"), Finish.Lamp);
                bool textile = slot is 3 or 9 or 10 or 14 or 18 or 24 || !busy && stock == 0;
                // The raised display runs across this closed bay. Reserve its
                // actual depth, including folded stock, without blocking a walk-in door.
                float reach = grain ? .75f : old && textile && area != District.NewRoad ? .81f : .71f;
                _m.Wall(at(0,.68f-skirt*.5f,reach*.5f),new(w-.28f,1.36f+skirt,reach),angle);
                if (area == District.Thamel && slot is 24 or 2 or 5 or 30 or 7)
                    TrekDisplay(at,angle,w,slot);
                else if (grain)
                    MarketCounter(at,angle,w,turn);
                else if (busy && area == District.NewRoad)
                    GlassCase(at,angle,w,slot);
                else if (slot == 20)
                {
                    // Produce crates and baskets, set back within the display plinth.
                    for (int i = 0; i < 3; ++i)
                    {
                        float y = .4f + .47f*i;
                        Trim(w*.25f,y-.09f,.38f,w*.41f,.09f,.52f,Wood);
                        Trim(w*.25f,y,.61f,w*.41f,.16f,.046f,new("b58651"));
                        for (int j = 0; j < 5; ++j)
                        {
                            float x = w*(.09f+.08f*j);
                            _m.Drum(at(x,y+.045f,.385f),.39f,.18f,new("966037"),2);
                            for (int fruit = -1; fruit <= 1; ++fruit)
                                _m.Ball(at(x+fruit*.109f,y+.154f-.037f*Math.Abs(fruit),.42f),
                                    new(.163f,.157f,.166f),new Color(i==0 ? "819945" : i==1 ? "d39e29" : "c74028"),3);
                        }
                    }
                }
                else if (textile)
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float x = w * (.056f + .045f * i);
                        float length = 1.28f + _detail.NextSingle() * .45f;
                        Trim(x, 2.14f - length / 2, .345f + .05f * (i % 2), w * .047f, length, .117f,
                            _cloth[_detail.Next(_cloth.Length)], Finish.Fabric, 3);
                    }
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Trim(.25f * w, .36f + i * .55f, .38f, w * .41f, .08f, .52f, Wood);
                        for (int j = 0; j < 5; j++)
                        {
                            float x = w*(.09f+.08f*j), y = .4f + i*.55f;
                            float size = .25f + _detail.NextSingle()*.15f;
                            var hue = _cloth[_detail.Next(_cloth.Length)];
                            if (slot is 0 or 1 or 4 or 6 or 8 or 12 or 13 or 21 or 22 or 26)
                            {
                                _m.Drum(at(x,y+size*.5f,.39f),.26f,size,slot == 0 ? Red : hue,3);
                                _m.Drum(at(x,y+size,.39f),.29f,.037f,slot == 0 ? Wood : White,3);
                            }
                            else
                            {
                                Trim(x,y+size*.5f,.36f,w*.066f,size,.33f,slot == 15 ? White : hue,detail:3);
                                Trim(x,y+size*.62f,.533f,w*.057f,.045f,.018f,slot == 15 ? hue : White,detail:3);
                            }
                        }
                    }
                }
                if (area == District.Indra)
                    BeadStand(at,angle,w);
                else if (old && textile && area != District.NewRoad)
                {
                    Trim(-w * .33f, .49f, .49f, 1.36f, .51f, .64f, Wood);
                    for (int j = 0; j < 6; j++)
                        Trim(-w * .33f, .81f + j * .069f, .51f, 1.25f - .04f * j, .066f, .56f, _cloth[_detail.Next(_cloth.Length)], Finish.Fabric, 3);
                }
            }
        }

        if (busy)
        {
            float bottom = 3.92f + _detail.NextSingle() * .8f;
            int mount = _detail.Next(12);
            float x = w * .452f;
            (float width, float height) = (slot % 5) switch
            {
                0 => (1.14f, 1.18f),
                1 => (1.42f, .84f),
                2 => (.89f, 1.54f),
                3 => (1.04f, 1.34f),
                _ => (1.37f, 1.04f)
            };
            Blade(at, angle, x, bottom, slot, width, height);
            if (market)
            {
                Blade(at, angle, -w * .39f, 4.12f, 35, .91f, 1.18f);
                Blade(at, angle, 0, 4.42f, 36, 1.28f, .89f);
            }
            else if (old && p.Z < -210 && mount < 7)
                Blade(at, angle, -w * .438f, 4.64f + .15f * (mount % 3), 38 + (mount + slot) % 10, 1.14f, .77f);
            if (old) _detail.Next(2);
        }
        _m.Mute = quiet;
        return store ? Dressing.Room : display ? Dressing.Display : Dressing.Bare;
    }

    private void Bazaar()
    {
        Vector3 Ground(Vector3 p) => p + Y(Grade.Height(p));
        // Cross-street bundles anchored above the pavement and the narrow Thamel shops.
        for (int i = 0; i < 8; i++)
        {
            float z = -257 - i * 14;
            float height = 6.6f + (i % 3) * 1.12f;
            var a = Ground(P(-474.5f, z)) + Y(height);
            var b = Ground(P(-463.5f, z - 2 - i % 4)) + Y(height + 1.2f);
            for (int j = 0; j < 4; j++) StringLine(a + Y(j * .15f), b + Y(.17f * j), .7f + j * .19f, false);
            if (i % 2 == 0) StringLine(a - Y(.6f), b - Y(.52f), 1.48f, true);
        }
        for (int i = 0; i < 5; i++)
        {
            float z = -268 - i * 20;
            var pole = Ground(P(-465.2f, z));
            var next = Ground(P(-465.2f, z - 20));
            _m.Drum(pole + Y(3.64f), .19f, 7.28f, new("796c60"));
            _m.Wall(pole + Y(2), new(.19f, 4, .19f));
            _m.Box(pole + Y(5.58f), new(.48f, .68f, .42f), Ink);
            for (int j = 0; j < 6; j++) StringLine(pole + Y(5.68f + j * .21f), next + Y(5.81f + j * .21f), .39f + .17f * j, false);
        }
        foreach (int s in new[] { -1, 1 })
        {
            Walks.Add((P(-469 + s * 2.85f, -250), P(-469 + s * 2.85f, -366)));
            Walks.Add((Durbar + P(-30, 4 * s), Durbar + P(31, 4 * s)));
            Walks.Add((Stupa + P(-27, 26 * s), Stupa + P(27, 26 * s)));
        }
        for (int i = 0; i < 12; i++)
        {
            var a = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 12);
            var b = Vector3.Back.Rotated(Vector3.Up, (i + 1) * Mathf.Tau / 12);
            Walks.Add((Stupa + a * 24, Stupa + b * 24));
        }
    }
}
