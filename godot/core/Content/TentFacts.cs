using Everest.Simulation;

namespace Everest.Content;

/// <summary>An expedition dome's width and height at its peak, in metres: Base Camp's big one.</summary>
public sealed record DomeSize(double Width, double Height);

/// <summary>The tents' sizes, in metres, as the picture draws them: a camp's dome along its floor and
/// up to its peak, its front vestibule and the smaller one behind, and Base Camp's big dome across
/// and up.</summary>
/// <param name="Width">How wide its floor is, across: the 3D picture's (#314).</param>
public sealed record TentSizes(double Length, double Width, double Height, double Vestibule, double Tail, DomeSize Dome);

/// <summary>
/// The tents' numbers, from the knowledge base (content/facts/gear.json, time.json, #258): what
/// the stove takes to melt a litre of snow and to cook a meal, in the mountain's seconds and grams
/// of gas (the records give kilograms), the meal's water and energy, a nap's length and the hour
/// the alarm rings, a breakfast before the hour climbers leave Base Camp; and the tents' sizes
/// for the picture. A vestibule's reach is its ground over half the tent's width: it narrows to a
/// point.
/// </summary>
public sealed class TentFacts
{
    /// <summary>How near a tent's door a climber stands to go in, in metres along the ground: the
    /// engine's number, a long step, as <c>SlopePhysics.AT_LIP</c> is.</summary>
    public const double Reach = 1.25;

    /// <summary>The vestibule behind a tent covers half the ground of the one in front
    /// (gear.tent-vestibule's source gives both).</summary>
    private const double Tail = 0.5;
    private const double SecondsAMinute = 60;
    private const double SecondsAnHour = 3600;
    private const double GramsAKilogram = 1000;

    public TentFacts(KnowledgeBase knowledge)
    {
        double Number(string name) => knowledge.Number(name);
        const double minute = SecondsAMinute;
        const double hour = SecondsAnHour;
        const double gram = GramsAKilogram;
        Numbers = new TentNumbers(
            Reach: Reach,
            Melt: new MeltNumbers(
                Seconds: Number("gear.melt-minutes") * minute,
                Gas: Number("gear.melt-gas") * gram,
                Litres: 1),
            Meal: new MealNumbers(
                Seconds: Number("gear.meal-minutes") * minute,
                Gas: Number("gear.meal-gas") * gram,
                Water: Number("gear.meal-water"),
                Kcal: Number("gear.meal-energy")),
            Nap: Number("time.nap") * hour,
            Wake: (Number("time.base-camp-departure") - Number("time.breakfast")) * hour);
        Canister = Number("gear.gas-canister") * gram;
        var vestibule = 2 * Number("gear.tent-vestibule") / Number("gear.tent-width");
        Sizes = new TentSizes(
            Length: Number("gear.tent-length"),
            Width: Number("gear.tent-width"),
            Height: Number("gear.tent-height"),
            Vestibule: vestibule,
            Tail: vestibule * Tail,
            Dome: new DomeSize(Number("gear.dome-tent-width"), Number("gear.dome-tent-height")));
    }

    public TentNumbers Numbers { get; }

    public TentSizes Sizes { get; }

    /// <summary>The grams of gas a full canister holds.</summary>
    public double Canister { get; }
}
