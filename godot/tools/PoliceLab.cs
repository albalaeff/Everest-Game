using System;
using System.Globalization;
using System.IO;
using System.Linq;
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

    private static ArmPose Named(string name, int side) => name.Split('=') is [var pose, var how]
        ? pose == "Come" ? Poses.Come(side, N(how)) : Poses.Point(side, V(how))
        : (ArmPose)typeof(Poses).GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [side])!;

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
