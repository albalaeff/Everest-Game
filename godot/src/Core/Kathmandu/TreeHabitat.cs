namespace Everest.Core.Kathmandu;

internal enum TreeSpecies { Pipal, Schima, Alder, Chir, Oak, Rhododendron }

/// <summary>Compressed terrain coordinates, not elevations above sea level.
/// See docs/nepal-trees.md for the forest belts behind the transitions.</summary>
internal static class TreeHabitat
{
    internal static TreeSpecies Valley(float height, float bank, float southSlope, float pick)
    {
        if (bank < 28 && height < 200 && pick < .84f) return TreeSpecies.Alder;
        // Graze the lower edge of each belt to avoid horizontal stripes on the hills.
        if (height > 185 + 55 * pick)
            return pick < .32f ? TreeSpecies.Rhododendron : TreeSpecies.Oak;
        if (height > 19 && southSlope > .045f && pick < .72f) return TreeSpecies.Chir;
        if (height < 30 && pick < .36f) return TreeSpecies.Pipal;
        return TreeSpecies.Schima;
    }
}
