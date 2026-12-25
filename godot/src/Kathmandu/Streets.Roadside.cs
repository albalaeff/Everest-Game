using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>What stands in the carriageway by the kerb and narrows it: parked cars, fruit carts, holes in the road.</summary>
internal static partial class Streets
{
    // Left clear for the player's first drive, and for the checks that walk and drive there.
    private static readonly (Vector3 A, Vector3 B)[] Open =
        [(Airport, Gate), (Gate, Bridge), (Bridge, Gaushala), (Maitidevi, Dillibazar), (P(-61, 371), P(181, 366))];

    private static bool Clear(Way way) => !Array.Exists(Open, o => Lies(way, o.A, o.B) || Lies(way, o.B, o.A));

    private static bool Lies(Way way, Vector3 a, Vector3 b) =>
        System.Numerics.Vector2.DistanceSquared(way.From.Middle, Plan(a)) < 1 && System.Numerics.Vector2.DistanceSquared(way.To.Middle, Plan(b)) < 1;

    /// <summary>How likely an animal is to live on a street. The cows keep to the temples and the vegetable markets.</summary>
    internal static float Grazing(Way way) => Clear(way) ? .4f + 2 * Math.Max(0, 1 - System.Numerics.Vector2.Distance(way.At(way.Length / 2, 0), Plan(Gaushala)) / 260) + way.Pull * .3f : 0;

    /// <summary>Line the streets with what is left standing in them, the busier the neighbourhood the more of it.</summary>
    internal static List<(Way Way, Fixture Thing)> Roadside(RoadMap map)
    {
        var chance = new Random(4711);
        var all = new List<(Way, Fixture)>();
        int works = 0;
        foreach (var way in map.Ways)
        {
            if (way.Use == RoadUse.Lane || way.Half < 4.9f || way.Back == null || !Clear(way)) continue;
            float s = way.Start + 26 + 30 * chance.NextSingle(), pull = Busy(way.At(way.Length / 2, 0));
            while (s < way.End - 48)
            {
                float draw = chance.NextSingle();
                bool wide = way.Half >= 5.9f;
                // A bus still gets past all of it on its own side. In a narrower street only past a barrow.
                string kind = wide && works < 4 && draw < .1f ? "Works" : !wide || draw < .1f + .22f * pull ? "Cart"
                    : chance.Next(10) switch { 0 or 1 or 2 => "Kite", 3 or 4 => "Crest", 5 => "Volt", 6 or 7 => "Rank", _ => "Ridge" };
                var (length, width) = kind switch { "Works" => (8.4f, 2.5f), "Cart" => (3.3f, 1.15f), _ => (Machine.Of(kind).Length, Machine.Of(kind).Width) };
                float left = way.Half - (kind == "Cart" ? .12f : kind == "Works" ? 0 : .2f);
                // Buses pull in at their stops and swing out again, and doors and side streets are left free.
                if (way.Stops.All(at => s > at + 12.5f || s + length < at - 22))
                {
                    var thing = new Fixture(kind, s, s + length, left - width, left);
                    way.Block(thing);
                    all.Add((way, thing));
                    if (kind == "Works") works++;
                }
                s += length + (chance.NextSingle() < .3f ? 2 + 2 * chance.NextSingle() : (55 + 150 * chance.NextSingle()) / pull);
            }
        }
        return all;
    }
}
