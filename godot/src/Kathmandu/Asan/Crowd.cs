using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Everyone in Asan: sellers at their stalls, shoppers and worshippers on their errands,
/// porters, pupils and riders. Moves them on the processor, poses and draws them as instances.</summary>
internal sealed partial class Crowd
{
    private sealed class Soul
    {
        internal Look Look = null!;
        internal Vector3 At, Way, Head;
        internal float Yaw, Swing, Size, Seed, Pace, Speed;
        internal Color Dye;
        internal Clip Clip = Clip.Stand, Own;
        internal float Frame, Blend = 1;
        internal int From;
        internal uint Props;
        internal Spot? Spot;
        /// <summary>The spot walked to or stood at, or a gate past the last spot.</summary>
        internal int Goal = -1;
        internal bool Keeper, There, Away, Laden;
        /// <summary>Carries a shopping bag, and buys. The others look, drink tea and pray.</summary>
        internal bool Bagged;
        internal Color Bag;
        internal float BagYaw, BagSwing;
        internal readonly Grasp[] Hands = [new(), new()];
        internal bool Pours;
        /// <summary>Turned to what they came for, and at it.</summary>
        internal bool Set;
        internal float Stay, Stuck, Gone, Close;
        internal int Stops, Tick, Index = -1;
        internal Vector3 Aim;
        internal Ride? Ride;
        /// <summary>His round with a handcart.</summary>
        internal Haul? Haul;
    }

    private readonly Look[] _looks;
    private readonly List<Soul> _souls = [];
    private readonly MultiMesh[][] _shown;
    private readonly float[][][] _rows;
    private readonly int[][] _filled;
    private readonly MultiMesh _shade;
    private readonly float[] _shades;
    private readonly List<Spot> _spots;
    private readonly bool[] _taken;
    private readonly Random _random = new(1768);
    private readonly RoadGrade _grade;
    private readonly CityDay _day;
    private readonly Tole _tole;
    private readonly Node3D _root;
    private readonly Dictionary<(int, int), List<Soul>> _near = [];
    private readonly Stack<List<Soul>> _spare = [];
    private readonly AnimatableBody3D[] _bodies = new AnimatableBody3D[16];
    private Ways? _ways;
    private Task<ushort[][]>? _walking, _riding;
    private int _gates;
    private float _time;
    private Vector3 _player, _playerLast, _eye;
    internal Action<Vector3>? Horn;

    private const int Stride = 20;
    // Three levels of detail, and the shadows of the nearest, which the middle one throws for them.
    private const int Cast = 3, Buckets = 4;

