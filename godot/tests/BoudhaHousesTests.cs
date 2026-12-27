using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.BoudhaHouses;
using static Everest.Core.Kathmandu.BoudhaPlan;
using static Everest.Core.Kathmandu.BoudhaSquare;

namespace Everest.Tests;

/// <summary>The houses round the square of Boudhanath: each its own, none in another's way or in the way of those who walk.</summary>
public class BoudhaHousesTests
{
    // The end walls or corner posts on both sides of a row of shops, the piers between them, and how wide a door or a stair is.
    private const float Ends = .6f, Pier = .24f, Narrow = 1.02f;

    private static Lot Lot(Plot p)
    {
        var (sin, cos) = MathF.SinCos(p.Turn);
        return new(p.X - sin * p.Depth / 2, p.Z - cos * p.Depth / 2, p.Width / 2, p.Depth / 2, p.Turn, 0);
    }

    private static IEnumerable<(SquareHouse House, Plot Plot)> Everyone() =>
        All.Select((h, i) => (h, Stand(i))).Concat(Waysides.Select(w => (w.House, Stand(w))));

    [Fact]
    public void The_ring_is_closed_but_for_four_lanes_four_alleys_and_two_monasteries()
    {
        var ways = new List<float>();
        for (int i = 0; i < All.Length; i++)
        {
            float to = All[i].To, from = All[(i + 1) % All.Length].From + (i + 1 == All.Length ? BoudhaPlan.Houses : 0);
            if (from - to < .001f) continue;
            float middle = (from + to) / 2 % BoudhaPlan.Houses;
            if (from - to > 1.9f) Assert.Contains(middle, Gompas);
            else if (from - to > .9f)
            {
                Assert.Equal(0, middle % (BoudhaPlan.Houses / 4f), 3);
                ways.Add(middle);
            }
            else Assert.Contains(Alleys, a => MathF.Abs(a.Bearing / BoudhaSquare.House - middle) < .001f);
        }
        Assert.Equal(4, ways.Count);
        Assert.Equal(4, Alleys.Length);
        // Wide enough for one, too narrow for a cart.
        foreach (var alley in Alleys) Assert.InRange(alley.Wide, 1.8f, 3.4f);
    }

    [Fact]
    public void No_house_stands_in_another_or_in_the_way()
    {
        var lots = Everyone().Select(e => Lot(e.Plot)).ToArray();
        for (int i = 0; i < lots.Length; i++)
        {
            for (int j = 0; j < i; j++) Assert.True(Lots.Gap(lots[i], lots[j]) > -.12f, $"{lots[i]} stands in {lots[j]}");
            // The middle of a wide front is a little nearer than its corners.
            Assert.True(Lots.Outside(lots[i], 0, 0) > KoraOut + 2.6f, $"{lots[i]} stands on the square");
            foreach (float bearing in new[] { 0, MathF.PI / 2 })
                for (float r = -LaneEnd; r < LaneEnd; r += .5f)
                    Assert.True(Lots.Outside(lots[i], MathF.Sin(bearing) * r, MathF.Cos(bearing) * r) > 3.1f, $"{lots[i]} stands in a lane");
        }
    }

    [Fact]
    public void Every_window_and_shop_has_the_room_it_needs()
    {
        foreach (var (house, plot) in Everyone())
        {
            foreach (var floor in house.Floors)
            {
                Assert.True(floor.Margin(plot.Width) > .12f, $"{floor} is too wide for its wall of {plot.Width}");
                Assert.True(floor.Sill + floor.High < house.Storey - .2f, $"{floor} is higher than its floor");
            }
            foreach (var (shops, wall) in new[] { (house.Shops, plot.Width), (house.Side, plot.Depth) })
            {
                if (shops.Length == 0 || shops[0].Trade == Storefront.Hall) continue;
                int narrow = shops.Count(s => s.Narrow);
                float room = wall - Ends - narrow * Narrow - (shops.Length - 1) * Pier;
                if (narrow < shops.Length) Assert.True(room / (shops.Length - narrow) > 1.9f, $"{shops.Length} bays along {wall} are too many");
                foreach (var shop in shops) Assert.InRange(shop.Sign, Storefront.Own, 35);
            }
        }
    }

