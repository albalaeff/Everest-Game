using System;
using Everest.Core.Kathmandu.Birds;
using Godot;
using static Everest.Kathmandu.PigeonLoft;

namespace Everest.Kathmandu.Birds;

/// <summary>What the birds do to the river: rings where it is struck, wakes, and their reflections. The river's shader draws them.</summary>
internal sealed class Ripples(ShaderMaterial water, float flow)
{
    // As many as the shader has room for.
    private const int Rings = 20, Swimmers = 4;
    private const float Life = 4;
    private readonly Vector4[] _rings = new Vector4[Rings];
    private readonly Vector4[] _bodies = new Vector4[Swimmers], _heads = new Vector4[Swimmers], _wakes = new Vector4[Swimmers];
    private int _next;
    private bool _still;

    internal void Ring(Vector3 at, float loud)
    {
        _rings[_next] = new(at.X, at.Z, .001f, loud);
        _next = (_next + 1) % Rings;
    }

    internal void Step(float dt, Raft raft, Vector3 eye)
    {
        var from = new Vector2(1e9f, 1e9f);
        var to = -from;
        void Reach(float x, float z, float by)
        {
            from = from.Min(new Vector2(x, z) - Vector2.One * by);
            to = to.Max(new Vector2(x, z) + Vector2.One * by);
        }
        for (int i = 0; i < Rings; i++)
        {
            ref var r = ref _rings[i];
            if (r.Z <= 0) continue;
            // They spread while the stream carries them.
            (r.Y, r.Z) = (r.Y + flow * dt, r.Z + dt);
            if (r.Z > Life) r = default;
            else Reach(r.X, r.Y, .3f + .45f * r.Z);
        }
        // The nearest birds only.
        int n = 0;
        Span<float> far = stackalloc float[Swimmers];
        Array.Clear(_bodies);
        foreach (var bird in raft.Birds)
        {
            var at = G(bird.At);
            float d = at.DistanceTo(eye), high = at.Y - raft.River.Water;
            if (d > 45 || high > 1.6f) continue;
            int slot = n < Swimmers ? n++ : -1;
            if (slot < 0)
            {
                for (int i = 0; i < Swimmers; i++)
                    if (far[i] > d && (slot < 0 || far[i] > far[slot])) slot = i;
                if (slot < 0) continue;
            }
            far[slot] = d;
            var head = at + G(bird.Pose.HeadAt) * bird.Size;
            _bodies[slot] = new(at.X, high, at.Z, bird.Size);
            _heads[slot] = new(head.X, head.Y - raft.River.Water, head.Z, 0);
            _wakes[slot] = new(MathF.Sin(bird.Yaw), MathF.Cos(bird.Yaw), bird.Swimming, 0);
        }
        for (int i = 0; i < n; i++) Reach(_bodies[i].X, _bodies[i].Z, 4);
        bool still = from.X > to.X;
        if (still && _still) return;
        _still = still;
        water.SetShaderParameter("stirred", new Vector4(from.X, from.Y, to.X, to.Y));
        water.SetShaderParameter("rings", _rings);
        water.SetShaderParameter("bodies", _bodies);
        water.SetShaderParameter("heads", _heads);
        water.SetShaderParameter("wakes", _wakes);
    }
}
