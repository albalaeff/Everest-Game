namespace Everest.Simulation;

// The packs' types that other parts of the game meet them by, ported ahead of the rule (#399):
// the shoulders that carry them, the harness the gear goes on, and the oxygen's bottles. The piece
// that ports `packs.ts` adds the rest here (the counts, the numbers, the camps' stores, the views),
// and the rule in Packs.cs. What goes in a pack, PackItem, is in GameAction.cs, with the action that
// takes and leaves it.

/// <summary>Whose shoulders the packs are on: the body, which carries the load, drinks and eats.</summary>
public interface IShoulders
{
    void Carry(string id, double kilograms);

    void Drink(string id, double litres);

    void Eat(string id, double kcal);
}

/// <summary>How many first-aid kits and rescue kits a climber has used up since they set off
/// (#241).</summary>
public sealed record KitsUsed(int FirstAid, int RescueKit);

/// <summary>The climber's physical state as seen by the pack rules.</summary>
public sealed record HarnessClimber(bool Falling, bool Dead)
{
    /// <summary>Whether injury or rescue carry keeps the climber off their feet.</summary>
    public bool DownOrCarried { get; init; }
}

/// <summary>What the packs put on a climber's harness: the jumar, how many ice tools they climb
/// with, and the kits a rescue takes.</summary>
public sealed record HarnessGear(bool Jumar, double Tools, bool FirstAid, bool RescueKit);

/// <summary>Where the climbers are and what's on their harness: the slope physics, which uses the
/// jumar and the ice tools, and the kits a rescue takes, and says how many of them each climber has
/// used up so far (#241).</summary>
public interface IHarness
{
    double Along(string id);

    HarnessClimber Climber(string id);

    void Equip(string id, HarnessGear gear);

    KitsUsed KitsSpent(string id);
}

/// <summary>A climber's bottles of oxygen, as the oxygen system counts them.</summary>
public sealed record BottlesClimber(double Bottles);

/// <summary>The bottles of oxygen a climber carries: the oxygen system counts them, and breathes
/// them.</summary>
public interface IBottles
{
    BottlesClimber Climber(string id);

    void Stock(string id, double bottles);
}

/// <summary>The pack's numbers, from the knowledge base: what one of each weighs in kilograms, a
/// litre for the water; the most of each a climber carries; the litres a drink takes; and the kcal
/// in a bar. A count of each item (<c>PackCounts</c>) has every item in it: units of the jumar,
/// the tool, the kits, the bars and the bottles, litres of water.</summary>
public sealed record PackNumbers(
    IReadOnlyDictionary<PackItem, double> Weights,
    IReadOnlyDictionary<PackItem, double> Most,
    double Sip,
    double Bar);

/// <summary>A camp's stretch of the ground and what it holds: how many of each, and the items it
/// never runs out of, as Base Camp's stores don't, or a camp's water, melted from its snow.</summary>
public sealed record CampStore(
    string Id,
    double From,
    double To,
    IReadOnlyDictionary<PackItem, double> Stock,
    IReadOnlyList<PackItem> Endless);

/// <summary>A climber's pack as they set off, and the load they carry besides it, in kilograms.</summary>
public sealed record PackOf(string Id, double Base, IReadOnlyDictionary<PackItem, double> Items);

/// <summary>Every climber's pack as they set off, and the camps' stores.</summary>
public sealed record PackStart(IReadOnlyList<PackOf> Climbers, IReadOnlyList<CampStore> Camps);

/// <summary>A climber's pack as the rest of the game sees it: what's in it, what it weighs, the camp
/// they stand in, if any, and what that camp holds: null for an item it never runs out of.</summary>
public sealed record PackView(
    IReadOnlyDictionary<PackItem, double> Items,
    double Weight,
    string? Camp,
    IReadOnlyDictionary<PackItem, double?>? Stock);