    [Fact]
    public void They_look_as_if_each_was_built_by_somebody_else()
    {
        foreach (var row in new[] { All, Waysides.Select(w => w.House).ToArray() })
        {
            Assert.Equal(row.Length, row.Select(h => h.Wall).Distinct().Count());
            for (int i = 0; i < row.Length; i++)
            {
                var (one, next) = (row[i], row[(i + 1) % row.Length]);
                Assert.False(one.Floors[0] == next.Floors[0], "Neighbours have the same windows");
                Assert.False((one.Crest, one.Course, one.Storey, one.Brick) == (next.Crest, next.Course, next.Storey, next.Brick), "Neighbours have the same lines");
            }
        }
        Assert.Equal(Enum.GetValues<Crest>().Length, All.Select(h => h.Crest).Distinct().Count());
        Assert.Equal(Enum.GetValues<Light>().Length, All.SelectMany(h => h.Floors).Select(f => f.Light).Distinct().Count());
        // The same trade isn't next door to itself, but for the board over it.
        var shops = All.SelectMany(h => h.Shops).ToArray();
        for (int i = 1; i < shops.Length; i++) Assert.False(shops[i].Sells && shops[i] == shops[i - 1]);
        Assert.InRange(shops.Where(s => s.Sells).Select(s => s.Trade).Distinct().Count(), 18, 60);
    }

    [Fact]
    public void Nothing_stands_before_an_alley_a_stair_or_a_door()
    {
        // What is as wide as this, in houses of the ring.
        static float Wide(float metres) => metres / TableOut / BoudhaSquare.House;
        var ways = Alleys.Select(a => (At: a.Bearing / BoudhaSquare.House, Wide: Wide(a.Wide))).ToList();
        foreach (var house in All)
        {
            // From the left as one looks at them, which is from the higher numbers down.
            float width = (house.To - house.From) * BoudhaSquare.House * Fronts, x = Ends / 2;
            int narrow = house.Shops.Count(s => s.Narrow);
            float wide = (width - Ends - narrow * Narrow - (house.Shops.Length - 1) * Pier) / Math.Max(1, house.Shops.Length - narrow);
            foreach (var shop in house.Shops)
            {
                float bay = shop.Narrow ? Narrow : wide;
                if (shop.Narrow) ways.Add((house.To - (x + bay / 2) / width * (house.To - house.From), Wide(bay - .2f)));
                x += bay + Pier;
            }
        }
        foreach (var (at, long_) in Statues.Concat(Goods.Select(g => g.At)).Select(at => (at, TableLong)).Concat(Racks.Select(at => (at, 1.9f))).Append((LampHut, 3)))
            foreach (var way in ways)
                Assert.True(MathF.Abs(at - way.At) > (Wide(long_) + way.Wide) / 2, $"What stands at {at} is before the way in at {way.At}");
    }

    [Fact]
    public void The_shop_behind_a_table_sells_what_lies_on_it()
    {
        // By the numbers of Trading: which shops would put each kind of goods outside.
        var trades = new Dictionary<string, int[]>
        {
            ["bowls"] = [145, 11], ["shawls"] = [10, 9, 14], ["crafts"] = [139, 11, 145], ["lamps"] = [139, 145, 23], ["paper"] = [23, 25, 126, 7],
            ["masks"] = [139, 11, 22], ["beads"] = [139, 145, 110, 25]
        };
        foreach (var (at, sold) in Goods) Assert.Contains(House(at).Shops, s => trades[sold].Contains(s.Trade));
        foreach (float at in Statues) Assert.Contains(House(at).Shops, s => s.Trade is 139 or 25);
        static SquareHouse House(float at) => All.Single(h => h.From <= at && at < h.To);
    }
}
