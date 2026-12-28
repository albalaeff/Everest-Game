using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu.Houses;

internal sealed partial class HouseKit
{
    /// <summary>How deep the room of the great wheel is, half its width, and how high the shelf at its back wall.</summary>
    internal const float HallDeep = 3.9f, HallHalf = 2.25f, Shelf = .92f;

    // The room of the great wheel: open to the square and level with it, so that one walks in and round. Painted as in the
    // monastery next door: a dark foot, a band of colours, light walls, red beams. The wheel and the figures are the Precinct's.
    private void Hall()
    {
        const float lintel = Head, ceiling = 2.98f, lined = .08f;
        float half = _width / 2;
        Color maroon = new("7a2a22"), red = new("a23a2b"), ochre = new("cf973d"), blue = new("33567f"), green = new("3d7360"), light = new("dfcd9c");
        Body(-half, half, -.1f, Deck, -HallDeep - lined, -_depth + Skinned, 0, false, false);
        Solid(-half, half, -.1f, First, -HallDeep, -_depth);
        Solid(-half, half, Head, First, 0, -HallDeep);
        // The painting lies on the walls in one plane, band over band.
        (float Low, float High, Color Paint)[] bands = [(-.05f, .98f, maroon), (.98f, 1.03f, ochre), (1.03f, 1.15f, green), (1.15f, 1.2f, ochre), (1.2f, 2.56f, light), (2.56f, 2.62f, blue), (2.62f, ceiling, red)];
        foreach (int e in new[] { -1, 1 })
        {
            float a = e < 0 ? -half : HallHalf, b = e < 0 ? -HallHalf : half;
            Solid(a, b, -.1f, Head, 0, -HallDeep);
            Block(_front, a, b, -.6f, Head, -Skinned, 0, _wall, _skin, HouseParts.Always);
            foreach (var (low, high, paint) in bands)
                Block(_front, e < 0 ? -HallHalf - lined : HallHalf, e < 0 ? -HallHalf : HallHalf + lined, low, high, -HallDeep, -Skinned, paint, _skin, shade: .82f);
            Put(Part.Post, _front, e * (HallHalf + .13f), .02f, .16f, .2f, lintel - .02f, .2f, red, red);
        }
        foreach (var (low, high, paint) in bands) Block(_front, -HallHalf, HallHalf, low, high, -HallDeep - lined, -HallDeep, paint, _skin, shade: .68f);
        Block(_front, -half, half, lintel, Deck, -Skinned, 0, _wall, _skin, HouseParts.Always, .8f);
        Block(_front, -HallHalf, HallHalf, ceiling, Deck, -HallDeep, -Skinned, blue, Skin.Timber, shade: .55f);
        // The middle one carries the wheel's axle.
        foreach (float z in new[] { -.62f, BoudhaPlan.Fronts - BoudhaSquare.WheelRoomOut, -2.78f })
        {
            Block(_front, -HallHalf, HallHalf, ceiling - .2f, ceiling, z - .1f, z + .1f, red, Skin.Timber, shade: .75f);
            Block(_front, -HallHalf, HallHalf, ceiling - .25f, ceiling - .2f, z - .06f, z + .06f, ochre, Skin.Timber, HouseParts.Near, .75f);
        }
        Block(_front, -HallHalf - .04f, HallHalf + .04f, -.9f, .03f, -HallDeep - .04f, .05f, new("8f8678"), Skin.Floor, shade: .85f);
        Block(_front, -half, half, -.9f, .02f, .05f, .34f, new("8b8478"), Skin.Floor);
        // Over the way in: a carved beam, ends of rafters in the five colours, a ledge, and cloth under it all.
        float reach = HallHalf + .36f;
        Block(_front, -reach, reach, lintel, lintel + .19f, -.02f, .24f, red, Skin.Carved);
        Block(_front, -reach, reach, lintel + .19f, lintel + .24f, -.02f, .29f, ochre, Skin.Timber);
        const int ends = 20;
        for (int i = 0; i < ends; i++)
        {
            float x = ((i + .5f) / ends * 2 - 1) * reach;
            Block(_front, x - .065f, x + .065f, lintel + .24f, lintel + .34f, -.02f, .33f, (i % 5) switch { 0 => blue, 1 => light, 2 => red, 3 => green, _ => ochre }, Skin.Timber, HouseParts.Near);
        }
        Block(_front, -reach, reach, lintel + .34f, lintel + .4f, -.02f, .39f, maroon, Skin.Timber);
        for (int i = 0; i < 5; i++) Put(Part.Valance, _front, (i - 2) * 2 * HallHalf / 5, lintel, -.16f, 2 * HallHalf / 5, .32f, 1, i % 2 == 0 ? maroon : ochre, i % 2 == 0 ? ochre : maroon);
        // The shelf at the back wall, lacquered, hung with cloth.
        Block(_front, -1.25f, 1.25f, .03f, Shelf - .05f, -HallDeep, -HallDeep + .36f, maroon, Skin.Timber, shade: .7f);
        Block(_front, -1.3f, 1.3f, Shelf - .05f, Shelf, -HallDeep, -HallDeep + .42f, red, Skin.Enamel, shade: .8f);
        for (int i = 0; i < 2; i++) Put(Part.Valance, _front, (i - .5f) * 1.25f, Shelf - .05f, -HallDeep + .36f, 1.25f, .5f, .6f, ochre, maroon, shade: .85f);
        Solid(-1.3f, 1.3f, 0, 1.6f, -HallDeep + .42f, -HallDeep);
        GroundBackOnly();
    }
}
