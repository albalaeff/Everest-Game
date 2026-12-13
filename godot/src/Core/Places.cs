using System;
using System.Collections.Generic;

namespace Everest.Core;

/// <summary>
/// The benchmark's places (#393): where today's game is slowest on the laptop and where the Icefall
/// is most worth seeing, from Base Camp to the big crevasse. Each is a spot along the route, an
/// hour of the mountain's clock, and the way the head is turned from up the route (a yaw, to the
/// left) and tipped (a pitch, up).
/// </summary>
public static class Places
{
    public sealed record Place(string Name, string Title, double Along, double Hour, double Yaw, double Pitch);

    public static readonly IReadOnlyList<Place> All =
    [
        new("base-camp-night", "Base Camp at night", 6, 22.0, 0.0, -0.05),
        new("moraine-dawn", "The moraine at dawn", 16, 6.75, 0.0, 0.0),
        new("popcorn-wall", "The popcorn wall of ice", 80, 10.0, 0.0, 0.1),
        new("first-crevasse", "On the first crevasse's ladder", 52, 11.0, 0.0, -0.25),
        new("popcorn-field", "Among the popcorn's towers", 135, 12.0, 0.4, 0.05),
        new("maze-by-day", "The maze by day", 230, 13.0, 0.0, -0.1),
        new("slot", "In the slot", 280, 14.5, 0.0, 0.0),
        new("big-crevasse", "Over the big crevasse", 330, 15.5, 0.0, -0.15),
        new("looking-down", "Looking down into the big crevasse", 345, 12.0, 0.0, -1.2),
        new("up-the-valley", "Up the valley from the popcorn's top", 154, 9.0, 0.0, 0.12),
        new("prints-ahead", "Pemba's prints ahead in the morning sun", 137, 8.5, 0.0, -0.6),
        new("prints-behind", "Your own prints behind you", 140, 8.5, Math.PI, -0.55),
    ];
}
