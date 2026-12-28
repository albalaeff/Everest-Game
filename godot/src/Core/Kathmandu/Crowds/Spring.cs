using System;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Something that goes over to a new value as a limb does: it gathers speed, slows down again and does not go
/// past. The same however long a tick is.</summary>
internal struct Spring
{
    internal float At, Speed;

    /// <summary>One tick towards a value. With a haste of 10 most of the way takes a third of a second.</summary>
    internal float Go(float to, float haste, float dt)
    {
        float off = At - to, drive = (Speed + off * haste) * dt, left = MathF.Exp(-haste * dt);
        At = to + (off + drive) * left;
        Speed = (Speed - drive * haste) * left;
        return At;
    }
}
