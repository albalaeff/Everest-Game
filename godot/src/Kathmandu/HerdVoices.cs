using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>What the dogs and cows are heard by.</summary>
internal sealed class HerdVoices
{
    internal float Muffled { get; set; }

    internal HerdVoices(Node3D root) => _ = root;

    internal void Step(float dt, IReadOnlyList<Herd.Animal> all, Vector3 viewer) => _ = (dt, all, viewer);
}
