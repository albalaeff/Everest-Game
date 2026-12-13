using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Simulation;

namespace Everest.Core.BaseCamp;

/// <summary>How heavy a load is, by the share of a full one it is: light, loaded past 55 %, heavy past
/// 75 % (today's pack meter).</summary>
public enum Load
{
    Light,
    Loaded,
    Heavy,
}

/// <summary>
/// The pack chosen at Base Camp (#489, as today's `PackScreen`): from Base Camp's store, which never
/// runs out, as many of each thing as a climber carries (<c>PackNumbers.Most</c>) or none, starting
/// from the last climb's pack, or the route's, the guide's list; what it weighs, and what the climber carries in all with
/// what they have on them besides.
/// </summary>
public sealed class PackChoice
{
    /// <summary>The load the meter is full at, in kilograms: a porter's, twice a client's (today's).</summary>
    public const double FullLoad = 20;

    /// <summary>The things of a pack, in the order the screens show them.</summary>
    public static readonly IReadOnlyList<PackItem> Items = Enum.GetValues<PackItem>();

    private readonly PackNumbers _numbers;
    private readonly Dictionary<PackItem, double> _counts;

    /// <param name="packed">The route's pack for the player.</param>
    /// <param name="kept">The pack chosen for the last climb, which this one starts from instead.</param>
    public PackChoice(PackNumbers numbers, PackOf packed, IReadOnlyDictionary<PackItem, double>? kept = null)
    {
        _numbers = numbers;
        Base = packed.Base;
        var start = kept ?? packed.Items;
        _counts = Items.ToDictionary(item => item, item => Math.Clamp(Math.Round(start.GetValueOrDefault(item)), 0, numbers.Most[item]));
    }

    /// <summary>What the climber has on them besides the pack, in kilograms.</summary>
    public double Base { get; }

    /// <summary>The pack as chosen, each thing by how many.</summary>
    public IReadOnlyDictionary<PackItem, double> Counts => _counts;

    /// <summary>What the pack weighs, in kilograms, and what the climber carries in all.</summary>
    public double Weight => Packs.Weight(_counts, _numbers);

    public double Total => Base + Weight;

    /// <summary>How full the meter is, and how heavy the load reads.</summary>
    public double Share => Math.Clamp(Total / FullLoad, 0, 1);

    public Load Load => Share > 0.75 ? Load.Heavy : Share > 0.55 ? Load.Loaded : Load.Light;

    /// <summary>The name a thing has in content/pack.json and icons/: "ice-tool".</summary>
    public static string Name(PackItem item) => item switch
    {
        PackItem.Jumar => "jumar",
        PackItem.IceTool => "ice-tool",
        PackItem.Water => "water",
        PackItem.Food => "food",
        PackItem.Oxygen => "oxygen",
        PackItem.FirstAid => "first-aid",
        PackItem.RescueKit => "rescue-kit",
        _ => throw new ArgumentException($"{item} isn't a thing of a pack"),
    };

    /// <summary>The most of a thing a climber carries.</summary>
    public int Most(PackItem item) => (int)_numbers.Most[item];

    /// <summary>What the thing's count weighs, in kilograms.</summary>
    public double Kilograms(PackItem item) => _counts[item] * _numbers.Weights[item];

    /// <summary>Takes <paramref name="by"/> more of a thing, or leaves some, within none and the most;
    /// true if the pack changed.</summary>
    public bool Step(PackItem item, int by) => Set(item, _counts[item] + by);

    /// <summary>Packs <paramref name="count"/> of a thing, held within none and the most; true if the
    /// pack changed.</summary>
    public bool Set(PackItem item, double count)
    {
        var held = Math.Clamp(count, 0, _numbers.Most[item]);
        if (held == _counts[item])
        {
            return false;
        }
        _counts[item] = held;
        return true;
    }
}
