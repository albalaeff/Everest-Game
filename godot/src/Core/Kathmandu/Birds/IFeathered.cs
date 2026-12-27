using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>A bird as it is drawn: where, how big, in what attitude.</summary>
public interface IFeathered
{
    /// <summary>The middle of its body.</summary>
    Vector3 At { get; }
    float Size { get; }
    /// <summary>How hard the air bends its open feathers up; negative on the upstroke.</summary>
    float Load { get; }
    /// <summary>0 open, 1 shut.</summary>
    float Lid { get; }
    /// <summary>Tells its plumage apart: a half or more after the point is a male's.</summary>
    float Seed { get; }
    /// <summary>Writes its bones as three rows of a matrix each, twelve numbers a bone.</summary>
    void Write(Span<float> bones);
}
