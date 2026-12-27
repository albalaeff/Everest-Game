using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Everest.Kathmandu.Animals;
using Godot;

// Only in a CheckBazaar build: the dogs and cows on an empty street, for a close look at their coats and how they move.
// It loads in seconds. See docs/kathmandu-animals.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="dog:0 shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/animal-lab.tscn
public partial class AnimalLab : Node3D
{
    // As it was modelled.
    private sealed class Stuffed(Anatomy kind, Vector3 at, float coat) : IFurred
    {
        public Vector3 Middle => at + Vector3.Up * .4f;
        public float Reach => 2;
        public Vector4 Own => new(coat, .37f, 0, .3f);
        public float Ground => at.Y;
        public void Write(Span<float> rows)
        {
            for (int i = 0; i < Anatomy.Joints; i++)
            {
                var r = rows.Slice(i * 12, 12);
                r.Clear();
                r[0] = r[5] = r[10] = 1;
                (r[3], r[7], r[11]) = (at.X, at.Y, at.Z);
            }
            _ = kind;
        }
    }

    // One that lives, as far as it is told to here.
    private sealed class Living(Body body, Vector4 own) : IFurred
    {
        internal readonly Body Body = body;
        internal Vector2 At, Way = new(0, -1);
        internal float Speed, Turn;
        public Vector3 Middle => V(Body.World(new(0, .4f, 0)));
        public float Reach => Body.Breed.Cow ? 2.2f : 1;
        public Vector4 Own => own;
        public float Ground => 0;
        public void Write(Span<float> rows) => Body.Rig.Write(rows, Body.Root, Body.Looks.Size);

        internal void Step(float dt)
        {
            Way = Way.Rotated(Turn * dt).Normalized();
            At += Way * Speed * dt;
            Body.Step(dt, new(At.X, At.Y), new(Way.X, Way.Y), Speed, _ => 0);
        }
    }

    private static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    private static readonly Dictionary<string, Breed> Breeds = [];
    private Living _one = null!;
    private float _clock;

    // Lives on by so many seconds, and says what goes through the ground.
    private void Play(float seconds)
    {
        for (int i = 0, n = (int)MathF.Round(seconds * 60); i < n; i++)
        {
            _clock += 1 / 60f;
            foreach (var a in _all.OfType<Living>())
            {
                a.Step(1 / 60f);
                foreach (var (what, loud) in a.Body.Cues) if (what is not ("paw" or "hoof")) GD.Print($"LAB   {_clock:F2} {what} {loud:F1}");
            }
        }
    }

    // The lowest points of its skin, by the bone that carries them.
    private void Lowest()
    {
        var (body, hide) = (_one.Body, _one.Body.Breed.Shape.Levels[1]);
        var low = new Dictionary<Joint, float>();
        var rows = new float[Anatomy.Joints * 12];
        _one.Write(rows);
        for (int i = 0; i < hide.Count; i++)
        {
            float y = 0;
            for (int k = 0; k < 4; k++)
            {
                int b = hide.Bones[i * 4 + k] * 12;
                y += hide.Weights[i * 4 + k] / 255f * (rows[b + 4] * hide.Points[i * 3] + rows[b + 5] * hide.Points[i * 3 + 1] + rows[b + 6] * hide.Points[i * 3 + 2] + rows[b + 7]);
            }
            var bone = (Joint)hide.Bones[i * 4];
            low[bone] = Math.Min(low.GetValueOrDefault(bone, 9), y);
        }
        GD.Print("LAB lowest " + string.Join(" ", low.OrderBy(l => l.Value).Take(14).Select(l => $"{l.Key} {l.Value * 1000:F0}")) + $" mm; missed {string.Join(" ", body.Rig.Missed.Select(m => (m * 1000).ToString("F0")))}");
    }

