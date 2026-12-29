using System.Text.Json.Serialization;

namespace Everest.Simulation;

// The tents' types that other parts of the game meet them by, ported ahead of the rule (#399): the
// ground the tents stand on, the bottles their stoves fill, and who sleeps in them. The piece that
// ports `tents.ts` adds the rest here (its numbers, camps, doors and views), and the rule in
// Tents.cs. What a climber does in a tent, Chore, is in GameAction.cs, with the action that starts
// it: its Stop is the action's own, no chore of the tent's.

/// <summary>A climber as the slope has them, as the tents need to know them: off their feet, dead,
/// down with a bone broken, who they carry or who carries them (#241), and whether they are on the
/// trail, where the tents' doors face, or off it across the glacier (free movement, #338).</summary>
public sealed record CampgroundClimber(
    bool Falling, bool Dead, bool Down, string? Carrying, bool OnTrail, string? CarriedBy = null);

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

/// <summary>What a chore can't begin for want of: gas for the stove, a meal to cook, the water for
/// it, room in the bottles for more, or a guitar in the camp.</summary>
public enum Lack
{
    Gas,
    Meals,
    Water,
    Room,
    Guitar,
}

/// <summary>Melting snow: the mountain's seconds and the grams of gas a potful takes, and the litres
/// of water it gives.</summary>
public sealed record MeltNumbers(double Seconds, double Gas, double Litres);

/// <summary>A meal: the mountain's seconds it takes to cook and eat, the grams of gas and the litres
/// of water it takes, and its kcal.</summary>
public sealed record MealNumbers(double Seconds, double Gas, double Water, double Kcal);

/// <summary>The tents' numbers, from the knowledge base.</summary>
/// <param name="Reach">How near a tent's door a climber stands to go in, in metres along the ground.</param>
/// <param name="Melt">Melting snow.</param>
/// <param name="Meal">A meal.</param>
/// <param name="Nap">A nap's seconds.</param>
/// <param name="Wake">The hour a night's sleep ends at, the alarm's: seconds since midnight.</param>
public sealed record TentNumbers(double Reach, MeltNumbers Melt, MealNumbers Meal, double Nap, double Wake);

/// <summary>A camp's tents as a scenario pitches them: where each one's door is, along the ground;
/// the grams of gas and the meals its tents hold, null for what it never runs out of, as Base Camp's
/// kitchen doesn't; and whether there's a guitar.</summary>
public sealed record TentCamp(
    string Id,
    IReadOnlyList<double> Doors,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Gas,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Meals,
    bool Guitar);

/// <summary>The camps a scenario pitches, and who sleeps as the players do.</summary>
/// <param name="Npcs">The climbers an agent steers, a Sherpa: a night is skipped once the players
/// sleep, whatever these do, and they sleep through it too.</param>
public sealed record TentStart(IReadOnlyList<TentCamp> Camps, IReadOnlyList<string> Npcs);

/// <summary>A tent's door a climber stands at, outside it: the camp, which of its tents, and where
/// the door is along the ground.</summary>
public sealed record TentDoor(string Camp, int Tent, double Along);

/// <summary>A sleep in a tent, by the mountain's seconds it began and ended at.</summary>
public sealed record SleepTime(double From, double To);

/// <summary>A climber's tent as the rest of the game sees it, while they're in it: the camp and
/// which of its tents; the chore in hand, how far through it is, 0 to 1, nought for the guitar, and
/// how many of the mountain's seconds it takes in all, nought untimed (#278); the grams of gas and
/// the meals the camp has, null for what it never runs out of; whether there's a guitar; what each
/// chore lacks to begin, if anything; and their last sleep here.</summary>
public sealed record TentView(
    string Camp,
    int Tent,
    Chore? Chore,
    double Progress,
    double Whole,
    double? Gas,
    double? Meals,
    bool Guitar,
    IReadOnlyDictionary<Chore, Lack?> Lacks,
    SleepTime? Slept);
