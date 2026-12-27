using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Birds;
using Everest.Core.Kathmandu.Pigeons;
using Everest.Kathmandu.Birds;
using Godot;
using N3 = System.Numerics.Vector3;
using Q = System.Numerics.Quaternion;

// Only in a CheckBazaar build: the river's shelducks and the kites by themselves, for a close look at their feathers and
// how they move. It loads in seconds. See docs/kathmandu-birds.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="duck:swim shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/bird-lab.tscn
public partial class BirdLab : Node3D
{
    private sealed class Stuffed(Skeleton bones, N3 at, float seed) : IFeathered
    {
        public void Write(Span<float> to) => bones.Write(Pose, to);
        public N3 At => at;
        public float Size { get; init; } = 1;
        public FowlPose Pose { get; set; }
        public float Load { get; init; }
        public float Lid { get; init; }
        public float Seed => seed;
    }

    private readonly Camera3D _view = new() { Near = .03f, Far = 900 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly List<IFeathered> _ducks = [], _kites = [];
    private Plumed _duckery = null!, _sky = null!;
    private DirectionalLight3D _sun = null!;
    private float _rain;
    private Raft? _raft;
    private Airspace? _air;
    private readonly HashSet<IFeathered> _done = [];

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(60, .2f, 60) }, Position = Vector3.Up * -.1f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("6a665f"), Roughness = .9f } });
            AddChild(_view);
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
            ulong start = Time.GetTicksUsec();
            _duckery = Plumed.Shelducks(this, 16);
            _sky = Plumed.Kites(this, 16);
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms, the birds {(Time.GetTicksUsec() - start) / 1000} ms; {string.Join(", ", new[] { Fowl.Shelduck, Fowl.Kite }.Select(k => string.Join("/", Enumerable.Range(0, 3).Select(l => new FowlMesh(k, l).Triangles)) + $" triangles, {k.Span:F2} m"))}");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private static Q X(float a) => Q.CreateFromAxisAngle(N3.UnitX, a);

    // As it was modelled, standing, or with its wings spread.
    private static Stuffed Set(Fowl kind, string how, N3 at, float seed)
    {
        var bones = new Skeleton(kind);
        bool open = how is "open" or "top";
        float pitch = how == "stand" && kind.Hooked ? -.95f : 0;
        var body = X(pitch);
        var throat = N3.Transform(kind.HeadPivot, body);
        var wing = new WingPose { Shut = !open, Raise = open ? .06f : 0 };
        var pose = new FowlPose { Body = body, Head = Q.Identity, HeadAt = throat, Puff = 1, Left = wing, Right = wing, TailFan = open ? .9f : .04f };
        if (kind.Hooked && how == "stand") pose.HeadAt = N3.Transform(kind.RingFrame(Fowl.NeckFrom).At, body) + new N3(0, .085f, .030f);
        foreach (int s in new[] { 1, -1 })
        {
            var foot = new FootPose { At = new(s * kind.Knee.X * .8f, -kind.Stand, .01f), Up = N3.UnitY, Way = N3.Normalize(new(s * .14f, 0, 1)) };
            if (s > 0) pose.LeftFoot = foot;
            else pose.RightFoot = foot;
        }
        return new(bones, at + new N3(0, kind.Stand, 0), seed) { Pose = pose, Load = open ? .5f : 0 };
    }

    private async Task Do(string[] a)
    {
        switch (a[0])
        {
            case "duck":
            case "kite":
                {
                    // duck:how:x,y,z:seed
                    var at = a.Length > 2 ? V(a[2]) : default;
                    (a[0] == "duck" ? _ducks : _kites).Add(Set(a[0] == "duck" ? Fowl.Shelduck : Fowl.Kite, a[1], new(at.X, at.Y, at.Z), a.Length > 3 ? N(a[3]) : .7f));
                    break;
                }
            case "raft":
                {
                    // raft:seconds:x,z of somebody:their speed along z  the river's ducks have lived so long
                    _raft ??= new Raft(new River(0, 6.6f, 0, -145, 305, [-92, 9, 74, 211]), _ => 0, 3);
                    GetChild<MeshInstance3D>(0).MaterialOverride = new StandardMaterial3D { AlbedoColor = new("33453f"), Roughness = .22f };
                    GetChild<MeshInstance3D>(0).Scale = new(8, 1, 12);
                    if (a.Length > 2) _who = V(a[2]);
                    if (a.Length > 3) _walk = N(a[3]);
                    Play(N(a[1]));
                    break;
                }
            case "sky":
                {
                    // sky:seconds:day  kites over a plain with poles
                    if (_air is null)
                    {
                        var poles = new List<Pole>();
                        foreach (int z in new[] { -100, -60, -20, 20, 60, 100 })
                        {
                            poles.Add(new(new(30, 7.2f, z), N3.UnitZ, -N3.UnitX));
                            AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .08f, BottomRadius = .12f, Height = 7.2f }, Position = new(30, 3.6f, z), MaterialOverride = new StandardMaterial3D { AlbedoColor = new("8d8a84"), Roughness = .9f } });
                        }
                        _air = new Airspace([new(20, 40, 0), new(40, 45, 60), new(-30, 42, -40)], poles, new River(0, 6.6f, 0, -145, 305, [-92, 9, 74, 211]), _ => 0, 5);
                    }
                    if (a.Length > 2) _air.Day = N(a[2]);
                    Play(N(a[1]));
                    break;
                }
            case "film":
            case "near":
                {
                    // film:name:doing:bearing,height,metres:fov:pictures:seconds between  the next bird that begins it (0 is ahead of it; "Preen/k" a kite)
                    Winged? who = null;
                    float Since(Winged w) => w is Kite k ? k.Since : ((Shelduck)w).Since;
                    string Doing(Winged w) => w is Kite k ? k.Doing + "/k" : ((Shelduck)w).Doing.ToString();
                    var all = new List<Winged>();
                    if (_raft is not null) all.AddRange(_raft.Birds);
                    if (_air is not null) all.AddRange(_air.Kites);
                    for (int i = 0; i < 60 * 900 && who is null; i++)
                    {
                        Play(1 / 60f);
                        who = all.Find(b => Doing(b) == a[2] && Since(b) < .05f && !_done.Contains(b));
                    }
                    if (who is null) { GD.Print($"LAB {a[1]} none"); break; }
                    _done.Add(who);
                    var look = V(a[3]);
                    int n = a[0] == "film" ? (int)N(a[5]) : 1;
                    if (n > 1) System.IO.Directory.CreateDirectory($"{_folder}/{a[1]}");
                    else Play(a.Length > 5 ? N(a[5]) : 1);
                    float yaw = who.Yaw;
                    for (int i = 0; i < n; i++)
                    {
                        var from = new Vector3(MathF.Sin(yaw + Mathf.DegToRad(look.X)), 0, MathF.Cos(yaw + Mathf.DegToRad(look.X))) * look.Z + Vector3.Up * look.Y;
                        var at = new Vector3(who.At.X, who.At.Y + .06f, who.At.Z);
                        _ducks.Clear();
                        _kites.Clear();
                        if (_raft is not null) _ducks.AddRange(_raft.Birds);
                        if (_air is not null) _kites.AddRange(_air.Kites);
                        await Picture(n > 1 ? $"{a[1]}/{i:D3}" : a[1], at + from, at, N(a[4]));
                        if (n > 1) Play(N(a[6]));
                    }
                    GD.Print($"LAB {a[1]}: {Doing(who)} {Since(who):F1} s");
                    break;
                }
            case "none":
                _ducks.Clear();
                _kites.Clear();
                break;
            case "shade":
                _sun.Visible = false;
                break;
            case "plain":
                _sun.ShadowEnabled = false;
                break;
            case "rain":
                _rain = N(a[1]);
                break;
            case "shot":
                // shot:name:from:to:fov
                await Picture(a[1], V(a[2]), V(a[3]), a.Length > 4 ? N(a[4]) : 40);
                GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms");
                break;
            default: throw new ArgumentException(string.Join(":", a));
        }
    }

    private Vector3 _who = new(0, 0, -900);
    private float _walk;
    private bool _drawn;

    private void Play(float seconds)
    {
        for (int i = 0, n = Math.Max(1, (int)MathF.Round(seconds * 60)); i < n; i++)
        {
            _who.Z += _walk / 60;
            _raft?.People.Clear();
            _raft?.People.Add(new(_who.X, 1, _who.Z));
            _raft?.Step(1 / 60f);
            _air?.Step(1 / 60f);
        }
    }

    private async Task Picture(string name, Vector3 from, Vector3 to, float fov)
    {
        _view.Position = from;
        _view.LookAt(to);
        _view.Fov = fov;
        _duckery.Show(_ducks, from, null, _rain);
        _sky.Show(_kites, from, null, _rain);
        for (int i = 0; i < (_drawn ? 2 : 3); i++) await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
        _drawn = true;
        GetViewport().GetTexture().GetImage().SaveJpg($"{_folder}/{name}.jpg", .92f);
    }
}
