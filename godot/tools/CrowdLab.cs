using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;
using Godot;
using N2 = System.Numerics.Vector2;

// Only in a CheckBazaar build: the player among a few people on an empty floor, for a close look at shoulders, arms and
// shoes. It loads in seconds. See docs/kathmandu-crowds.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="man:m013w:-.45,0:180 man:f003k:.45,0:0 you:0,2.4:0 film:gap:W2:3:side|own" godot res://tools/crowd-lab.tscn
public partial class CrowdLab : Node3D, IThrong
{
    private readonly Camera3D _view = new() { Near = .04f, Far = 120 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly CharacterBody3D _feet = new() { CollisionLayer = 32, CollisionMask = 1 | 2 | 4 | 8, FloorSnapLength = .34f };
    private readonly List<Man> _people = [];
    private Look[] _looks = [];
    private Troupe _troupe = null!;
    private Passage _passage = null!;
    private Traveller _traveller = null!;
    private float _yaw, _pitch, _step;
    private int _ticks;
    private bool _hidden;

    private sealed class Man : Figure
    {
        internal N2 Going;
        internal Busy Busy;
    }

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static float[] Ns(string s) => [.. s.Split(',').Select(N)];

    public override async void _Ready()
    {
        try
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(60, .2f, 60) }, Position = Vector3.Up * -.1f, MaterialOverride = Tiles() });
            var ground = new StaticBody3D { CollisionLayer = 2 };
            ground.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
            AddChild(ground);
            AddChild(_view);
            _view.MakeCurrent();
            AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("a9bccb"), AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    AmbientLightColor = new("c9d4de"), AmbientLightEnergy = .7f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4
                }
            });
            AddChild(new DirectionalLight3D
            {
                Rotation = new(-.95f, .7f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.8f, ShadowEnabled = true, DirectionalShadowMaxDistance = 20,
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, ShadowNormalBias = 1.1f
            });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            var steps = OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(':')).ToArray();
            var cuts = steps.Where(s => s[0] == "man").Select(s => s[1]).ToHashSet();
            // Only the figures asked for: the whole cast takes a quarter of a minute to load.
            var cast = Godot.DirAccess.GetFilesAt("res://climbers/city").Where(f => f.EndsWith(".gltf", StringComparison.Ordinal)).Select(f => "res://climbers/city/" + f)
                .Where(f => Godot.FileAccess.GetFileAsString(f) is var text && cuts.Any(c => text.Contains(c[..4] + "_", StringComparison.Ordinal))).Select(f => GD.Load<PackedScene>(f)).ToList();
            _looks = Looks.Make(cast, this, StreetMesh.Noise(), cuts);
            _troupe = new Troupe(this, _looks);
            var capsule = new CapsuleShape3D { Radius = .296f, Height = 1.76f };
            _feet.AddChild(new CollisionShape3D { Position = Vector3.Up * .885f, Shape = capsule });
            AddChild(_feet);
            _passage = new Passage(_feet, capsule) { Height = _ => 0 };
            _passage.Throngs.Add(this);
            _troupe.Posed = (f, acting) =>
            {
                var space = new Transform3D(new Basis(Vector3.Up, f.Yaw + (f.Passer?.Swivel ?? 0)).Scaled(Vector3.One * f.Size), f.Here);
                _joints[f] = [.. acting.Joints().Select(j => space * j)];
            };
            _traveller = new Traveller(this) { Among = _passage.Press, Beside = _passage.Beside };
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in steps) await Do(step);
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    // Half a metre to a tile, so that sliding shoes show.
    private static StandardMaterial3D Tiles()
    {
        using var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgb8);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++) image.SetPixel(x, y, new Color("7d776c") * (((x / 32 + y / 32) & 1) == 0 ? 1 : .86f) * (x % 128 < 2 || y % 128 < 2 ? .6f : 1));
        image.GenerateMipmaps();
        return new() { AlbedoTexture = ImageTexture.CreateFromImage(image), Uv1Triplanar = true, Uv1Scale = Vector3.One * .5f, Roughness = .9f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
    }

    void IThrong.Near(Vector3 at, float within, List<Passer> into)
    {
        foreach (var m in _people)
        {
            if (m.At.DistanceSquaredTo(at) > within * within) continue;
            var p = m.Passer ??= new Passer { Open = !m.Look.Rig.Woman, Build = m.Look.Room(m.Size), Temper = .85f + m.Seed % 1 * .4f };
            (p.At, p.Yaw, p.Going, p.Busy) = (Passage.Plan(m.At), m.Yaw, m.Going, m.Busy);
            into.Add(p);
        }
    }

    private void Tick(HashSet<char> keys)
    {
        const float dt = 1 / 60f;
        float Axis(char plus, char minus) => (keys.Contains(plus) ? 1 : 0) - (keys.Contains(minus) ? 1 : 0);
        _yaw += Axis('<', '>') * dt * 1.9f;
        var move = new Vector3(Axis('D', 'A'), 0, Axis('S', 'W')).Normalized().Rotated(Vector3.Up, _yaw);
        var travel = _passage.Walk(dt, _yaw, move * (keys.Contains('^') ? 5.55f : 2.55f));
        _step += _traveller.Step(_feet, travel, _yaw, dt);
        foreach (var m in _people)
        {
            bool walks = m.Busy == Busy.Walking;
            var going = m.Going;
            if (m.Passer is { } p)
            {
                if (walks)
                {
                    m.At += new Vector3(p.Off.X, 0, p.Off.Y);
                    (p.Off, p.At) = (default, Passage.Plan(m.At));
                    going = _passage.Press.Past(p, (m.Going * p.Pace + p.Drift) * dt, _passage.People) / dt;
                }
            }
            if (walks)
            {
                m.At += new Vector3(going.X, 0, going.Y) * dt;
                m.Speed += (going.Length() - m.Speed) * (1 - Mathf.Exp(-dt * 12));
                if (m.Speed > .1f) m.Yaw = Mathf.LerpAngle(m.Yaw, Mathf.Atan2(going.X, going.Y), 1 - Mathf.Exp(-dt * 6));
                m.Begin(m.Look.Load != Prop.Always ? Clip.WalkLoad : m.Speed > .12f ? Clip.Walk : Clip.Stand);
            }
            if (Acting.Gait(m.Clip)) m.Stride(dt);
            else m.Frame = Mathf.PosMod(m.Frame + dt * Acting.Rate, m.Look.Rows[m.Clip].Count);
            m.Blend = Mathf.Min(1, m.Blend + dt / .35f);
        }
        _traveller.Walk(_feet, _yaw, dt);
        _troupe.Begin(dt, _view, _feet.Position, _passage.You, _traveller.Shod, _traveller.Legs);
        if (!_hidden) foreach (var m in _people) _troupe.Show(m);
        _troupe.End();
        _ticks++;
        Measure(dt);
    }

    // Limbs as rods of some thickness: where they start and end among the joints, and how thick they are.
    private static readonly (string Name, int From, int To, float Thick)[] Rods =
    [
        ("chest", 1, 1, .115f), ("shoulders", 4, 11, .06f), ("waist", 0, 1, .11f), ("head", 3, 3, .1f),
        ("left arm", 4, 5, .048f), ("left forearm", 5, 6, .036f), ("left hand", 6, 6, .04f), ("left thigh", 7, 8, .07f), ("left shin", 8, 9, .05f), ("left foot", 9, 10, .035f),
        ("right arm", 11, 12, .048f), ("right forearm", 12, 13, .036f), ("right hand", 13, 13, .04f), ("right thigh", 14, 15, .07f), ("right shin", 15, 16, .05f), ("right foot", 16, 17, .035f)
    ];
    private readonly Dictionary<Figure, Vector3[]> _joints = [], _last = [];
    private readonly Dictionary<object, (Vector3[] Was, Vector3[] Before)> _moved = [];
    private readonly Dictionary<string, (float Worst, float At)> _worst = [];

    private static float Apart((string Name, int From, int To, float Thick) a, Vector3[] p, (string Name, int From, int To, float Thick) b, Vector3[] q)
    {
        var near = Geometry3D.GetClosestPointsBetweenSegments(p[a.From], p[a.To], q[b.From], q[b.To]);
        return near[0].DistanceTo(near[1]) - a.Thick - b.Thick;
    }

    private void Note(string what, float value)
    {
        if (!_worst.TryGetValue(what, out var w) || value > w.Worst) _worst[what] = (value, _ticks / 60f);
    }

    // How far limbs are in each other, how far shoes slide while they stand, and how suddenly joints move.
    private void Measure(float dt)
    {
        var you = _traveller.Joints();
        if (OS.GetEnvironment("EVEREST_LAB_TRACE") != "")
            GD.Print($"T {_ticks} feet {_feet.Position.X * 1000:0},{_feet.Position.Y * 1000:0},{_feet.Position.Z * 1000:0} hips {you[0].X * 1000:0},{you[0].Y * 1000:0},{you[0].Z * 1000:0} left {you[10].X * 1000:0},{you[10].Y * 1000:0},{you[10].Z * 1000:0} right {you[17].X * 1000:0},{you[17].Y * 1000:0},{you[17].Z * 1000:0} wrists {Mil(you[6])} {Mil(you[13])} elbows {Mil(you[5])} {Mil(you[12])} turn {Mathf.RadToDeg(_passage.Press.Turn):0.0} tuck {_passage.Press.Tuck(-1):0.00},{_passage.Press.Tuck(1):0.00} brace {_passage.Press.Brace:0.00} arm {_passage.Press.Arm} front {_passage.Press.Front:0.00} stride {_passage.Press.Stride:0.00}");
        string Mil(Vector3 v) => $"{(v.X - _feet.Position.X) * 1000:0},{v.Y * 1000:0},{(v.Z - _feet.Position.Z) * 1000:0}";
        if (OS.GetEnvironment("EVEREST_LAB_TRACE") != "")
            foreach (var (f, joints) in _joints)
                if (f.Live is { } l)
                    GD.Print($"M {_ticks} {f.Look.Rig.Id} at {f.Here.X * 1000:0},{f.Here.Z * 1000:0} yaw {Mathf.RadToDeg(f.Yaw):0} twist {Mathf.RadToDeg(f.Passer?.Twist ?? 0):0} tuck {f.Passer?.Tuck ?? 0:0.00} notice {f.Passer?.Notice ?? 0:0.00} speed {f.Speed:0.00} frame {f.Frame:0.0} shoulders {Mil(joints[4])} {Mil(joints[11])} elbows {Mil(joints[5])} {Mil(joints[12])} wrists {Mil(joints[6])} {Mil(joints[13])} " + string.Join(" ", new[] { 0, 1 }.Select(i => $"{"LR"[i]} {joints[10 + i * 7].X * 1000:0},{joints[10 + i * 7].Y * 1000:0},{joints[10 + i * 7].Z * 1000:0} down {l.Feet.Feet[i].Down} air {l.Feet.Feet[i].Air:0.00} moved {l.Feet.Feet[i].Moved.Length() * 1000:0} round {l.Feet.Feet[i].Round.Length() * 1000:0} slid {l.Feet.Feet[i].Slid * 1000:0}")));
        foreach (var (f, joints) in _joints)
        {
            if ((joints[0] - you[0]).Length() > 1.4f) continue;
            foreach (var a in Rods)
                foreach (var b in Rods)
                    if (Apart(a, you, b, joints) is < -.004f and var gap) Note($"your {a.Name} in {f.Look.Rig.Id}'s {b.Name}, mm", -gap * 1000);
        }
        // What sticks out of the body the rules go by, while it matters.
        void Fits(string who, Body body, Vector3[] now)
        {
            foreach (var r in Rods)
            {
                if (r.Name.Contains("foot") || r.Name.Contains("shin") || r.Name.Contains("thigh")) continue;
                foreach (int j in new[] { r.From, r.To })
                {
                    var at = new Body(Passage.Plan(now[j]), 0, new(0, r.Thick));
                    if (at.From(body).Gap + 2 * r.Thick is > .004f and var beyond) Note($"beyond {who}'s body by {r.Name}'s {(j == r.From ? "start" : "end")}, mm", beyond * 1000);
                }
            }
        }
        if (Mathf.Abs(_passage.Press.Turn) > .5f)
        {
            Fits("your", _passage.Press.You with { At = Passage.Plan(_feet.Position) }, you);
            foreach (var (f, joints) in _joints) if (f.Passer is { Tuck: > .6f } p) Fits(f.Look.Rig.Id, p.Body, joints);
        }
        Watch("you", _traveller, you);
        foreach (var (f, joints) in _joints) Watch(f.Look.Rig.Id, f, joints);
        foreach (var (f, joints) in _joints) _last[f] = joints;
        _joints.Clear();

        void Watch(string who, object key, Vector3[] now)
        {
            if (_moved.TryGetValue(key, out var m) && (now[0] - m.Was[0]).Length() < .3f)
            {
                foreach (int ball in new[] { 10, 17 })
                    if (now[ball].Y < .008f && m.Was[ball].Y < .008f) Note($"{who}: shoe slides, mm a tick", ((now[ball] - m.Was[ball]) with { Y = 0 }).Length() * 1000);
                for (int i = 0; i < now.Length; i++)
                    if (m.Before.Length > 0) Note($"{who}: joint {i} jerks, mm a tick a tick", (now[i] - 2 * m.Was[i] + m.Before[i]).Length() * 1000);
            }
            _moved[key] = (now, _moved.TryGetValue(key, out var was) ? was.Was : []);
        }
    }

    // Without a graphics card nearly all the time goes to drawing, so only the pictures that are kept are drawn.
    private void Draw(bool on) => RenderingServer.ViewportSetActive(GetViewport().GetViewportRid(), on);

    private void Look(string how)
    {
        _traveller.External(how != "own");
        if (how == "own")
        {
            float lean = Mathf.Lerp(.16f, .237f, Mathf.SmoothStep(.25f, 1.4f, -_pitch));
            _view.Fov = 71;
            _view.Transform = new(Basis.FromEuler(new(_pitch, _yaw, 0)), _feet.Position + new Vector3(0, 1.63f + .021f * Mathf.Sin(_step), -lean).Rotated(Vector3.Up, _yaw));
            return;
        }
        // side,up,ahead[,aim[,fov]], from the player's place, or with "@" in front from the middle of the floor.
        bool still = how[0] == '@';
        var v = Ns(still ? how[1..] : how);
        var from = still ? Vector3.Zero : _feet.Position with { Y = 0 };
        _view.Fov = v.Length > 4 ? v[4] : 38;
        _view.Position = from + new Vector3(v[0], v[1], -v[2]);
        var aim = from + Vector3.Up * (v.Length > 3 ? v[3] : 1);
        _view.LookAt(aim, Mathf.Abs(v[0]) + Mathf.Abs(v[2]) < .1f ? Vector3.Forward : Vector3.Up);
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "man": // man:cut:x,z:way it faces in degrees, 0 south:what it is busy with:clip[:x,z a second]
                {
                    var at = Ns(a[2]);
                    var look = _looks.First(l => (l.Rig.Id + l.Cut) == a[1]);
                    var m = new Man { Look = look, At = new(at[0], 0, at[1]), Yaw = Mathf.DegToRad(N(a[3])), Size = look.Size, Seed = .137f + _people.Count * .271f, Busy = Busy.Idle, Dye = look.Dyes[_people.Count % look.Dyes.Length] };
                    if (a.Length > 4 && a[4] != "") m.Busy = Enum.Parse<Busy>(a[4]);
                    if (a.Length > 5 && a[5] != "") m.Clip = Enum.Parse<Clip>(a[5]);
                    if (a.Length > 6) (m.Going, m.Clip) = (new(Ns(a[6])[0], Ns(a[6])[1]), look.Load != Prop.Always ? Clip.WalkLoad : Clip.Walk);
                    m.Props = look.Load == Prop.Always ? 0u : 1u << ((int)look.Load - 1);
                    _people.Add(m);
                    return;
                }
            case "tell": // What was measured since the last time.
                foreach (var kind in _worst.GroupBy(w => w.Key.Split(' ')[0] + w.Key.Split(',')[^1]))
                    foreach (var (what, (worst, at)) in kind.OrderByDescending(w => w.Value.Worst).Take(a.Length > 1 ? (int)N(a[1]) : 5)) GD.Print($"LAB   {worst,6:0.0} {what} at {at:0.00}");
                _worst.Clear();
                return;
            case "arms": // Where the arms are on the player's body and on everybody's: to the left, up, ahead, in millimetres.
                {
                    void Tell(string who, Body body, Vector3[] now) => GD.Print($"LAB {who}: " + string.Join("  ", new[] { ("chest", 1), ("neck", 2), ("l.shoulder", 4), ("l.elbow", 5), ("l.wrist", 6), ("r.shoulder", 11), ("r.elbow", 12), ("r.wrist", 13) }
                        .Select(j => { var d = Passage.Plan(now[j.Item2]) - body.At; return $"{j.Item1} {N2.Dot(d, Body.Left(body.Yaw)) * 1000:0},{now[j.Item2].Y * 1000:0},{N2.Dot(d, Body.Ahead(body.Yaw)) * 1000:0}"; })));
                    Tell("you", _passage.Press.You with { At = Passage.Plan(_feet.Position) }, _traveller.Joints());
                    foreach (var m in _people) if (m.Passer is { } p && _last.TryGetValue(m, out var joints)) Tell($"{m.Look.Rig.Id} tuck {p.Tuck:0.0} twist {Mathf.RadToDeg(p.Twist):0}", p.Body, joints);
                    return;
                }
            case "legs": // The same from the player's place: to the right, up, ahead of where they look.
                {
                    var middle = _feet.Position;
                    void Say(string who, Vector3[] now) => GD.Print($"LAB {who}: " + string.Join("  ", new[] { ("l.hip", 7), ("l.knee", 8), ("l.ankle", 9), ("l.ball", 10), ("r.hip", 14), ("r.knee", 15), ("r.ankle", 16), ("r.ball", 17) }
                        .Select(j => { var d = (now[j.Item2] - middle).Rotated(Vector3.Up, -_yaw); return $"{j.Item1} {d.X * 1000:0},{d.Y * 1000:0},{-d.Z * 1000:0}"; })));
                    Say("you", _traveller.Joints());
                    foreach (var m in _people) if (_last.TryGetValue(m, out var joints)) Say(m.Look.Rig.Id, joints);
                    return;
                }
            case "talk": (_people[^1].Minds, _people[^2].Minds) = (_people[^2].At + Vector3.Up * 1.55f, _people[^1].At + Vector3.Up * 1.55f); return;
            case "clear": _people.Clear(); return;
            case "hide": _hidden = !_hidden; return;
            case "wall": // wall:x,z:wide,deep[:high]
                {
                    var (at, size) = (Ns(a[1]), Ns(a[2]));
                    float high = a.Length > 3 ? N(a[3]) : 2.2f;
                    var wall = new StaticBody3D { CollisionLayer = 1, Position = new(at[0], high / 2, at[1]) };
                    wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(size[0], high, size[1]) } });
                    wall.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(size[0], high, size[1]) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("a8583e"), Roughness = .9f } });
                    AddChild(wall);
                    return;
                }
            case "you": // you:x,z:turned to in degrees, 0 north[:looking up]
                {
                    var at = Ns(a[1]);
                    _feet.Position = new(at[0], .03f, at[1]);
                    _feet.Velocity = Vector3.Zero;
                    _yaw = Mathf.DegToRad(N(a[2]));
                    _pitch = a.Length > 3 ? Mathf.DegToRad(N(a[3])) : -.12f;
                    _traveller.ResetStance();
                    _passage.Press.Reset();
                    _ticks = 0;
                    _moved.Clear();
                    return;
                }
            case "film": // film:name:W1,WD.5,-.4,^W1:one picture in so many ticks, or from one on:own|side,up,ahead,aim,fov|...
                {
                    var when = Ns(a[3]);
                    int every = (int)when[^1], from = when.Length > 1 ? (int)when[0] : 0, tick = 0, shot = 0;
                    string was = "";
                    foreach (string keys in a[2].Split(','))
                    {
                        int n = keys.TakeWhile(c => !char.IsDigit(c) && c != '.').Count();
                        var down = keys[..n].ToHashSet();
                        for (int i = 0; i < N(keys[n..]) * 60; i++, tick++)
                        {
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                            Tick(down);
                            var press = _passage.Press;
                            string now = $"{press.Passing}";
                            if (now != was)
                            {
                                GD.Print($"LAB {a[1]} {tick / 60f:0.00} s {now} at {_feet.Position.X:0.00},{_feet.Position.Z:0.00} v {_feet.Velocity.Length():0.00} turn {Mathf.RadToDeg(press.Turn):0} {(press.Doorway is { } g ? $"gap {g.Width:0.00}" : "")}");
                                was = now;
                            }
                            // Two numbers: from which tick on, and every how many.
                            if (every == 0 || tick < from || (tick - from) % every != 0) continue;
                            var views = a[4].Split('|');
                            Draw(true);
                            for (int v = 0; v < views.Length; v++)
                            {
                                Look(views[v]);
                                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                using var image = GetViewport().GetTexture().GetImage();
                                image.SaveJpg(Path.Combine(_folder, $"{a[1]}-{v}-{shot:000}.jpg"), .9f);
                            }
                            Draw(false);
                            shot++;
                        }
                    }
                    GD.Print($"LAB {a[1]} {shot} pictures");
                    return;
                }
            default: throw new ArgumentException("no such step " + a[0]);
        }
    }
}
