using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

// Read the finished city once. No new plots, collision surfaces or RNG draws.
public partial class City
{
    internal GuideGround GuideGround() => new(_valley.GuideLots, _valley.GuideTrees,
        _valley.Fronts.Where(f => f.Open).Select(f => (f.Wall, f.Normal)).ToArray());
}

internal sealed partial class Valley
{
    internal IEnumerable<Lot> GuideLots => _lots.All;
    internal IEnumerable<Vector3> GuideTrees => _trees;
}
