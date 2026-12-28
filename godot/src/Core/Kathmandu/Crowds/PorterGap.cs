using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

internal static class PorterGap
{
    internal static (Vector2 Towards, float Distance) Between(Vector2 projected, Vector2 centers)
    {
        float distance = projected.Length();
        // Crossed reach points mean contact. The bodies still tell each porter which way is out.
        if (distance < 1e-4f || Vector2.Dot(projected, centers) < 0)
            return (centers == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(centers), 0);
        return (projected / distance, distance);
    }
}
