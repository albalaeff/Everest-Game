using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private readonly Lots _lots = new();
    // Houses laid under one number may share a wall.
    private int _block = 1;

    // Ground that belongs to a landmark, for testing a house's corners rather than its middle.
    private static bool Kept(Vector3 p) => (p.X > 603 && Math.Abs(p.Z - 150) < 55) || (p.X is > 462 and < 491 && p.Z is > -148 and < 310) ||
        Boudha(p, BoudhaPlan.Backs + .5f, .4f) || p.DistanceTo(Durbar) < 48 || (p.X - Durbar.X is > 0 and < 42 && p.Z - Durbar.Z is > -41 and < 0) ||
        p.DistanceTo(Park) < 42 || Shops.Any(s => s.Inside.DistanceTo(p) < 9) || Civic.Reserved(p, 1.5f) || SacredReserve(p, 3) ||
        Kathmandu.Asan.Plan.Taken(p) || p.DistanceTo(CityRelief.Court) < 33;

    // Shares out of a hundred of the ground behind the streets that is built on, read off the satellite views.
    private static int Built(District area) => area switch
    {
        District.Swayambhu => 45,
        District.Pashupati => 60,
        District.Bhaktapur => 42,
        District.Lazimpat => 80,
        District.Baluwatar => 74,
        _ => 93
    };

    private static float Alley(District area) => area switch
    {
        District.Thamel or District.Asan or District.Indra or District.Basantapur or District.NewRoad => 2.4f,
        District.Bhaktapur or District.Baluwatar => 4,
        _ => 3
    };

    /// <summary>Blocks behind the street fronts: pairs of rows back to back, a lane before each, and a way through every few houses.</summary>
    private void Quarters()
    {
        var random = new Random(20071);
        float Range(float a, float b) => float.Lerp(a, b, random.NextSingle());
        foreach (var road in Roads.OrderByDescending(r => r.Width).ThenByDescending(r => r.Length))
            foreach (int hand in new[] { -1, 1 })
            {
                var along = road.Dir;
                var away = along.Cross(Vector3.Up) * hand;
                var middle = (road.A + road.B) / 2;
                float off = road.Width / 2 + 2.1f + (middle.X < -397 ? 8 : 11);
                for (int pair = 0; pair < 4; pair++)
                {
                    off += Alley(CityArchitecture.At(middle.X + away.X * off, middle.Z + away.Z * off)) + Range(.2f, .9f);
                    float[] deep = [Range(8, 10.6f), Range(8, 10.6f)];
                    _block++;
                    for (float start = 6; start < road.Length - 6;)
                    {
                        float end = Math.Min(road.Length - 4, start + Range(24, 44));
                        for (int row = 0; row < 2; row++)
                        {
                            float line = off + (row == 0 ? 0 : deep[0] + .5f + deep[1]);
                            for (float s = start; s < end - 4;)
                            {
                                var spot = road.A + along * s + away * line;
                                var area = CityArchitecture.At(spot.X, spot.Z);
                                bool villa = area == District.Baluwatar || area == District.Lazimpat && random.Next(4) == 0;
                                float w = Math.Min(end - s, villa ? Range(10.5f, 13.5f) : area is District.Asan or District.Indra or District.Basantapur or District.Thamel ? Range(5.4f, 8.2f) : Range(6.4f, 10.4f));
                                if (w < 5.2f) break;
                                float depth = deep[row] - (random.Next(3) == 0 ? Range(.4f, 1.8f) : 0), back = random.Next(4) == 0 ? Range(.3f, 1) : 0;
                                var face = row == 0 ? -away : away;
                                var front = road.A + along * (s + w / 2) + away * line - face * back;
                                bool build = random.Next(100) < Built(area);
                                if (build) Behind(front, face, w, depth, area, villa, Alley(area) - .3f, random);
                                s += w + (random.Next(5) == 0 ? Range(1.2f, 2.4f) : villa ? 1 : .06f);
                            }
                        }
                        start = end + Range(2.4f, 3.4f);
                    }
                    off += deep[0] + deep[1] + .5f;
                }
            }
    }

    // One house off the main street, if the ground is free.
    private bool Behind(Vector3 front, Vector3 face, float w, float depth, District area, bool villa, float alley, Random random)
    {
        front.Y = 0;
        float yaw = Mathf.Atan2(face.X, face.Z);
        var turn = new Basis(Vector3.Up, yaw);
        var centre = front - face * (depth / 2);
        var lot = new Lot(centre.X, centre.Z, w / 2, depth / 2, yaw, _block);
        if (!_lots.Free(lot, alley)) return false;
        float high = float.MinValue, low = float.MaxValue;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                var p = centre + turn * new Vector3(i * w / 2, 0, j * depth / 2);
                if (Math.Abs(p.X) > 754 || Math.Abs(p.Z) > 567 || Kept(p)) return false;
                foreach (var r in Roads) if (r.Distance(p) < r.Width / 2 + 2.6f) return false;
                float y = Grade.Height(p);
                (high, low) = (Math.Max(high, y), Math.Min(low, y));
            }
        if (high - low > 1.7f || _trees.Any(t => Lots.Outside(lot, t.X, t.Z) < 1.2f)) return false;
        int x = Mathf.RoundToInt(centre.X * 2), z = Mathf.RoundToInt(centre.Z * 2);
        var plan = CityArchitecture.Plan(area, x, z, w);
        if (villa) plan = plan with { Style = Facade.Villa };
        else if (plan.Style == Facade.Villa) plan = plan with { Style = Facade.Plaster, Top = plan.Top == Roof.Tile ? Roof.Garden : plan.Top };
        _plots.Add(centre);
        centre.Y = _m.Sill = high;
        if (villa) Newer(centre, w, depth, yaw, plan, -1, 4);
        else
        {
            Footing(centre, w, depth, yaw);
            var kit = new HouseKit(_parts, _m, plan, front + Y(high), w, depth, yaw, false);
            // A grocer or a tailor keeps a shop in the lanes too.
            if (random.Next(9) == 0) kit.Signs = [Trade(front, random)];
            Lay(kit);
        }
        _m.Sill = 0;
        return true;
    }

    // A tree in a yard or a garden, lighter to draw than the ones along the streets.
    private void Grow(Vector3 p, float high, Random random)
    {
        Color[] greens = [new("4d6b2c"), new("3c5a2a"), new("5f7a34"), new("6b7f3a"), new("39522b")];
        float wide = Math.Min(5.6f, high * float.Lerp(.6f, .85f, random.NextSingle()));
        _trees.Add(p);
        if (Shechen.Site.OnWay(p, 2) || Shechen.Site.NearBuilding(p, 3.2f))
        {
            // Retain the reservation and the rest of the district's seed.
            random.NextSingle();
            random.Next(greens.Length);
            random.NextSingle();
            return;
        }
        _parts.Add(Part.Guava, p + Y(high * .5f - .1f), new(wide, high, wide), new Basis(Vector3.Up, random.NextSingle() * Mathf.Tau),
            greens[random.Next(greens.Length)], Iron, HouseParts.Street, random.NextSingle());
        _m.Wall(p + Y(1.5f), new(.34f, 3, .34f));
    }

    /// <summary>Ground left open along the streets: narrow houses squeezed in where the block is dense, walled plots elsewhere.
    /// One end of a longer gap stays free, as the way through to the lanes behind.</summary>
    private void Gaps()
    {
        var random = new Random(911);
        float Range(float a, float b) => float.Lerp(a, b, random.NextSingle());
        int houses = 0, walls = 0;
        foreach (var road in Roads)
            foreach (int hand in new[] { -1, 1 })
            {
                var along = road.Dir;
                var away = along.Cross(Vector3.Up) * hand;
                float line = road.Width / 2 + 2.1f, yaw = Mathf.Atan2(-away.X, -away.Z);
                Vector3 Front(float s) => road.A + along * s + away * line;
                // Whether a plot of this size fits on the street line.
                bool Open(float from, float to, float depth, float clear)
                {
                    var centre = Front((from + to) / 2) + away * (depth / 2);
                    var lot = new Lot(centre.X, centre.Z, (to - from) / 2, depth / 2, yaw, 0);
                    if (!_lots.Free(lot, clear) || _trees.Any(t => Lots.Outside(lot, t.X, t.Z) < .7f)) return false;
                    for (float s = from; s <= to + .01f; s += Math.Max(1, (to - from) / 2))
                        foreach (float z in new[] { 0, depth })
                        {
                            var p = Front(s) + away * z;
                            if (Math.Abs(p.X) > 752 || Math.Abs(p.Z) > 565 || Kept(p) || Roads.Any(r => r != road && r.Distance(p) < r.Width / 2 + 2.6f)) return false;
                        }
                    return true;
                }
                for (float s = 3; s < road.Length - 3;)
                {
                    float end = s;
                    while (end < road.Length - 3 && Open(end, end + 1, 3, .1f)) end++;
                    if (end - s < 4) { s = end + 1; continue; }
                    var middle = Front((s + end) / 2);
                    var area = CityArchitecture.At(middle.X, middle.Z);
                    float from = s;
                    s = end + 1;
                    if (area is District.Bhaktapur or District.Swayambhu or District.Pashupati) continue;
                    if (end - from > 7) from += 2.7f;
                    bool dense = Built(area) > 90;
                    while (end - from > 3.8f)
                    {
                        float w = Math.Min(end - from, dense ? Range(5, 8.4f) : Range(9, 15));
                        if (end - from - w < 3.8f) w = Math.Min(end - from, dense ? 9.5f : 18);
                        float depth = new[] { 10f, 8, 6.4f, 5, 4.2f }.FirstOrDefault(d => Open(from, from + w, d, .1f));
                        var front = Front(from + w / 2);
                        front.Y = _m.Sill = Math.Max(Grade.Height(front), Math.Max(Grade.Height(Front(from)), Grade.Height(Front(from + w))));
                        int x = Mathf.RoundToInt(front.X * 2), z = Mathf.RoundToInt(front.Z * 2);
                        var plan = CityArchitecture.Plan(area, x, z, w);
                        if (dense && depth > 0 && random.Next(7) != 0)
                        {
                            if (plan.Style == Facade.Villa) plan = plan with { Style = Facade.Plaster };
                            // A shallow plot carries a low house.
                            if (depth < 6) plan = plan with { Storeys = Math.Min(plan.Storeys, 3) };
                            Footing(front + away * (depth / 2), w, depth, yaw);
                            var kit = new HouseKit(_parts, _m, plan, front, w, depth, yaw, true);
                            kit.Signs = ShopsUnder(kit, area, road.Width, -1, random);
                            Lay(kit);
                            _built.Add(plan);
                            _plots.Add((front + away * (depth / 2)) with { Y = 0 });
                            houses++;
                        }
                        else if (Open(from, from + w, 3, .1f))
                        {
                            _parts.Sill = front.Y;
                            var plot = new HouseKit(_parts, _m, plan, front, w, 3, yaw, true);
                            _lots.Add(plot.Ground(0));
                            if (!Shechen.Site.OnWay(front, w / 2 + 3) &&
                                !Shechen.Site.NearBuilding(front, w / 2 + 3)) plot.Enclose();
                            _parts.Sill = 0;
                            walls++;
                        }
                        _m.Sill = 0;
                        from += w + .05f;
                    }
                }
            }
        GD.Print($"Kathmandu: {houses} houses and {walls} walled plots filled the gaps along the streets");
    }

    // Corners no row could reach: odd houses set square to the nearest street, and trees where not even those fit.
    private void Leftovers()
    {
        var random = new Random(3301);
        float Range(float a, float b) => float.Lerp(a, b, random.NextSingle());
        for (int i = 0; i < 9000; i++)
        {
            var p = P(Range(-752, 752), Range(-565, 565));
            var area = CityArchitecture.At(p.X, p.Z);
            if (random.Next(3) == 0 || random.Next(100) >= Built(area))
            {
                if (random.Next(3) != 0 || Kept(p) || NearTree(p) || Roads.Any(r => r.Distance(p) < r.Width / 2 + 5) || !_lots.Free(new(p.X, p.Z, .4f, .4f, 0, 0), 2.6f)) continue;
                Grow(p + Y(Grade.Height(p)), Range(4.5f, 8.5f), random);
                continue;
            }
            var road = Roads.MinBy(r => r.Distance(p));
            var face = road.Dir.Rotated(Vector3.Up, Mathf.Pi / 2 * random.Next(4));
            float depth = Range(6.4f, 10);
            _block++;
            Behind(p + face * (depth / 2), face, Range(5.8f, 9.6f), depth, area, area == District.Baluwatar, Alley(area), random);
        }
    }
}
