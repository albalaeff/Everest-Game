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
        internal bool Keeper, There, Away, Bagged, Laden;
        internal float Stay, Stuck, Gone;
        internal int Stops, Tick, Index = -1;
        internal Vector3 Aim;
        internal Ride? Ride;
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
    private Vector3 _player, _playerLast;
    internal Action<Vector3>? Horn;

    private const int Stride = 20;
    // Three levels of detail, and the shadows of the nearest, which the middle one throws for them.
    private const int Cast = 3, Buckets = 4;

    internal Crowd(Node3D root, Valley valley, IReadOnlyList<PackedScene> cast)
    {
        _root = root;
        _grade = valley.Grade;
        _day = valley.Day;
        _tole = valley.Asan;
        _spots = [.. valley.Asan.Spots];
        _taken = new bool[_spots.Count];
        _looks = Looks.Make(cast, root, (Texture2D)valley.Asan.Surface.GetShaderParameter("grain"));
        Populate();
        Wheels();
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
                    Mesh = _looks[i].Meshes[level == Cast ? 1 : level], InstanceCount = most, VisibleInstanceCount = 0,
                    CustomAabb = new(new(-90, -12, -90), new(180, 24, 180))
                };
                _rows[i][level] = new float[most * Stride];
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Asan{i}_{level}", Multimesh = _shown[i][level], MaterialOverride = _looks[i].Material, Position = Ason,
                    CastShadow = level == 1 ? GeometryInstance3D.ShadowCastingSetting.On : level == Cast ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off,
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
            Look = look, At = at, Yaw = yaw, Aim = at, Size = look.Size * (.96f + .07f * _random.NextSingle()), Seed = (visitor ? 2 : 0) + _random.NextSingle() * .98f,
            Dye = Shade(look.Dyes[worn % look.Dyes.Length]), Pace = ((look.Role & Role.Elder) != 0 ? .72f : (look.Role & Role.Porter) != 0 ? .95f : 1.05f) * (.88f + .3f * _random.NextSingle()),
            Laden = look.Load != Prop.Always, Tick = _random.Next(8)
        };
        soul.Frame = _random.Next(40);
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

    private static Clip Of(Act act) => act switch
    {
        Act.Weigh => Clip.Weigh, Act.Sell => Clip.Sell, Act.Call => Clip.Call, Act.Bag => Clip.Bag, Act.Show => Clip.Show, Act.Thread => Clip.Thread,
        Act.Fry => Clip.Fry, Act.Steam => Clip.Steam, Act.Pour => Clip.Pour, Act.Bargain => Clip.Bargain, Act.Browse => Clip.Browse, Act.Pick => Clip.Pick,
        Act.Sip => Clip.Sip, Act.Try => Clip.Try, Act.Pray => Clip.Pray, Act.Offer => Clip.Offer, Act.Rest => Clip.Rest, Act.Photo => Clip.Photo,
        Act.Unload => Clip.Bag, _ => Clip.Stand
    };

    private void Populate()
    {
        for (int i = 0; i < _spots.Count; i++)
        {
            var spot = _spots[i];
            if (!spot.Keeper) continue;
            var act = Of(spot.Act);
            var look = spot.Act switch
            {
                Act.Rest => Pick(r => (r & (Role.Elder | Role.Shopper)) != 0),
                Act.Fry or Act.Steam or Act.Pour => Pick(r => (r & Role.Cook) != 0),
                _ => Pick(r => (r & Role.Keeper) != 0)
            };
            var soul = Add(look, spot.At, spot.Yaw);
            (soul.Keeper, soul.There, soul.Own, soul.Goal, soul.Spot) = (true, true, act, i, spot);
            Play(soul, act, true);
            soul.Frame = _random.NextSingle() * look.Rows[act].Count;
            _taken[i] = true;
        }
        var open = Enumerable.Range(0, _spots.Count).Where(i => !_spots[i].Keeper).OrderBy(_ => _random.Next()).ToList();
        void Send(int count, Func<Role, bool> fits, bool placed)
        {
            for (int i = 0; i < count; i++)
            {
                var look = Pick(fits);
                if (placed && open.Count > 60)
                {
                    int s = open.FindLastIndex(k => !_souls.Any(o => o.Look == look && o.At.DistanceSquaredTo(_spots[k].At) < 100));
                    if (s < 0) s = open.Count - 1;
                    int at = s;
                    s = open[at];
                    open.RemoveAt(at);
                    var soul = Add(look, _spots[s].At, _spots[s].Yaw);
                    (soul.Goal, soul.There, soul.Stay) = (s, true, 4 + _random.NextSingle() * 22);
                    _taken[s] = true;
                    Play(soul, Of(_spots[s].Act), true);
                    soul.Frame = _random.NextSingle() * look.Rows[soul.Clip].Count;
                }
                else Add(look, Vector3.Zero, _random.NextSingle() * Tau);
            }
        }
        Send(104, r => (r & Role.Shopper) != 0, true);
        Send(18, r => (r & Role.Porter) != 0, false);
        Send(14, r => (r & Role.Pupil) != 0, false);
        Send(6, r => (r & Role.Visitor) != 0, false);
        Send(116, r => (r & (Role.Shopper | Role.Devotee | Role.Elder)) != 0, false);
    }

    private static bool Counts(Clip clip) => clip is Clip.Walk or Clip.WalkBag or Clip.WalkLoad or Clip.Push;

    private void Play(Soul s, Clip clip, bool cut = false)
    {
        if (s.Clip == clip && !cut) return;
        s.From = s.Look.Rows[s.Clip].From + (int)s.Frame % s.Look.Rows[s.Clip].Count;
        bool gait = Counts(s.Clip) && Counts(clip);
        s.Clip = clip;
        if (!gait) s.Frame = 0;
        s.Blend = cut || gait ? 1 : 0;
        uint Bit(Prop p) => p == Prop.Always ? 0 : 1u << ((int)p - 1);
        s.Props = Bit(clip switch
        {
            Clip.Sip or Clip.Rest => Prop.Tea, Clip.Weigh => Prop.Scales, Clip.Pour => Prop.Kettle, Clip.Fry => Prop.Ladle, Clip.Show => Prop.Cloth,
            Clip.Thread => Prop.Beads, Clip.Photo => Prop.Phone, Clip.Offer => Prop.Offering, Clip.WalkBag => Prop.Bag, _ => Prop.Always
        }) | (s.Laden ? Bit(s.Look.Load) : 0);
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
        dt = Min(dt, .1f);
        _time += dt;
        _player = player;
        if (_ways is null)
        {
            var world = _root.GetWorld3D().DirectSpaceState;
            _ways = new(_grade, world);
            _gates = _spots.Count;
            _walking = Ways.Fields(_ways, [.. _spots.Select(s => s.At), .. Ways.Gates.Select(g => Ason + g)], false);
            _riding = Ways.Fields(_ways, [.. Ways.Gates.Select(g => Ason + g)], true, [.. _spots.Select(s => s.At)]);
            Scatter();
        }
        if (_walking!.IsCompletedSuccessfully && _riding!.IsCompletedSuccessfully)
        {
            Hash();
            Roll(dt, car, carSpeed, driving);
            foreach (var s in _souls) if (s.Ride is null && !s.Keeper) Walk(s, dt);
        }
        foreach (var s in _souls) Animate(s, dt);
        _tole.Walkers.Clear();
        _tole.Walkers.Add(player);
        _tole.Standing.Clear();
        foreach (var s in _souls) if (!s.Away && s.At.DistanceSquaredTo(Ason with { Y = s.At.Y }) < 64) (s.There ? _tole.Standing : _tole.Walkers).Add(s.At);
        Draw(eye);
        Bodies(player, driving);
        Listen(dt);
        _playerLast = player;
        Cost = Cost * .98f + (Time.GetTicksUsec() - start) * .00002f;
    }

    /// <summary>Milliseconds a frame spent here, averaged over the last second or so.</summary>
    internal float Cost { get; private set; }

    private bool _awake;

    private void Sleep()
    {
        _awake = false;
        foreach (var source in Sources()) source.Stop();
        foreach (var level in _shown) foreach (var mesh in level) mesh.VisibleInstanceCount = 0;
        _shade.VisibleInstanceCount = 0;
        foreach (var body in _bodies) body.CollisionLayer = 0;
        foreach (var ride in _rides) ride.Body.Visible = false;
    }

    // Everyone without a spot starts somewhere along the lanes.
    private void Scatter()
    {
        foreach (var s in _souls)
        {
            if (s.There || s.Keeper || s.Ride is not null) continue;
            for (int i = 0; i < 80; i++)
            {
                var gate = Ways.Gates[_random.Next(6)];
                float t = _random.NextSingle();
                var p = Ason + gate * t + P(_random.NextSingle() * 9 - 4.5f, _random.NextSingle() * 9 - 4.5f);
                if (!_ways!.Free(p, .3f)) continue;
                s.At = s.Aim = p;
                break;
            }
        }
        foreach (var r in _rides)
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
            if (s.Ride is not null) continue;
            if (!s.Keeper) { _walkers++; if (!s.Away) _afoot++; continue; }
            // Sellers shut up shop, or open it, while nobody is looking.
            bool home = _busy < .1f;
            if (home != s.Away && s.At.DistanceSquaredTo(_player) > 34 * 34) s.Away = home;
        }
        foreach (var list in _near.Values) { list.Clear(); _spare.Push(list); }
        _near.Clear();
        foreach (var s in _souls)
        {
            if (s.Away || s.Ride is not null) continue;
            var key = Key(s.At);
            if (!_near.TryGetValue(key, out var list)) _near[key] = list = _spare.Count > 0 ? _spare.Pop() : [];
            list.Add(s);
        }
    }

    private bool Suits(Soul s, Spot spot) => spot.Act switch
    {
        Act.Pray or Act.Offer => (s.Look.Role & (Role.Devotee | Role.Elder)) != 0,
        Act.Try => s.Look.Rig.Woman,
        Act.Pick => (s.Look.Role & (Role.Elder | Role.Visitor)) == 0,
        Act.Sip => (s.Look.Role & Role.Pupil) == 0,
        _ => true
    };

    private void Choose(Soul s)
    {
        if (s.Goal >= 0 && s.Goal < _gates && !s.Keeper) _taken[s.Goal] = false;
        bool through = (s.Look.Role & Role.Pupil) != 0 || s.Laden && s.Stops > 0 || s.Stops > 3 + _random.Next(3);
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
                float want = Abs(d - 16) + _random.NextSingle() * 10 + (_spots[k].Act is Act.Pray or Act.Offer && (s.Look.Role & Role.Devotee) != 0 ? -12 : 0);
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
            (s.Away, s.At, s.Aim, s.Stops, s.Bagged, s.Goal) = (false, gate, gate, 0, false, -1);
            s.Laden = s.Look.Load != Prop.Always;
        }
        if (s.There)
        {
            var spot = _spots[s.Goal];
            s.Speed = 0;
            if (Threatened(s))
            {
                // Let it by, then back to the same errand.
                (s.There, s.Way, s.Head, s.Aim) = (false, Vector3.Zero, Vector3.Zero, spot.At);
                return;
            }
            Face(s, spot.Yaw, dt);
            s.At = s.At.MoveToward(spot.At, dt * .35f);
            if (Abs(Mathf.AngleDifference(s.Yaw, spot.Yaw)) < .3f) Play(s, s.Laden ? Clip.WalkLoad : (s.Look.Role & Role.Visitor) != 0 && s.Stops % 2 == 0 ? Clip.Photo : Of(spot.Act));
            if ((s.Stay -= dt) > 0 || s.Frame < s.Look.Rows[s.Clip].Count - 3 && !Counts(s.Clip)) return;
            s.There = false;
            s.Stops++;
            s.Bagged |= spot.Act is Act.Bargain or Act.Browse or Act.Pick && s.Look.Load == Prop.Always && _random.NextSingle() < .7f;
            Choose(s);
            return;
        }
        if (s.Goal < 0) Choose(s);
        var goal = s.Goal < _gates ? _spots[s.Goal].At : Ason + Ways.Gates[s.Goal - _gates];
        float left = (goal - s.At).Slide(Vector3.Up).Length();
        if (s.Goal < _gates && left < .32f && !Threatened(s))
        {
            (s.There, s.Stay) = (true, 9 + _random.NextSingle() * 20);
            if (_spots[s.Goal].Act is Act.Pray or Act.Offer) Worship(s);
            if (s.Laden) { s.Laden = false; s.Stay = 7; s.Props = 0; }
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
        Meet(s, _player, (_player - _playerLast) / Max(dt, .001f), .32f, .32f, want, right, ref push, ref pace);
        foreach (var v in _rides)
            if (!v.Hidden) Meet(s, v.At, v.Way * Max(v.Speed, v.Wait > .8f ? .5f : 0), v.Long, v.Wide, want, right, ref push, ref pace);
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
        // Never through a mudguard: whoever is brushed is shouldered off to the side.
        foreach (var v in _rides)
        {
            if (v.Hidden) continue;
            var d = (next - v.At) with { Y = 0 };
            var across = P(-v.Way.Z, v.Way.X);
            float off = d.Dot(across), need = v.Wide + .2f;
            if (Abs(d.Dot(v.Way)) > v.Long + .12f || Abs(off) > need) continue;
            var aside = next + across * (off < 0 ? -1 : 1) * Min(need - Abs(off), dt * 1.1f);
            // Against a wall there is only on or back.
            if (!_ways!.Free(aside) && _ways.Free(next)) aside = next + v.Way * (d.Dot(v.Way) < 0 ? -1 : 1) * dt * 1.1f;
            if (_ways.Free(aside) || !_ways.Free(next)) next = aside;
        }
        float moved = (next - s.At).Length();
        s.Stuck = moved < s.Pace * dt * .25f ? s.Stuck + dt : Max(0, s.Stuck - dt * 2);
        if (s.Stuck > 5) { s.Tick = 7; Choose(s); }
        s.At = next;
        s.Speed = Mathf.Lerp(s.Speed, moved / Max(dt, .001f), 1 - Exp(-4.5f * dt));
        if (s.Way.LengthSquared() > .02f) Face(s, Atan2(s.Way.X, s.Way.Z), dt);
        var gait = s.Laden ? Clip.WalkLoad : s.Bagged ? Clip.WalkBag : Clip.Walk;
        if (s.Speed > .16f) Play(s, gait);
        else if (s.Speed < .07f && s.Stuck > .5f) Play(s, s.Laden ? gait : Clip.Stand);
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
            var d = (s.At - r.At) with { Y = 0 };
            float along = d.Dot(r.Way);
            if (along > -r.Long * .5f && along < r.Long + .9f + r.Speed * 1.2f && Abs(d.Dot(P(-r.Way.Z, r.Way.X))) < r.Wide + .22f) return true;
        }
        return false;
    }

    private void Animate(Soul s, float dt)
    {
        var (_, count) = s.Look.Rows[s.Clip];
        s.Blend = Min(1, s.Blend + dt * 2.6f);
        if (Counts(s.Clip))
        {
            float travel = s.Speed * dt / (s.Look.Rig.Stride * s.Size);
            s.Frame = (s.Frame + travel * count) % count;
            return;
        }
        if (s.Clip == Clip.Pedal) { s.Frame = (s.Frame + (s.Ride?.Speed ?? 0) * dt * .42f * count) % count; return; }
        s.Frame += dt * Acting.Rate * (.92f + .16f * (s.Seed % 1));
        if (s.Frame < count) return;
        s.Frame %= count;
        if (!s.Keeper || s.Own == Clip.Rest) return;
        // Between rounds of their work sellers call out, talk prices and look about.
        bool sits = Acting.Seated(s.Own);
        s.Stops++;
        var next = _random.NextSingle() < .62f ? s.Own : sits ? _random.Next(2) == 0 ? Clip.Sell : Clip.Weigh : _random.Next(4) switch { 0 => Clip.Call, 1 => Clip.Point, 2 => Clip.Bargain, _ => Clip.Stand };
        if (s.Own is Clip.Thread && sits) next = Clip.Thread;
        Play(s, next);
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
            float floor = s.Keeper ? s.At.Y : _ways?.Floor(s.At, s.At.Y) ?? s.At.Y;
            if (s.There && !s.Keeper) floor = s.At.Y;
            var at = s.At with { Y = floor };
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
            var (from, count) = s.Look.Rows[s.Clip];
            int f = Math.Min((int)s.Frame, count - 1);
            if (s.Blend < 1) (row[o + 16], row[o + 17], row[o + 18]) = (s.From, from + f, Mathf.SmoothStep(0, 1, s.Blend));
            else (row[o + 16], row[o + 17], row[o + 18]) = (from + f, from + f + 1, s.Frame - f);
            row[o + 19] = s.Seed;
            if (level == 0) Array.Copy(row, o, _rows[look][Cast], _filled[look][Cast]++ * Stride, Stride);
            if (d > 45 || s.Ride is not null) continue;
            Pool(ref pools, at, s.Yaw, .62f * s.Size, s.Clip is Clip.Pick or Clip.Sell or Clip.Weigh ? .9f : .7f);
        }
        foreach (var r in _rides) if (!r.Hidden) Pool(ref pools, r.At - Ason, Atan2(r.Way.X, r.Way.Z), r.Wide * 2.2f, r.Long * 2.3f);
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
                _bodies[n].Position = s.At with { Y = _ways!.Floor(s.At, s.At.Y) };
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
            var s = _souls.FirstOrDefault(o => o.Look == look && o.Ride is null);
            if (s is null) continue;
            s.Away = false;
            s.Keeper = true;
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