    internal Crowd(Node3D root, RoadGrade grade, CityDay day, Tole tole, Look[] looks, CityFleet fleet)
    {
        _root = root;
        _grade = grade;
        _day = day;
        _tole = tole;
        _spots = [.. tole.Spots];
        _taken = new bool[_spots.Count];
        _looks = looks;
        Populate();
        Wheels(fleet);
        Handle();
        foreach (var source in Sources()) root.AddChild(source);
        _shown = new MultiMesh[_looks.Length][];
        _rows = new float[_looks.Length][][];
        _filled = new int[_looks.Length][];
        for (int i = 0; i < _looks.Length; i++)
        {
            int most = Math.Max(1, _souls.Count(s => s.Look == _looks[i]));
            _shown[i] = new MultiMesh[Buckets];
            _rows[i] = new float[Buckets][];
            _filled[i] = new int[Buckets];
            for (int level = 0; level < Buckets; level++)
            {
                _shown[i][level] = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                    Mesh = _looks[i].Meshes[level], InstanceCount = most, VisibleInstanceCount = 0,
                    CustomAabb = new(new(-90, -12, -90), new(180, 24, 180))
                };
                _rows[i][level] = new float[most * Stride];
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Asan{i}_{level}", Multimesh = _shown[i][level], MaterialOverride = _looks[i].Material, Position = Ason,
                    CastShadow = level == Cast ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off,
                    PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off
                });
            }
        }
        _shade = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = Vector2.One, Material = Contact() },
            InstanceCount = _souls.Count + _rides.Count, VisibleInstanceCount = 0, CustomAabb = new(new(-90, -12, -90), new(180, 24, 180))
        };
        _shades = new float[_shade.InstanceCount * 12];
        root.AddChild(new MultiMeshInstance3D { Name = "AsanContacts", Multimesh = _shade, Position = Ason, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int i = 0; i < _bodies.Length; i++)
        {
            _bodies[i] = new AnimatableBody3D { CollisionLayer = 0, CollisionMask = 0, SyncToPhysics = false };
            _bodies[i].AddChild(new CollisionShape3D { Position = Vector3.Up * .85f, Shape = new CapsuleShape3D { Radius = .23f, Height = 1.7f } });
            root.AddChild(_bodies[i]);
        }
        GD.Print($"Asan's crowd: {_souls.Count} people, {_rides.Count} vehicles");
    }

    // A soft dark pool under each pair of feet, which the phone-class renderer cannot shade itself.
    private static StandardMaterial3D Contact()
    {
        var spot = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, 0),
            Gradient = new Gradient { Offsets = [0, .45f, 1], Colors = [new(0, 0, 0, .5f), new(0, 0, 0, .28f), new(0, 0, 0, 0)] }
        };
        return new() { AlbedoTexture = spot, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, RenderPriority = 1 };
    }

    private Soul Add(Look look, Vector3 at, float yaw)
    {
        bool visitor = (look.Role & Role.Visitor) != 0;
        int worn = _souls.Count(s => s.Look == look);
        var soul = new Soul
        {
            Look = look, At = at, Yaw = yaw, Aim = at, Size = look.Size, Seed = (visitor ? 2 : 0) + _random.NextSingle() * .98f,
            Dye = Shade(look.Dyes[worn % look.Dyes.Length]), Pace = ((look.Role & Role.Elder) != 0 ? .72f : (look.Role & Role.Porter) != 0 ? .95f : 1.05f) * (.88f + .3f * _random.NextSingle()),
            Laden = look.Load != Prop.Always, Tick = _random.Next(8)
        };
        soul.Frame = _random.Next(20);
        soul.Bagged = (look.Role & Role.Shopper) != 0 && (look.Role & (Role.Elder | Role.Keeper | Role.Visitor)) == 0 && _random.NextSingle() < .7f;
        soul.Bag = new Color(new[] { "c9a86a", "8c2f3a", "2f5a7a", "d8cdb4", "3f6b4a", "b5652f", "5a3a5e" }[_random.Next(7)]);
        _souls.Add(soul);
        return soul;
    }

    // No two bolts of cloth come out of the dyer's vat the same.
    private Color Shade(Color dye)
    {
        dye.ToHsv(out float h, out float s, out float v);
        return Color.FromHsv(Mathf.PosMod(h + (_random.NextSingle() - .5f) * .11f, 1), s * (.72f + .28f * _random.NextSingle()), v * (.72f + .36f * _random.NextSingle()));
    }

    private Look Pick(Func<Role, bool> fits)
    {
        // Whoever has been seen least, so that no cut comes round twice in one view.
        Look best = _looks[0];
        float least = 1e9f;
        foreach (var look in _looks)
        {
            if (!fits(look.Role)) continue;
            float seen = _souls.Count(s => s.Look == look) * 3 + _souls.Count(s => s.Look.Rig == look.Rig) + _random.NextSingle();
            if (seen < least) (least, best) = (seen, look);
        }
        return best;
    }

    private void Populate()
    {
        for (int i = 0; i < _spots.Count; i++)
        {
            var spot = _spots[i];
            if (!spot.Keeper) continue;
            var look = spot.Does switch
            {
                Clip.Rest => Pick(r => (r & (Role.Elder | Role.Shopper)) != 0),
                Clip.Fry or Clip.Steam or Clip.Pour => Pick(r => (r & Role.Cook) != 0),
                _ => Pick(r => (r & Role.Keeper) != 0)
            };
            var soul = Add(look, spot.At, spot.Yaw);
            (soul.Keeper, soul.There, soul.Own, soul.Goal, soul.Spot, soul.Bagged) = (true, true, spot.Does, i, spot, false);
            // Some have just sold out of the top of the heap.
            if (spot.Does is Clip.Tend or Clip.TendLow && _random.Next(2) == 0) spot.Kit!.Wares[0].Gone = spot.Kit.Wares[1].Gone = true;
            Play(soul, spot.Does is Clip.Fry or Clip.Polish or Clip.Thread ? spot.Does : Pause(spot.Does), true);
            soul.Frame = _random.NextSingle() * (look.Rows[soul.Clip].Count - 1);
            _taken[i] = true;
        }
        var open = Enumerable.Range(0, _spots.Count).Where(i => !_spots[i].Keeper).OrderBy(_ => _random.Next()).ToList();
        void Send(int count, Func<Role, bool> fits, bool placed)
        {
            for (int i = 0; i < count; i++)
            {
                var look = Pick(fits);
                if (placed && open.Count > 30)
                {
                    int s = open.FindLastIndex(k => !_souls.Any(o => o.Look == look && o.At.DistanceSquaredTo(_spots[k].At) < 100));
                    if (s < 0) s = open.Count - 1;
                    int at = s;
                    s = open[at];
                    open.RemoveAt(at);
                    var soul = Add(look, _spots[s].At, _spots[s].Yaw);
                    (soul.Goal, soul.There, soul.Stay) = (s, true, _random.NextSingle() * 9);
                    if (_spots[s].Does is Clip.Pray or Clip.Offer) soul.Bagged = false;
                    _taken[s] = true;
                    Play(soul, Clip.Stand, true);
                    soul.Frame = _random.NextSingle() * (look.Rows[soul.Clip].Count - 1);
                }
                else Add(look, Vector3.Zero, _random.NextSingle() * Tau);
            }
        }
        Send(46, r => (r & Role.Shopper) != 0, true);
        Send(7, r => (r & Role.Porter) != 0, false);
        Send(6, r => (r & Role.Pupil) != 0, false);
        Send(3, r => (r & Role.Visitor) != 0, false);
        Send(32, r => (r & (Role.Shopper | Role.Devotee | Role.Elder)) != 0, false);
    }

    // What a seller does between rounds of their work. Hands start and end each round where these leave them.
    private static Clip Pause(Clip own) => own switch
    {
        Clip.TendLow or Clip.Watch => Clip.Watch, Clip.Rest => Clip.Rest, _ => Clip.Wait
    };

    /// <summary>What shows of the things worn and carried, as the shader reads it.</summary>
    internal static uint Bit(Prop p) => p == Prop.Always ? 0 : 1u << ((int)p - 1);

    private void Play(Soul s, Clip clip, bool cut = false)
    {
        if (s.Clip == clip && !cut) return;
        s.From = s.Look.Rows[s.Clip].From + (int)s.Frame % s.Look.Rows[s.Clip].Count;
        bool gait = Acting.Gait(s.Clip) && Acting.Gait(clip);
        s.Clip = clip;
        if (!gait) s.Frame = 0;
        s.Blend = cut || gait ? 1 : 0;
                s.Props = Bit(clip == Clip.Rest ? Prop.Tea : Prop.Always) | (s.Laden ? Bit(s.Look.Load) : 0) | (clip is Clip.Ride or Clip.Scoot ? Bit(Prop.Helmet) : 0);
        Cues(s, -1, 0);
    }

    /// <summary>Move everyone on by a frame and hand the visible ones to the renderer.</summary>
    internal void Step(float dt, Camera3D eye, Vector3 player, Vector3 car, float carSpeed, bool driving)
    {
        ulong start = Time.GetTicksUsec();
        var from = eye.GlobalPosition;
        if (from.DistanceSquaredTo(Ason) > 210 * 210)
        {
            if (_awake) Sleep();
            return;
        }
        _awake = true;
        _eye = from;
        dt = Min(dt, .1f);
        _time += dt;
        _player = player;
        if (_ways is null)
        {
            var world = _root.GetWorld3D().DirectSpaceState;
            _ways = new(_grade, world);
            _gates = _spots.Count;
            _walking = Ways.Fields(_ways, [.. _spots.Select(s => s.At), .. Ways.Gates.Select(g => Ason + g)], false);
            // Where the handcarts call is looked for in the open lanes, then the ways there.
            var stands = _spots.Select(s => s.At).Concat(StreetLife.Posts).ToArray();
            var corners = Corners(world, stands);
            _riding = Task.Run(() =>
            {
                _found = [.. corners.AsParallel().AsOrdered().Where(c => Draws(_ways, c, stands))];
                return Ways.Fields(_ways, [.. Ways.Gates.Select(g => Ason + g), .. _found.Select(s => s.Bay)], true, stands).Result;
            });
            Scatter();
        }
        if (_walking!.IsCompletedSuccessfully && _riding!.IsCompletedSuccessfully)
        {
            if (!Open)
            {
                _stops.AddRange(_found);
                Stock();
            }
            Open = true;
            Hash();
            Roll(dt, car, carSpeed, driving);
            foreach (var s in _souls) if (s.Ride is null && s.Haul is null && !s.Keeper) Walk(s, dt);
        }
        foreach (var s in _souls) Animate(s, dt);
        _tole.Loft.Walkers.Clear();
        _tole.Loft.Walkers.Add(player);
        _tole.Loft.Standing.Clear();
        foreach (var s in _souls) if (!s.Away && s.At.DistanceSquaredTo(Ason with { Y = s.At.Y }) < 64) (s.There ? _tole.Loft.Standing : _tole.Loft.Walkers).Add(s.At);
        Draw(eye);
        Things(eye, dt);
        Bodies(player, driving);
        Listen(dt);
        _playerLast = player;
        Cost = Cost * .98f + (Time.GetTicksUsec() - start) * .00002f;
    }

    /// <summary>Milliseconds a frame spent here, averaged over the last second or so.</summary>
    internal float Cost { get; private set; }

    private bool _awake;
    /// <summary>The ways are known and people walk them.</summary>
    internal bool Open { get; private set; }

    private void Sleep()
    {
        _awake = false;
        foreach (var source in Sources()) source.Stop();
        foreach (var level in _shown) foreach (var mesh in level) mesh.VisibleInstanceCount = 0;
        _shade.VisibleInstanceCount = 0;
        foreach (var batch in _batches.Values) batch.Mesh.VisibleInstanceCount = 0;
        foreach (var body in _bodies) body.CollisionLayer = 0;
        foreach (var ride in _rides) ride.Body.Visible = false;
    }

    // Everyone without a spot starts somewhere along the lanes.
    private void Scatter()
    {
        foreach (var s in _souls)
        {
            if (s.There || s.Keeper || s.Ride is not null || s.Haul is not null) continue;
            for (int i = 0; i < 80; i++)
            {
                var gate = Ways.Gates[_random.Next(6)];
                float t = _random.NextSingle();
                var p = Ason + gate * t + P(_random.NextSingle() * 9 - 4.5f, _random.NextSingle() * 9 - 4.5f);
                if (!_ways!.Free(p, .3f)) continue;
                s.At = s.Aim = p with { Y = Ground(p) };
                break;
            }
        }
        foreach (var r in _rides.Where(r => r.Haul is null))
            for (int i = 0; i < 200; i++)
            {
                var p = Ason + Ways.Gates[_random.Next(6)] * _random.NextSingle() + P(_random.NextSingle() * 4 - 2, _random.NextSingle() * 4 - 2);
                if (!_ways!.Free(p, 1) || _rides.Any(o => o != r && o.At.DistanceSquaredTo(p) < 36)) continue;
                r.At = p;
                break;
            }
    }

    private static (int, int) Key(Vector3 p) => ((int)Math.Floor(p.X / 1.5f), (int)Math.Floor(p.Z / 1.5f));

    // The market fills from first light and empties after dark, one errand at a time.
    private float _busy = 1;
    private int _afoot, _walkers;

    private void Hash()
    {
        _busy = Mathf.Clamp(_day.Activity(true) * 1.25f, .05f, 1);
        (_afoot, _walkers) = (0, 0);
        foreach (var s in _souls)
        {
            if (s.Ride is not null || s.Haul is not null) continue;
            if (!s.Keeper) { _walkers++; if (!s.Away) _afoot++; continue; }
            // Sellers shut up shop, or open it, while nobody is looking.
            bool home = _busy < .1f;
            if (home != s.Away && s.At.DistanceSquaredTo(_player) > 34 * 34) s.Away = home;
        }
        foreach (var list in _near.Values) { list.Clear(); _spare.Push(list); }
        _near.Clear();
        foreach (var s in _souls)
        {
            if (s.Away || s.Ride is not null || s.Haul is { Between: true }) continue;
            var key = Key(s.At);
            if (!_near.TryGetValue(key, out var list)) _near[key] = list = _spare.Count > 0 ? _spare.Pop() : [];
            list.Add(s);
        }
    }

    // The paving itself, where there is some under the point.
    private float Ground(Vector3 p) => _ways!.Name(p) >= 0 ? _grade.Height(p) : _ways.Floor(p, p.Y);

    private static bool Suits(Soul s, Spot spot) => spot.Does switch
    {
        Clip.Pray or Clip.Offer => !s.Bagged && (s.Look.Role & (Role.Devotee | Role.Elder | Role.Visitor)) != 0,
        Clip.ChooseLow => (s.Look.Role & (Role.Elder | Role.Visitor)) == 0,
        _ => true
    } && (spot.Does is Clip.Offer || spot.Kit is null || spot.Kit.Wares.All(w => !w.Gone && !w.Held));

    // What this person does there: nobody without a bag takes anything away.
    private static Clip Errand(Soul s, Spot spot) => spot.Does switch
    {
        Clip.Choose when !s.Bagged => Clip.Look,
        Clip.ChooseLow when !s.Bagged => Clip.LookLow,
        Clip.Pray or Clip.Offer when (s.Look.Role & Role.Visitor) != 0 => Clip.Photo,
        Clip.Offer when spot.Kit!.Wares.Any(w => !w.Gone) => Clip.Pray,
        Clip.Choose or Clip.ChooseLow or Clip.Sip when spot.Kit!.Wares.Any(w => w.Gone || w.Held) => Clip.Stand,
        _ => spot.Does
    };

    private void Choose(Soul s)
    {
        if (s.Goal >= 0 && s.Goal < _gates && !s.Keeper) _taken[s.Goal] = false;
        bool through = (s.Look.Role & Role.Pupil) != 0 || s.Laden || s.Stops > 3 + _random.Next(3);
        through |= _afoot > _walkers * _busy + 4;
        s.Goal = -1;
        if (!through)
        {
            float best = 1e9f;
            for (int i = 0; i < 14; i++)
            {
                int k = _random.Next(_spots.Count);
                if (_taken[k] || !Suits(s, _spots[k])) continue;
                float d = _spots[k].At.DistanceTo(s.At);
                float want = Abs(d - 16) + _random.NextSingle() * 10 + (_spots[k].Does is Clip.Pray or Clip.Offer && (s.Look.Role & Role.Devotee) != 0 ? -12 : 0);
                // Not beside somebody in the same cut of clothes.
                foreach (var o in _souls) if (o.Look == s.Look && o != s && !o.Away && o.At.DistanceSquaredTo(_spots[k].At) < 81) want += 9;
                if (d > 2 && want < best) (best, s.Goal) = (want, k);
            }
        }
        if (s.Goal < 0)
        {
            // Out by a lane other than the nearest.
            for (int i = 0; i < 4 && s.Goal < 0; i++)
            {
                int g = _random.Next(6);
                if ((Ason + Ways.Gates[g]).DistanceTo(s.At) > 22) s.Goal = _gates + g;
            }
            if (s.Goal < 0) s.Goal = _gates + _random.Next(6);
        }
        else _taken[s.Goal] = true;
        s.Stuck = 0;
    }

    private void Walk(Soul s, float dt)
    {
        if (s.Away)
        {
            // Out of sight round a corner; somebody else's errand begins in another lane.
            if ((s.Gone -= dt) > 0) return;
            if (_afoot >= _walkers * _busy) { s.Gone = 2 + _random.NextSingle() * 4; return; }
            var gate = Ason + Ways.Gates[_random.Next(6)];
            if (gate.DistanceSquaredTo(_player) < 24 * 24 || !_ways!.Free(gate, .3f)) { s.Gone = 1; return; }
            _afoot++;
            (s.Away, s.At, s.Aim, s.Stops, s.Goal) = (false, gate with { Y = Ground(gate) }, gate, 0, -1);
            s.Laden = s.Look.Load != Prop.Always;
        }
        if (s.There)
        {
            var spot = _spots[s.Goal];
            bool idle = s.Clip is Clip.Stand or Clip.Shuffle;
            s.Speed = 0;
            if (idle && Threatened(s))
            {
                // Let it by, then back to the same errand.
                (s.There, s.Set, s.Way, s.Head, s.Aim) = (false, false, Vector3.Zero, Vector3.Zero, spot.At);
                return;
            }
            if (!s.Set)
            {
                // Square up to it with small steps, and only then begin.
                Face(s, spot.Yaw, dt);
                s.At = s.At.MoveToward(spot.At, dt * .3f);
                float off = Abs(Mathf.AngleDifference(s.Yaw, spot.Yaw));
                bool still = off < .02f && Abs(s.Swing) < .05f && s.At.DistanceSquaredTo(spot.At) < 1e-6f;
                Play(s, off > .12f || s.At.DistanceSquaredTo(spot.At) > .0009f ? Clip.Shuffle : Clip.Stand);
                if (!still || (s.Stay -= dt) > 0) return;
                (s.At, s.Yaw, s.Swing, s.Set) = (spot.At, spot.Yaw, 0, true);
                s.Stay = spot.Does is Clip.Pray or Clip.Sip or Clip.Feel ? 9 + _random.NextSingle() * 14 : 0;
                Play(s, Errand(s, spot));
                return;
            }
            // Leaving waits for the hands to be empty and back at the sides.
            s.Stay -= dt;
            if (s.Clip != Clip.Stand || s.Stay > 0) return;
            (s.There, s.Set) = (false, false);
            s.Stops++;
            Choose(s);
            return;
        }
        if (s.Goal < 0) Choose(s);
        var goal = s.Goal < _gates ? _spots[s.Goal].At : Ason + Ways.Gates[s.Goal - _gates];
        float left = (goal - s.At).Slide(Vector3.Up).Length();
        s.Close = s.Goal < _gates && left < .4f ? s.Close + dt : 0;
        if (s.Goal < _gates && (left < .07f || s.Close > 1.6f) && !Threatened(s))
        {
            (s.There, s.Set, s.Close, s.Stay) = (true, false, 0, .3f + _random.NextSingle() * 1.4f);
            if (_spots[s.Goal].Does is Clip.Pray or Clip.Offer) Worship(s);
            return;
        }
        if (s.Goal >= _gates && left < 2.6f)
        {
            if (_player.DistanceSquaredTo(s.At) > 20 * 20) (s.Away, s.Gone) = (true, 1 + _random.NextSingle() * 5);
            else { s.Stops = 0; Choose(s); }
            return;
        }
        if (++s.Tick % 8 == 0 || s.Aim.DistanceSquaredTo(s.At) < .5f)
            s.Aim = left < 1.4f && s.Goal < _gates ? goal : _ways!.Down(_walking!.Result[s.Goal], s.At, 6);
        var want = (s.Aim - s.At) with { Y = 0 };
        want = want.LengthSquared() > .0004f ? want.Normalized() : s.Way;
        // Bends in the way are walked as curves, not as corners of the grid.
        s.Head = s.Head.LengthSquared() < .01f ? want : s.Head.Lerp(want, 1 - Exp(-5 * dt));
        want = s.Head.LengthSquared() > .04f ? s.Head.Normalized() : want;
        float pace = s.Pace * (s.Laden ? .8f : 1) * Mathf.Clamp(left * 1.4f, .35f, 1);
        var push = Vector3.Zero;
        var right = P(-want.Z, want.X);
        // Two who are caught face to face in a tight place turn a shoulder and squeeze by.
        bool squeeze = s.Stuck > .7f;
        Jostle(s, want, right, squeeze, ref push, ref pace);
        Meet(s, _player, (_player - _playerLast) / Max(dt, .001f), .32f, .32f, want, right, ref push, ref pace);
        foreach (var v in _rides)
            if (v.Hidden) continue;
            else if (v.Haul is { Parked: true }) Skirt(s, v, want, ref push);
            else Meet(s, v.Middle, v.Way * Max(v.Speed, v.Wait > .8f ? .5f : 0), v.Long, v.Wide, want, right, ref push, ref pace);
        if (_carMoving) Meet(s, _car, _carVelocity, 2.6f, 1.05f, want, right, ref push, ref pace);
        var velocity = (want * pace + push).LimitLength(s.Pace * 1.25f);
        s.Way = s.Way.Lerp(velocity, 1 - Exp(-5 * dt));
        var step = s.Way * dt;
        var next = s.At + step;
        bool loose = left < 2 || !_ways!.Free(s.At);
        if (!loose && !_ways!.Free(next))
        {
            if (_ways.Free(s.At + step with { X = 0 })) next = s.At + step with { X = 0 };
            else if (_ways.Free(s.At + step with { Z = 0 })) next = s.At + step with { Z = 0 };
            else next = s.At;
        }
        next = Aside(s, next, dt);
        float moved = (next - s.At).Length();
        s.Stuck = moved < s.Pace * dt * .25f ? s.Stuck + dt : Max(0, s.Stuck - dt * 2);
        if (s.Stuck > 5) { s.Tick = 7; Choose(s); }
        // Down a kerb or up a step without a jolt.
        s.At = next with { Y = Mathf.Lerp(s.At.Y, Ground(next), 1 - Exp(-13 * dt)) };
        s.Speed = Mathf.Lerp(s.Speed, moved / Max(dt, .001f), 1 - Exp(-4.5f * dt));
        if (s.Way.LengthSquared() > .02f) Face(s, Atan2(s.Way.X, s.Way.Z), dt);
        var gait = s.Laden ? Clip.WalkLoad : s.Bagged ? Clip.WalkBag : Clip.Walk;
        if (s.Speed > .16f) Play(s, gait);
        else if (s.Speed < .07f && s.Stuck > .5f) Play(s, s.Laden ? gait : Clip.Stand);
    }

    // Round the others afoot: past them on the left, and never shoulder to shoulder.
    private void Jostle(Soul s, Vector3 want, Vector3 right, bool squeeze, ref Vector3 push, ref float pace)
    {
        float elbow = squeeze ? .47f : .58f;
        var (kx, kz) = Key(s.At);
        for (int x = kx - 1; x <= kx + 1; x++)
            for (int z = kz - 1; z <= kz + 1; z++)
            {
                if (!_near.TryGetValue((x, z), out var list)) continue;
                foreach (var o in list)
                {
                    if (o == s) continue;
                    var d = (o.At - s.At) with { Y = 0 };
                    float r = d.Length();
                    if (r > 1.45f || r < 1e-4f) continue;
                    float ahead = d.Dot(want), side = d.Dot(right);
                    if (ahead > 0 && Abs(side) < .55f)
                    {
                        // Pass on the left, unless clearly nearer the other side.
                        float way = side > -.12f ? -1 : 1;
                        if (!_ways!.Free(s.At + right * way * .5f) && _ways.Free(s.At - right * way * .5f)) way = -way;
                        float urgency = (1.45f - ahead) * (o.Way.Dot(want) < 0 ? 1.1f : .8f);
                        push += right * way * urgency;
                        if (ahead < .75f && Abs(side) < .38f) pace *= Mathf.Clamp((ahead - .3f) * 2.2f, squeeze ? .6f : .12f, 1);
                    }
                    if (r < elbow) push -= d / r * (elbow - r) * 3.4f;
                }
            }
    }

    private Vector3 Aside(Soul s, Vector3 next, float dt, Ride? but = null)
    {
        // Never through a mudguard: whoever is brushed is shouldered off to the side.
        foreach (var v in _rides)
        {
            if (v.Hidden || v == but) continue;
            var d = (next - v.Middle) with { Y = 0 };
            var across = P(-v.Way.Z, v.Way.X);
            float off = d.Dot(across), need = v.Wide + .2f, over = v.Long + .2f - Abs(d.Dot(v.Way));
            // Nobody walks in at the end of one that stands: along it to the side.
            if (v.Haul is { Parked: true } && over is > 0 and < .3f && over < need - Abs(off))
            {
                var by = next + v.Way * (d.Dot(v.Way) < 0 ? -over : over) + across * Side(v, off) * dt * .5f;
                if (_ways!.Free(by) || !_ways.Free(next)) next = by;
                continue;
            }
            if (Abs(d.Dot(v.Way)) > v.Long + .12f || Abs(off) > need) continue;
            var aside = next + across * (off < 0 ? -1 : 1) * Min(need - Abs(off), dt * 1.1f);
            // Against a wall there is only on or back.
            if (!_ways!.Free(aside) && _ways.Free(next)) aside = next + v.Way * (d.Dot(v.Way) < 0 ? -1 : 1) * dt * 1.1f;
            if (_ways.Free(aside) || !_ways.Free(next)) next = aside;
        }
        return next;
    }

    // A parked cart is passed on the side where nobody is unloading, unless one is well over to the other already.
    private static float Side(Ride v, float off) => (v.Haul!.Round.Side == 0 ? 1 : -1) is var clear && off * clear > -.3f ? clear : -clear;

    // Round a cart that stands: seen from a way off, past its side or behind its end.
    private static void Skirt(Soul s, Ride v, Vector3 want, ref Vector3 push)
    {
        var d = (s.At - v.Middle) with { Y = 0 };
        if (d.LengthSquared() > 30) return;
        var across = P(-v.Way.Z, v.Way.X);
        float x = d.Dot(across), z = d.Dot(v.Way), over = want.Dot(across), along = want.Dot(v.Way), need = v.Wide + .34f;
        float before = Abs(z) - v.Long, beside = Abs(x) - v.Wide;
        if (before <= 0) { if (Abs(x) < need) push += across * (x < 0 ? -1 : 1) * (need - Abs(x)) * 3; }
        else if (z * along < 0 && before < 2.6f && Abs(along) > .3f && Abs(x + over / Abs(along) * before) < need)
        {
            float side = Side(v, x);
            push += across * side * Mathf.Clamp((need - x * side) * 1.6f / (before + .5f), 0, 1.3f);
            return;
        }
        // Straight at the side of it: to the end that lies nearer where they are going.
        if (beside > 0 && beside < 1.2f && x * over < 0 && Abs(z) < v.Long + .2f && Abs(over) > .5f) push += v.Way * (z + along * 2 < 0 ? -1 : 1) * (1.3f - beside);
    }

    // Step aside for what is coming: off its line, to whichever side is nearer and open.
    private void Meet(Soul s, Vector3 at, Vector3 velocity, float half, float wide, Vector3 want, Vector3 right, ref Vector3 push, ref float pace)
    {
        var d = (s.At - at) with { Y = 0 };
        if (d.LengthSquared() > 49) return;
        float speed = velocity.Length();
        if (speed < .1f)
        {
            // Standing still: walk round it.
            float r = d.Length(), reach = Max(half, wide) + .45f;
            if (r < reach && r > .01f) push += d / r * (reach - r) * 3 + right * (d.Dot(right) > 0 ? .5f : -.5f);
            return;
        }
        var way = velocity / speed;
        float along = d.Dot(way), reachAhead = half + 1.2f + speed * 1.7f;
        if (along < -half - .3f || along > reachAhead) return;
        var across = P(-way.Z, way.X);
        float off = d.Dot(across), need = wide + .42f;
        if (Abs(off) > need) return;
        float side = off >= 0 ? 1 : -1;
        if (!_ways!.Free(s.At + across * side * .8f) && _ways.Free(s.At - across * side * (Abs(off) + need))) side = -side;
        push += across * side * (1.2f + (need - Abs(off)) * 1.6f);
        if (want.Dot(across) * side < 0) pace *= .25f;
    }

    // A body turns with some weight: it gathers and loses its swing instead of snapping to each new heading.
    private static void Face(Soul s, float to, float dt)
    {
        const float haste = 7.5f;
        float off = Mathf.AngleDifference(s.Yaw, to);
        // Turning right round, keep to the side already begun: straight behind, left and right are equally near.
        if (Abs(off) > 2 && s.Swing * off < 0 && Abs(s.Swing) > .15f) off -= CopySign(Tau, off);
        s.Swing += Mathf.Clamp(off * haste * haste - 2 * haste * s.Swing, -45, 45) * dt;
        s.Swing = Mathf.Clamp(s.Swing, -3.6f, 3.6f);
        s.Yaw = Mathf.Wrap(s.Yaw + s.Swing * dt, -PI, PI);
    }

    // Is something on wheels about to come through where this person stands?
    private bool Threatened(Soul s)
    {
        foreach (var r in _rides)
        {
            if (r.Hidden || r.Speed < .12f && r.Wait < 1.5f) continue;
            var d = (s.At - r.Middle) with { Y = 0 };
            float along = d.Dot(r.Way);
            if (along > -r.Long * .5f && along < r.Long + .9f + r.Speed * 1.2f && Abs(d.Dot(P(-r.Way.Z, r.Way.X))) < r.Wide + .22f) return true;
        }
        return false;
    }

    private void Animate(Soul s, float dt)
    {
        var (_, count) = s.Look.Rows[s.Clip];
        s.Blend = Min(1, s.Blend + dt * 2.6f);
        if (Acting.Gait(s.Clip))
        {
            float travel = s.Speed * dt / (s.Look.Rig.Stride * s.Size);
            s.Frame = Mathf.PosMod(s.Frame + travel * count, count);
            return;
        }
        if (s.Clip == Clip.Pedal) { s.Frame = (s.Frame + (s.Ride?.Speed ?? 0) * dt * .42f * count) % count; return; }
        // On the way over from another clip whole frames are shown, which jerks whatever moves by then: he settles first.
        if (s.Blend < 1 && Acting.Once(s.Clip)) return;
        int before = (int)s.Frame;
        // Steps on the spot keep time with the turn.
        s.Frame += dt * Acting.Rate * (s.Clip == Clip.Shuffle ? 1.15f : .93f + .14f * (s.Seed % 1));
        if (s.Frame < count)
        {
            Cues(s, before, (int)s.Frame);
            return;
        }
        Cues(s, before, count);
        // A cart man's gestures are done once, and he goes on to the next thing.
        if (s.Haul is { } haul && Acting.Once(s.Clip))
        {
            (haul.Done, s.Frame) = (true, count - .01f);
            return;
        }
        s.Frame -= count;
        var next = s.Clip;
        if (s.Keeper) next = After(s);
        else if (s.There && s.Set && s.Clip != Clip.Stand && (s.Stay <= 0 || s.Clip is Clip.Choose or Clip.ChooseLow or Clip.Look or Clip.LookLow or Clip.Offer or Clip.Photo))
            (next, s.Stay) = (Clip.Stand, 1 + _random.NextSingle() * 2.5f);
        if (next != s.Clip) Play(s, next);
        else Cues(s, -1, (int)s.Frame);
    }

    // The next round of a seller's work. What was weighed out of the heap is made up from the basket.
    private Clip After(Soul s)
    {
        if (s.Own is Clip.Fry or Clip.Polish or Clip.Thread or Clip.Rest or Clip.Wait or Clip.Watch) return s.Own;
        bool rested = s.Clip == Pause(s.Own) || s.Clip == Clip.Call;
        if (!rested && _random.NextSingle() < .4f) return Pause(s.Own);
        if (s.Own is not (Clip.Tend or Clip.TendLow)) return s.Own;
        var first = s.Spot!.Value.Kit!.Wares[0];
        return first.Gone ? s.Own : s.Own == Clip.TendLow ? Clip.WeighLow : Wares.Flat(first.Good) ? Clip.Pack : Clip.Weigh;
    }

    private void Draw(Camera3D eye)
    {
        for (int i = 0; i < _looks.Length; i++) Array.Clear(_filled[i]);
        var view = eye.GlobalTransform.AffineInverse();
        float tan = Tan(Mathf.DegToRad(eye.Fov) / 2) * 1.9f, scale = 60 / eye.Fov;
        int pools = 0;
        foreach (var s in _souls)
        {
            if (s.Away) continue;
            var at = s.At;
            var seen = view * (at + Vector3.Up * .9f);
            float d = seen.Length();
            if (d > 11 && (seen.Z > 1 || Abs(seen.X) > -seen.Z * tan * 1.25f + 2)) continue;
            float far = d / scale;
            int level = far < 8.5f ? 0 : far < 24 ? 1 : 2, look = s.Index >= 0 ? s.Index : s.Index = Array.IndexOf(_looks, s.Look);
            var row = _rows[look][level];
            int o = _filled[look][level]++ * Stride;
            var basis = new Basis(Vector3.Up, s.Yaw).Scaled(Vector3.One * s.Size);
            if (s.Ride is not null) { at = s.Ride.Seat; basis = s.Ride.Body.Basis * new Basis(Vector3.Up, PI); }
            at -= Ason;
            (row[o], row[o + 1], row[o + 2], row[o + 3]) = (basis.X.X, basis.Y.X, basis.Z.X, at.X);
            (row[o + 4], row[o + 5], row[o + 6], row[o + 7]) = (basis.X.Y, basis.Y.Y, basis.Z.Y, at.Y);
            (row[o + 8], row[o + 9], row[o + 10], row[o + 11]) = (basis.X.Z, basis.Y.Z, basis.Z.Z, at.Z);
            (row[o + 12], row[o + 13], row[o + 14], row[o + 15]) = (s.Dye.R, s.Dye.G, s.Dye.B, s.Props);
            (row[o + 16], row[o + 17], row[o + 18]) = Rows(s);
            row[o + 19] = s.Seed;
            if (level < 2) Array.Copy(row, o, _rows[look][Cast], _filled[look][Cast]++ * Stride, Stride);
            if (d > 45 || s.Ride is not null) continue;
            Pool(ref pools, at, s.Yaw, .62f * s.Size, s.Clip is Clip.ChooseLow or Clip.LookLow or Clip.WeighLow or Clip.TendLow or Clip.Watch ? .9f : .7f);
        }
        foreach (var r in _rides) if (!r.Hidden) Pool(ref pools, r.At - Ason, Atan2(r.Way.X, r.Way.Z), r.Wide * 2.2f, r.Haul is null ? r.Long * 2.3f : 2.2f);
        for (int i = 0; i < _looks.Length; i++)
            for (int level = 0; level < Buckets; level++)
            {
                int n = _filled[i][level];
                if (n > 0) _shown[i][level].Buffer = _rows[i][level];
                if (_shown[i][level].VisibleInstanceCount != n) _shown[i][level].VisibleInstanceCount = n;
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

    // The player bumps into the nearest people, not through them.
    private void Bodies(Vector3 player, bool driving)
    {
        int n = 0;
        if (!driving)
            foreach (var s in _souls)
            {
                if (n == _bodies.Length) break;
                if (s.Away || s.Keeper || s.Ride is not null || s.At.DistanceSquaredTo(player with { Y = s.At.Y }) > 2.6f * 2.6f) continue;
                _bodies[n].Position = s.At;
                _bodies[n++].CollisionLayer = 16;
            }
        for (; n < _bodies.Length; n++) _bodies[n].CollisionLayer = 0;
    }

    /// <summary>For pictures: everybody in ranks, each playing one clip.</summary>
    internal void Parade(Vector3 at, float yaw, Clip? clip, int first)
    {
        foreach (var s in _souls) (s.Away, s.Gone) = (true, 1e9f);
        foreach (var r in _rides) (r.Hidden, r.Gone, r.Body.Visible) = (true, 1e9f, false);
        for (int i = 0; i < 12; i++)
        {
            int k = first + i;
            if (clip is null && k >= _looks.Length) break;
            var look = clip is null ? _looks[k] : _looks[k % _looks.Length];
            var s = _souls.FirstOrDefault(o => o.Look == look && o.Ride is null && o.Haul is null);
            if (s is null) continue;
            s.Away = false;
            s.Keeper = true;
            s.Goal = -1;
            s.At = at + new Vector3((i % 6 - 2.5f) * 1.05f, 0, i / 6 * 1.7f).Rotated(Vector3.Up, yaw);
            s.At.Y = _grade.Height(s.At);
            s.Yaw = yaw;
            s.Own = clip ?? (s.Laden ? Clip.WalkLoad : Clip.Walk);
            s.Speed = 1;
            Play(s, s.Own, true);
            s.Frame = s.Look.Rows[s.Own].Count * (i * .083f + .04f);
        }
    }
}
