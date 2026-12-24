using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Everest.Kathmandu.Asan;
using Godot;

// Only in a CheckBazaar build: Asan by itself, without the rest of the city, for a close look at its people
// and goods. It loads in seconds where the whole city takes minutes on a processor. See docs/kathmandu-asan.md.
public partial class BazaarLab : Node3D
{
    private Tole _tole = null!;
    private Crowd _crowd = null!;
    private List<PackedScene> _cast = [];
    private RoadGrade _grade = null!;
    private readonly CityDay _day = new();
    private readonly Camera3D _view = new() { Near = .04f, Far = 260 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    public override async void _Ready()
    {
        try
        {
            var streets = new StreetMesh(this, 100);
            _grade = new RoadGrade();
            _grade.Build(this, streets);
            _tole = new Tole(this, _grade, streets);
            _cast = Godot.DirAccess.GetFilesAt("res://climbers/city").Select(f => f.Replace(".import", ""))
                .Where(f => f.EndsWith(".gltf", StringComparison.Ordinal)).Distinct().Select(f => GD.Load<PackedScene>("res://climbers/city/" + f)).ToList();
            _crowd = new Crowd(this, _grade, _day, _tole, Looks.Make(_cast, this, (Texture2D)_tole.Surface.GetShaderParameter("grain")), new CityFleet(this, _grade, []));
            _day.Advance((float)((8.7f - _day.LocalHour + 24) % 24 * 300));
            AddChild(_view);
            _view.MakeCurrent();
            AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("a9bccb"), AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    AmbientLightColor = new("c9d4de"), AmbientLightEnergy = .62f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4
                }
            });
            AddChild(new DirectionalLight3D
            {
                Rotation = new(-.95f, .7f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.9f, ShadowEnabled = true, DirectionalShadowMaxDistance = 40,
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowNormalBias = 1.3f
            });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            _view.Position = Place(0, 1.6f, 0);
            Run(.1f);
            while (!_crowd.Ready) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private Vector3 Place(float x, float y, float z)
    {
        var p = Streets.Ason + Streets.P(x, z);
        return p with { Y = _grade.Height(p) + y };
    }

    private void Run(float seconds, bool watch = false)
    {
        for (float t = 0; t < seconds; t += 1 / 60f)
        {
            _day.Advance(1 / 60f);
            _tole.Step(1 / 60f, _day);
            _crowd.Step(1 / 60f, _view, _view.Position with { Y = _view.Position.Y - 1.6f }, Vector3.Zero, 0, false);
            if (watch) _crowd.Watch(1 / 60f);
        }
    }

    private async System.Threading.Tasks.Task Picture(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        image.SaveJpg(Path.Combine(_folder, name + ".jpg"), .92f);
    }

    // run:s | watch:s | shot:name:x,y,z:yaw,pitch:fov | act:Clip:nth:way,high,far[,up[,ahead]]:seconds:pictures[:fov]
    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "run": Run(N(a[1])); break;
            case "watch": Run(N(a[1]), true); GD.Print("LAB watch " + _crowd.Report()); break;
            case "measure": GD.Print("LAB measure " + _crowd.Measure()); break;
            case "shot":
                {
                    var at = a[2].Split(',').Select(N).ToArray();
                    var turn = a[3].Split(',').Select(N).ToArray();
                    _view.Position = Place(at[0], at[1], at[2]);
                    _view.Rotation = new(Mathf.DegToRad(turn[1]), Mathf.DegToRad(turn[0]), 0);
                    _view.Fov = a.Length > 4 ? N(a[4]) : 60;
                    Run(.05f);
                    await Picture(a[1]);
                    GD.Print($"LAB {a[1]} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                    break;
                }
            case "faces":
                {
                    // faces:first:level[:zoom[:turn]]: six looks' faces in a row, and under them the figures they are made from as other streets show them.
                    var stage = new Node3D { Position = Place(0, 60, 0) };
                    AddChild(stage);
                    int first = int.Parse(a[1], CultureInfo.InvariantCulture), level = int.Parse(a[2], CultureInfo.InvariantCulture);
                    for (int i = 0; i < 6 && first + i < _crowd.Kinds; i++)
                    {
                        var (body, rig, tall) = _crowd.Portrait(first + i, level, .13f + i * .15f);
                        body.Position = new((i - 2.5f) * .5f, -tall, 0);
                        body.Rotation = new(0, i % 2 * .5f - .1f + (a.Length > 4 ? Mathf.DegToRad(N(a[4])) : 0), 0);
                        stage.AddChild(body);
                        foreach (var scene in _cast)
                        {
                            var plain = scene.Instantiate<Node3D>();
                            if (!((MeshInstance3D)plain.FindChildren("*", "MeshInstance3D", true, false)[0]).Mesh.SurfaceGetMaterial(0).ResourceName.StartsWith(rig, StringComparison.Ordinal)) { plain.Free(); continue; }
                            plain.Position = new((i - 2.5f) * .5f, -tall - .55f, .9f);
                            plain.Rotation = new(0, i % 2 * .5f - .1f, 0);
                            stage.AddChild(plain);
                            var player = (AnimationPlayer)plain.FindChild("AnimationPlayer", true, false);
                            player.Play(player.GetAnimationList().First(n => n != "RESET"));
                            player.Seek(player.CurrentAnimationLength, true);
                            player.Pause();
                            break;
                        }
                    }
                    _view.Position = stage.Position + new Vector3(0, .03f, 6);
                    _view.Rotation = new(-.02f, 0, 0);
                    _view.Fov = a.Length > 3 ? N(a[3]) : 13;
                    await Picture($"faces{first:00}_{level}");
                    stage.QueueFree();
                    break;
                }
            case "from": // The last act's view, turned and narrowed: from:name:yaw,pitch:fov
                {
                    var turn = a[2].Split(',').Select(N).ToArray();
                    _view.RotateY(Mathf.DegToRad(turn[0]));
                    _view.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(turn[1]));
                    _view.Fov = N(a[3]);
                    await Picture(a[1]);
                    break;
                }
            case "walk": // Beside a woman walking: walk:nth:way,high,far:pictures
                {
                    var side = a[2].Split(',').Select(N).ToArray();
                    int nth = int.Parse(a[1], CultureInfo.InvariantCulture);
                    for (int i = 0; i < int.Parse(a[3], CultureInfo.InvariantCulture); i++)
                    {
                        Run(.13f);
                        if (_crowd.Passer(nth) is not { } who) break;
                        float way = who.Yaw + Mathf.DegToRad(side[0]);
                        _view.Position = who.At + new Vector3(Mathf.Sin(way) * side[2], side[1] + .2f, Mathf.Cos(way) * side[2]);
                        _view.LookAt(who.At + Vector3.Up * side[1]);
                        _view.Fov = 40;
                        await Picture($"walk{nth}_{i}");
                    }
                    break;
                }
            case "act":
                {
                    // Someone at this act, from a side given in degrees off their front.
                    if (_crowd.Stage(Enum.Parse<Clip>(a[1]), int.Parse(a[2], CultureInfo.InvariantCulture)) is not { } who) { GD.Print("LAB nobody at " + a[1]); break; }
                    var side = a[3].Split(',').Select(N).ToArray();
                    float way = who.Yaw + Mathf.DegToRad(side[0]);
                    var look = who.At + Vector3.Up * side[1] + new Vector3(Mathf.Sin(who.Yaw), 0, Mathf.Cos(who.Yaw)) * (side.Length > 4 ? side[4] : 0);
                    _view.Position = look + new Vector3(Mathf.Sin(way), side.Length > 3 ? side[3] : .28f, Mathf.Cos(way)) * side[2];
                    _view.LookAt(look);
                    _view.Fov = a.Length > 6 ? N(a[6]) : 40;
                    int n = int.Parse(a[5], CultureInfo.InvariantCulture);
                    for (int i = 0; i < n; i++)
                    {
                        Run(N(a[4]) / n);
                        await Picture(string.Create(CultureInfo.InvariantCulture, $"{a[1]}{a[2]}_{i:000}"));
                    }
                    break;
                }
        }
        GD.Print($"LAB {string.Join(':', a)} {Time.GetTicksMsec()} ms");
    }
}
