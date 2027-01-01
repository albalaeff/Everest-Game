using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // A house waits here until all its neighbours stand, so that each knows which of its walls show.
    private readonly record struct Site(HouseKit Kit, float Sill, bool Store, bool Shopped);

    private readonly HouseParts _parts;
    private readonly List<Site> _sites = [];
    /// <summary>The motorbikes people have left in front of their houses and shops.</summary>
    internal IEnumerable<ParkedBike> Bikes => _sites.SelectMany(s => s.Kit.Bikes);

    private HouseKit Lay(HouseKit kit, bool store = false, bool shopped = false)
    {
        _sites.Add(new(kit, _m.Sill, store, shopped));
        _lots.Add(kit.Ground(_block));
        return kit;
    }

    private void Raise()
    {
        foreach (var (at, under, sill) in _footings)
        {
            _m.Sill = sill;
            _m.Box(at - Y(1), new(2 * under.HalfWidth - .2f, 2, 2 * under.HalfDepth - .2f), new("948576"), under.Yaw, Finish.Stone, 0, true);
        }
        const float cell = 16;
        var near = _sites.ToLookup(s => (Mathf.FloorToInt(s.Kit.Centre.X / cell), Mathf.FloorToInt(s.Kit.Centre.Z / cell)));
        foreach (var site in _sites)
        {
            var kit = site.Kit;
            int x = Mathf.FloorToInt(kit.Centre.X / cell), z = Mathf.FloorToInt(kit.Centre.Z / cell);
            var about = new List<HouseKit>();
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    about.AddRange(near[(x + i, z + j)].Select(s => s.Kit).Where(k => k != kit));
            // A wall is hidden where the same neighbour stands beside both its ends.
            float Cover(int side) => about.Select(k => Math.Min(k.Over(kit.Beside(side, .2f)), k.Over(kit.Beside(side, .8f)))).DefaultIfEmpty(float.NegativeInfinity).Max() - kit.Origin.Y;
            kit.LeftCover = Cover(-1);
            kit.RightCover = Cover(1);
            bool Open(int side) => !about.Exists(k => k.Over(kit.Beside(side, .5f, 3)) > kit.Origin.Y || k.Over(kit.Beside(side, .5f, 5.5f)) > kit.Origin.Y);
            kit.LeftOpen = Open(-1);
            kit.RightOpen = Open(1);
            _m.Sill = _parts.Sill = site.Sill;
            kit.Build(site.Store, site.Shopped);
            Trade(kit.Fronts);
        }
        _m.Sill = _parts.Sill = 0;
        GD.Print($"Kathmandu: {_sites.Count} houses, {_parts.Pieces} parts");
    }

    // Trading on the newer roads. The same name does not hang twice within sight.
    private readonly List<(Vector3 At, int Trade)> _boards = [];

    private int Trade(Vector3 p, Random random)
    {
        int trade = 0;
        var area = CityArchitecture.At(p.X, p.Z);
        for (int i = 0; i < 12; i++)
        {
            trade = Trading.Draw(area, random);
            if (!_boards.Exists(b => b.Trade == trade && b.At.DistanceSquaredTo(p) < 60 * 60)) break;
        }
        _boards.Add((p, trade));
        return trade;
    }

    /// <summary>Which shops a newer house has under it. None on a quiet lane, a whole row on a trading road.</summary>
    private int[] ShopsUnder(HouseKit kit, District area, float road, int first, Random random)
    {
        int busy = area switch
        {
            District.NewRoad or District.Baneshwor or District.Thamel or District.Boudha => 95,
            District.Basantapur or District.Patan => 75,
            District.Lazimpat => 70,
            District.Baluwatar => 12,
            District.Bhaktapur => 40,
            _ => road > 9 ? 85 : 55
        };
        if (first < 0 && random.Next(100) >= busy) return [];
        int n = Math.Clamp((int)(kit.Width / 2.6f), 1, 4);
        var slots = new int[n];
        for (int i = 0; i < n; i++) slots[i] = i == 0 && first >= 0 ? first : Trade(kit.At(0, 0, 0) with { Y = 0 }, random);
        return slots;
    }

    // A plot on one of the newer roads: a villa in its garden, one house, or two narrow ones wall to wall.
    private void Newer(Vector3 p, float w, float depth, float angle, CityArchitecture plan, int first, float road, float setback = 0)
    {
        var random = new Random(plan.Detail + 71);
        var turn = new Basis(Vector3.Up, angle);
        var area = plan.Area;
        if (plan.Style == Facade.Villa)
        {
            float garden = 2.5f, wide = Math.Min(w - (w > 9.5f ? 2.4f : 1), 9.6f);
            Footing(p, w, depth, angle);
            float aside = (plan.Detail % 2 == 0 ? -1 : 1) * (w - wide - .8f) / 2;
            var front = p + turn * new Vector3(aside, 0, depth / 2 - garden);
            Lay(new(_parts, _m, plan, front, wide, depth - garden, angle, true) { Garden = garden, Fence = (-w / 2 - aside, w / 2 - aside) });
            _built.Add(plan);
            return;
        }
        int share = area switch { District.Boudha or District.Residential => 60, District.NewRoad or District.Pashupati => 45, District.Baneshwor or District.Lazimpat => 30, _ => 35 };
        int n = w > 9.2f && random.Next(100) < share ? 2 : 1;
        float cut = n == 1 ? 0 : (.44f + .12f * random.NextSingle()) * w;
        Footing(p + turn.Z * (setback / 2), w, depth - setback, angle);
        for (int i = 0; i < n; i++)
        {
            float wide = n == 1 ? w : (i == 0 ? cut : w - cut), x = n == 1 ? 0 : i == 0 ? (cut - w) / 2 : cut / 2;
            // Few owners build to the same line, or use the whole plot.
            float back = random.Next(3) == 0 ? .5f + .5f * random.Next(3) : 0, deep = depth - back - random.Next(3) * .9f;
            var house = i == 0 && n == 1 ? plan : CityArchitecture.Plan(area, Mathf.RoundToInt(p.X * 3 + i * 131), Mathf.RoundToInt(p.Z * 3 - i * 57), wide);
            if (house.Style == Facade.Villa) house = house with { Style = Facade.Plaster, Top = Roof.Garden };
            var kit = new HouseKit(_parts, _m, house, p + turn * new Vector3(x, 0, depth / 2 - back), wide, deep - setback, angle, true);
            kit.Signs = ShopsUnder(kit, area, road, i == 0 ? first : -1, random);
            Lay(kit);
            _built.Add(house);
        }
    }

    // EVEREST_KTM_SEAMS: how many metres either side of every road to search for faces that fight for the same pixels, or "all".
    // EVEREST_KTM_GAP: how far apart two faces still count as one, in metres. The game stops after the search.
    private void CheckSeams()
    {
        static float? Number(string name) => float.TryParse(OS.GetEnvironment(name), System.Globalization.CultureInfo.InvariantCulture, out float n) ? n : null;
        float? reach = Number("EVEREST_KTM_SEAMS");
        var near = Roads.SelectMany(r => Enumerable.Range(0, (int)(r.Length / 6) + 1).Select(i => r.A.Lerp(r.B, i * 6 / r.Length)));
        var seams = new Seams(reach is null ? null : near, reach ?? 0, Grade.Height);
        _parts.Trace(seams);
        _m.Trace(seams);
        _root.GetTree().Quit(Math.Min(seams.Report(Number("EVEREST_KTM_GAP") ?? .003f), 100));
    }
}
