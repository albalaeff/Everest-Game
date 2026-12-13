namespace Everest.Simulation;

// The tents' types that other parts of the game meet them by, ported ahead of the rule (#399): the
// ground the tents stand on, the bottles their stoves fill, and who sleeps in them. The piece that
// ports `tents.ts` adds the rest here (its numbers, camps, doors and views), and the rule in
// Tents.cs. What a climber does in a tent, Chore, is in GameAction.cs, with the action that starts
// it: its Stop is the action's own, no chore of the tent's.

/// <summary>A climber as the slope has them, as the tents need to know them: off their feet, dead,
/// down with a bone broken, whom they carry on their back (#241), and whether they stand on the
/// trail, where the tents' doors face, or off it across the glacier (free movement, #338).</summary>
public sealed record CampgroundClimber(bool Falling, bool Dead, bool Down, string? Carrying, bool OnTrail);

/// <summary>Who's on the ground and who's under cover: the slope physics, which sits above the
/// core.</summary>
public interface ICampground
{
    /// <summary>Every living climber on the slope.</summary>
    IReadOnlyList<string> Climbers { get; }

    double Along(string id);

    CampgroundClimber Climber(string id);

    /// <summary>Takes a climber in under cover, where they stay put whatever their keys say, or
    /// lets them out again.</summary>
    void Shelter(string id, bool inside);
}

/// <summary>The water in the climbers' bottles: the packs'.</summary>
public interface IFlasks
{
    /// <summary>The litres a climber carries.</summary>
    double Water(string id);

    /// <summary>How many more litres their bottles hold.</summary>
    double Room(string id);

    /// <summary>Pours <paramref name="litres"/> into their bottles, as far as there's room, or out of
    /// them below nought.</summary>
    void Pour(string id, double litres);
}

/// <summary>Who eats and sleeps: the body.</summary>
public interface ISleeper
{
    void Eat(string id, double kcal);

    /// <summary>They sleep through the mountain's time this step lives: a step's, or a skipped
    /// night's.</summary>
    void Sleep(string id);
}
