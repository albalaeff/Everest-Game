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

    // Keep the former names available to NearbyTrade until all neighbours have been chosen.
    private readonly List<(int Index, string Name)> _newSigns = [];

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
        bool store = open && old && busy && OpenStore(p, w, depth, angle, at);
        bool original = store && Stores.Count <= LocalTrades.Length * 3;
        if (original) slot = Stores[^1].Call("sign_slot").AsInt32();
        else if (market) slot = 37;
        else if (busy) slot = NearbyTrade(at(0, 0, 0) with { Y = 0 }, slot, area);
        bool grain = !market && !original && area == District.Asan && (!open || slot is 20 or 27 or 4);
        if (grain && !open) slot = 27;
        int formerSlot = slot;
        string title = market ? "दाल र चामल" : busy ? StreetNames[slot] : "";
        Fronts.Add((at(0, 0, 0) with { Y = 0 }, Vector3.Back.Rotated(Vector3.Up, angle), title, open));
        if (store && !original)
        {
            slot = Stores[^1].Call("sign_slot").AsInt32();
            _newSigns.Add((Fronts.Count - 1, Stores[^1].Call("store_name").AsString()));
        }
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
        if (area == District.Indra && !market) TradingEave(at,angle,w);
        // Any trade without a room to walk into keeps to a shop of the house's own (Valley.Fronts), and only its share of
        // the random stream is drawn here.
        if (!store && !market) _m.Mute = true;
        if (!market)
        {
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
            // The stock that was once set out here drew these numbers. Later streets still depend on them.
            bool textile = formerSlot is 3 or 9 or 10 or 14 or 18 or 24 || !busy && stock == 0;
            int samples = original ? stock <= 1 ? 9 : 15 :
                area == District.Thamel && formerSlot is 24 or 2 or 5 or 30 or 7 || grain || busy && area == District.NewRoad || formerSlot == 20 ? 0 : textile ? 9 : 15;
            for (int i = 0; i < samples; i++) { _detail.NextSingle(); _detail.Next(_cloth.Length); }
            if (original || old && textile && area is not (District.Indra or District.NewRoad))
                for (int j = 0; j < 6; j++) _detail.Next(_cloth.Length);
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
        return store ? Dressing.Room : market ? Dressing.Display : Dressing.Bare;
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
            Walks.Add((Stupa + P(-12, 54 * s), Stupa + P(12, 54 * s)));
        }
        for (int i = 0; i < 12; i++)
        {
            var a = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 12);
            var b = Vector3.Back.Rotated(Vector3.Up, (i + 1) * Mathf.Tau / 12);
            Walks.Add((Stupa + a * BoudhaPlan.Kora, Stupa + b * BoudhaPlan.Kora));
        }
    }
}
