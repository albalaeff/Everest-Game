using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Swayambhu;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;
using N2 = System.Numerics.Vector2;

namespace Everest.Swayambhu;

/// <summary>The people of the temple. They climb the stair, go round the stupa with a hand on the wheels or beads in it, pray
/// at the shrines, take a picture, sit behind the tables, and go down again. This file draws them and moves their feet;
/// Pilgrims.Rounds.cs says what each of them came for. They are the bazaar's people (Asan/Looks.cs) with steps of their own.</summary>
internal sealed partial class Pilgrims
{
    internal sealed class Soul
    {
        internal Look Look = null!;
        internal int Index;
        internal Vector3 At;
        internal float Yaw, Swing, Seed, Pace = 1, Speed, Stuck;
        internal N2 Going;
        internal Color Dye;
        internal uint Props;
        /// <summary>What it is seen doing, what it did just before, and how far one has gone over into the other.</summary>
        internal Clip Clip = Clip.Stand, Was = Clip.Stand;
        internal float Frame, WasFrame, Blend = 1;
        internal int Loops;
        internal IEnumerator<bool>? Life;
        internal bool Seated, Away, Foreign, Elder;
        /// <summary>On the stair: how far up it, and how far to the climber's left.</summary>
        internal float Along, Off;
        internal bool OnStair;
        /// <summary>The level the feet are on now, and the one they were on in the gesture before.</summary>
        internal float Level, WasLevel;
        internal int Row = -1;
        internal float Hand;
        internal Spot? Spot;
        internal MeshInstance3D? Phone;
    }

    // Whom to bring: the city's scene, its rig and the cuts it wears here.
    private static readonly (string Scene, string Cuts)[] Cast =
    [
        ("Female_Adult_03", "f003k f003s"), ("Female_Adult_08", "f008s"), ("Female_Adult_12", "f012s"), ("Sports_Female_02", "f013e"), ("Business_Female_01", "f014s"),
        ("Business_Female_03", "f016e"), ("Female_Adult_07", "f007s"), ("Female_Adult_05", "f005e"), ("Female_Adult_11", "f011k"), ("Business_Male_02", "m008d"),
        ("Male_Adult_07", "m013w"), ("Male_Adult_09", "m017w"), ("Male_Adult_17", "m022d"), ("Business_Male_06", "m025w"), ("Business_Male_01", "m005v"),
        ("Business_Male_05", "m016c"), ("Female_Adult_01", "f001t"), ("Male_Adult_01", "m002t")
    ];

    private static readonly Clip[] Clips =
        [Clip.Walk, Clip.Stand, Clip.Shuffle, Clip.Pray, Clip.Rest, Clip.Photo, Clip.WalkWheels, Clip.WalkBeads, Clip.Climb, Clip.ClimbSteep, Clip.Descend, Clip.DescendSteep];

    /// <summary>For the check, whose hours pass in seconds: nobody waits while the way is looked for.</summary>
    internal bool Hurried { get; set; }

    private const int Stride = 20, Levels = 4, Shadow = 3;
    private readonly Node3D _root;
    private readonly Grounds _place;
    private readonly Look[] _looks;
    private readonly List<Soul> _souls = [];
    private readonly MultiMesh[][] _seen;
    private readonly float[][][] _rows;
    private readonly int[][] _filled;
    private readonly MultiMesh _shade;
    private readonly float[] _shades;
    private readonly AnimatableBody3D[] _bodies = new AnimatableBody3D[8];
    private readonly Random _dice = new(2560);
    private float _dt, _time;

    internal IReadOnlyList<Soul> Souls => _souls;

