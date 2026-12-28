using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

internal static class PorterGap
{
    internal static (Vector2 Towards, float Distance) Between(Vector2 projected, Vector2 centers)
    {
        float distance = projected.Length();
        return distance < 1e-4f ? (Vector2.Zero, distance) : (projected / distance, distance);
    }
}
