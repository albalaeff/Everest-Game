using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Kathmandu;
using Everest.Kathmandu.Asan;
using Godot;

// Only in a CheckBazaar build: the city's vehicles and the people in them on a bare street, for a close look.
// It loads in seconds where the whole city takes minutes on a processor. See docs/kathmandu-fleet.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="row:Rank,Kite,Bus:2.6 shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/fleet-lab.tscn
public partial class FleetLab : Node3D
{
    private readonly Camera3D _view = new() { Near = .04f, Far = 260 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly List<FleetCar> _cars = [];
    private CityFleet _fleet = null!;
    private Look[] _looks = [];
    private Occupants? _people;
    private Node3D _street = null!;
    private ExpeditionCar? _hero;
    private Traveller? _driver;

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            var streets = new StreetMesh(this, 100);
            var grade = new RoadGrade();
            grade.Build(this, streets);
            _fleet = new CityFleet(this, grade, []);
            var cast = Godot.DirAccess.GetFilesAt("res://climbers/city").Select(f => f.Replace(".import", ""))
                .Where(f => f.EndsWith(".gltf", StringComparison.Ordinal)).Distinct().Select(f => GD.Load<PackedScene>("res://climbers/city/" + f)).ToList();
            _looks = Looks.Make(cast, this, StreetMesh.Noise());
            // High over the city, a piece of road between two rows of fronts.
            AddChild(_street = new Node3D { Position = Vector3.Up * 60 });
            void Box(Vector3 size, Vector3 at, string colour) => _street.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = new StandardMaterial3D { AlbedoColor = new(colour), Roughness = .9f }
            });
            Box(new(120, .2f, 120), new(0, -.1f, 0), "5e5a54");
            for (int i = 0; i < 12; i++)
                foreach (int s in new[] { -1, 1 })
                    Box(new(6, 7 + i * 5 % 4, 6.9f), new(s * 11, 3.5f, i * 7 - 42), new[] { "a8583e", "b9a98a", "7f8f86", "c0896a", "8c8a84" }[(i * 3 + s + 1) % 5]);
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
            AddChild(new DirectionalLight3D
            {
                Rotation = new(-.85f, .75f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.7f, ShadowEnabled = true, DirectionalShadowMaxDistance = 40,
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowNormalBias = 1.3f
            });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "hero": // The player's own wagon at x, with its driver
                {
                    var grade = new RoadGrade();
                    _hero = new ExpeditionCar { Freeze = true };
                    AddChild(_hero);
                    _fleet.Equip(_hero, grade);
                    _hero.SetPhysicsProcess(false);
                    _hero.Transform = new(Basis.Identity, _street.Position + new Vector3(N(a[1]), .67f, 0));
                    _driver = new Traveller(this);
                    _driver.External(true);
                    _driver.Drive(_hero);
                    _fleet.Weather(0, 1, false);
                    return;
                }
            case "gate": _hero!.Hatch.Set(N(a[1])); return;
            case "board": // Getting in or out, frame by frame: board:in:name:0,.2,.4:from:at:fov, or :eye: for the traveller's own view
                {
                    var act = a[1] == "in" ? Everest.Core.Kathmandu.DoorAct.In : Everest.Core.Kathmandu.DoorAct.Out;
                    (float, Vector3) Street(Vector3 p) => (_street.Position.Y, Vector3.Up);
                    var outside = Boarding.Spot(_hero!, act.Entering ? Boarding.Beside : Boarding.Away(DriverDoor.Wide), act.Entering ? Boarding.Facing : Boarding.Leaving, Street);
                    var within = Boarding.Spot(_hero!, Boarding.Within, Boarding.Inwards, Street);
                    var eye = act.Entering ? outside * new Vector3(0, 1.63f, -.16f) : _hero!.GlobalTransform * Traveller.Seated(0, 0).Origin;
                    var play = new Boarding(_hero!, _driver!, act, outside, within, DriverDoor.Wide, eye, act.Entering ? Boarding.Facing : 0, act.Entering ? -.1f : 0);
                    if (a[4] == "trace") // How far each hand is from what it holds, and how far the head and the shoes go
                    {
                        var was = Vector3.Zero;
                        for (; ; play.Step(1 / 20f))
                        {
                            var head = _hero!.ToLocal(play.Eye.Origin);
                            GD.Print($"LAB {play.Time:F2} grip={_driver!.GripError * 1000,5:F0} door={_hero.Door.Angle:F2}  eye={head:F2} going {head.DistanceTo(was) * 20:F2} m/s look={play.Eye.Basis.GetEuler() - _hero.GlobalRotation:F2}");
                            was = head;
                            if (play.Done) return;
                        }
                    }
                    bool own = a[4] == "eye";
                    _hero!.ShowCabin(own);
                    _driver!.External(!own);
                    foreach (var time in a[3].Split(',').Select(N))
                    {
                        play.Step(time - play.Time);
                        if (own) (_view.GlobalTransform, _view.Fov) = (play.Eye, play.Fov);
                        else
                        {
                            _view.Position = V(a[4]) + _street.Position;
                            _view.LookAt(V(a[5]) + _street.Position);
                            _view.Fov = N(a[6]);
                        }
                        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        using var seen = GetViewport().GetTexture().GetImage();
                        seen.SaveJpg(Path.Combine(_folder, $"{a[2]}-{(int)MathF.Round(time * 1000):0000}.jpg"), .9f);
                        GD.Print($"LAB {a[2]} {time:F2} grip={_driver.GripError * 1000:F1} door={_hero.Door.Angle:F2} head={_hero.ToLocal(_driver.Head)} eye={_hero.ToLocal(play.Eye.Origin)}");
                    }
                    _hero.ShowCabin(false);
                    _driver.External(true);
                    return;
                }
            case "door": _hero!.Door.Set(N(a[1])); return;
            case "seat": // The driver's own view: seat:name:pitch,yaw
                {
                    var turn = a[2].Split(',').Select(N).ToArray();
                    _hero!.ShowCabin(true);
                    _driver!.External(false);
                    _driver.Drive(_hero);
                    float lean = Mathf.SmoothStep(0, 1, -turn[0]);
                    _view.GlobalTransform = _hero.GlobalTransform * new Transform3D(
                        Basis.FromEuler(new(turn[0] - .255f + .085f * lean, turn[1], 0)), new(.395f, .816f, -.115f - .071f * lean));
                    _view.Fov = 85;
                    for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var seen = GetViewport().GetTexture().GetImage();
                    seen.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .93f);
                    _hero.ShowCabin(false);
                    _driver.External(true);
                    return;
                }
            case "stand": // The bikes of the row have stood for so many seconds: feet come down
                for (int i = 0; i < N(a[1]) * 60; i++)
                    foreach (var car in _cars) car.Legs?.Step(1 / 60f, 0, true);
                return;
            case "weather": _fleet.Weather(N(a[1]), N(a[2]), false); return;
        }
        if (a[0] == "row")
        {
            // Side by side along x, all facing -z, as parked in a wide road. "Bus*3" takes the third of its kind.
            float gap = N(a[2]);
            var kinds = a[1].Split(',');
            for (int i = 0; i < kinds.Length; i++)
            {
                var name = kinds[i].Split('*');
                var body = new Node3D { Position = new((i - (kinds.Length - 1) / 2f) * gap, 60, 0) };
                AddChild(body);
                _cars.Add(_fleet.Fit(body, _fleet.Kind(name[0]), name.Length > 1 ? int.Parse(name[1], CultureInfo.InvariantCulture) : i));
            }
            _fleet.PrepareProxies();
            _people = new Occupants(this, _looks, _cars);
            _fleet.Weather(0, 1, false);
            return;
        }
        _view.Position = V(a[2]) + _street.Position;
        _view.LookAt(V(a[3]) + _street.Position);
        _view.Fov = a.Length > 4 ? N(a[4]) : 50;
        foreach (var car in _cars) car.Update(car.Body.GlobalPosition.DistanceSquaredTo(_view.Position), false, 0, false, 8);
        _fleet.FlushProxies();
        _people?.Step(.7f, _view);
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        image.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .93f);
        GD.Print($"LAB {a[1]} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
    }
}
