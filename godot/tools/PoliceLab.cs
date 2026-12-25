using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu.Police;
using Godot;

// Only in a CheckBazaar build: the traffic policeman on an empty street, for a close look at his hands, his uniform and
// how he moves. It loads in seconds. See docs/kathmandu-traffic.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="pose:Halt:Hang shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/police-lab.tscn
public partial class PoliceLab : Node3D
{
    private readonly Camera3D _view = new() { Near = .04f, Far = 260 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private PoliceBody _body = null!;
    private CityTraffic _city = null!;
    private Officer _officer = null!;
    private PoliceActing _acts = null!;
    private float _clock, _owed;
    private DirectionalLight3D _sun = null!;
    private Godot.Environment _sky = null!;

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(60, .2f, 60) }, Position = Vector3.Up * -.1f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("6a665f"), Roughness = .9f } });
            for (int i = 0; i < 9; i++)
                foreach (int s in new[] { -1, 1 })
                    AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(6, 8, 6.9f) }, Position = new(s * 13, 4, i * 7 - 28), MaterialOverride = new StandardMaterial3D { AlbedoColor = new(new[] { "a8583e", "b9a98a", "7f8f86" }[(i + s + 1) % 3]), Roughness = .9f } });
            AddChild(_view);
            _view.MakeCurrent();
            _sky = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new("4f7fb5"), SkyHorizonColor = new("c3ccd2"), GroundHorizonColor = new("8d867a"), GroundBottomColor = new("5b564e") } },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .8f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4
            };
            AddChild(new WorldEnvironment { Environment = _sky });
            AddChild(_sun = new DirectionalLight3D { Rotation = new(-.85f, .65f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.7f, ShadowEnabled = true, DirectionalShadowMaxDistance = 24, ShadowNormalBias = 1.1f });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    // An arm by name, or with how far round him it goes and how far over: Halt=0 Halt=1.5 Point=.4 Come=1.5,.6
    private static ArmPose Named(string name, int side) => name.Split('=') is [var pose, var how]
        ? how.Split(',').Select(N).ToArray() is var k && pose == "Come" ? Poses.Come(side, k[0], k[1], k[1], k[1]) : pose == "Halt" ? Poses.Halt(side, k[0]) : Poses.Point(side, k[0])
        : (ArmPose)typeof(Poses).GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [side])!;

    private void Play(float seconds)
    {
        for (_owed += seconds; _owed > CityTraffic.Tick / 2; _owed -= CityTraffic.Tick)
        {
            _clock += CityTraffic.Tick;
            _city.Passers.Clear();
            _city.Step(new(4000, 0));
            _acts.Step(CityTraffic.Tick);
        }
        _body.Model.Rotation = Vector3.Up * _acts.Heading;
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "man": // One of the three: man:0
                _body?.Model.QueueFree();
                _body = new PoliceBody(this, int.Parse(a[1], CultureInfo.InvariantCulture), 200);
                return;
            case "pose": // His left arm and his right, by name: pose:Halt:Hang
                {
                    _body.Begin(new(0, -.006f, 0), 0, 0);
                    _body.Trunk(0, 0, 0);
                    _body.Look(0, 0, 0);
                    _body.Reach(PoliceBody.Left, Named(a[1], PoliceBody.Left));
                    _body.Reach(PoliceBody.Right, Named(a[2], PoliceBody.Right));
                    _body.Stand(PoliceBody.Left, new(.115f, 0, 0), .2f, 0);
                    _body.Stand(PoliceBody.Right, new(-.115f, 0, 0), -.2f, 0);
                    _body.Show();
                    return;
                }
            case "raw": // As he was modelled
                _body.Begin(Vector3.Zero, 0, 0);
                _body.Show();
                return;
            case "junction": // Four streets and their traffic, unseen, for him to direct: junction:seconds:cars a street
                {
                    var map = new RoadMap([new(new(0, -160), default, 12, RoadUse.Main), new(default, new(0, 160), 12, RoadUse.Main), new(new(-160, 0), default, 12, RoadUse.Main), new(default, new(160, 0), 12, RoadUse.Main)], [default]);
                    var day = new Everest.Core.Kathmandu.CityDay();
                    day.Advance((float)((9 - day.LocalHour + 24) % 24 * 300));
                    _city = new CityTraffic(map, day, 0, _ => 0, []);
                    var node = map.Crossroads.Single(c => c.Officer != null);
                    _officer = node.Officer!;
                    int cars = (int)N(a[2]);
                    foreach (var way in node.In)
                        for (int i = 0; i < cars; i++)
                        {
                            var m = Machine.Of(i % 3 == 1 ? "Kite" : "Moto");
                            var v = new Everest.Core.Kathmandu.Traffic.Vehicle(_city.Vehicles.Count, m, new Driver(m, new Random(_city.Vehicles.Count + 5)));
                            _city.Vehicles.Add(v);
                            var on = node.Turns(way).MinBy(t => MathF.Abs(t.Angle))!.To;
                            (v.Route, v.Leg, v.Goal) = ([way, on], 0, on.End - 20);
                            v.Put(way, way.End - 8 - i * 9, way.File(m, .5f), 4);
                            way.Riders.Add(v);
                        }
                    _acts = new PoliceActing(_body, node);
                    Play(N(a[1]));
                    return;
                }
            case "play": Play(N(a[1])); return;
            case "film": // film:name:seconds:pictures a second:x,y,z:tx,ty,tz:fov, :own: before the view turns it with him
                {
                    bool own = a[4] == "own";
                    int k = own ? 5 : 4, n = (int)(N(a[2]) * N(a[3]));
                    for (int i = 0; i < n; i++)
                    {
                        var turn = own ? new Basis(Vector3.Up, _officer.Heading) : Basis.Identity;
                        _view.Position = turn * V(a[k]);
                        _view.LookAt(turn * V(a[k + 1]));
                        _view.Fov = N(a[k + 2]);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        if (i == 0) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        using var seen = GetViewport().GetTexture().GetImage();
                        seen.SaveJpg(Path.Combine(_folder, $"{a[1]}{i:0000}.jpg"), .9f);
                        if (i % 5 == 0) GD.Print($"LAB {a[1]} {i} t={_clock:F2} L {_officer.Left.Sign} {_officer.Left.Age:F2} R {_officer.Right.Sign} {_officer.Right.Age:F2} head {_officer.Heading:F2}");
                        Play(1 / N(a[3]));
                    }
                    return;
                }
            case "vest": _body.Waistcoat = a[1] == "1"; return;
            case "night":
                (_sun.LightEnergy, _sky.AmbientLightEnergy, _sky.BackgroundEnergyMultiplier) = (.05f, .12f, .06f);
                PoliceBody.Weather(0, true);
                return;
            case "shot":
                {
                    _view.Position = V(a[2]);
                    _view.LookAt(V(a[3]));
                    _view.Fov = N(a[4]);
                    for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var seen = GetViewport().GetTexture().GetImage();
                    seen.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                    return;
                }
            default: throw new ArgumentException(a[0]);
        }
    }
}
