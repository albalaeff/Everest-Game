namespace Everest.Core.Camps;

/// <summary>What the core says of the player and their tent this frame (#454): which camp's tent,
/// which of its tents, what they're doing in it (today's chores: "melt", "cook", "nap", "sleep" or
/// none), the camp's gas in grams (none: not counted), its meals left (none: not counted), and how
/// far through the chore they are, 0 to 1.</summary>
public sealed record InTent(string Camp, int Index, string? Chore, double? Gas, int? Meals, double Progress);

/// <summary>
/// The way into a tent and out of it, as the climb asks for it each frame (#454, agreed with #451):
/// the climb hands over whether the core has the player sheltered, the tent it has them in, where
/// they stand on the trail, the way their body faces and where they look; the camps answer with
/// the body and the look while the way through the door carries them, or none: the body stands
/// where the physics has it and the look is the player's own. The camps also open the tent's door,
/// show its inside, light its lantern and the light inside it from the same answer.
/// </summary>
public interface ITentPassage
{
    /// <param name="seconds">How long since the last frame.</param>
    /// <param name="sheltered">Whether the core has the player in a tent.</param>
    /// <param name="tent">The tent it has them in, if any.</param>
    /// <param name="standing">Where they stand on the trail (<c>Trail.Place(view, side)</c>), their
    /// body's heading, and the look's yaw and pitch.</param>
    Passing? Pass(double seconds, bool sheltered, InTent? tent, Standing standing);
}