    internal Pilgrims(Node3D root, Grounds place, Texture2D grain, int walkers = 26)
    {
        (_root, _place) = (root, place);
        var scenes = Cast.Select(c => $"res://climbers/city/{c.Scene}.gltf").Where(p => ResourceLoader.Exists(p)).Select(p => GD.Load<PackedScene>(p)).ToArray();
        _looks = Looks.Make(scenes, root, grain, Cast.SelectMany(c => c.Cuts.Split(' ')).ToHashSet(), Clips);
        Learn();
        foreach (var (at, yaw) in place.Stools) Seat(at, yaw);
        for (int i = 0; i < walkers; i++) Add(Pick());
        (_seen, _rows, _filled) = (new MultiMesh[_looks.Length][], new float[_looks.Length][][], new int[_looks.Length][]);
        for (int i = 0; i < _looks.Length; i++)
        {
            int most = Math.Max(1, _souls.Count(s => s.Index == i));
            (_seen[i], _rows[i], _filled[i]) = (new MultiMesh[Levels], new float[Levels][], new int[Levels]);
            for (int level = 0; level < Levels; level++)
            {
                _seen[i][level] = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = _looks[i].Meshes[level],
                    InstanceCount = most, VisibleInstanceCount = 0, CustomAabb = new(new(-70, HillPlan.Foot - 4, -110), new(380, 80, 190))
                };
                _rows[i][level] = new float[most * Stride];
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Pilgrims{i}_{level}", Multimesh = _seen[i][level], MaterialOverride = _looks[i].Material,
                    CastShadow = level == Shadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off
                });
            }
        }
        _shade = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = Vector2.One, Material = Contact() },
            InstanceCount = _souls.Count, VisibleInstanceCount = 0, CustomAabb = new(new(-70, HillPlan.Foot - 4, -110), new(380, 80, 190))
        };
        _shades = new float[_souls.Count * 12];
        root.AddChild(new MultiMeshInstance3D { Name = "PilgrimsContacts", Multimesh = _shade, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int i = 0; i < _bodies.Length; i++)
        {
            _bodies[i] = new AnimatableBody3D { CollisionLayer = 0, CollisionMask = 0, SyncToPhysics = false };
            _bodies[i].AddChild(new CollisionShape3D { Position = Vector3.Up * .95f, Shape = new CapsuleShape3D { Radius = .22f, Height = 1.5f } });
            root.AddChild(_bodies[i]);
        }
    }

    // A soft dark pool under each pair of feet, which this renderer cannot shade by itself.
    private static StandardMaterial3D Contact() => new()
    {
        AlbedoTexture = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0),
            Gradient = new Gradient { Offsets = [0, .45f, 1], Colors = [new(0, 0, 0, .46f), new(0, 0, 0, .24f), new(0, 0, 0, 0)] }
        },
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, RenderPriority = 1
    };

    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();

    private Look Pick()
    {
        // Whoever has been seen least, so that no cut comes round twice in one view.
        Look best = _looks[0];
        float least = 1e9f;
        foreach (var look in _looks)
        {
            float worn = _souls.Count(s => s.Look == look) + _dice.NextSingle() * .9f;
            if (worn < least) (least, best) = (worn, look);
        }
        return best;
    }

    private Soul Add(Look look)
    {
        int worn = _souls.Count(s => s.Look == look);
        var dye = look.Dyes[worn % look.Dyes.Length];
        // No two bolts of cloth come out of the dyer's vat the same.
        dye.ToHsv(out float h, out float s, out float v);
        dye = Color.FromHsv(Mathf.PosMod(h + Roll(-.05f, .05f), 1), s * Roll(.72f, 1), v * Roll(.72f, 1.08f));
        var soul = new Soul
        {
            Look = look, Index = Array.IndexOf(_looks, look), Dye = dye, Foreign = (look.Role & Role.Visitor) != 0, Elder = (look.Role & Role.Elder) != 0,
            Seed = ((look.Role & Role.Visitor) != 0 ? 2 : 0) + _dice.NextSingle() * .98f
        };
        soul.Pace = (soul.Elder ? .74f : 1) * Roll(.9f, 1.12f);
        soul.Frame = Roll(0, 12);
        _souls.Add(soul);
        return soul;
    }

    private void Seat(Vector3 at, float yaw)
    {
        var fit = _looks.Where(l => (l.Role & Role.Visitor) == 0).OrderBy(l => _souls.Count(s => s.Look == l)).ThenBy(_ => _dice.Next()).First();
        var soul = Add(fit);
        (soul.At, soul.Yaw, soul.Seated, soul.Clip, soul.Was) = (at, yaw, true, Clip.Rest, Clip.Rest);
        soul.Frame = Roll(0, 100);
        soul.Props = Crowd.Bit(Prop.Tea);
    }

    // ------------------------------------------------------------------ gestures

    private static void Play(Soul s, Clip clip)
    {
        if (s.Clip == clip) return;
        (s.Was, s.WasFrame, s.WasLevel, s.Blend) = (s.Clip, s.Frame, s.Level, 0);
        // One walk goes over into another in step.
        if (!(Acting.Gait(s.Clip) && Acting.Gait(clip))) s.Frame = 0;
        (s.Clip, s.Loops) = (clip, 0);
        s.Props = clip switch { Clip.Rest => Crowd.Bit(Prop.Tea), Clip.WalkBeads => Crowd.Bit(Prop.Beads), _ => 0 };
    }

    private static float Run(Soul s, Clip clip, float frame, float dt, ref int loops)
    {
        int count = s.Look.Rows[clip].Count;
        if (Acting.Flight(clip) is { }) return frame;
        frame += Acting.Gait(clip) ? s.Speed * dt / s.Look.Rig.Stride * count : dt * Acting.Rate * (clip == Clip.Shuffle ? 1.1f : .93f + .14f * (s.Seed % 1));
        while (frame >= count) (frame, loops) = (frame - count, loops + 1);
        return frame;
    }

    private static void Animate(Soul s, float dt)
    {
        s.Frame = Run(s, s.Clip, s.Frame, dt, ref s.Loops);
        if (s.Blend >= 1) return;
        s.Blend = Min(1, s.Blend + dt * (Acting.Flight(s.Clip) is not null || Acting.Flight(s.Was) is not null ? 2.9f : 2.4f));
        int none = 0;
        s.WasFrame = Run(s, s.Was, s.WasFrame, dt, ref none);
    }

    private static (int A, int B, float T) Rows(Soul s)
    {
        var (from, count) = s.Look.Rows[s.Clip];
        int f = Math.Min((int)s.Frame, count - 1);
        if (s.Blend >= 1) return (from + f, from + f + 1, s.Frame - f);
        var (was, many) = s.Look.Rows[s.Was];
        // Only two rows can be shown at once: the nearest one of each gesture.
        return (was + Math.Min((int)(s.WasFrame + .5f), many), from + Math.Min((int)(s.Frame + .5f), count), Mathf.SmoothStep(0, 1, s.Blend));
    }

    /// <summary>Where a palm is, 0 the left one and 1 the right.</summary>
    private static Transform3D Palm(Soul s, int side)
    {
        var (a, b, t) = Rows(s);
        var palms = s.Look.Moves.Palms;
        Transform3D from = palms[a * 2 + side], to = palms[b * 2 + side];
        var hand = new Transform3D(new Basis(from.Basis.GetRotationQuaternion().Slerp(to.Basis.GetRotationQuaternion(), t)), from.Origin.Lerp(to.Origin, t));
        return new Transform3D(new Basis(Vector3.Up, s.Yaw), s.At) * hand;
    }

    // A body turns with some weight: it gathers and loses its swing instead of snapping to each new heading.
    private static void Face(Soul s, float to, float dt)
    {
        const float haste = 6.5f;
        float off = Mathf.AngleDifference(s.Yaw, to);
        if (Abs(off) > 2 && s.Swing * off < 0 && Abs(s.Swing) > .15f) off -= CopySign(Tau, off);
        s.Swing += Mathf.Clamp(off * haste * haste - 2 * haste * s.Swing, -36, 36) * dt;
        s.Swing = Mathf.Clamp(s.Swing, -2.4f, 2.4f);
        s.Yaw = Mathf.Wrap(s.Yaw + s.Swing * dt, -PI, PI);
    }

    // ------------------------------------------------------------------ each frame

    private Vector3 _visitor;
    private Core.Swayambhu.Monkeys.Troop? _troop;

    internal void Step(float dt, Vector3 visitor, Core.Swayambhu.Monkeys.Troop? troop, float hour)
    {
        (_visitor, _troop, _dt) = (visitor, troop, dt);
        _time += dt;
        Hours(hour);
        foreach (var s in _souls)
        {
            if (s.Away && !Back(s)) continue;
            if (!s.Seated) s.Life!.MoveNext();
            Animate(s, dt);
            if (!s.OnStair) continue;
            // The body follows both gestures on the stair as the figure does: going over from one to the other.
            s.At.Y = Mathf.Lerp(s.WasLevel, s.Level, Mathf.SmoothStep(0, 1, s.Blend));
        }
        Wheels(dt);
        Bodies();
        if (troop is null) return;
        troop.Others.Clear();
        foreach (var s in _souls) if (!s.Away) troop.Others.Add((new(s.At.X, s.At.Y, s.At.Z), .3f));
    }

    // The right palms of those who walk along the wheels turn them.
    private void Wheels(float dt)
    {
        foreach (var s in _souls)
        {
            if (s.Clip != Clip.WalkWheels || s.Blend < .6f || s.Away) { s.Row = -1; continue; }
            var palm = Palm(s, 1).Origin;
            int row = -1;
            float x = 0;
            for (int i = 0; i < _place.Racks.Count; i++)
            {
                var local = _place.Racks[i].Place.AffineInverse() * palm;
                if (Abs(local.X) > _place.Racks[i].Half + .05f || local.Z is < -.1f or > .3f) continue;
                (row, x) = (i, local.X);
                break;
            }
            if (row >= 0 && row == s.Row && x < s.Hand) _place.Wheels[row].Sweep(s.Hand, x, Mathf.Clamp((s.Hand - x) / dt, .3f, 1.6f));
            (s.Row, s.Hand) = (row, x);
        }
    }

    // The visitor bumps into the nearest people, not through them.
    private void Bodies()
    {
        int n = 0;
        foreach (var s in _souls)
        {
            if (n == _bodies.Length) break;
            if (s.Away || s.At.DistanceSquaredTo(_visitor) > 2.4f * 2.4f) continue;
            _bodies[n].Position = s.At;
            _bodies[n++].CollisionLayer = 16;
        }
        for (; n < _bodies.Length; n++) _bodies[n].CollisionLayer = 0;
    }

    /// <summary>Hands those in sight to the renderer. Near is 1 for the naked eye, less through a long lens.</summary>
    internal void Show(Camera3D eye)
    {
        for (int i = 0; i < _looks.Length; i++) Array.Clear(_filled[i]);
        var view = eye.GlobalTransform.AffineInverse();
        float tan = Tan(Mathf.DegToRad(eye.Fov) / 2) * 1.9f, scale = 60 / eye.Fov;
        int pools = 0;
        foreach (var s in _souls)
        {
            if (s.Phone is not null) s.Phone.Visible = false;
            if (s.Away) continue;
            var seen = view * (s.At + Vector3.Up * .9f);
            float d = seen.Length();
            if (d > 11 && (seen.Z > 1 || Abs(seen.X) > -seen.Z * tan * 1.25f + 2)) continue;
            float far = d / scale;
            int level = far < 8.5f ? 0 : far < 24 ? 1 : 2;
            var row = _rows[s.Index][level];
            int o = _filled[s.Index][level]++ * Stride;
            var basis = new Basis(Vector3.Up, s.Yaw);
            (row[o], row[o + 1], row[o + 2], row[o + 3]) = (basis.X.X, basis.Y.X, basis.Z.X, s.At.X);
            (row[o + 4], row[o + 5], row[o + 6], row[o + 7]) = (basis.X.Y, basis.Y.Y, basis.Z.Y, s.At.Y);
            (row[o + 8], row[o + 9], row[o + 10], row[o + 11]) = (basis.X.Z, basis.Y.Z, basis.Z.Z, s.At.Z);
            (row[o + 12], row[o + 13], row[o + 14], row[o + 15]) = (s.Dye.R, s.Dye.G, s.Dye.B, s.Props);
            (row[o + 16], row[o + 17], row[o + 18]) = Rows(s);
            row[o + 19] = s.Seed;
            if (level < 2) Array.Copy(row, o, _rows[s.Index][Shadow], _filled[s.Index][Shadow]++ * Stride, Stride);
            if (d > 40) continue;
            Telephone(s);
            // On the stair each foot stands on another step: no one pool fits.
            if (!s.OnStair) Pool(ref pools, s.At, s.Yaw, .62f, .7f);
        }
        for (int i = 0; i < _looks.Length; i++)
            for (int level = 0; level < Levels; level++)
            {
                int n = _filled[i][level];
                if (n > 0) _seen[i][level].Buffer = _rows[i][level];
                if (_seen[i][level].VisibleInstanceCount != n) _seen[i][level].VisibleInstanceCount = n;
            }
        if (pools > 0) _shade.Buffer = _shades;
        _shade.VisibleInstanceCount = pools;
    }

    private void Pool(ref int n, Vector3 at, float yaw, float wide, float deep)
    {
        int o = n++ * 12;
        float c = Cos(yaw), k = Sin(yaw);
        (_shades[o], _shades[o + 1], _shades[o + 2], _shades[o + 3]) = (c * wide, 0, k * deep, at.X);
        (_shades[o + 4], _shades[o + 5], _shades[o + 6], _shades[o + 7]) = (0, 1, 0, at.Y + .012f);
        (_shades[o + 8], _shades[o + 9], _shades[o + 10], _shades[o + 11]) = (-k * wide, 0, c * deep, at.Z);
    }

    // The telephone is in the right hand from the pocket and back into it, turned to its owner once both hands are up.
    private void Telephone(Soul s)
    {
        if (s.Clip != Clip.Photo || s.Frame is < 15 or > 129) return;
        if (s.Phone is null)
        {
            s.Phone = new MeshInstance3D { Mesh = new BoxMesh { Size = new(.15f, .073f, .008f), Material = new StandardMaterial3D { AlbedoColor = new("16181c"), Roughness = .3f } } };
            _root.AddChild(s.Phone);
        }
        var palms = s.Look.Moves.Palms;
        int up = (s.Look.Rows[Clip.Photo].From + 75) * 2;
        var held = palms[up + 1].Orthonormalized().AffineInverse() * new Transform3D(new Basis(Vector3.Up, PI), (palms[up].Origin + palms[up + 1].Origin) / 2);
        s.Phone.GlobalTransform = Palm(s, 1).Orthonormalized() * held;
        s.Phone.Visible = true;
    }
}
