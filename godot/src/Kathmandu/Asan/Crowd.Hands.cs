using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What the crowd has in its hands. A gesture's cues say when a hand closes on a thing and when it
/// lets go; between the two the thing goes wherever the drawn palm goes.</summary>
internal sealed partial class Crowd
{
    private sealed class Grasp
    {
        internal Ware? Ware;
        // How the thing lies in the hand: as it was taken up, and as it will be set down.
        internal Transform3D From, To;
        internal int Since, Until;
    }

    private sealed class Batch
    {
        internal const int Most = 192;
        internal MultiMesh Mesh = null!;
        internal readonly float[] Rows = new float[Most * 16];
        internal int Count;
    }

    private readonly Dictionary<(Good, int), Batch> _batches = [];
    private readonly List<Ware> _falling = [];
    private Kit[] _kits = [];

    private void Handle()
    {
        _kits = [.. _spots.Where(s => s.Kit is not null).Select(s => s.Kit!)];
        Good[] always = [Good.Tote, Good.Phone, Good.Stream, Good.Crate, Good.Empties, .. Vegetables, .. Fruit];
        foreach (var good in _kits.SelectMany(k => k.Wares).Select(w => w.Good).Concat(always).Distinct())
            for (int level = 0; level < Wares.Levels; level++)
            {
                var batch = new Batch
                {
                    Mesh = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Wares.Mesh(good, level), InstanceCount = Batch.Most,
                        VisibleInstanceCount = 0, CustomAabb = new(new(-90, -12, -90), new(180, 24, 180))
                    }
                };
                _root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"AsanHeld{good}{level}", Multimesh = batch.Mesh, MaterialOverride = _tole.Surface, Position = Ason, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
                    CastShadow = level == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
                _batches[(good, level)] = batch;
            }
    }

    private static Transform3D Frame(Soul s) => new(new Basis(Vector3.Up, s.Yaw).Scaled(Vector3.One * s.Size), s.At);

    // The palm in the pose a figure is drawn in, half way between two rows of its gestures.
    private static Transform3D Palm(Soul s, int side)
    {
        var palms = s.Look.Moves.Palms;
        var (a, b, t) = Rows(s);
        Transform3D from = palms[a * 2 + side], to = palms[b * 2 + side];
        return new(new Basis(from.Basis.GetRotationQuaternion().Slerp(to.Basis.GetRotationQuaternion(), t)), from.Origin.Lerp(to.Origin, t));
    }

    private static (int A, int B, float T) Rows(Soul s)
    {
        var (from, count) = s.Look.Rows[s.Clip];
        int f = Math.Min((int)s.Frame, count - 1);
        return s.Blend < 1 ? (s.From, from + f, Mathf.SmoothStep(0, 1, s.Blend)) : (from + f, from + f + 1, s.Frame - f);
    }

    private static Transform3D Rest(Transform3D t) => t.Orthonormalized();

    private static bool Holds(Soul s) => s.Hands[0].Ware is not null || s.Hands[1].Ware is not null;

    // Everything due after one frame of the clip and up to another.
    private void Cues(Soul s, int after, int upto)
    {
        foreach (var cue in s.Look.Moves.Cues[s.Clip]) if (cue.Frame > after && cue.Frame <= upto) Follow(s, cue);
    }

    private void Follow(Soul s, Cue cue)
    {
        if (s.Haul is { } haul) { Handle(haul, cue); return; }
        var grasp = s.Hands[cue.Hand];
        var kit = s.Goal >= 0 && s.Goal < _spots.Count ? _spots[s.Goal].Kit : null;
        var (from, _) = s.Look.Rows[s.Clip];
        var palms = s.Look.Moves.Palms;
        Transform3D InHand(int frame, Transform3D place) => Rest(palms[(from + frame) * 2 + cue.Hand].AffineInverse() * (Rest(Frame(s)).AffineInverse() * place));
        // How it must lie in the hand to end up exactly at its next place.
        (int, Transform3D)? Next(int ware)
        {
            foreach (var c in s.Look.Moves.Cues[s.Clip])
                if (c.Frame > cue.Frame && c.Ware == ware && c.Hand == cue.Hand && c.Act is Act.Put or Act.Stow or Act.Drop)
                    return c.Act == Act.Drop ? null : (c.Frame, InHand(c.Frame, kit!.Places[Math.Min(c.Place, kit.Places.Length - 1)]));
            return null;
        }
        switch (cue.Act)
        {
            case Act.Grab when kit is not null && grasp.Ware is null:
                {
                    var ware = kit.Wares[cue.Ware];
                    if (ware.Gone || ware.Held) return;
                    ware.Held = true;
                    (grasp.Ware, grasp.From, grasp.Since) = (ware, InHand(cue.Frame, ware.At), cue.Frame);
                    (grasp.Until, grasp.To) = Next(cue.Ware) ?? (cue.Frame, grasp.From);
                    break;
                }
            case Act.Take when s.Clip == Clip.Photo:
                {
                    // Turned to its owner once both hands are up.
                    var up = Rest(Frame(s)) * new Transform3D(new Basis(Vector3.Up, PI), Phone(s));
                    grasp.Ware = new(Good.Phone, up, Colors.White) { Held = true };
                    grasp.From = grasp.To = InHand(75, up);
                    grasp.Since = grasp.Until = cue.Frame;
                    break;
                }
            case Act.Take when kit is not null && grasp.Ware is null:
                {
                    var ware = kit.Wares[cue.Ware];
                    if (ware.Held || !ware.Gone && s.Clip != Clip.Thread || Next(cue.Ware) is not { } next) return;
                    (ware.Gone, ware.Held) = (false, true);
                    (grasp.Ware, grasp.From, grasp.To, grasp.Since, grasp.Until) = (ware, next.Item2, next.Item2, cue.Frame, next.Item1);
                    break;
                }
            case Act.Put when grasp.Ware is { } ware:
                ware.At = kit!.Places[cue.Place];
                ware.Held = false;
                grasp.Ware = null;
                break;
            case Act.Drop when grasp.Ware is { } ware:
                ware.At = Held(s, cue.Hand);
                (ware.Fall, ware.Drop) = (.05f, 0);
                _falling.Add(ware);
                grasp.Ware = null;
                break;
            case Act.Stow:
                if (kit is not null) { kit.Wares[cue.Ware].Gone = true; kit.Wares[cue.Ware].Held = false; }
                if (grasp.Ware is not null && (kit is null || grasp.Ware == kit.Wares[cue.Ware])) grasp.Ware = null;
                break;
            case Act.Run: s.Pours = true; break;
            case Act.Stop: s.Pours = false; break;
        }
    }

    private static Vector3 Phone(Soul s) => (s.Look.Moves.Palms[(s.Look.Rows[Clip.Photo].From + 75) * 2].Origin + s.Look.Moves.Palms[(s.Look.Rows[Clip.Photo].From + 75) * 2 + 1].Origin) / 2;

    private static Transform3D Held(Soul s, int side)
    {
        var g = s.Hands[side];
        float t = g.Until > g.Since ? Mathf.SmoothStep(0, 1, Mathf.Clamp((s.Frame - g.Since) / (g.Until - g.Since), 0, 1)) : 0;
        var lie = new Transform3D(new Basis(g.From.Basis.GetRotationQuaternion().Slerp(g.To.Basis.GetRotationQuaternion(), t)), g.From.Origin.Lerp(g.To.Origin, t));
        return Frame(s) * (Palm(s, side) * lie);
    }

    // Whatever is in hand when somebody has to break off goes back where it was.
    private static void Release(Soul s)
    {
        foreach (var g in s.Hands)
        {
            if (g.Ware is { } ware) { ware.Held = false; ware.At = ware.Home; }
            g.Ware = null;
        }
        s.Pours = false;
    }

    private void Show(Good good, Transform3D at, Color tint, float far)
    {
        var batch = _batches[(good, far < 5 ? 0 : far < 11 ? 1 : 2)];
        if (batch.Count == Batch.Most) return;
        Wares.Put(batch.Rows, batch.Count++, at with { Origin = at.Origin - Ason }, tint);
    }

    private float _restock;

    private void Things(Camera3D eye, float dt)
    {
        var from = eye.GlobalPosition;
        var ahead = -eye.GlobalBasis.Z;
        float scale = 60 / eye.Fov;
        bool Seen(Vector3 p, out float far)
        {
            far = p.DistanceTo(from) / scale;
            return far < 30 && (far < 2.5f || (p - from).Dot(ahead) > -.6f);
        }
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var w = _falling[i];
            w.Fall += 9.8f * dt;
            w.Drop += w.Fall * dt;
            w.At.Origin += Vector3.Down * (w.Fall * dt);
            if (w.Drop < .15f) continue;
            (w.Gone, w.Held) = (true, false);
            _falling.RemoveAt(i);
        }
        // Customers' heaps are made up again while nobody is looking.
        bool restock = (_restock -= dt) < 0;
        if (restock)
        {
            _restock = 1;
            Unpack(from, ahead);
        }
        foreach (var spot in _spots)
        {
            if (spot.Kit is not { } kit) continue;
            bool seen = Seen(spot.At + Vector3.Up * .8f, out float far);
            if (restock && !spot.Keeper && spot.Does != Clip.Offer && (far > 16 || (spot.At - from).Dot(ahead) < -1))
                foreach (var w in kit.Wares) if (w.Gone && !w.Held) (w.Gone, w.At) = (false, w.Home);
            if (restock && spot.Does == Clip.Offer && far > 16) foreach (var w in kit.Wares) if (!w.Held) w.Gone = true;
            if (!seen) continue;
            foreach (var w in kit.Wares) if (!w.Gone && !w.Held || _falling.Contains(w)) Show(w.Good, w.At, w.Tint, far);
        }
        foreach (var s in _souls)
        {
            if (s.Away || s.Ride is not null || !s.Bagged && !Holds(s) || !Seen(s.At + Vector3.Up * .8f, out float far)) continue;
            for (int h = 0; h < 2; h++)
            {
                if (s.Hands[h].Ware is not { } ware) continue;
                var at = Held(s, h);
                // Bags, lids and garlands hang plumb whatever the wrist does.
                if (ware.Good is Good.Paper or Good.Strand) at.Basis = new(Vector3.Up, s.Yaw);
                Show(ware.Good, at, ware.Tint, far);
                if (ware.Good == Good.Kettle && s.Pours) Pour(s, at, far);
            }
            if (s.Bagged) Show(Good.Tote, Bag(s, dt), s.Bag, far);
        }
        Freight(from, ahead, scale);
        foreach (var batch in _batches.Values)
        {
            if (batch.Count > 0) batch.Mesh.Buffer = batch.Rows;
            if (batch.Mesh.VisibleInstanceCount != batch.Count) batch.Mesh.VisibleInstanceCount = batch.Count;
            batch.Count = 0;
        }
    }

    private void Pour(Soul s, Transform3D kettle, float far)
    {
        var lip = kettle * new Vector3(.207f, -.104f, 0);
        float down = lip.Y - (Frame(s) * (Station.TeaTray + Vector3.Up * .07f)).Y;
        if (down > .01f) Show(Good.Stream, new(Basis.FromScale(new(1, down, 1)), lip + Vector3.Down * down), Colors.White, far);
    }

    // The bag hangs from the left hand, its broad side along the fist, and swings a little at a walk.
    private static Transform3D Bag(Soul s, float dt)
    {
        var palm = Frame(s) * Palm(s, 0);
        var along = palm.Basis.Z with { Y = 0 };
        float turn = s.BagYaw;
        if (along.LengthSquared() > .05f)
        {
            float want = Atan2(-along.Z, along.X), off = Mathf.AngleDifference(turn, want);
            // Either end may come first.
            if (Abs(off) > PI / 2) off -= CopySign(PI, off);
            turn += off * (1 - Exp(-9 * dt));
        }
        s.BagYaw = Mathf.Wrap(turn, -PI, PI);
        float swing = Acting.Gait(s.Clip) ? .09f * Sin(Tau * s.Frame / s.Look.Rows[s.Clip].Count) : 0;
        s.BagSwing = Mathf.Lerp(s.BagSwing, swing, 1 - Exp(-6 * dt));
        var side = new Vector3(Cos(s.Yaw), 0, -Sin(s.Yaw));
        return new(new Basis(side, s.BagSwing) * new Basis(Vector3.Up, s.BagYaw), palm.Origin);
    }
}
