using System;
using System.Collections.Generic;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu.Crowds;

/// <summary>What people have in their hands: one batch for every kind of thing and level of detail.</summary>
internal sealed class Handful
{
    private const int Initial = 192, Stride = 16;

    private sealed class Batch
    {
        internal MultiMesh Mesh = null!;
        internal float[] Rows = new float[Initial * Stride];
        internal int Count;
    }

    private readonly Dictionary<(Good, int), Batch> _batches = [];
    private readonly Vector3 _origin;
    private int _requested;
    internal (int Requested, int Submitted, int Dropped) Counts { get; private set; }

    /// <summary>For people who stay within some 90 m of <paramref name="origin"/>.</summary>
    internal Handful(Node3D root, string name, Vector3 origin, Material surface, IEnumerable<Good> goods)
    {
        _origin = origin;
        foreach (var good in goods)
            for (int level = 0; level < Wares.Levels; level++)
            {
                var batch = new Batch
                {
                    Mesh = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Wares.Mesh(good, level), InstanceCount = Initial,
                        VisibleInstanceCount = 0, CustomAabb = new(new(-90, -12, -90), new(180, 24, 180))
                    }
                };
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"{name}Held{good}{level}", Multimesh = batch.Mesh, MaterialOverride = surface, Position = origin, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
                    CastShadow = level == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
                _batches[(good, level)] = batch;
            }
    }

    /// <summary>One thing in this frame, so many metres from the eye.</summary>
    internal void Show(Good good, Transform3D at, Color tint, float far)
    {
        _requested++;
        var batch = _batches[(good, far < 5 ? 0 : far < 11 ? 1 : 2)];
        // Retain the largest buffer needed by this good at this detail level.
        if (batch.Count * Stride == batch.Rows.Length) Array.Resize(ref batch.Rows, batch.Rows.Length * 2);
        Wares.Put(batch.Rows, batch.Count++, at with { Origin = at.Origin - _origin }, tint);
    }

    /// <summary>That was all of them.</summary>
    internal void Send()
    {
        int submitted = 0;
        foreach (var batch in _batches.Values)
        {
            if (batch.Count > 0)
            {
                int room = batch.Rows.Length / Stride;
                if (batch.Mesh.InstanceCount != room) batch.Mesh.InstanceCount = room;
                batch.Mesh.Buffer = batch.Rows;
            }
            if (batch.Mesh.VisibleInstanceCount != batch.Count) batch.Mesh.VisibleInstanceCount = batch.Count;
            if (batch.Count > 0) submitted += batch.Mesh.VisibleInstanceCount;
            batch.Count = 0;
        }
        Counts = (_requested, submitted, _requested - submitted);
        _requested = 0;
    }
}
