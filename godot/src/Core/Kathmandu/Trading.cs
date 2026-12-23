using System;

namespace Everest.Core.Kathmandu;

/// <summary>What fills a shop seen from the street.</summary>
internal enum Stock { Packets, Cloth, Glazed, Produce, Hardware, Tyres, Gas, Tanks }

/// <summary>The city's trades. Boards 0 to 31 are lettered in kt_signs.svg and belong to the old streets' shops,
/// those from <see cref="City"/> on are painted in city_signs.jpg (tools/paint-city-signs.mjs).</summary>
internal static class Trading
{
    internal const int City = 100;
    internal const int Painted = 48;
    /// <summary>The painted boards that have a square sign to hang out over the walk.</summary>
    internal const int Hanging = 32;

    private static readonly int[] Everyday = [100, 100, 104, 107, 107, 108, 111, 112, 113, 118, 120, 122, 124, 131, 133, 135, 137, 138, 143, 144, 27, 17, 20, 21, 26, 19, 16];
    private static readonly int[] Works = [106, 115, 121, 125, 128, 129, 136, 140, 142, 146, 147];
    private static readonly int[] Offices = [101, 102, 103, 109, 114, 116, 120, 123, 126, 127, 132, 134, 141, 104, 111];
    private static readonly int[] Fashion = [101, 102, 102, 105, 109, 110, 112, 117, 119, 119, 122, 130, 135, 137, 16, 29, 15, 28, 31, 9];
    private static readonly int[] Travel = [116, 117, 117, 126, 127, 139, 145, 131, 143, 24, 2, 5, 7, 3, 4, 22, 30, 11, 1, 25, 10, 31];
    // Thangkas, singing bowls, shawls and cafés round the old squares and the stupa.
    private static readonly int[] Craft = [0, 11, 25, 10, 23, 7, 22, 28, 4, 8, 1, 139, 139, 145, 145, 126, 110];

    /// <summary>A trade that belongs in this part of the city.</summary>
    internal static int Draw(District area, Random random)
    {
        int roll = random.Next(100);
        var from = area switch
        {
            District.Basantapur or District.Patan => roll < 75 ? Craft : Everyday,
            District.Boudha => roll < 55 ? Craft : roll < 80 ? Everyday : Travel,
            District.Bhaktapur => roll < 35 ? Craft : Everyday,
            District.NewRoad => roll < 80 ? Fashion : Offices,
            District.Thamel => roll < 80 ? Travel : Everyday,
            District.Lazimpat => roll < 45 ? Offices : roll < 75 ? Travel : Everyday,
            District.Baneshwor => roll < 42 ? Offices : roll < 68 ? Works : Everyday,
            District.Baluwatar => roll < 40 ? Offices : Everyday,
            District.Pashupati => roll < 20 ? Craft : Everyday,
            _ => roll < 22 ? Works : roll < 38 ? Offices : Everyday
        };
        return from[random.Next(from.Length)];
    }

    internal static Stock Stock(int trade) => trade switch
    {
        3 or 9 or 10 or 14 or 18 or 24 or 105 or 119 or 128 or 135 or 137 or 144 or 146 => Everest.Core.Kathmandu.Stock.Cloth,
        2 or 5 or 7 or 15 or 16 or 17 or 28 or 29 or 30 or 101 or 102 or 103 or 108 or 109 or 110 or 114 or 116 or 117 or 120 or 123
            or 126 or 127 or 130 or 132 or 134 or 141 => Everest.Core.Kathmandu.Stock.Glazed,
        20 or 27 or 100 or 118 => Everest.Core.Kathmandu.Stock.Produce,
        106 or 121 or 129 or 136 => Everest.Core.Kathmandu.Stock.Hardware,
        115 or 125 or 147 => Everest.Core.Kathmandu.Stock.Tyres,
        138 => Everest.Core.Kathmandu.Stock.Gas,
        140 or 142 => Everest.Core.Kathmandu.Stock.Tanks,
        _ => Everest.Core.Kathmandu.Stock.Packets
    };
}
