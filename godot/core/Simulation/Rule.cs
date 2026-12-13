using System.Text.Json;

namespace Everest.Simulation;

/// <summary>What a rule is given on each step.</summary>
/// <param name="Step">How many steps came before this one.</param>
/// <param name="Seconds">The seconds played, on the simulation's clock.</param>
/// <param name="Actions">Every climber's actions of this step, in the scenario's order of climbers.</param>
/// <param name="Random">The expedition's one generator: every rule draws from it, in the rules' order.</param>
public sealed record Moment(int Step, double Seconds, IReadOnlyList<GameAction> Actions, SeededRandom Random);

/// <summary>
/// One part of the game's rules: the body, the oxygen, the weather, the slope physics, the agents.
/// Each is a class that holds its own state, and an expedition runs them in the order it's given.
/// The core only knows this interface: the agents and the physics sit above it, and it may not use
/// them (docs/conventions.md → Modules).
/// </summary>
public interface IRule
{
    /// <summary>Its key in a scenario's start and in a save: never change it once saves exist.</summary>
    string Name { get; }

    /// <summary>Takes its whole state from a scenario's start, or from a save.</summary>
    void Load(JsonElement state);

    /// <summary>Its whole state, as plain data: <see cref="Load"/> of it goes on exactly from here.</summary>
    JsonElement Save();

    /// <summary>Works out one step: the same state, moment and draws must give the same result.</summary>
    void Advance(Moment moment);

    /// <summary>The state a save from before this rule existed goes on with (#258), as a scenario
    /// would start it: a rule that has none (null) can't go on from such a save, and a new climb
    /// replaces it.</summary>
    JsonElement? Missing() => null;

    /// <summary>An agent's (#212): what the NPCs it steers do this step, worked out from what the
    /// last step left, before any rule advances, so every rule hears them with the players' actions
    /// (docs/conventions/simulation-core.md → The only door). The log keeps the players' alone: an
    /// agent's come again from its state, on a replay too. A rule that steers nobody has none.</summary>
    IReadOnlyList<GameAction> Act(Moment moment) => [];
}
