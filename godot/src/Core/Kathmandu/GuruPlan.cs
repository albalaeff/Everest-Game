namespace Everest.Core.Kathmandu;

/// <summary>Local to the middle of the entrance. The square is at positive Z.
/// Photographic constraints and the dimensions inferred between them are in docs/guru-lhakhang.md.</summary>
internal static class GuruPlan
{
    internal const float HalfWidth = 8.2f, Divider = 4.24f, Front = 2.04f, Rear = 6.1f;
    internal const float Porch = .34f, Balcony = 5.38f, RoofY = 10.42f, Cap = 11.36f;
    internal const float Left = 5.22f, Right = 7.06f, Spine = 6.14f, Width = 1.72f;
    internal enum Direction { In, Across, Out }

    internal readonly record struct Flight(float X, float Z, float Base, Direction Way,
        float Width, int Count, float Going, float Rise)
    {
        internal float Top => Base + Count * Rise;
        internal float Run => Going * Count;
    }

    internal static readonly Flight Entrance = new(0, .64f, 0, Direction.In, 10.8f, 2, .32f, .17f);
    internal static readonly Flight[] Flights = [.. Storey(Porch), .. Storey(Balcony)];

    private static Flight[] Storey(float y)
    {
        const float rise = .18f, going = (Rear - Front) / 13;
        return [
            new(Left, -Front, y, Direction.In, Width, 13, going, rise),
            new(Spine - .32f, -6.84f, y + 13 * rise, Direction.Across, 1.48f, 2, .32f, rise),
            new(Right, -Rear, y + 15 * rise, Direction.Out, Width, 13, going, rise)
        ];
    }
}
