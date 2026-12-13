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

/// <summary>A climber on the harness's side, as the packs need to know them: off their feet, or
/// dead.</summary>
public sealed record HarnessClimber(bool Falling, bool Dead);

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