    private readonly Camera3D _view = new() { Near = .03f, Far = 260 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly List<IFurred> _all = [];
    private Coats? _coats;
    private Contact _contact = null!;
    private DirectionalLight3D _sun = null!;

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(60, .2f, 60) }, Position = Vector3.Up * -.1f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("6a665f"), Roughness = .9f } });
            AddChild(_view);
            _contact = new Contact(this, _ => 0);
            _view.MakeCurrent();
            AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new("4f7fb5"), SkyHorizonColor = new("c3ccd2"), GroundHorizonColor = new("8d867a"), GroundBottomColor = new("5b564e") } },
                    AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .8f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4
                }
            });
            AddChild(_sun = new DirectionalLight3D { Rotation = new(-.85f, .65f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.7f, ShadowEnabled = true, DirectionalShadowMaxDistance = 14, ShadowNormalBias = .6f });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private static Anatomy Kind(string name) => new(Godot.FileAccess.GetFileAsBytes($"res://animals/{name}.hide"));

    // From a place and to a place beside the animal.
    private void Aim(string from, string to, string fov)
    {
        var by = _one is null ? Vector3.Zero : new Vector3(_one.At.X, 0, _one.At.Y);
        _view.Position = by + V(from);
        _view.LookAt(by + V(to));
        _view.Fov = N(fov);
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "stuffed": // stuffed:dog:0,3,5  as they were modelled, in these coats, side by side
                {
                    var kind = Kind(a[1]);
                    _all.AddRange(a[2].Split(',').Select((c, i) => new Stuffed(kind, new(i * (a[1] == "cow" ? 1.6f : .7f), 0, 0), N(c))));
                    _coats = new Coats(this, a[1], kind, _all, 16);
                    return;
                }
            case "dog" or "cow": // dog:coat[:x[:size,legs,girth,skull,flop,sickle,horns,spread,udder,young]]  one more, at so many metres to the side
                {
                    if (!Breeds.TryGetValue(a[0], out var breed)) Breeds[a[0]] = breed = new Breed(Kind(a[0]), a[0] == "cow");
                    var k = a.Length > 3 ? a[3].Split(',').Select(N).ToArray() : [];
                    float K(int i, float otherwise) => i < k.Length ? k[i] : otherwise;
                    _one = new Living(new Body(breed, new Looks(K(0, 1), K(1, 1), K(2, 1), K(3, 1), K(4, 0), K(5, 0), K(6, 1), K(7, 0), K(8, 1), K(9, 0)), _all.Count + 3), new(N(a[1]), .37f + .21f * _all.Count, 0, .3f)) { At = new(a.Length > 2 ? N(a[2]) : 0, 0) };
                    _all.Add(_one);
                    _coats = new Coats(this, a[0], breed.Shape, _all, 16);
                    Play(1 / 60f);
                    return;
                }
            case "one": _one = (Living)_all[int.Parse(a[1], CultureInfo.InvariantCulture)]; return;
            case "stance": // stance:Sit  goes there; stance:Sit:0 is there
                {
                    var to = Enum.Parse<Stance>(a[1]);
                    if (a.Length > 2) _one.Body.Place(new(_one.At.X, _one.At.Y), new(_one.Way.X, _one.Way.Y), to, _ => 0);
                    else while (!_one.Body.Settle(to)) Play(1 / 60f);
                    return;
                }
            case "act": if (a[1] == "none") _one.Body.Stop(); else _one.Body.Begin((_one.Body.Breed.Cow ? CowActs.All : DogActs.All)[a[1]]); return;
            case "go": (_one.Speed, _one.Turn) = (N(a[1]), a.Length > 2 ? N(a[2]) : 0); return;
            case "look": _one.Body.LookAt = a[1] == "none" ? null : V(a[1]) is var v ? new(v.X, v.Y, v.Z) : null; return;
            case "mood": (_one.Body.Lively, _one.Body.Glad, _one.Body.Fear) = (N(a[1]), N(a[2]), N(a[3])); return;
            case "play": Play(N(a[1])); return;
            case "low": Lowest(); return;
            case "sun": _sun.Rotation = new(-Mathf.DegToRad(N(a[1])), Mathf.DegToRad(N(a[2])), 0); return;
            case "shade": // as in the city out of the sun, where the light has one colour all round
                {
                    _sun.Visible = false;
                    var air = GetViewport().World3D.Environment;
                    (air.AmbientLightSource, air.AmbientLightColor, air.AmbientLightEnergy) = (Godot.Environment.AmbientSource.Color, new("b8d3f8"), .45f);
                    return;
                }
            case "shot":
                {
                    Aim(a[2], a[3], a[4]);
                    _coats!.Show(_view.Position, _view.GetFrustum(), 1);
                    _contact.Show(_view.Position, _all.OfType<Living>().Select(l => l.Body));
                    for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var seen = GetViewport().GetTexture().GetImage();
                    seen.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                    GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms, {_coats.Triangles} triangles");
                    return;
                }
            case "film": // film:name:seconds:pictures a second:x,y,z:tx,ty,tz:fov  from beside it, as it goes
                {
                    int n = (int)MathF.Round(N(a[2]) * N(a[3]));
                    for (int i = 0; i < n; i++)
                    {
                        Aim(a[4], a[5], a[6]);
                        _coats!.Show(_view.Position, _view.GetFrustum(), 1);
                        _contact.Show(_view.Position, _all.OfType<Living>().Select(l => l.Body));
                        for (int k = 0; k < (i == 0 ? 2 : 1); k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        using var seen = GetViewport().GetTexture().GetImage();
                        seen.SaveJpg(Path.Combine(_folder, $"{a[1]}{i:0000}.jpg"), .9f);
                        Play(1 / N(a[3]));
                    }
                    return;
                }
            default: throw new ArgumentException(a[0]);
        }
    }
}
