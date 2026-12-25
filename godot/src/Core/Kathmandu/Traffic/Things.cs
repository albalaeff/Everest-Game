using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>Something that stands in part of a street for good: a parked van, a barrow, a hole with its barriers.
/// Stations and offsets as the way it is listed under counts them.</summary>
internal sealed record Fixture(string Kind, float From, float To, float Right, float Left);

/// <summary>A door is the room that somebody getting in or out of a car needs beside it.</summary>
internal enum PasserKind { Person, Dog, Cow, Player, Car, Door }

/// <summary>Somebody on the road who is not part of the traffic, as a driver sees them.</summary>
internal readonly record struct Passer(PasserKind Kind, Footprint Box, Vector2 Going, bool Rests = false);

/// <summary>Why a horn sounds.</summary>
internal enum HornReason { Passing, Bend, Warning, Impatience, Presence }

internal readonly record struct Honk(Vehicle From, HornReason Reason);
