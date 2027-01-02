using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

// Read the finished city once. No new plots, collision surfaces or RNG draws.
public partial class City
{
    internal GuideGround GuideGround() => new(_valley.GuideLots, _valley.GuideTrees,
        _valley.Stores.Select(room => (room.Position, room.Basis.Z)).ToArray());
}

internal sealed partial class Valley
{
    internal static CityGuide.Sites GuideSites => new(Civic.Dharahara, Civic.Singha,
        Civic.Lazimpat, Civic.Baluwatar, Hill, Pashupati, Krishna);
    internal IEnumerable<Lot> GuideLots => _lots.All;
    internal IEnumerable<Vector3> GuideTrees => _trees;
}

internal sealed partial class CityGuide
{
    internal CityGuide(float width) : this(width, Valley.GuideSites) { }
}
